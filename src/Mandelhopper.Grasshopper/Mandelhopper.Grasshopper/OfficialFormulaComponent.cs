// SPDX-License-Identifier: GPL-3.0-or-later
// 原版公式元件基底（docs/FORMULA_COMPONENTS_PLAN.md）：一個原版公式／Transform 一個元件，輸入由原版 formula/ui 產生，
// 內部是與 .fract 匯入共用的 OfficialFormulaSource（OfficialKernelStep），Mandelhopper 引擎與原版 kernel 都能跑。
// 各公式的子類別由 tools/Generate-FormulaComponents.py 產生（OfficialFormulaComponents.g.cs），只帶內部名稱與固定 GUID。
//
// 輸入分層（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 9 節）：GH 輸入是「輸入槽」——三個 x／y／z 開關合成一個 0/1 向量、
// 成對的起訖迭代合成一個區間。主要層一律顯示；每個原版群組是一個區塊，從右鍵選單展開或收起，收起的區塊用原版預設值。
// 展開的區塊存在 GH 檔裡。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Orbit.Grasshopper;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public abstract class OfficialFormulaComponent : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    /// <summary>單一公式的 Field 使用原版新場景的迭代次數（N = 250）；要改迭代、Julia 等請接 Hybrid Slot → Nine Slot Hybrid。</summary>
    public const int DefaultIterations = 250;
    const int LayoutVersion = 2;
    static readonly GH_Exposure[] Sections = { GH_Exposure.primary, GH_Exposure.secondary, GH_Exposure.tertiary, GH_Exposure.quarternary, GH_Exposure.quinary, GH_Exposure.senary, GH_Exposure.septenary };

    readonly string internalName;
    // 欄位初始值在基底建構式之前執行，所以 RegisterInputParams（由基底建構式呼叫）可以用這兩個欄位
    readonly List<int> visible = new();
    HashSet<string>? expanded;
    /// <summary>收起區塊中不是原版預設的值（key → 原版格式文字）：計算時使用，展開區塊時帶入輸入，存在 GH 檔裡。</summary>
    readonly Dictionary<string, string> hiddenValues = new(StringComparer.Ordinal);
    bool legacyLayout;

    protected OfficialFormulaComponent(string internalName)
        : base(OfficialFormulaCatalog.Get(internalName).Name, OfficialFormulaCatalog.Get(internalName).Name,
              Describe(OfficialFormulaCatalog.Get(internalName)), OfficialFormulaCatalog.RibbonTab(OfficialFormulaCatalog.Get(internalName)),
              OfficialFormulaCatalog.Get(internalName).Panel)
    {
        this.internalName = internalName;
    }

    /// <summary>注意：GH_Component 的建構式會先呼叫 RegisterInputParams，那時 internalName 還沒設定，以型別名稱反查。</summary>
    public OfficialFormulaDescriptor Descriptor => OfficialFormulaCatalog.Get(internalName ?? GetType().Name.Substring("OfficialFormula_".Length));
    public override GH_Exposure Exposure => Sections[Math.Clamp(Descriptor.Section, 0, Sections.Length - 1)];

    /// <summary>目前展開的區塊。</summary>
    public IReadOnlyCollection<string> ExpandedSections => Expanded;
    HashSet<string> Expanded => expanded ??= new HashSet<string>(Descriptor.DefaultExpanded, StringComparer.Ordinal);
    bool IsVisible(OfficialFormulaSlot s) => s.Section.Length == 0 || Expanded.Contains(s.Section);

    static string Describe(OfficialFormulaDescriptor d) =>
        $"Official Mandelbulber 2.34 {(d.IsTransform ? "transform" : "formula")} \"{d.Name}\" ({d.InternalName}, id {d.Id}). " +
        "Inputs follow the original formula UI. Main inputs are always shown; each original group is a section you can expand from the right-click menu " +
        "(collapsed sections use the official defaults). Field = this formula alone (N 250, official default bailout); Program = connect to Hybrid Slot P.";

    // ---- 輸入槽 → GH 參數 ----
    IGH_Param[] MakeParams(OfficialFormulaSlot s)
    {
        var d = Descriptor;
        var first = d.Input(s.Keys[0]);
        string tier = s.Tier switch { "main" => "Main", "extra" => "Extra: " + s.Section, _ => "Section: " + s.Section };
        string desc = $"[{tier}] official {(s.Keys.Count == 1 ? "key " + s.Keys[0] : "keys " + string.Join(", ", s.Keys))}" +
            (first.EnabledBy is null ? "" : $"; active when {d.Input(first.EnabledBy).Name} is on") + "; default " + string.Join(" / ", s.Keys.Select(k => d.Input(k).Default));
        T P<T>(T p, string name, string nick, string description) where T : IGH_Param { p.Name = name; p.NickName = nick; p.Description = description; p.Access = GH_ParamAccess.item; p.Optional = true; return p; }
        switch (s.Kind)
        {
            case "number": { var p = P(new Param_Number(), s.Name, s.NickName, desc); p.SetPersistentData((double)first.DefaultValue); return new IGH_Param[] { p }; }
            case "integer": { var p = P(new Param_Integer(), s.Name, s.NickName, desc); p.SetPersistentData((int)first.DefaultValue); return new IGH_Param[] { p }; }
            case "enum": { var p = P(new Param_Integer(), s.Name, s.NickName, desc + "; options " + string.Join(", ", first.Options.Select((o, i) => i + " " + o))); p.SetPersistentData((int)first.DefaultValue); return new IGH_Param[] { p }; }
            case "boolean": { var p = P(new Param_Boolean(), s.Name, s.NickName, desc); p.SetPersistentData((bool)first.DefaultValue); return new IGH_Param[] { p }; }
            case "vector3": { var v = (Vector4d)first.DefaultValue; var p = P(new Param_Vector(), s.Name, s.NickName, desc); p.SetPersistentData(new Vector3d(v.X, v.Y, v.Z)); return new IGH_Param[] { p }; }
            case "vector4":
                {
                    var v = (Vector4d)first.DefaultValue;
                    var p = P(new Param_Vector(), s.Name, s.NickName, desc + " (XYZ)"); p.SetPersistentData(new Vector3d(v.X, v.Y, v.Z));
                    var w = P(new Param_Number(), s.Name + " W", s.NickName + "W", desc + " (W)"); w.SetPersistentData(v.W);
                    return new IGH_Param[] { p, w };
                }
            case "bool3":
                {
                    var b = s.Keys.Select(k => (bool)d.Input(k).DefaultValue).ToArray();
                    var p = P(new Param_Vector(), s.Name, s.NickName, desc + "; each component 0 = off, 1 = on (x, y, z)");
                    p.SetPersistentData(new Vector3d(b[0] ? 1 : 0, b[1] ? 1 : 0, b[2] ? 1 : 0)); return new IGH_Param[] { p };
                }
            case "domain":
                {
                    var p = P(new Param_Interval(), s.Name, s.NickName, desc + "; start..stop iteration (integers)");
                    p.SetPersistentData(new Interval((int)d.Input(s.Keys[0]).DefaultValue, (int)d.Input(s.Keys[1]).DefaultValue)); return new IGH_Param[] { p };
                }
            default: throw new NotSupportedException(s.Kind);
        }
    }

    static Param_Integer OuterParam()
    {
        var p = new Param_Integer { Name = "Outer C", NickName = "AC", Description = "-1 official default for this formula; 0 off; 1 add C (per-slot dont_add_c_constant).", Access = GH_ParamAccess.item, Optional = true };
        p.SetPersistentData(-1); return p;
    }

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        visible.Clear();
        var d = Descriptor;
        for (int i = 0; i < d.Slots.Count; i++)
        {
            if (!IsVisible(d.Slots[i])) continue;
            visible.Add(i);
            foreach (var q in MakeParams(d.Slots[i])) p.AddParameter(q, q.Name, q.NickName, q.Description, GH_ParamAccess.item);
        }
        var outer = OuterParam(); p.AddParameter(outer, outer.Name, outer.NickName, outer.Description, GH_ParamAccess.item);
        for (int i = 0; i < p.ParamCount; i++) p[i].Optional = true;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new FieldParameter(), "Field", "F", "This formula alone (official new-scene iterations 250 and default bailout). Connect to Preview, or to Hybrid Slot F.", GH_ParamAccess.item);
        p.AddParameter(new OrbitProgramParameter(), "Program", "P", "Official formula program; connect to Hybrid Slot P for Nine Slot Hybrid.", GH_ParamAccess.item);
    }

    // ---- 區塊展開 ----
    /// <summary>目前各輸入槽在 Params.Input 的第一個位置（收起的槽沒有）。</summary>
    Dictionary<int, int> SlotPositions()
    {
        var map = new Dictionary<int, int>(); int k = 0;
        foreach (int slot in visible) { map[slot] = k; k += Descriptor.Slots[slot].GhInputCount; }
        return map;
    }

    /// <summary>依展開狀態重建輸入；仍可見的槽沿用原本的參數物件（保留接線與值），收起的槽移除。</summary>
    void Rebuild()
    {
        var d = Descriptor;
        var old = Params.Input.ToList();
        var positions = SlotPositions();
        var outer = old.Count > 0 && old[^1].Name == "Outer C" ? old[^1] : OuterParam();
        var keep = new List<int>(); var list = new List<IGH_Param>();
        for (int i = 0; i < d.Slots.Count; i++)
        {
            if (!IsVisible(d.Slots[i])) continue;
            keep.Add(i);
            if (positions.TryGetValue(i, out int at)) list.AddRange(old.Skip(at).Take(d.Slots[i].GhInputCount));
            else
            {
                var made = MakeParams(d.Slots[i]);
                list.AddRange(made);
                // 收起時保存的值帶入新顯示的輸入
                foreach (var key in d.Slots[i].Keys)
                    if (hiddenValues.TryGetValue(key, out var text)) { ApplyValue(made, d.Slots[i], key, d.Input(key).Parse(text)); hiddenValues.Remove(key); }
            }
        }
        list.Add(outer);
        foreach (var p in old) Params.UnregisterInputParameter(p, !list.Contains(p));
        for (int i = 0; i < list.Count; i++) Params.RegisterInputParam(list[i], i);
        visible.Clear(); visible.AddRange(keep);
        Params.OnParametersChanged();
    }

    /// <summary>區塊內有接線或不是預設值時不能收起（收起會丟掉它們）。</summary>
    bool SectionInUse(string section)
    {
        var d = Descriptor; var positions = SlotPositions();
        foreach (var (slot, at) in positions)
        {
            if (d.Slots[slot].Section != section) continue;
            for (int k = 0; k < d.Slots[slot].GhInputCount; k++)
            {
                var p = Params.Input[at + k];
                if (p.SourceCount > 0) return true;
                var fresh = MakeParams(d.Slots[slot])[k];
                if (PersistentText(p) != PersistentText(fresh)) return true;
            }
        }
        return false;
    }

    static string PersistentText(IGH_Param p)
    {
        IEnumerable<IGH_Goo> data = p switch
        {
            Param_Number n => n.PersistentData.AllData(true), Param_Integer n => n.PersistentData.AllData(true), Param_Boolean n => n.PersistentData.AllData(true),
            Param_Vector n => n.PersistentData.AllData(true), Param_Interval n => n.PersistentData.AllData(true), _ => Enumerable.Empty<IGH_Goo>(),
        };
        return string.Join("|", data.Select(v => v?.ToString() ?? ""));
    }

    public void SetExpanded(IEnumerable<string> sections)
    {
        expanded = new HashSet<string>(sections.Where(s => Descriptor.Sections.Contains(s)), StringComparer.Ordinal);
        Rebuild();
    }

    /// <summary>展開含有這些 key 的區塊（匯出器、遷移工具用）。</summary>
    public void ExpandFor(IEnumerable<string> keys)
    {
        var d = Descriptor;
        var need = keys.Select(d.SlotOf).Where(i => i >= 0).Select(i => d.Slots[i].Section).Where(s => s.Length > 0 && !Expanded.Contains(s)).ToArray();
        if (need.Length > 0) SetExpanded(Expanded.Concat(need));
    }

    /// <summary>key 所在輸入槽的 GH 參數（vector4 的 W 用 w: true）；區塊收起時回傳 null。</summary>
    public IGH_Param? InputFor(string key, bool w = false)
    {
        int slot = Descriptor.SlotOf(key);
        return slot >= 0 && SlotPositions().TryGetValue(slot, out int at) ? Params.Input[at + (w && Descriptor.Slots[slot].Kind == "vector4" ? 1 : 0)] : null;
    }

    public IGH_Param OuterCInput => Params.Input[^1];

    /// <summary>以原版參數值（GH 值型別）設定輸入槽的持續資料；會先展開所屬區塊。多參數的槽（bool3、domain）只改這個 key 的分量。</summary>
    /// <summary>設定值但不展開區塊：顯示中的輸入直接寫入，收起的存為收起區塊的值（Cluster 內的公式元件用這個，輸入版面維持預設）。</summary>
    public void SetHiddenValue(string key, object value)
    {
        var d = Descriptor; int slot = d.SlotOf(key);
        if (slot < 0) return;
        if (SlotPositions().ContainsKey(slot)) { SetValue(key, value); return; }
        var input = d.Input(key);
        if (input.IsDefault(value)) hiddenValues.Remove(key); else hiddenValues[key] = input.Format(value);
    }

    /// <summary>key 所在的輸入槽目前是否顯示。</summary>
    public bool IsShown(string key) { int slot = Descriptor.SlotOf(key); return slot >= 0 && SlotPositions().ContainsKey(slot); }

    static void ApplyValue(IGH_Param[] made, OfficialFormulaSlot s, string key, object value)
    {
        switch (s.Kind)
        {
            case "number": Persist(made[0], new GH_Number(Convert.ToDouble(value, CultureInfo.InvariantCulture))); break;
            case "integer": case "enum": Persist(made[0], new GH_Integer(Convert.ToInt32(value, CultureInfo.InvariantCulture))); break;
            case "boolean": Persist(made[0], new GH_Boolean((bool)value)); break;
            case "vector3": { var v = (Vector4d)value; Persist(made[0], new GH_Vector(new Vector3d(v.X, v.Y, v.Z))); break; }
            case "vector4": { var v = (Vector4d)value; Persist(made[0], new GH_Vector(new Vector3d(v.X, v.Y, v.Z))); Persist(made[1], new GH_Number(v.W)); break; }
            case "bool3":
                {
                    var cur = ((Param_Vector)made[0]).PersistentData.AllData(true).OfType<GH_Vector>().FirstOrDefault()?.Value ?? Vector3d.Zero;
                    double on = (bool)value ? 1 : 0; int axis = s.Keys.ToList().IndexOf(key);
                    Persist(made[0], new GH_Vector(new Vector3d(axis == 0 ? on : cur.X, axis == 1 ? on : cur.Y, axis == 2 ? on : cur.Z))); break;
                }
            case "domain":
                {
                    var cur = ((Param_Interval)made[0]).PersistentData.AllData(true).OfType<GH_Interval>().FirstOrDefault()?.Value ?? new Interval(0, 0);
                    int v = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    Persist(made[0], new GH_Interval(s.Keys[0] == key ? new Interval(v, cur.T1) : new Interval(cur.T0, v))); break;
                }
        }
    }

    public void SetValue(string key, object value)
    {
        ExpandFor(new[] { key });
        var d = Descriptor; int slot = d.SlotOf(key); var s = d.Slots[slot];
        var p = InputFor(key)!;
        switch (s.Kind)
        {
            case "number": Persist(p, new GH_Number(Convert.ToDouble(value, CultureInfo.InvariantCulture))); break;
            case "integer": case "enum": Persist(p, new GH_Integer(Convert.ToInt32(value, CultureInfo.InvariantCulture))); break;
            case "boolean": Persist(p, new GH_Boolean((bool)value)); break;
            case "vector3": { var v = (Vector4d)value; Persist(p, new GH_Vector(new Vector3d(v.X, v.Y, v.Z))); break; }
            case "vector4": { var v = (Vector4d)value; Persist(p, new GH_Vector(new Vector3d(v.X, v.Y, v.Z))); Persist(InputFor(key, true)!, new GH_Number(v.W)); break; }
            case "bool3":
                {
                    var cur = ((Param_Vector)p).PersistentData.AllData(true).OfType<GH_Vector>().FirstOrDefault()?.Value ?? Vector3d.Zero;
                    double on = (bool)value ? 1 : 0; int axis = s.Keys.ToList().IndexOf(key);
                    Persist(p, new GH_Vector(new Vector3d(axis == 0 ? on : cur.X, axis == 1 ? on : cur.Y, axis == 2 ? on : cur.Z))); break;
                }
            case "domain":
                {
                    var cur = ((Param_Interval)p).PersistentData.AllData(true).OfType<GH_Interval>().FirstOrDefault()?.Value ?? new Interval(0, 0);
                    int v = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                    Persist(p, new GH_Interval(s.Keys[0] == key ? new Interval(v, cur.T1) : new Interval(cur.T0, v))); break;
                }
        }
    }

    static void Persist(IGH_Param p, IGH_Goo goo)
    {
        switch (p)
        {
            case Param_Number n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Integer n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Boolean n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Vector n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Interval n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            default: throw new NotSupportedException(p.GetType().Name);
        }
    }

    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        var d = Descriptor;
        if (d.InternalName == "kaleidoscopic_ifs")
        {
            // 原版 kaleidoscopic_ifs.ui 的形狀按鈕（interface.cpp IFSDefaults*）：預設值的 9 個平面全部關閉，只會在原點附近形成一小塊
            Menu_AppendSeparator(menu);
            Menu_AppendItem(menu, "Official shape presets (same as the official UI buttons) / 原版形狀預設（同原版介面的按鈕）", null, false);
            foreach (var (title, values) in KaleidoscopicPresets())
                Menu_AppendItem(menu, title, (_, _) =>
                {
                    RecordUndoEvent("Kaleidoscopic IFS preset / 預設: " + title);
                    foreach (var (key, value) in values) if (d.SlotOf(key) >= 0) SetValue(key, value);
                    ExpireSolution(true);
                });
        }
        if (d.Sections.Count == 0) return;
        Menu_AppendSeparator(menu);
        Menu_AppendItem(menu, "Input sections (checked = shown; collapsed sections use official defaults) / 輸入區塊（勾選＝顯示；收起的區塊用原版預設值）", null, false);
        foreach (var section in d.Sections)
        {
            int n = d.Slots.Count(s => s.Section == section);
            bool extra = d.Slots.First(s => s.Section == section).Tier == "extra";
            bool open = Expanded.Contains(section);
            bool locked = open && SectionInUse(section);
            var item = Menu_AppendItem(menu, $"{section} ({n}){(extra ? " [extra / 額外設定]" : "")}{(locked ? ": wired or changed, cannot collapse / 有接線或已改值，不能收起" : "")}", (_, _) =>
            {
                RecordUndoEvent("Mandelhopper formula input sections / 公式輸入區塊");
                SetExpanded(open ? Expanded.Where(x => x != section) : Expanded.Append(section));
                ExpireSolution(true);
            }, !locked, open);
        }
        Menu_AppendItem(menu, "Expand all sections / 展開全部區塊", (_, _) => { RecordUndoEvent("Mandelhopper formula input sections / 公式輸入區塊"); SetExpanded(d.Sections); ExpireSolution(true); });
        Menu_AppendItem(menu, "Restore default display / 回到預設顯示", (_, _) =>
        {
            var keep = d.Sections.Where(s => Expanded.Contains(s) && SectionInUse(s));
            RecordUndoEvent("Mandelhopper formula input sections / 公式輸入區塊"); SetExpanded(d.DefaultExpanded.Concat(keep)); ExpireSolution(true);
        });
    }

    /// <summary>原版 interface.cpp 的 IFSDefaultsMengerSponge／Octahedron／Icosahedron／Dodecahedron／Reset（只設定原版按鈕設定的參數）。</summary>
    internal static IEnumerable<(string Title, (string Key, object Value)[] Values)> KaleidoscopicPresets()
    {
        double phi = (1 + Math.Sqrt(5.0)) / 2.0;
        static Vector4d V(double x, double y, double z) => new(x, y, z, 0);
        (string, object)[] Abs(bool on) => new (string, object)[] { ("IFS_abs_x", on), ("IFS_abs_y", on), ("IFS_abs_z", on) };
        yield return ("Menger Sponge", new (string, object)[] { ("IFS_scale", 3.0), ("IFS_direction_5", V(1, -1, 0)), ("IFS_direction_6", V(1, 0, -1)), ("IFS_direction_7", V(0, 1, -1)),
            ("IFS_enabled_5", true), ("IFS_enabled_6", true), ("IFS_enabled_7", true), ("IFS_offset", V(1, 1, 1)), ("IFS_menger_sponge_mode", true) }.Concat(Abs(true)).ToArray());
        yield return ("Octahedron", new (string, object)[] { ("IFS_scale", 2.0), ("IFS_direction_5", V(1, -1, 0)), ("IFS_direction_6", V(1, 0, -1)), ("IFS_direction_7", V(0, 1, -1)),
            ("IFS_enabled_5", true), ("IFS_enabled_6", true), ("IFS_enabled_7", true), ("IFS_offset", V(1, 0, 0)), ("IFS_menger_sponge_mode", false) }.Concat(Abs(true)).ToArray());
        yield return ("Icosahedron", new (string, object)[] { ("IFS_scale", 2.0), ("IFS_direction_3", V(-phi * phi, 1, phi)), ("IFS_direction_4", V(phi, -phi * phi, 1)),
            ("IFS_enabled_3", true), ("IFS_enabled_4", true), ("IFS_offset", V(1, 0, phi)), ("IFS_menger_sponge_mode", false) }.Concat(Abs(true)).ToArray());
        yield return ("Dodecahedron", new (string, object)[] { ("IFS_scale", phi * phi), ("IFS_direction_0", V(phi * phi, 1, -phi)), ("IFS_direction_1", V(-phi, phi * phi, 1)),
            ("IFS_direction_2", V(1, -phi, phi * phi)), ("IFS_enabled_0", true), ("IFS_enabled_1", true), ("IFS_enabled_2", true), ("IFS_offset", V(1, 1, 1)), ("IFS_menger_sponge_mode", false) }.Concat(Abs(true)).ToArray());
        var reset = new List<(string, object)>();
        for (int i = 0; i < 9; i++) { reset.Add(($"IFS_direction_{i}", V(1, 0, 0))); reset.Add(($"IFS_rotations_{i}", V(0, 0, 0))); reset.Add(($"IFS_distance_{i}", 0.0)); reset.Add(($"IFS_enabled_{i}", false)); reset.Add(($"IFS_intensity_{i}", 1.0)); }
        reset.AddRange(new (string, object)[] { ("IFS_offset", V(1, 0, 0)), ("IFS_menger_sponge_mode", false), ("IFS_scale", 2.0), ("IFS_rotation", V(0, 0, 0)), ("IFS_rotation_enabled", false) });
        reset.AddRange(Abs(false));
        yield return ("Reset", reset.ToArray());
    }

    public override bool Write(GH_IWriter writer)
    {
        writer.SetInt32("MhFormulaLayout", LayoutVersion);
        writer.SetString("MhFormulaSections", string.Join("\n", Expanded.OrderBy(s => s, StringComparer.Ordinal)));
        writer.SetString("MhFormulaHidden", string.Join("\n", hiddenValues.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value)));
        return base.Write(writer);
    }

    public override bool Read(GH_IReader reader)
    {
        if (reader.ItemExists("MhFormulaLayout"))
        {
            // 先依存檔的展開狀態重建輸入，基底再依位置讀回各輸入的值與接線
            string raw = reader.ItemExists("MhFormulaSections") ? reader.GetString("MhFormulaSections") : "";
            hiddenValues.Clear();
            if (reader.ItemExists("MhFormulaHidden"))
                foreach (var line in reader.GetString("MhFormulaHidden").Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    if (line.IndexOf('=') is int eq and > 0 && Descriptor.SlotOf(line[..eq]) >= 0) hiddenValues[line[..eq]] = line[(eq + 1)..];
            SetExpanded(raw.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        }
        else legacyLayout = true; // 0.3.77-beta.3 首版的扁平輸入
        return base.Read(reader);
    }

    /// <summary>依可見的輸入槽讀值，回傳「key → GH 值」（收起的槽不在其中，用原版預設）。輸入不足時回傳 null。</summary>
    internal Dictionary<string, object>? ReadValues(IGH_DataAccess da, out int outer)
    {
        outer = -1;
        var d = Descriptor;
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        int k = 0;
        foreach (int slot in visible)
        {
            var s = d.Slots[slot];
            switch (s.Kind)
            {
                case "number": { double v = 0; if (!da.GetData(k, ref v)) return null; values[s.Keys[0]] = v; break; }
                case "integer": { int v = 0; if (!da.GetData(k, ref v)) return null; values[s.Keys[0]] = v; break; }
                case "boolean": { bool v = false; if (!da.GetData(k, ref v)) return null; values[s.Keys[0]] = v; break; }
                case "enum":
                    {
                        EnumValueListBinder.Populate(Params.Input[k], d.Input(s.Keys[0]).Options.Select((o, i) => (o, i)).ToArray());
                        int v = 0; if (!da.GetData(k, ref v)) return null; values[s.Keys[0]] = v; break;
                    }
                case "vector3": { var v = Vector3d.Zero; if (!da.GetData(k, ref v)) return null; values[s.Keys[0]] = new Vector4d(v.X, v.Y, v.Z, 0); break; }
                case "vector4":
                    {
                        var v = Vector3d.Zero; double w = 0;
                        if (!da.GetData(k, ref v) || !da.GetData(k + 1, ref w)) return null;
                        values[s.Keys[0]] = new Vector4d(v.X, v.Y, v.Z, w); break;
                    }
                case "bool3":
                    {
                        var v = Vector3d.Zero; if (!da.GetData(k, ref v)) return null;
                        values[s.Keys[0]] = v.X != 0; values[s.Keys[1]] = v.Y != 0; values[s.Keys[2]] = v.Z != 0; break;
                    }
                case "domain":
                    {
                        var v = Interval.Unset; if (!da.GetData(k, ref v)) return null;
                        values[s.Keys[0]] = (int)Math.Round(v.T0); values[s.Keys[1]] = (int)Math.Round(v.T1); break;
                    }
            }
            k += s.GhInputCount;
        }
        EnumValueListBinder.Populate(Params.Input[k], new[] { ("Official default", -1), ("Off", 0), ("Add C", 1) });
        if (!da.GetData(k, ref outer)) return null;
        foreach (var (key, text) in hiddenValues) if (!values.ContainsKey(key)) values[key] = Descriptor.Input(key).Parse(text);
        return values;
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        Message = null;
        if (legacyLayout) { AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "⟦This is the first 0.3.77-beta.3 input layout; place this component again (wires and values may be misaligned).‖這是 0.3.77-beta.3 首版的輸入版面，請重新放置這個元件（接線與值可能錯位）。⟧"); }
        var values = ReadValues(da, out int outer);
        if (values is null) return;
        try
        {
            if (outer is < -1 or > 1) throw new ArgumentException("Outer C must be -1, 0 or 1.");
            var d = Descriptor;
            var recipe = d.Create(values, outer < 0 ? null : outer == 1, out var overrides);
            var program = recipe.Program;
            OpenClEmitter.Body(program, false);
            da.SetData(1, new OrbitProgramGoo(program));
            try
            {
                da.SetData(0, new FieldGoo(Single(program, d.Name)));
            }
            catch (Exception e) when (d.IsTransform)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, "A transform alone is not a surface: " + e.Message);
            }
            int hidden = d.Sections.Count(s => !Expanded.Contains(s));
            Message = (overrides.Count == 0 ? "Defaults" : overrides.Count + " changed") + (hidden > 0 ? $" · {hidden} hidden" : "");
        }
        catch (Exception e)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, e.Message);
        }
    }

    /// <summary>單一公式的 Field：與「Hybrid Slot(P) → Nine Slot Hybrid（全部預設）」相同，連原版參數補丁一起。</summary>
    public static FieldGraph Single(OrbitProgram program, string name)
    {
        var slots = new[] { NineHybridScene.FromProgram(program, name) };
        var field = NineHybridScene.Build(slots, DefaultIterations, 0, false, null, null, false, 0);
        return field.WithOfficialPatch(OfficialPatchGuard.Compute(OfficialParameterOwnership.NineSlots,
            () => OfficialFieldPatches.NineSlots(slots, 1, -1, 0, (OrbitProgramFieldNode)field.Root)));
    }
}
