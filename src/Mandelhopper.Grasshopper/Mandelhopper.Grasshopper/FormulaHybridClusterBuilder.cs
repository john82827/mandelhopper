// SPDX-License-Identifier: GPL-3.0-or-later
// 02 Clusters 的專用建構器（取代以 GH 匯出器產生的版本：那會建出全部 9 個 Hybrid Slot、每個設定都接控制項，約 200 個物件）。
// 只建實際用到的欄位：每個欄位＝原版公式元件 → Hybrid Slot，加上一個 Nine Slot Hybrid；組合的值直接存在元件上。
// 露出的輸入：共用迭代次數、各欄位的重複次數、各公式在組合中改過的參數與幾個主要參數；未接線時用組合原本的值
// （掛鉤 → Input Default ← 內部控制項）。
// 排版（兩階段：先建立物件，再依實際寬高擺放）：最上方「共用」區塊（迭代、Nine Slot Hybrid、輸出），下方每個欄位一個區塊，
// 由左到右是「掛鉤 → 內部控制項 → Input Default → 公式 → Hybrid Slot」；欄寬取該欄最寬的物件，列高取該列最高的物件，以群組標示。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Orbit.Grasshopper;
using Mandelhopper.OfficialCore;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

internal static class FormulaHybridClusterBuilder
{
    const int MinimumPerFormula = 4, MaximumPerFormula = 6;
    const float ColumnGap = 18, WideGap = 40, RowGap = 8, BandGap = 34;

    sealed record Row(GH_ClusterInputHook Hook, IGH_Param Control, InputDefaultComponent Selector);
    sealed class Band
    {
        public string Title = ""; public Color Colour; public List<Row> Rows = new();
        public IGH_DocumentObject? Formula; public IGH_DocumentObject? Slot; public List<IGH_DocumentObject> Right = new();
    }

