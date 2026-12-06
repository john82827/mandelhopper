// SPDX-License-Identifier: GPL-3.0-or-later
// Phase C/D mapping check (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md 5): for every example the 0.3.71 GH exporter
// builds the editable graph from existing components, the data graph is solved headlessly (FractGraphCanvas.SolveData:
// pure data components only, no preview, no render, no GPU), and the patches the components produced are applied
// to the upstream defaults. The composed table is compared with the original file's table over the keys owned by
// implemented components, and the original table with those keys replaced goes to the upstream host
// (PartHashes must be identical).
//
//   GraphTableChecks --out <dir> [--examples <folder>] [--only <substring>]
//
// Runs Rhino in-process without a window (Rhino.Runtime.InProcess.RhinoCore); the user's Rhino is not touched.
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Grasshopper;
using Grasshopper.Kernel;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class GraphTableChecks
{
    sealed record Item(string Example, string Stage, string? Detail, string[] KeyDifferences, bool? HostIdentical, string? OuterField, string[]? Values = null, string[]? Rgb8 = null, string[]? Harmful = null);

    const string RhinoSystem = "C:/Program Files/Rhino 8/System";

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Environment.SetEnvironmentVariable("PATH", RhinoSystem + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        AppDomain.CurrentDomain.AssemblyResolve += (_, a) =>
        {
            string name = new AssemblyName(a.Name).Name!;
            if (name is "Mandelhopper.Grasshopper" or "Mandelhopper.Orbit.Grasshopper")
            {
                string gha = Path.Combine(PluginFolder(), name + ".gha");
                if (File.Exists(gha)) return Assembly.LoadFrom(gha);
            }
            foreach (var d in new[] { RhinoSystem + "/netcore", RhinoSystem, "C:/Program Files/Rhino 8/Plug-ins/Grasshopper" })
            {
                var p = Path.Combine(d, name + ".dll");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        return Run(args);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Run(string[] args)
    {
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string vendor = FindVendor();
        string examples = Path.GetFullPath(Opt("--examples", Path.Combine(vendor, "deploy/share/mandelbulber2/examples")));
        string output = Path.GetFullPath(Opt("--out", "graph-table"));
        string only = Opt("--only", "");
        fieldOnly = args.Contains("--field-only"); dumpAll = args.Contains("--dump-all"); dropExtra = args.Contains("--drop-extra");
        if (Opt("--dump-hybrid", "") is { Length: > 0 } dump) { dumpDir = Path.GetFullPath(dump); Directory.CreateDirectory(dumpDir); }
        Directory.CreateDirectory(output);

        using var host = new Rhino.Runtime.InProcess.RhinoCore(new[] { "/nosplash", "/notemplate" }, Rhino.Runtime.InProcess.WindowStyle.NoWindow);
        GH_Document.EnableSolutions = false;
        var server = new GH_ComponentServer();
        typeof(Instances).GetField("m_comServer", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, server);
        var parse = server.GetType().GetMethod("ParseGHA", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(Assembly), typeof(string), typeof(GH_LoadingMechanism) }, null)!;
        foreach (var ass in new[] { Assembly.LoadFrom("C:/Program Files/Rhino 8/Plug-ins/Grasshopper/Components/VectorComponents.gha"), Assembly.LoadFrom("C:/Program Files/Rhino 8/Plug-ins/Grasshopper/Components/MathComponents.gha"),
                     Assembly.LoadFrom("C:/Program Files/Rhino 8/Plug-ins/Grasshopper/GH_Util.dll"), typeof(Grasshopper.Kernel.Special.GH_Cluster).Assembly, typeof(RayMarchPreview).Assembly, typeof(Mandelhopper.Orbit.Grasshopper.RibbonCategories).Assembly })
            parse.Invoke(server, new object[] { ass, ass.Location, GH_LoadingMechanism.Direct });

        if (Opt("--userobjects", "") is { Length: > 0 } uoFolder) return UserObjects(uoFolder, output);
        if (args.Contains("--exporter")) return Exporter(examples, only, output);
        if (Opt("--pure-drop-pairs", "") is { Length: > 0 } pureDir) return PureDropPairs(examples, pureDir);
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        var defaults = OfficialKernelRenderer.DefaultParameters(shared);
        Console.WriteLine($"GH 圖對應檢查；主機合約 {OfficialKernelRenderer.HostContract}；負責元件 {string.Join("、", OfficialParameterOwnership.Owners)}");

        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only.Length == 0 || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        var items = new List<Item>();
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace('\\', '/');
            items.Add(Check(rel, file, shared, defaults));
            if (items.Count % 50 == 0) Console.WriteLine($"  {items.Count}/{files.Length}");
        }
        Report(output, items);
        Console.WriteLine($"Preview 合成（ComposeParameters）與測試合成不一致：{composeMismatch} 個");
        Console.WriteLine($"Engine=Auto 前處理改變參數表：{prepareChanged} 個");
        return 0;
    }

    static Item Check(string rel, string file, string shared, OfficialParameterTable defaults)
    {
        string? outer = null;
        try
        {
            var document = FractDocument.Read(file);
            var scene = FractScenes.Read(document, "", true);
            if (!scene.CanRender) return new(rel, "現有引擎不支援", null, Array.Empty<string>(), null, null);
            outer = Describe(scene.Field!.Root);
            FieldGraph field; CapturePreset? preset = null;
            var graphScene = scene;
            if (dropExtra)
            {
                var dropped = OfficialFormulaExtraParameters.Drop(OfficialFormulaExtraParameters.Normalize(document), out var keys);
                if (keys.Count > 0) { graphScene = FractScenes.Read(dropped, "", true); lock (droppedLog) droppedLog.Add(rel + "	" + string.Join(" ", keys)); }
            }
            using (var canvas = new FractGraphCanvas { AllowRgb8 = true }) // as the exporter: native RGB8 swatches
            {
                var builder = new FractGraphBuilder(canvas, graphScene);
                var param = builder.Field(graphScene.Field!.Root);
                var presetParam = fieldOnly ? null : builder.Settings(graphScene.Preset!, "Capture Preset");
                canvas.SolveData();
                preset = presetParam?.VolatileData.AllData(true).OfType<CapturePresetGoo>().Single().Value;
                if (Environment.GetEnvironmentVariable("MH_DEBUG_PATCH") == "1")
                    foreach (var c in canvas.Document.Objects.OfType<GH_Component>())
                        foreach (var g in c.Params.Output.SelectMany(o => o.VolatileData.AllData(true)).OfType<FieldGoo>())
                            Console.WriteLine($"DEBUG {c.Name} root={g.Value.Root.GetType().Name} patch={(g.Value.OfficialPatch is null ? (g.Value.Official is null ? "無" : "過時") : g.Value.OfficialPatch.Expressible ? "有" : "無法表達:" + string.Join("|", g.Value.OfficialPatch.Unexpressible))}");
                field = param.VolatileData.AllData(true).OfType<FieldGoo>().Single().Value;
            }
            var patch = field.OfficialPatch;
            if (patch is null) return new(rel, "沒有補丁", "最外層 Field 元件尚未產生補丁", Array.Empty<string>(), null, outer);
            if (preset is not null) patch = patch.Then(OfficialPresetPatches.FromPreset(preset, field, patch));
            if (!patch.Expressible) return new(rel, "無法表達", string.Join("；", patch.Unexpressible), Array.Empty<string>(), null, outer);
            // upstream decodes the composed text, giving every primitive / material / light it names its remaining defaults
            // the Preview's own composition (Engine=Auto) must give the same table
            if (preset is not null)
            {
                var viaPreview = OfficialKernelRenderer.ComposeParameters(field, preset, out string? composeWhy, shared);
                if (viaPreview is null) { composeMismatch++; Console.WriteLine("ComposeParameters 拒絕：" + composeWhy); }
                else if (viaPreview.Differences(patch.ApplyTo(defaults)).Any()) composeMismatch++;
                // Engine=Auto 的前處理（OfficialKernelPreset.Prepare）不能改變匯出範例的原版參數表（除了 Rhino 視窗專用的值）
                var prepared = OfficialKernelPreset.Prepare(field, preset, 0, out var prepareNotes);
                var viaAuto = OfficialKernelRenderer.ComposeParameters(field, prepared, out string? autoWhy, shared);
                var autoDiff = viaAuto is null ? new[] { "拒絕：" + autoWhy } : viaPreview is null ? Array.Empty<string>() : viaAuto.Differences(viaPreview).Select(x => $"{x.Section}/{x.Key}：{x.Mine}≠{x.Other}").ToArray();
                if (autoDiff.Length > 0) { prepareChanged++; Console.WriteLine($"前處理改變參數表 {rel}：{string.Join("、", autoDiff.Take(4))}（{string.Join("、", prepareNotes)}）"); }
            }
            var composed = OfficialKernelRenderer.DecodeParameters(patch.ApplyTo(defaults).ToText(), shared);
            var original = OfficialKernelRenderer.Parameters(scene.Official!, shared);

            // owned keys of either table (a primitive exists in a table only when the scene has it)
            var owned = original.Entries.Concat(composed.Entries.Where(e => !original.Contains(e.Section, e.Key)))
                .Where(e => Compared(e.Section, e.Key)).ToArray();
            var differences = new List<string>(); var values = new List<string>(); var rgb8 = new List<string>();
            var hybrid = original;
            foreach (var (section, key, _) in owned)
            {
                string? mine = composed.Get(section, key), value = original.Get(section, key);
                if (mine is null || value is null)
                {
                    differences.Add($"{section}/{key}"); values.Add($"{section}/{key}：GH {mine ?? "（沒有）"}｜原檔 {value ?? "（沒有）"}");
                    if (mine is not null) hybrid = hybrid.SetOrAdd(section, key, mine);
                    continue;
                }
                if (!Relevant(original, composed, section, key)) continue;
                if (!Same(mine, value))
                {
                    if (Rgb8Only(section, key, mine, value)) { rgb8.Add($"{section}/{key}"); continue; }
                    differences.Add($"{section}/{key}"); values.Add($"{section}/{key}：GH {mine}｜原檔 {value}");
                }
                hybrid = hybrid.Set(section, key, mine);
            }
            using var a = OfficialKernelRenderer.Prepare(document.Text, 320, 180, null, shared);
            using var b = OfficialKernelRenderer.Prepare(hybrid, 320, 180, null, shared);
            var ha = a.PartHashes; var hb = b.PartHashes;
            var parts = ha.Keys.Where(k => !hb.TryGetValue(k, out var v) || v != ha[k]).ToArray();
            string[]? harmful = null;
            if (dumpDir is not null && parts.Length > 0 && (dumpAll || parts.All(x => x is "constants" or "dynamic")))
            {
                // pairs for the GPU image check (PerfChecks --engine official --table-pairs): differences only in buffers
                string stem = Path.Combine(dumpDir, string.Concat(rel.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')));
                File.WriteAllText(stem + ".original.fract", document.Text);
                File.WriteAllText(stem + ".gh.txt", hybrid.ToText());
            }
            if (parts.Length > 0)
            {
                // which differing keys change the host output: with every difference reverted to the original the
                // output is identical; put the GH value back one key at a time and keep the ones that break it
                bool Same(OfficialParameterTable t) { using var x = OfficialKernelRenderer.Prepare(t, 320, 180, null, shared); var hx = x.PartHashes; return ha.All(p => hx.TryGetValue(p.Key, out var v) && v == p.Value); }
                var keys = differences.Select(k => (Section: k[..k.IndexOf('/')], Key: k[(k.IndexOf('/') + 1)..])).ToArray();
                if (Same(original))
                    harmful = keys.Where(k => composed.Get(k.Section, k.Key) is { } gh && original.Contains(k.Section, k.Key) && !Same(original.Set(k.Section, k.Key, gh)))
                        .Select(k => k.Section + "/" + k.Key).ToArray();
            }
            return new(rel, "已比對", parts.Length == 0 ? null : "主機輸出不同：" + string.Join("、", parts), differences.ToArray(), parts.Length == 0, outer, values.ToArray(), rgb8.ToArray(), harmful);
        }
        catch (Exception e) { if (Environment.GetEnvironmentVariable("MH_DEBUG_PATCH") == "1") Console.WriteLine("DEBUG " + e); return new(rel, "失敗", e.GetType().Name + "：" + e.Message.Split('\n')[0], Array.Empty<string>(), null, outer); }
    }

    /// <summary>The complete exporter (FractGhGraph.Build): generated graph and the reopened file must match the
    /// canonical import Field / preset / camera for the existing engine.</summary>
    static int Exporter(string examples, string only, string output)
    {
        var files = Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => only.Length == 0 || f.Contains(only, StringComparison.OrdinalIgnoreCase)).ToArray();
        var lines = new List<string>(); int pass = 0, blocked = 0, unsupported = 0;
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(examples, file).Replace(Path.DirectorySeparatorChar, '/');
            var doc = FractDocument.Read(file);
            if (!FractScenes.Read(doc, "", true).CanRender) { unsupported++; continue; }
            var result = FractGhGraph.Build(doc);
            if (result.Success) pass++; else { blocked++; lines.Add(rel + "：" + string.Join("；", result.Report.Where(r => r.StartsWith("BLOCK", StringComparison.Ordinal)).Take(3))); }
            if ((pass + blocked) % 100 == 0) Console.WriteLine($"  {pass + blocked}");
        }
        string summary = $"匯出器：可轉換 {pass + blocked} 個，通過 {pass}，擋下 {blocked}；現有引擎不支援 {unsupported}";
        lines.Insert(0, summary);
        File.WriteAllLines(Path.Combine(output, "exporter.txt"), lines);
        Console.WriteLine(summary);
        return blocked == 0 ? 0 : 1;
    }

    /// <summary>Saved UserObjects (earlier versions) keep loading: every Nine Slot Hybrid inside a cluster gets the
    /// official inputs appended with their automatic default (-1).</summary>
    static int UserObjects(string folder, string output)
    {
        var lines = new List<string>(); int files = 0, nine = 0, bad = 0;
        foreach (var file in Directory.GetFiles(folder, "*.ghuser", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            files++;
            var uo = new Grasshopper.Kernel.GH_UserObject(file);
            var obj = uo.InstantiateObject();
            var stack = new Stack<IGH_DocumentObject>(); stack.Push(obj);
            while (stack.Count > 0)
            {
                var o = stack.Pop();
                if (o is Grasshopper.Kernel.Special.GH_Cluster cluster) foreach (var inner in cluster.Document("")?.Objects ?? Enumerable.Empty<IGH_DocumentObject>()) stack.Push(inner);
                if (o is NineSlotHybridComponent c)
                {
                    nine++;
                    var names = c.Params.Input.Select(p => p.Name).ToArray();
                    bool ok = names.Length == 9 && names[7] == "Official Hybrid" && names[8] == "Use Default Bailout"
                        && c.Params.Input[7].VolatileDataCount + ((Grasshopper.Kernel.Parameters.Param_Integer)c.Params.Input[7]).PersistentData.DataCount > 0
                        && ((Grasshopper.Kernel.Parameters.Param_Integer)c.Params.Input[7]).PersistentData.AllData(true).Cast<Grasshopper.Kernel.Types.GH_Integer>().All(g => g.Value == -1)
                        && ((Grasshopper.Kernel.Parameters.Param_Integer)c.Params.Input[8]).PersistentData.AllData(true).Cast<Grasshopper.Kernel.Types.GH_Integer>().All(g => g.Value == -1);
                    if (!ok) { bad++; lines.Add($"{Path.GetFileName(file)}：輸入 {string.Join("、", names)}"); }
                }
            }
        }
        // Earlier saved files: a Nine Slot Hybrid with 5 (0.3.6x) or 7 (0.3.7x) inputs is read back with 9.
        foreach (int saved in new[] { 5, 7 })
        {
            var legacy = new NineSlotHybridComponent(); legacy.CreateAttributes();
            while (legacy.Params.Input.Count > saved) legacy.Params.UnregisterInputParameter(legacy.Params.Input[^1]);
            var archive = new GH_IO.Serialization.GH_Archive(); archive.CreateNewRoot(false);
            var chunk = archive.GetRootNode.CreateChunk("component"); legacy.Write(chunk);
            var restored = new NineSlotHybridComponent(); restored.CreateAttributes();
            bool read = restored.Read(archive.GetRootNode.FindChunk("component"));
            var names = restored.Params.Input.Select(p => p.Name).ToArray();
            bool ok = read && names.Length == 9 && names[5] == "Official DE Method" && names[7] == "Official Hybrid" && names[8] == "Use Default Bailout";
            if (!ok) bad++;
            lines.Add($"舊檔 {saved} 個輸入 → 讀回 {names.Length} 個：{(ok ? "通過" : "失敗 " + string.Join("、", names))}");
        }
        string summary = $"UserObject {files} 個；其中 Nine Slot Hybrid {nine} 個；輸入未正確補上 {bad} 個";
        lines.Insert(0, summary);
        File.WriteAllLines(Path.Combine(output, "userobjects.txt"), lines);
        Console.WriteLine(summary);
        return bad == 0 ? 0 : 1;
    }

    static bool fieldOnly;
    /// <summary>圖由「公式 UI 以外的參數改回預設」的文件建立，仍與原檔比對（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 8 節）。</summary>
    static bool dropExtra;
    static readonly List<string> droppedLog = new();
    static string? dumpDir;
    static int composeMismatch, prepareChanged;
    static bool dumpAll;

    // the official kernel path always replaces the camera with the viewport / Capture camera (OfficialKernelCamera)
    static readonly HashSet<string> CameraKeys = new(StringComparer.Ordinal) { "camera", "target", "camera_top", "camera_rotation", "camera_distance_to_target", "fov", "image_width", "image_height" };

    /// <summary>Keys the GH graph is responsible for: owned (Field rules, or Capture Preset for every other main parameter),
    /// rendering inputs only (paramStandard, or a dynamic primitive / material / light key), camera excluded.</summary>
    static bool Compared(string section, string key)
    {
        if (OfficialParameterOwnership.OwnerOf(section, key) is not { } owner) return false;
        if (fieldOnly && owner == OfficialParameterOwnership.CapturePreset) return false;
        if (section == "main_parameters" && (CameraKeys.Contains(key) || NotScene(key))) return false;
        var spec = FractSchema.Spec(section, key);
        return spec is null ? OfficialParameterTable.IsDynamic(section, key) : spec.StorageClass == "paramStandard";
    }

    /// <summary>Animation / output bookkeeping stored with the scene but not a rendering input of a frame.</summary>
    static bool NotScene(string key) => key.StartsWith("keyframe_", StringComparison.Ordinal) || key.StartsWith("flight_", StringComparison.Ordinal)
        || key is "image_proportion" || key.StartsWith("voxel_", StringComparison.Ordinal) || key.StartsWith("frames_per_", StringComparison.Ordinal);

    /// <summary>A colour that differs only by the RGB8 swatch quantization of the GH colour controls.</summary>
    static bool Rgb8Only(string section, string key, string mine, string original)
    {
        if (FractSchema.Spec(section, key) is not { Kind: "color" } && !(OfficialParameterTable.IsDynamic(section, key) && key.EndsWith("color", StringComparison.Ordinal))) return false;
        var a = mine.Split(' ', StringSplitOptions.RemoveEmptyEntries); var b = original.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (a.Length != 3 || b.Length != 3) return false;
        for (int i = 0; i < 3; i++)
        {
            if (!int.TryParse(a[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int x) || !int.TryParse(b[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int y)) return false;
            if (Math.Abs(x - y) > 65535 / 255 / 2 + 1) return false;
        }
        return true;
    }

    static string Describe(FieldNode root) => root switch
    {
        OrbitProgramFieldNode o => "Orbit" + (o.Program.Steps.FirstOrDefault() is Mandelhopper.Orbit.NineHybridHeaderStep h ? "/Nine" + (h.GlobalFolds is null ? "" : "+Folds") + (h.DistanceModes is null ? "" : "+Modes") : "/Single")
            + (o.DeltaRelativeStep is null ? "" : "+Delta") + (o.LinearDeOffset == 0 ? "" : "+LinearDE") + (o.SeedRepeat is null ? "" : "+SeedRepeat") + (o.SceneMaterialId == 0 ? "" : "+MaterialId"),
        FieldLimitNode l => "Limits(" + Describe(l.Input) + ")",
        FieldTransformNode t => "Placement(" + Describe(t.Input) + ")",
        FieldRepeatNode r => "Repeat(" + Describe(r.Input) + ")",
        BooleanFieldNode b => "Boolean",
        PrimitiveFieldNode => "Primitive",
        _ => root.GetType().Name
    };

    /// <summary>Slot-indexed keys matter only for a slot enabled in one of the tables.</summary>
    static bool Relevant(OfficialParameterTable original, OfficialParameterTable composed, string section, string key)
    {
        int slot = 0;
        if (section.StartsWith("fractal_", StringComparison.Ordinal)) slot = section[^1] - '0';
        else if (key.Length > 2 && key[^2] == '_' && char.IsDigit(key[^1]) && !key.StartsWith("formula_", StringComparison.Ordinal) && !key.StartsWith("fractal_enable_", StringComparison.Ordinal)) slot = key[^1] - '0';
        else if (key.StartsWith("formula_", StringComparison.Ordinal) && key != "formula_" + key[^1] && char.IsDigit(key[^1])) slot = key[^1] - '0';
        if (slot == 0) return true;
        bool On(OfficialParameterTable t) => t.Get("main_parameters", "fractal_enable_" + slot) == "true" && t.Get("main_parameters", "formula_" + slot) != "0";
        return On(original) || On(composed);
    }

    static bool Same(string x, string y)
    {
        if (string.Equals(x.Trim(), y.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        var px = x.Split(' ', StringSplitOptions.RemoveEmptyEntries); var py = y.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (px.Length != py.Length) return false;
        for (int i = 0; i < px.Length; i++)
        {
            // legacy files may use a decimal comma; upstream reads both
            bool na = double.TryParse(px[i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double a);
            bool nb = double.TryParse(py[i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double b);
            if (na && nb) { if (a != b && Math.Abs(a - b) > 1e-12 * Math.Max(Math.Abs(a), Math.Abs(b))) return false; }
            else if (!string.Equals(px[i], py[i], StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    static void Report(string output, List<Item> items)
    {
        var json = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(Path.Combine(output, "examples.json"), JsonSerializer.Serialize(new { created = DateTime.Now, owners = OfficialParameterOwnership.Owners, items }, json));
        var compared = items.Where(i => i.Stage == "已比對").ToArray();
        var md = new StringBuilder($"# GH 圖對應檢查 {DateTime.Now:yyyy-MM-dd HH:mm}\n\n負責元件：{string.Join("、", OfficialParameterOwnership.Owners)}\n\n");
        md.Append($"- 範例 {items.Count} 個\n");
        foreach (var g in items.GroupBy(i => i.Stage).OrderByDescending(g => g.Count())) md.Append($"  - {g.Key}：{g.Count()}\n");
        md.Append($"- 已比對 {compared.Length} 個：負責範圍內的 key 全部一致 {compared.Count(i => i.KeyDifferences.Length == 0)}；主機輸出逐位元相同 {compared.Count(i => i.HostIdentical == true)}\n\n");
        md.Append($"- 驗收（2026-11-23 使用者決定）：顏色在 RGB8 量化範圍內一致即算相同，主機比對時沿用原檔顏色；有這種顏色的範例：{compared.Count(i => i.Rgb8?.Length > 0)} 個範例\n\n");
        md.Append("## 影響主機輸出的 key（逐項排除；依範例數）\n\n| key | 範例數 | 例 |\n|---|---:|---|\n");
        foreach (var g in compared.Where(i => i.Harmful is not null).SelectMany(i => i.Harmful!.Select(k => (Key: k, i.Example))).GroupBy(x => x.Key).OrderByDescending(g => g.Count()).Take(60))
            md.Append($"| {g.Key} | {g.Count()} | {g.First().Example} |\n");
        md.Append($"\n主機輸出不同但沒有單一 key 造成（缺少的動態物件等）：{compared.Count(i => i.HostIdentical == false && (i.Harmful is null || i.Harmful.Length == 0))} 個\n\n");
        md.Append("## 不一致的 key：依負責群組\n\n| 群組 | 範例數 |\n|---|---:|\n");
        foreach (var g in compared.SelectMany(i => i.KeyDifferences.Select(k => (Group: GroupOf(k), i.Example))).Distinct().GroupBy(x => x.Group).OrderByDescending(g => g.Count()))
            md.Append($"| {g.Key} | {g.Count()} |\n");
        md.Append("\n## 不一致的 key（依出現範例數）\n\n| key | 範例數 | 例 |\n|---|---:|---|\n");
        foreach (var g in compared.SelectMany(i => i.KeyDifferences.Select(k => (Key: k, i.Example))).GroupBy(x => x.Key).OrderByDescending(g => g.Count()).Take(60))
            md.Append($"| {g.Key} | {g.Count()} | {g.First().Example} |\n");
        md.Append("\n## 沒有補丁：最外層 Field 結構（依範例數）\n\n");
        foreach (var g in items.Where(i => i.Stage == "沒有補丁").GroupBy(i => i.OuterField).OrderByDescending(g => g.Count()).Take(40)) md.Append($"- {g.Key}：{g.Count()}（例 {g.First().Example}）\n");
        md.Append("\n## 無法表達的原因（依範例數）\n\n");
        foreach (var g in items.Where(i => i.Stage == "無法表達").GroupBy(i => i.Detail).OrderByDescending(g => g.Count()).Take(30)) md.Append($"- {g.Key}：{g.Count()}（例 {g.First().Example}）\n");
        md.Append("\n## 失敗\n\n");
        foreach (var i in items.Where(i => i.Stage == "失敗").Take(40)) md.Append($"- {i.Example}：{i.Detail}\n");
        File.WriteAllText(Path.Combine(output, "summary.md"), md.ToString());
        if (dropExtra) File.WriteAllLines(Path.Combine(output, "dropped-extra.tsv"), droppedLog.OrderBy(l => l, StringComparer.Ordinal));
        Console.WriteLine(md.ToString().Split("\n## ")[0]);
    }

    /// <summary>Build folder of the GH plug-in in the same configuration as this test.</summary>
    /// <summary>純捨去配對：原檔參數表 vs 只把公式 UI 以外的參數改回預設的表（PerfChecks --engine official --table-pairs 用）。</summary>
    static int PureDropPairs(string examples, string folder)
    {
        Directory.CreateDirectory(folder);
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        int n = 0, identical = 0;
        foreach (var file in Directory.GetFiles(examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            var document = FractDocument.Read(file);
            var keys = OfficialFormulaExtraParameters.Find(OfficialFormulaExtraParameters.Normalize(document));
            if (keys.Count == 0) continue;
            var scene = FractScenes.Read(document, "", true);
            if (scene.Official is null) continue;
            var original = OfficialKernelRenderer.Parameters(scene.Official, shared);
            // 原版抗鋸齒尚未支援渲染；它與公式參數是否有作用無關，兩邊都關閉
            bool aa = original.Get("main_parameters", "antialiasing_enabled") == "true";
            if (aa) original = original.Set("main_parameters", "antialiasing_enabled", "false");
            // 非 Monte Carlo 景深的後處理在原版主機端不可重現（同一張表連續渲染結果不同），與公式參數無關，兩邊都關閉
            bool dof = original.Get("main_parameters", "DOF_enabled") == "true" && original.Get("main_parameters", "DOF_monte_carlo") != "true";
            if (dof) original = original.Set("main_parameters", "DOF_enabled", "false");
            var dropped = original;
            foreach (var (section, key, _) in keys) dropped = dropped.SetOrAdd(section, key, FractSchema.Default(section, key)!);
            using var a = OfficialKernelRenderer.Prepare(original, 320, 180, null, shared);
            using var b = OfficialKernelRenderer.Prepare(dropped, 320, 180, null, shared);
            var parts = a.PartHashes.Keys.Where(k => !b.PartHashes.TryGetValue(k, out var v) || v != a.PartHashes[k]).ToArray();
            n++;
            if (parts.Length == 0) { identical++; continue; }
            string rel = Path.GetRelativePath(examples, file);
            string stem = Path.Combine(folder, string.Concat(rel.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')));
            File.WriteAllText(stem + ".original.fract", original.ToText());
            File.WriteAllText(stem + ".gh.txt", dropped.ToText());
            Console.WriteLine($"{rel}{(aa ? "（兩邊關閉抗鋸齒）" : "")}{(dof ? "（兩邊關閉非 MC 景深）" : "")}：{string.Join(",", parts)}；{string.Join(" ", keys.Select(k => k.Section + "/" + k.Key))}");
        }
        Console.WriteLine($"有 UI 外參數的範例 {n} 個；捨去後主機輸出仍相同 {identical} 個；輸出配對 {n - identical} 個");
        return 0;
    }

    static string PluginFolder()
    {
        string config = AppContext.BaseDirectory.Contains(Path.DirectorySeparatorChar + "Release" + Path.DirectorySeparatorChar) ? "Release" : "Debug";
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string c = Path.Combine(dir.FullName, "src", "Mandelhopper.Grasshopper", "bin", config, "net8.0-windows");
            if (Directory.Exists(c)) return c;
        }
        throw new DirectoryNotFoundException("找不到 Mandelhopper.Grasshopper 的建置輸出");
    }

    static string GroupOf(string sectionKey)
    {
        int slash = sectionKey.IndexOf('/');
        string section = sectionKey[..slash], key = sectionKey[(slash + 1)..];
        string? owner = OfficialParameterOwnership.OwnerOf(section, key);
        return owner == OfficialParameterOwnership.CapturePreset ? "Capture Preset/" + OfficialPresetPatches.Group(key) : owner ?? "（無）";
    }

    static string FindVendor()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string c = Path.Combine(dir.FullName, "mandelhopper", "vendor", "mandelbulber2", "mandelbulber2");
            if (Directory.Exists(c)) return c;
        }
        throw new DirectoryNotFoundException("找不到 mandelhopper/vendor/mandelbulber2");
    }
}
