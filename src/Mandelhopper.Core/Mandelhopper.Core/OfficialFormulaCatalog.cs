// SPDX-License-Identifier: GPL-3.0-or-later
// 原版公式元件描述（docs/FORMULA_COMPONENTS_PLAN.md）：由 tools/Generate-FormulaComponents.py 從原版 formula/ui/*.ui 產生，
// 內嵌為資源。每個公式元件的輸入就是原版 GUI 的參數（順序、標籤、群組），值寫成 fractal_N 的原版參數，
// 再交給與 .fract 匯入相同的 OfficialFormulaSource（原版參數建構與前處理），不另寫任何公式實作。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mandelhopper.Orbit;

namespace Mandelhopper.Core;

public sealed record OfficialFormulaInput(string Key, string Name, string NickName, string Type, string Default, string? Group, string? EnabledBy,
    bool GroupToggle, string? Components, IReadOnlyList<string> Options, string? UiMinimum, string? UiMaximum)
{
    /// <summary>原版 schema 的預設值，轉成 GH 輸入的值型別（向量為 XYZW）。</summary>
    public object DefaultValue => Parse(Default);

    public object Parse(string text) => Type switch
    {
        "boolean" => FractDocument.Boolean(text),
        "integer" => (int)FractDocument.Number(text),
        "number" => FractDocument.Number(text),
        "vector3" => FractDocument.Vector(text, 3),
        "vector4" => FractDocument.Vector(text, 4),
        "enum" => EnumIndex(text),
        _ => throw new NotSupportedException("⟦Unknown formula parameter type‖未知的公式參數型別⟧: " + Type),
    };

    public int EnumIndex(string text)
    {
        int at = Options.ToList().IndexOf(text.Trim());
        if (at >= 0) return at;
        return (int)FractDocument.Number(text);
    }

    /// <summary>GH 輸入值 → .fract 文字（原版參數格式）。</summary>
    public string Format(object value) => Type switch
    {
        "boolean" => (bool)value ? "true" : "false",
        "integer" => ((int)value).ToString(CultureInfo.InvariantCulture),
        "number" => FractDocument.FormatNumber((double)value),
        "vector3" => FractDocument.FormatVector((Vector4d)value),
        "vector4" => string.Join(" ", new[] { ((Vector4d)value).X, ((Vector4d)value).Y, ((Vector4d)value).Z, ((Vector4d)value).W }.Select(FractDocument.FormatNumber)),
        "enum" => (int)value >= 0 && (int)value < Options.Count ? Options[(int)value] : throw new ArgumentException(Name + "⟦: option out of range‖選項超出範圍 0..⟧" + (Options.Count - 1)),
        _ => throw new NotSupportedException("⟦Unknown formula parameter type‖未知的公式參數型別⟧: " + Type),
    };

    /// <summary>值是否等於原版預設（等於時不寫入，保留原版預設文字）。</summary>
    public bool IsDefault(object value) => Type switch
    {
        "vector3" => ((Vector4d)value).X == ((Vector4d)DefaultValue).X && ((Vector4d)value).Y == ((Vector4d)DefaultValue).Y && ((Vector4d)value).Z == ((Vector4d)DefaultValue).Z,
        _ => Equals(value, DefaultValue),
    };
}

/// <summary>GH 輸入槽（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 9 節）：一個或多個原版參數。Kind：number、integer、boolean、vector3、
/// vector4（XYZ＋W 兩個 GH 輸入）、enum、bool3（三個 x／y／z 布林 → 0/1 向量）、domain（start／stop iteration → 區間）。
/// Section 空字串＝主要層；Tier：main、section、extra。</summary>
public sealed record OfficialFormulaSlot(string Kind, IReadOnlyList<string> Keys, string Name, string NickName, string Section, string Tier)
{
    public int GhInputCount => Kind == "vector4" ? 2 : 1;
}

public sealed record OfficialFormulaDescriptor(int Id, string InternalName, string Name, string Family, string Tab, string Panel, int PanelIndex, int Section,
    Guid ComponentGuid, double DefaultBailout, IReadOnlyList<OfficialFormulaInput> Inputs, IReadOnlyList<OfficialFormulaSlot> Slots, IReadOnlyList<string> DefaultExpanded)
{
    public OfficialFormulaInput Input(string key) => Inputs.First(i => i.Key == key);
    public IReadOnlyList<string> Sections => Slots.Select(s => s.Section).Where(s => s.Length > 0).Distinct().ToArray();
    public int SlotOf(string key) { for (int i = 0; i < Slots.Count; i++) if (Slots[i].Keys.Contains(key)) return i; return -1; }

    /// <summary>以「key → GH 值」建立原版公式來源；沒有給的 key 用原版預設。</summary>
    public OrbitRecipe Create(IReadOnlyDictionary<string, object> values, bool? addConstant, out IReadOnlyDictionary<string, string> overrides) =>
        Create(Inputs.Select(i => values.TryGetValue(i.Key, out var v) ? v : i.DefaultValue).ToArray(), addConstant, out overrides);

    public bool IsTransform => Tab == "Transforms";

    /// <summary>以元件輸入建立原版公式來源。values 依 Inputs 順序；與預設相同的值不寫入。</summary>
    public OrbitRecipe Create(IReadOnlyList<object> values, bool? addConstant, out IReadOnlyDictionary<string, string> overrides)
    {
        if (values.Count != Inputs.Count) throw new ArgumentException($"⟦{Name}: expected {Inputs.Count} values, got {values.Count}‖需要 {Inputs.Count} 個值，收到 {values.Count} 個⟧");
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < Inputs.Count; i++)
            if (!Inputs[i].IsDefault(values[i])) map[Inputs[i].Key] = Inputs[i].Format(values[i]);
        overrides = map;
        return OfficialFormulaSource.Create(Id, map, addConstant);
    }
}

