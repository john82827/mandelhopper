// SPDX-License-Identifier: GPL-3.0-or-later
// 1.0.0：範例 GH 檔的 GPU 設定。
//   GhFileUpgrade --gpu-load-example <file.gh> --out <new.gh>
// 1. GPU Value List（第一項是 Auto）改成完整的固定標示：Auto（0）、Discrete GPU（-2）、Integrated GPU（-3），保留原本選的值。
// 2. 在 GPU Value List 下方加入 GPU Load 元件與它的 Value List（Auto／Full／Balanced／Light，選 Auto），加入同一個 Group。
// 不移動任何既有物件、不改既有接線；新檔重新讀取後檢查物件數與接線數。
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Grasshopper;

static class GpuLoadExample
{
    static readonly (string Name, string Expression)[] GpuChoices =
    {
        ("Auto (discrete GPU → integrated GPU)", "0"),
        ("Discrete GPU", "-2"),
        ("Integrated GPU", "-3"),
    };

    static readonly (string Name, string Expression)[] LoadChoices =
    {
        ("Auto (integrated GPU: Balanced, discrete GPU: Full)", "0"),
        ("Full", "1"),
        ("Balanced", "2"),
        ("Light", "3"),
    };

    /// <summary>列出每個 GPU 輸入的來源（沿 Relay 往上），診斷用：GhFileUpgrade --gpu-wiring &lt;file.gh&gt;</summary>
    public static int Wiring(string file)
    {
        var (doc, _) = GhFileUpgrade.LoadDocument(file);
        string Describe(IGH_Param p, int depth)
        {
            if (p.SourceCount == 0) return p is GH_PersistentParam<Grasshopper.Kernel.Types.GH_Integer> ip ? $"未接線，內建值 {string.Join(",", ip.PersistentData.AllData(true))}" : "未接線";
            return string.Join("；", p.Sources.Select(s =>
            {
                var top = s.Attributes.GetTopLevel.DocObject;
                if (top is GH_ValueList vl) return $"Value List「{vl.NickName}」選 {string.Join(",", vl.ListItems.Where(x => x.Selected).Select(x => x.Name + "=" + x.Expression))}";
                if (top.GetType().Name == "GH_Relay" && depth < 6) return "Relay → " + Describe((IGH_Param)top, depth + 1);
                if (top is GH_NumberSlider ns) return $"Slider「{ns.NickName}」= {ns.CurrentValue}";
                if (top is GH_Panel panel) return $"Panel「{panel.NickName}」= {panel.UserText}";
                return $"{top.Name}「{top.NickName}」.{s.Name}";
            }));
        }
        foreach (var c in doc.Objects.OfType<GH_Component>())
            foreach (var input in c.Params.Input.Where(i => i.Name == "GPU"))
                Console.WriteLine($"{c.Name}「{c.NickName}」{c.InstanceGuid}（{(c.Locked ? "停用" : "啟用")}）：{Describe(input, 0)}");
        return 0;
    }

