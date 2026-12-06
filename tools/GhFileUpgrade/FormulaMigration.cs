// SPDX-License-Identifier: GPL-3.0-or-later
// 舊公式 Cluster → 原版公式元件的遷移（docs/FORMULA_COMPONENTS_PLAN.md 第 5 節）。
//
// 原則（使用者規則）：只追加、不刪除、不移動既有物件；新元件放在既有物件右側的新區域，每個以群組標示取代哪個 Cluster；
// 舊 Cluster 留在原處並加群組標示。依功能接線：
//  - Cluster 埠有明確對照（下方表格，逐一核對過原版參數意義與 Cluster 預設值）時，接線的來源改接到新元件的對應輸入，
//    沒接線但內部值與原版預設不同時寫入新元件；
//  - 迭代、Julia、初始 W、C 倍率等欄位層級設定（原版在 Hybrid 欄位，不在公式上）有接線或不是預設時，
//    新增 Hybrid Slot → Nine Slot Hybrid 承接；
//  - Cluster 的 Field 輸出原本接到的地方改接新元件（接 Hybrid Slot 的 Field 時改接 Program 到 Hybrid Slot 的 P）。
//  只要有一個埠對不到（有接線，或內部值不是 Cluster 預設），這個 Cluster 的下游接線就不動，新元件照樣加上並列入報告。
using System.Text.RegularExpressions;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class FormulaMigration
{
    static string Norm(string s)
    {
        s = s.ToLowerInvariant().Replace("quaternion", "quat").Replace("power2", "pow2").Replace("power 2", "pow2");
        return Regex.Replace(s, "[^a-z0-9]", "");
    }

    static readonly Lazy<Dictionary<string, OfficialFormulaDescriptor>> byName = new(() =>
    {
        var map = new Dictionary<string, OfficialFormulaDescriptor>(StringComparer.Ordinal);
        foreach (var d in OfficialFormulaCatalog.All)
            foreach (var k in new[] { Norm(d.Name), Norm(d.InternalName) }) map.TryAdd(k, d);
        return map;
    });

    /// <summary>舊 Cluster 名稱 → 原版公式（名稱正規化後比對）。「Mandelbulb 2 and 3」依 Plane Mode 決定，預設 Mandelbulb 2。</summary>
    public static OfficialFormulaDescriptor? Formula(string clusterName) =>
        clusterName == "Mandelbulb 2 and 3" ? OfficialFormulaCatalog.Get("mandelbulb2") : byName.Value.TryGetValue(Norm(clusterName), out var d) ? d : null;

    /// <summary>Cluster 埠 → 公式元件輸入（名稱正規化後相同；不含群組後綴）。只供盤點參考，遷移用下方明確的對照表。</summary>
    public static OfficialFormulaInput? MatchInput(OfficialFormulaDescriptor d, string port)
    {
        string n = Norm(port);
        return d.Inputs.FirstOrDefault(i => Norm(i.Name) == n) ?? d.Inputs.FirstOrDefault(i => Norm(Regex.Replace(i.Name, @"\s*\(.*\)$", "")) == n) ?? d.Inputs.FirstOrDefault(i => Norm(i.Key) == n);
    }

    // ---- 對照表 ----
    enum Conv { Same, Sqrt, RadToDeg, XyOnly, AbsMask, RotationEnable, PlaneMode }
    sealed record Map(string Port, string Key, Conv Conv = Conv.Same);

    /// <summary>欄位層級（Hybrid Slot／Nine Slot Hybrid）的埠：所有公式 Cluster 共用。</summary>
    static readonly string[] SlotPorts = { "Iterations", "Julia", "Julia Constant", "Julia W", "Initial W", "C Pixel Multiplier", "C Pixel W Multiplier" };

    /// <summary>逐一核對過的 Cluster（Cluster 預設值＝原版預設值；埠的意義對到原版參數）。其他 Cluster 只加新元件、不改接線。</summary>
    static readonly Dictionary<string, Map[]> Tables = new(StringComparer.Ordinal)
    {
        ["Mandelbox"] = new Map[]
        {
            new("Scale", "mandelbox_scale"), new("Fold Limit", "mandelbox_folding_limit"), new("Fold Value", "mandelbox_folding_value"),
            new("Min Radius Squared", "mandelbox_folding_min_radius", Conv.Sqrt), new("Fixed Radius Squared", "mandelbox_folding_fixed_radius", Conv.Sqrt),
            new("Sphere Fold Offset", "mandelbox_offset"), new("Fold Color Weights", "mandelbox_color"),
            new("Inner Fold Color", "mandelbox_color_Sp1"), new("Outer Fold Color", "mandelbox_color_Sp2"),
        },
        ["Menger Sponge"] = new Map[] { new("Scale", "transf_scale_3") },
        // 使用者確認（2026-11-26）：這個 Cluster 沒有使用者自訂的參數，內部值是早期統一加上的展示值 → 未接線的埠一律用原版預設
        ["JosLeys-Kleinian"] = new Map[] { new("Spheres", "transf_spheres_enabled") },
        ["Xenodreambuie"] = new Map[] { new("Power", "power"), new("Alpha Radians", "alpha_angle_offset", Conv.RadToDeg), new("Beta Radians", "beta_angle_offset", Conv.RadToDeg) },
        ["Mandelbulb 2 and 3"] = new Map[] { new("Plane Mode", "", Conv.PlaneMode) },
        ["Mandelbar"] = new Map[]
        {
            new("Absolute Enabled", "transf_function_enabled_false"), new("Absolute Axes", "", Conv.AbsMask),
            new("Coefficient XYZ", "transf_constant_multiplier_122"), new("Formula Offset", "transf_addition_constant"),
            new("Rotation Enabled", "transf_rotation", Conv.RotationEnable), new("Rotation Degrees", "transf_rotation"),
            new("DE Correction", "analyticDE_enabled_false"), new("DE Multiplier", "analyticDE_scale_1"), new("DE Offset", "analyticDE_offset_0"),
        },
        ["Amazing Surf"] = new Map[]
        {
            new("Fold Limits", "transf_addition_constant_111", Conv.XyOnly), new("Scale", "mandelbox_scale"), new("Scale Vary", "mandelbox_vary_scale_vary"),
            new("Minimum Radius", "transf_minimum_radius_05"), new("Scale Blend", "transf_scale_1"), new("Cylindrical", "transf_function_enabled_false"),
            new("Swapped C Pixel", "transf_addCpixel_enabled_false"), new("Swapped C Multiplier", "transf_constant_multiplier_111"),
            new("Rotation Enabled", "transf_rotation", Conv.RotationEnable), new("Rotation Degrees", "transf_rotation"),
        },
    };

    // ---- 遷移 ----
    public sealed record Result(List<string> Report, int AddedObjects, int Rewired, int Replaced, int AddedOnly);

    // 舊公式 Cluster → 原版公式元件的遷移（--migrate-formulas）已在 0.3.77-beta.20 隨舊 Cluster 工廠一起移除；
    // 這裡只留其他工具共用的對照與局部求解。
    static object? SlotDefault(string port) => port switch
    {
        "Iterations" => 250, "Julia" => false, "Julia Constant" => new Rhino.Geometry.Vector3d(0, 0, 0), "Julia W" => 0.0, "Initial W" => 0.0,
        "C Pixel Multiplier" => new Rhino.Geometry.Vector3d(1, 1, 1), "C Pixel W Multiplier" => 1.0, _ => null,
    };

    static object? Convert(Conv conv, object? value, OfficialFormulaInput input) => (conv, value) switch
    {
        (Conv.Same, double v) when input.Type == "integer" => (int)Math.Round(v),
        (Conv.Same, int v) when input.Type == "number" => (double)v,
        (Conv.Same, _) => value,
        (Conv.Sqrt, double v) when v >= 0 => Math.Sqrt(v),
        (Conv.RadToDeg, double v) => v * 180 / Math.PI,
        (Conv.XyOnly, Rhino.Geometry.Vector3d v) => new Rhino.Geometry.Vector3d(v.X, v.Y, ((Vector4d)input.DefaultValue).Z),
        _ => null,
    };

    static void Persist(IGH_Param p, object value)
    {
        switch (p)
        {
            case Param_Number n: n.PersistentData.Clear(); n.SetPersistentData(System.Convert.ToDouble(value)); break;
            case Param_Integer i: i.PersistentData.Clear(); i.SetPersistentData(System.Convert.ToInt32(value)); break;
            case Param_Boolean b: b.PersistentData.Clear(); b.SetPersistentData((bool)value); break;
            case Param_Vector v: v.PersistentData.Clear(); v.SetPersistentData((Rhino.Geometry.Vector3d)value); break;
            default: throw new NotSupportedException(p.GetType().Name);
        }
    }

    static bool Same(object? a, object? b) => (a, b) switch
    {
        (null, _) or (_, null) => false,
        (double x, double y) => Math.Abs(x - y) <= 1e-12 * Math.Max(1, Math.Abs(y)),
        (int x, double y) => x == y, (double x, int y) => x == y,
        (Rhino.Geometry.Vector3d x, Rhino.Geometry.Vector3d y) => (x - y).Length <= 1e-12,
        _ => Equals(a, b),
    };

    static string Show(object? v) => v switch { double d => d.ToString("R", System.Globalization.CultureInfo.InvariantCulture), Rhino.Geometry.Vector3d x => $"({x.X}, {x.Y}, {x.Z})", _ => v?.ToString() ?? "（無）" };

    /// <summary>Cluster 內部：輸入掛鉤 → relay → InputDefault 選擇器，選擇器的第二個輸入是 Cluster 內的預設控制項。</summary>
    static object? InternalValue(GH_Cluster cluster, string port)
    {
        var inner = cluster.Document("");
        var hook = inner?.Objects.OfType<GH_ClusterInputHook>().FirstOrDefault(h => h.Name == port);
        if (hook is null) return null;
        foreach (var relay in hook.Recipients)
            foreach (var selector in relay.Recipients.Select(r => r.Attributes.GetTopLevel.DocObject).OfType<GH_Component>())
                if (selector.Params.Input.Count > 1 && selector.Params.Input[1].Sources.FirstOrDefault() is { } control)
                    return ControlValue(control);
        return null;
    }

    static object? ControlValue(IGH_Param control) => control switch
    {
        GH_NumberSlider s => (double)s.CurrentValue,
        GH_BooleanToggle t => t.Value,
        GH_ValueList l => int.TryParse(l.FirstSelectedItem?.Expression, out var i) ? i : null,
        Param_Vector v => v.PersistentData.AllData(true).OfType<GH_Vector>().FirstOrDefault()?.Value,
        Param_Integer n => n.PersistentData.AllData(true).OfType<GH_Integer>().FirstOrDefault()?.Value,
        Param_Number n => n.PersistentData.AllData(true).OfType<GH_Number>().FirstOrDefault()?.Value,
        Param_Boolean b => b.PersistentData.AllData(true).OfType<GH_Boolean>().FirstOrDefault()?.Value,
        _ => null,
    };

    static int SourceInt(IGH_Param p) => p.Sources.FirstOrDefault() is { } s && ControlValue(s) is { } v ? System.Convert.ToInt32(v) : 0;

    // ---- 局部求解 ----
    static bool Forbidden(IGH_DocumentObject o) => o.Name.Contains("Preview", StringComparison.Ordinal) || o.Name.Contains("Capture", StringComparison.Ordinal) && o is not CapturePresetSettings
        || o.Name.Contains("Render", StringComparison.Ordinal) || o.Name.StartsWith("Fract ", StringComparison.Ordinal);

    /// <summary>只求解指定物件、它們的上游與下游兩層資料元件；回傳錯誤與公式元件的補丁狀態。</summary>
    public static List<string> Verify(GH_Document doc, IEnumerable<IGH_DocumentObject> created)
    {
        var lines = new List<string>();
        var targets = new List<IGH_DocumentObject>();
        foreach (var o in created.Where(o => o is IGH_ActiveObject))
        {
            targets.Add(o);
            var frontier = new List<IGH_DocumentObject> { o };
            for (int depth = 0; depth < 2; depth++)
            {
                frontier = frontier.SelectMany(x => x is IGH_Component c ? c.Params.Output.SelectMany(p => p.Recipients) : Enumerable.Empty<IGH_Param>())
                    .Select(r => r.Attributes.GetTopLevel.DocObject).Where(x => !Forbidden(x)).Distinct().ToList();
                targets.AddRange(frontier);
            }
        }
        var done = new HashSet<Guid>();
        void Solve(IGH_DocumentObject o)
        {
            if (!done.Add(o.InstanceGuid) || Forbidden(o)) return;
            IEnumerable<IGH_Param> inputs = o is IGH_Component c ? c.Params.Input : o is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
            foreach (var s in inputs.SelectMany(p => p.Sources)) Solve(s.Attributes.GetTopLevel.DocObject);
            if (o is IGH_ActiveObject a) { a.ClearData(); a.ExpireSolution(false); a.CollectData(); a.ComputeData(); }
        }
        foreach (var t in targets.Distinct()) Solve(t);
        int formulas = 0, withPatch = 0;
        foreach (var t in targets.Distinct().OfType<GH_Component>())
        {
            foreach (var m in t.RuntimeMessages(GH_RuntimeMessageLevel.Error)) lines.Add($"{t.Name}（{t.NickName}）錯誤：{m}");
            if (t is OfficialFormulaComponent f)
            {
                formulas++;
                var field = f.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
                if (field?.OfficialPatch is { Expressible: true }) withPatch++;
                else lines.Add($"{f.Name}：Field {(field is null ? "沒有輸出" : "沒有可表達的原版補丁")}");
            }
            if (t is NineSlotHybridComponent n && !created.Contains(n))
            {
                var field = n.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
                lines.Add($"既有 Nine Slot Hybrid @({n.Attributes.Pivot.X:0},{n.Attributes.Pivot.Y:0})：" + (field is null ? "沒有輸出" : field.OfficialPatch is { Expressible: true } ? "輸出帶原版補丁（Engine=Auto 可走原版 kernel）" : "輸出沒有可表達的原版補丁：" + (field.OfficialPatch is null ? "無" : string.Join("；", field.OfficialPatch.Unexpressible))));
            }
        }
        lines.Insert(0, $"公式元件 {formulas} 個求解，Field 帶原版補丁 {withPatch} 個；求解物件 {done.Count} 個");
        return lines;
    }

    /// <summary>唯讀：只求解某物件與它的上游（不碰 Preview／Capture／GPU）。</summary>
    public static void SolveUpstream(IGH_DocumentObject target, HashSet<Guid>? done = null)
    {
        done ??= new HashSet<Guid>();
        if (!done.Add(target.InstanceGuid) || Forbidden(target)) return;
        IEnumerable<IGH_Param> inputs = target is IGH_Component c ? c.Params.Input : target is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
        foreach (var s in inputs.SelectMany(p => p.Sources)) SolveUpstream(s.Attributes.GetTopLevel.DocObject, done);
        if (target is IGH_ActiveObject a) { a.ClearData(); a.ExpireSolution(false); a.CollectData(); a.ComputeData(); }
    }
}
