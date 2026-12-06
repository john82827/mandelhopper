// SPDX-License-Identifier: GPL-3.0-or-later
// 原版公式元件檢查（docs/FORMULA_COMPONENTS_PLAN.md 第 6 節）：
//  1. 438 個元件類別都能建立；GUID 與描述一致且不重複；輸入數與描述一致；面板不超過上限。
//  2. 預設值：元件（在 GH 文件中求解）輸出的 Field 補丁套到原版預設參數表，與「原版新場景只把 formula_1 換成該公式」
//     交給原版主機的輸出逐位元相同（PartHashes）。
//  3. 改值：每個輸入都改成另一個合法值，與直接把那些原版參數寫進參數表的主機輸出逐位元相同（確認 key 與格式對應）。
// 不渲染、不用 GPU；Rhino 以無視窗的 RhinoCore 在本程序內執行，不碰使用者的 Rhino。
//
//   FormulaComponentChecks --out <資料夾> [--only <內部名稱子字串>] [--no-host]
using System.Reflection;
using System.Text;
using System.Text.Json;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

/// <summary>進入點不引用任何 Grasshopper 型別，先註冊組件解析再載入檢查類別。</summary>
static class Entry
{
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
        // 以反射呼叫：JIT Main 時不能先載入引用 Grasshopper 的類別（解析器還沒註冊）
        try { return (int)Type.GetType("FormulaComponentChecks")!.GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { args })!; }
        catch (TargetInvocationException e) { Console.WriteLine(e.InnerException); return 2; }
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
}

static class FormulaComponentChecks
{
    internal const string RhinoSystem = "C:/Program Files/Rhino 8/System";

    sealed record Result(string Formula, int Id, string Tab, string Panel, int Inputs, string? Error, bool? DefaultsIdentical, bool? ChangedIdentical, string[] Parts, string? Note);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    internal static int Run(string[] args)
    {
        string Opt(string name, string fallback) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        string output = Path.GetFullPath(Opt("--out", "formula-components"));
        string only = Opt("--only", "");
        bool host = !args.Contains("--no-host");
        Directory.CreateDirectory(output);

        using var rhino = new Rhino.Runtime.InProcess.RhinoCore(new[] { "/nosplash", "/notemplate" }, Rhino.Runtime.InProcess.WindowStyle.NoWindow);
        GH_Document.EnableSolutions = false;