    public static GH_Cluster Build(FractDocument doc, string name)
    {
        string M(string key) => doc.Find("main_parameters", key)?.Value ?? FractSchema.Default("main_parameters", key)!;
        double Num(string key) => FractDocument.Number(M(key));
        bool Bool(string key) => FractDocument.Boolean(M(key));
        int Enum(string key)
        {
            string raw = M(key); var options = FractSchema.Spec("main_parameters", key)?.Options ?? Array.Empty<string>();
            int at = Array.IndexOf(options, raw); return at >= 0 ? at : (int)FractDocument.Number(raw);
        }

        bool hybrid = Bool("hybrid_fractal_enable");
        var slots = new List<(int Index, OfficialFormulaDescriptor? D)>();
        int last = 0;
        for (int i = 1; i <= 9; i++)
        {
            int id = (int)Num("formula_" + i);
            bool active = id != 0 && (hybrid ? Bool("fractal_enable_" + i) : i == 1);
            if (!active) continue;
            var d = OfficialFormulaCatalog.Find(id) ?? throw new InvalidOperationException($"{name}: slot {i} formula {id} has no formula component / 欄位 {i} 的公式 {id} 沒有公式元件");
            for (int gap = last + 1; gap < i; gap++) slots.Add((gap, null)); // 保留原版欄位編號：中間的空欄位以停用的 Hybrid Slot 佔位
            slots.Add((i, d)); last = i;
        }
        if (slots.Count(s => s.D is not null) < 2) throw new InvalidOperationException(name + ": not a multi-formula combination / 不是多公式組合");

        var construction = new OrbitFieldClusterFactory.ClusterConstruction();
        var document = construction.Document;
        var bands = new List<Band>();

        // ---- 共用區塊：迭代、Nine Slot Hybrid、輸出 ----
        var nine = new NineSlotHybridComponent();
        construction.Add(nine, 0, 0);
        Persist(nine.Params.Input[2], new GH_Integer((int)Num("repeat_from")));
        Persist(nine.Params.Input[3], new GH_Boolean(false));
        Persist(nine.Params.Input[5], new GH_Integer(Enum("delta_DE_method")));
        Persist(nine.Params.Input[6], new GH_Integer(Enum("delta_DE_function")));
        Persist(nine.Params.Input[7], new GH_Integer(hybrid ? 1 : 0));
        Persist(nine.Params.Input[8], new GH_Integer(Bool("use_default_bailout") ? 1 : 0));
        var output = new GH_ClusterOutputHook { Name = "Field", NickName = "F", Description = "Shared-orbit Field from official formula components." };
        construction.Add(output, 0, 0);
        output.AddSource(nine.Params.Output[0]);
        var shared = new Band { Title = "Shared: Nine Slot Hybrid (iterations and schedule) / 共用：Nine Slot Hybrid（迭代與排程）", Colour = Color.FromArgb(70, 160, 160, 210) };
        shared.Rows.Add(Expose(construction, "Iterations", "Shared iteration count (official N) / 共用迭代次數（原版 N）", (int)Num("N"), Array.Empty<(string, int)>(), nine.Params.Input[1], iterations: true));
        shared.Right.Add(nine); shared.Right.Add(output);
        bands.Add(shared);

        // ---- 每個欄位一個區塊 ----
        var names = slots.Where(s => s.D is not null).GroupBy(s => s.D!.Name).ToDictionary(g => g.Key, g => g.Count());
        foreach (var (index, d) in slots)
        {
            var band = new Band { Colour = Color.FromArgb(60, 150, 210, 150) };
            var slot = new HybridSlotComponent();
            construction.Add(slot, 0, 0);
            band.Slot = slot;
            nine.Params.Input[0].AddSource(slot.Params.Output[0]);
            bands.Add(band);
            if (d is null)
            {
                Persist(slot.Params.Input[2], new GH_Boolean(false));
                band.Title = $"Slot {index}: (empty, keeps the official slot number) / 欄位 {index}：（空，保留原版欄位編號）"; band.Colour = Color.FromArgb(50, 200, 200, 200);
                continue;
            }
            string shortName = d.Name.StartsWith("T>", StringComparison.Ordinal) ? d.Name[2..].Trim() : d.Name;
            string label = names[d.Name] > 1 ? $"{shortName} ({index})" : shortName;
            string Port(string slotName) => slotName.StartsWith(shortName, StringComparison.OrdinalIgnoreCase) || shortName.StartsWith(slotName, StringComparison.OrdinalIgnoreCase) && slotName.Length > 3
                ? (names[d.Name] > 1 ? $"{slotName} ({index})" : slotName) : $"{label} {slotName}";
            band.Title = $"Slot {index}: {d.Name} / 欄位 {index}";

            // 公式元件：組合改過的值直接存在元件上
            var type = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_" + d.InternalName)!;
            var formula = (OfficialFormulaComponent)Activator.CreateInstance(type)!;
            construction.Add(formula, 0, 0);
            formula.NickName = label;
            band.Formula = formula;
            string section = "fractal_" + index;
            var changed = new List<string>();
            foreach (var input in d.Inputs)
            {
                var e = doc.Find(section, input.Key);
                if (e is null || FractSchema.IsDefault(e)) continue;
                formula.SetHiddenValue(input.Key, input.Parse(e.Value)); // 不展開區塊：Cluster 內的輸入版面維持預設
                changed.Add(input.Key);
            }
            int policy = OfficialGpuSources.Metadata(d.Id).ConstantPolicy;
            bool dont = Bool("dont_add_c_constant_" + index);
            bool add = policy == 1 ? dont : !dont;
            Persist(formula.OuterCInput, new GH_Integer(add ? 1 : 0));
            slot.Params.Input[1].AddSource(formula.Params.Output[1]);

            // Hybrid Slot：原版欄位排程與全域 Julia／常數（非預設才設定）
            Persist(slot.Params.Input[2], new GH_Boolean(true));
            Persist(slot.Params.Input[4], new GH_Integer((int)Num("formula_start_iteration_" + index)));
            Persist(slot.Params.Input[5], new GH_Integer((int)Num("formula_stop_iteration_" + index)));
            Persist(slot.Params.Input[6], new GH_Number(Num("formula_weight_" + index)));
            Persist(slot.Params.Input[7], new GH_Boolean(Bool("check_for_bailout_" + index)));
            if (Bool("julia_mode")) { Persist(slot.Params.Input[8], new GH_Boolean(true)); Persist(slot.Params.Input[9], new GH_Vector(V(M("julia_c")))); }
            var factor = V(M("fractal_constant_factor"));
            if (factor != new Vector3d(1, 1, 1)) Persist(slot.Params.Input[10], new GH_Vector(factor));
            if (Num("initial_waxis") != 0) Persist(slot.Params.Input[11], new GH_Number(Num("initial_waxis")));
            if (!Bool("use_default_bailout")) Persist(slot.Params.Input[12], new GH_Number(Num("bailout")));

            // 露出的輸入：重複次數、改過的參數、主要參數
            int repeats = (int)Num("formula_iterations_" + index);
            if (hybrid) band.Rows.Add(Expose(construction, $"{label} Repeats", $"Consecutive runs of slot {index} (official formula_iterations_{index}) / 欄位 {index} 連續執行的次數", repeats, Array.Empty<(string, int)>(), slot.Params.Input[3]));
            else Persist(slot.Params.Input[3], new GH_Integer(repeats));
            // 只露出預設就顯示的輸入（不依賴展開狀態；收起區塊中改過的值存在元件上）
            var picks = changed.Where(formula.IsShown).Select(k => d.Slots[d.SlotOf(k)]).Where(Simple).Distinct().Take(MaximumPerFormula).ToList();
            foreach (var s in d.Slots.Where(s => formula.IsShown(s.Keys[0]) && Simple(s) && !d.Input(s.Keys[0]).GroupToggle))
            {
                if (picks.Count >= MinimumPerFormula) break;
                if (!picks.Contains(s)) picks.Add(s);
            }
            foreach (var s in picks)
            {
                var input = d.Input(s.Keys[0]);
                object value = Gh(doc.Find(section, input.Key) is { } e && !FractSchema.IsDefault(e) ? input.Parse(e.Value) : input.DefaultValue);
                var choices = input.Type == "enum" ? input.Options.Select((o, i) => (o, i)).ToArray() : Array.Empty<(string, int)>();
                band.Rows.Add(Expose(construction, Port(s.Name), $"{d.Name}: {s.Name} (official {input.Key})", value, choices, formula.InputFor(input.Key)!));
            }
        }

        Layout(bands);
        foreach (var band in bands)
        {
            var members = band.Rows.SelectMany(r => new IGH_DocumentObject[] { r.Hook, r.Control, r.Selector })
                .Concat(new[] { band.Formula, band.Slot }.Where(o => o is not null)!).Concat(band.Right).ToList();
            AddGroup(document, members!, band.Title, band.Colour);
        }

        document.Enabled = true;
        var cluster = new GH_Cluster();
        cluster.CreateAttributes();
        cluster.CreateFromDocument(document);
        cluster.Name = name; cluster.NickName = name;
        if (cluster.Params.Output.Count != 1) throw new InvalidOperationException(name + ": Cluster output is not a single Field / Cluster 輸出不是一個 Field");
        construction.Retain();
        return cluster;
    }

