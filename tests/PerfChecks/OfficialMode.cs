// SPDX-License-Identifier: GPL-3.0-or-later
// PerfChecks --engine official: the official Mandelbulber 2.34 kernel path
// (OfficialKernelRenderer, docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md phase 2).
//
//   PerfChecks --engine official --out <dir> [--suite suite.txt] [--only labels] [--cold]
//              [--official <folder with <label>.png from mandelbulber2>] [--samples N] [--job-multiplier N]
//              [--camera-roundtrip]   (render with the imported RayCamera as camera override, phase 3 check)
//   PerfChecks --engine official --camera-check --out <dir> [--width 330 --height 181]   (see CameraCheck.cs)
//
// For each example: upstream host preparation, first render (compile or cache load), settled
// render, saved as <label>.bin (8 floats/pixel) and <label>.png. With --official, the PNG is
// compared with the original's PNG; to separate real differences from the per-tile random seed
// jitter of the original, a second render with another seed base is compared as well:
// "與原版一致" when the difference to the original is no larger than the seed-only difference.
using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    sealed record OfficialResult(string Label, string Example, bool Ok, string? Error, int Width, int Height,
        double PrepareMs, double FirstMs, double SettledMs, double BuildMs, bool CacheHit, int Samples, int Dispatches, string StopReason,
        string? Parity, double MeanDiff, double Over16Percent, double SeedMeanDiff, double SeedOver16Percent);

    static bool cameraRoundTrip;

    static int OfficialMain(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Arg(string name, string? fallback = null) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback ?? throw new ArgumentException("缺少參數 " + name); }
        bool cold = args.Contains("--cold");
        string output = Path.GetFullPath(Arg("--out"));
        string suite = Arg("--suite", Path.Combine(AppContext.BaseDirectory, "suite.txt"));
        string? official = args.Contains("--official") ? Path.GetFullPath(Arg("--official")) : null;
        int maxSamples = int.Parse(Arg("--samples", "0"));
        int jobSizeMultiplier = int.Parse(Arg("--job-multiplier", "0")); // 0 = scene/upstream setting
        cameraRoundTrip = args.Contains("--camera-roundtrip");
        var only = args.Contains("--only") ? Arg("--only").Split(',').ToHashSet() : null;
        string root = FindExamplesRoot();
        Directory.CreateDirectory(output);

        var device = OpenClMandelbulb.EnumerateGpuDevices().FirstOrDefault(d => d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("找不到 NVIDIA OpenCL 裝置；這組測試只在 NVIDIA 上執行。");
        Console.WriteLine($"裝置 {device.Name}；{(cold ? "冷編譯（停用程式與驅動快取）" : "使用快取")}；原版 kernel 路徑；主機合約 {OfficialKernelRenderer.HostContract}");
        using var renderer = new OfficialKernelRenderer(device);
        if (args.Contains("--camera-check")) return CameraCheckMain(args, renderer, root, suite, only, output);
        if (args.Contains("--capture-check")) return CaptureCheckMain(args, renderer, output);
        if (args.Contains("--probe")) return ProbeMain(args, renderer);
        if (args.Contains("--world-check")) return WorldCheckMain(args, renderer);
        if (args.Contains("--table-pairs")) return TablePairsMain(args, renderer, output, device);
        var results = new List<OfficialResult>();
        foreach (var line in File.ReadAllLines(suite))
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split('\t');
            string label = parts[0], example = parts[1];
            if (only is not null && !only.Contains(label)) continue;
            int w = 1321, h = 725;
            if (parts.Length > 2 && parts[2].Split('x') is [var ws, var hs]) { w = int.Parse(ws); h = int.Parse(hs); }
            OfficialResult r;
            try { r = RunOfficial(renderer, label, Path.Combine(root, example), example, w, h, output, official, maxSamples, jobSizeMultiplier); }
            catch (Exception e) { r = new(label, example, false, e.GetType().Name + "：" + e.Message.Split('\n')[0], w, h, 0, 0, 0, 0, false, 0, 0, "", null, 0, 0, 0, 0); }
            results.Add(r);
            Console.WriteLine(!r.Ok ? $"{r.Label,-14} 失敗 {r.Error}" :
                $"{r.Label,-14} 準備 {r.PrepareMs,6:0} ms，編譯 {r.BuildMs / 1000,5:0.0} 秒{(r.CacheHit ? "（快取）" : "")}，首張 {r.FirstMs / 1000,6:0.00} 秒，靜止 {r.SettledMs / 1000,6:0.00} 秒，取樣 {r.Samples}（{r.StopReason}）" +
                (r.Parity is null ? "" : $"，{r.Parity}：平均差 {r.MeanDiff:0.000}（換種子 {r.SeedMeanDiff:0.000}），差>16 {r.Over16Percent:0.00}%（換種子 {r.SeedOver16Percent:0.00}%）"));
            File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(new { device = device.Name, cold, engine = "official-2.34", contract = OfficialKernelRenderer.HostContract, created = DateTime.Now, results }, new JsonSerializerOptions { WriteIndented = true }));
        }
        var md = new StringBuilder();
        md.AppendLine($"# PerfChecks 原版 kernel 路徑 {DateTime.Now:yyyy-MM-dd HH:mm}").AppendLine().AppendLine($"{device.Name}；{(cold ? "冷編譯" : "使用快取")}").AppendLine();
        md.AppendLine("| 範例 | 尺寸 | 主機準備 | 編譯 | 首張 | 靜止 | 取樣 | 與原版比對 | 平均差（換種子） | 差>16（換種子） |").AppendLine("|---|---|---:|---:|---:|---:|---:|---|---:|---:|");
        foreach (var r in results)
            md.AppendLine(!r.Ok ? $"| {r.Label} | {r.Width}x{r.Height} | 失敗：{r.Error} |||||||| " :
                $"| {r.Label} | {r.Width}x{r.Height} | {r.PrepareMs:0} ms | {r.BuildMs / 1000:0.0} 秒{(r.CacheHit ? "（快取）" : "")} | {r.FirstMs / 1000:0.00} 秒 | {r.SettledMs / 1000:0.00} 秒 | {r.Samples} | {r.Parity ?? "—"} | {r.MeanDiff:0.000}（{r.SeedMeanDiff:0.000}） | {r.Over16Percent:0.00}%（{r.SeedOver16Percent:0.00}%） |");
        File.WriteAllText(Path.Combine(output, "summary.md"), md.ToString());
        return results.All(r => r.Ok) && results.All(r => r.Parity is null || r.Parity == "與原版一致") ? 0 : 1;
    }

    static OfficialResult RunOfficial(OfficialKernelRenderer renderer, string label, string path, string example, int width, int height, string output, string? official, int maxSamples, int jobSizeMultiplier)
    {
        // World coordinates come from the upstream optional channels (pixel.world); image unchanged.
        var document = FractDocument.Read(path).Set("main_parameters", "optional_image_channels_enabled", "true");
        // phase B: the official path is prepared from the complete upstream parameter table of the document
        var source = new OfficialSceneSource(document);
        OfficialKernelCamera? cameraOverride = null;
        if (cameraRoundTrip)
        {
            // phase 3 check: official camera -> Mandelhopper RayCamera (the .fract import) -> official camera
            var imported = FractScenes.Read(document);
            if (imported.Camera is null) throw new InvalidOperationException("匯入後沒有相機");
            var camera = TiledCapture.FitCamera(imported.Camera, width, height);
            cameraOverride = OfficialKernelCamera.FromRayCamera(camera, OfficialKernelRenderer.Parameters(source), out string? why) ?? throw new InvalidOperationException("相機無法寫回原版參數：" + why);
        }
        var clock = Stopwatch.StartNew();
        using var scene = OfficialKernelRenderer.Prepare(source, width, height, cameraOverride);
        double prepare = clock.Elapsed.TotalMilliseconds;
        var options = new OfficialKernelRenderOptions { MaximumSamples = maxSamples, JobSizeMultiplier = jobSizeMultiplier };
        clock.Restart();
        var (_, firstStats) = renderer.Render(scene, options);
        double first = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        var (frame, stats) = renderer.Render(scene, options);
        double settled = clock.Elapsed.TotalMilliseconds;

        var bytes = new byte[frame.Pixels.Length * 4]; Buffer.BlockCopy(frame.Pixels, 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(Path.Combine(output, label + ".bin"), bytes);
        var rgb = Rgb8(frame); OfficialPng.Write(Path.Combine(output, label + ".png"), width, height, rgb);
        File.WriteAllText(Path.Combine(output, label + ".options.txt"), scene.Options);

        string? parity = null; double mean = 0, over = 0, seedMean = 0, seedOver = 0;
        string reference = official is null ? "" : Path.Combine(official, label + ".png");
        if (official is not null && File.Exists(reference))
        {
            var (ow, oh, orgb) = OfficialPng.Read(reference);
            if (ow != width || oh != height) parity = $"尺寸不同（原版 {ow}x{oh}）";
            else
            {
                (mean, over) = Diff(rgb, orgb);
                var (seedFrame, _) = renderer.Render(scene, options with { SeedBase = 7919 });
                (seedMean, seedOver) = Diff(rgb, Rgb8(seedFrame));
                parity = mean <= seedMean * 1.25 + 0.05 && over <= seedOver * 1.25 + 0.05 ? "與原版一致" : "與原版有差異";
                OfficialPng.Write(Path.Combine(output, label + ".diff.png"), width, height, Heat(rgb, orgb));
            }
        }
        else if (official is not null) parity = "沒有原版參考圖";
        return new(label, example, true, null, width, height, prepare, first, settled, firstStats.BuildMilliseconds, firstStats.ProgramCacheHit, stats.Samples, stats.Dispatches, stats.StopReason, parity, mean, over, seedMean, seedOver);
    }

    static byte[] Rgb8(RenderFrame f)
    {
        int n = f.Width * f.Height; var rgb = new byte[n * 3];
        // cImage 16-bit result >> 8, as the original's 8-bit PNG export
        for (int i = 0; i < n; i++) for (int c = 0; c < 3; c++) rgb[i * 3 + c] = (byte)(((int)Math.Round(f.Pixels[i * 8 + c] * 65535f)) >> 8);
        return rgb;
    }

    static (double Mean, double Over16Percent) Diff(byte[] a, byte[] b)
    {
        long sum = 0, over = 0; int n = a.Length / 3;
        for (int i = 0; i < n; i++) { int d = 0; for (int c = 0; c < 3; c++) d = Math.Max(d, Math.Abs(a[i * 3 + c] - b[i * 3 + c])); sum += d; if (d > 16) over++; }
        return ((double)sum / n, 100.0 * over / n);
    }

    static byte[] Heat(byte[] a, byte[] b)
    {
        var heat = new byte[a.Length];
        for (int i = 0; i < a.Length / 3; i++) { int d = 0; for (int c = 0; c < 3; c++) d = Math.Max(d, Math.Abs(a[i * 3 + c] - b[i * 3 + c])); heat[i * 3] = (byte)Math.Min(255, d * 8); heat[i * 3 + 1] = (byte)(a[i * 3 + 1] / 4); heat[i * 3 + 2] = (byte)(a[i * 3 + 2] / 4); }
        return heat;
    }
}

