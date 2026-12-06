// SPDX-License-Identifier: GPL-3.0-or-later
// PerfChecks --engine official --table-pairs <dir> --out <dir> [--width 320 --height 180]
//
// Image check for parameter differences that only change the host's constant / dynamic buffers
// (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase D): <name>.original.fract (the example) and <name>.gh.txt
// (its table with the GH graph's values, written by GraphTableChecks --dump-hybrid) are rendered with the
// official kernel on NVIDIA, one sample, same seed; the float pixels must be identical. Identical pixels
// mean the differing values are inactive in that scene.
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    static int TablePairsMain(string[] args, OfficialKernelRenderer renderer, string output, GpuDevice device)
    {
        string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string folder = Path.GetFullPath(Arg("--table-pairs", "."));
        int width = int.Parse(Arg("--width", "320")), height = int.Parse(Arg("--height", "180"));
        bool fresh = args.Contains("--fresh");
        Directory.CreateDirectory(output);
        var rows = new List<object>(); int same = 0, total = 0;
        var options = new OfficialKernelRenderOptions { MaximumSamples = 1 };
        foreach (var original in Directory.GetFiles(folder, "*.original.fract").OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(original)[..^".original.fract".Length];
            string gh = Path.Combine(folder, name + ".gh.txt");
            if (!File.Exists(gh)) continue;
            total++;
            var clock = Stopwatch.StartNew();
            try
            {
                using var a = OfficialKernelRenderer.Prepare(File.ReadAllText(original), width, height);
                using var b = OfficialKernelRenderer.Prepare(File.ReadAllText(gh), width, height);
                // --fresh：每次渲染用新的渲染器（排除渲染器狀態殘留）；同時再渲染一次 a，判斷場景本身是否可重現
                RenderFrame Draw(OfficialKernelScene s) { if (!fresh) return renderer.Render(s, options).Item1; using var r = new OfficialKernelRenderer(device); return r.Render(s, options).Item1; }
                var fa = Draw(a);
                var fb = Draw(b);
                var fa2 = Draw(a);
                bool reproducible = fa.Pixels.AsSpan().SequenceEqual(fa2.Pixels);
                int differing = 0; double maxDiff = 0;
                for (int i = 0; i < fa.Pixels.Length; i++)
                {
                    double d = Math.Abs(fa.Pixels[i] - fb.Pixels[i]);
                    if (d > 0 || float.IsNaN(fa.Pixels[i]) != float.IsNaN(fb.Pixels[i])) { differing++; maxDiff = Math.Max(maxDiff, d); }
                }
                bool identical = differing == 0 && fa.Pixels.Length == fb.Pixels.Length;
                if (identical) same++;
                rows.Add(new { name, identical, reproducible, differing, maxDiff, seconds = clock.Elapsed.TotalSeconds });
                Console.WriteLine($"{(identical ? "相同" : reproducible ? "不同" : "不可重現")} {name}{(identical ? "" : $"：{differing} 個浮點數不同，最大差 {maxDiff:G4}")}（{clock.Elapsed.TotalSeconds:0.0} 秒）");
            }
            catch (Exception e) { rows.Add(new { name, identical = false, error = e.Message }); Console.WriteLine($"失敗 {name}：{e.Message.Split('\n')[0]}"); }
        }
        File.WriteAllText(Path.Combine(output, "table-pairs.json"), JsonSerializer.Serialize(new { created = DateTime.Now, width, height, samples = 1, same, total, rows },
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        File.WriteAllText(Path.Combine(output, "summary.md"), new StringBuilder($"# 只差緩衝區的參數：影像比對 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n{width}x{height}，1 次取樣，NVIDIA。像素完全相同 {same}／{total}\n").ToString());
        Console.WriteLine($"像素完全相同 {same}/{total}");
        return same == total ? 0 : 1;
    }
}
