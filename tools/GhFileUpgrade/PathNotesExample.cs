// SPDX-License-Identifier: GPL-3.0-or-later
// 1.0.0：範例 GH 檔的相對輸出路徑備註。
//   GhFileUpgrade --path-sources <file.gh>                 列出每個路徑型輸入的來源（診斷用）
//   GhFileUpgrade --path-notes <file.gh> --out <new.gh>    在匯出用的相對路徑 Panel 右側加一個說明 Panel
// 說明 Panel：不透明背景、英文全文、空一行、中文全文；加入原 Panel 所在的 Group。不移動任何既有物件、不改既有接線。
using System.Drawing;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

static class PathNotesExample
{
    // 會寫檔的輸入（出圖、匯出）；讀取用的（Fract Load、Preset Load、Resume…）不加備註
    static readonly string[] OutputInputs = { "Path", "Folder", "Output Folder", "Export Folder", "Parent Folder", "Preset Folder", "Library Folder" };
    static readonly string[] ReadComponents = { "Fract Load", "Preset Library Load", "Preset Library Browse", "Render Data Load", "Field Volume Load", "Fract Example Catalog", "Texture Layer" };

    static IEnumerable<(GH_Component Component, IGH_Param Input, GH_Panel Panel)> PathPanels(GH_Document doc, bool outputsOnly)
    {
        foreach (var c in doc.Objects.OfType<GH_Component>())
        {
            if (outputsOnly && ReadComponents.Contains(c.Name)) continue;
            foreach (var input in c.Params.Input)
            {
                bool pathLike = input.Name.Contains("Path", StringComparison.Ordinal) || input.Name.Contains("Folder", StringComparison.Ordinal) || input.Name.Contains("File", StringComparison.Ordinal);
                if (!pathLike || (outputsOnly && !OutputInputs.Contains(input.Name))) continue;
                foreach (var source in input.Sources)
                    if (Top(source, 0) is GH_Panel panel) yield return (c, input, panel);
            }
        }
    }

    static IGH_DocumentObject Top(IGH_Param source, int depth)
    {
        var top = source.Attributes.GetTopLevel.DocObject;
        if (top.GetType().Name == "GH_Relay" && depth < 6 && top is IGH_Param relay && relay.SourceCount == 1) return Top(relay.Sources[0], depth + 1);
        return top;
    }

    static bool Relative(string text) => text.Trim().Length > 0 && !text.Contains('\n') && !Path.IsPathFullyQualified(Environment.ExpandEnvironmentVariables(text.Trim()));

    public static int Sources(string file)
    {
        var (doc, _) = GhFileUpgrade.LoadDocument(file);
        foreach (var (c, input, panel) in PathPanels(doc, false))
            Console.WriteLine($"{c.Name}「{c.NickName}」.{input.Name} ← Panel {panel.InstanceGuid}「{panel.UserText.Trim()}」{(Relative(panel.UserText) ? "相對" : "絕對")} {(c.Locked ? "停用" : "")}");
        foreach (var c in doc.Objects.OfType<GH_Component>())
            foreach (var input in c.Params.Input.Where(i => (i.Name.Contains("Path") || i.Name.Contains("Folder") || i.Name.Contains("File")) && i.SourceCount == 0))
                Console.WriteLine($"{c.Name}「{c.NickName}」.{input.Name} 未接線");
        return 0;
    }

    static string Note(string value) =>
        $"Relative output path: {value}\n" +
        $"- After you Save As this .gh to your own folder: <that folder>\\{value}\n" +
        $"- While unsaved, or opened from the installed package: Documents\\Mandelhopper\\{value}\n" +
        "Folders are created only when a capture or export actually saves. The component's Status shows the full path.\n" +
        "\n" +
        $"相對輸出路徑：{value}\n" +
        $"- 把這個 .gh 另存到自己的資料夾後：<那個資料夾>\\{value}\n" +
        $"- 未存檔，或直接從安裝的套件開啟：文件\\Mandelhopper\\{value}\n" +
        "真正出圖或匯出時才建立資料夾；元件的 Status 會顯示完整路徑。";

