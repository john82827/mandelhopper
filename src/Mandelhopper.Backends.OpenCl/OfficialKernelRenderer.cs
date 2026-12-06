// SPDX-License-Identifier: GPL-3.0-or-later
// Official Mandelbulber 2.34 kernel path (docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md, phase 2).
// The native host (Mandelhopper.OfficialKernel.Native.dll, unchanged upstream C++) prepares the
// program source, build options and buffers from a .fract text; this class compiles the
// upstream fractal3D kernel, dispatches it and reproduces the upstream host-side pixel handling
// (cOpenClWorkerThread / ConcurentProcessTile / cImage::CalculatePixel) without changing it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

/// <summary>Scene prepared by the upstream host code; immutable, reusable for many renders.</summary>
/// <summary>原版 nebula 引擎的主機輸出（host.cpp mh_ok_get 19～23）。Info：像素數、zBufferDefault、nebula_brightness、每像素樣本數、N、constant brightness。</summary>
internal sealed record OfficialNebulaScene(string Source, string Options, byte[] Constants, byte[] Dynamic, double[] Info);

public sealed class OfficialKernelScene : IDisposable
{
    internal OfficialKernelScene(IntPtr handle, int width, int height, string source, string options, byte[] constants, byte[] dynamic,
        byte[] textures, byte[] perlin, int pixelSize, float[] adjustments, float[] sampling, float[] post, string?[] postSources,
        string summary, string contract)
    {
        Handle = handle; Width = width; Height = height; Source = source; Options = options; Constants = constants; Dynamic = dynamic;
        Textures = textures; Perlin = perlin; PixelSize = pixelSize; Adjustments = adjustments; Sampling = sampling;
        Post = post; PostSources = postSources; Summary = summary; Contract = contract;
    }
    /// <summary>Native host handle, kept for host-side steps that run after the kernel (DOF ordering).</summary>
    internal IntPtr Handle { get; private set; }
    /// <summary>Post-processing settings (mh_ok_get what=11), see host.cpp.</summary>
    internal float[] Post { get; }
    /// <summary>Program text of SSAO, DOF phase 1, DOF phase 2, HDR blur, chromatic aberration (null when unused).</summary>
    internal string?[] PostSources { get; }
    public bool ScreenSpaceAmbientOcclusion => Post[0] != 0;
    public bool DepthOfField => Post[8] != 0;
    public bool HdrBlur => Post[14] != 0;
    public bool ChromaticAberration => Post[17] != 0;
    /// <summary>Build options of the post engines: upstream cOpenClEngine::Build without structure defines.</summary>
    internal string PostOptions => "-w -cl-single-precision-constant -cl-denorms-are-zero -cl-mad-enable" + (Options.Contains("-cl-fast-relaxed-math") ? " -cl-fast-relaxed-math" : "") + " -DOPENCL_KERNEL_CODE";
    public void Dispose() { if (Handle != IntPtr.Zero) { OfficialKernelRenderer.DestroyHost(Handle); Handle = IntPtr.Zero; } GC.SuppressFinalize(this); }
    ~OfficialKernelScene() { if (Handle != IntPtr.Zero) OfficialKernelRenderer.DestroyHost(Handle); }
    public int Width { get; }
    public int Height { get; }
    /// <summary>OpenCL program text exactly as upstream assembles it (absolute #include paths).</summary>
    public string Source { get; }
    /// <summary>Upstream build options, including the structure #defines.</summary>
    public string Options { get; }
    public string Summary { get; }
    public string Contract { get; }
    internal byte[] Constants { get; }
    internal byte[] Dynamic { get; }
    internal byte[] Textures { get; }
    internal byte[] Perlin { get; }
    internal int PixelSize { get; }
    internal float[] Adjustments { get; }
    internal float[] Sampling { get; }
    public bool MonteCarlo => Sampling[0] != 0;
    /// <summary>nebula_mode 的場景：原版 nebula 引擎（cOpenClEngineRenderNebula）的程式、編譯參數、常數、漸層資料與資訊；其他場景為 null。</summary>
    internal OfficialNebulaScene? Nebula { get; init; }
    public bool IsNebula => Nebula is not null;
    public int MaximumSamples => MonteCarlo ? (int)Sampling[1] : 1;
    /// <summary>Program cache identity: same value means the same compiled kernel.</summary>
    /// <summary>SHA-256 of every host output that reaches the GPU or the image pipeline, for
    /// "same scene" checks (phase 4 Writer round trip): equal hashes = identical official render input.</summary>
    public IReadOnlyDictionary<string, string> PartHashes
    {
        get
        {
            static string H(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
            static byte[] F(float[] f) { var b = new byte[f.Length * 4]; Buffer.BlockCopy(f, 0, b, 0, b.Length); return b; }
            return new Dictionary<string, string>
            {
                ["source"] = H(Encoding.UTF8.GetBytes(Source)), ["options"] = H(Encoding.UTF8.GetBytes(Options)),
                ["constants"] = H(Constants), ["dynamic"] = H(Dynamic), ["textures"] = H(Textures), ["perlin"] = H(Perlin),
                ["adjustments"] = H(F(Adjustments)), ["sampling"] = H(F(Sampling)), ["post"] = H(F(Post)),
                ["postSources"] = H(Encoding.UTF8.GetBytes(string.Join("\0", PostSources.Select(s => s ?? "")))),
            };
        }
    }

    /// <summary>All parameters after upstream decode and host overrides, as upstream full settings text
    /// (native what=17, ABI 7). Lines "name value;" grouped by [section].</summary>
    public string EffectiveParameters()
    {
        if (Handle == IntPtr.Zero) throw new ObjectDisposedException(nameof(OfficialKernelScene));
        return OfficialKernelRenderer.HostText(Handle, 17);
    }

    /// <summary>Byte offsets where <see cref="Constants"/> of two scenes differ (first <paramref name="limit"/>), for diagnostics.</summary>
    public int[] ConstantDifferences(OfficialKernelScene other, int limit = 16) => Offsets(Constants, other.Constants, limit);

    /// <summary>Byte offsets where the dynamic data of two scenes differ (first <paramref name="limit"/>), for diagnostics.</summary>
    public int[] DynamicDifferences(OfficialKernelScene other, int limit = 16) => Offsets(Dynamic, other.Dynamic, limit);

    /// <summary>Dynamic data length, for diagnostics.</summary>
    public int DynamicLength => Dynamic.Length;
    public int DynamicInt(int offset) => BitConverter.ToInt32(Dynamic, offset);
    public float DynamicFloat(int offset) => BitConverter.ToSingle(Dynamic, offset);

    static int[] Offsets(byte[] a, byte[] b, int limit)
    {
        var list = new List<int>(); int n = Math.Min(a.Length, b.Length);
        for (int i = 0; i + 4 <= n && list.Count < limit; i += 4)
            if (BitConverter.ToInt32(a, i) != BitConverter.ToInt32(b, i)) list.Add(i);
        if (a.Length != b.Length && list.Count < limit) list.Add(-n);
        return list.ToArray();
    }

    public string StructureKey => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Contract + "\n" + Options + "\n" + Source)));
}

public sealed record OfficialKernelRenderOptions
{
    /// <summary>Upstream opencl_job_size_multiplier (tile size); 0 = the scene's setting (default 2).
    /// Larger tiles mean fewer launches; with the upstream value, tiles and seeds match Mandelbulber exactly.</summary>
    public int JobSizeMultiplier { get; init; }
    /// <summary>Upper bound on Monte Carlo loops (0 = the scene's DOF_samples).</summary>
    public int MaximumSamples { get; init; }
    /// <summary>First value of the per-tile seed sequence (upstream: msvcrt rand() from seed 1).</summary>
    public uint SeedBase { get; init; } = 1;
    /// <summary>Called after every Monte Carlo loop with the current film.</summary>
    public Action<RenderFrame>? Progress { get; init; }
    /// <summary>工作進度（已完成 tile、總 tile、階段），每個 tile 完成後呼叫（Viewport Progress 用）。</summary>
    public Action<long, long, string>? Work { get; init; }
}

public sealed record OfficialKernelStatistics(int Samples, int ActivePixels, int Dispatches, double BuildMilliseconds,
    bool ProgramCacheHit, double RenderMilliseconds, string StopReason);

public sealed class OfficialKernelRenderer : IDisposable
{
    const string HostDll = "Mandelhopper.OfficialKernel.Native.dll";
    const int ExpectedAbi = 10;
    // sClPixel layout of the pinned 2.34 opencl/input_data_structures.h
    const int OffsetOpacity = 0, OffsetAlpha = 2, OffsetZ = 4, OffsetColor = 8, OffsetImage = 16, OffsetWorld = 96;

    readonly GpuDevice device;
    readonly IntPtr context, queue;
    readonly Dictionary<string, (IntPtr Program, IntPtr Kernel, double BuildMs, bool CacheHit)> programs = new();
    readonly object gate = new();
    bool disposed;

    public OfficialKernelRenderer(GpuDevice device)
    {
        this.device = device;
        context = Cl.clCreateContext(IntPtr.Zero, 1, new[] { device.Handle }, IntPtr.Zero, IntPtr.Zero, out int e); Cl.Check(e, "create OpenCL context|建立 OpenCL context");
        queue = Cl.clCreateCommandQueue(context, device.Handle, 0, out e); Cl.Check(e, "create OpenCL queue|建立 OpenCL queue");
    }

    public static string HostContract
    {
        get { VerifyHost(); return Marshal.PtrToStringUTF8(Host.mh_ok_contract()) ?? ""; }
    }

