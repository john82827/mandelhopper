// SPDX-License-Identifier: GPL-3.0-or-later
// Phase A checks for OfficialParameterTable (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md). CPU only, no GPU.
//
//   ParameterTableChecks --out <dir> [--examples <folder>] [--only <substring>]
//
// 1. Defaults: the upstream-decoded blank document vs the pinned C# schema defaults (FractSchema).
// 2. Every example: table = upstream decode; (a) self round trip: decode(table.ToText()) == table;
//    (b) host: every host output (PartHashes) of table.ToText() equals the original .fract's.
using System.Globalization;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static class ParameterTableChecks
{
    sealed record Item(string Example, bool SelfRoundTrip, bool HostIdentical, string? Detail);

    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string vendor = FindVendor();
        string examples = Path.GetFullPath(Opt("--examples", Path.Combine(vendor, "deploy/share/mandelbulber2/examples")));
        string output = Path.GetFullPath(Opt("--out", "parameter-table"));
        string only = Opt("--only", "");
        Directory.CreateDirectory(output);
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        Console.WriteLine($"參數表檢查；主機合約 {OfficialKernelRenderer.HostContract}");

        // 1. defaults vs schema
        var defaults = OfficialKernelRenderer.DefaultParameters(shared);
        var schemaMismatch = new List<string>(); int schemaMissing = 0;
        foreach (var (section, key, value) in defaults.Entries)
        {
            var spec = FractSchema.Spec(section, key);
            if (spec is null) { schemaMissing++; continue; }
            if (spec.Default is { } d && !Same(d, value)) schemaMismatch.Add($"{section}/{key}：原版 {value}｜schema {d}");
        }
        File.WriteAllText(Path.Combine(output, "defaults.txt"), defaults.ToText());
        File.WriteAllLines(Path.Combine(output, "defaults-vs-schema.txt"), schemaMismatch);
        Console.WriteLine($"預設表 {defaults.Count} 項；schema 沒有的 {schemaMissing} 項；預設值不同 {schemaMismatch.Count} 項");

        // 2. examples
        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only.Length == 0 || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        var items = new List<Item>();
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace('\\', '/');
            try
            {
                string original = File.ReadAllText(file);
                var table = OfficialKernelRenderer.DecodeParameters(original, shared);
                string text = table.ToText();
                if (args.Contains("--dump"))
                {
                    using var po = OfficialKernelRenderer.Prepare(original, 320, 180, null, shared);
                    using var pt = OfficialKernelRenderer.Prepare(text, 320, 180, null, shared);
                    string stem = Path.Combine(output, Path.GetFileNameWithoutExtension(file));
                    File.WriteAllText(stem + ".table.txt", text);
                    File.WriteAllText(stem + ".effective-original.txt", po.EffectiveParameters());
                    File.WriteAllText(stem + ".effective-table.txt", pt.EffectiveParameters());
                    var offs = po.DynamicDifferences(pt, 64);
                    Console.WriteLine($"dynamic 長度 {po.DynamicLength}／{pt.DynamicLength}；不同位移：" + string.Join(" ", offs.Select(o => o < 0 ? $"長度不同@{-o}" :
                        $"{o}[{po.DynamicInt(o)}|{pt.DynamicInt(o)} = {po.DynamicFloat(o):G9}|{pt.DynamicFloat(o):G9}]")));
                    foreach (int o in offs.Where(o => o >= 0).Take(1))
                        for (int q = o - 80; q <= o + 16; q += 4)
                            Console.WriteLine($"  @{q}: {po.DynamicFloat(q):G7} | {pt.DynamicFloat(q):G7}");
                    Console.WriteLine("dynamic 開頭 32 個 int："+ string.Join(" ", Enumerable.Range(0, Math.Min(32, po.DynamicLength / 4)).Select(i => po.DynamicInt(i * 4))));
                }
                // [description] is free text: a parser that treats it as a section swallows [main_parameters]
                if (table.Sections.Contains("description") || !table.Contains("main_parameters", "bailout")) throw new FormatException("參數表把 [description] 當成參數段落");
                var again = OfficialKernelRenderer.DecodeParameters(text, shared);
                var diff = table.Differences(again).Take(3).Select(d => $"{d.Section}/{d.Key}：{d.Mine}｜{d.Other}").ToArray();
                using var a = OfficialKernelRenderer.Prepare(original, 320, 180, null, shared);
                using var b = OfficialKernelRenderer.Prepare(text, 320, 180, null, shared);
                var ha = a.PartHashes; var hb = b.PartHashes;
                var parts = ha.Keys.Where(k => ha[k] != hb[k]).ToArray();
                items.Add(new(rel, diff.Length == 0, parts.Length == 0,
                    diff.Length == 0 && parts.Length == 0 ? null : string.Join("；", diff.Concat(parts.Select(p => "主機輸出不同：" + p)))));
            }
            catch (Exception e) { items.Add(new(rel, false, false, e.GetType().Name + "：" + e.Message.Split('\n')[0])); }
            if (items.Count % 100 == 0) Console.WriteLine($"  {items.Count}/{files.Length}");
        }
        int self = items.Count(i => i.SelfRoundTrip), host = items.Count(i => i.HostIdentical);
        File.WriteAllText(Path.Combine(output, "examples.json"), JsonSerializer.Serialize(new { created = DateTime.Now, contract = OfficialKernelRenderer.HostContract, defaults = defaults.Count, schemaMissing, schemaMismatch = schemaMismatch.Count, self, host, items },
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        var md = new StringBuilder($"# 原版參數表檢查 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n- 預設表：{defaults.Count} 項；schema 沒有的 {schemaMissing} 項；預設值與 schema 不同 {schemaMismatch.Count} 項（defaults-vs-schema.txt）\n" +
            $"- 範例 {items.Count} 個：自身來回一致 {self}；主機輸出與原檔逐位元相同 {host}\n\n");
        foreach (var i in items.Where(i => !i.SelfRoundTrip || !i.HostIdentical)) md.Append($"- {i.Example}：{i.Detail}\n");
        File.WriteAllText(Path.Combine(output, "summary.md"), md.ToString());
        Console.WriteLine($"範例 {items.Count}：自身來回一致 {self}，主機輸出逐位元相同 {host}");
        return self == items.Count && host == items.Count ? 0 : 1;
    }

    static bool Same(string x, string y)
    {
        if (string.Equals(x.Trim(), y.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        var px = x.Split(' ', StringSplitOptions.RemoveEmptyEntries); var py = y.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (px.Length != py.Length) return false;
        for (int i = 0; i < px.Length; i++)
        {
            bool na = double.TryParse(px[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double a);
            bool nb = double.TryParse(py[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double b);
            if (na && nb) { if (Math.Abs(a - b) > 1e-9 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)))) return false; }
            else if (!string.Equals(px[i], py[i], StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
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