    public static int Run(string file, string target)
    {
        if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var (doc, recorded) = GhFileUpgrade.LoadDocument(file);
        if (doc.ObjectCount != recorded) { Console.WriteLine($"載入 {doc.ObjectCount} 個，記錄 {recorded} 個：有物件沒有載入，不寫檔。"); return 1; }
        if (doc.Objects.OfType<GH_Panel>().Any(p => p.NickName == "Relative output path")) { Console.WriteLine("已經有相對路徑備註，不寫檔。"); return 1; }
        var pivotsBefore = doc.Objects.ToDictionary(o => o.InstanceGuid, o => o.Attributes.Pivot);
        int wiresBefore = Wires(doc);
        var panels = PathPanels(doc, true).Where(x => Relative(x.Panel.UserText)).GroupBy(x => x.Panel.InstanceGuid).Select(g => g.First()).ToList();
        if (panels.Count == 0) { Console.WriteLine("找不到匯出用的相對路徑 Panel，不寫檔。"); return 1; }
        var occupied = doc.Objects.Where(o => o is not GH_Group).Select(o => o.Attributes.Bounds).ToList();
        int added = 0;
        foreach (var (component, input, panel) in panels)
        {
            string value = panel.UserText.Trim();
            var note = new GH_Panel { NickName = "Relative output path" };
            note.CreateAttributes();
            note.UserText = Note(value);
            note.Properties.Colour = Color.FromArgb(255, 255, 250, 220);
            note.Properties.Multiline = true;
            note.Properties.DrawIndices = false;
            note.Properties.DrawPaths = false;
            var size = new SizeF(560, 190);
            var b = panel.Attributes.Bounds;
            // 位置：原 Panel 右側；與既有物件重疊就改放上方、下方，再往外移
            RectangleF? spot = null;
            foreach (var candidate in Candidates(b, size))
                if (!occupied.Any(o => o.IntersectsWith(candidate))) { spot = candidate; break; }
            if (spot is null) { Console.WriteLine($"Panel {panel.InstanceGuid}「{value}」旁找不到不重疊的位置，不寫檔。"); return 1; }
            note.Attributes.Pivot = spot.Value.Location;
            note.Attributes.Bounds = spot.Value;
            doc.AddObject(note, false);
            note.Attributes.Bounds = spot.Value;
            occupied.Add(spot.Value);
            foreach (var g in doc.Objects.OfType<GH_Group>().Where(g => g.ObjectIDs.Contains(panel.InstanceGuid)))
                g.AddObject(note.InstanceGuid);
            added++;
            Console.WriteLine($"{component.Name}「{component.NickName}」.{input.Name} ←「{value}」：原 Panel {b.Location}，備註放在 {spot.Value.Location}");
        }
        var archive = new GH_Archive(); archive.AppendObject(doc, "Definition"); archive.WriteToFile(target, false, false);
        var (again, againRec) = GhFileUpgrade.LoadDocument(target);
        int moved = again.Objects.Count(o => pivotsBefore.TryGetValue(o.InstanceGuid, out var pv) && pv != o.Attributes.Pivot);
        int wiresAfter = Wires(again);
        Console.WriteLine($"新檔：記錄 {againRec}、載入 {again.ObjectCount}（原本 {recorded} + {added}）；接線 {wiresBefore} → {wiresAfter}；既有物件位置改變 {moved} 個");
        return againRec == again.ObjectCount && again.ObjectCount == recorded + added && wiresAfter == wiresBefore && moved == 0 ? 0 : 1;
    }

    static IEnumerable<RectangleF> Candidates(RectangleF b, SizeF size)
    {
        for (int step = 0; step < 40; step++)
        {
            float d = step * 25;
            yield return new RectangleF(b.Right + 20 + d, b.Top, size.Width, size.Height);
            yield return new RectangleF(b.Left, b.Top - 20 - size.Height - d, size.Width, size.Height);
            yield return new RectangleF(b.Left, b.Bottom + 20 + d, size.Width, size.Height);
        }
    }

    static int Wires(GH_Document d) => d.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Input).Concat(d.Objects.OfType<IGH_Param>()).Sum(p => p.SourceCount);
}
