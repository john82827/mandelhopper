// SPDX-License-Identifier: GPL-3.0-or-later
// PerfChecks --engine official --camera-check --out <dir> [--only labels] [--width 330 --height 181]
//
// Phase 3 check (docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md): renders every suite example with the
// camera override of OfficialKernelRenderer.Prepare, once with the imported camera and once with a
// moved/rotated/rolled camera, and checks that each hit point the official kernel returns lies on
// the ray OfficialKernelCamera.ExpectedDirection predicts for that pixel. Error is reported in
// pixels (angle / angular pixel size). NVIDIA only.
using System.Text;
using System.Text.Json;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    sealed record CameraCheckResult(string Label, string Variant, bool Ok, string? Error, int Hits, double MedianPixels, double P99Pixels, double MaxPixels);

    static int CameraCheckMain(string[] args, OfficialKernelRenderer renderer, string root, string suite, HashSet<string>? only, string output)
    {
        string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        int width = int.Parse(Arg("--width", "330")), height = int.Parse(Arg("--height", "181"));
        var results = new List<CameraCheckResult>();
        foreach (var line in File.ReadAllLines(suite))
        {
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var parts = line.Split('\t');
            string label = parts[0], example = parts[1];
            if (only is not null && !only.Contains(label)) continue;
            foreach (string variant in new[] { "匯入相機", "移動旋轉" })
            {
                CameraCheckResult r;
                try { r = CheckCamera(renderer, label, variant, Path.Combine(root, example), width, height); }
                catch (Exception e) { r = new(label, variant, false, e.GetType().Name + "：" + e.Message.Split('\n')[0], 0, 0, 0, 0); }
                results.Add(r);
                Console.WriteLine(!r.Ok ? $"{r.Label,-14} {r.Variant} 失敗 {r.Error}" :
                    r.Hits == 0 ? $"{r.Label,-14} {r.Variant} 略過：{r.Error}" :
                    $"{r.Label,-14} {r.Variant} 命中 {r.Hits}，射線誤差 中位數 {r.MedianPixels:0.000} 像素，p99 {r.P99Pixels:0.000}，最大 {r.MaxPixels:0.000}{(r.Error is null ? "" : "；" + r.Error)}");
                File.WriteAllText(Path.Combine(output, "camera-check.json"), JsonSerializer.Serialize(new { width, height, created = DateTime.Now, contract = OfficialKernelRenderer.HostContract, results }, new JsonSerializerOptions { WriteIndented = true }));
            }
        }
        var md = new StringBuilder($"# 原版 kernel 相機覆寫檢查 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n{width}x{height}；命中點到預期射線的角度誤差（以像素計）\n\n| 範例 | 相機 | 結果 | 命中 | 中位數 | p99 | 最大 |\n|---|---|---|---:|---:|---:|---:|\n");
        foreach (var r in results)
            md.Append(r.Ok ? $"| {r.Label} | {r.Variant} | {(r.Hits == 0 ? "略過：" + r.Error : r.Error is null ? "通過" : "通過；" + r.Error)} | {r.Hits} | {r.MedianPixels:0.000} | {r.P99Pixels:0.000} | {r.MaxPixels:0.000} |\n" : $"| {r.Label} | {r.Variant} | 失敗：{r.Error} |||||\n");
        File.WriteAllText(Path.Combine(output, "camera-check.md"), md.ToString());
        return results.All(r => r.Ok) ? 0 : 1;
    }

    static CameraCheckResult CheckCamera(OfficialKernelRenderer renderer, string label, string variant, string path, int width, int height)
    {
        // Depth of field moves ray origins; turn it off so every example checks the bare camera.
        var document = FractDocument.Read(path).Set("main_parameters", "optional_image_channels_enabled", "true")
            .Set("main_parameters", "DOF_enabled", "false").Set("main_parameters", "DOF_monte_carlo", "false");
        var imported = FractScenes.Read(document).Camera ?? throw new InvalidOperationException("匯入後沒有相機");
        var camera = TiledCapture.FitCamera(imported, width, height);
        if (variant != "匯入相機") camera = Moved(camera);
        var mapped = OfficialKernelCamera.FromRayCamera(camera, document, out string? why) ?? throw new InvalidOperationException("相機無法對應：" + why);
        using var scene = OfficialKernelRenderer.Prepare(document.Text, width, height, mapped);
        if (scene.DepthOfField) return new(label, variant, true, "景深會移動射線起點，略過", 0, 0, 0, 0);
        var (frame, _) = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = 1 });
        double pixelAngle = Math.Atan((camera.Top - camera.Bottom) / camera.Near / height);
        var errors = new List<double>();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int k = (y * width + x) * 8;
                float alpha = frame.Pixels[k + 3], z = frame.Pixels[k + 4];
                if (!(alpha > 0) || !float.IsFinite(z) || z <= 0 || z > 1e10f) continue;
                var world = new Vector4d(frame.Pixels[k + 5], frame.Pixels[k + 6], frame.Pixels[k + 7]);
                var offset = world - camera.Eye;
                if (offset.Length < 1e-9) continue;
                double cos = Math.Clamp(Vector4d.Dot(offset.Unit, OfficialKernelCamera.ExpectedDirection(camera, width, height, x, y)), -1, 1);
                errors.Add(Math.Acos(cos) / pixelAngle);
            }
        if (errors.Count == 0) return new(label, variant, false, "沒有命中點", 0, 0, 0, 0);
        errors.Sort();
        double P(double q) => errors[Math.Min(errors.Count - 1, (int)(q * errors.Count))];
        bool ok = errors[^1] < 0.5;
        return new(label, variant, ok, ok ? null : $"射線誤差過大（p99 {P(0.99):0.000}，最大 {errors[^1]:0.000} 像素）", errors.Count, P(0.5), P(0.99), errors[^1]);
    }

    /// <summary>Moves the eye back 10 % of the view, yaws 20°, pitches 10° and rolls 15°.</summary>
    static RayCamera Moved(RayCamera c)
    {
        static Vector4d Rotate(Vector4d v, Vector4d axis, double degrees)
        {
            double a = degrees * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            return v * cos + Vector4d.Cross(axis, v) * sin + axis * (Vector4d.Dot(axis, v) * (1 - cos));
        }
        var worldZ = new Vector4d(0, 0, 1);
        Vector4d f = c.Forward, u = c.Up, r = c.Right;
        (f, u, r) = (Rotate(f, worldZ, 20), Rotate(u, worldZ, 20), Rotate(r, worldZ, 20));
        (f, u) = (Rotate(f, r, 10), Rotate(u, r, 10));
        (u, r) = (Rotate(u, f, 15), Rotate(r, f, 15));
        var eye = c.Eye - c.Forward * 0.1;
        return c with { Eye = eye, Forward = f.Unit, Up = u.Unit, Right = r.Unit };
    }
}
