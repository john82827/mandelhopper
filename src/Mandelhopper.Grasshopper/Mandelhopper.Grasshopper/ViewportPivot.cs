// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Mandelhopper.Core;
using Rhino;

namespace Mandelhopper.Grasshopper;

/// <summary>
/// Preview 畫出一格後，把「畫面中心看到的表面」沿視線的距離發布出來；Viewport Sync 沒接 Target 時用它當 Rhino 的旋轉中心
/// （0.3.77-beta.26）。中心附近沒有命中時取整張命中深度的中位數；完全沒命中就不發布。
/// 無限重複的場景自然會選到正在看的那一組，不需要知道重複週期。
/// </summary>
internal static class ViewportPivot
{
    /// <summary>在 UI 執行緒上觸發：（這一格的相機, 沿 Forward 的距離）。</summary>
    internal static event Action<RayCamera, double>? Published;

    /// <param name="frame">每像素 8 個浮點數：RGB、alpha、深度、世界 XYZ。</param>
    /// <param name="depthAlongRay">true：深度是沿正規化視線的距離（原版 kernel，世界座標可能未輸出）；false：用世界 XYZ（Mandelhopper 引擎）。</param>
    internal static void Publish(RenderFrame frame, RayCamera camera, bool depthAlongRay)
    {
        // 右鍵旋轉以游標下的表面為中心（beta.27）：保存這一格每個像素沿視線的距離
        try { if (Snapshot(frame, camera, depthAlongRay) is { } snapshot) { Latest = snapshot; RhinoApp.InvokeOnUiThread((Action)ViewportOrbit.Ensure); } } catch { }
        double? along;
        try { along = Along(frame, camera, depthAlongRay); } catch { return; }
        if (along is not { } d || Published is null) return;
        RhinoApp.InvokeOnUiThread((Action)(() => Published?.Invoke(camera, d)));
    }

    /// <summary>一格 Preview 的深度：Distance 是眼睛沿該像素正規化視線到表面的距離，沒命中為 NaN（只保存透視相機）。</summary>
    internal sealed record DepthSnapshot(RayCamera Camera, int Width, int Height, float[] Distance);

    static volatile DepthSnapshot? latest;
    internal static DepthSnapshot? Latest { get => latest; set => latest = value; }

    internal static DepthSnapshot? Snapshot(RenderFrame f, RayCamera c, bool depthAlongRay)
    {
        int w = f.Width, h = f.Height;
        if (!c.Perspective || w < 1 || h < 1 || f.Pixels.Length != checked(w * h * 8)) return null;
        var distance = new float[w * h];
        for (int i = 0; i < distance.Length; i++)
        {
            int k = i * 8;
            float d = float.NaN;
            if (depthAlongRay)
            {
                float depth = f.Pixels[k + 4];
                if (float.IsFinite(depth) && depth > 0 && depth < 1e19f) d = depth;
            }
            else
            {
                float a = f.Pixels[k + 3], px = f.Pixels[k + 5], py = f.Pixels[k + 6], pz = f.Pixels[k + 7];
                if (float.IsFinite(a) && a > 0 && float.IsFinite(f.Pixels[k + 4]) && f.Pixels[k + 4] >= 0 && float.IsFinite(px) && float.IsFinite(py) && float.IsFinite(pz))
                {
                    double dx = px - c.Eye.X, dy = py - c.Eye.Y, dz = pz - c.Eye.Z, len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (double.IsFinite(len) && len > 0) d = (float)len;
                }
            }
            distance[i] = d;
        }
        return new DepthSnapshot(c, w, h, distance);
    }