        // 1. 類別、GUID、面板
        var types = typeof(OfficialFormulaComponent).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(OfficialFormulaComponent).IsAssignableFrom(t)).ToArray();
        var problems = new List<string>();
        if (types.Length != OfficialFormulaCatalog.All.Count) problems.Add($"類別數 {types.Length} ≠ 描述數 {OfficialFormulaCatalog.All.Count}");
        var guids = new HashSet<Guid>();
        foreach (var t in types)
        {
            var c = (OfficialFormulaComponent)Activator.CreateInstance(t)!;
            var d = c.Descriptor;
            if (c.ComponentGuid != d.ComponentGuid) problems.Add($"{d.InternalName}: GUID 與描述不同");
            if (!guids.Add(c.ComponentGuid)) problems.Add($"{d.InternalName}: GUID 重複");
            int expected = d.Slots.Where(x => x.Section.Length == 0 || d.DefaultExpanded.Contains(x.Section)).Sum(x => x.GhInputCount) + 1;
            if (d.Slots.SelectMany(x => x.Keys).OrderBy(x => x).SequenceEqual(d.Inputs.Select(x => x.Key).OrderBy(x => x)) == false) problems.Add($"{d.InternalName}: 輸入槽沒有涵蓋全部參數");
            if (c.Params.Input.Count != expected) problems.Add($"{d.InternalName}: 輸入 {c.Params.Input.Count} ≠ {expected}");
            if (c.Category != OfficialFormulaCatalog.RibbonTab(d) || c.SubCategory != d.Panel) problems.Add($"{d.InternalName}: 分頁／面板不符");
        }
        foreach (var g in OfficialFormulaCatalog.All.GroupBy(d => (d.Tab, d.Panel)))
            if (g.Count() > 36) problems.Add($"面板 {g.Key.Tab}/{g.Key.Panel} 有 {g.Count()} 個（上限 36）");
        // 其他元件的 GUID 不得撞到
        foreach (var t in typeof(OfficialFormulaComponent).Assembly.GetTypes().Concat(typeof(Mandelhopper.Orbit.Grasshopper.RibbonCategories).Assembly.GetTypes())
                     .Where(t => !t.IsAbstract && typeof(IGH_DocumentObject).IsAssignableFrom(t) && !typeof(OfficialFormulaComponent).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) is not null))
        {
            try { if (Activator.CreateInstance(t) is IGH_DocumentObject o && guids.Contains(o.ComponentGuid)) problems.Add($"{t.Name} 的 GUID 與公式元件重複"); } catch { }
        }
        Console.WriteLine($"類別 {types.Length} 個；結構問題 {problems.Count} 個");
        foreach (var p in problems) Console.WriteLine("  " + p);

        // 2.／3. 主機輸出
        string shared = OfficialKernelRenderer.ResolveSharedDirectory();
        var defaults = OfficialKernelRenderer.DefaultParameters(shared);
        var results = new List<Result>();
        using var document = new GH_Document { Enabled = false };
        foreach (var t in types.OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            var component = (OfficialFormulaComponent)Activator.CreateInstance(t)!;
            var d = component.Descriptor;
            if (only.Length > 0 && !d.InternalName.Contains(only, StringComparison.Ordinal)) continue;
            document.AddObject(component, false);
            try { results.Add(Check(component, d, host, defaults, shared)); }
            catch (Exception e) { results.Add(new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, e.GetType().Name + ": " + e.Message, null, null, Array.Empty<string>(), null)); }
            document.RemoveObject(component, false);
            var last = results[^1];
            if (last.Error is not null || last.DefaultsIdentical == false || last.ChangedIdentical == false)
                Console.WriteLine($"{d.InternalName}: {last.Error ?? ""} 預設 {last.DefaultsIdentical} 改值 {last.ChangedIdentical} {string.Join(",", last.Parts)} {last.Note}");
        }

        int errors = results.Count(r => r.Error is not null), defaultsOk = results.Count(r => r.DefaultsIdentical == true), changedOk = results.Count(r => r.ChangedIdentical == true);
        Console.WriteLine($"公式元件 {results.Count} 個：錯誤 {errors}；預設值主機輸出相同 {defaultsOk}；改值主機輸出相同 {changedOk}");
        File.WriteAllText(Path.Combine(output, "formula-components.json"), JsonSerializer.Serialize(new { structureProblems = problems, results }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        var md = new StringBuilder("# 原版公式元件檢查\n\n");
        md.Append($"- 類別 {types.Length} 個；結構問題 {problems.Count} 個\n- 公式元件 {results.Count} 個：錯誤 {errors}；預設值主機輸出逐位元相同 {defaultsOk}；改值主機輸出逐位元相同 {changedOk}\n\n");
        foreach (var r in results.Where(r => r.Error is not null || r.DefaultsIdentical == false || r.ChangedIdentical == false))
            md.Append($"- `{r.Formula}`（{r.Id}）：{r.Error ?? ""} 預設 {r.DefaultsIdentical} 改值 {r.ChangedIdentical} {string.Join(",", r.Parts)} {r.Note}\n");
        File.WriteAllText(Path.Combine(output, "README.md"), md.ToString());
        return problems.Count == 0 && errors == 0 && (!host || defaultsOk == results.Count && changedOk == results.Count) ? 0 : 1;
    }

    static Result Check(OfficialFormulaComponent component, OfficialFormulaDescriptor d, bool host, OfficialParameterTable defaults, string shared)
    {
        // 預設值
        var field = Solve(component);
        if (field is null) return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, "沒有 Field 輸出：" + string.Join("；", component.RuntimeMessages(GH_RuntimeMessageLevel.Error).Concat(component.RuntimeMessages(GH_RuntimeMessageLevel.Remark))), null, null, Array.Empty<string>(), null);
        if (field.OfficialPatch is not { Expressible: true } patch) return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, "補丁無法表達：" + (field.OfficialPatch is null ? "沒有補丁" : string.Join("；", field.OfficialPatch.Unexpressible)), null, null, Array.Empty<string>(), null);
        if (!host) return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, null, null, null, Array.Empty<string>(), null);
        var reference = defaults.Set("main_parameters", "formula_1", d.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var parts = Compare(patch.ApplyTo(defaults), reference, shared);
        bool defaultsSame = parts.Length == 0;

        // 展開全部區塊後預設值不變（收起的區塊確實用原版預設）
        string patchText = patch.ApplyTo(defaults).ToText();
        component.SetExpanded(d.Sections);
        var allField = Solve(component);
        if (allField?.OfficialPatch is not { Expressible: true } allPatch || allPatch.ApplyTo(defaults).ToText() != patchText)
            return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, "展開全部區塊後預設值的補丁不同", defaultsSame, null, parts, null);

        // 改值：每個參數換成另一個合法值（經由輸入槽設定）
        var changedReference = reference;
        foreach (var input in d.Inputs)
        {
            object value = Changed(input);
            changedReference = changedReference.Set("fractal_1", input.Key, input.Format(value));
            component.SetValue(input.Key, value);
        }
        var changedField = Solve(component);
        if (changedField?.OfficialPatch is not { Expressible: true } changedPatch)
            return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, "改值後沒有可表達的補丁：" + string.Join("；", component.RuntimeMessages(GH_RuntimeMessageLevel.Error)), defaultsSame, null, parts, null);
        var changedParts = Compare(changedPatch.ApplyTo(defaults), changedReference, shared);
        // 存檔 → 讀回：展開狀態、輸入數與補丁都要一致
        var chunk = new GH_IO.Serialization.GH_LooseChunk("formula");
        component.Write(chunk);
        var bytes = chunk.Serialize_Binary();
        var back = new GH_IO.Serialization.GH_LooseChunk("formula"); back.Deserialize_Binary(bytes);
        var copy = (OfficialFormulaComponent)Activator.CreateInstance(component.GetType())!;
        component.OnPingDocument()?.AddObject(copy, false);
        copy.Read(back);
        var copyField = Solve(copy);
        string? note = copy.Params.Input.Count != component.Params.Input.Count || !copy.ExpandedSections.OrderBy(x => x).SequenceEqual(component.ExpandedSections.OrderBy(x => x))
            || copyField?.OfficialPatch is not { Expressible: true } cp || cp.ApplyTo(defaults).ToText() != changedPatch.ApplyTo(defaults).ToText() ? "存檔讀回後不一致" : null;
        component.OnPingDocument()?.RemoveObject(copy, false);
        // 收起區塊的值（Cluster 用）：預設版面下設定全部改值 → 補丁相同；存檔讀回與展開後也相同
        var hidden = (OfficialFormulaComponent)Activator.CreateInstance(component.GetType())!;
        component.OnPingDocument()?.AddObject(hidden, false);
        int defaultInputs = hidden.Params.Input.Count;
        foreach (var input in d.Inputs) hidden.SetHiddenValue(input.Key, Changed(input));
        string changedText = changedPatch.ApplyTo(defaults).ToText();
        string Text(GH_Component c) => Solve(c)?.OfficialPatch is { Expressible: true } p ? p.ApplyTo(defaults).ToText() : "";
        if (hidden.Params.Input.Count != defaultInputs || Text(hidden) != changedText) note ??= "收起值的補丁不同或版面改變";
        else
        {
            var hc = new GH_IO.Serialization.GH_LooseChunk("formula"); hidden.Write(hc);
            var hb = new GH_IO.Serialization.GH_LooseChunk("formula"); hb.Deserialize_Binary(hc.Serialize_Binary());
            var hcopy = (OfficialFormulaComponent)Activator.CreateInstance(component.GetType())!;
            component.OnPingDocument()?.AddObject(hcopy, false); hcopy.Read(hb);
            if (Text(hcopy) != changedText) note ??= "收起值存檔讀回後不同";
            hcopy.SetExpanded(d.Sections);
            if (Text(hcopy) != changedText) note ??= "收起值展開後不同";
            component.OnPingDocument()?.RemoveObject(hcopy, false);
        }
        component.OnPingDocument()?.RemoveObject(hidden, false);
        return new(d.InternalName, d.Id, d.Tab, d.Panel, d.Inputs.Count, note, defaultsSame, changedParts.Length == 0, parts.Concat(changedParts.Select(p => "改值:" + p)).ToArray(), null);
    }

    static void Persist<T>(GH_PersistentParam<T> p, object value) where T : class, IGH_Goo
    {
        p.PersistentData.Clear();
        switch (p)
        {
            case Param_Number n: n.SetPersistentData((double)value); break;
            case Param_Integer i: i.SetPersistentData((int)value); break;
            case Param_Boolean b: b.SetPersistentData((bool)value); break;
            case Param_Vector v: v.SetPersistentData((Rhino.Geometry.Vector3d)value); break;
        }
    }

    /// <summary>另一個合法值：數字 +0.5（整數 +1）、布林相反、選項下一個、向量各分量加不同的量。</summary>
    static object Changed(OfficialFormulaInput input) => input.DefaultValue switch
    {
        bool b => !b,
        int i when input.Type == "enum" => (i + 1) % Math.Max(1, input.Options.Count),
        int i => i + 1,
        double x => x + 0.5,
        Vector4d v => input.Type == "vector4" ? new Vector4d(v.X + .25, v.Y + .5, v.Z + .75, v.W + .125) : new Vector4d(v.X + .25, v.Y + .5, v.Z + .75, 0),
        _ => throw new NotSupportedException(),
    };

    static FieldGraph? Solve(GH_Component c)
    {
        c.ClearData(); c.ExpireSolution(false); c.CollectData(); c.ComputeData();
        return c.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
    }

    static string[] Compare(OfficialParameterTable mine, OfficialParameterTable reference, string shared)
    {
        using var a = OfficialKernelRenderer.Prepare(reference, 320, 180, null, shared);
        using var b = OfficialKernelRenderer.Prepare(mine, 320, 180, null, shared);
        var ha = a.PartHashes; var hb = b.PartHashes;
        return ha.Keys.Union(hb.Keys).Where(k => !ha.TryGetValue(k, out var x) || !hb.TryGetValue(k, out var y) || x != y).OrderBy(k => k).ToArray();
    }

    internal static string PluginFolder()
    {
        string config = AppContext.BaseDirectory.Contains(Path.DirectorySeparatorChar + "Release" + Path.DirectorySeparatorChar) ? "Release" : "Debug";
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string c = Path.Combine(dir.FullName, "src", "Mandelhopper.Grasshopper", "bin", config, "net8.0-windows");
            if (Directory.Exists(c)) return c;
        }
        throw new DirectoryNotFoundException("找不到 Mandelhopper.Grasshopper 的建置輸出");
    }
}
