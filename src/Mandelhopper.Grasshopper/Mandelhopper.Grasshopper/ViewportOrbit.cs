// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Mandelhopper.Core;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.UI;

namespace Mandelhopper.Grasshopper;

/// <summary>
/// 拖曳旋轉 Rhino 透視視窗時，以拖曳起點的碎形表面為旋轉中心（0.3.77-beta.28；beta.29 加診斷紀錄；beta.30 改在畫格階段修正、不再預先平移；beta.31 放開後持續修正到 Rhino 不再改相機；beta.33 改在畫格開始前修正真正的視窗相機）。
/// Rhino 自己的「以游標下物件為中心」只認 Rhino 物件，認不到 Preview 畫上去的碎形，所以這裡用 Preview 最近一格的深度（<see cref="ViewportPivot.Latest"/>）。
/// Rhino 一律繞視線上的目標點旋轉（偏離視線的目標點會被忽略，tests/RhinoTargetProbe）。
/// 實機紀錄（beta.29）：每一步的旋轉不是在滑鼠事件裡套用，而是在之後重畫時才套用，而且看起來是從拖曳起點的相機重新計算，
/// 所以在事件裡預先平移相機會被蓋掉或算錯。做法：
/// 1. 按下滑鼠（任何按鍵）只用當下的相機與深度取出起點下的表面點 P，不改任何東西；右鍵單擊照舊執行 Rhino 指令。
/// 2. 每一格畫面最早的階段（DisplayConduit.CalculateBoundingBox：Rhino 已套用這一步旋轉、還沒開始畫）把相機修正成繞 P 旋轉的位置；
///    滑鼠事件裡再核對一次當作備援。平移、縮放、原地環視不處理。
/// 起點下沒有碎形、或 Preview 的畫格不是目前視角時，不做任何事（維持 Rhino 原本的行為）。
/// </summary>
internal sealed class ViewportOrbit : MouseCallback
{
    static ViewportOrbit? instance;

    /// <summary>在 UI 執行緒呼叫：第一次有 Preview 深度時啟用。</summary>
    internal static void Ensure()
    {
        instance ??= new ViewportOrbit();
        if (!instance.Enabled) { instance.Enabled = true; instance.frameFix.Enabled = true; Rhino.RhinoApp.Idle += instance.OnIdle; RhinoView.Modified += instance.OnViewModified; DisplayPipeline.ViewportProjectionChanged += instance.OnProjectionChanged; Log("ViewportOrbit enabled / 啟用"); }
    }

    Point3d? pivot;
    Guid viewportId;
    readonly FrameFix frameFix;
    ViewportOrbit() { frameFix = new FrameFix(this); }
    bool rotating, disabled;
    // 上一步 Rhino 動作前的相機（平移前）與我們預先加的平移
    bool haveStep; Point3d stepLocation; Vector3d stepX, stepY, stepZ;

    static Vector4d V(Point3d p) => new(p.X, p.Y, p.Z);
    static Vector4d V(Vector3d v) => new(v.X, v.Y, v.Z);

    void Reset() { pivot = null; rotating = false; disabled = false; haveStep = false; releasing = false; releaseView = null; }

