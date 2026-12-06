// SPDX-License-Identifier: GPL-3.0-or-later
// Performance and pixel-parity suite for the GPU backend (structural specialization
// plan, docs/PERF_STRUCTURAL_SPECIALIZATION_PLAN.md). NVIDIA only by design.
//
//   PerfChecks --out <dir> [--suite suite.txt] [--width 1321] [--height 725]
//              [--cold] [--compare <baselineDir>] [--only label1,label2]
//              [--settled-only] [--timeout-minutes 20] [--dump-source]
//
// For every example: Preview-equivalent engine selection, a first render (records
// program initialization, cold or cached), then a settled render with the adaptive
// 400 ms dispatch budget. Pixels of the settled render are saved as <label>.bin
// (raw float32, 8 channels per pixel) and compared bit-exactly with --compare.
// --cold sets MANDELHOPPER_DISABLE_PROGRAM_CACHE=1 and CUDA_CACHE_DISABLE=1 for this
// process only, so cold source builds are timed without touching the user's caches.
// --settled-only skips the budget-less first render (for scenes where it takes hours, e.g.
// full-size GI); settled time then excludes the program initialization it reports separately.
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    sealed record Result(string Label, string Example, bool Ok, string? Error, string Engines, bool CacheHit,
        double InitMs, double FirstMs, double SettledMs, int Width, int Height, int Hits, string Sha256,
        string? Parity, long DifferingPixels, double MaxChannelDifference);

    static bool settledOnly, dumpSource;
    static string? dumpPrefix;
    static double timeoutMinutes = 20;

    static int Main(string[] args)
    {
        string Arg(string name, string? fallback = null) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback ?? throw new ArgumentException("missing " + name); }
        bool cold = args.Contains("--cold");
        if (cold)
        {
            // Must precede the first OpenCL call so the driver sees it.
            Environment.SetEnvironmentVariable("MANDELHOPPER_DISABLE_PROGRAM_CACHE", "1");
            Environment.SetEnvironmentVariable("CUDA_CACHE_DISABLE", "1");
        }
        if (Arg("--engine", "mandelhopper") == "official") return OfficialMain(args);
        string output = Path.GetFullPath(Arg("--out"));
        string suite = Arg("--suite", Path.Combine(AppContext.BaseDirectory, "suite.txt"));
        int width = int.Parse(Arg("--width", "1321")), height = int.Parse(Arg("--height", "725"));
        string? compare = args.Contains("--compare") ? Path.GetFullPath(Arg("--compare")) : null;
        var only = args.Contains("--only") ? Arg("--only").Split(',').ToHashSet() : null;
        settledOnly = args.Contains("--settled-only");
        dumpSource = args.Contains("--dump-source");
        timeoutMinutes = double.Parse(Arg("--timeout-minutes", "20"), System.Globalization.CultureInfo.InvariantCulture);
        string root = FindExamplesRoot();
        Directory.CreateDirectory(output);

        var device = OpenClMandelbulb.EnumerateGpuDevices().FirstOrDefault(d => d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("No NVIDIA OpenCL device; this suite never runs on another GPU.");
        Console.WriteLine($"device {device.Name}; {(cold ? "COLD (program + driver caches disabled)" : "cached")}; {width}x{height}");

        var results = new List<Result>();
        foreach (var line in File.ReadAllLines(suite))
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split('\t');
            string label = parts[0], example = parts[1];
            if (only is not null && !only.Contains(label)) continue;
            // Optional third column WxH overrides the size (e.g. GI, whose settled pass is forced to one row per dispatch).
            int w = width, h = height;
            if (parts.Length > 2 && parts[2].Split('x') is [var ws, var hs]) { w = int.Parse(ws); h = int.Parse(hs); }
            Result result;
            try { result = Run(device, label, Path.Combine(root, example), example, w, h, output, compare); }
            catch (Exception e) { result = new(label, example, false, e.GetType().Name + ": " + e.Message.Split('\n')[0], "", false, 0, 0, 0, w, h, 0, "", null, 0, 0); }
            results.Add(result);
            Console.WriteLine(Line(result));
            File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(new { device = device.Name, cold, width, height, created = DateTime.Now, results }, new JsonSerializerOptions { WriteIndented = true }));
        }
        WriteMarkdown(Path.Combine(output, "summary.md"), device.Name, cold, width, height, compare, results);
        bool parityFailed = compare is not null && results.Any(r => r.Ok && r.Parity != "bit-exact");
        return results.All(r => r.Ok) && !parityFailed ? 0 : 1;
    }

    static Result Run(GpuDevice device, string label, string path, string example, int width, int height, string output, string? compare)
    {
        var scene = FractScenes.Read(FractDocument.Read(path));
        if (!scene.CanRender || scene.Field is null || scene.Preset is null || scene.Camera is null) throw new InvalidOperationException("example is not renderable");
        var field = scene.Field; var preset = scene.Preset;
        var camera = TiledCapture.FitCamera(scene.Camera, width, height);
        var quality = FieldMarchProfile.Resolve(field, preset.March).Resolve(preset.March!.Distance);
        // Same engine choice as RayMarchPreview.
        bool transparent = MaterialControls.NeedsOptics(preset.Material);
        bool boxOnly = !transparent && OpenClMandelbulb.CanUseBoxProgram(field);
        bool kleinianOnly = !transparent && OpenClMandelbulb.CanUseKleinian4DProgram(field);
        bool aboxOnly = transparent ? OpenClMandelbulb.TransmissionLayout(field) >= 0 : OpenClMandelbulb.CanUseAboxContinuationProgram(field);
        int layout = aboxOnly ? OpenClMandelbulb.GetAboxProgramLayout(field) : -1;
        using var engine = OpenClMandelbulb.CreateDeferred(device, _ => { }, boxOnly, kleinianOnly, aboxOnly, layout, transparent);

        RenderFrame Render(PreviewQuality q, int rows)
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(timeoutMinutes));
            return engine.RenderField(field, camera, width, height, q, preset.Background, preset.Fog, preset.Material, preset.Lighting,
                preset.AmbientOcclusion, preset.Environment, preset.Texture, preset.AuxiliaryLights, preset.Effects, preset.CameraEffects, preset.Coloring, stop.Token, rows);
        }
        Console.WriteLine("  quality: " + quality.ToString());
        var clock = Stopwatch.StartNew();
        double first = 0, init = 0;
        if (!settledOnly)
        {
            Render(quality, 8);
            first = clock.Elapsed.TotalMilliseconds; init = engine.ProgramInitializationTotalMilliseconds;
            clock.Restart();
        }
        var frame = Render(quality with { AdaptiveDispatchMilliseconds = 400 }, 8);
        double settled = clock.Elapsed.TotalMilliseconds;
        if (frame.SamplingStatistics is { } ss) Console.WriteLine($"  sampling: samples {ss.Samples}/{ss.MaximumSamples}, converged {ss.ConvergedPixels}/{ss.TotalPixels}, dispatched pixel-samples {ss.DispatchedPixelSamples}, stop {ss.StopReason}, noise {ss.NoisePercent:0.###}%");
        if (settledOnly) { init = engine.ProgramInitializationTotalMilliseconds; settled = Math.Max(0, settled - init); }

        var bytes = new byte[frame.Pixels.Length * 4];
        Buffer.BlockCopy(frame.Pixels, 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(Path.Combine(output, label + ".bin"), bytes);
        string sha = Convert.ToHexString(SHA256.HashData(bytes));
        string? parity = null; long differing = 0; double maxDiff = 0;
        if (compare is not null)
        {
            string baseline = Path.Combine(compare, label + ".bin");
            if (!File.Exists(baseline)) parity = "no baseline";
            else
            {
                var expected = File.ReadAllBytes(baseline);
                if (expected.Length != bytes.Length) parity = "size differs";
                else
                {
                    var a = new float[frame.Pixels.Length]; Buffer.BlockCopy(expected, 0, a, 0, expected.Length);
                    for (int p = 0; p < a.Length / 8; p++)
                    {
                        bool same = true;
                        for (int ch = 0; ch < 8; ch++)
                        {
                            float x = a[p * 8 + ch], y = frame.Pixels[p * 8 + ch];
                            if (BitConverter.SingleToInt32Bits(x) == BitConverter.SingleToInt32Bits(y)) continue;
                            same = false;
                            if (!(float.IsNaN(x) && float.IsNaN(y))) maxDiff = Math.Max(maxDiff, Math.Abs((double)x - y));
                        }
                        if (!same) differing++;
                    }
                    parity = differing == 0 ? "bit-exact" : "DIFFERS";
                }
            }
        }
        dumpPrefix = dumpSource ? Path.Combine(output, label) : null;
        return new(label, example, true, null, Engines(engine), engine.ProgramCacheHit, init, first, settled, width, height, frame.HitCount, sha, parity, differing, maxDiff);
    }

    // Names of the engine instances that actually built a GPU program (the render path).
    static string Engines(OpenClMandelbulb root)
    {
        var names = new List<string>(); var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var type = typeof(OpenClMandelbulb);
        var programField = type.GetField("program", BindingFlags.NonPublic | BindingFlags.Instance);
        void Walk(OpenClMandelbulb engine, string path)
        {
            if (!seen.Add(engine)) return;
            if (programField?.GetValue(engine) is nint p && p != 0)
            {
                names.Add(path);
                // --dump-source: the exact OpenCL source each built engine compiled (for ptxas/PTX probes).
                if (dumpPrefix is not null && type.GetField("programSourceFactory", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(engine) is Func<string> source)
                    File.WriteAllText(dumpPrefix + "." + path.Replace('/', '_') + ".cl", source());
            }
            foreach (var f in type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance))
            {
                var value = f.GetValue(engine);
                if (value is OpenClMandelbulb child) Walk(child, path + "/" + f.Name.Replace("Engine", ""));
                else if (value is System.Collections.IDictionary map) foreach (var v in map.Values) if (v is OpenClMandelbulb c2) Walk(c2, path + "/" + f.Name);
            }
        }
        Walk(root, "root");
        return string.Join(" ; ", names);
    }

    static string FindExamplesRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "mandelhopper", "vendor", "mandelbulber2", "mandelbulber2", "deploy", "share", "mandelbulber2", "examples");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("Pinned Mandelbulber examples folder not found above " + AppContext.BaseDirectory);
    }

    static string Line(Result r) => !r.Ok ? $"{r.Label,-14} FAILED {r.Error}"
        : $"{r.Label,-14} init {r.InitMs / 1000,7:F1} s ({(r.CacheHit ? "cache" : "source build")}), first {r.FirstMs / 1000,7:F2} s, settled {r.SettledMs / 1000,7:F2} s{(r.Parity is null ? "" : $", {r.Parity}{(r.DifferingPixels > 0 ? $" {r.DifferingPixels} px max {r.MaxChannelDifference:G3}" : "")}")}";

    static void WriteMarkdown(string path, string device, bool cold, int width, int height, string? compare, List<Result> results)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# PerfChecks {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        sb.AppendLine($"{device}; {width}x{height}; {(cold ? "cold (program + driver caches disabled)" : "cached")}{(compare is null ? "" : $"; compared with `{compare}`")}");
        sb.AppendLine();
        sb.AppendLine("| example | size | program init (s) | first render (s) | settled render (s) | parity | engines |");
        sb.AppendLine("|---|---|---:|---:|---:|---|---|");
        foreach (var r in results)
            sb.AppendLine(r.Ok
                ? $"| {r.Label} | {r.Width}x{r.Height} | {r.InitMs / 1000:F1}{(r.CacheHit ? " (cache)" : "")} | {r.FirstMs / 1000:F2} | {r.SettledMs / 1000:F2} | {r.Parity ?? "—"}{(r.DifferingPixels > 0 ? $" ({r.DifferingPixels} px, max {r.MaxChannelDifference:G3})" : "")} | {r.Engines} |"
                : $"| {r.Label} | {r.Width}x{r.Height} | FAILED: {r.Error} | | | | |");
        File.WriteAllText(path, sb.ToString());
    }
}