    static void VerifyHost()
    {
        int abi = Host.mh_ok_abi();
        if (abi != ExpectedAbi) throw new InvalidOperationException($"⟦Official kernel native host ABI mismatch: expected {ExpectedAbi}, found {abi}. Install the matching {HostDll}.‖原版 kernel 原生主機 ABI 不符：需要 {ExpectedAbi}，實際 {abi}。請安裝相符的 {HostDll}。⟧");
    }

    /// <summary>Folder that holds upstream opencl/ and formula/opencl/ (with trailing slash).</summary>
    public static string ResolveSharedDirectory()
    {
        string? fromEnvironment = Environment.GetEnvironmentVariable("MANDELHOPPER_OFFICIAL_SHARED");
        // Inside Rhino AppContext.BaseDirectory is Rhino's own folder; the plug-in folder is where this assembly lives.
        string assemblyDirectory = Path.GetDirectoryName(typeof(OfficialKernelRenderer).Assembly.Location) ?? AppContext.BaseDirectory;
        IEnumerable<string> candidates = new[] { fromEnvironment, Path.Combine(assemblyDirectory, "OfficialKernel"), Path.Combine(AppContext.BaseDirectory, "OfficialKernel") }.Where(c => !string.IsNullOrEmpty(c))!;
        foreach (string start in new[] { assemblyDirectory, AppContext.BaseDirectory }.Distinct())
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                candidates = candidates.Append(Path.Combine(dir.FullName, "mandelhopper", "vendor", "mandelbulber2", "mandelbulber2"));
        foreach (var c in candidates)
            if (File.Exists(Path.Combine(c!, "opencl", "engines", "full_engine.cl")) && Directory.Exists(Path.Combine(c!, "formula", "opencl")))
                return Path.GetFullPath(c!).Replace('\\', '/').TrimEnd('/') + "/";
        throw new DirectoryNotFoundException("⟦Cannot find the official OpenCL source folder (opencl/ and formula/opencl/). Set it with the MANDELHOPPER_OFFICIAL_SHARED environment variable.‖找不到原版 OpenCL 原始碼資料夾（opencl/ 與 formula/opencl/）。可用環境變數 MANDELHOPPER_OFFICIAL_SHARED 指定。⟧");
    }

    /// <summary>Runs the upstream host preparation for a .fract text at the given image size.</summary>
    public static OfficialKernelScene Prepare(string fractText, int width, int height, string? sharedDirectory = null)
        => Prepare(fractText, width, height, null, sharedDirectory);

    /// <summary>Same as <see cref="Prepare(string,int,int,string?)"/>, replacing the document camera
    /// (three-point perspective, image top follows <see cref="OfficialKernelCamera.Top"/>).</summary>
    public static OfficialKernelScene Prepare(string fractText, int width, int height, OfficialKernelCamera? camera, string? sharedDirectory = null)
        => Prepare(fractText, width, height, camera, sharedDirectory, true);