    static int Wires(GH_Document d) => d.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Input).Concat(d.Objects.OfType<IGH_Param>()).Sum(p => p.SourceCount);

    public static int Run(string file, string target)
    {
        if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var (doc, recorded) = GhFileUpgrade.LoadDocument(file);
        if (doc.ObjectCount != recorded) { Console.WriteLine($"載入 {doc.ObjectCount} 個，記錄 {recorded} 個：有物件沒有載入，不寫檔。"); return 1; }
        if (doc.Objects.OfType<GpuLoadComponent>().Any()) { Console.WriteLine("已經有 GPU Load 元件，不寫檔。"); return 1; }
        // 0. 移除不隨套件發布的暫時外掛元件（Mandelhopper.PreviewStepper.Temp），別台電腦開啟時才不會出現缺少外掛的警告
        var temporary = doc.Objects.Where(o => o.GetType().Assembly.GetName().Name == "Mandelhopper.PreviewStepper.Temp" || o.Name == "Preview Auto Step (Temporary)").ToList();
        int tempWires = 0;
        foreach (var o in temporary)
        {
            var inputs = o is IGH_Component c ? c.Params.Input : o is IGH_Param p ? new List<IGH_Param> { p } : new List<IGH_Param>();
            tempWires += inputs.Sum(i => i.SourceCount);
            var outputs = o is IGH_Component c2 ? c2.Params.Output : o is IGH_Param p2 ? new List<IGH_Param> { p2 } : new List<IGH_Param>();
            foreach (var output in outputs) foreach (var r in output.Recipients.ToList()) { r.RemoveSource(output); tempWires++; }
            Console.WriteLine($"移除暫時外掛元件「{o.Name}」{o.InstanceGuid}");
        }
        // 只接給暫時元件、移除後沒有其他接收者的控制項（Toggle／Slider／Panel），以及說明它的 Panel，一起移除
        var feeders = temporary.OfType<IGH_Component>().SelectMany(c => c.Params.Input).SelectMany(i => i.Sources)
            .Select(s => s.Attributes.GetTopLevel.DocObject).Distinct().ToList();
        doc.RemoveObjects(temporary, false);
        var orphans = feeders.Where(f => f is GH_BooleanToggle or GH_NumberSlider or GH_Panel && f is IGH_Param fp && fp.Recipients.Count == 0)
            .Concat(doc.Objects.OfType<GH_Panel>().Where(p => p.NickName == "Temporary Preview test")).Distinct().ToList();
        foreach (var o in orphans) Console.WriteLine($"移除只供暫時元件使用的「{o.Name}／{o.NickName}」{o.InstanceGuid}");
        doc.RemoveObjects(orphans, false);
        recorded -= temporary.Count + orphans.Count;
        var pivotsBefore = doc.Objects.ToDictionary(o => o.InstanceGuid, o => o.Attributes.Pivot);
        int wiresBefore = Wires(doc);
        Console.WriteLine($"移除 {temporary.Count} 個暫時元件、{tempWires} 條接線");

        var gpuLists = doc.Objects.OfType<GH_ValueList>().Where(l => l.ListItems.Count > 0 && l.ListItems[0].Name.StartsWith("Auto (discrete GPU", StringComparison.Ordinal)).ToList();
        if (gpuLists.Count == 0) { Console.WriteLine("找不到 GPU Value List（第一項 Auto (discrete GPU…)），不寫檔。"); return 1; }
        foreach (var list in gpuLists)
        {
            var selected = list.ListItems.Where(x => x.Selected).Select(x => x.Expression).ToHashSet();
            list.ListItems.Clear();
            foreach (var (name, expression) in GpuChoices) list.ListItems.Add(new GH_ValueListItem(name, expression) { Selected = selected.Contains(expression) });
            if (!list.ListItems.Any(x => x.Selected)) list.ListItems[0].Selected = true;
            Console.WriteLine($"GPU Value List {list.InstanceGuid}：{string.Join("、", list.ListItems.Select(x => x.Name + (x.Selected ? "（選取）" : "")))}");
        }

        var anchor = gpuLists[0];
        anchor.Attributes.ExpireLayout(); anchor.Attributes.PerformLayout();
        var others = doc.Objects.Where(o => o is not GH_Group).Select(o => o.Attributes.Bounds).ToList();

        var loadList = new GH_ValueList { Name = "GPU Load", NickName = "GPU Load" };
        loadList.ListItems.Clear();
        foreach (var (name, expression) in LoadChoices) loadList.ListItems.Add(new GH_ValueListItem(name, expression));
        loadList.SelectItem(0);
        loadList.CreateAttributes();
        var component = new GpuLoadComponent();
        component.CreateAttributes();

        // 位置：GPU Value List 正下方（左緣對齊），Value List 在左、元件在右；與既有物件重疊就往下移
        float x0 = anchor.Attributes.Bounds.Left, listWidth = 300, height = 50;
        RectangleF Box(float y) => new(x0, y, listWidth + 40 + 140, height);
        float y0 = anchor.Attributes.Bounds.Bottom + 20;
        int tries = 0; while (others.Any(b => b.IntersectsWith(Box(y0))) && tries++ < 60) y0 += 25;
        if (tries > 60) { Console.WriteLine("找不到不重疊的位置，不寫檔。"); return 1; }
        loadList.Attributes.Pivot = new PointF(x0, y0);
        doc.AddObject(loadList, false);
        loadList.Attributes.ExpireLayout(); loadList.Attributes.PerformLayout();
        component.Attributes.Pivot = new PointF(loadList.Attributes.Bounds.Right + 40 + 60, y0 + loadList.Attributes.Bounds.Height / 2);
        doc.AddObject(component, false);
        component.Attributes.ExpireLayout(); component.Attributes.PerformLayout();
        component.Params.Input[0].AddSource(loadList);

        foreach (var g in doc.Objects.OfType<GH_Group>().Where(g => g.ObjectIDs.Contains(anchor.InstanceGuid)))
        {
            g.AddObject(loadList.InstanceGuid); g.AddObject(component.InstanceGuid);
            Console.WriteLine($"加入 Group「{g.NickName}」");
        }
        Console.WriteLine($"新增 GPU Load 元件與 Value List 於 {loadList.Attributes.Pivot}（下移 {tries} 次避開重疊）");

        var archive = new GH_Archive(); archive.AppendObject(doc, "Definition"); archive.WriteToFile(target, false, false);
        var (again, againRec) = GhFileUpgrade.LoadDocument(target);
        int moved = again.Objects.Count(o => pivotsBefore.TryGetValue(o.InstanceGuid, out var pv) && pv != o.Attributes.Pivot);
        int wiresAfter = Wires(again);
        bool lists = again.Objects.OfType<GH_ValueList>().Count(l => l.ListItems.Count == 3 && l.ListItems[1].Name == "Discrete GPU") == gpuLists.Count;
        Console.WriteLine($"新檔：記錄 {againRec}、載入 {again.ObjectCount}（原本 {recorded} + 2）；接線 {wiresBefore} → {wiresAfter}；既有物件位置改變 {moved} 個；GPU Value List 完整 {lists}");
        return againRec == again.ObjectCount && again.ObjectCount == recorded + 2 && wiresAfter == wiresBefore + 1 && moved == 0 && lists ? 0 : 1;
    }
}
