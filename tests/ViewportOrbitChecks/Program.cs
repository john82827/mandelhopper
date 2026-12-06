// SPDX-License-Identifier: GPL-3.0-or-later
// 0.3.77-beta.27：右鍵旋轉以游標下碎形表面為中心（ViewportPivot.Pick / OrbitCorrection）的離線數學檢查。
// 不開 Rhino、不用 GPU：以反射載入建置好的 .gha，只呼叫純計算的 internal 方法。
//   ViewportOrbitChecks [<Mandelhopper.Grasshopper.gha 路徑>]
using System.Reflection;
using Mandelhopper.Core;

static class ViewportOrbitChecks
{
    static int failures;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "通過 " : "失敗 ") + what); if (!ok) failures++; }
    static Vector4d V(double x, double y, double z) => new(x, y, z);
    static double Dot(Vector4d a, Vector4d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    static Vector4d Add(Vector4d a, Vector4d b) => V(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    static Vector4d Sub(Vector4d a, Vector4d b) => V(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    static Vector4d Mul(Vector4d a, double s) => V(a.X * s, a.Y * s, a.Z * s);
    static Vector4d Unit(Vector4d a) => Mul(a, 1 / Math.Sqrt(Dot(a, a)));
    static Vector4d Cross(Vector4d a, Vector4d b) => V(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    // Rodrigues 旋轉
    static Vector4d Rot(Vector4d v, Vector4d axis, double angle) { var k = Unit(axis); double c = Math.Cos(angle), s = Math.Sin(angle); return Add(Add(Mul(v, c), Mul(Cross(k, v), s)), Mul(k, Dot(k, v) * (1 - c))); }

    static int Main(string[] args)
    {
        string gha = args.Length > 0 ? args[0] : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Mandelhopper.Grasshopper/bin/Release/net8.0-windows/Mandelhopper.Grasshopper.gha"));
        var asm = Assembly.LoadFrom(gha);
        var pivotType = asm.GetType("Mandelhopper.Grasshopper.ViewportPivot", true)!;
        var snapType = pivotType.GetNestedType("DepthSnapshot", BindingFlags.NonPublic)!;
        var pick = pivotType.GetMethod("Pick", BindingFlags.Static | BindingFlags.NonPublic)!;
        var correction = pivotType.GetMethod("OrbitCorrection", BindingFlags.Static | BindingFlags.NonPublic)!;
        var snapshotOf = pivotType.GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic)!;

        // 相機：眼睛 (1,2,10) 往 -Z 看，上方 +Y，右方 +X；地面 z=0 的平面（模擬碎形表面），200×100 像素
        var eye = V(1, 2, 10); var fwd = V(0, 0, -1); var up = V(0, 1, 0); var right = V(1, 0, 0);
        var cam = new RayCamera(eye, fwd, up, right, 1.0, -0.8, 0.8, -0.4, 0.4, true);
        int w = 200, h = 100;
        Vector4d PixelRay(int x, int y) { double u = cam.Left + (x + 0.5) / w * (cam.RightExtent - cam.Left), v = cam.Top - (y + 0.5) / h * (cam.Top - cam.Bottom); return Unit(Add(Add(Mul(fwd, cam.Near), Mul(right, u)), Mul(up, v))); }
        // 以原版路徑的格式（深度 = 沿正規化視線的距離）組一格；左上角 20×20 是背景（沒命中）
        var pixels = new float[w * h * 8];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int k = (y * w + x) * 8; var r = PixelRay(x, y);
            pixels[k + 3] = 1; pixels[k + 4] = x < 20 && y < 20 ? float.PositiveInfinity : (float)(eye.Z / -r.Z);
        }
        var snapOfficial = snapshotOf.Invoke(null, new object[] { new RenderFrame(w, h, pixels), cam, true })!;
        // Mandelhopper 引擎格式（世界 XYZ）
        var px2 = new float[w * h * 8];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int k = (y * w + x) * 8; var r = PixelRay(x, y); double d = eye.Z / -r.Z; var p = Add(eye, Mul(r, d));
            if (x < 20 && y < 20) { px2[k + 3] = 0; px2[k + 4] = -1; px2[k + 5] = px2[k + 6] = px2[k + 7] = float.NaN; continue; }
            px2[k + 3] = 1; px2[k + 4] = (float)d; px2[k + 5] = (float)p.X; px2[k + 6] = (float)p.Y; px2[k + 7] = (float)p.Z;
        }
        var snapEngine = snapshotOf.Invoke(null, new object[] { new RenderFrame(w, h, px2), cam, false })!;

        Vector4d? Pick(object snap, Vector4d e, Vector4d f, Vector4d u, Vector4d ray) => (Vector4d?)pick.Invoke(null, new object[] { snap, e, f, u, ray, 10.0 });
        foreach (var (name, snap) in new[] { ("原版深度", snapOfficial), ("引擎 XYZ", snapEngine) })
        {
            // 游標在像素 (150,70) 中心：應取到該視線與平面 z=0 的交點
            var ray = PixelRay(150, 70); double t = eye.Z / -ray.Z; var expect = Add(eye, Mul(ray, t));
            var got = Pick(snap, eye, fwd, up, ray);
            Check(got is { } g && Math.Abs(g.Z) < 1e-4 && Math.Abs(g.X - expect.X) < 1e-4 && Math.Abs(g.Y - expect.Y) < 1e-4, $"{name}：游標下的表面點 {got} ≈ {expect}");
            // 游標在背景（像素 5,5）：半徑 2 像素內沒有命中 → null
            Check(Pick(snap, eye, fwd, up, PixelRay(5, 5)) is null, $"{name}：游標在背景時不改旋轉中心");
            // 游標在背景邊緣（像素 21,5 的左邊一格 = 20 是命中；19 是背景）：取最近的命中
            var edge = Pick(snap, eye, fwd, up, PixelRay(19, 5));
            Check(edge is { } eg && Math.Abs(eg.Z) < 1e-4, $"{name}：背景邊緣取最近的命中 {edge}");
            // 視窗已轉動（相機不同）→ 這格深度不是目前視角，null
            Check(Pick(snap, Add(eye, V(0.1, 0, 0)), fwd, up, ray) is null, $"{name}：眼睛不同時不採用舊畫格");
            Check(Pick(snap, eye, Unit(V(0.01, 0, -1)), up, ray) is null, $"{name}：方向不同時不採用舊畫格");
        }

        // 繞表面點旋轉：模擬 Rhino 每一步繞「目標點 T」旋轉（R = 繞世界 Z + 繞相機 X），修正後表面點 P 在相機座標中的位置不變
        var P = V(3.2, -1.1, 0.4); var T = V(1, 2, 4);
        var loc = eye; var X = right; var Y = up; var Z = Mul(fwd, -1);
        var pCam0 = V(Dot(Sub(P, loc), X), Dot(Sub(P, loc), Y), Dot(Sub(P, loc), Z));
        double worst = 0;
        for (int step = 0; step < 50; step++)
        {
            double a = 0.03 + 0.01 * (step % 5), b = -0.02 + 0.005 * (step % 7);
            Vector4d R(Vector4d v) => Rot(Rot(v, V(0, 0, 1), a), Rot(X, V(0, 0, 1), a), b);
            // Rhino：繞 T 轉（T 是目前目標點；修正時也一起平移）
            var loc1 = Add(T, R(Sub(loc, T))); var X1 = R(X); var Y1 = R(Y); var Z1 = R(Z);
            var d = (Vector4d)correction.Invoke(null, new object[] { P, loc, X, Y, Z, loc1, X1, Y1, Z1 })!;
            loc = Add(loc1, d); T = Add(T, d); X = X1; Y = Y1; Z = Z1;
            var pc = V(Dot(Sub(P, loc), X), Dot(Sub(P, loc), Y), Dot(Sub(P, loc), Z));
            worst = Math.Max(worst, Math.Sqrt(Dot(Sub(pc, pCam0), Sub(pc, pCam0))));
        }
        Check(worst < 1e-9, $"50 步旋轉後，表面點在相機座標中的位置不變（最大偏差 {worst:E2}）");
        // beta.30：Rhino 每一格都從拖曳起點的相機重算（rotation 累積、蓋掉上一次修正），畫格階段以「上一次修正後的相機」為基準修正
        {
            var L0 = eye; var T0 = V(1, 2, 4); var X0 = right; var Y0 = up; var Z0 = Mul(fwd, -1);
            var lastLoc = L0; var lastX = X0; var lastY = Y0; var lastZ = Z0;
            var pc0 = V(Dot(Sub(P, L0), X0), Dot(Sub(P, L0), Y0), Dot(Sub(P, L0), Z0));
            double worstCum = 0, a = 0, b = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                a += 0.02 + 0.01 * (frame % 3); b += frame % 5 == 0 ? 0 : -0.007;
                double ca = a, cb = b;
                Vector4d R(Vector4d v) => Rot(Rot(v, V(0, 0, 1), ca), Rot(X0, V(0, 0, 1), ca), cb);
                // Rhino：從起點重算（第 7 格起每 4 格不轉、只重新套用，模擬沒有新滑鼠位移的重畫）
                var loc1 = Add(T0, R(Sub(L0, T0))); var X1 = R(X0); var Y1 = R(Y0); var Z1 = R(Z0);
                var d = (Vector4d)correction.Invoke(null, new object[] { P, lastLoc, lastX, lastY, lastZ, loc1, X1, Y1, Z1 })!;
                var fixedLoc = Add(loc1, d);
                lastLoc = fixedLoc; lastX = X1; lastY = Y1; lastZ = Z1;
                var pc = V(Dot(Sub(P, fixedLoc), X1), Dot(Sub(P, fixedLoc), Y1), Dot(Sub(P, fixedLoc), Z1));
                worstCum = Math.Max(worstCum, Math.Sqrt(Dot(Sub(pc, pc0), Sub(pc, pc0))));
            }
            Check(worstCum < 1e-9, $"Rhino 從起點重算時，畫格修正後表面點在相機座標中不動（60 格最大偏差 {worstCum:E2}）");
        }
        Console.WriteLine(failures == 0 ? "全部通過" : $"失敗 {failures} 項");
        return failures == 0 ? 0 : 1;
    }
}
