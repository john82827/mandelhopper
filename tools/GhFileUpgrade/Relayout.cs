// SPDX-License-Identifier: GPL-3.0-or-later
// GhFileUpgrade --dump-layout <file.gh> --out <layout.json>：列出每個物件的型別、名稱、分類、位置、群組與接線，
// 給重新排版前分析分區用（只讀，不改檔）。
using System.Text.Json;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using GH_IO.Serialization;
using Mandelhopper.Grasshopper;

static class Relayout
{
    public static object Describe(IGH_DocumentObject o, Dictionary<Guid, List<Guid>> groupsOf)
    {
        o.Attributes.ExpireLayout(); o.Attributes.PerformLayout();
        var b = o.Attributes.Bounds;
        IEnumerable<IGH_Param> Inputs() => o is IGH_Component c ? c.Params.Input : o is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
        IEnumerable<IGH_Param> Outputs() => o is IGH_Component c ? c.Params.Output : o is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
        return new
        {
            id = o.InstanceGuid,
            type = o.GetType().FullName,
            assembly = o.GetType().Assembly.GetName().Name,
            name = o.Name,
            nick = o.NickName,
            category = o.Category,
            sub = o.SubCategory,
            x = b.X, y = b.Y, w = b.Width, h = b.Height,
            groups = groupsOf.TryGetValue(o.InstanceGuid, out var g) ? g : new List<Guid>(),
            inputs = Inputs().Select(p => new { p.Name, p.NickName, sources = p.Sources.Select(s => new { obj = s.Attributes.GetTopLevel.DocObject.InstanceGuid, param = s.NickName }).ToArray() }).ToArray(),
            outputs = Outputs().Select(p => new { p.Name, p.NickName, recipients = p.Recipients.Count }).ToArray(),
            group = o is GH_Group gr ? new { members = gr.ObjectIDs.ToArray(), colour = gr.Colour.ToArgb() } : null,
        };
    }