    static OfficialKernelScene Prepare(string fractText, int width, int height, OfficialKernelCamera? camera, string? sharedDirectory, bool textures)
    {
        VerifyHost();
        string shared = sharedDirectory ?? ResolveSharedDirectory();
        // 貼圖：先由原版解碼出完整參數表（沒寫出的貼圖路徑是 $SHARED_DIR 預設值），再把每個貼圖路徑改成主機能讀的檔案
        if (textures) fractText = OfficialTextureFiles.Rewrite(OfficialTextureFiles.IsComplete(fractText) ? fractText : DecodeParameters(fractText, shared).ToText(), shared);
        var error = new byte[4096];
        IntPtr h = camera is null
            ? Host.mh_ok_create(Z(fractText), Z(shared), width, height, error, error.Length)
            : Host.mh_ok_create_camera_flags(Z(fractText), Z(shared), width, height, camera.ToNative(), camera.KeepLegacyCoordinates ? 1 : 0, error, error.Length);
        if (h == IntPtr.Zero) throw new InvalidOperationException("⟦Official host failed to prepare the scene‖原版主機準備場景失敗⟧: " + Host.Text(error));
        try
        {
            float[] Floats(int what) { var b = Host.Get(h, what); var f = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, f, 0, f.Length * 4); return f; }
            var dims = Host.Get(h, 6);
            var post = Floats(11);
            string? Text(int what, bool used) => used ? Encoding.UTF8.GetString(Host.Get(h, what)) : null;
            var postSources = new[] { Text(12, post[0] != 0), Text(13, post[8] != 0), Text(14, post[8] != 0), Text(15, post[14] != 0), Text(16, post[17] != 0) };
            OfficialNebulaScene? nebula = null;
            var nebulaSource = Host.Get(h, 19);
            if (nebulaSource.Length > 0)
            {
                var infoBytes = Host.Get(h, 23); var info = new double[infoBytes.Length / 8]; Buffer.BlockCopy(infoBytes, 0, info, 0, info.Length * 8);
                nebula = new OfficialNebulaScene(Encoding.UTF8.GetString(nebulaSource), Encoding.UTF8.GetString(Host.Get(h, 20)), Host.Get(h, 21), Host.Get(h, 22), info);
            }
            return new OfficialKernelScene(h, BitConverter.ToInt32(dims, 0), BitConverter.ToInt32(dims, 4),
                Encoding.UTF8.GetString(Host.Get(h, 0)), Encoding.UTF8.GetString(Host.Get(h, 1)),
                Host.Get(h, 2), Host.Get(h, 3), Host.Get(h, 4), Host.Get(h, 5), BitConverter.ToInt32(Host.Get(h, 7), 0),
                Floats(8), Floats(10), post, postSources, Encoding.UTF8.GetString(Host.Get(h, 9)), Marshal.PtrToStringUTF8(Host.mh_ok_contract()) ?? "") { Nebula = nebula };
        }
        catch { Host.mh_ok_destroy(h); throw; }
    }

    internal static void DestroyHost(IntPtr handle) => Host.mh_ok_destroy(handle);

    /// <summary>An empty 2.34 document: upstream decodes it to the defaults of a new Mandelbulber scene.</summary>
    public const string BlankDocument = "# Mandelbulber settings file\n# version 2.34\n# only modified parameters\n[main_parameters]\n";
    static OfficialParameterTable? defaults;

    /// <summary>The complete parameter table upstream decodes from a .fract text (native what=18, before any
    /// host override): every registered parameter, defaults included, legacy keys converted by upstream.</summary>
    public static OfficialParameterTable DecodeParameters(string fractText, string? sharedDirectory = null)
    {
        using var scene = Prepare(fractText, 16, 16, null, sharedDirectory, false);
        return OfficialParameterTable.Parse(HostText(scene.Handle, 18));
    }

    /// <summary>Defaults of a new upstream scene (InitParams / InitFractalParams).</summary>
    public static OfficialParameterTable DefaultParameters(string? sharedDirectory = null) => defaults ??= DecodeParameters(BlankDocument, sharedDirectory);

    /// <summary>Prepares a scene from a complete parameter table.</summary>
    public static OfficialKernelScene Prepare(OfficialParameterTable table, int width, int height, OfficialKernelCamera? camera = null, string? sharedDirectory = null)
        => Prepare(WithAutomaticLimits(table, out _, sharedDirectory, camera?.Eye).ToText(), width, height, camera, sharedDirectory);

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, double[]?> automaticLimits = new();

    /// <summary>原版 kernel 的距離估計在離原點很遠處會溢位成無限大，calculate_distance.cl 的 <c>if (isinf(out.distance)) out.distance = 0.0f;</c>
    /// 把它當成命中：相機或視線超出這個半徑（Mandelbulb 約 145）整張就變實心或背景出現球殼。原版自己的解法是 Limits：
    /// 這裡用原版「Bounding box as limits」演算法（原生 mh_ok_bounding_limits）算出碎形的包圍盒並開啟 limits_enabled，
    /// 方框外的距離改成到方框的距離，任何相機距離都能正常顯示。不處理：已開 Limits（沿用使用者的）、nebula、
    /// 含無限延伸基本幾何（平面、水面、repeat）或延伸到掃描外界之外的場景（原版 Limits 會把它們裁掉，note 註明）；有限大小的基本幾何會一起包進方框。MANDELHOPPER_OFFICIAL_AUTO_LIMITS=0 關閉（逐位元比對用）。</summary>
    public static OfficialParameterTable WithAutomaticLimits(OfficialParameterTable table, out string? note, string? sharedDirectory = null, Vector4d? eye = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        note = null;
        string? auto = Environment.GetEnvironmentVariable("MANDELHOPPER_OFFICIAL_AUTO_LIMITS");
        if (auto == "0") return table;
        const string m = "main_parameters";
        if (table.Get(m, "limits_enabled") == "true" || table.Get(m, "nebula_mode") == "true") return table;
        double Number(string key, double fallback) => double.TryParse(table.Get(m, key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : fallback;
        double outer = Number("limit_outer_bounding", 100), reach = outer / Math.Sqrt(3);
        // LIMITS_ENABLED 是編譯旗標，開了之後原版在方框內的 maxiter 判斷也不同（光暈、邊緣有細微差異），所以只在需要時才加：
        // 相機在方框（±外界/√3）外，或視線最遠會跑到外界 1.3 倍以外（溢位球殼的位置，Mandelbulb 約 145）。一般近距離畫面維持與原版逐位元相同。
        // MANDELHOPPER_OFFICIAL_AUTO_LIMITS=1 一律加（測試用）
        double[] position = eye is { } e ? new[] { e.X, e.Y, e.Z }
            : (table.Get(m, "camera") ?? "0 0 0").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) ? d : 0).Concat(new double[3]).Take(3).ToArray();
        double eyeDistance = Math.Sqrt(position.Sum(v => v * v));
        bool needed = position.Any(v => Math.Abs(v) > reach) || eyeDistance + Number("view_distance_max", 50) > outer * 1.3;
        if (!needed && auto != "1") return table;
        // 原版包圍盒掃描用完整的距離估計（含基本幾何），有限大小的基本幾何會一起包進方框；
        // 無限延伸的（平面、水面、repeat）包不住，這種場景不加，避免把它們裁掉
        bool Unbounded(string prefix)
        {
            string type = prefix.Split('_')[1];
            bool repeat = (table.Get(m, prefix + "_repeat") ?? "0 0 0").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(v => double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d) && d != 0);
            return type is "plane" or "water" || repeat;
        }
        var unbounded = table.Entries
            .Where(e => e.Section == m && e.Key.StartsWith("primitive_", StringComparison.Ordinal) && e.Key.EndsWith("_enabled", StringComparison.Ordinal) && e.Value == "true")
            .Select(e => e.Key[..^"_enabled".Length]).Where(p => p.Count(c => c == '_') >= 2 && Unbounded(p)).ToList();
        if (unbounded.Count > 0)
        {
            note = Mandelhopper.Core.Bilingual.T("Scene contains unbounded primitives (" + string.Join(", ", unbounded) + "); Limits were not added automatically on the official path (the image may turn black when the camera is far from the fractal)", "場景含無限延伸的基本幾何（" + string.Join("、", unbounded) + "），原版路徑未自動加 Limits（相機離碎形很遠時可能整張變黑）");
            return table;
        }
        string text = table.ToText();
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
        var box = automaticLimits.GetOrAdd(key, _ =>
        {
            using var scene = Prepare(text, 8, 8, null, sharedDirectory, true);
            var result = new double[6]; var error = new byte[1024];
            return Host.mh_ok_bounding_limits(scene.Handle, result, error, error.Length) == 1 ? result : null;
        });
        if (box is null) { note = "⟦Official bounding box calculation failed; Limits were not added automatically‖原版包圍盒計算失敗，未自動加 Limits⟧"; return table; }
        // 掃描從 ±limit_outer_bounding 開始：在外界上就碰到表面，表示碎形或基本幾何延伸得比外界還大（例如無限重複），方框會把它裁掉，不加
        for (int axis = 0; axis < 3; axis++)
        {
            double med = (box[axis] + box[axis + 3]) * 0.5, half = (box[axis + 3] - box[axis]) / 1.2 * 0.5;
            if (med + half >= outer * 0.999 || med - half <= -outer * 0.999)
            {
                note = Mandelhopper.Core.Bilingual.T("Scene extends beyond the official bounding-box scan range (±" + outer.ToString(System.Globalization.CultureInfo.InvariantCulture) + "); Limits were not added automatically on the official path", "場景延伸到原版包圍盒掃描範圍（±" + outer.ToString(System.Globalization.CultureInfo.InvariantCulture) + "）之外，原版路徑未自動加 Limits");
                return table;
            }
        }
        // 方框至少放大到 ±外界/√3（角落仍在外界半徑內，Mandelbulb 溢位半徑約 145）：光暈與 stepCount 成正比，
        // 方框外改用到方框的距離會改變步數，太貼的方框會在近距離畫面的背景造成方形條紋；放大後方框內的光線與原本逐步相同
        double[] lo = { Math.Min(box[0], -reach), Math.Min(box[1], -reach), Math.Min(box[2], -reach) };
        double[] hi = { Math.Max(box[3], reach), Math.Max(box[4], reach), Math.Max(box[5], reach) };
        string V(double[] v) => string.Join(" ", v.Select(x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
        return table.SetOrAdd(m, "limits_enabled", "true").SetOrAdd(m, "limit_min", V(lo)).SetOrAdd(m, "limit_max", V(hi));
    }

    /// <summary>The complete parameter table of an imported scene (phase B): decoded once by upstream, then kept.</summary>
    public static OfficialParameterTable Parameters(OfficialSceneSource source, string? sharedDirectory = null)
        => (source ?? throw new ArgumentNullException(nameof(source))).Table(document => DecodeParameters(document.Text, sharedDirectory));

    /// <summary>Prepares an imported scene from its complete parameter table (the official kernel path never reads Field/Preset).</summary>
    public static OfficialKernelScene Prepare(OfficialSceneSource source, int width, int height, OfficialKernelCamera? camera = null, string? sharedDirectory = null)
        => Prepare(Parameters(source, sharedDirectory), width, height, camera, sharedDirectory);
    /// <summary>The complete parameter table of a GH-authored scene (phase E): upstream defaults, then the Field's patch,
    /// then the Capture Preset's patch. Null with a reason when a component has no upstream form or no patch.</summary>
    public static OfficialParameterTable? ComposeParameters(FieldGraph field, CapturePreset? preset, out string? reason, string? sharedDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(field);
        reason = null;
        if (field.OfficialPatch is not { } fieldPatch) { reason = "⟦A component in the Field has no official parameter form (no patch)‖Field 中有元件還沒有原版參數形式（沒有補丁）⟧"; return null; }
        // A scene straight from Fract Scene starts from the loaded document's complete table; an unchanged imported
        // Capture Preset adds nothing (its values are that table), an edited one writes its own patch on top.
        var document = fieldPatch.Document;
        bool unchangedPreset = document is not null && OfficialImportedPresets.IsUnchangedImportOf(preset, document);
        var patch = unchangedPreset ? fieldPatch : fieldPatch.Then(OfficialPresetPatches.FromPreset(preset ?? new CapturePreset(MatchDisplayMode: false), field, fieldPatch));
        if (field.IterationFogMasks is { Count: > 0 }) patch = patch.Then(OfficialPrimitivePatches.IterationFog(field));
        if (!patch.Expressible) { reason = string.Join("；", patch.Unexpressible); return null; }
        try { return patch.ApplyTo(document is null ? DefaultParameters(sharedDirectory) : Parameters(document, sharedDirectory)); }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { reason = e.Message; return null; }
    }
    /// <summary>cOpenClWorkerThread::AddAntiAliasingParameters（opencl_worker_thread.cpp）逐行移植：第 actualDepth 層 AA 的子像素偏移。</summary>
    internal static (float X, float Y) AntiAliasingOffset(int actualDepth, int repeatIndex)
    {
        if (actualDepth <= 0) return (0f, 0f);
        int gridSize = (int)Math.Pow(3.0, (actualDepth - 1) / 2);
        int positionIndex = repeatIndex / 4;
        int xIndex = positionIndex % gridSize, yIndex = positionIndex / gridSize;
        float baseOffsetX = (xIndex - gridSize / 2) / (float)gridSize, baseOffsetY = (yIndex - gridSize / 2) / (float)gridSize;
        float gridOffset = (float)(1.0 / gridSize / 3.0);
        float smallOffsetX = 0, smallOffsetY = 0;
        if (actualDepth % 2 == 0)
            switch (repeatIndex % 4) { case 0: smallOffsetX = -gridOffset; break; case 1: smallOffsetX = gridOffset; break; case 2: smallOffsetY = -gridOffset; break; case 3: smallOffsetY = gridOffset; break; }
        else
            switch (repeatIndex % 4) { case 0: smallOffsetX = -gridOffset; smallOffsetY = -gridOffset; break; case 1: smallOffsetX = gridOffset; smallOffsetY = -gridOffset; break; case 2: smallOffsetX = -gridOffset; smallOffsetY = gridOffset; break; case 3: smallOffsetX = gridOffset; smallOffsetY = gridOffset; break; }
        return (baseOffsetX + smallOffsetX, baseOffsetY + smallOffsetY);
    }

    /// <summary>原版 nebula 引擎：cOpenClEngineRenderNebula::Render（opencl_engine_render_nebula.cpp）逐段移植。
    /// kernel Nebula(inOutImage, consts, inBuff, randomInt4) 以全域 offset 分批執行，影像緩衝累積；每次更新時
    /// color × brightness，brightness ＝ brightnessMultiplier × 像素數 ÷ 已送樣本數 ÷ √N；constant brightness 時依平均亮度調整。</summary>
    (RenderFrame Frame, OfficialKernelStatistics Statistics) RenderNebula(OfficialKernelScene scene, OfficialNebulaScene nb, OfficialKernelRenderOptions options, CancellationToken token)
    {
        lock (gate)
        {
            var (_, kernel, buildMs, cacheHit) = Program(nb.Source, nb.Options, "Nebula", scene.Contract);
            int width = scene.Width, height = scene.Height, count = width * height;
            var clock = Stopwatch.StartNew();
            var buffers = new List<IntPtr>();
            try
            {
                long workGroupSize = Cl.KernelInfo(kernel, device.Handle, 0x11B0), preferredMultiple = Cl.KernelInfo(kernel, device.Handle, 0x11B3);
                long jobUnit = Math.Max(1, workGroupSize * preferredMultiple * (options.JobSizeMultiplier > 0 ? options.JobSizeMultiplier : Math.Max(1, (long)scene.Post[21])));
                var image = new float[count * 4]; // 黑色（0,0,0,0）
                IntPtr imageBuff = Cl.CreateBuffer(context, image, 1 /*READ_WRITE*/); buffers.Add(imageBuff);
                IntPtr constBuff = Cl.CreateBuffer(context, nb.Constants, 4); buffers.Add(constBuff);
                IntPtr inBuff = Cl.CreateBuffer(context, nb.Dynamic.Length > 0 ? nb.Dynamic : new byte[16], 4); buffers.Add(inBuff);
                Cl.Arg(kernel, 0, imageBuff); Cl.Arg(kernel, 1, constBuff); Cl.Arg(kernel, 2, inBuff);
                uint lcg = options.SeedBase; int NextRand() { lcg = lcg * 214013 + 2531011; return (int)((lcg >> 16) & 0x7fff); }

                double brightnessMultiplierInit = nb.Info[2], brightnessMultiplier = brightnessMultiplierInit, n = nb.Info[4];
                bool constantBrightness = nb.Info[5] != 0;
                long samplesPerPixel = options.MaximumSamples > 0 ? Math.Min((long)nb.Info[3], options.MaximumSamples) : (long)nb.Info[3];
                long maxSamples = samplesPerPixel * width * height;
                long jobSize = jobUnit;
                int nextRefreshCounter = 2, refreshCounter = 0, dispatches = 0;
                bool lastPass = false;
                float[] post = new float[count * 3]; ushort[] alpha = new ushort[count]; float[] z = new float[count];
                Array.Fill(z, (float)nb.Info[1]);
                var world = new float[count * 3]; Array.Fill(world, float.NaN);
                var jobTimer = new Stopwatch(); var refreshTimer = new Stopwatch();
                var pacer = new GpuPacer(device);
                for (long total = 0; total < maxSamples; total += jobSize)
                {
                    token.ThrowIfCancellationRequested();
                    jobTimer.Restart();
                    Cl.ArgStruct(kernel, 3, new[] { NextRand(), NextRand(), NextRand(), NextRand() });
                    Cl.Check(Cl.clEnqueueNDRangeKernel(queue, kernel, 1, new[] { (UIntPtr)total }, new[] { (UIntPtr)jobSize }, null, 0, IntPtr.Zero, IntPtr.Zero), "dispatch Nebula|派送 Nebula");
                    Cl.Check(Cl.clFinish(queue), "wait for Nebula|等待 Nebula");
                    dispatches++;
                    pacer.Pace(token);
                    options.Work?.Invoke(total, maxSamples, $"原版 nebula 取樣 {total / 1000000} 百萬／{maxSamples / 1000000} 百萬");
                    double processingTime = Math.Max(1e-6, jobTimer.Elapsed.TotalSeconds);
                    long sent = total + jobSize;
                    float brightness = (float)(brightnessMultiplier * width * height / Math.Max(1, total) / Math.Sqrt(n));
                    nextRefreshCounter--;
                    refreshCounter++;
                    double optimalTime = Math.Min(refreshCounter * 0.1, pacer.Active ? 0.1 : 1.0); // 節流時每批最多約 0.1 秒
                    jobSize = (long)(optimalTime / processingTime * jobSize);
                    jobSize /= jobUnit; if (jobSize < 1) jobSize = 1; jobSize *= jobUnit;
                    if (jobSize > maxSamples - sent) { lastPass = true; jobSize = maxSamples - sent - 1; }
                    if (jobSize < 1) jobSize = 1;
                    if (nextRefreshCounter == 0 || lastPass || sent >= maxSamples)
                    {
                        Cl.ReadFloats(queue, imageBuff, image);
                        refreshTimer.Restart();
                        double totalBrightnessSum = 0;
                        for (int i = 0; i < count; i++)
                        {
                            float r = image[i * 4] * brightness, g = image[i * 4 + 1] * brightness, b = image[i * 4 + 2] * brightness;
                            if (constantBrightness) totalBrightnessSum += r + g + b;
                            post[i * 3] = r; post[i * 3 + 1] = g; post[i * 3 + 2] = b; alpha[i] = 65535; z[i] = image[i * 4 + 3];
                        }
                        if (constantBrightness)
                        {
                            double average = totalBrightnessSum / (count * 3.0);
                            double change = 0.015 * brightnessMultiplierInit / average;
                            brightnessMultiplier = Math.Clamp(change * brightnessMultiplier, 1e-6, 1e6);
                        }
                        options.Progress?.Invoke(Frame(scene, post, alpha, z, world));
                        nextRefreshCounter = (int)(10.0 * refreshTimer.Elapsed.TotalSeconds) + 1;
                    }
                }
                var frame = Frame(scene, post, alpha, z, world) with { ProgressStage = "Official 2.34 nebula" };
                return (frame, new OfficialKernelStatistics((int)samplesPerPixel, count, dispatches, buildMs, cacheHit, clock.Elapsed.TotalMilliseconds, null));
            }
            finally { foreach (var b in buffers) Cl.clReleaseMemObject(b); }
        }
    }
    /// <summary>出圖用：原版深度（沿正規化視線的距離）重建世界座標（背景 NaN），alpha 依背景 Viewport Alpha 合成（a ＋（1 − a）× opacity）。</summary>
    public static RenderFrame WithWorldFromDepth(RenderFrame frame, RayCamera camera, double backgroundOpacity = 1)
    {
        int w = frame.Width, h = frame.Height;
        var p = (float[])frame.Pixels.Clone();
        double sx = camera.RightExtent - camera.Left, sy = camera.Top - camera.Bottom;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int k = (y * w + x) * 8;
                float a = float.IsFinite(p[k + 3]) ? Math.Clamp(p[k + 3], 0, 1) : 1;
                p[k + 3] = backgroundOpacity >= 1 ? 1 : (float)(a + (1 - a) * backgroundOpacity);
                float depth = p[k + 4];
                if (!float.IsFinite(depth) || depth <= 0 || depth >= 1e19f) { p[k + 5] = p[k + 6] = p[k + 7] = float.NaN; continue; }
                double u = camera.Left + (x + 0.5) / w * sx, v = camera.Top - (y + 0.5) / h * sy;
                double dx = camera.Forward.X * camera.Near + camera.Right.X * u + camera.Up.X * v;
                double dy = camera.Forward.Y * camera.Near + camera.Right.Y * u + camera.Up.Y * v;
                double dz = camera.Forward.Z * camera.Near + camera.Right.Z * u + camera.Up.Z * v;
                double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (len <= 0) { p[k + 5] = p[k + 6] = p[k + 7] = float.NaN; continue; }
                p[k + 5] = (float)(camera.Eye.X + dx / len * depth); p[k + 6] = (float)(camera.Eye.Y + dy / len * depth); p[k + 7] = (float)(camera.Eye.Z + dz / len * depth);
            }
        return new RenderFrame(w, h, p) { ProgressStage = frame.ProgressStage };
    }

    internal static string HostText(IntPtr handle, int what) => Encoding.UTF8.GetString(Host.Get(handle, what));

    /// <summary>Renders a prepared scene. Pixels: 8 floats (display RGB, alpha, depth, world XYZ).</summary>
    public (RenderFrame Frame, OfficialKernelStatistics Statistics) Render(OfficialKernelScene scene, OfficialKernelRenderOptions? options = null, CancellationToken token = default)
    {
        options ??= new OfficialKernelRenderOptions();
        ObjectDisposedException.ThrowIf(disposed, this);
        if (scene.Nebula is { } nebulaScene) return RenderNebula(scene, nebulaScene, options, token);
        lock (gate)
        {
            var (_, kernel, buildMs, cacheHit) = Program(scene);
            int width = scene.Width, height = scene.Height, count = width * height, pixelSize = scene.PixelSize;
            var clock = Stopwatch.StartNew();
            var buffers = new List<IntPtr>();
            IntPtr Buffer(byte[] data) { var b = Cl.CreateBuffer(context, data, 4 /*READ_ONLY*/); buffers.Add(b); return b; }
            IntPtr session = IntPtr.Zero;
            try
            {
                // cOpenClEngine::InitOptimalJob for fractal3D: stepSize = CL_KERNEL_WORK_GROUP_SIZE *
                // PREFERRED_WORK_GROUP_SIZE_MULTIPLE * opencl_job_size_multiplier, split into a power-of-two
                // stepSizeX and stepSizeY = stepSize / stepSizeX.
                long workGroupSize = Cl.KernelInfo(kernel, device.Handle, 0x11B0), preferredMultiple = Cl.KernelInfo(kernel, device.Handle, 0x11B3);
                long stepSize = workGroupSize * preferredMultiple * (options.JobSizeMultiplier > 0 ? options.JobSizeMultiplier : Math.Max(1, (long)scene.Post[21]));
                long exp = (long)(Math.Log(Math.Sqrt(stepSize + 1)) / Math.Log(2.0));
                int stepSizeX = (int)Math.Pow(2.0, exp), stepSizeY = (int)(stepSize / stepSizeX);
                int maxWorkgroupSize = (int)Cl.DeviceSize(device.Handle, 0x1004 /*CL_DEVICE_MAX_WORK_GROUP_SIZE*/);

                var info = new int[4]; var error = new byte[1024];
                session = Host.mh_ok_mc_begin(scene.Handle, stepSizeX, stepSizeY, maxWorkgroupSize, options.MaximumSamples, info, error, error.Length);
                if (session == IntPtr.Zero) throw new InvalidOperationException("⟦Official render pipeline failed to initialize‖原版渲染流程初始化失敗⟧: " + Host.Text(error));
                int samples = info[0];
                long tilesPerLoop = Math.Max(1, ((width + stepSizeX - 1) / stepSizeX) * (long)((height + stepSizeY - 1) / stepSizeY));
                long tilesDone = 0;
                options.Work?.Invoke(0, tilesPerLoop * Math.Max(1, samples), "Official kernel sample / 原版 kernel 取樣 1/" + samples);

                // AssignParametersToKernelAdditional order: out, inBuff, inTextureBuff, consts, background, perlin, seed, aaOffset, sequenceSize, jobWidth, sequence
                IntPtr inBuff = Buffer(scene.Dynamic), texBuff = Buffer(scene.Textures), constBuff = Buffer(scene.Constants), perlinBuff = Buffer(scene.Perlin);
                IntPtr background = Cl.Background(context, Host.Get(scene.Handle, 24)); buffers.Add(background);
                long tilePixels = (long)stepSizeX * stepSizeY;
                // Two slots: the GPU renders the next tile while the host processes the previous one,
                // like the upstream worker thread / ConcurentProcessTile overlap.
                var outBuff = new IntPtr[2]; var seqBuff = new IntPtr[2];
                for (int slot = 0; slot < 2; slot++)
                {
                    outBuff[slot] = Cl.clCreateBuffer(context, 2 /*WRITE_ONLY*/, (UIntPtr)(tilePixels * pixelSize), IntPtr.Zero, out int e); Cl.Check(e, "output buffer|輸出緩衝"); buffers.Add(outBuff[slot]);
                    seqBuff[slot] = Cl.clCreateBuffer(context, 4, (UIntPtr)(tilePixels * 4), IntPtr.Zero, out e); Cl.Check(e, "pixel sequence buffer|像素序列緩衝"); buffers.Add(seqBuff[slot]);
                }
                Cl.Arg(kernel, 1, inBuff); Cl.Arg(kernel, 2, texBuff); Cl.Arg(kernel, 3, constBuff);
                Cl.Arg(kernel, 4, background); Cl.Arg(kernel, 5, perlinBuff); Cl.Arg(kernel, 7, 0L /*float2 zero: no AA offset*/);

                uint lcg = options.SeedBase; int NextRand() { lcg = lcg * 214013 + 2531011; return (int)((lcg >> 16) & 0x7fff); }
                var tileOutput = new[] { new byte[tilePixels * pixelSize], new byte[tilePixels * pixelSize] };
                var sequence = new[] { new int[tilePixels], new int[tilePixels] };
                var pins = new[] { GCHandle.Alloc(tileOutput[0], GCHandleType.Pinned), GCHandle.Alloc(tileOutput[1], GCHandleType.Pinned) };
                int dispatches = 0, loopsDone = 0;
                (int Slot, int Tile, int Loop, int AaDepth, int[] Job, int SequenceSize, IntPtr Event)? pending = null;
                int actualAADepth = 0, actualAARepeatIndex = 0; // cOpenClWorkerThread::ProcessRenderingLoop
                void Finish()
                {
                    if (pending is not { } p) return;
                    Cl.Check(Cl.clWaitForEvents(1, new[] { p.Event }), "wait for fractal3D output|等待 fractal3D 輸出");
                    Cl.clReleaseEvent(p.Event);
                    Host.mh_ok_mc_process(session, p.Tile, p.Loop, p.AaDepth, p.Job, tileOutput[p.Slot], sequence[p.Slot], p.SequenceSize);
                    pending = null;
                }
                int nextSlot = 0;
                var pacer = new GpuPacer(device);
                try
                {

                // cOpenClWorkerThread::ProcessRenderingLoop (single device: startTile = 0), with every finished
                // tile handed to the upstream ConcurentProcessTile right away.
                for (int monteCarloLoop = 1; monteCarloLoop <= samples; monteCarloLoop++)
                {
                    token.ThrowIfCancellationRequested();
                    int startTile = 0;
                    Host.mh_ok_mc_reserve(session, startTile, monteCarloLoop);
                    for (int tile = startTile; Host.mh_ok_mc_all_done(session, monteCarloLoop) == 0; tile = Host.mh_ok_mc_next_tile(session, tile, monteCarloLoop))
                    {
                        if (tile < 0) break;
                        if (Host.mh_ok_mc_tile_enabled(session, tile) == 0) continue;
                        token.ThrowIfCancellationRequested();
                        var job = new int[6];
                        if (Host.mh_ok_mc_tile(session, tile, job) == 0) continue;
                        int jobX = job[0], jobY = job[1], jobWidth = job[2], jobHeight = job[3], slot = nextSlot;
                        int sequenceSize = Host.mh_ok_mc_sequence(session, jobX, jobY, jobWidth, jobHeight, sequence[slot]);
                        Cl.Write(queue, seqBuff[slot], sequence[slot], sequenceSize);
                        Cl.Arg(kernel, 0, outBuff[slot]); Cl.Arg(kernel, 10, seqBuff[slot]);
                        Cl.Arg(kernel, 6, NextRand()); Cl.Arg(kernel, 8, sequenceSize); Cl.Arg(kernel, 9, jobWidth);
                        var (aaX, aaY) = AntiAliasingOffset(actualAADepth, actualAARepeatIndex); Cl.ArgFloat2(kernel, 7, aaX, aaY);
                        Cl.Check(Cl.clEnqueueNDRangeKernel(queue, kernel, 1, new[] { (UIntPtr)(jobX + (long)jobY * width) }, new[] { (UIntPtr)sequenceSize }, null, 0, IntPtr.Zero, IntPtr.Zero), "dispatch fractal3D|派送 fractal3D");
                        IntPtr readEvent = Cl.ReadAsync(queue, outBuff[slot], pins[slot].AddrOfPinnedObject(), (long)jobWidth * jobHeight * pixelSize);
                        Cl.clFlush(queue);
                        dispatches++;
                        Finish(); // previous tile is processed while this one renders
                        pacer.Pace(token);
                        tilesDone++;
                        options.Work?.Invoke(Math.Min(tilesDone, tilesPerLoop * monteCarloLoop), tilesPerLoop * Math.Max(1, samples), $"Official kernel sample / 原版 kernel 取樣 {monteCarloLoop}/{samples}");
                        pending = (slot, tile, monteCarloLoop, actualAADepth, job, sequenceSize, readEvent);
                        nextSlot = 1 - slot;
                    }
                    Finish();
                    loopsDone = monteCarloLoop;
                    if (monteCarloLoop == 1) actualAADepth++;
                    actualAARepeatIndex++;
                    int numberOfAARepeats = (int)Math.Pow(9.0, (actualAADepth - 1) / 2) * 4;
                    if (actualAARepeatIndex >= numberOfAARepeats) { actualAADepth++; actualAARepeatIndex = 0; }
                    if (options.Progress is not null && scene.MonteCarlo)
                    {
                        Host.mh_ok_mc_finish(session);
                        options.Progress(Frame(scene, ReadFloats(session, 1, count * 3), ReadUShorts(session, 3, count), ReadFloats(session, 2, count), ReadFloats(session, 6, count * 3)));
                    }
                }
                }
                finally { if (pending is { } left) { Cl.clWaitForEvents(1, new[] { left.Event }); Cl.clReleaseEvent(left.Event); } foreach (var pin in pins) pin.Free(); }
                Host.mh_ok_mc_finish(session); // FinallRefreshOfImage -> NullPostEffect

                var post = ReadFloats(session, 1, count * 3); var alpha = ReadUShorts(session, 3, count); var z = ReadFloats(session, 2, count);
                var colour = ReadBytes(session, 4, count * 3); var opacity = ReadUShorts(session, 5, count); var world = ReadFloats(session, 6, count * 3);
                var mask = ReadBytes(session, 7, count);
                int active = scene.MonteCarlo ? mask.Count(m => m != 0) : count;
                string reason = loopsDone < samples ? "NoiseTarget" : scene.MonteCarlo && active == 0 ? "NoiseTarget" : "MaximumSamples";
                // cRenderJob: SSAO -> DOF -> post filters (HDR blur, chromatic aberration)
                PostProcess(scene, post, alpha, z, colour, opacity, buffers, token);
                var frame = Frame(scene, post, alpha, z, world);
                return (frame, new OfficialKernelStatistics(loopsDone, active, dispatches, buildMs, cacheHit, clock.Elapsed.TotalMilliseconds, reason));
            }
            finally
            {
                if (session != IntPtr.Zero) Host.mh_ok_mc_end(session);
                foreach (var b in buffers) Cl.clReleaseMemObject(b);
            }
        }
    }

    static byte[] ReadPlane(IntPtr session, int what, long bytes)
    {
        var data = new byte[bytes];
        if (Host.mh_ok_mc_read(session, what, data, bytes) != bytes) throw new InvalidOperationException("⟦Failed to read the official image buffer‖讀取原版影像緩衝失敗⟧");
        return data;
    }
    static float[] ReadFloats(IntPtr session, int what, int count) { var b = ReadPlane(session, what, count * 4L); var f = new float[count]; System.Buffer.BlockCopy(b, 0, f, 0, b.Length); return f; }
    static ushort[] ReadUShorts(IntPtr session, int what, int count) { var b = ReadPlane(session, what, count * 2L); var u = new ushort[count]; System.Buffer.BlockCopy(b, 0, u, 0, b.Length); return u; }
    static byte[] ReadBytes(IntPtr session, int what, int count) => ReadPlane(session, what, count);

    // ---- Upstream post-processing engines: host parts ported line by line, kernels unchanged.
    void PostProcess(OfficialKernelScene scene, float[] post, ushort[] alpha, float[] z, byte[] colour, ushort[] opacity, List<IntPtr> buffers, CancellationToken token)
    {
        int width = scene.Width, height = scene.Height, n = width * height; float[] s = scene.Post;
        IntPtr Input(float[] data) { var b = Cl.CreateBuffer(context, data, 4); buffers.Add(b); return b; }
        IntPtr Output(long bytes) { var b = Cl.clCreateBuffer(context, 1 /*READ_WRITE*/, (UIntPtr)bytes, IntPtr.Zero, out int e); Cl.Check(e, "post-processing output buffer|後處理輸出緩衝"); buffers.Add(b); return b; }
        float[] Float4(float alphaScale) { var f = new float[n * 4]; for (int i = 0; i < n; i++) { f[i * 4] = post[i * 3]; f[i * 4 + 1] = post[i * 3 + 1]; f[i * 4 + 2] = post[i * 3 + 2]; f[i * 4 + 3] = alpha[i] / alphaScale; } return f; }
        void Run1D(IntPtr k) => Cl.Check(Cl.clEnqueueNDRangeKernel(queue, k, 1, null, new[] { (UIntPtr)n }, null, 0, IntPtr.Zero, IntPtr.Zero), "dispatch post-processing|派送後處理");

        // cOpenClEngineRenderSSAO::Render
        if (scene.ScreenSpaceAmbientOcclusion)
        {
            token.ThrowIfCancellationRequested();
            int quality = (int)s[2];
            var (_, k, _, _) = Program(scene.PostSources[0]!, scene.PostOptions, "SSAO", scene.Contract);
            var sineCosine = new float[2 * quality];
            for (int i = 0; i < quality; i++) { sineCosine[i] = MathF.Sin((float)i / quality * 2.0f * MathF.PI); sineCosine[i + quality] = MathF.Cos((float)i / quality * 2.0f * MathF.PI); }
            IntPtr zb = Input(z), sc = Input(sineCosine), outBuff = Output(n * 4L);
            Cl.Arg(k, 0, zb); Cl.Arg(k, 1, sc); Cl.Arg(k, 2, outBuff);
            Cl.ArgStruct(k, 3, new[] { width, height, quality, BitConverter.SingleToInt32Bits(s[1]), (int)s[3] }); // sParamsSSAO
            Run1D(k);
            var total = new float[n]; Cl.ReadFloats(queue, outBuff, total);
            float intensity = s[4];
            for (int i = 0; i < n; i++)
            {
                float shadeFactor = 1.0f / 256.0f * total[i] * intensity * (1.0f - opacity[i] / 65535.0f);
                post[i * 3] += colour[i * 3] * shadeFactor * s[5];
                post[i * 3 + 1] += colour[i * 3 + 1] * shadeFactor * s[6];
                post[i * 3 + 2] += colour[i * 3 + 2] * shadeFactor * s[7];
            }
        }

        // cOpenClEngineRenderDOF::RenderDOF (non Monte Carlo DOF)
        if (scene.DepthOfField)
        {
            token.ThrowIfCancellationRequested();
            float deep = (float)(s[9] * (width + height) / 2000.0), neutral = s[10], blurOpacity = s[12], maxRadius = s[13];
            int[] ParamsDof(bool withBlurOpacity) => new[] { width, height, 0 /*radius*/, BitConverter.SingleToInt32Bits(maxRadius), BitConverter.SingleToInt32Bits(neutral), BitConverter.SingleToInt32Bits(deep), BitConverter.SingleToInt32Bits(withBlurOpacity ? blurOpacity : 0f) };
            // phase 1 (2D, one job covering the image; output index uses get_global_size(0))
            var (_, k1, _, _) = Program(scene.PostSources[1]!, scene.PostOptions, "DOFPhase1", scene.Contract);
            IntPtr zb = Input(z), img = Input(Float4(65535.0f)), out1 = Output(n * 16L);
            Cl.Arg(k1, 0, zb); Cl.Arg(k1, 1, img); Cl.Arg(k1, 2, out1); Cl.ArgStruct(k1, 3, ParamsDof(false));
            Cl.Check(Cl.clEnqueueNDRangeKernel(queue, k1, 2, null, new[] { (UIntPtr)width, (UIntPtr)height }, null, 0, IntPtr.Zero, IntPtr.Zero), "dispatch depth of field phase 1|派送景深 phase 1");
            var r1 = new float[n * 4]; Cl.ReadFloats(queue, out1, r1);
            for (int i = 0; i < n; i++) { post[i * 3] = r1[i * 4]; post[i * 3 + 1] = r1[i * 4 + 1]; post[i * 3 + 2] = r1[i * 4 + 2]; alpha[i] = (ushort)(r1[i * 4 + 3] * 65535); }
            // host: z-buffer sort and per-pass randomization (upstream code inside the native host)
            int passes = Host.mh_ok_dof_orders(scene.Handle, z, width, height, null, null);
            var orderZ = new float[(long)passes * n]; var orderI = new int[(long)passes * n];
            if (passes > 0 && Host.mh_ok_dof_orders(scene.Handle, z, width, height, orderZ, orderI) != passes) throw new InvalidOperationException("⟦Depth of field sorting failed‖景深排序失敗⟧");
            var (_, k2, _, _) = Program(scene.PostSources[2]!, scene.PostOptions, "DOFPhase2", scene.Contract);
            for (int pass = 0; pass < passes; pass++)
            {
                token.ThrowIfCancellationRequested();
                var sorted = new int[n * 2];
                for (int i = 0; i < n; i++) { sorted[i * 2] = BitConverter.SingleToInt32Bits(orderZ[(long)pass * n + i]); sorted[i * 2 + 1] = orderI[(long)pass * n + i]; }
                var image4 = Float4(65535.0f);
                IntPtr sz = Cl.CreateBuffer(context, sorted, 4); buffers.Add(sz);
                IntPtr inImg = Input(image4), io = Cl.CreateBuffer(context, image4, 1); buffers.Add(io);
                Cl.Arg(k2, 0, sz); Cl.Arg(k2, 1, inImg); Cl.Arg(k2, 2, io); Cl.ArgStruct(k2, 3, ParamsDof(true));
                // cOpenClEngineRenderDOFPhase2::Render/ProcessQueue: consecutive launches over the depth-sorted
                // list, so later chunks composite over earlier ones. stepSize from cOpenClEngine::InitOptimalJob:
                // CL_KERNEL_WORK_GROUP_SIZE * PREFERRED_WORK_GROUP_SIZE_MULTIPLE * opencl_job_size_multiplier.
                long workGroupSize = Cl.KernelInfo(k2, device.Handle, 0x11B0), preferredMultiple = Cl.KernelInfo(k2, device.Handle, 0x11B3);
                long stepSize = workGroupSize * preferredMultiple * Math.Max(1, (long)s[21]);
                for (long pixelIndex = 0; pixelIndex < n; pixelIndex += stepSize)
                {
                    long pixelsLeft = n - pixelIndex, limitedWorkgroupSize = workGroupSize;
                    if (stepSize > pixelsLeft)
                    {
                        long mul = pixelsLeft / workGroupSize;
                        if (mul > 0) stepSize = mul * workGroupSize;
                        else { stepSize = pixelsLeft; limitedWorkgroupSize = pixelsLeft; }
                    }
                    Cl.Check(Cl.clEnqueueNDRangeKernel(queue, k2, 1, new[] { (UIntPtr)pixelIndex }, new[] { (UIntPtr)stepSize }, new[] { (UIntPtr)limitedWorkgroupSize }, 0, IntPtr.Zero, IntPtr.Zero), "dispatch depth of field phase 2|派送景深 phase 2");
                    Cl.Check(Cl.clFinish(queue), "wait for depth of field phase 2|等待景深 phase 2");
                }
                var r2 = new float[n * 4]; Cl.ReadFloats(queue, io, r2);
                for (int i = 0; i < n; i++) { post[i * 3] = r2[i * 4]; post[i * 3 + 1] = r2[i * 4 + 1]; post[i * 3 + 2] = r2[i * 4 + 2]; alpha[i] = (ushort)(r2[i * 4 + 3] * 65535.0f); }
            }
        }

        // cOpenClEngineRenderPostFilter::Render: HDR blur, then chromatic aberration
        void Filter(string source, int[] parameters)
        {
            token.ThrowIfCancellationRequested();
            var (_, k, _, _) = Program(source, scene.PostOptions, "PostFilter", scene.Contract);
            IntPtr inImg = Input(Float4(65536.0f)), outBuff = Output(n * 16L);
            Cl.Arg(k, 0, inImg); Cl.Arg(k, 1, outBuff); Cl.ArgStruct(k, 2, parameters);
            Run1D(k);
            var r = new float[n * 4]; Cl.ReadFloats(queue, outBuff, r);
            for (int i = 0; i < n; i++) { post[i * 3] = r[i * 4]; post[i * 3 + 1] = r[i * 4 + 1]; post[i * 3 + 2] = r[i * 4 + 2]; alpha[i] = (ushort)(int)(r[i * 4 + 3] * 65535); }
        }
        if (scene.HdrBlur) Filter(scene.PostSources[3]!, new[] { width, height, BitConverter.SingleToInt32Bits(s[15]), BitConverter.SingleToInt32Bits(s[16]) }); // sParamsHDRBlurCl
        if (scene.ChromaticAberration) Filter(scene.PostSources[4]!, new[] { width, height, (int)s[20], BitConverter.SingleToInt32Bits(s[18]), BitConverter.SingleToInt32Bits(s[19]) }); // sParamsChromaticAberrationCl
    }

    // cImage::CalculatePixel (gamma table on 16-bit values), returned as 0..1 floats.
    static RenderFrame Frame(OfficialKernelScene scene, float[] image, ushort[] alpha, float[] z, float[] world)
    {
        float[] a = scene.Adjustments; int count = scene.Width * scene.Height;
        var gamma = GammaTable(a[2]);
        var pixels = new float[count * 8];
        for (int i = 0; i < count; i++)
        {
            float R = image[i * 3] * a[0], G = image[i * 3 + 1] * a[0], B = image[i * 3 + 2] * a[0];
            R = (R - 0.5f) * a[1] + 0.5f; G = (G - 0.5f) * a[1] + 0.5f; B = (B - 0.5f) * a[1] + 0.5f;
            if (R < 0) R = 0; if (G < 0) G = 0; if (B < 0) B = 0;
            if (a[4] != 0) { R = MathF.Tanh(R); G = MathF.Tanh(G); B = MathF.Tanh(B); }
            float V = MathF.Sqrt(R * R * 0.299f + G * G * .587f + B * B * .114f);
            R = V + (R - V) * a[3]; G = V + (G - V) * a[3]; B = V + (B - V) * a[3];
            R = Math.Clamp(R, 0, 1); G = Math.Clamp(G, 0, 1); B = Math.Clamp(B, 0, 1);
            int k = i * 8;
            pixels[k] = gamma[(ushort)(R * 65535.0f)] / 65535f; pixels[k + 1] = gamma[(ushort)(G * 65535.0f)] / 65535f; pixels[k + 2] = gamma[(ushort)(B * 65535.0f)] / 65535f;
            pixels[k + 3] = alpha[i] / 65535f; pixels[k + 4] = z[i];
            pixels[k + 5] = world[i * 3]; pixels[k + 6] = world[i * 3 + 1]; pixels[k + 7] = world[i * 3 + 2];
        }
        return new RenderFrame(scene.Width, scene.Height, pixels) { ProgressStage = "Official 2.34 kernel" };
    }

    static readonly Dictionary<float, int[]> gammaTables = new();
    static int[] GammaTable(float imageGamma)
    {
        lock (gammaTables)
        {
            if (gammaTables.TryGetValue(imageGamma, out var t)) return t;
            t = new int[65536];
            for (int i = 0; i < 65536; i++) t[i] = (int)(MathF.Pow(i / 65536.0f, 1.0f / imageGamma) * 65535.0f);
            return gammaTables[imageGamma] = t;
        }
    }

    (IntPtr Program, IntPtr Kernel, double BuildMs, bool CacheHit) Program(OfficialKernelScene scene)
        => Program(scene.Source, scene.Options, "fractal3D", scene.Contract);

    (IntPtr Program, IntPtr Kernel, double BuildMs, bool CacheHit) Program(string source, string buildOptions, string kernelName, string contract)
    {
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(contract + "\n" + kernelName + "\n" + buildOptions + "\n" + source)));
        if (programs.TryGetValue(key, out var cached)) return cached;
        var clock = Stopwatch.StartNew();
        string driver = Cl.DeviceString(device.Handle, 0x102D /*DRIVER_VERSION*/);
        string cachePath = CachePath(key, driver);
        IntPtr program = IntPtr.Zero; bool hit = false;
        if (cachePath.Length > 0 && File.Exists(cachePath))
        {
            program = Cl.FromBinary(context, device.Handle, File.ReadAllBytes(cachePath));
            if (program != IntPtr.Zero && OpenClProgramCompiler.Run(device.Vendor, () => Cl.clBuildProgram(program, 1, new[] { device.Handle }, buildOptions, IntPtr.Zero, IntPtr.Zero)) == 0) hit = true;
            else if (program != IntPtr.Zero) { Cl.clReleaseProgram(program); program = IntPtr.Zero; }
        }
        if (!hit)
        {
            program = Cl.clCreateProgramWithSource(context, 1, new[] { source }, null, out int e); Cl.Check(e, "create OpenCL program|建立 OpenCL program");
            int built = OpenClProgramCompiler.Run(device.Vendor, () => Cl.clBuildProgram(program, 1, new[] { device.Handle }, buildOptions, IntPtr.Zero, IntPtr.Zero));
            if (built != 0) { string log = Cl.BuildLog(program, device.Handle); Cl.clReleaseProgram(program); if (Environment.GetEnvironmentVariable("MANDELHOPPER_DUMP_FAILED_KERNEL") is { Length: > 0 } dump) try { File.WriteAllText(dump, "// options: " + buildOptions + "\n" + source); } catch (IOException) { } throw new InvalidOperationException($"⟦Official kernel {kernelName} failed to compile ({built})‖原版 kernel {kernelName} 編譯失敗（{built}）：\n⟧" + log[..Math.Min(log.Length, 8000)]); }
            if (cachePath.Length > 0) try { Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!); File.WriteAllBytes(cachePath, Cl.Binary(program)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        IntPtr kernel = Cl.clCreateKernel(program, kernelName, out int ke); Cl.Check(ke, $"create {kernelName} kernel|建立 {kernelName} kernel");
        var entry = (program, kernel, clock.Elapsed.TotalMilliseconds, hit);
        programs[key] = entry;
        return entry;
    }

    string CachePath(string key, string driver)
    {
        if (Environment.GetEnvironmentVariable("MANDELHOPPER_DISABLE_PROGRAM_CACHE") == "1") return string.Empty;
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root)) return string.Empty;
        byte[] id = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", "Mandelhopper-OfficialKernel-v1", device.Name, device.Vendor, device.Version, driver, key)));
        return Path.Combine(root, "Mandelhopper", "OpenCLCache", "official-" + Convert.ToHexString(id) + ".bin");
    }

    public void Dispose()
    {
        if (disposed) return; disposed = true;
        foreach (var (program, kernel, _, _) in programs.Values) { Cl.clReleaseKernel(kernel); Cl.clReleaseProgram(program); }
        programs.Clear();
        Cl.clReleaseCommandQueue(queue); Cl.clReleaseContext(context);
    }

    static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0");

    static class Host
    {
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_abi();
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr mh_ok_contract();
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr mh_ok_create(byte[] settings, byte[] sharedDir, int width, int height, byte[] error, int capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr mh_ok_create_camera(byte[] settings, byte[] sharedDir, int width, int height, double[] camera, byte[] error, int capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr mh_ok_create_camera_flags(byte[] settings, byte[] sharedDir, int width, int height, double[] camera, int flags, byte[] error, int capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern void mh_ok_destroy(IntPtr h);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_bounding_limits(IntPtr h, double[] out6, byte[] error, int capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_get(IntPtr h, int what, byte[]? buffer, int capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr mh_ok_mc_begin(IntPtr h, int stepSizeX, int stepSizeY, int maxWorkgroupSize, int maxSamples, int[] info, byte[] error, int capacity);
        // Native messages are UTF-8 (StringBuilder marshalling would decode them with the ANSI code page).
        internal static string Text(byte[] error) { int n = Array.IndexOf(error, (byte)0); return NativeMessages.Bilingual(Encoding.UTF8.GetString(error, 0, n < 0 ? error.Length : n)); }
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern void mh_ok_mc_end(IntPtr s);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern void mh_ok_mc_reserve(IntPtr s, int tile, int loop);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_all_done(IntPtr s, int loop);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_next_tile(IntPtr s, int lastTile, int loop);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_tile_enabled(IntPtr s, int tile);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_tile(IntPtr s, int tile, int[] job);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_sequence(IntPtr s, int jobX, int jobY, int jobWidth, int jobHeight, int[] sequence);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_mc_process(IntPtr s, int tile, int loop, int aaDepth, int[] job, byte[] pixels, int[] sequence, int sequenceSize);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern void mh_ok_mc_finish(IntPtr s);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern long mh_ok_mc_read(IntPtr s, int what, byte[] data, long capacity);
        [DllImport(HostDll, CallingConvention = CallingConvention.Cdecl)] internal static extern int mh_ok_dof_orders(IntPtr h, float[] zBuffer, int width, int height, float[]? outZ, int[]? outIndex);
        internal static byte[] Get(IntPtr h, int what) { int n = mh_ok_get(h, what, null, 0); var b = new byte[Math.Max(n, 0)]; if (n > 0) mh_ok_get(h, what, b, n); return b; }
    }

    static unsafe class Cl
    {
        const string L = "OpenCL.dll";
        [DllImport(L)] internal static extern IntPtr clCreateContext(IntPtr props, uint n, IntPtr[] d, IntPtr cb, IntPtr user, out int err);
        [DllImport(L)] internal static extern IntPtr clCreateCommandQueue(IntPtr ctx, IntPtr dev, ulong props, out int err);
        [DllImport(L)] internal static extern IntPtr clCreateProgramWithSource(IntPtr ctx, uint n, string[] src, IntPtr[]? len, out int err);
        [DllImport(L)] internal static extern IntPtr clCreateProgramWithBinary(IntPtr ctx, uint n, IntPtr[] d, UIntPtr[] lens, IntPtr[] bins, int[] status, out int err);
        [DllImport(L)] internal static extern int clBuildProgram(IntPtr prog, uint n, IntPtr[] d, string opt, IntPtr cb, IntPtr user);
        [DllImport(L)] internal static extern int clGetProgramBuildInfo(IntPtr prog, IntPtr d, uint key, UIntPtr size, byte[]? v, out UIntPtr actual);
        [DllImport(L)] internal static extern int clGetProgramInfo(IntPtr prog, uint key, UIntPtr size, IntPtr v, out UIntPtr actual);
        [DllImport(L)] internal static extern int clGetDeviceInfo(IntPtr d, uint key, UIntPtr size, byte[]? v, out UIntPtr actual);
        [DllImport(L)] internal static extern IntPtr clCreateKernel(IntPtr prog, string name, out int err);
        [DllImport(L)] internal static extern IntPtr clCreateBuffer(IntPtr ctx, ulong flags, UIntPtr size, IntPtr host, out int err);
        [DllImport(L)] internal static extern IntPtr clCreateImage2D(IntPtr ctx, ulong flags, int[] format, UIntPtr w, UIntPtr h, UIntPtr pitch, IntPtr host, out int err);
        [DllImport(L)] internal static extern int clSetKernelArg(IntPtr k, uint i, UIntPtr size, IntPtr value);
        [DllImport(L)] internal static extern int clEnqueueNDRangeKernel(IntPtr q, IntPtr k, uint dim, UIntPtr[]? offset, UIntPtr[] global, UIntPtr[]? local, uint ne, IntPtr ev, IntPtr e);
        [DllImport(L)] internal static extern int clEnqueueReadBuffer(IntPtr q, IntPtr b, uint block, UIntPtr off, UIntPtr size, IntPtr ptr, uint ne, IntPtr ev, IntPtr e);
        [DllImport(L)] internal static extern int clEnqueueWriteBuffer(IntPtr q, IntPtr b, uint block, UIntPtr off, UIntPtr size, IntPtr ptr, uint ne, IntPtr ev, IntPtr e);
        [DllImport(L)] internal static extern int clReleaseMemObject(IntPtr m);
        [DllImport(L)] internal static extern int clFinish(IntPtr q);
        [DllImport(L)] internal static extern int clFlush(IntPtr q);
        [DllImport(L)] internal static extern int clWaitForEvents(uint n, IntPtr[] events);
        [DllImport(L)] internal static extern int clReleaseEvent(IntPtr e);
        [DllImport(L)] static extern int clEnqueueReadBuffer(IntPtr q, IntPtr b, uint block, UIntPtr off, UIntPtr size, IntPtr ptr, uint ne, IntPtr ev, out IntPtr e);
        internal static IntPtr ReadAsync(IntPtr q, IntPtr b, IntPtr host, long bytes) { Check(clEnqueueReadBuffer(q, b, 0, UIntPtr.Zero, (UIntPtr)bytes, host, 0, IntPtr.Zero, out IntPtr ev), "asynchronous read of fractal3D output|非同步讀回 fractal3D 輸出"); return ev; }
        [DllImport(L)] internal static extern int clGetKernelWorkGroupInfo(IntPtr k, IntPtr d, uint key, UIntPtr size, IntPtr value, out UIntPtr actual);
        internal static long DeviceSize(IntPtr d, uint key) { var b = new byte[8]; clGetDeviceInfo(d, key, (UIntPtr)8, b, out _); return BitConverter.ToInt64(b, 0); }
        internal static long KernelInfo(IntPtr k, IntPtr d, uint key) { UIntPtr v; Check(clGetKernelWorkGroupInfo(k, d, key, (UIntPtr)IntPtr.Size, (IntPtr)(&v), out _), "read kernel work-group info|讀取 kernel 工作群組資訊"); return (long)v; }
        [DllImport(L)] internal static extern int clReleaseKernel(IntPtr k);
        [DllImport(L)] internal static extern int clReleaseProgram(IntPtr p);
        [DllImport(L)] internal static extern int clReleaseCommandQueue(IntPtr q);
        [DllImport(L)] internal static extern int clReleaseContext(IntPtr c);

        internal static void Check(int e, string what) { if (e == 0) return; int bar = what.IndexOf('|'); string en = bar < 0 ? what : what[..bar], zh = bar < 0 ? what : what[(bar + 1)..]; throw new InvalidOperationException(Mandelhopper.Core.Bilingual.T($"{en} failed: OpenCL error {e}", $"{zh}失敗：OpenCL 錯誤 {e}")); }
        internal static IntPtr CreateBuffer(IntPtr ctx, byte[] data, ulong flags)
        {
            var copy = data.Length > 0 ? data : new byte[16];
            fixed (byte* p = copy) { var b = clCreateBuffer(ctx, flags | 0x20 /*COPY_HOST_PTR*/, (UIntPtr)copy.Length, (IntPtr)p, out int e); Check(e, "create input buffer|建立輸入緩衝"); return b; }
        }
        // 1x1 black background (no textured background loaded in phase 2), like PrepareBufferForBackground.
        /// <summary>原版背景貼圖（host what=24：int 寬、int 高、float4 像素）；沒有背景貼圖時是 1×1 黑色。</summary>
        internal static IntPtr Background(IntPtr ctx, byte[] data)
        {
            if (data.Length < 8) return Background(ctx);
            int w = BitConverter.ToInt32(data, 0), h = BitConverter.ToInt32(data, 4);
            if (w <= 0 || h <= 0 || data.Length < 8 + (long)w * h * 16) return Background(ctx);
            fixed (byte* p = data) { var img = clCreateImage2D(ctx, 4 | 0x20, new[] { 0x10B5 /*RGBA*/, 0x10DE /*FLOAT*/ }, (UIntPtr)w, (UIntPtr)h, (UIntPtr)(w * 16L), (IntPtr)(p + 8), out int e); Check(e, "create background image|建立背景影像"); return img; }
        }
        internal static IntPtr Background(IntPtr ctx)
        {
            var bg = new float[] { 0, 0, 0, 1 };
            fixed (float* p = bg) { var img = clCreateImage2D(ctx, 4 | 0x20, new[] { 0x10B5 /*RGBA*/, 0x10DE /*FLOAT*/ }, (UIntPtr)1, (UIntPtr)1, (UIntPtr)16, (IntPtr)p, out int e); Check(e, "create background image|建立背景影像"); return img; }
        }
        internal static void Arg(IntPtr k, uint i, IntPtr mem) { var v = mem; Check(clSetKernelArg(k, i, (UIntPtr)IntPtr.Size, (IntPtr)(&v)), $"set kernel argument {i}|設定 kernel 引數 {i} "); }
        internal static void Arg(IntPtr k, uint i, int value) { Check(clSetKernelArg(k, i, (UIntPtr)4, (IntPtr)(&value)), $"set kernel argument {i}|設定 kernel 引數 {i} "); }
        internal static IntPtr CreateBuffer(IntPtr ctx, float[] data, ulong flags) { var b = new byte[data.Length * 4]; Buffer.BlockCopy(data, 0, b, 0, b.Length); return CreateBuffer(ctx, b, flags); }
        internal static IntPtr CreateBuffer(IntPtr ctx, int[] data, ulong flags) { var b = new byte[data.Length * 4]; Buffer.BlockCopy(data, 0, b, 0, b.Length); return CreateBuffer(ctx, b, flags); }
        internal static void ArgStruct(IntPtr k, uint i, int[] words) { fixed (int* p = words) Check(clSetKernelArg(k, i, (UIntPtr)(words.Length * 4), (IntPtr)p), $"set kernel struct argument {i}|設定 kernel 結構引數 {i} "); }
        internal static void ReadFloats(IntPtr q, IntPtr b, float[] data) { fixed (float* p = data) Check(clEnqueueReadBuffer(q, b, 1, UIntPtr.Zero, (UIntPtr)(data.Length * 4L), (IntPtr)p, 0, IntPtr.Zero, IntPtr.Zero), "read post-processing output|讀回後處理輸出"); }
        internal static void ArgFloat2(IntPtr k, uint i, float x, float y) { float* v = stackalloc float[2]; v[0] = x; v[1] = y; Check(clSetKernelArg(k, i, (UIntPtr)8, (IntPtr)v), $"set kernel argument {i}|設定 kernel 引數 {i} "); }
        internal static void Arg(IntPtr k, uint i, long value) { Check(clSetKernelArg(k, i, (UIntPtr)8, (IntPtr)(&value)), $"set kernel argument {i}|設定 kernel 引數 {i} "); }
        internal static void Write(IntPtr q, IntPtr b, int[] data, int count) { fixed (int* p = data) Check(clEnqueueWriteBuffer(q, b, 1, UIntPtr.Zero, (UIntPtr)(count * 4), (IntPtr)p, 0, IntPtr.Zero, IntPtr.Zero), "write pixel sequence|寫入像素序列"); }
        internal static void Read(IntPtr q, IntPtr b, byte[] data, long bytes) { fixed (byte* p = data) Check(clEnqueueReadBuffer(q, b, 1, UIntPtr.Zero, (UIntPtr)bytes, (IntPtr)p, 0, IntPtr.Zero, IntPtr.Zero), "read fractal3D output|讀回 fractal3D 輸出"); }
        internal static string DeviceString(IntPtr d, uint key) { clGetDeviceInfo(d, key, UIntPtr.Zero, null, out var len); var b = new byte[(int)len]; clGetDeviceInfo(d, key, len, b, out _); return Encoding.ASCII.GetString(b).TrimEnd('\0'); }
        internal static string BuildLog(IntPtr prog, IntPtr d) { clGetProgramBuildInfo(prog, d, 0x1183, UIntPtr.Zero, null, out var len); var b = new byte[(int)len]; clGetProgramBuildInfo(prog, d, 0x1183, len, b, out _); return Encoding.UTF8.GetString(b).TrimEnd('\0'); }
        internal static byte[] Binary(IntPtr prog)
        {
            UIntPtr size; clGetProgramInfo(prog, 0x1165 /*BINARY_SIZES*/, (UIntPtr)8, (IntPtr)(&size), out _);
            var bytes = new byte[(int)size];
            fixed (byte* p = bytes) { IntPtr ptr = (IntPtr)p; clGetProgramInfo(prog, 0x1166 /*BINARIES*/, (UIntPtr)IntPtr.Size, (IntPtr)(&ptr), out _); }
            return bytes;
        }
        internal static IntPtr FromBinary(IntPtr ctx, IntPtr dev, byte[] bytes)
        {
            if (bytes.Length < 64) return IntPtr.Zero;
            fixed (byte* p = bytes)
            {
                var prog = clCreateProgramWithBinary(ctx, 1, new[] { dev }, new[] { (UIntPtr)bytes.Length }, new[] { (IntPtr)p }, new int[1], out int e);
                return e == 0 ? prog : IntPtr.Zero;
            }
        }
    }
}
