// SPDX-License-Identifier: GPL-3.0-or-later
// 1.0.0：開檔求解後（不按任何出圖按鈕）各出圖／匯出元件的 Status 是否已顯示會用的 GPU 與輸出位置，且沒有建立資料夾。
//   GhFileUpgrade --status-check <file.gh>
// 只讀檔、不寫檔；Preview 類元件先鎖住（不在無視窗的環境渲染），只列舉 OpenCL 裝置，不做 GPU 運算。
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

static class StatusCheck
{
    public static int Run(string file)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        var before = Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (doc, _) = GhFileUpgrade.LoadDocument(file);
        doc.FilePath = Path.GetFullPath(file);
        foreach (var c in doc.Objects.OfType<GH_Component>().Where(c => c.Name.Contains("Preview", StringComparison.Ordinal) || c.Name.Contains("Viewport", StringComparison.Ordinal)))
            c.Locked = true;
        GH_Document.EnableSolutions = true; doc.Enabled = true; doc.NewSolution(true, GH_SolutionMode.Silent); GH_Document.EnableSolutions = false;
        int exporters = 0, withGpu = 0, withLocation = 0;
        foreach (var c in doc.Objects.OfType<GH_Component>().Where(c => !c.Locked))
        {
            bool gpu = c.Params.Input.Exists(p => p.Name == "GPU");
            bool export = c.Params.Output.Exists(p => p.Name is "Image" or "File" or "EXR" or "Folder" or "Preset Folder") && c.Params.Input.Exists(p => p.Name is "Path" or "Folder" or "Library Folder");
            if (!gpu && !export) continue;
            var status = c.Params.Output.Find(p => p.Name == "Status") ?? c.Params.Output.Find(p => p.Name == "Report");
            string text = status?.VolatileData.AllData(true).OfType<GH_String>().FirstOrDefault()?.Value ?? "（沒有 Status）";
            bool hasGpu = text.Contains("GPU: "), hasLocation = text.Contains("Output location: ") || text.Contains("Saved to: ");
            exporters++; if (gpu && hasGpu) withGpu++; if (export && hasLocation) withLocation++;
            Console.WriteLine($"== {c.Name}「{c.NickName}」GPU 輸入 {gpu}／匯出 {export} → 顯示 GPU {hasGpu}、位置 {hasLocation}");
            if (!hasGpu && !hasLocation) Console.WriteLine($"   求解階段 {c.Phase}；Status 項目 {status?.VolatileDataCount}；執行訊息 {string.Join(" | ", c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Concat(c.RuntimeMessages(GH_RuntimeMessageLevel.Warning)).Concat(c.RuntimeMessages(GH_RuntimeMessageLevel.Remark)))}；輸入資料數 {string.Join(",", c.Params.Input.Select(i => i.Name + "=" + i.VolatileDataCount))}");
            Console.WriteLine("   " + text.Replace("\n", "\n   "));
        }
        var created = Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).Where(d => !before.Contains(d)).ToList();
        Console.WriteLine($"元件 {exporters} 個：顯示 GPU {withGpu}、顯示位置 {withLocation}；求解後新建立的資料夾 {created.Count} 個{(created.Count > 0 ? "：" + string.Join("、", created) : "")}");
        return created.Count == 0 ? 0 : 1;
    }
}