    public static int Dump(GH_Document doc, string output)
    {
        var groupsOf = new Dictionary<Guid, List<Guid>>();
        foreach (var g in doc.Objects.OfType<GH_Group>())
            foreach (var id in g.ObjectIDs)
                (groupsOf.TryGetValue(id, out var list) ? list : groupsOf[id] = new List<Guid>()).Add(g.InstanceGuid);
        var all = doc.Objects.Select(o => Describe(o, groupsOf)).ToArray();
        File.WriteAllText(output, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = false }));
        Console.WriteLine($"已輸出 {all.Length} 個物件：{output}");
        return 0;
    }

    public static int ListFormulas(string output)
    {
        var types = typeof(Mandelhopper.Grasshopper.OfficialFormulaComponent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(Mandelhopper.Grasshopper.OfficialFormulaComponent).IsAssignableFrom(t));
        var rows = new List<string>();
        foreach (var t in types)
        {
            var c = (GH_Component)Activator.CreateInstance(t)!;
            rows.Add($"{c.SubCategory}	{t.Name}	{c.Name}	{c.Exposure}	{c.Params.Input.Count}");
        }
        File.WriteAllLines(output, rows.OrderBy(r => r));
        Console.WriteLine($"公式元件 {rows.Count} 個：{output}");
        return 0;
    }

    static IEnumerable<IGH_Param> InputsOf(IGH_DocumentObject x) => x is IGH_Component c ? c.Params.Input : x is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
    static IEnumerable<IGH_Param> OutputsOf(IGH_DocumentObject x) => x is IGH_Component c ? c.Params.Output : x is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
    static IGH_DocumentObject Top(IGH_Param p) => p.Attributes.GetTopLevel.DocObject;

    /// <summary>每個碎形分類挑 1～3 個代表（形狀差異大的）；變換分類各挑 1 個。</summary>
    public static readonly (string Category, string[] Formulas)[] Picks =
    {
        ("Mandelbulb A", new[] { "mandelbulb", "mandelbar", "mandelbulb_juliabulb" }),
        ("Mandelbulb B", new[] { "mandelnest", "mandeltorus", "mandelbulb_sin_cos" }),
        ("Bulb Variants", new[] { "msltoe_donut", "riemann_sphere_msltoe", "box_fold_bulb_pow2" }),
        ("Mandelbox & Surf", new[] { "mandelbox", "amazing_surf", "kaleidoscopic_ifs" }),
        ("Abox", new[] { "abox_mod1", "abox_mod_kali", "abox_tetra" }),
        ("Menger", new[] { "menger_sponge", "sierpinski3d", "vicsek" }),
        ("Kleinian & DE", new[] { "jos_kleinian", "pseudo_kleinian", "spheretree" }),
        ("Algebra", new[] { "quaternion3d", "aexion", "xenodreambuie" }),
        ("dIFS", new[] { "difs_menger", "difs_torus", "difs_greek_ifs" }),
        ("Abs & Add", new[] { "transf_abs_add_tglad_fold" }),
        ("Box Fold A", new[] { "transf_box_fold" }),
        ("Box Fold B", new[] { "transf_menger_fold" }),
        ("Rotation & Scale", new[] { "transf_rotation" }),
        ("Spherical", new[] { "transf_spherical_fold" }),
        ("Trig & Benesi", new[] { "transf_benesi_t1" }),
        ("dIFS Transform A", new[] { "transf_difs_box" }),
        ("dIFS Transform B", new[] { "transf_difs_torus" }),
    };

    public static void Save(GH_Document doc, string path)
    {
        var archive = new GH_Archive(); archive.AppendObject(doc, "Definition"); archive.WriteToFile(path, false, false);
    }

    /// <summary>移除所有原版公式元件與 Cluster（含只接給它們的控制項、空掉的群組），重新放置代表公式與 02 Clusters，
    /// 原本有接出去的碎形各隨機換一個不同的碎形接回同樣的位置。位置先放在原點附近，之後由排版步驟決定。</summary>
    public static List<string> Prepare(GH_Document doc, string vendor, int seed)
    {
        var log = new List<string>();
        var removed = new HashSet<Guid>();
        var formulas = doc.Objects.OfType<OfficialFormulaComponent>().ToList();
        var clusters = doc.Objects.OfType<GH_Cluster>().ToList();
        foreach (var o in formulas.Cast<IGH_DocumentObject>().Concat(clusters)) removed.Add(o.InstanceGuid);
        log.Add($"原本：公式元件 {formulas.Count} 個、Cluster {clusters.Count} 個");
        // 0.3.77-beta.20 移除的舊版元件：輸出沒有接線的才拿掉（連同只接給它的控制項）
        foreach (var o in doc.Objects.Where(o => o.GetType().Name == "GiAuthoringSettings").ToList())
        {
            if (OutputsOf(o).Any(p => p.Recipients.Count > 0)) { log.Add($"注意：{o.Name} 的輸出有接線，保留"); continue; }
            removed.Add(o.InstanceGuid); log.Add($"移除舊版元件：{o.Name}（輸出沒有接線）");
        }

        // 記下碎形接出去的線：(原物件, 輸出序號, 目標參數)
        var outgoing = new List<(IGH_DocumentObject From, int Output, IGH_Param Target)>();
        foreach (var o in doc.Objects.Where(o => removed.Contains(o.InstanceGuid)))
        {
            var outs = OutputsOf(o).ToList();
            for (int i = 0; i < outs.Count; i++)
                foreach (var r in outs[i].Recipients)
                    if (!removed.Contains(Top(r).InstanceGuid)) outgoing.Add((o, i, r));
        }

        // 只接給被移除物件的控制項（沒有輸入來源的物件，或 Params 類的參數），反覆找到不再增加
        int controls = 0;
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var o in doc.Objects.Where(o => !removed.Contains(o.InstanceGuid) && o is not GH_Group).ToList())
            {
                var recipients = OutputsOf(o).SelectMany(p => p.Recipients).Select(Top).ToList();
                if (recipients.Count == 0 || !recipients.All(r => removed.Contains(r.InstanceGuid))) continue;
                bool pure = InputsOf(o).All(p => p.SourceCount == 0) || o is IGH_Param;
                if (!pure) continue;
                removed.Add(o.InstanceGuid); controls++; changed = true;
            }
        }
        log.Add($"一起移除只接給它們的控制項 {controls} 個；改接 {outgoing.Count} 條線");

        // 從群組拿掉；空掉的群組刪除（含「取代 Cluster」「已加入對應的原版公式元件」標記群組）
        var groups = doc.Objects.OfType<GH_Group>().ToList();
        foreach (var g in groups) foreach (var id in g.ObjectIDs.Where(removed.Contains).ToList()) g.RemoveObject(id);
        int emptyGroups = 0;
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var g in doc.Objects.OfType<GH_Group>().Where(g => !removed.Contains(g.InstanceGuid)).ToList())
                if (g.ObjectIDs.All(id => removed.Contains(id) || doc.FindObject(id, true) is null)) { removed.Add(g.InstanceGuid); emptyGroups++; changed = true; foreach (var h in groups) h.RemoveObject(g.InstanceGuid); }
        }
        log.Add($"刪除空群組 {emptyGroups} 個");
        foreach (var o in doc.Objects.Where(o => removed.Contains(o.InstanceGuid)))
            foreach (var p in InputsOf(o)) p.RemoveAllSources();
        foreach (var (_, _, t) in outgoing) foreach (var s in t.Sources.Where(s => removed.Contains(Top(s).InstanceGuid)).ToList()) t.RemoveSource(s);
        doc.RemoveObjects(doc.Objects.Where(o => removed.Contains(o.InstanceGuid)).ToList(), false);

        // 新的代表公式元件
        var byName = typeof(OfficialFormulaComponent).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(OfficialFormulaComponent).IsAssignableFrom(t))
            .ToDictionary(t => t.Name.Substring("OfficialFormula_".Length), StringComparer.Ordinal);
        var fractals = new List<(string Name, IGH_Component Comp)>();
        float y = 0;
        foreach (var (category, names) in Picks)
            foreach (var n in names)
            {
                var c = (IGH_Component)Activator.CreateInstance(byName[n])!;
                c.CreateAttributes(); c.Attributes.Pivot = new System.Drawing.PointF(0, y += 50);
                doc.AddObject(c, false);
                if (!n.StartsWith("transf_", StringComparison.Ordinal)) fractals.Add((n, c));
                if (c.SubCategory != category) log.Add($"注意：{n} 的分類是 {c.SubCategory}，不是 {category}");
            }
        log.Add($"新增公式元件 {Picks.Sum(p => p.Formulas.Length)} 個（碎形 {fractals.Count}、變換 {Picks.Sum(p => p.Formulas.Length) - fractals.Count}）");

        // 02 Clusters（目前版本的多公式組合）
        string temp = Path.Combine(Path.GetTempPath(), "mh-relayout-clusters-" + Guid.NewGuid().ToString("N"));
        int clusterCount = 0;
        foreach (var path in FormulaHybridClusters.Export(temp, vendor))
        {
            var uo = new GH_UserObject(path); uo.ReadFromFile();
            var cluster = (GH_Cluster)uo.InstantiateObject(); cluster.CreateAttributes(); cluster.Attributes.Pivot = new System.Drawing.PointF(300, y += 50);
            doc.AddObject(cluster, false); clusterCount++;
        }
        try { Directory.Delete(temp, true); } catch { }
        log.Add($"新增 02 Clusters {clusterCount} 個");

        // 改接：每個原本有接出去的碎形，隨機換成一個不同的新碎形（彼此也不同）
        var rng = new Random(seed);
        var pool = fractals.OrderBy(_ => rng.Next()).ToList();
        var replacement = new Dictionary<Guid, (string Name, IGH_Component Comp)>();
        foreach (var (from, output, target) in outgoing)
        {
            if (!replacement.TryGetValue(from.InstanceGuid, out var pick))
            {
                string oldName = from is OfficialFormulaComponent ? from.GetType().Name.Substring("OfficialFormula_".Length) : from.Name;
                pick = pool.First(p => !string.Equals(p.Name, oldName, StringComparison.OrdinalIgnoreCase) && !string.Equals(p.Comp.Name, from.Name, StringComparison.OrdinalIgnoreCase));
                pool.Remove(pick); replacement[from.InstanceGuid] = pick;
            }
            target.AddSource(pick.Comp.Params.Output[Math.Min(output, pick.Comp.Params.Output.Count - 1)]);
            log.Add($"改接：{from.Name}（{from.GetType().Name}）輸出 {output} → {Top(target).Name}.{target.Name}，換成 {pick.Comp.Name}");
        }
        return log;
    }

    public sealed record Move(Guid id, float x, float y);
    public sealed record NewGroup(Guid id, string nick, int colour, Guid[] members);
    public sealed record AddMembers(Guid group, Guid[] members);
    public sealed record Label(Guid id, string text, float x, float y, float size);
    public sealed record Plan(Move[] moves, NewGroup[] groups, AddMembers[] add, Label[] labels);

    /// <summary>套用排版：把每個物件的外框左上角移到指定位置；建立分區群組、把控制項加入所屬功能群組。</summary>
    public static List<string> Apply(GH_Document doc, string planFile)
    {
        var plan = JsonSerializer.Deserialize<Plan>(File.ReadAllText(planFile))!;
        var log = new List<string>();
        foreach (var m in plan.moves)
        {
            var o = doc.FindObject(m.id, true); if (o is null) { log.Add("找不到 " + m.id); continue; }
            o.Attributes.ExpireLayout(); o.Attributes.PerformLayout();
            var b = o.Attributes.Bounds; var p = o.Attributes.Pivot;
            o.Attributes.Pivot = new System.Drawing.PointF(p.X + m.x - b.X, p.Y + m.y - b.Y);
            o.Attributes.ExpireLayout(); o.Attributes.PerformLayout();
        }
        foreach (var a in plan.add)
            if (doc.FindObject(a.group, true) is GH_Group g) foreach (var id in a.members) if (!g.ObjectIDs.Contains(id)) g.AddObject(id);
        foreach (var l in plan.labels ?? Array.Empty<Label>())
        {
            var sc = new GH_Scribble { Text = l.text, Font = new System.Drawing.Font(GH_FontServer.StandardBold.FontFamily, l.size, System.Drawing.FontStyle.Bold) };
            sc.NewInstanceGuid(l.id); sc.CreateAttributes(); sc.Attributes.Pivot = new System.Drawing.PointF(l.x, l.y);
            doc.AddObject(sc, false);
            sc.Attributes.ExpireLayout(); sc.Attributes.PerformLayout();
            var b = sc.Attributes.Bounds; sc.Attributes.Pivot = new System.Drawing.PointF(l.x + (sc.Attributes.Pivot.X - b.X), l.y + (sc.Attributes.Pivot.Y - b.Y));
            sc.Attributes.ExpireLayout(); sc.Attributes.PerformLayout();
        }
        foreach (var n in plan.groups)
        {
            var g = new GH_Group { NickName = n.nick, Colour = System.Drawing.Color.FromArgb(n.colour), Border = GH_GroupBorder.Box };
            if (n.id != Guid.Empty) g.NewInstanceGuid(n.id);
            g.CreateAttributes();
            foreach (var id in n.members) g.AddObject(id);
            doc.AddObject(g, false);
            doc.DeselectAll();
        }
        log.Add($"移動 {plan.moves.Length} 個物件；新增群組 {plan.groups.Length} 個、標題 {plan.labels?.Length ?? 0} 個；擴充群組 {plan.add.Length} 個");
        return log;
    }

    /// <summary>檢查：非群組物件外框互相重疊的組數、接線數。</summary>
    public static (int Overlaps, int Wires, List<string> Samples) Check(GH_Document doc)
    {
        var boxes = doc.Objects.Where(o => o is not GH_Group).Select(o => { o.Attributes.ExpireLayout(); o.Attributes.PerformLayout(); return (o.Name, B: o.Attributes.Bounds); }).OrderBy(x => x.B.X).ToArray();
        int overlaps = 0; var samples = new List<string>();
        for (int i = 0; i < boxes.Length; i++)
            for (int j = i + 1; j < boxes.Length && boxes[j].B.X < boxes[i].B.Right; j++)
                if (System.Drawing.RectangleF.Intersect(boxes[i].B, boxes[j].B) is { Width: > 1, Height: > 1 }) { overlaps++; if (samples.Count < 8) samples.Add($"{boxes[i].Name}@{boxes[i].B.X:0},{boxes[i].B.Y:0}／{boxes[j].Name}@{boxes[j].B.X:0},{boxes[j].B.Y:0}"); }
        int wires = doc.Objects.SelectMany(InputsOf).Sum(p => p.SourceCount);
        return (overlaps, wires, samples);
    }
}
