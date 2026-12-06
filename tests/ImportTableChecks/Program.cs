// SPDX-License-Identifier: GPL-3.0-or-later
// Phase B checks for the official parameter table (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md). CPU only, no GPU.
//
//   ImportTableChecks --out <dir> [--examples <folder>] [--only <substring>] [--compare <imports.json>]
//
// 1. Existing engine unchanged: FractScenes.Read of every example -> SHA-256 of the serialized Field / Camera /
//    Preset / Nebula / size / issues (what the existing engine and GH outputs receive). Written to imports.json;
//    with --compare, every hash must equal the baseline produced before phase B.
// 2. Official kernel path consumes the table (only when the import carries one): the table resolved from the
//    import is given to the upstream host; every host output (PartHashes) must equal the original .fract's.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static class ImportTableChecks
{
    sealed record Item(string Example, string ImportHash, bool? ImportUnchanged, bool? HostIdentical, string? Detail);

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string vendor = FindVendor();
        string examples = Path.GetFullPath(Opt("--examples", Path.Combine(vendor, "deploy/share/mandelbulber2/examples")));
        string output = Path.GetFullPath(Opt("--out", "import-table"));
        string only = Opt("--only", "");
        string compare = Opt("--compare", "");
        // --ignore Name[,Name]: drop these JSON properties before hashing (fields added later that the engine never reads)
        ignored = Opt("--ignore", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
        Directory.CreateDirectory(output);
        var baseline = compare.Length == 0 ? null
            : JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(compare)) ?? throw new InvalidDataException("基準檔是空的");
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        Console.WriteLine($"匯入參數表檢查；主機合約 {OfficialKernelRenderer.HostContract}");

        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only.Length == 0 || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        var items = new List<Item>();
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace('\\', '/');
            string importHash = "";
            bool? unchanged = null, host = null; string? detail = null;
            try
            {
                var document = FractDocument.Read(file);
                var mapping = FractScenes.Read(document);
                importHash = ImportHash(mapping);
                hashes[rel] = importHash;
                if (baseline is not null)
                {
                    unchanged = baseline.TryGetValue(rel, out var before) && before == importHash;
                    if (unchanged == false) detail = before is null ? "基準沒有這個範例" : "匯入結果與基準不同";
                }
                host = HostCheck(mapping, document, shared, ref detail);
            }
            catch (Exception e) { detail = e.GetType().Name + "：" + e.Message.Split('\n')[0]; host = false; }
            items.Add(new(rel, importHash, unchanged, host, detail));
            if (items.Count % 100 == 0) Console.WriteLine($"  {items.Count}/{files.Length}");
        }
        var json = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(Path.Combine(output, "imports.json"), JsonSerializer.Serialize(hashes, json));
        int same = items.Count(i => i.ImportUnchanged == true), hostSame = items.Count(i => i.HostIdentical == true), hostChecked = items.Count(i => i.HostIdentical is not null);
        File.WriteAllText(Path.Combine(output, "examples.json"), JsonSerializer.Serialize(new { created = DateTime.Now, contract = OfficialKernelRenderer.HostContract, compare, same, hostSame, hostChecked, items }, json));
        var md = new StringBuilder($"# 匯入參數表檢查 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n- 範例 {items.Count} 個\n" +
            (baseline is null ? "- 現有引擎匯入結果：只產生基準（imports.json）\n" : $"- 現有引擎匯入結果與基準相同：{same}／{items.Count}（基準 {compare}）\n") +
            $"- 原版 kernel 路徑吃匯入的參數表，主機輸出與原檔逐位元相同：{hostSame}／{hostChecked}\n\n");
        foreach (var i in items.Where(i => i.Detail is not null)) md.Append($"- {i.Example}：{i.Detail}\n");
        File.WriteAllText(Path.Combine(output, "summary.md"), md.ToString());
        Console.WriteLine((baseline is null ? "已產生基準" : $"匯入結果與基準相同 {same}/{items.Count}") + $"；主機輸出逐位元相同 {hostSame}/{hostChecked}");
        bool ok = (baseline is null || same == items.Count) && hostSame == hostChecked;
        return ok ? 0 : 1;
    }

    /// <summary>Everything the existing engine and the Fract Scene outputs receive from an import.</summary>
    static string[] ignored = Array.Empty<string>();

    static string Strip(string json)
    {
        foreach (var name in ignored) json = System.Text.RegularExpressions.Regex.Replace(json, ",?\"" + name + "\":-?[0-9]+", "");
        return json;
    }

    static string ImportHash(FractSceneMapping m)
    {
        var sb = new StringBuilder();
        sb.Append("field ").Append(m.Field is null ? "null" : JsonSerializer.Serialize(m.Field)).Append('\n');
        sb.Append("camera ").Append(m.Camera is null ? "null" : JsonSerializer.Serialize(m.Camera)).Append('\n');
        sb.Append("preset ").Append(m.Preset is null ? "null" : Strip(JsonSerializer.Serialize(m.Preset))).Append('\n');
        sb.Append("nebula ").Append(m.Nebula is null ? "null" : JsonSerializer.Serialize(m.Nebula)).Append('\n');
        sb.Append($"size {m.Width}x{m.Height} projection {m.Projection} canRender {m.CanRender}\n");
        foreach (var s in m.Slots) sb.Append("slot ").Append(JsonSerializer.Serialize(s)).Append('\n');
        foreach (var i in m.Issues) sb.Append("issue ").Append(i.Blocking).Append(' ').Append(i.Section).Append('/').Append(i.Key).Append(' ').Append(i.Message).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    static bool? HostCheck(FractSceneMapping mapping, FractDocument document, string shared, ref string? detail)
    {
        var source = mapping.Official;
        if (source is null) { detail = "匯入沒有帶上原版場景"; return false; }
        if (mapping.Preset is not null && !Equals(mapping.Preset.Official, source)) { detail = "Preset 沒有帶上同一個原版場景"; return false; }
        if (!ReferenceEquals(source.Document, document)) { detail = "原版場景不是載入的原始文件"; return false; }
        var table = OfficialKernelRenderer.Parameters(source, shared);
        if (!ReferenceEquals(OfficialKernelRenderer.Parameters(source, shared), table)) { detail = "參數表沒有保留（重複解碼）"; return false; }
        var problems = new List<string>();
        void Compare(string label, OfficialKernelCamera? camera)
        {
            using var a = OfficialKernelRenderer.Prepare(document.Text, 320, 180, camera, shared);
            using var b = OfficialKernelRenderer.Prepare(source, 320, 180, camera, shared);
            var ha = a.PartHashes; var hb = b.PartHashes;
            problems.AddRange(ha.Keys.Where(k => !hb.TryGetValue(k, out var v) || v != ha[k]).Select(k => label + "主機輸出不同：" + k));
        }
        Compare("", null);
        // Ray March Preview Engine=Auto / Official Kernel Preview F+S on Fract Scene's own outputs (phase E)
        if (mapping.Field is not null)
        {
            var composed = OfficialKernelRenderer.ComposeParameters(mapping.Field, mapping.Preset, out string? why, shared);
            if (composed is null) problems.Add("Fract Scene 輸出無法合成：" + why);
            else
            {
                using var a = OfficialKernelRenderer.Prepare(document.Text, 320, 180, null, shared);
                using var b = OfficialKernelRenderer.Prepare(composed, 320, 180, null, shared);
                var ha = a.PartHashes; var hb = b.PartHashes;
                problems.AddRange(ha.Keys.Where(k => !hb.TryGetValue(k, out var v) || v != ha[k]).Select(k => "Fract Scene 輸出合成後主機輸出不同：" + k));
            }
        }
        // with a camera override (Official Kernel Preview): the imported camera, same mapping on both sides
        if (mapping.Camera is not null && OfficialKernelCamera.FromRayCamera(mapping.Camera, table, out _) is { } camera) Compare("覆寫相機時", camera);
        if (problems.Count == 0) return true;
        detail = (detail is null ? "" : detail + "；") + string.Join("；", problems);
        return false;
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
