// SPDX-License-Identifier: GPL-3.0-or-later
// Viewport rendering with the original Mandelbulber 2.34 host code and OpenCL kernel (OfficialKernelRenderer), shared by
// Official Kernel Preview and the Engine=Auto path of Ray March Preview (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase E).
// The scene is a complete upstream parameter table; the active viewport camera replaces its camera (OfficialKernelCamera;
// parallel or shifted viewports are reported, never substituted). Moving frames: quarter resolution, one sample; the settled
// frame follows after the camera rests.
// 深度合成（與 Mandelhopper 路徑共用 DepthPreviewLayer）：每張畫格的命中像素以世界座標畫成深度像素點，Rhino 物件可前後遮擋；
// 視角移動時直接重投影上一張畫格，新的低解析度畫格算完再取代。透明背景（alpha_enabled）使用原版的 alpha 通道。
// 進度：原版渲染迴圈逐 tile 回報（ReadWork，供 Viewport Progress）。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

internal sealed class OfficialViewportSession : IDisposable
{
    const double MovingScale = 0.25;
    const int SettleMilliseconds = 300;

    static readonly object rendererGate = new();
    static readonly Dictionary<string, OfficialKernelRenderer> renderers = new();

    readonly Action<string> report;
    OfficialParameterTable? table;
    double scale = 1;
    int gpu = -1;
    int revision;
    bool depthComposition;
    double backgroundOpacity = 1;

    (RayCamera Camera, int Width, int Height, int Revision)? lastRequest;
    long lastChange;
    // 移動中：正在算的移動畫格不中斷，只記住最新視角；算完立刻接著算最新視角（否則每次滑鼠移動都取消重來，畫格永遠算不完）
    bool movingInFlight;
    (RayCamera Camera, int Width, int Height)? pendingMoving;
    bool settledDone;
    CancellationTokenSource? running;
    int jobVersion;
    DisplayBitmap? texture;
    Bitmap? bitmap;
    (RayCamera Camera, int Width, int Height)? textureView;
    DepthPreviewLayer? depth;
    System.Windows.Forms.Timer? settleTimer;

    readonly object workGate = new();
    bool busy; long workDone, workTotal; string workPhase = "";

    /// <param name="report">Status of the last frame or the reason it could not render (called on the UI thread).</param>
    public OfficialViewportSession(Action<string> report) => this.report = report ?? throw new ArgumentNullException(nameof(report));

    public string Status { get; private set; } = "⟦Waiting for scene‖等待場景⟧";
    /// <summary>1.0.0：靜止畫格完成（或失敗）後呼叫，讓元件重新整理 Status 輸出（否則 S 會停在上一張畫格的顯卡與時間）。</summary>
    public Action? FrameCompleted { get; set; }
    public bool DepthComposition => depthComposition;
    /// <summary>Preview Settings 的 Moving Display = Image（beta.32）：深度合成時，視角移動中只畫最新影像當背景，不畫重投影點。</summary>
    public bool MovingImage { get; set; }
    /// <summary>深度像素點的包圍盒（Rhino 依此設定裁切面，否則點會被裁掉）。</summary>
    public BoundingBox? DepthBounds => depthComposition && depth is not null ? depth.Data.Bounds : null;

    /// <summary>Sets the scene; a different table, scale, GPU or depth mode starts a new frame at the next redraw.</summary>
    public void SetScene(OfficialParameterTable? scene, double resolutionScale, int gpuIndex, bool useDepth = false, double backgroundOpacity = 1)
    {
        // 非 Monte Carlo 景深是畫面後處理（像素被搬動），深度像素點會和顏色錯位，這時不做深度合成
        // 世界座標由深度與一般透視相機重建，所以魚眼／全景投影也不做深度合成
        bool depthOk = useDepth && scene is not null && !(scene.Get("main_parameters", "DOF_enabled") == "true" && scene.Get("main_parameters", "DOF_monte_carlo") != "true")
            && (scene.Get("main_parameters", "perspective_type") ?? "three_point") is "three_point" or "0";
        if (!ReferenceEquals(scene, table) || resolutionScale != scale || gpuIndex != gpu || depthOk != depthComposition || backgroundOpacity != this.backgroundOpacity) revision++;
        table = scene; scale = resolutionScale; gpu = gpuIndex; depthComposition = depthOk;
        this.backgroundOpacity = Math.Clamp(backgroundOpacity, 0, 1);
        lastRequest = null; pendingMoving = null;
        if (scene is null) { Cancel(); Clear(); }
    }

