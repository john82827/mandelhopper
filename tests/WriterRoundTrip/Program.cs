// SPDX-License-Identifier: GPL-3.0-or-later
// Phase 4 Writer round trip (docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md 3.4). CPU only, no GPU.
//
//   WriterRoundTrip --out <dir> [--examples <folder>] [--only <substring>] [--width 320 --height 180]
//
// For every example .fract:
//   1. FractScenes.Read -> native Field / Camera / Preset (what Preview receives after a GH Cluster);
//   2. FractNative.Build(Field, Camera, Preset) -> rebuilt .fract (the Writer);
//   3. both documents through the upstream host (same camera override) and every host output compared
//      by SHA-256 (OfficialKernelScene.PartHashes). Equal = an official-kernel render of the native scene
//      is identical to the original's.
// Categories: 一致 / 主機輸出不同 / Writer 拒絕 / 匯入阻擋 / 主機失敗. For non-identical documents the
// differing .fract keys (rebuilt value, or the pinned default when the Writer omits it) are listed and
// counted over all examples, which is the Writer completion list.
using System.Globalization;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static class WriterRoundTrip
{
    sealed record Item(string Example, string Category, string? Detail, string[] DifferentParts, string[] DifferentKeys, string[] WriterIssues, string[]? RelevantKeys = null);

    static string? DumpDirectory;
    static bool BaseExperiment;

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string vendor = FindVendor();
        string examples = Path.GetFullPath(Opt("--examples", Path.Combine(vendor, "deploy/share/mandelbulber2/examples")));
        string output = Path.GetFullPath(Opt("--out", "writer-roundtrip"));
        string only = Opt("--only", "");
        int width = int.Parse(Opt("--width", "320")), height = int.Parse(Opt("--height", "180"));
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        Directory.CreateDirectory(output);
        BaseExperiment = args.Contains("--base-experiment");
        if (args.Contains("--dump")) Directory.CreateDirectory(DumpDirectory = Path.Combine(output, "diff"));
        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only.Length == 0 || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        Console.WriteLine($"Writer 來回驗證：{files.Length} 個範例，{width}x{height}，主機合約 {OfficialKernelRenderer.HostContract}");
        var items = new List<Item>();
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace('\\', '/');
            Item item;
            try { item = Check(file, rel, width, height, shared); }
            catch (Exception e) { item = new(rel, "主機失敗", e.GetType().Name + "：" + e.Message.Split('\n')[0], [], [], []); }
            items.Add(item);
            if (items.Count % 50 == 0) Console.WriteLine($"  {items.Count}/{files.Length}");
        }
        Write(output, items, width, height);
        foreach (var g in items.GroupBy(i => i.Category).OrderByDescending(g => g.Count())) Console.WriteLine($"{g.Key}：{g.Count()}");
        return 0;
    }

    static Item Check(string file, string rel, int width, int height, string shared)
    {
        var original = FractDocument.Read(file);
        var scene = FractScenes.Read(original, "", true);
        if (!scene.CanRender || scene.Field is null || scene.Camera is null || scene.Preset is null)
            return new(rel, "匯入阻擋", string.Join("；", scene.Issues.Where(i => i.Blocking).Take(3).Select(i => i.Section + "/" + i.Key)), [], [], []);
        var camera = TiledCapture.FitCamera(scene.Camera, width, height);
        var built = FractNative.Build(scene.Field, camera, scene.Preset, width, height);
        var writerIssues = built.Issues.Where(i => i.Blocking).Select(i => i.Section + "/" + i.Key).Distinct().ToArray();
        if (built.Document is null) return new(rel, "Writer 拒絕", built.Issues.FirstOrDefault(i => i.Blocking)?.Message, [], [], writerIssues);
        var mapped = OfficialKernelCamera.FromRayCamera(camera, original, out string? why) ?? throw new InvalidOperationException("相機無法對應：" + why);
        using var a = OfficialKernelRenderer.Prepare(original.Text, width, height, mapped, shared);
        using var b = OfficialKernelRenderer.Prepare(built.Document.Text, width, height, mapped, shared);
        var ha = a.PartHashes; var hb = b.PartHashes;
        var parts = ha.Keys.Where(k => ha[k] != hb[k]).ToArray();
        if (parts.Length == 0) return new(rel, "一致", null, [], [], []);
        if (BaseExperiment)
        {
            // Experiment: the rebuilt keys written over the ORIGINAL document (keys the native model does not
            // represent keep their original values). Identical here = only unrepresented/inert data differs.
            var merged = original;
            foreach (var e in built.Document.Entries)
                if (e.Section.Length > 0 && e.Value.IndexOfAny(new[] { ';', '\n', '\r' }) < 0)
                    try { merged = merged.Set(e.Section, e.Key, e.Value); } catch (ArgumentException) { }
            using var m = OfficialKernelRenderer.Prepare(merged.Text, width, height, mapped, shared);
            var hm = m.PartHashes;
            if (ha.Keys.All(k => ha[k] == hm[k])) return new(rel, "以原檔為底才一致", null, parts, [], []);
        }
        string detail =parts.Contains("constants") ? "constants 位移 " + string.Join(",", a.ConstantDifferences(b, 8)) : "";
        string ea = a.EffectiveParameters(), eb = b.EffectiveParameters();
        var keys = EffectiveDifferences(ea, eb);
        if (DumpDirectory is not null)
        {
            var x = Parse(ea); var y = Parse(eb);
            File.WriteAllLines(Path.Combine(DumpDirectory, rel.Replace('/', '_') + ".diff.txt"),
                keys.Select(k => k + "\n    原文件：" + x.GetValueOrDefault(k) + "\n    寫回後：" + y.GetValueOrDefault(k)));
        }
        // Which differing keys actually change the host output: restore all of them to the original's
        // effective value (must then be identical), then leave each one out.
        var original_ = Parse(ea);
        FractDocument Patched(IEnumerable<string> restore)
        {
            var doc = built.Document!;
            foreach (var k in restore)
            {
                int slash = k.IndexOf('/'); string value = original_.GetValueOrDefault(k) ?? "";
                if (value.IndexOfAny(new[] { ';', '\n', '\r' }) >= 0) continue;
                try { doc = doc.Set(k[..slash], k[(slash + 1)..], value); } catch (ArgumentException) { }
            }
            return doc;
        }
        bool Identical(FractDocument doc)
        {
            using var c = OfficialKernelRenderer.Prepare(doc.Text, width, height, mapped, shared);
            var hc = c.PartHashes; return ha.Keys.All(k => ha[k] == hc[k]);
        }
        string[] relevant;
        if (!Identical(Patched(keys))) relevant = ["（全部換回仍不一致）"];
        else relevant = keys.Where(k => !Identical(Patched(keys.Where(o => o != k)))).ToArray();
        return new(rel, "主機輸出不同", detail, parts, keys, [], relevant);
    }

    // Keys whose effective value differs: the rebuilt document's value, or the pinned default if the
    // Writer did not write the key. Camera / image size keys are excluded (overridden for both).
    static readonly HashSet<string> Ignored = new(StringComparer.Ordinal) { "camera", "target", "camera_top", "camera_rotation", "camera_distance_to_target", "fov", "perspective_type", "legacy_coordinate_system", "image_width", "image_height" };

    static string[] KeyDifferences(FractDocument original, FractDocument rebuilt)
    {
        var list = new List<string>();
        var keys = original.Entries.Select(e => (e.Section, e.Key)).Concat(rebuilt.Entries.Select(e => (e.Section, e.Key))).Distinct();
        foreach (var (section, key) in keys)
        {
            if (Ignored.Contains(key) || section.Length == 0) continue;
            string? Default() => FractSchema.Spec(section, key)?.Default;
            string? x = original.Value(section, key) ?? Default(), y = rebuilt.Value(section, key) ?? Default();
            if (!Same(x, y)) list.Add(section + "/" + key);
        }
        return list.ToArray();
    }

    // Effective parameters (upstream decode of each document, same host overrides) that differ.
    static string[] EffectiveDifferences(string original, string rebuilt)
    {
        var x = Parse(original); var y = Parse(rebuilt);
        return x.Keys.Union(y.Keys).Where(k => !Ignored.Contains(k[(k.IndexOf('/') + 1)..]) && !Same(x.GetValueOrDefault(k), y.GetValueOrDefault(k))).OrderBy(k => k, StringComparer.Ordinal).ToArray();
    }

    static Dictionary<string, string> Parse(string text)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal); string section = "";
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.StartsWith('[') && line.EndsWith(']')) { section = line[1..^1]; continue; }
            int space = line.IndexOf(' '); if (space <= 0) continue;
            d[section + "/" + line[..space]] = line[(space + 1)..].TrimEnd(';').Trim();
        }
        return d;
    }

    static bool Same(string? x, string? y)
    {
        if (x is null || y is null) return x == y;
        if (string.Equals(x.Trim(), y.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        var px = x.Split(' ', StringSplitOptions.RemoveEmptyEntries); var py = y.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (px.Length != py.Length) return false;
        for (int i = 0; i < px.Length; i++)
        {
            if (!double.TryParse(px[i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double a) ||
                !double.TryParse(py[i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double b))
            { if (!string.Equals(px[i], py[i], StringComparison.OrdinalIgnoreCase)) return false; continue; }
            if (Math.Abs(a - b) > 1e-9 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)))) return false;
        }
        return true;
    }

    static void Write(string output, List<Item> items, int width, int height)
    {
        File.WriteAllText(Path.Combine(output, "roundtrip.json"), JsonSerializer.Serialize(new { created = DateTime.Now, width, height, contract = OfficialKernelRenderer.HostContract, items },
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        var md = new StringBuilder($"# Writer 來回驗證 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n{items.Count} 個範例，{width}x{height}\n\n| 類別 | 數量 |\n|---|---:|\n");
        foreach (var g in items.GroupBy(i => i.Category).OrderByDescending(g => g.Count())) md.Append($"| {g.Key} | {g.Count()} |\n");
        md.Append("\n## Writer 拒絕原因（依範例數）\n\n| 參數 | 範例數 |\n|---|---:|\n");
        foreach (var g in items.SelectMany(i => i.WriterIssues).GroupBy(k => k).OrderByDescending(g => g.Count()).Take(40)) md.Append($"| {g.Key} | {g.Count()} |\n");
        md.Append("\n## 主機輸出不同：差異參數（依範例數）\n\n| 參數 | 範例數 |\n|---|---:|\n");
        foreach (var g in items.SelectMany(i => i.DifferentKeys.Select(k => System.Text.RegularExpressions.Regex.Replace(k, @"(mat|light|fractal_)\d+", "$1N"))).GroupBy(k => k).OrderByDescending(g => g.Count()).Take(60))
            md.Append($"| {g.Key} | {g.Count()} |\n");
        md.Append("\n## 主機輸出不同：差異部分\n\n| 部分 | 範例數 |\n|---|---:|\n");
        foreach (var g in items.SelectMany(i => i.DifferentParts).GroupBy(k => k).OrderByDescending(g => g.Count())) md.Append($"| {g.Key} | {g.Count()} |\n");
        md.Append("\n## 匯入阻擋與主機失敗\n\n");
        foreach (var i in items.Where(i => i.Category is "匯入阻擋" or "主機失敗")) md.Append($"- {i.Example}：{i.Category} {i.Detail}\n");
        File.WriteAllText(Path.Combine(output, "roundtrip.md"), md.ToString());
    }

    static string FindVendor()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string c = Path.Combine(dir.FullName, "mandelhopper", "vendor", "mandelbulber2", "mandelbulber2");
            if (Directory.Exists(c)) return c;
        }
        throw new DirectoryNotFoundException("找不到 mandelhopper/vendor/mandelbulber2");
    }
}