    static double Dot(Vector4d a, Vector4d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    /// <summary>
    /// 游標視線 <paramref name="ray"/>（單位向量）看到的表面點。快照的相機必須就是目前視窗的相機（眼睛、前方、上方一致），
    /// 否則回傳 null。游標正下方沒命中時取半徑 max(2, min(w,h)/100) 像素內最近的命中；都沒有就回傳 null（沿用 Rhino 原本的旋轉中心）。
    /// </summary>
    internal static Vector4d? Pick(DepthSnapshot s, Vector4d eye, Vector4d forward, Vector4d up, Vector4d ray, double scale)
    {
        var c = s.Camera;
        if (!c.Perspective || !(scale > 0) || !double.IsFinite(scale)) return null;
        double tol = scale * 1e-6;
        if (Math.Abs(c.Eye.X - eye.X) > tol || Math.Abs(c.Eye.Y - eye.Y) > tol || Math.Abs(c.Eye.Z - eye.Z) > tol) return null;
        if (Dot(c.Forward, forward) < 1 - 1e-9 || Dot(c.Up, up) < 1 - 1e-9) return null;
        double f = Dot(ray, c.Forward);
        if (!(f > 0)) return null;
        int w = s.Width, h = s.Height;
        double sx = c.RightExtent - c.Left, sy = c.Top - c.Bottom;
        double u = Dot(ray, c.Right) / f * c.Near, v = Dot(ray, c.Up) / f * c.Near;
        double pxf = (u - c.Left) / sx * w - 0.5, pyf = (c.Top - v) / sy * h - 0.5;
        int radius = Math.Max(2, Math.Min(w, h) / 100);
        if (!double.IsFinite(pxf) || !double.IsFinite(pyf) || pxf < -radius || pyf < -radius || pxf > w - 1 + radius || pyf > h - 1 + radius) return null;
        int cx = (int)Math.Round(Math.Clamp(pxf, 0, w - 1)), cy = (int)Math.Round(Math.Clamp(pyf, 0, h - 1));
        double best = double.MaxValue; int bx = -1, by = -1;
        for (int y = Math.Max(0, cy - radius); y <= Math.Min(h - 1, cy + radius); y++)
            for (int x = Math.Max(0, cx - radius); x <= Math.Min(w - 1, cx + radius); x++)
            {
                double r2 = (x - pxf) * (x - pxf) + (y - pyf) * (y - pyf);
                if (r2 < best && float.IsFinite(s.Distance[y * w + x])) { best = r2; bx = x; by = y; }
            }
        if (bx < 0) return null;
        // 命中像素自己的視線方向 × 距離
        double pu = c.Left + (bx + 0.5) / w * sx, pv = c.Top - (by + 0.5) / h * sy;
        double dx = c.Forward.X * c.Near + c.Right.X * pu + c.Up.X * pv, dy = c.Forward.Y * c.Near + c.Right.Y * pu + c.Up.Y * pv, dz = c.Forward.Z * c.Near + c.Right.Z * pu + c.Up.Z * pv;
        double len = Math.Sqrt(dx * dx + dy * dy + dz * dz), d = s.Distance[by * w + bx];
        if (!(len > 0)) return null;
        return new Vector4d(c.Eye.X + dx / len * d, c.Eye.Y + dy / len * d, c.Eye.Z + dz / len * d);
    }

    /// <summary>
    /// 旋轉一步後的相機平移量：Rhino 把相機從 (loc0, 方向 X0/Y0/Z0) 轉成 (loc1, X1/Y1/Z1)；令旋轉 R = 新座標軸 × 舊座標軸ᵀ，
    /// 繞 <paramref name="pivot"/> 旋轉應得 pivot + R(loc0 − pivot)，回傳它與 loc1 的差。與 Rhino 實際繞哪一點轉無關。
    /// </summary>
    internal static Vector4d OrbitCorrection(Vector4d pivot, Vector4d loc0, Vector4d x0, Vector4d y0, Vector4d z0, Vector4d loc1, Vector4d x1, Vector4d y1, Vector4d z1)
    {
        var v = new Vector4d(loc0.X - pivot.X, loc0.Y - pivot.Y, loc0.Z - pivot.Z);
        double a = Dot(x0, v), b = Dot(y0, v), cc = Dot(z0, v);
        double rx = x1.X * a + y1.X * b + z1.X * cc, ry = x1.Y * a + y1.Y * b + z1.Y * cc, rz = x1.Z * a + y1.Z * b + z1.Z * cc;
        return new Vector4d(pivot.X + rx - loc1.X, pivot.Y + ry - loc1.Y, pivot.Z + rz - loc1.Z);
    }

    internal static double? Along(RenderFrame f, RayCamera c, bool depthAlongRay)
    {
        int w = f.Width, h = f.Height;
        if (w < 1 || h < 1 || f.Pixels.Length != checked(w * h * 8)) return null;
        double sx = c.RightExtent - c.Left, sy = c.Top - c.Bottom;
        double? AlongAt(int x, int y)
        {
            int k = (y * w + x) * 8;
            if (depthAlongRay)
            {
                float depth = f.Pixels[k + 4];
                if (!float.IsFinite(depth) || depth <= 0 || depth >= 1e19f) return null;
                if (!c.Perspective) return depth; // 正交：深度就是沿 Forward
                double u = c.Left + (x + 0.5) / w * sx, v = c.Top - (y + 0.5) / h * sy;
                double len = Math.Sqrt(c.Near * c.Near + u * u + v * v);
                return len > 0 ? depth * c.Near / len : null;
            }
            float a = f.Pixels[k + 3], px = f.Pixels[k + 5], py = f.Pixels[k + 6], pz = f.Pixels[k + 7];
            if (!(float.IsFinite(a) && a > 0 && float.IsFinite(f.Pixels[k + 4]) && f.Pixels[k + 4] >= 0 && float.IsFinite(px) && float.IsFinite(py) && float.IsFinite(pz))) return null;
            double along = (px - c.Eye.X) * c.Forward.X + (py - c.Eye.Y) * c.Forward.Y + (pz - c.Eye.Z) * c.Forward.Z;
            return double.IsFinite(along) && along > 0 ? along : null;
        }
        // 畫面中心：視窗 frustum 中心（u=v=0 的那條視線）對應的像素；frustum 不對稱時不是影像正中央
        double cxf = (0 - c.Left) / sx * w - 0.5, cyf = (c.Top - 0) / sy * h - 0.5;
        int cx = (int)Math.Round(Math.Clamp(cxf, 0, w - 1)), cy = (int)Math.Round(Math.Clamp(cyf, 0, h - 1));
        int radius = Math.Max(2, Math.Min(w, h) / 20);
        double best = double.MaxValue; double? found = null;
        for (int y = Math.Max(0, cy - radius); y <= Math.Min(h - 1, cy + radius); y++)
            for (int x = Math.Max(0, cx - radius); x <= Math.Min(w - 1, cx + radius); x++)
            {
                double r2 = (x - cx) * (double)(x - cx) + (y - cy) * (double)(y - cy);
                if (r2 >= best) continue;
                if (AlongAt(x, y) is { } d) { best = r2; found = d; }
            }
        if (found is not null) return found;
        var all = new List<double>();
        int step = Math.Max(1, (int)Math.Sqrt((double)w * h / 40000));
        for (int y = 0; y < h; y += step) for (int x = 0; x < w; x += step) if (AlongAt(x, y) is { } d) all.Add(d);
        if (all.Count == 0) return null;
        all.Sort();
        return all[all.Count / 2];
    }
}