    // 診斷紀錄（beta.29）：%TEMP%\mandelhopper-orbit.log，每個事件一行；超過 4 MB 時清空重寫。1.0.0 起預設關閉，環境變數 MANDELHOPPER_ORBIT_LOG=1 才寫
    static readonly string LogPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mandelhopper-orbit.log");
    static readonly bool LogEnabled = Environment.GetEnvironmentVariable("MANDELHOPPER_ORBIT_LOG") == "1";
    static void Log(string text)
    {
        if (!LogEnabled) return;
        try
        {
            var info = new System.IO.FileInfo(LogPath);
            if (info.Exists && info.Length > 4 << 20) info.Delete();
            System.IO.File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + text + Environment.NewLine);
        }
        catch { }
    }
    static string F(Point3d p) => $"({p.X:G6},{p.Y:G6},{p.Z:G6})";
    static string F(Vector3d p) => $"({p.X:G6},{p.Y:G6},{p.Z:G6})";
    static string Cam(RhinoViewport vp) => $"eye={F(vp.CameraLocation)} fwd={F(-vp.CameraZ)} target={F(vp.CameraTarget)}";

    bool pressed, retried;
    System.Drawing.Point downPoint;

    /// <summary>用目前（Rhino 這一步動作前）的相機與 Preview 深度，取 <paramref name="point"/> 下的表面點；失敗時把原因寫進紀錄。</summary>
    Point3d? PickAt(RhinoViewport vp, System.Drawing.Point point, string when)
    {
        if (!vp.IsPerspectiveProjection) { Log(when + " pick: not a perspective viewport / 取點：不是透視視窗"); return null; }
        if (ViewportPivot.Latest is not { } snapshot) { Log(when + " pick: no Preview depth yet / 取點：還沒有 Preview 深度"); return null; }
        var c = snapshot.Camera; var size = vp.Size;
        if (size.Width < 1 || size.Height < 1) { Log(when + " pick: viewport size 0 / 取點：視窗大小 0"); return null; }
        double u = c.Left + (point.X + 0.5) / size.Width * (c.RightExtent - c.Left), v = c.Top - (point.Y + 0.5) / size.Height * (c.Top - c.Bottom);
        var ray = new Vector3d(c.Forward.X * c.Near + c.Right.X * u + c.Up.X * v, c.Forward.Y * c.Near + c.Right.Y * u + c.Up.Y * v, c.Forward.Z * c.Near + c.Right.Z * u + c.Up.Z * v);
        Vector3d dir = -vp.CameraZ, up = vp.CameraY; // 與 ViewportCamera.Read 相同的座標軸
        if (!ray.Unitize() || !dir.Unitize() || !up.Unitize()) { Log(when + " pick: invalid vector / 取點：向量無效"); return null; }
        var eye = vp.CameraLocation;
        double scale = Math.Max(eye.DistanceTo(vp.CameraTarget), 1e-9);
        var picked = ViewportPivot.Pick(snapshot, V(eye), V(dir), V(up), V(ray), scale);
        double eyeDiff = Math.Sqrt((c.Eye.X - eye.X) * (c.Eye.X - eye.X) + (c.Eye.Y - eye.Y) * (c.Eye.Y - eye.Y) + (c.Eye.Z - eye.Z) * (c.Eye.Z - eye.Z));
        double fwdDot = c.Forward.X * dir.X + c.Forward.Y * dir.Y + c.Forward.Z * dir.Z, upDot = c.Up.X * up.X + c.Up.Y * up.Y + c.Up.Z * up.Z;
        Log($"{when} pick / 取點: {(picked is { } q ? "P=" + F(new Point3d(q.X, q.Y, q.Z)) : "failed / 失敗")}; snapshot / 快照 {snapshot.Width}x{snapshot.Height} eye diff / 眼睛差 {eyeDiff:G3} (tolerance / 容差 {scale * 1e-6:G3}) forward 1-dot {1 - fwdDot:G3} up 1-dot {1 - upDot:G3}; viewport / 視窗 {size.Width}x{size.Height} point / 點 {point}; {Cam(vp)}");
        return picked is { } r ? new Point3d(r.X, r.Y, r.Z) : null;
    }

    protected override void OnMouseDown(MouseCallbackEventArgs e)
    {
        Reset(); pressed = false; retried = false;
        try
        {
            Log($"press / 按下 {e.MouseButton} shift={e.ShiftKeyDown} ctrl={e.CtrlKeyDown} point / 點 {e.ViewportPoint} view / 視窗 {e.View?.ActiveViewport?.Name}");
            if (e.View is null || e.View is RhinoPageView) return;
            var vp = e.View.ActiveViewport;
            pressed = true; downPoint = e.ViewportPoint; viewportId = vp.Id;
            pivot = PickAt(vp, downPoint, "press / 按下");
            if (pivot is not null) { stepLocation = vp.CameraLocation; stepX = vp.CameraX; stepY = vp.CameraY; stepZ = vp.CameraZ; haveStep = true; }
        }
        catch (Exception ex) { Log("press exception / 按下 例外: " + ex.Message); Reset(); }
    }

    /// <summary>
    /// 把相機修正成「繞 P 旋轉」的位置（beta.30）。基準是上一次修正後的相機（stepLocation／stepX…）：
    /// 以 Rhino 實際的旋轉 R（新座標軸 × 基準座標軸ᵀ），相機應在 P + R(基準位置 − P)。
    /// Rhino 不論是逐步旋轉、還是從拖曳起點的相機重新計算（會蓋掉上一次的修正），這個公式都成立。
    /// 還沒看到旋轉時（例如平移）只更新基準、不修正。回傳是否做了修正。
    /// </summary>
    bool Verify(RhinoViewport vp, string when)
    {
        if (!haveStep || pivot is not { } p || disabled) return false;
        Vector3d x1 = vp.CameraX, y1 = vp.CameraY, z1 = vp.CameraZ;
        var loc = vp.CameraLocation;
        bool turned = (x1 - stepX).Length > 1e-12 || (y1 - stepY).Length > 1e-12 || (z1 - stepZ).Length > 1e-12;
        if (!rotating)
        {
            if (!turned) { stepLocation = loc; return false; }
            // 第一次看到旋轉：位置幾乎沒動代表是原地環視（繞眼睛轉），不處理
            if ((loc - stepLocation).Length <= 1e-9 * Math.Max(1, stepLocation.DistanceTo(p))) { disabled = true; Log(when + ": in-place look-around, ignored / 判定為原地環視，不處理"); return false; }
            rotating = true;
        }
        var d = ViewportPivot.OrbitCorrection(V(p), V(stepLocation), V(stepX), V(stepY), V(stepZ), V(loc), V(x1), V(y1), V(z1));
        var fix = new Vector3d(d.X, d.Y, d.Z);
        bool apply = fix.IsValid && fix.Length > 1e-9 * Math.Max(1, loc.DistanceTo(p));
        if (apply) { vp.SetCameraLocations(vp.CameraTarget + fix, loc + fix); loc += fix; }
        if (turned || apply) Log($"{when}: turned / 有轉={turned} correction / 修正 {(fix.IsValid ? fix.Length : double.NaN):G4}; P in camera space / P 在相機座標 {F(new Point3d((p - loc) * x1, (p - loc) * y1, (p - loc) * z1))}");
        stepLocation = loc; stepX = x1; stepY = y1; stepZ = z1;
        return apply;
    }

    /// <summary>每一格畫面最早的階段：Rhino 已套用這一步旋轉、還沒開始畫，在這裡修正，畫出來的就是繞 P 旋轉的結果。</summary>
    sealed class FrameFix(ViewportOrbit owner) : DisplayConduit
    {
        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
        {
            try
            {
                if (owner.pivot is null || e.Viewport.Id != owner.viewportId || !(owner.pressed || owner.releasing)) return;
                // 診斷（beta.33）：這一格的 e.Viewport 是否就是視窗本身；兩者相機差多少
                var real = e.Viewport.ParentView?.ActiveViewport;
                if (real is not null) Log($"frame start / 畫格開始: same object / 同一物件={ReferenceEquals(real, e.Viewport)} view-frame camera diff / 視窗與畫格相機差 {real.CameraLocation.DistanceTo(e.Viewport.CameraLocation):G4}");
                if (owner.pressed) owner.Verify(e.Viewport, "frame / 畫格"); else owner.ReleaseFrame(e.Viewport);
            }
            catch (Exception ex) { Log("frame exception / 畫格 例外: " + ex.Message); }
        }
    }

    // beta.33：在 Rhino 改完相機、這一格開始畫之前修正「真正的視窗相機」，Rhino 物件才會和碎形同步。
    // 候選時間點：RhinoView.Modified、DisplayPipeline.ViewportProjectionChanged；紀錄會顯示各自的先後與是否有效。
    bool inHandler;
    void FixRealViewport(RhinoViewport? vp, string when)
    {
        if (inHandler || vp is null || pivot is null || vp.Id != viewportId || !(pressed || releasing)) return;
        inHandler = true;
        try { if (!Verify(vp, when)) Log(when + ": no correction needed / 不需修正"); }
        catch (Exception ex) { Log(when + " exception / 例外: " + ex.Message); }
        finally { inHandler = false; }
    }
    void OnViewModified(object? sender, ViewEventArgs e) => FixRealViewport(e.View?.ActiveViewport, "view modified / 視窗變更");
    void OnProjectionChanged(object? sender, DrawEventArgs e)
    {
        if (pivot is null || e.Viewport.Id != viewportId || !(pressed || releasing)) return;
        var real = e.Viewport.ParentView?.ActiveViewport;
        Log($"projection changed / 投影變更: same object / 同一物件={ReferenceEquals(real, e.Viewport)}");
        FixRealViewport(real, "projection changed (view) / 投影變更（視窗）");
        if (real is not null && !ReferenceEquals(real, e.Viewport)) FixRealViewport(e.Viewport, "projection changed (frame) / 投影變更（畫格）");
    }

    protected override void OnMouseMove(MouseCallbackEventArgs e)
    {
        if (!pressed || disabled || e.View?.ActiveViewport is not { } vp || vp.Id != viewportId) return;
        try
        {
            // 按下時沒取到：在第一個移動事件（Rhino 動作前）用起點再取一次
            if (pivot is null)
            {
                if (retried) return; retried = true; pivot = PickAt(vp, downPoint, "move / 移動"); if (pivot is null) return;
                stepLocation = vp.CameraLocation; stepX = vp.CameraX; stepY = vp.CameraY; stepZ = vp.CameraZ; haveStep = true;
            }
            // 備援：畫格階段沒修到的（例如 Rhino 沒有重畫）在這裡補
            if (Verify(vp, "move / 移動")) e.View.Redraw();
        }
        catch (Exception ex) { Log("move exception / 移動 例外: " + ex.Message); Reset(); }
    }

    protected override void OnEndMouseMove(MouseCallbackEventArgs e) { if (pressed) Log($"move end / 移動結束 point / 點 {e.ViewportPoint}"); }
    protected override void OnEndMouseDown(MouseCallbackEventArgs e) => Log($"press end / 按下結束 {e.MouseButton}");

    // 放開後（beta.31）：Rhino 放開後還會再用自己算的相機重畫（紀錄：每格都從拖曳起點重算），
    // 所以放開後繼續在畫格階段修正，直到 Rhino 不再改相機，再把目標點移到 P 的深度
    bool releasing; DateTime releasedAt; RhinoView? releaseView;
    const double SettleMilliseconds = 300, ReleaseLimitMilliseconds = 2000;

    protected override void OnMouseUp(MouseCallbackEventArgs e)
    {
        Log($"release / 放開 {e.MouseButton} point / 點 {e.ViewportPoint} pivot={(pivot is { } pv ? F(pv) : "none / 無")} rotating={rotating}");
        pressed = false;
        try
        {
            if (pivot is not null && rotating && !disabled && e.View?.ActiveViewport is { } vp && vp.Id == viewportId)
            {
                Verify(vp, "release / 放開");
                releasing = true; releasedAt = DateTime.UtcNow; releaseView = e.View;
                return;
            }
        }
        catch (Exception ex) { Log("release exception / 放開 例外: " + ex.Message); }
        Reset();
    }

    protected override void OnEndMouseUp(MouseCallbackEventArgs e)
    {
        Log($"release end / 放開結束 {e.MouseButton}");
        try { if (releasing && e.View?.ActiveViewport is { } vp && vp.Id == viewportId && Verify(vp, "release end / 放開結束")) e.View.Redraw(); }
        catch (Exception ex) { Log("release end exception / 放開結束 例外: " + ex.Message); }
    }

    /// <summary>放開後的畫格：繼續修正；放開超過 SettleMilliseconds 且這格不需修正、或超過 ReleaseLimitMilliseconds，就結束。</summary>
    void ReleaseFrame(RhinoViewport vp)
    {
        bool fixedNow = Verify(vp, "post-release frame / 放開後畫格");
        double ms = (DateTime.UtcNow - releasedAt).TotalMilliseconds;
        if ((!fixedNow && ms >= SettleMilliseconds) || ms >= ReleaseLimitMilliseconds) Finish(vp);
    }

    /// <summary>Rhino 閒置時：放開後若 Rhino 不再重畫，也要結束（必要時補修一次並重畫）。</summary>
    void OnIdle(object? sender, EventArgs e)
    {
        if (!releasing || (DateTime.UtcNow - releasedAt).TotalMilliseconds < SettleMilliseconds) return;
        try
        {
            var view = releaseView; var vp = view?.ActiveViewport;
            if (view is null || vp is null || vp.Id != viewportId) { Reset(); return; }
            if (Verify(vp, "post-release idle / 放開後閒置")) { view.Redraw(); if ((DateTime.UtcNow - releasedAt).TotalMilliseconds < ReleaseLimitMilliseconds) return; }
            Finish(vp);
        }
        catch (Exception ex) { Log("post-release idle exception / 放開後閒置 例外: " + ex.Message); Reset(); }
    }

    /// <summary>目標點移到視線上與 P 同深度：畫面不變，之後的縮放與下一次旋轉都以這個深度為準。</summary>
    void Finish(RhinoViewport vp)
    {
        if (pivot is { } p)
        {
            var eye = vp.CameraLocation; var dir = -vp.CameraZ;
            double along = (p - eye) * dir;
            if (along > 0 && double.IsFinite(along)) vp.SetCameraLocations(eye + dir * along, eye);
            Log($"end / 結束: after release / 放開後 {(DateTime.UtcNow - releasedAt).TotalMilliseconds:0} ms; {Cam(vp)}");
        }
        Reset();
    }
}
