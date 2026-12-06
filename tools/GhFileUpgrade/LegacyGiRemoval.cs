// SPDX-License-Identifier: GPL-3.0-or-later
// 0.3.77-beta.20：舊的 GI Settings（Mandelhopper Lambertian GI）類別已刪除。
// 讀檔時 Grasshopper 會略過它；這裡從封存檔讀出它原本的輸入來源，把只接給它、現在變成孤立的控制項一起移除，其他物件位置與接線不動。
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

static class LegacyGiRemoval
{
    static readonly Guid GiComponent = new("f3607a01-871d-4f5c-a177-4e2ba3600104");

    public static (GH_Document Doc, int Recorded, List<string> Log) Run(string path)
    {
        var log = new List<string>();
        var archive = new GH_Archive();
        if (!archive.ReadFromFile(path)) throw new InvalidDataException("無法讀取 GH 檔：" + path);
        var defs = archive.GetRootNode.FindChunk("Definition").FindChunk("DefinitionObjects");
        int recorded = defs.GetInt32("ObjectCount");
        var giIds = new HashSet<Guid>(); var sources = new HashSet<Guid>();
        foreach (var chunk in defs.Chunks.OfType<GH_Chunk>().Where(c => c.Name == "Object"))
        {
            if (chunk.GetGuid("GUID") != GiComponent) continue;
            var container = chunk.FindChunk("Container");
            giIds.Add(container.GetGuid("InstanceGuid"));
            foreach (var input in container.Chunks.OfType<GH_Chunk>().Where(c => c.Name == "param_input"))
            {
                int n = input.ItemExists("SourceCount") ? input.GetInt32("SourceCount") : 0;
                for (int k = 0; k < n; k++) sources.Add(input.GetGuid("Source", k));
            }
        }
        var doc = new GH_Document();
        if (!archive.ExtractObject(doc, "Definition")) throw new InvalidDataException("無法解析 GH 檔內容：" + path);
        log.Add($"舊 GI Settings {giIds.Count} 個（輸入來源 {sources.Count} 個）；記錄 {recorded}、載入 {doc.ObjectCount}");
        // 載入的外掛若仍有舊 GI 類別（例如 beta.19 還裝著），先移除它本身，再判斷控制項是否變成孤立
        var loadedGi = doc.Objects.Where(o => giIds.Contains(o.InstanceGuid)).ToList();
        if (loadedGi.Count > 0) { doc.RemoveObjects(loadedGi, false); log.Add($"移除已載入的舊 GI Settings {loadedGi.Count} 個"); }
        var remove = new List<IGH_DocumentObject>();
        foreach (var id in sources)
        {
            var o = doc.FindObject(id, true); if (o is null) continue;
            var top = o is IGH_Param p && p.Attributes?.GetTopLevel?.DocObject is { } t ? t : o;
            if (remove.Contains(top)) continue;
            var outs = top is IGH_Component c ? c.Params.Output : top is IGH_Param pp ? new List<IGH_Param> { pp } : new List<IGH_Param>();
            var ins = top is IGH_Component c2 ? c2.Params.Input : new List<IGH_Param>();
            if (outs.Any(x => x.Recipients.Count > 0)) { log.Add($"保留（還有其他接線）：{top.NickName}"); continue; }
            if (top is IGH_Component && ins.Any(x => x.SourceCount > 0)) { log.Add($"保留（有輸入接線）：{top.NickName}"); continue; }
            remove.Add(top); log.Add($"移除只接給舊 GI 的控制項：{top.NickName}（{top.Name}）");
        }
        var gone = new HashSet<Guid>(giIds.Concat(remove.Select(o => o.InstanceGuid)));
        foreach (var g in doc.Objects.OfType<GH_Group>())
            foreach (var id in g.ObjectIDs.Where(gone.Contains).ToList()) g.RemoveObject(id);
        doc.RemoveObjects(remove, false);
        return (doc, recorded - giIds.Count - remove.Count, log);
    }
}