static class OfficialPng
{
    static readonly uint[] crcTable = Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();
    static uint Crc(byte[] d) { uint c = 0xFFFFFFFF; foreach (var b in d) c = crcTable[(c ^ b) & 0xFF] ^ (c >> 8); return c ^ 0xFFFFFFFF; }
    static byte[] Be(int v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
    static void Chunk(Stream s, string type, byte[] data) { s.Write(Be(data.Length)); var td = Encoding.ASCII.GetBytes(type).Concat(data).ToArray(); s.Write(td); s.Write(Be((int)Crc(td))); }
    public static void Write(string path, int w, int h, byte[] rgb)
    {
        using var f = File.Create(path); f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        Chunk(f, "IHDR", Be(w).Concat(Be(h)).Concat(new byte[] { 8, 2, 0, 0, 0 }).ToArray());
        var raw = new MemoryStream(); for (int y = 0; y < h; y++) { raw.WriteByte(0); raw.Write(rgb, y * w * 3, w * 3); }
        var z = new MemoryStream(); using (var zs = new ZLibStream(z, CompressionLevel.Fastest, true)) raw.WriteTo(zs);
        Chunk(f, "IDAT", z.ToArray()); Chunk(f, "IEND", Array.Empty<byte>());
    }
    public static (int w, int h, byte[] rgb) Read(string path)
    {
        var d = File.ReadAllBytes(path); int p = 8, w = 0, h = 0, depth = 0, type = 0; var idat = new MemoryStream();
        while (p < d.Length)
        {
            int len = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; string t = Encoding.ASCII.GetString(d, p + 4, 4);
            if (t == "IHDR") { w = (d[p + 8] << 24) | (d[p + 9] << 16) | (d[p + 10] << 8) | d[p + 11]; h = (d[p + 12] << 24) | (d[p + 13] << 16) | (d[p + 14] << 8) | d[p + 15]; depth = d[p + 16]; type = d[p + 17]; }
            else if (t == "IDAT") idat.Write(d, p + 8, len); else if (t == "IEND") break;
            p += 12 + len;
        }
        int channels = type switch { 2 => 3, 6 => 4, 0 => 1, 4 => 2, _ => throw new NotSupportedException("不支援的 PNG 類型 " + type) }, bpp = channels * depth / 8, stride = w * bpp;
        idat.Position = 0; var raw = new MemoryStream(); using (var zs = new ZLibStream(idat, CompressionMode.Decompress)) zs.CopyTo(raw); var r = raw.ToArray();
        var img = new byte[h * stride]; var prev = new byte[stride];
        for (int y = 0; y < h; y++)
        {
            int f = r[y * (stride + 1)]; var line = new byte[stride]; Array.Copy(r, y * (stride + 1) + 1, line, 0, stride);
            for (int x = 0; x < stride; x++) { int a = x >= bpp ? line[x - bpp] : 0, b = prev[x], c = x >= bpp ? prev[x - bpp] : 0; int pr = f switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => Paeth(a, b, c), _ => 0 }; line[x] = (byte)(line[x] + pr); }
            Array.Copy(line, 0, img, y * stride, stride); prev = line;
        }
        var rgb = new byte[w * h * 3];
        for (int i = 0; i < w * h; i++) for (int ch = 0; ch < 3; ch++) { int src = channels >= 3 ? ch : 0; rgb[i * 3 + ch] = depth == 16 ? img[i * bpp + src * 2] : img[i * bpp + src]; }
        return (w, h, rgb);
        static int Paeth(int a, int b, int c) { int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c); return pa <= pb && pa <= pc ? a : pb <= pc ? b : c; }
    }
}