public static class OfficialFormulaCatalog
{
    public const string FormulasTab = "Mandelhopper Formulas";
    public const string TransformsTab = "Mandelhopper Transforms";

    static readonly Lazy<IReadOnlyList<OfficialFormulaDescriptor>> all = new(Load);
    static readonly Lazy<Dictionary<string, OfficialFormulaDescriptor>> byName = new(() => all.Value.ToDictionary(d => d.InternalName, StringComparer.Ordinal));
    static readonly Lazy<Dictionary<int, OfficialFormulaDescriptor>> byId = new(() => all.Value.ToDictionary(d => d.Id));

    public static IReadOnlyList<OfficialFormulaDescriptor> All => all.Value;
    public static OfficialFormulaDescriptor Get(string internalName) => byName.Value.TryGetValue(internalName, out var d) ? d : throw new ArgumentException("⟦No such official formula component‖沒有這個原版公式元件⟧: " + internalName);
    public static OfficialFormulaDescriptor? Find(int formulaId) => byId.Value.TryGetValue(formulaId, out var d) ? d : null;
    public static string RibbonTab(OfficialFormulaDescriptor d) => d.IsTransform ? TransformsTab : FormulasTab;

    static IReadOnlyList<OfficialFormulaDescriptor> Load()
    {
        using var stream = typeof(OfficialFormulaCatalog).Assembly.GetManifestResourceStream("Mandelhopper.OfficialFormulaComponents.json")
            ?? throw new InvalidOperationException("⟦Missing embedded resource OfficialFormulaComponents.json‖缺少內嵌資源 OfficialFormulaComponents.json⟧");
        using var doc = JsonDocument.Parse(stream);
        if (doc.RootElement.GetProperty("upstreamCommit").GetString() != FractSchema.UpstreamCommit)
            throw new InvalidOperationException("⟦Formula component descriptors and the official parameter schema come from different upstream versions‖公式元件描述與原版參數 schema 的上游版本不同⟧");
        static string? S(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        var list = new List<OfficialFormulaDescriptor>();
        foreach (var f in doc.RootElement.GetProperty("formulas").EnumerateArray())
        {
            var inputs = f.GetProperty("inputs").EnumerateArray().Select(i => new OfficialFormulaInput(
                i.GetProperty("key").GetString()!, i.GetProperty("name").GetString()!, i.GetProperty("nickName").GetString()!,
                i.GetProperty("type").GetString()!, i.GetProperty("default").GetString()!, S(i, "group"), S(i, "enabledBy"),
                i.TryGetProperty("groupToggle", out var g) && g.GetBoolean(), S(i, "components"),
                i.TryGetProperty("options", out var o) ? o.EnumerateArray().Select(x => x.GetString()!).ToArray() : Array.Empty<string>(),
                S(i, "uiMinimum"), S(i, "uiMaximum"))).ToArray();
            var slots = f.GetProperty("slots").EnumerateArray().Select(x => new OfficialFormulaSlot(x.GetProperty("kind").GetString()!,
                x.GetProperty("keys").EnumerateArray().Select(k => k.GetString()!).ToArray(), x.GetProperty("name").GetString()!,
                x.GetProperty("nickName").GetString()!, x.GetProperty("section").GetString()!, x.GetProperty("tier").GetString()!)).ToArray();
            var expanded = f.GetProperty("expanded").EnumerateArray().Select(x => x.GetString()!).ToArray();
            list.Add(new(f.GetProperty("id").GetInt32(), f.GetProperty("internalName").GetString()!, f.GetProperty("name").GetString()!,
                f.GetProperty("family").GetString()!, f.GetProperty("tab").GetString()!, f.GetProperty("panel").GetString()!,
                f.GetProperty("panelIndex").GetInt32(), f.GetProperty("section").GetInt32(), Guid.Parse(f.GetProperty("guid").GetString()!), f.GetProperty("defaultBailout").GetDouble(), inputs, slots, expanded));
        }
        return list;
    }
}