    // ---- 排版 ----
    static RectangleF Measure(IGH_DocumentObject o) { o.Attributes.ExpireLayout(); o.Attributes.PerformLayout(); return o.Attributes.Bounds; }

    /// <summary>把物件的外框左上角放到 (x, y)。</summary>
    static RectangleF Place(IGH_DocumentObject o, float x, float y)
    {
        var b = Measure(o);
        var p = o.Attributes.Pivot;
        o.Attributes.Pivot = new PointF(p.X + (x - b.X), p.Y + (y - b.Y));
        return Measure(o);
    }

    static void Layout(List<Band> bands)
    {
        float W(IEnumerable<IGH_DocumentObject?> objects) => objects.Where(o => o is not null).Select(o => Measure(o!).Width).DefaultIfEmpty(0).Max();
        var rows = bands.SelectMany(b => b.Rows).ToList();
        float hookW = W(rows.Select(r => r.Hook)), controlW = W(rows.Select(r => r.Control)), selectorW = W(rows.Select(r => r.Selector));
        float formulaW = W(bands.Select(b => b.Formula)), slotW = W(bands.Select(b => b.Slot));
        float xHook = 0, xControl = xHook + hookW + ColumnGap, xSelector = xControl + controlW + ColumnGap;
        float xFormula = xSelector + selectorW + WideGap, xSlot = xFormula + formulaW + WideGap, xRight = xSlot + slotW + WideGap;
        float y = 0;
        foreach (var band in bands)
        {
            float top = y, rowY = y;
            foreach (var r in band.Rows)
            {
                float h = new[] { Measure(r.Hook).Height, Measure(r.Control).Height, Measure(r.Selector).Height }.Max();
                // 同一列垂直置中
                Place(r.Hook, xHook, rowY + (h - Measure(r.Hook).Height) / 2);
                Place(r.Control, xControl, rowY + (h - Measure(r.Control).Height) / 2);
                Place(r.Selector, xSelector, rowY + (h - Measure(r.Selector).Height) / 2);
                rowY += h + RowGap;
            }
            float bottom = rowY;
            if (band.Formula is not null) bottom = Math.Max(bottom, Place(band.Formula, xFormula, top).Bottom + RowGap);
            if (band.Slot is not null) bottom = Math.Max(bottom, Place(band.Slot, xSlot, top).Bottom + RowGap);
            float x = band.Rows.Count == 0 && band.Formula is null && band.Slot is null ? xHook : xRight;
            if (band.Right.Count > 0 && band.Slot is null && band.Formula is null) x = xSlot; // 共用區塊：Nine Slot Hybrid 對齊 Hybrid Slot 欄
            foreach (var o in band.Right) { var b = Place(o, x, top); x = b.Right + ColumnGap; bottom = Math.Max(bottom, b.Bottom + RowGap); }
            y = bottom + BandGap;
        }
    }

