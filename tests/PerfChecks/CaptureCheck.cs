// SPDX-License-Identifier: GPL-3.0-or-later
// PerfChecks --engine official --capture-check <table.fract> --out <dir> [--width 960 --height 540]
// Preset Capture（Engine=Auto）的離線檢查：與 Capture 相同的路徑——RayCamera → OfficialKernelCamera → 原版 kernel（表中的
// Monte Carlo 取樣）→ 深度重建世界座標 → CaptureOutput.Write（PNG 與 Render Data）。印出時間、取樣數與編譯時間。
using System.Diagnostics;
using System.Globalization;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    static int CaptureCheckMain(string[] args, OfficialKernelRenderer renderer, string output)
    {
        string Arg(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string file = Path.GetFullPath(Arg("--capture-check", ""));
        int w = int.Parse(Arg("--width", "960")), h = int.Parse(Arg("--height", "540"));
        Directory.CreateDirectory(output);
        var table = OfficialKernelRenderer.DecodeParameters(File.ReadAllText(file));
        Vector4d V(string key) { var a = table.Get("main_parameters", key)!.Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); return new(a[0], a[1], a[2]); }
        var target = V("target"); var eye = V("camera");
        double fx = target.X - eye.X, fy = target.Y - eye.Y, fz = target.Z - eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fl; fy /= fl; fz /= fl;
        double rx = fy, ry = -fx, rl = Math.Sqrt(rx * rx + ry * ry); rx /= rl; ry /= rl;
        double ux = ry * fz, uy = -rx * fz, uz = rx * fy - ry * fx;
        double s = 0.45;
        var camera = new RayCamera(eye, new(fx, fy, fz), new(ux, uy, uz), new(rx, ry, 0), 1, -s * w / h, s * w / h, -s, s, true);
        var mapped = OfficialKernelCamera.FromRayCamera(camera, table, out string? why) ?? throw new InvalidOperationException("相機無法表達：" + why);
        var clock = Stopwatch.StartNew();
        using var scene = OfficialKernelRenderer.Prepare(table, w, h, mapped);
        double prepare = clock.Elapsed.TotalSeconds;
        long lastDone = 0, lastTotal = 0; string lastPhase = "";
        var (frame, stats) = renderer.Render(scene, new OfficialKernelRenderOptions { Work = (done, total, phase) => { lastDone = done; lastTotal = total; lastPhase = phase; } });
        double render = clock.Elapsed.TotalSeconds - prepare;
        // 世界座標：與 OfficialViewportSession.WithWorldFromDepth 相同
        var p = frame.Pixels;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int k = (y * w + x) * 8; float d = p[k + 4];
                if (!float.IsFinite(d) || d <= 0 || d >= 1e19f) { p[k + 5] = p[k + 6] = p[k + 7] = float.NaN; }
                else
                {
                    double u = camera.Left + (x + 0.5) / w * (camera.RightExtent - camera.Left), v = camera.Top - (y + 0.5) / h * (camera.Top - camera.Bottom);
                    double dx = camera.Forward.X + camera.Right.X * u + camera.Up.X * v, dy = camera.Forward.Y + camera.Right.Y * u + camera.Up.Y * v, dz = camera.Forward.Z + camera.Right.Z * u + camera.Up.Z * v, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    p[k + 5] = (float)(eye.X + dx / l * d); p[k + 6] = (float)(eye.Y + dy / l * d); p[k + 7] = (float)(eye.Z + dz / l * d);
                }
                p[k + 3] = 1;
            }
        var result = CaptureOutput.Write(frame, camera, "Meters", Path.Combine(output, Path.GetFileNameWithoutExtension(file) + ".png"), true);
        int hits = 0; for (int i = 0; i < w * h; i++) if (float.IsFinite(p[i * 8 + 5])) hits++;
        Console.WriteLine($"{Path.GetFileName(file)}：{w}x{h}，準備 {prepare:0.0} 秒，渲染 {render:0.0} 秒，取樣 {stats.Samples}，" + (stats.ProgramCacheHit ? "程式快取命中" : $"編譯 {stats.BuildMilliseconds / 1000:0.0} 秒")
            + $"；最後進度 {lastDone}/{lastTotal} {lastPhase}；表面像素 {hits}；PNG {result.PngPath}；Render Data {(result.Data is null ? "無" : result.Data.Frame.Width + "x" + result.Data.Frame.Height)}");
        return 0;
    }
}
