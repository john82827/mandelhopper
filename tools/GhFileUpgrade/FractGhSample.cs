// SPDX-License-Identifier: GPL-3.0-or-later
// Fract → GH 抽測：
//   --fract-gh-scan <資料夾>：742 個原版範例全部跑 FractGhGraph.Build（不渲染），記錄成功與否、產生的元件種類，用來挑選差異大的範例。
//   --fract-gh-sample <資料夾> --names a,b,c：對指定範例
//     1. Build 並寫出 GH 檔（和 Fract → GH 元件相同的 FractGhGraph.Write）；
//     2. 用 GH_Archive 重新開檔，檢查物件全部載入、沒有隱藏／找不到的元件、每條接線的來源都存在；
//     3. 從重新開啟的檔案求解 Field／Capture Preset／相機，檢查元件錯誤與警告、原版補丁可表達；
//     4. 用原版 kernel（NVIDIA）各出一張圖：原 .fract 直接出圖 vs GH 檔的 Field＋Preset＋相機出圖，比較差異。
using System.Text;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class FractGhSample
{
    public static string Examples => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../vendor/mandelbulber2/mandelbulber2/deploy/share/mandelbulber2/examples"));

    static string Tags(GH_Document doc) => string.Join(",", doc.Objects.Where(o => o is not GH_Group && o is not GH_Scribble && o is not GH_Panel && o is not GH_NumberSlider && o is not GH_BooleanToggle && o is not GH_ValueList && o is not Grasshopper.Kernel.Parameters.Param_FilePath && o is not GH_ColourSwatch && o.GetType().Namespace?.StartsWith("Grasshopper") != true)
        .GroupBy(o => o.Name).OrderBy(g => g.Key).Select(g => g.Key + (g.Count() > 1 ? "×" + g.Count() : "")));

    /// <summary>Rhino 實機測試用：把 Fract → GH 檔的 Preview Enabled toggle 改成 True，另存新檔（原檔不動）。</summary>
    public static int EnablePreview(string input, string output)
    {
        if (File.Exists(output)) { Console.WriteLine("輸出檔已存在"); return 2; }
        var archive = new GH_Archive(); archive.ReadFromFile(input);
        var gh = new GH_Document(); archive.ExtractObject(gh, "Definition");
        var preview = gh.Objects.OfType<RayMarchPresetPreview>().Single();
        var toggle = (GH_BooleanToggle)preview.Params.Input[3].Sources.Single(); toggle.Value = true;
        var save = new GH_Archive(); save.AppendObject(gh, "Definition"); save.WriteToFile(output, false, false);
        Console.WriteLine("已寫出：" + output); return 0;
    }

    /// <summary>只寫出 GH 檔（不出圖、不用 GPU），檢查排版用。</summary>
    public static int WriteOnly(string folder, string[] names)
    {
        Directory.CreateDirectory(folder); int failures = 0;
        foreach (string name in names)
        {
            string file = Path.Combine(Examples, name.EndsWith(".fract") ? name : name + ".fract");
            var result = FractGhGraph.Build(FractDocument.Read(file));
            if (!result.Success) { failures++; Console.WriteLine("擋下：" + name + "：" + string.Join(" / ", result.Report.Where(r => r.StartsWith("BLOCK")))); continue; }
            Console.WriteLine("已寫出：" + FractGhGraph.Write(result, folder, Path.GetFileNameWithoutExtension(file)));
        }
        return failures == 0 ? 0 : 1;
    }

    public static int Scan(string folder)
    {
        Directory.CreateDirectory(folder);
        var files = Directory.GetFiles(Examples, "*.fract", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Where(f => (Environment.GetEnvironmentVariable("MH_ONLY") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries) is var only && (only.Length == 0 || only.Any(o => f.Replace(Path.DirectorySeparatorChar, '/').EndsWith("/" + o + ".fract")))).ToArray();
        var lines = new List<string> { "範例\t結果\t物件數\t元件\t備註" };
        int pass = 0, blocked = 0, unsupported = 0, n = 0;
        foreach (var file in files)
        {
            string rel = Path.GetRelativePath(Examples, file).Replace('\\', '/');
            if (++n % 50 == 0) Console.WriteLine($"  {n}/{files.Length}");
            try
            {
                var doc = FractDocument.Read(file);
                var result = FractGhGraph.Build(doc);
                if (!result.Success)
                {
                    bool unsup = !FractScenes.Read(doc, "", true).CanRender;
                    if (unsup) unsupported++; else blocked++;
                    lines.Add($"{rel}\t{(unsup ? "不支援" : "擋下")}\t\t\t{string.Join("；", result.Report.Where(r => r.StartsWith("BLOCK")).Take(2))}");
                    continue;
                }
                pass++;
                var archive = new GH_Archive(); archive.Deserialize_Binary(result.Data!);
                using var gh = new GH_Document(); archive.ExtractObject(gh, "Definition");
                lines.Add($"{rel}\t通過\t{result.Objects}\t{Tags(gh)}\t{string.Join("；", result.Report.Where(r => r.Contains("Official Formula Source") || r.StartsWith("NOTE formula")).Concat(result.Report.Where(r => r.StartsWith("NOTE") || r.StartsWith("RGB8")).Take(2)).Distinct())}");
            }
            catch (Exception e) { blocked++; lines.Add($"{rel}\t例外\t\t\t{e.GetType().Name}：{e.Message.Split('\n')[0]}"); }
        }
        string summary = $"範例 {files.Length} 個：通過 {pass}、擋下 {blocked}、場景不支援 {unsupported}";
        lines.Insert(0, "# " + summary);
        File.WriteAllLines(Path.Combine(folder, "scan.tsv"), lines, new UTF8Encoding(true));
        Console.WriteLine(summary);
        return 0;
    }

    static (double Mean, double Max, double Bright) Diff(string a, string b)
    {
        using var x = new System.Drawing.Bitmap(a); using var y = new System.Drawing.Bitmap(b);
        if (x.Width != y.Width || x.Height != y.Height) return (double.NaN, double.NaN, 0);
        double sum = 0, max = 0, br = 0; int n = 0;
        for (int j = 0; j < x.Height; j += 2) for (int i = 0; i < x.Width; i += 2)
            {
                var p = x.GetPixel(i, j); var q = y.GetPixel(i, j);
                double d = (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B)) / 3.0;
                sum += d; max = Math.Max(max, d); br += (p.R + p.G + p.B) / 3.0; n++;
            }
        return (sum / n, max, br / n);
    }

    // 只排除 Preview 與 Fract 文件元件（會出圖或讀檔），其他資料元件都求解
    static void Solve(IGH_DocumentObject target, HashSet<Guid> done)
    {
        if (!done.Add(target.InstanceGuid) || target is RayMarchPresetPreview || target.Name.StartsWith("Fract ", StringComparison.Ordinal)) return;
        IEnumerable<IGH_Param> inputs = target is IGH_Component c ? c.Params.Input : target is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
        foreach (var s in inputs.SelectMany(p => p.Sources)) Solve(s.Attributes.GetTopLevel.DocObject, done);
        if (target is OfficialFormulaSourceComponent src)
        {
            // 與匯出器（FractGraphCanvas.SolveData）相同：Value List 依前一次求解的內容補上選項，最多重算 4 次
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (attempt > 0) foreach (var v in src.Params.Input.SelectMany(p => p.Sources).OfType<GH_ValueList>()) { v.ClearData(); v.ExpireSolution(false); v.CollectData(); v.ComputeData(); }
                src.ClearData(); src.ExpireSolution(false); src.CollectData(); src.ComputeData();
                if (src.Params.Output[0].VolatileData.AllData(true).Any(g => g is not null)) { SourceAttempts = attempt + 1; break; }
            }
            return;
        }
        if (target is IGH_ActiveObject a) { a.ClearData(); a.ExpireSolution(false); a.CollectData(); a.ComputeData(); }
    }
    static int SourceAttempts;

    public static int Sample(string folder, string[] names, int width = 480, int height = 270)
    {
        Directory.CreateDirectory(folder);
        var devices = OpenClMandelbulb.EnumerateGpuDevices();
        var device = devices.First(d => d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));
        Console.WriteLine("GPU：" + device.Name);
        var server = Grasshopper.Instances.ComponentServer;
        int failures = 0;
        var summary = new List<string> { "| 範例 | 物件 | 開檔 | 元件訊息 | 原版路徑 | 平均差 | 結果 |", "|---|---|---|---|---|---|---|" };
        foreach (string name in names)
        {
            string file = Path.Combine(Examples, name.EndsWith(".fract") ? name : name + ".fract");
            string stem = Path.GetFileNameWithoutExtension(file);
            var log = new List<string> { "# " + stem };
            bool ok = true;
            void Fail(string m) { ok = false; log.Add("失敗：" + m); }
            string objs = "", open = "", msgs = "", engine = "", diff = "";
            try
            {
                var doc = FractDocument.Read(file);
                var result = FractGhGraph.Build(doc);
                log.AddRange(result.Report.Select(r => "報告：" + r));
                if (!result.Success) { Fail("匯出被擋下"); throw new OperationCanceledException(); }
                string path = FractGhGraph.Write(result, folder, stem);
                log.Add("GH 檔：" + path);

                // 2. 重新開檔
                var archive = new GH_Archive(); archive.ReadFromFile(path);
                int recorded = archive.GetRootNode.FindChunk("Definition").FindChunk("DefinitionObjects").GetInt32("ObjectCount");
                var gh = new GH_Document(); archive.ExtractObject(gh, "Definition");
                objs = gh.ObjectCount.ToString(); open = recorded == gh.ObjectCount ? "全部載入" : $"{gh.ObjectCount}/{recorded}";
                if (recorded != gh.ObjectCount) Fail($"記錄 {recorded} 個物件，只載入 {gh.ObjectCount} 個");
                var hidden = gh.Objects.Where(o => o is not GH_Group && server.EmitObjectProxy(o.ComponentGuid) is { } p && p.Exposure == GH_Exposure.hidden && o is not IGH_Param).Select(o => o.Name).Distinct().ToList();
                if (hidden.Count > 0) Fail("用到隱藏元件：" + string.Join("、", hidden));
                var placeholders = gh.Objects.Count(o => o.GetType().Name.Contains("Placeholder")); if (placeholders > 0) Fail($"找不到的元件 {placeholders} 個");
                int wires = 0;
                foreach (var o in gh.Objects)
                {
                    var ins = o is IGH_Component c ? c.Params.Input : o is IGH_Param p ? new List<IGH_Param> { p } : new List<IGH_Param>();
                    foreach (var i in ins) foreach (var s in i.Sources) { wires++; if (gh.FindObject(s.Attributes.GetTopLevel.DocObject.InstanceGuid, true) is null) Fail("接線來源不存在：" + i.Name); }
                }
                // 控制項：每個 slider／toggle／value list／panel 都要接到某個元件（沒有孤立控制項）
                var orphans = gh.Objects.Where(o => o is GH_NumberSlider or GH_BooleanToggle or GH_ValueList or GH_ColourSwatch && ((IGH_Param)o).Recipients.Count == 0).Select(o => o.NickName).ToList();
                if (orphans.Count > 0) Fail("沒有接出去的控制項：" + string.Join("、", orphans.Take(8)));
                log.Add($"物件 {gh.ObjectCount}、接線 {wires}；元件：{Tags(gh)}");

                // 3. 求解
                var preview = gh.Objects.OfType<RayMarchPresetPreview>().FirstOrDefault();
                var nebulaComp = gh.Objects.OfType<GH_Component>().FirstOrDefault(c => c.Params.Output.Any(p => p.Type == typeof(NebulaGoo)));
                IGH_Param? FieldSource() => preview?.Params.Input[0].Sources.FirstOrDefault();
                IGH_Param? PresetSource() => preview?.Params.Input[5].Sources.FirstOrDefault();
                var camComp = gh.Objects.OfType<CaptureCameraSettings>().FirstOrDefault();
                if (camComp is null) Fail("沒有相機元件");
                var fieldParam = FieldSource() ?? gh.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Output).FirstOrDefault(p => p.Type == typeof(FieldGoo) && p.Recipients.Count == 0);
                var presetParam = PresetSource() ?? gh.Objects.OfType<CapturePresetSettings>().FirstOrDefault()?.Params.Output[0];
                if (preview is null && nebulaComp is null) Fail("沒有 Preview 元件");
                if (preview is not null)
                {
                    string Val(int i) { var inp = preview.Params.Input[i]; var src = inp.Sources.FirstOrDefault(); return src is null ? "（未接）" : src is GH_BooleanToggle t ? $"Toggle {t.Value}" : src is GH_ValueList v ? $"Value List {v.FirstSelectedItem?.Name}" : src is GH_NumberSlider n ? $"Slider {n.CurrentValue}" : src.Attributes.GetTopLevel.DocObject.Name; }
                    log.Add($"Preview：Field ← {Val(0)}；Enabled ← {Val(3)}；Preset ← {Val(5)}；Engine ← {Val(6)}");
                    if (preview.Params.Input[3].Sources.FirstOrDefault() is not GH_BooleanToggle { Value: false }) Fail("Preview 不是預設關閉");
                    if (preview.Params.Input[6].Sources.FirstOrDefault() is not GH_ValueList { FirstSelectedItem.Name: "Auto" }) Fail("Preview 的 Engine 不是 Value List 選 Auto");
                }
                if (fieldParam is null || presetParam is null || camComp is null) throw new OperationCanceledException();
                var done = new HashSet<Guid>(); SourceAttempts = 0;
                Solve(fieldParam.Attributes.GetTopLevel.DocObject, done);
                Solve(presetParam.Attributes.GetTopLevel.DocObject, done);
                Solve(camComp, done);
                if (nebulaComp is not null) Solve(nebulaComp, done);
                if (SourceAttempts > 1) log.Add($"注意：Official Formula Source 求解 {SourceAttempts} 次才有輸出（Value List 選項依前一次結果補上）");
                int unsolved = gh.Objects.OfType<GH_Component>().Count(c => c is not RayMarchPresetPreview && !done.Contains(c.InstanceGuid));
                if (unsolved > 0) log.Add($"注意：有 {unsolved} 個元件不在 Field／Preset／相機的上游，沒有求解：" + string.Join("、", gh.Objects.OfType<GH_Component>().Where(c => c is not RayMarchPresetPreview && !done.Contains(c.InstanceGuid)).Select(c => c.Name).Distinct().Take(10)));
                var messages = gh.Objects.OfType<IGH_ActiveObject>().SelectMany(o => o.RuntimeMessages(GH_RuntimeMessageLevel.Error).Select(m => "錯誤 " + o.Name + "：" + m)
                    .Concat(o.RuntimeMessages(GH_RuntimeMessageLevel.Warning).Select(m => "警告 " + o.Name + "：" + m))).Distinct().ToList();
                msgs = messages.Count == 0 ? "無" : $"{messages.Count(m => m.StartsWith("錯誤"))} 錯誤／{messages.Count(m => m.StartsWith("警告"))} 警告";
                log.AddRange(messages);
                if (messages.Any(m => m.StartsWith("錯誤"))) Fail("元件有錯誤");
                var field = fieldParam.VolatileData.AllData(true).OfType<FieldGoo>().Single().Value;
                var preset = presetParam.VolatileData.AllData(true).OfType<CapturePresetGoo>().Single().Value;
                var cam = camComp.Params.Output[0].VolatileData.AllData(true).OfType<CaptureCameraGoo>().Single().Value;

                // 4. 出圖比對
                var table = OfficialKernelRenderer.ComposeParameters(field, preset, out string? why);
                if (table is null) { engine = "無法表達"; Fail("原版 kernel 無法表達（Preview 會退回 Mandelhopper 引擎）：" + why); throw new OperationCanceledException(); }
                if (nebulaComp is not null)
                {
                    File.WriteAllText(Path.Combine(folder, stem + ".table-gh-before-nebula.txt"), table.ToText());
                    var nebula = nebulaComp.Params.Output.First(p => p.Type == typeof(NebulaGoo)).VolatileData.AllData(true).OfType<NebulaGoo>().Single().Value;
                    table = OfficialNebulaPatches.Apply(table, nebula);
                }
                engine = "原版 2.34";
                File.WriteAllText(Path.Combine(folder, stem + ".table-fract.txt"), OfficialKernelRenderer.DecodeParameters(doc.Text).ToText());
                File.WriteAllText(Path.Combine(folder, stem + ".table-gh.txt"), table.ToText());
                using var renderer = new OfficialKernelRenderer(device);
                string Render(OfficialKernelScene scene, string label)
                {
                    (RenderFrame Frame, OfficialKernelStatistics Statistics) r;
                    try { r = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = 16 }, default); }
                    catch (InvalidOperationException e) { throw new InvalidOperationException($"[{label}] " + e.Message, e); }
                    var (frame, stats) = r;
                    string png = Path.Combine(folder, $"{stem}.{label}.png");
                    PngWriter.Save(frame, png);
                    return png;
                }
                string a, a2, cpng;
                using (var s0 = OfficialKernelRenderer.Prepare(doc.Text, width, height)) { a = Render(s0, "fract"); }
                using (var s0 = OfficialKernelRenderer.Prepare(doc.Text, width, height)) { a2 = Render(s0, "fract2"); }
                var fit = TiledCapture.FitCamera(cam, width, height);
                var mapped = OfficialKernelCamera.FromRayCamera(fit, table, out string? cw);
                if (mapped is null) { Fail("相機無法對應：" + cw); throw new OperationCanceledException(); }
                using (var s2 = OfficialKernelRenderer.Prepare(table, width, height, mapped.ForCapture())) cpng = Render(s2, "gh");
                var noise = Diff(a, a2); var full = Diff(a, cpng);
                double limit = Math.Max(3, noise.Mean * 2 + 1);
                diff = $"{full.Mean:0.00}（雜訊 {noise.Mean:0.00}）";
                log.Add($"出圖：原檔 {a}；平均亮度 {noise.Bright:0.0}；原檔重出一次的差（雜訊）{noise.Mean:0.00}");
                log.Add($"  GH 檔（Field＋Preset＋相機） {cpng}：平均差 {full.Mean:0.00}、最大差 {full.Max:0}");
                if (full.Mean > limit && Environment.GetEnvironmentVariable("MH_BISECT") == "1")
                {
                    // 找出差異來源：原檔參數表裡和 GH 不同的參數依群組各自改回原值，看哪一組讓畫面接近原檔
                    var orig = OfficialKernelRenderer.DecodeParameters(doc.Text);
                    var diffs = table.Differences(orig).Where(d => d.Other is not null && !(d.Section == "main_parameters" && d.Key is "camera" or "target" or "camera_rotation" or "camera_top" or "camera_distance_to_target" or "image_width" or "image_height")).ToList();
                    string Group((string Section, string Key, string? Mine, string? Other) d)
                    {
                        if (d.Section != "main_parameters") return d.Section;
                        var m = System.Text.RegularExpressions.Regex.Match(d.Key, @"^(primitive_[a-z]+_\d+|[a-z]+\d+|[a-z]+)");
                        return m.Value;
                    }
                    double Try(IEnumerable<(string Section, string Key, string? Mine, string? Other)> set, string label)
                    {
                        var t = table; foreach (var d in set) t = t.SetOrAdd(d.Section, d.Key, d.Other!);
                        try { using var sc = OfficialKernelRenderer.Prepare(t, width, height, mapped.ForCapture()); return Diff(a, Render(sc, "bisect-" + label)).Mean; }
                        catch (Exception e) { log.Add($"  （{label} 無法出圖：{e.Message.Split((char)10)[0]}）"); return double.NaN; }
                    }
                    log.Add($"差異參數 {diffs.Count} 個；全部改回原值的平均差 {Try(diffs, "all"):0.00}");
                    foreach (var g in diffs.GroupBy(Group))
                    {
                        double v = Try(g, g.Key);
                        if (v < full.Mean * 0.7) log.Add($"  改回「{g.Key}」群組（{g.Count()} 個）→ 平均差 {v:0.00}：" + string.Join("；", g.Take(12).Select(d => $"{d.Key}: {d.Mine ?? "（無）"} → 原 {d.Other}")));
                    }
                }
                if (noise.Bright < 1) Fail("原檔出圖全黑");
                if (!(full.Mean <= limit)) Fail($"GH 相機出圖與原檔差異過大（{full.Mean:0.00}，容許 {limit:0.00}）");
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { Fail(e.GetType().Name + "：" + e.Message.Split('\n')[0]); }
            if (!ok) failures++;
            log.Add(ok ? "結果：通過" : "結果：失敗");
            File.WriteAllLines(Path.Combine(folder, stem + ".log.txt"), log, new UTF8Encoding(true));
            foreach (var l in log) Console.WriteLine(l);
            Console.WriteLine();
            summary.Add($"| {stem} | {objs} | {open} | {msgs} | {engine} | {diff} | {(ok ? "通過" : "失敗")} |");
        }
        File.WriteAllLines(Path.Combine(folder, "summary.md"), summary, new UTF8Encoding(true));
        Console.WriteLine(string.Join("\n", summary));
        return failures == 0 ? 0 : 1;
    }
}
