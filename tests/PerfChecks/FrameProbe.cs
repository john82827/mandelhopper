// SPDX-License-Identifier: GPL-3.0-or-later
// PerfChecks --engine official --probe <file.fract> [--set section/key=value ...]
// 診斷原版畫格的通道（alpha、深度、世界座標）：分成「背景」（深度很大或非有限）與「碎形」兩群統計。
using System.Globalization;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;

static partial class PerfChecks
{
    static int ProbeMain(string[] args, OfficialKernelRenderer renderer)
    {
        string file = Path.GetFullPath(args[Array.IndexOf(args, "--probe") + 1]);
        var table = OfficialKernelRenderer.DecodeParameters(File.ReadAllText(file));
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "--set")
            {
                var (path, value) = (args[i + 1][..args[i + 1].IndexOf('=')], args[i + 1][(args[i + 1].IndexOf('=') + 1)..]);
                table = table.SetOrAdd(path[..path.IndexOf('/')], path[(path.IndexOf('/') + 1)..], value);
            }
        using var scene = OfficialKernelRenderer.Prepare(table, 160, 90);
        var (frame, _) = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = 1 });
        int n = frame.Width * frame.Height;
        var groups = new Dictionary<string, List<int>> { ["背景"] = new(), ["碎形"] = new() };
        float far = float.Parse(table.Get("main_parameters", "view_distance_max") ?? "50", CultureInfo.InvariantCulture);
        for (int i = 0; i < n; i++) { float z = frame.Pixels[i * 8 + 4]; groups[!float.IsFinite(z) || z >= far * 0.99f ? "背景" : "碎形"].Add(i); }
        Console.WriteLine($"{Path.GetFileName(file)}；alpha_enabled={table.Get("main_parameters", "alpha_enabled")}；view_distance_max={far}");
        foreach (var (name, idx) in groups)
        {
            if (idx.Count == 0) { Console.WriteLine($"  {name}：0 個像素"); continue; }
            float A(int i, int c) => frame.Pixels[i * 8 + c];
            int worldFinite = idx.Count(i => A(i, 5) != 0 || A(i, 6) != 0 || A(i, 7) != 0);
            Console.WriteLine($"  {name}：{idx.Count} 個像素；alpha {idx.Min(i => A(i, 3)):0.###}..{idx.Max(i => A(i, 3)):0.###}（平均 {idx.Average(i => A(i, 3)):0.###}）；" +
                $"深度 {idx.Min(i => A(i, 4)):G4}..{idx.Max(i => A(i, 4)):G4}；世界座標非零 {worldFinite}；樣本 ({A(idx[idx.Count / 2], 5):G4}, {A(idx[idx.Count / 2], 6):G4}, {A(idx[idx.Count / 2], 7):G4})");
        }
        return 0;
    }
}