    static bool Simple(OfficialFormulaSlot s) => s.Kind is "number" or "integer" or "boolean" or "vector3" or "enum";

    static Vector3d V(string text) { var v = FractDocument.Vector(text); return new Vector3d(v.X, v.Y, v.Z); }

    /// <summary>原版參數值 → 內部控制項的值型別（GH Vector3d／int／double／bool）。</summary>
    static object Gh(object value) => value is Vector4d v ? new Vector3d(v.X, v.Y, v.Z) : value;

    /// <summary>露出一個輸入：掛鉤 → Input Default 的外部值；內部控制項 → 預設值；結果接到目標。</summary>
    static Row Expose(OrbitFieldClusterFactory.ClusterConstruction c, string label, string description, object value,
        IReadOnlyList<(string Name, int Value)> choices, IGH_Param target, bool iterations = false)
    {
        var hook = new GH_ClusterInputHook { Name = label, NickName = label, Description = description + ". Uses the combination's original value when unconnected. / 未接線時使用組合原本的值。" };
        c.Add(hook, 0, 0);
        IGH_Param control = iterations ? c.Slider(label, Convert.ToDouble(value, CultureInfo.InvariantCulture), 0, 0, 1, 1000, 0)
            : value is int i && choices.Count == 0 ? c.Slider(label, i, 0, 0, Math.Min(0, i), Math.Max(10, i * 2), 0)
            : c.Control(label, value, choices, 0, 0);
        control.NickName = label;
        var selector = new InputDefaultComponent();
        c.Add(selector, 0, 0);
        // Cluster 的輸入名稱取自掛鉤所接的參數，所以外部輸入用露出的名稱
        selector.NickName = label;
        selector.Params.Input[0].Name = label; selector.Params.Input[0].NickName = label; selector.Params.Input[0].Description = hook.Description;
        selector.Params.Input[0].AddSource(hook);
        selector.Params.Input[1].AddSource(control);
        target.AddSource(selector.Params.Output[0]);
        return new Row(hook, control, selector);
    }

    static void Persist(IGH_Param p, IGH_Goo goo)
    {
        switch (p)
        {
            case Param_Number n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Integer n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Boolean n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            case Param_Vector n: n.PersistentData.Clear(); n.SetPersistentData(goo); break;
            default: throw new NotSupportedException(p.GetType().Name);
        }
    }

    static void AddGroup(GH_Document document, IEnumerable<IGH_DocumentObject> objects, string title, Color colour)
    {
        var group = new GH_Group { NickName = title, Colour = colour, Border = GH_GroupBorder.Box };
        group.CreateAttributes();
        foreach (var o in objects) group.AddObject(o.InstanceGuid);
        document.AddObject(group, false);
    }
}