    /// <summary>Call from DrawForeground of an enabled conduit: starts frames for the active viewport and draws the last one
    /// (without depth composition; with it, DrawDepth draws in PreDrawObjects).</summary>
    public void Draw(DrawEventArgs e)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (table is null || doc?.Views.ActiveView?.ActiveViewportID != e.Viewport.Id) return;
        var size = e.Viewport.Size;
        if (size.Width < 2 || size.Height < 2) return;
        try
        {
            int w = Math.Max(2, (int)Math.Round(size.Width * scale)), h = Math.Max(2, (int)Math.Round(size.Height * scale));
            var camera = ViewportCamera.Read(e.Viewport, w, h);
            if (lastRequest is not { } last || last.Revision != revision || last.Width != w || last.Height != h || last.Camera != camera)
            {
                lastRequest = (camera, w, h, revision);
                lastChange = Environment.TickCount64; settledDone = false;
                if (movingInFlight) pendingMoving = (camera, w, h);
                else Start(camera, w, h, moving: true);
                ArmSettleTimer();
            }
        }
        catch (Exception ex) { Status = "⟦Failed to read the viewport camera‖讀取視窗相機失敗⟧: " + ex.Message; }
        if (texture is not null && !depthComposition)
        {
            var b = e.Viewport.Bounds;
            e.Display.DrawSprite(texture, new Point2d(b.Left + b.Width * .5, b.Top + b.Height * .5), b.Width, b.Height);
        }
    }

    /// <summary>Call from PreDrawObjects：同一視角時先畫完整影像當背景（不寫深度），再畫可被遮擋的深度像素點；
    /// 視角已移動時只畫點（重投影），不把舊視角的影像貼上去。</summary>
    public void DrawDepth(DrawEventArgs e)
    {
        if (!depthComposition || table is null || depth is null || RhinoDoc.ActiveDoc?.Views.ActiveView?.ActiveViewportID != e.Viewport.Id) return;
        var b = e.Viewport.Bounds;
        try
        {
            var data = depth.Data;
            bool same = texture is not null && textureView is { } tv && ViewportCamera.Read(e.Viewport, tv.Width, tv.Height) == tv.Camera;
            if (!same && MovingImage)
            {
                if (texture is not null)
                {
                    e.Display.PushDepthTesting(false); e.Display.PushDepthWriting(false);
                    try { e.Display.DrawSprite(texture, new Point2d(b.Left + b.Width * .5, b.Top + b.Height * .5), b.Width, b.Height); }
                    finally { e.Display.PopDepthWriting(); e.Display.PopDepthTesting(); }
                }
                return;
            }
            if (same)
            {
                e.Display.PushDepthTesting(false); e.Display.PushDepthWriting(false);
                try { e.Display.DrawSprite(texture!, new Point2d(b.Left + b.Width * .5, b.Top + b.Height * .5), b.Width, b.Height); }
                finally { e.Display.PopDepthWriting(); e.Display.PopDepthTesting(); }
            }
            depth.Draw(e, (float)Math.Max(1, (double)b.Width / Math.Max(1, data.Width)));
        }
        catch (Exception ex) { Status = "⟦Official depth composition failed‖原版深度合成失敗⟧: " + ex.Message; }
    }

    /// <summary>Viewport Progress：目前畫格的 tile 進度。</summary>
    public ViewportWorkSnapshot ReadWork()
    {
        lock (workGate)
            return busy ? new ViewportWorkSnapshot(true, workTotal > 0 ? Math.Clamp((double)workDone / workTotal * .98, 0, .98) : null, workPhase, workDone, workTotal) : ViewportWorkSnapshot.Idle;
    }

    void SetWork(int version, bool running, long done = 0, long total = 0, string phase = "")
    {
        if (version != jobVersion) return;
        lock (workGate) { busy = running; workDone = done; workTotal = total; workPhase = Bilingual.Inline(phase); }
    }

    void ArmSettleTimer()
    {
        settleTimer ??= new System.Windows.Forms.Timer { Interval = 60 };
        settleTimer.Tick -= SettleTick; settleTimer.Tick += SettleTick;
        settleTimer.Start();
    }

    void SettleTick(object? sender, EventArgs e)
    {
        if (settledDone || lastRequest is not { } last) { settleTimer?.Stop(); return; }
        if (Environment.TickCount64 - lastChange < SettleMilliseconds) return;
        settleTimer?.Stop(); settledDone = true; pendingMoving = null;
        Start(last.Camera, last.Width, last.Height, moving: false);
    }

    void Start(RayCamera camera, int width, int height, bool moving)
    {
        var scene = table;
        if (scene is null) return;
        Cancel();
        var cts = running = new CancellationTokenSource();
        int version = ++jobVersion;
        int w = width, h = height;
        if (moving) { w = Math.Max(2, (int)Math.Round(width * MovingScale)); h = Math.Max(2, (int)Math.Round(height * MovingScale)); }
        int gpuIndex = gpu;
        bool wantDepth = depthComposition;
        movingInFlight = moving; if (moving) movingVersion = version;
        var frameCamera = camera; // RayCamera 只有視錐範圍，與解析度無關
        SetWork(version, true, 0, 0, moving ? "Preparing official kernel (moving) / 原版 kernel 準備（移動中）" : "Preparing official kernel / 原版 kernel 準備");
        string suffix = moving ? " (moving / 移動中)" : "", statusSuffix = moving ? " (⟦moving‖移動中⟧)" : ""; // suffix：Viewport Progress（維持原格式）；statusSuffix：Status
        Task.Run(() =>
        {
            var clock = Stopwatch.StartNew();
            try
            {
                var mapped = OfficialKernelCamera.FromRayCamera(frameCamera, scene, out string? reason);
                if (mapped is null) { Post(version, null, frameCamera, width, height, false, "⟦Official camera cannot express the current view‖原版相機無法表達目前視角⟧: " + reason, true, true); return; }
                var renderer = Renderer(gpuIndex, out string deviceName);
                using var prepared = OfficialKernelRenderer.Prepare(scene, w, h, mapped);
                var options = new OfficialKernelRenderOptions
                {
                    MaximumSamples = moving ? 1 : 0,
                    Progress = frame => Post(version, frame, frameCamera, width, height, false, $"⟦Official 2.34 kernel‖原版 2.34 kernel⟧; {deviceName}; {w}x{h}; ⟦sampling‖取樣中⟧", false),
                    Work = (done, total, phase) => SetWork(version, true, done, total, phase + suffix),
                };
                var (frame, stats) = renderer.Render(prepared, options, cts.Token);
                Post(version, frame, frameCamera, width, height, wantDepth, $"⟦Official 2.34 kernel‖原版 2.34 kernel⟧; {deviceName}; {w}x{h}{statusSuffix}; {clock.Elapsed.TotalSeconds:0.00} s; " + Bilingual.T($"samples {stats.Samples}", $"取樣 {stats.Samples}") +
                    (stats.ProgramCacheHit ? "" : "; " + Bilingual.T($"compile {stats.BuildMilliseconds / 1000:0.0} s", $"編譯 {stats.BuildMilliseconds / 1000:0.0} 秒")) + (wantDepth ? "; ⟦Rhino depth composition‖Rhino 深度合成⟧" : ""), true, !moving);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Post(version, null, frameCamera, width, height, false, "⟦Official kernel render failed‖原版 kernel 渲染失敗⟧: " + ex.Message, true, true); }
            finally { if (moving) RhinoApp.InvokeOnUiThread((Action)(() => MovingFinished(version))); }
        });
    }

    /// <summary>原版畫格（每像素 8 個浮點數：RGB、alpha、深度、世界 XYZ）→ BGRA。背景 Viewport Alpha 小於 1 時，
    /// 顯示 alpha ＝ 原版 alpha ＋（1 − 原版 alpha）× 背景 Alpha（原版背景像素的 alpha 只有光暈的量）。</summary>
    internal static byte[] Pixels(RenderFrame frame, double backgroundOpacity)
    {
        var bytes = new byte[checked(frame.Width * frame.Height * 4)];
        static byte C(float v) => float.IsNaN(v) || v <= 0 ? (byte)0 : v >= 1 ? (byte)255 : (byte)Math.Round(v * 255);
        for (int i = 0; i < frame.Width * frame.Height; i++)
        {
            int f = i * 8, b = i * 4;
            bytes[b] = C(frame.Pixels[f + 2]); bytes[b + 1] = C(frame.Pixels[f + 1]); bytes[b + 2] = C(frame.Pixels[f]);
            float a = frame.Pixels[f + 3]; a = float.IsFinite(a) ? Math.Clamp(a, 0, 1) : 1;
            bytes[b + 3] = backgroundOpacity >= 1 ? (byte)255 : C((float)(a + (1 - a) * backgroundOpacity));
        }
        return bytes;
    }

    /// <summary>原版的世界座標只有在 kernel 以 OPTIONAL_IMAGE_CHANNELS 編譯時才輸出（預設沒有，畫格裡是 0）。
    /// 原版深度＝從相機沿正規化視線方向的距離（full_engine.cl：rayMarchingOut.depth），所以以相機與深度重建世界座標；
    /// 背景（深度 1e20）設為 NaN，不畫成深度像素點。</summary>
    internal static RenderFrame WithWorldFromDepth(RenderFrame frame, RayCamera camera)
    {
        int w = frame.Width, h = frame.Height;
        var p = (float[])frame.Pixels.Clone();
        double sx = camera.RightExtent - camera.Left, sy = camera.Top - camera.Bottom;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = (y * w + x) * 8;
                float depth = p[k + 4];
                if (!float.IsFinite(depth) || depth <= 0 || depth >= 1e19f) { p[k + 5] = p[k + 6] = p[k + 7] = float.NaN; continue; }
                double u = camera.Left + (x + 0.5) / w * sx, v = camera.Top - (y + 0.5) / h * sy;
                double dx = camera.Forward.X * camera.Near + camera.Right.X * u + camera.Up.X * v;
                double dy = camera.Forward.Y * camera.Near + camera.Right.Y * u + camera.Up.Y * v;
                double dz = camera.Forward.Z * camera.Near + camera.Right.Z * u + camera.Up.Z * v;
                double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (len <= 0) { p[k + 5] = p[k + 6] = p[k + 7] = float.NaN; continue; }
                p[k + 5] = (float)(camera.Eye.X + dx / len * depth);
                p[k + 6] = (float)(camera.Eye.Y + dy / len * depth);
                p[k + 7] = (float)(camera.Eye.Z + dz / len * depth);
            }
        return new RenderFrame(w, h, p);
    }

    void Post(int version, RenderFrame? frame, RayCamera camera, int requestWidth, int requestHeight, bool withDepth, string message, bool done, bool refresh = false)
    {
        byte[]? bytes = frame is null ? null : Pixels(frame, backgroundOpacity);
        DepthPreviewData? data = null;
        if (frame is not null && withDepth && camera.Perspective) { try { data = DepthPreviewData.Build(WithWorldFromDepth(frame, camera), camera); } catch { data = null; } }
        if (frame is not null) ViewportPivot.Publish(frame, camera, true); // Viewport Sync 沒接 Target 時的旋轉中心（beta.26）
        int fw = frame?.Width ?? 0, fh = frame?.Height ?? 0;
        RhinoApp.InvokeOnUiThread((Action)(() =>
        {
            if (version != jobVersion) return;
            Status = message;
            if (bytes is not null) { Install(fw, fh, bytes); textureView = (camera, requestWidth, requestHeight); }
            if (data is not null) { var old = depth; depth = new DepthPreviewLayer(data); old?.Dispose(); }
            if (done) SetWork(version, false);
            report(message);
            if (refresh) FrameCompleted?.Invoke();
            RhinoDoc.ActiveDoc?.Views.ActiveView?.Redraw();
        }));
    }

    internal static OfficialKernelRenderer Renderer(int index, out string name)
    {
        var devices = OpenClMandelbulb.EnumerateGpuDevices();
        index = OpenClMandelbulb.ResolveDeviceIndex(index, devices);
        GpuDevice device = index >= 0
            ? (index < devices.Count ? devices[index] : throw new InvalidOperationException($"⟦No OpenCL GPU number {index} ({devices.Count} available)‖沒有第 {index} 個 OpenCL GPU（共 {devices.Count} 個）⟧"))
            : devices.FirstOrDefault() ?? throw new InvalidOperationException("⟦No OpenCL GPU found‖找不到 OpenCL GPU⟧");
        name = GpuLoadSetting.Describe(device);
        string key = device.Name + "|" + device.Handle;
        lock (rendererGate)
        {
            if (!renderers.TryGetValue(key, out var renderer)) renderers[key] = renderer = new OfficialKernelRenderer(device);
            return renderer;
        }
    }

    void Install(int width, int height, byte[] bytes)
    {
        var next = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        try
        {
            var data = next.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { Marshal.Copy(bytes, 0, data.Scan0, bytes.Length); } finally { next.UnlockBits(data); }
            var display = new DisplayBitmap(next);
            texture?.Dispose(); bitmap?.Dispose();
            texture = display; bitmap = next;
        }
        catch { next.Dispose(); throw; }
    }

    /// <summary>移動畫格結束（完成、失敗或取消）：還在移動就接著算最新視角。只處理最新一次移動工作的結束。</summary>
    void MovingFinished(int version)
    {
        if (version != movingVersion) return;
        movingInFlight = false;
        if (settledDone || pendingMoving is not { } next) return;
        pendingMoving = null;
        Start(next.Camera, next.Width, next.Height, moving: true);
    }
    int movingVersion;

    public void Cancel()
    {
        jobVersion++;
        running?.Cancel(); running = null;
        lock (workGate) busy = false;
    }

    public void Clear()
    {
        settleTimer?.Stop();
        texture?.Dispose(); texture = null; bitmap?.Dispose(); bitmap = null; textureView = null;
        depth?.Dispose(); depth = null;
        lastRequest = null; pendingMoving = null;
    }

    public void Dispose() { Cancel(); Clear(); settleTimer?.Dispose(); settleTimer = null; }
}
