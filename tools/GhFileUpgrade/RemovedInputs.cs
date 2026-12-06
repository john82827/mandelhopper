// SPDX-License-Identifier: GPL-3.0-or-later
// 唯讀：GhFileUpgrade --removed-inputs <file.gh>：直接讀 GH 封存檔（不經元件 Read），列出 beta.12 移除的輸入是否有接線或非預設值。
using GH_IO.Serialization;

static class RemovedInputs
{
    static readonly string[] Names = { "Julia W Override", "Constant Multiplier W Override", "Absorption Color", "Absorption Density", "Light Map Rotation" };
    static readonly HashSet<Guid> Wanted = new();
    public static int Run(string path)
    {
        var archive = new GH_Archive(); archive.ReadFromFile(path);
        int found = 0;
        void Walk(GH_IReader chunk, string owner)
        {
            string name = chunk.ItemExists("Name") ? chunk.GetString("Name") : "";
            if (chunk.Name.StartsWith("param_input", StringComparison.Ordinal) && Array.IndexOf(Names, name) >= 0)
            {
                int sources = chunk.ItemExists("SourceCount") ? chunk.GetInt32("SourceCount") : 0;
                var data = chunk.FindChunk("PersistentData");
                string value = data is null ? "（無）" : string.Join(" ", data.Chunks.OfType<GH_IReader>().SelectMany(b => b.Chunks.OfType<GH_IReader>()).SelectMany(i => i.Items).Select(i => i.Name + "=" + i.InternalData));
                var guids = Enumerable.Range(0, sources).Select(i => chunk.GetGuid("Source", i)).ToArray();
                Console.WriteLine($"{owner}：{name}：接線 {sources}（{string.Join(",", guids)}）；保存值 {value}");
                Wanted.UnionWith(guids);
                found++;
            }
            string next = chunk.ItemExists("Name") && !chunk.Name.StartsWith("param_", StringComparison.Ordinal) ? chunk.GetString("Name") : owner;
            foreach (var c in chunk.Chunks.OfType<GH_IReader>()) Walk(c, next);
        }
        Walk(archive.GetRootNode, "");
        if (Wanted.Count > 0)
        {
            var doc = new Grasshopper.Kernel.GH_Document(); archive.ExtractObject(doc, "Definition");
            foreach (var g in Wanted)
                if (doc.FindObject(g, true) is Grasshopper.Kernel.IGH_Param p)
                { var top = p.Attributes.GetTopLevel.DocObject; if (top is Grasshopper.Kernel.IGH_ActiveObject a) { a.ClearData(); a.CollectData(); a.ComputeData(); }
                  Console.WriteLine($"   來源 {g.ToString()[..8]}：{top.GetType().Name}「{top.NickName}」值 {string.Join(" ", p.VolatileData.AllData(true).Select(x => x.ToString()))}；它的輸出還接到 {p.Recipients.Count} 個輸入"); }
        }
        Console.WriteLine($"共 {found} 個");
        return 0;
    }
}
