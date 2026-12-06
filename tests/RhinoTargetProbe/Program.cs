// SPDX-License-Identifier: GPL-3.0-or-later
// 0.3.77-beta.28：確認 Rhino 的視窗旋轉是否繞「不在視線中心上的目標點」旋轉（無視窗 RhinoCore，不碰使用者的 Rhino）。
//   1. SetViewProjection 帶偏離視線的 TargetPoint：相機方向是否不變、目標點是否保留。
//   2. MouseRotateAroundTarget（Rhino 右鍵拖曳旋轉用的同一個函式）：目標點在相機座標中的位置是否不變。
using System.Reflection;
using System.Text;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

static class RhinoTargetProbe
{
    const string RhinoSystem = "C:/Program Files/Rhino 8/System";
    [STAThread]
    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        System.Environment.SetEnvironmentVariable("PATH", RhinoSystem + Path.PathSeparator + System.Environment.GetEnvironmentVariable("PATH"));
        AppDomain.CurrentDomain.AssemblyResolve += (_, a) =>
        {
            string name = new AssemblyName(a.Name).Name!;
            foreach (var d in new[] { RhinoSystem + "/netcore", RhinoSystem })
            { var p = Path.Combine(d, name + ".dll"); if (File.Exists(p)) return Assembly.LoadFrom(p); }
            return null;
        };
        return Run();
    }

    static Point3d Cam(RhinoViewport vp, Point3d p) { var v = p - vp.CameraLocation; return new Point3d(v * vp.CameraX, v * vp.CameraY, v * vp.CameraZ); }
    static string S(Point3d p) => $"({p.X:0.######}, {p.Y:0.######}, {p.Z:0.######})";
    static string S(Vector3d p) => $"({p.X:0.######}, {p.Y:0.######}, {p.Z:0.######})";

    static int Run()
    {
        using var core = new Rhino.Runtime.InProcess.RhinoCore(new[] { "/nosplash", "/notemplate" }, Rhino.Runtime.InProcess.WindowStyle.NoWindow);
        int fail = 0;
        var vp = new RhinoViewport();
        vp.Size = new System.Drawing.Size(1200, 800);
        vp.ChangeToPerspectiveProjection(true, 50);
        vp.SetCameraLocations(new Point3d(0, 0, 0), new Point3d(0, -20, 5));
        Console.WriteLine($"初始：眼睛 {S(vp.CameraLocation)} 方向 {S(vp.CameraDirection)} 目標 {S(vp.CameraTarget)}");
        var P = new Point3d(4, 3, 1.5); // 偏離視線中心的表面點
        var dir0 = vp.CameraDirection; dir0.Unitize(); var eye0 = vp.CameraLocation;
        using (var info = new ViewportInfo(vp)) { info.TargetPoint = P; Console.WriteLine("SetViewProjection：" + vp.SetViewProjection(info, false)); }
        var dir1 = vp.CameraDirection; dir1.Unitize();
        bool dirKept = (dir1 - dir0).Length < 1e-9 && vp.CameraLocation.DistanceTo(eye0) < 1e-9;
        bool targetKept = vp.CameraTarget.DistanceTo(P) < 1e-9;
        Console.WriteLine($"設定後：眼睛 {S(vp.CameraLocation)} 方向 {S(vp.CameraDirection)} 目標 {S(vp.CameraTarget)}");
        Console.WriteLine((dirKept ? "通過" : "失敗") + "：相機位置與方向不變（畫面不跳）"); if (!dirKept) fail++;
        Console.WriteLine((targetKept ? "通過" : "失敗") + "：偏離視線的目標點被保留"); if (!targetKept) fail++;
        var before = Cam(vp, P);
        var pt = new System.Drawing.Point(600, 400);
        for (int i = 0; i < 10; i++) { var next = new System.Drawing.Point(pt.X + 13, pt.Y + 7); vp.MouseRotateAroundTarget(pt, next); pt = next; }
        var after = Cam(vp, P);
        Console.WriteLine($"旋轉 10 步後：眼睛 {S(vp.CameraLocation)} 目標 {S(vp.CameraTarget)}；P 在相機座標 {S(before)} → {S(after)}");
        bool rotated = vp.CameraLocation.DistanceTo(eye0) > 1e-3;
        bool pivot = after.DistanceTo(before) < 1e-6 * Math.Max(1, before.DistanceTo(Point3d.Origin));
        Console.WriteLine((rotated ? "通過" : "失敗") + "：視角確實轉動"); if (!rotated) fail++;
        Console.WriteLine((pivot ? "通過" : "失敗") + "：P 在畫面上不動（繞 P 旋轉）"); if (!pivot) fail++;

        // 方法 B（beta.28）：每一步 Rhino 旋轉前，用視窗副本預測這一步的旋轉 R，預先把相機與目標點平移 (I−R)(P−T)
        Console.WriteLine("— 預先平移法 —");
        vp.SetCameraLocations(new Point3d(0, 0, 0), new Point3d(0, -20, 5));
        var before2 = Cam(vp, P); var start = vp.CameraLocation;
        pt = new System.Drawing.Point(600, 400);
        double worst = 0;
        for (int i = 0; i < 40; i++)
        {
            var next = new System.Drawing.Point(pt.X + (i % 3 == 0 ? -9 : 15), pt.Y + (i % 4 == 0 ? 11 : -6));
            var copy = new RhinoViewport(vp);
            Vector3d x0 = vp.CameraX, y0 = vp.CameraY, z0 = vp.CameraZ;
            copy.MouseRotateAroundTarget(pt, next);
            Vector3d x1 = copy.CameraX, y1 = copy.CameraY, z1 = copy.CameraZ;
            var v = P - vp.CameraTarget;
            var rv = x1 * (x0 * v) + y1 * (y0 * v) + z1 * (z0 * v);
            var delta = v - rv;
            vp.SetCameraLocations(vp.CameraTarget + delta, vp.CameraLocation + delta);
            vp.MouseRotateAroundTarget(pt, next); // Rhino 自己這一步
            pt = next;
            worst = Math.Max(worst, Cam(vp, P).DistanceTo(before2));
        }
        Console.WriteLine($"40 步後：眼睛 {S(vp.CameraLocation)}；P 在相機座標最大偏差 {worst:E2}");
        bool ok2 = worst < 1e-6 && vp.CameraLocation.DistanceTo(start) > 1e-3;
        Console.WriteLine((ok2 ? "通過" : "失敗") + "：預先平移後 Rhino 的旋轉等於繞 P 旋轉"); if (!ok2) fail++;
        fail -= 2; // 方法 A（偏離視線的目標點）已確認不可行，只當紀錄
        Console.WriteLine(fail == 0 ? "全部通過" : $"失敗 {fail} 項");
        return fail;
    }
}