static partial class PerfChecks
{
    /// <summary>PerfChecks --engine official --world-check <file.fract>：兩個相機（繞目標轉 8°）各自以「相機＋視線×深度」重建世界座標，
    /// 把 A 的點投影到 B 的像素，比較兩次重建的位置（與 OfficialViewportSession.WithWorldFromDepth 相同公式）。</summary>
    static int WorldCheckMain(string[] args, OfficialKernelRenderer renderer)
    {
        string file = Path.GetFullPath(args[Array.IndexOf(args, "--world-check") + 1]);
        var table = OfficialKernelRenderer.DecodeParameters(File.ReadAllText(file));
        Vector4d V(string key) { var a = table.Get("main_parameters", key)!.Split(' ').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); return new(a[0], a[1], a[2]); }
        var target = V("target");
        const int w = 240, h = 135;
        RayCamera Cam(Vector4d eye)
        {
            double fx = target.X - eye.X, fy = target.Y - eye.Y, fz = target.Z - eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fl; fy /= fl; fz /= fl;
            double rx = fy * 1 - fz * 0, ry = fz * 0 - fx * 1, rz = 0; double rl = Math.Sqrt(rx * rx + ry * ry + rz * rz); rx /= rl; ry /= rl; rz /= rl; // forward × Z
            double ux = ry * fz - rz * fy, uy = rz * fx - rx * fz, uz = rx * fy - ry * fx;
            double s = 0.45;
            return new RayCamera(eye, new(fx, fy, fz), new(ux, uy, uz), new(rx, ry, rz), 1, -s * w / h, s * w / h, -s, s, true);
        }
        var eyeA = V("camera");
        double ang = 8 * Math.PI / 180, ox = eyeA.X - target.X, oy = eyeA.Y - target.Y;
        var eyeB = new Vector4d(target.X + ox * Math.Cos(ang) - oy * Math.Sin(ang), target.Y + ox * Math.Sin(ang) + oy * Math.Cos(ang), eyeA.Z);
        (float[] World, float[] Depth) Render(RayCamera c)
        {
            var mapped = OfficialKernelCamera.FromRayCamera(c, table, out string? why) ?? throw new InvalidOperationException(why);
            using var scene = OfficialKernelRenderer.Prepare(table, w, h, mapped);
            var (f, _) = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = 1 });
            var world = new float[w * h * 3]; var depth = new float[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; float d = f.Pixels[i * 8 + 4]; depth[i] = d;
                    double u = c.Left + (x + 0.5) / w * (c.RightExtent - c.Left), v = c.Top - (y + 0.5) / h * (c.Top - c.Bottom);
                    double dx = c.Forward.X + c.Right.X * u + c.Up.X * v, dy = c.Forward.Y + c.Right.Y * u + c.Up.Y * v, dz = c.Forward.Z + c.Right.Z * u + c.Up.Z * v, l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    world[i * 3] = (float)(c.Eye.X + dx / l * d); world[i * 3 + 1] = (float)(c.Eye.Y + dy / l * d); world[i * 3 + 2] = (float)(c.Eye.Z + dz / l * d);
                }
            return (world, depth);
        }
        var ca = Cam(eyeA); var cb = Cam(eyeB);
        var a = Render(ca); var b = Render(cb);
        var errors = new List<double>(); var rel = new List<double>();
        for (int i = 0; i < w * h; i++)
        {
            if (!(a.Depth[i] < 1e19f)) continue;
            double px = a.World[i * 3] - cb.Eye.X, py = a.World[i * 3 + 1] - cb.Eye.Y, pz = a.World[i * 3 + 2] - cb.Eye.Z;
            double fwd = px * cb.Forward.X + py * cb.Forward.Y + pz * cb.Forward.Z; if (fwd <= 0) continue;
            double u = (px * cb.Right.X + py * cb.Right.Y + pz * cb.Right.Z) / fwd, v = (px * cb.Up.X + py * cb.Up.Y + pz * cb.Up.Z) / fwd;
            int x = (int)Math.Floor((u - cb.Left) / (cb.RightExtent - cb.Left) * w), y = (int)Math.Floor((cb.Top - v) / (cb.Top - cb.Bottom) * h);
            if (x < 0 || y < 0 || x >= w || y >= h) continue;
            int j = y * w + x; if (!(b.Depth[j] < 1e19f)) continue;
            double dist = Math.Sqrt(px * px + py * py + pz * pz);
            if (Math.Abs(dist - b.Depth[j]) > 0.05 * dist) continue; // 被遮擋
            double ex = a.World[i * 3] - b.World[j * 3], ey = a.World[i * 3 + 1] - b.World[j * 3 + 1], ez = a.World[i * 3 + 2] - b.World[j * 3 + 2];
            double e = Math.Sqrt(ex * ex + ey * ey + ez * ez); errors.Add(e); rel.Add(e / dist);
        }
        errors.Sort(); rel.Sort();
        double pixelFootprint = 2 * 0.45 / h; // 每像素的視角斜率
        Console.WriteLine($"{Path.GetFileName(file)}：對到 {errors.Count} 個像素；位置差 中位數 {errors[errors.Count / 2]:G3}、90% {errors[(int)(errors.Count * .9)]:G3}；" +
            $"相對距離 中位數 {rel[rel.Count / 2]:G3}（一個像素的視角約 {pixelFootprint:G3}）");
        return 0;
    }
}
