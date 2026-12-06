// SPDX-License-Identifier: GPL-3.0-or-later
// Applies docs/GH_COMPONENT_CHANGES.md to a user's GH file offline (headless RhinoCore in this process; the user's Rhino is
// never started or driven).
//
//   GhFileUpgrade --inspect <file.gh>
//   GhFileUpgrade --apply <file.gh> --out <new.gh>      (writes a new file; the caller replaces the original after checks)
//
// Safety: every object recorded in the archive must load (Grasshopper's own component libraries + Mandelhopper are loaded;
// a file that uses anything else is refused, so nothing can be dropped on save). Existing objects keep their positions and
// wires; only additions are made.
using System.Drawing;
using System.Reflection;
using System.Text;
using GH_IO.Serialization;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Grasshopper;

static class GhFileUpgrade
{
    const string RhinoSystem = "C:/Program Files/Rhino 8/System";
    const string GhFolder = "C:/Program Files/Rhino 8/Plug-ins/Grasshopper";

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Environment.SetEnvironmentVariable("PATH", RhinoSystem + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        AppDomain.CurrentDomain.AssemblyResolve += (_, a) =>
        {
            string name = new AssemblyName(a.Name).Name!;
            if (name is "Mandelhopper.Grasshopper" or "Mandelhopper.Orbit.Grasshopper")
            {
                string gha = Path.Combine(PluginFolder(), name + ".gha");
                if (File.Exists(gha)) return Assembly.LoadFrom(gha);
            }
            foreach (var d in new[] { RhinoSystem + "/netcore", RhinoSystem, GhFolder })
            {
                var p = Path.Combine(d, name + ".dll");
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        return Run(args);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int Run(string[] args)
    {
        string Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : ""; }
        if (Opt("--strings") is { Length: > 0 } stringsFile) return ArchiveStrings.Dump(stringsFile, Opt("--out"));
        if (Opt("--set-strings") is { Length: > 0 } setFile) return ArchiveStrings.Apply(setFile, Opt("--map"), Opt("--out"));
        if (Opt("--refresh-catalog") is { Length: > 0 } catalogIn) return RefreshCatalog(catalogIn, Opt("--out"));
        using var host = new Rhino.Runtime.InProcess.RhinoCore(new[] { "/nosplash", "/notemplate" }, Rhino.Runtime.InProcess.WindowStyle.NoWindow);
        if (Opt("--3dm-strings") is { Length: > 0 } dmFile) return Rhino3dmStrings.Dump(dmFile);
        if (Opt("--3dm-clean") is { Length: > 0 } dmClean) return Rhino3dmStrings.Clean(dmClean, Opt("--out"));
        if (Opt("--3dm-minimal") is { Length: > 0 } dmMin) return Rhino3dmStrings.Minimal(dmMin, Opt("--out"));
        GH_Document.EnableSolutions = false;
        var server = new GH_ComponentServer();
        typeof(Instances).GetField("m_comServer", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, server);
        var parse = server.GetType().GetMethod("ParseGHA", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(Assembly), typeof(string), typeof(GH_LoadingMechanism) }, null)!;
        var libraries = Directory.GetFiles(Path.Combine(GhFolder, "Components"), "*.gha").Select(p => p).Append(Path.Combine(GhFolder, "GH_Util.dll")).ToList();
        foreach (var lib in libraries)
            try { var ass = Assembly.LoadFrom(lib); parse.Invoke(server, new object[] { ass, ass.Location, GH_LoadingMechanism.Direct }); }
            catch (Exception e) { Console.WriteLine($"（略過元件庫 {Path.GetFileName(lib)}：{e.GetBaseException().Message.Split('\n')[0]}）"); }
        foreach (var ass in new[] { typeof(GH_Cluster).Assembly, typeof(RayMarchPreview).Assembly, typeof(Mandelhopper.Orbit.Grasshopper.RibbonCategories).Assembly })
            parse.Invoke(server, new object[] { ass, ass.Location, GH_LoadingMechanism.Direct });

        if (Opt("--compare") is { Length: > 0 } before && Opt("--with") is { Length: > 0 } after) return Compare(before, after);
        if (Opt("--make-capture-test-gh") is { Length: > 0 } testGh) return CaptureTestGh.Run(testGh, Opt("--folder"));
        if (Opt("--capture-tests") is { Length: > 0 } captureFolder) return CaptureTests.Run(captureFolder);
        if (Opt("--list-formulas") is { Length: > 0 } formulaList) return Relayout.ListFormulas(formulaList);
        if (Opt("--relayout-prepare") is { Length: > 0 } prepFile)
        {
            string target = Opt("--out");
            if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
            string vendor = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../vendor/mandelbulber2/mandelbulber2"));
            var (pdoc, prec) = Load(prepFile);
            if (prec != pdoc.ObjectCount) { Console.WriteLine("有物件沒有載入，不做任何修改。"); return 1; }
            var log = Relayout.Prepare(pdoc, vendor, 20261203);
            foreach (var l in log) Console.WriteLine(l);
            Relayout.Save(pdoc, target);
            var (rAgain, arec) = Load(target);
            Console.WriteLine($"新檔：記錄 {arec}、載入 {rAgain.ObjectCount}");
            File.WriteAllLines(Path.ChangeExtension(target, ".prepare.txt"), log);
            return arec == rAgain.ObjectCount ? 0 : 1;
        }
        if (Opt("--relayout-apply") is { Length: > 0 } applyFile)
        {
            string target = Opt("--out");
            if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
            var (adoc, arec0) = Load(applyFile);
            var rBefore = Relayout.Check(adoc);
            var log = Relayout.Apply(adoc, Opt("--plan"));
            Relayout.Save(adoc, target);
            var (rAgain, arec) = Load(target);
            var rAfter = Relayout.Check(rAgain);
            foreach (var l in log) Console.WriteLine(l);
            Console.WriteLine($"物件：{arec0} → {rAgain.ObjectCount}（記錄 {arec}）；接線 {rBefore.Wires} → {rAfter.Wires}；重疊 {rBefore.Overlaps} → {rAfter.Overlaps}");
            foreach (var s in rAfter.Samples) Console.WriteLine("重疊：" + s);
            return arec == rAgain.ObjectCount && rBefore.Wires == rAfter.Wires ? 0 : 1;
        }
        if (args.Contains("--moving-display-check"))
        {
            // beta.32：Preview Settings 的 Moving Display（預設 0、可設 1、存檔重開保留、舊檔補上輸入且行為不變）
            int fails = 0; void Ok(bool c, string what) { Console.WriteLine((c ? "通過 " : "失敗 ") + what); if (!c) fails++; }
            global::Mandelhopper.Core.PreviewControls Solve(GH_Document d) { GH_Document.EnableSolutions = true; d.Enabled = true; d.NewSolution(true, GH_SolutionMode.Silent); GH_Document.EnableSolutions = false; var c = d.Objects.OfType<PreviewSettings>().Single(); return c.Params.Output[0].VolatileData.AllData(true).OfType<PreviewControlsGoo>().Single().Value; }
            GH_Document Roundtrip(GH_Document d) { var a = new GH_Archive(); a.AppendObject(d, "Definition"); var b = new GH_Archive(); b.Deserialize_Binary(a.Serialize_Binary()); var r = new GH_Document(); b.ExtractObject(r, "Definition"); return r; }
            var mdoc = new GH_Document(); var ps = new PreviewSettings(); ps.CreateAttributes(); mdoc.AddObject(ps, false);
            int md = ps.Params.Input.FindIndex(x => x.Name == "Moving Display");
            Ok(md == ps.Params.Input.Count - 1 && ps.Params.Input[md].NickName == "MD" && ps.Params.Input[md].Optional, "新元件有 Moving Display（MD，選用，最後一個輸入）");
            var v0 = Solve(mdoc); Ok(v0.MovingDisplay == 0 && v0 == new global::Mandelhopper.Core.PreviewControls() with { MovingDisplay = 0 }, "預設 0（Point Cloud），其他設定與預設 PreviewControls 相同");
            ((global::Grasshopper.Kernel.Parameters.Param_Integer)ps.Params.Input[md]).PersistentData.Clear(); ((global::Grasshopper.Kernel.Parameters.Param_Integer)ps.Params.Input[md]).SetPersistentData(1); ps.ExpireSolution(false);
            Ok(Solve(mdoc).MovingDisplay == 1, "設成 1 → Image");
            var re = Roundtrip(mdoc); Ok(Solve(re).MovingDisplay == 1, "存檔重開後仍是 1");
            var goo = new PreviewControlsGoo(new global::Mandelhopper.Core.PreviewControls() with { MovingDisplay = 1 }); var ch = new GH_IO.Serialization.GH_LooseChunk("x"); goo.Write(ch); var g2 = new PreviewControlsGoo(); var ch2 = new GH_IO.Serialization.GH_LooseChunk("x"); ch2.Deserialize_Binary(ch.Serialize_Binary()); g2.Read(ch2); Ok(g2.Value.MovingDisplay == 1, "PreviewControlsGoo 序列化保留 Moving Display");
            // 舊檔：移除 MD 輸入後存檔再開，Read() 應補上，值為 0
            var old = new GH_Document(); var ops = new PreviewSettings(); ops.CreateAttributes(); old.AddObject(ops, false); ops.Params.UnregisterInputParameter(ops.Params.Input[ops.Params.Input.FindIndex(x => x.Name == "Moving Display")]); ops.Params.OnParametersChanged();
            var oldBack = Roundtrip(old); var ops2 = oldBack.Objects.OfType<PreviewSettings>().Single();
            Ok(ops2.Params.Input.Exists(x => x.Name == "Moving Display"), "舊檔重開後補上 Moving Display 輸入");
            Ok(Solve(oldBack).MovingDisplay == 0, "舊檔行為不變（0 = Point Cloud）");
            bool bad = false; try { (new global::Mandelhopper.Core.PreviewControls() with { MovingDisplay = 2 }).Validate(); } catch (ArgumentException) { bad = true; } Ok(bad, "Moving Display = 2 會報錯");
            Console.WriteLine(fails == 0 ? "全部通過" : $"失敗 {fails} 項"); return fails;
        }
        if (Opt("--preview-wiring") is { Length: > 0 } pwFile)
        {
            // 唯讀：列出每個 Preview／Preview Settings 元件的輸入（來源數或固定值），不修改檔案
            var (pdoc, prec) = Load(pwFile);
            Console.WriteLine($"記錄 {prec}、載入 {pdoc.ObjectCount}");
            foreach (var c in pdoc.Objects.OfType<GH_Component>().Where(c => c.GetType().Name.Contains("Preview") && !c.GetType().Name.Contains("Progress")))
            {
                Console.WriteLine($"== {c.GetType().Name}「{c.NickName}」{c.InstanceGuid} 位置 {c.Attributes.Pivot} 鎖定={c.Locked} 隱藏={c.Hidden}");
                foreach (var ip in c.Params.Input)
                {
                    string src = ip.SourceCount > 0 ? "← " + string.Join(", ", ip.Sources.Select(x => { var o = x.Attributes.GetTopLevel.DocObject; return $"{o.GetType().Name}「{o.NickName}」.{x.NickName}" + (o is global::Grasshopper.Kernel.Special.GH_BooleanToggle bt ? $"=[{bt.Value}]" : o is global::Grasshopper.Kernel.Special.GH_ValueList vl ? $"=[{vl.SelectedItems.FirstOrDefault()?.Name}]" : ""); })) : "";
                    string val = "";
                    try { var pd = ip.GetType().GetProperty("PersistentData")?.GetValue(ip) as global::Grasshopper.Kernel.Data.IGH_Structure; if (pd is not null && pd.DataCount > 0) val = "固定值 " + string.Join(" ", pd.AllData(true).Select(g => g?.ToString())); } catch { }
                    if (src.Length > 0 || val.Length > 0 || ip.Name.Contains("Depth") || ip.Name.Contains("Setting")) Console.WriteLine($"   {ip.Name}（{ip.NickName}） {src} {val}");
                }
                foreach (var op in c.Params.Output) foreach (var r in op.Recipients) { var o = r.Attributes.GetTopLevel.DocObject; Console.WriteLine($"   輸出 {op.NickName} → {o.GetType().Name}「{o.NickName}」.{r.NickName}"); }
            }
            return 0;
        }
        if (Opt("--dump-layout") is { Length: > 0 } layoutFile) { var (ldoc, lrec) = Load(layoutFile); Console.WriteLine($"記錄 {lrec}、載入 {ldoc.ObjectCount}"); return Relayout.Dump(ldoc, Opt("--out")); }
        if (Opt("--enable-preview") is { Length: > 0 } epFile) return FractGhSample.EnablePreview(epFile, Opt("--out"));
        if (Opt("--fract-gh-write") is { Length: > 0 } writeFolder) return FractGhSample.WriteOnly(writeFolder, Opt("--names").Split('|', StringSplitOptions.RemoveEmptyEntries));
        if (Opt("--fract-gh-scan") is { Length: > 0 } scanFolder) return FractGhSample.Scan(scanFolder);
        if (Opt("--fract-gh-sample") is { Length: > 0 } sampleFolder) { var size = Opt("--size").Split('x'); return size.Length == 2 ? FractGhSample.Sample(sampleFolder, Opt("--names").Split('|', StringSplitOptions.RemoveEmptyEntries), int.Parse(size[0]), int.Parse(size[1])) : FractGhSample.Sample(sampleFolder, Opt("--names").Split('|', StringSplitOptions.RemoveEmptyEntries)); }
        if (Opt("--far-experiment") is { Length: > 0 } farFolder) return CaptureTests.FarExperiment(farFolder);
        if (Opt("--icon-check") is { Length: > 0 } iconClusters)
        {
            // 每個可見的 Mandelhopper 元件與 02 Cluster 都有 icon，且 24px 像素互不相同
            var hashes = new Dictionary<string, string>(); int missing = 0, total = 0, dup = 0;
            void Check(string label, System.Drawing.Bitmap? bmp)
            {
                total++;
                if (bmp is null) { missing++; Console.WriteLine("沒有 icon：" + label); return; }
                using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                string h = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(ms.ToArray()));
                if (hashes.TryGetValue(h, out var other)) { dup++; Console.WriteLine($"相同 icon：{label}＝{other}"); } else hashes[h] = label;
            }
            foreach (var proxy in server.ObjectProxies.Where(p => p.Desc.Category.StartsWith("Mandelhopper", StringComparison.Ordinal) && (args.Contains("--include-hidden") || p.Exposure != GH_Exposure.hidden)))
            {
                var obj = proxy.CreateInstance();
                Check((proxy.Exposure == GH_Exposure.hidden ? "［隱藏］" : "") + proxy.Desc.Category + "/" + proxy.Desc.SubCategory + "|" + proxy.Desc.Name + "（" + proxy.Type?.Name + "）", obj.Icon_24x24);
            }
            foreach (var uoFile in Directory.GetFiles(iconClusters, "*.ghuser"))
            {
                var uo = new GH_UserObject(uoFile); uo.ReadFromFile();
                Check("02 Clusters|" + uo.Description.Name, uo.Icon);
            }
            Console.WriteLine($"可見元件與 Cluster {total} 個：沒有 icon {missing}、重複 {dup}");
            return missing == 0 && dup == 0 ? 0 : 1;
        }
        if (Opt("--inventory") is { Length: > 0 } inventoryOut) return Inventory(server, inventoryOut, Opt("--userobjects"));
        if (Opt("--clusters") is { Length: > 0 } clusterFile) return Clusters(clusterFile);
        if (args.Contains("--auto-check")) return AutoCheck.Run(Opt("--dump") is { Length: > 0 } d ? d : null);
        if (Opt("--cluster-inner") is { Length: > 0 } innerDir)
        {
            // 模擬雙擊打開 Cluster：直接求解內部文件（掛鉤沒有外部資料），列出內部元件的錯誤與每個公式元件的接線
            foreach (var path in Directory.GetFiles(innerDir, "*.ghuser").OrderBy(p => p))
            {
                var uo = new GH_UserObject(path); uo.ReadFromFile();
                var cl = (GH_Cluster)uo.InstantiateObject();
                if (args.Contains("--roundtrip"))
                {
                    // 放進文件 → 存檔 → 讀回（像 Rhino 中放置、存檔、重開）
                    var holder = new GH_Document(); cl.CreateAttributes(); holder.AddObject(cl, false);
                    var arch = new GH_Archive(); arch.AppendObject(holder, "Definition");
                    var back = new GH_Archive(); back.Deserialize_Binary(arch.Serialize_Binary());
                    var reopened = new GH_Document(); back.ExtractObject(reopened, "Definition");
                    cl = reopened.Objects.OfType<GH_Cluster>().Single();
                }
                var inner = cl.Document("")!;
                // GH 正常的整份文件求解（Cluster 內部沒有 Preview／Capture）
                GH_Document.EnableSolutions = true; inner.Enabled = true; inner.NewSolution(true, GH_SolutionMode.Silent); GH_Document.EnableSolutions = false;
                var problems = inner.Objects.OfType<GH_Component>().SelectMany(c => c.RuntimeMessages(GH_RuntimeMessageLevel.Error).Concat(c.RuntimeMessages(GH_RuntimeMessageLevel.Warning)).Select(m => $"{c.NickName}：{m}")).ToArray();
                Console.WriteLine($"== {Path.GetFileNameWithoutExtension(path)}：錯誤／警告 {problems.Length}");
                foreach (var p in problems.Take(6)) Console.WriteLine("   " + p);
                foreach (var sel in inner.Objects.OfType<Mandelhopper.Orbit.Grasshopper.InputDefaultComponent>().Take(2))
                    Console.WriteLine($"   InputDefault {sel.NickName}：外部 {sel.Params.Input[0].VolatileData.DataCount} 筆、預設 {sel.Params.Input[1].VolatileData.DataCount} 筆（來源 {string.Join(",", sel.Params.Input[1].Sources.Select(x => x.GetType().Name + ":" + x.VolatileData.DataCount))}）→ 輸出 {sel.Params.Output[0].VolatileData.DataCount} 筆；訊息 {string.Join("；", sel.RuntimeMessages(GH_RuntimeMessageLevel.Warning).Concat(sel.RuntimeMessages(GH_RuntimeMessageLevel.Error)))}；Locked={sel.Locked}");
                foreach (var f in inner.Objects.OfType<Mandelhopper.Grasshopper.OfficialFormulaComponent>())
                {
                    int programs = f.Params.Output[1].VolatileData.DataCount;
                    var empty = f.Params.Input.Where(q => q.VolatileData.DataCount == 0).Select(q => q.Name + "(" + q.GetType().Name + (q.SourceCount > 0 ? "，有接線" : "") + ")").ToArray();
                    foreach (var q in f.Params.Input.Where(q => q.SourceCount > 0).Take(1))
                    {
                        var src = q.Sources[0];
                        bool inDoc = inner.FindObject(src.InstanceGuid, true) is not null;
                        Console.WriteLine($"   {f.NickName}.{q.Name}：來源 {src.GetType().Name} {src.InstanceGuid.ToString()[..8]}，在文件中 {inDoc}，來源資料 {src.VolatileData.DataCount} 筆；參數在 Params 中 {f.Params.Input.Contains(q)}；Attributes.Parent 是本元件 {ReferenceEquals(q.Attributes?.GetTopLevel.DocObject, f)}");
                    }
                    Console.WriteLine($"   {f.NickName}：Program 輸出 {programs} 筆" + (empty.Length > 0 ? "；沒有資料的輸入：" + string.Join("、", empty) : ""));
                }
                foreach (var f in inner.Objects.OfType<Mandelhopper.Grasshopper.OfficialFormulaComponent>())
                    foreach (var inp in f.Params.Input.Where(q => q.SourceCount > 0))
                        Console.WriteLine($"   {f.NickName}.{inp.Name}（{inp.GetType().Name}）← {string.Join("+", inp.Sources.Select(s => s.Attributes.GetTopLevel.DocObject.NickName))}");
            }
            return 0;
        }
        if (Opt("--inspect-preset") is { Length: > 0 } presetFile)
        {
            // 唯讀：各 Capture Preset 的材質漸層圖層（原版一個材質只有一組碎形著色）
            var (pdoc, _) = Load(presetFile);
            foreach (var c in pdoc.Objects.OfType<CapturePresetSettings>())
            {
                FormulaMigration.SolveUpstream(c);
                foreach (var g in c.Params.Output[0].VolatileData.AllData(true).OfType<CapturePresetGoo>())
                {
                    var m = g.Value.Material; var p = c.Attributes.Pivot;
                    Console.WriteLine($"== Capture Preset @({p.X:0},{p.Y:0})；下游 {string.Join("、", c.Params.Output[0].Recipients.Select(r => r.Attributes.GetTopLevel.DocObject.Name))}");
                    var pr = g.Value; var mr = pr.March ?? new Mandelhopper.Core.RenderControls();
                    Console.WriteLine($"   MatchDisplayMode={pr.MatchDisplayMode} Distance={mr.Distance} Normal={mr.NormalMethod} Poly={mr.PolynomialDistanceMethod} OverrideMask={mr.OverrideMask}");
                    if (m is null) { Console.WriteLine("   沒有材質"); continue; }
                    foreach (var l in m.EffectiveGradientLayers.Where(l => l.Enabled))
                        Console.WriteLine($"   {l.Type} gradient: positions [{string.Join(", ", l.EffectiveGradient.Positions)}] colors [{string.Join(", ", l.EffectiveGradient.Colors)}]");
                    foreach (var l in m.EffectiveGradientLayers)
                        Console.WriteLine($"   {l.Type}: Enabled={l.Enabled} Channel={l.ChannelEnabled?.ToString() ?? "-"} Speed={l.Speed} Offset={l.PaletteOffset} Source={System.Text.Json.JsonSerializer.Serialize(l.EffectiveSource)} Extra={System.Text.Json.JsonSerializer.Serialize(l.EffectiveExtra).Length}");
                }
            }
            // Ray March Preview（Engine=Auto）能否用原版 kernel：與 Preview 相同的合成函式
            foreach (var pv in pdoc.Objects.OfType<RayMarchPreview>())
            {
                Mandelhopper.Core.FieldGraph? field = null; Mandelhopper.Core.CapturePreset? preset = null;
                foreach (var src in pv.Params.Input.SelectMany(x => x.Sources))
                {
                    FormulaMigration.SolveUpstream(src.Attributes.GetTopLevel.DocObject);
                    foreach (var goo in src.VolatileData.AllData(true))
                    {
                        if (goo is FieldGoo fg) field ??= fg.Value;
                        if (goo is CapturePresetGoo cg) preset ??= cg.Value;
                    }
                }
                var pp = pv.Attributes.Pivot;
                if (field is null) { Console.WriteLine($"== {pv.Name} @({pp.X:0},{pp.Y:0})：沒有 Field"); continue; }
                // 逐項切換：與 Preview（Engine=Auto）相同的前處理（離線沒有視窗，自動距離暫用 100），再試關閉會改變場景意義的設定
                void Try(string label, Mandelhopper.Core.CapturePreset? candidate)
                {
                    var t = Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(field, candidate, out string? why);
                    Console.WriteLine($"   [{label}] " + (t is null ? "無法表達：\n        " + why?.Replace("；", "\n        ") :"可用原版 kernel（參數表 " + t.Count + " 項）"));
                }
                Console.WriteLine($"== {pv.Name} @({pp.X:0},{pp.Y:0})");
                Try("原樣", preset);
                if (preset is null) continue;
                var prepared = Mandelhopper.Core.OfficialKernelPreset.Prepare(field, preset, 100, out var notes);
                Console.WriteLine("   前處理換掉：" + (notes.Count == 0 ? "（無）" : string.Join("、", notes)));
                Try("Engine=Auto 前處理後", prepared);
                var l = prepared.Lighting ?? new Mandelhopper.Core.LightingControls();
                Console.WriteLine($"   主光源：ShadowDistance={l.ShadowDistance} GI={l.GlobalIllumination?.Enabled}");
                Try("再關閉 Mandelhopper GI", prepared with { Lighting = l with { GlobalIllumination = (l.GlobalIllumination ?? new()) with { Enabled = false } } });
                Try("再把陰影距離設 0", prepared with { Lighting = l with { ShadowDistance = 0 } });
                Try("兩者都做", prepared with { Lighting = l with { ShadowDistance = 0, GlobalIllumination = (l.GlobalIllumination ?? new()) with { Enabled = false } } });
                if (args.Contains("--sweep"))
                {
                    var baseline = prepared with { Lighting = l with { ShadowDistance = 0 } };
                    var lines = new List<string> { "setting	result	reasons" };
                    int ok = 0, blocked = 0, invalid = 0;
                    foreach (var (path, variant) in PresetSweep.Variants(baseline))
                    {
                        string result, reasons = "";
                        try
                        {
                            Mandelhopper.Core.CapturePresetLibrary.Validate(variant);
                            var v = Mandelhopper.Core.OfficialKernelPreset.Prepare(field, variant, 100, out _);
                            var t = Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(field, v, out string? why);
                            if (t is null) { result = "擋下"; reasons = why ?? ""; blocked++; } else { result = "可用"; ok++; }
                        }
                        catch (Exception e) { result = "不合法組合"; reasons = e.GetBaseException().Message; invalid++; }
                        lines.Add($"{path}	{result}	{reasons}");
                    }
                    File.WriteAllLines(Opt("--sweep"), lines);
                    Console.WriteLine($"   逐項反轉 {ok + blocked + invalid} 個布林設定：可用 {ok}、擋下 {blocked}、不合法組合 {invalid}（{Opt("--sweep")}）");
                }
            }
            return 0;
        }
        if (Opt("--formula-clusters") is { Length: > 0 } clusterDir)
        {
            // 02 Clusters：以原版公式元件重建的多公式組合（FormulaHybridClusters），輸出 .ghuser 到新資料夾
            string vendor = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../vendor/mandelbulber2/mandelbulber2"));
            if (!Directory.Exists(vendor)) { Console.WriteLine("找不到原版原始碼：" + vendor); return 2; }
            int good = 0, total = 0;
            using var check = new GH_Document { Enabled = false };
            foreach (var path in Mandelhopper.Grasshopper.FormulaHybridClusters.Export(clusterDir, vendor))
            {
                total++;
                var uo = new GH_UserObject(path); uo.ReadFromFile();
                var cluster = (GH_Cluster)uo.InstantiateObject(); cluster.CreateAttributes(); check.AddObject(cluster, false);
                cluster.ClearData(); cluster.ExpireSolution(false); cluster.CollectData(); cluster.ComputeData();
                var field = cluster.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
                var inner = cluster.Document("");
                int formulas = inner?.Objects.OfType<OfficialFormulaComponent>().Count() ?? 0;
                bool ok = field?.OfficialPatch is { Expressible: true };
                // 與匯出器版本（舊做法）比較：原版參數表必須完全一致
                var definition = Mandelhopper.Grasshopper.FormulaHybridClusters.Definitions.Single(d => d.Name == Path.GetFileNameWithoutExtension(path));
                var reference = Mandelhopper.Grasshopper.FormulaHybridClusters.MakeReference(definition, vendor); reference.CreateAttributes(); check.AddObject(reference, false);
                reference.ClearData(); reference.ExpireSolution(false); reference.CollectData(); reference.ComputeData();
                var refField = reference.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
                var defaults = Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.DefaultParameters();
                string sameTable = "無法比較";
                if (ok && refField?.OfficialPatch is { Expressible: true } rp)
                {
                    var diff = field!.OfficialPatch!.ApplyTo(defaults).Differences(rp.ApplyTo(defaults)).Select(x => $"{x.Section}/{x.Key}：{x.Mine}≠{x.Other}").ToArray();
                    sameTable = diff.Length == 0 ? "與匯出器版本的原版參數表完全一致" : "與匯出器版本不同：" + string.Join("、", diff.Take(6));
                    if (diff.Length > 0) ok = false;
                }
                int refCount = reference.Document("")?.ObjectCount ?? 0, newCount = inner?.ObjectCount ?? 0;
                // 排版檢查：物件（不含群組）外框互相重疊的數量與整體尺寸
                var boxes = inner!.Objects.Where(o => o is not GH_Group).Select(o => { o.Attributes.ExpireLayout(); o.Attributes.PerformLayout(); return (o.Name, Box: o.Attributes.Bounds); }).ToArray();
                int overlaps = 0; var overlapNames = new List<string>();
                for (int a = 0; a < boxes.Length; a++) for (int b2 = a + 1; b2 < boxes.Length; b2++)
                        if (System.Drawing.RectangleF.Intersect(boxes[a].Box, boxes[b2].Box) is { Width: > 2, Height: > 2 }) { overlaps++; if (overlapNames.Count < 4) overlapNames.Add(boxes[a].Name + "／" + boxes[b2].Name); }
                var all = boxes.Select(x => x.Box).Aggregate(System.Drawing.RectangleF.Union);
                Console.WriteLine($"   排版：{all.Width:0}×{all.Height:0}；重疊 {overlaps} 處{(overlaps > 0 ? "（" + string.Join("、", overlapNames) + "）" : "")}；群組 {inner.Objects.OfType<GH_Group>().Count()} 個");
                Console.WriteLine($"   {sameTable}；物件 {newCount} 個（匯出器版本 {refCount} 個）；露出輸入 {cluster.Params.Input.Count} 個：{string.Join("、", cluster.Params.Input.Select(p => p.Name))}");
                if (args.Contains("--list-contents") && inner is not null)
                    Console.WriteLine("   內容：" + string.Join("、", inner.Objects.GroupBy(o => o.GetType().Name).OrderByDescending(g => g.Count()).Select(g => g.Key + "×" + g.Count())));
                if (ok) good++;
                Console.WriteLine($"{(ok ? "通過" : "失敗")}：{Path.GetFileNameWithoutExtension(path)}（公式元件 {formulas} 個；" + (field is null ? "沒有 Field" : ok ? "Field 帶原版補丁" : "補丁：" + (field.OfficialPatch is null ? "無" : string.Join("；", field.OfficialPatch.Unexpressible))) + "）"
                    + string.Concat(cluster.RuntimeMessages(GH_RuntimeMessageLevel.Error).Select(m => " 錯誤：" + m)));
            }
            Console.WriteLine($"02 Clusters：{good}/{total} 通過");
            return good == total ? 0 : 1;
        }
        if (Opt("--removed-inputs") is { Length: > 0 } removedFile) return RemovedInputs.Run(removedFile);
        if (Opt("--probe-fields") is { Length: > 0 } probeFile) { var (pdoc, _) = Load(probeFile); return FieldProbe.Run(pdoc); }
        if (Opt("--wire-sync-target") is { Length: > 0 } syncFile)
        {
            // beta.26：Viewport Sync 的 Target 接上 Orbit Cameras 的 Center 來源（同一個點），Rhino 旋轉以它為中心。
            // 只處理 Cameras 來自 Capture Camera Source、且 Source 的 Existing 接 Capture Orbit Cameras、Target 尚未接線的 Viewport Sync。
            string target = Opt("--out");
            if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
            var (sdoc, srec) = Load(syncFile);
            if (sdoc.ObjectCount != srec) { Console.WriteLine($"載入 {sdoc.ObjectCount} 個，記錄 {srec} 個：有物件沒有載入，不寫檔。"); return 1; }
            int Wires(GH_Document d) => d.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Input).Concat(d.Objects.OfType<IGH_Param>()).Sum(p => p.SourceCount);
            int wiresBefore = Wires(sdoc), wired = 0;
            foreach (var sync in sdoc.Objects.OfType<GH_Component>().Where(c => c.Name == "Capture Viewport Sync").ToList())
            {
                var tgt = sync.Params.Input.FirstOrDefault(p => p.Name == "Target");
                if (tgt is null) { Console.WriteLine("Viewport Sync 沒有 Target 輸入（外掛版本太舊），不寫檔。"); return 1; }
                if (tgt.SourceCount > 0) { Console.WriteLine($"略過 {sync.InstanceGuid}：Target 已接線"); continue; }
                var source = sync.Params.Input[0].Sources.Select(s => s.Attributes.GetTopLevel.DocObject).OfType<GH_Component>().FirstOrDefault(c => c.Name == "Capture Camera Source");
                if (source is null) { Console.WriteLine($"略過 {sync.InstanceGuid}：相機來源不是 Camera Source"); continue; }
                var orbit = source.Params.Input.First(p => p.Name == "Existing").Sources.Select(s => s.Attributes.GetTopLevel.DocObject).OfType<GH_Component>().FirstOrDefault(c => c.Name == "Capture Orbit Cameras");
                if (orbit is null) { Console.WriteLine($"略過 {sync.InstanceGuid}：Camera Source 的 Existing 沒有接 Orbit Cameras"); continue; }
                var center = orbit.Params.Input.First(p => p.Name == "Center");
                if (center.SourceCount == 0) { Console.WriteLine($"略過 {sync.InstanceGuid}：Orbit Cameras 的 Center 沒有接線"); continue; }
                foreach (var s in center.Sources) { tgt.AddSource(s); wired++; Console.WriteLine($"接線：{s.Attributes.GetTopLevel.DocObject.Name}.{s.Name} → Viewport Sync {sync.InstanceGuid}.Target"); }
            }
            if (wired == 0) { Console.WriteLine("沒有需要接線的 Viewport Sync，不寫檔。"); return 1; }
            var sarchive = new GH_Archive(); sarchive.AppendObject(sdoc, "Definition"); sarchive.WriteToFile(target, false, false);
            var (sagain, sagainRec) = Load(target);
            Console.WriteLine($"新檔：記錄 {sagainRec}、載入 {sagain.ObjectCount}（原本 {srec}）；接線 {wiresBefore} → {Wires(sagain)}（新增 {wired}）");
            return sagainRec == sagain.ObjectCount && sagain.ObjectCount == srec && Wires(sagain) == wiresBefore + wired ? 0 : 1;
        }
        if (Opt("--gpu-wiring") is { Length: > 0 } gpuWiringFile) return GpuLoadExample.Wiring(gpuWiringFile);
        if (Opt("--status-check") is { Length: > 0 } statusFile) return StatusCheck.Run(statusFile);
        if (Opt("--path-sources") is { Length: > 0 } pathSourcesFile) return PathNotesExample.Sources(pathSourcesFile);
        if (Opt("--path-notes") is { Length: > 0 } pathNotesFile) return PathNotesExample.Run(pathNotesFile, Opt("--out"));
        if (Opt("--gpu-load-example") is { Length: > 0 } gpuLoadFile) return GpuLoadExample.Run(gpuLoadFile, Opt("--out"));
        if (Opt("--t-hybrids") is { Length: > 0 } thFile) return TransformHybrids.Run(thFile, Opt("--out"), Opt("--render"));
        if (Opt("--wire-moving-display") is { Length: > 0 } mdFile)
        {
            // beta.32：Preview Settings 的 Moving Display（MD）接上 Value List（Point Cloud／Image，選 Point Cloud = 舊行為）。
            // 放在 MD 輸入左側、與 Depth Composition 的控制項同一個 Group；不移動任何既有物件。
            string target = Opt("--out");
            if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
            var (mdoc, mrec) = Load(mdFile);
            if (mdoc.ObjectCount != mrec) { Console.WriteLine($"載入 {mdoc.ObjectCount} 個，記錄 {mrec} 個：有物件沒有載入，不寫檔。"); return 1; }
            int Wires(GH_Document d) => d.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Input).Concat(d.Objects.OfType<IGH_Param>()).Sum(p => p.SourceCount);
            var pivotsBefore = mdoc.Objects.ToDictionary(o => o.InstanceGuid, o => o.Attributes.Pivot);
            int wiresBefore = Wires(mdoc), mdAdded = 0;
            foreach (var ps in mdoc.Objects.OfType<PreviewSettings>().ToList())
            {
                var md = ps.Params.Input.FirstOrDefault(p => p.Name == "Moving Display");
                if (md is null) { Console.WriteLine("Preview Settings 沒有 Moving Display 輸入（外掛版本太舊），不寫檔。"); return 1; }
                if (md.SourceCount > 0) { Console.WriteLine($"略過 {ps.InstanceGuid}：Moving Display 已接線"); continue; }
                var list = new global::Grasshopper.Kernel.Special.GH_ValueList { NickName = "Moving Display", Name = "Moving Display" };
                list.ListItems.Clear();
                list.ListItems.Add(new global::Grasshopper.Kernel.Special.GH_ValueListItem("Point Cloud", "0"));
                list.ListItems.Add(new global::Grasshopper.Kernel.Special.GH_ValueListItem("Image", "1"));
                list.SelectItem(0);
                list.CreateAttributes();
                // 位置：MD 輸入左側；與既有物件重疊就往左移
                var anchorPt = md.Attributes.Pivot; float w = 150, h = 22;
                System.Drawing.RectangleF Box(float x) => new(x, anchorPt.Y - h / 2, w, h);
                // 優先對齊 Depth Composition 控制項的左緣（同一欄），否則放在元件左側；只避開非 Group 的物件
                var dcIn = ps.Params.Input.FirstOrDefault(p => p.Name == "Depth Composition");
                var dcObj = dcIn?.Sources.Select(x => x.Attributes.GetTopLevel.DocObject).FirstOrDefault();
                float x0 = dcObj is not null ? dcObj.Attributes.Bounds.Left : ps.Attributes.Bounds.Left - w - 60;
                var others = mdoc.Objects.Where(o => o is not global::Grasshopper.Kernel.Special.GH_Group).Select(o => o.Attributes.Bounds).ToList();
                int tries = 0; while (others.Any(b => b.IntersectsWith(Box(x0))) && tries++ < 40) x0 -= 40;
                if (tries > 40) { Console.WriteLine("找不到不重疊的位置，不寫檔。"); return 1; }
                list.Attributes.Pivot = new System.Drawing.PointF(x0, anchorPt.Y - h / 2);
                mdoc.AddObject(list, false);
                list.Attributes.ExpireLayout(); list.Attributes.PerformLayout();
                md.AddSource(list); mdAdded++;
                // 與 Depth Composition 的控制項同一個 Group
                var dc = ps.Params.Input.FirstOrDefault(p => p.Name == "Depth Composition");
                var dcSource = dc?.Sources.Select(x => x.Attributes.GetTopLevel.DocObject).FirstOrDefault();
                foreach (var g in mdoc.Objects.OfType<global::Grasshopper.Kernel.Special.GH_Group>().Where(g => dcSource is not null && g.ObjectIDs.Contains(dcSource.InstanceGuid)))
                { g.AddObject(list.InstanceGuid); Console.WriteLine($"加入 Group「{g.NickName}」"); }
                Console.WriteLine($"新增 Value List「Moving Display」（Point Cloud）於 {list.Attributes.Pivot}，接到 Preview Settings {ps.InstanceGuid}.MD；移動 {tries} 次避開重疊");
            }
            if (mdAdded == 0) { Console.WriteLine("沒有需要接線的 Preview Settings，不寫檔。"); return 1; }
            var marchive = new GH_Archive(); marchive.AppendObject(mdoc, "Definition"); marchive.WriteToFile(target, false, false);
            var (magain, magainRec) = Load(target);
            int moved = magain.Objects.Count(o => pivotsBefore.TryGetValue(o.InstanceGuid, out var pv) && pv != o.Attributes.Pivot);
            Console.WriteLine($"新檔：記錄 {magainRec}、載入 {magain.ObjectCount}（原本 {mrec}）；接線 {wiresBefore} → {Wires(magain)}；既有物件位置改變 {moved} 個");
            var check = magain.Objects.OfType<PreviewSettings>().All(p => p.Params.Input.First(i => i.Name == "Moving Display").SourceCount == 1);
            return magainRec == magain.ObjectCount && magain.ObjectCount == mrec + mdAdded && Wires(magain) == wiresBefore + mdAdded && moved == 0 && check ? 0 : 1;
        }
        if (Opt("--remove-legacy-gi") is { Length: > 0 } legacyGiFile)
        {
            string target = Opt("--out");
            if (target.Length == 0 || File.Exists(target)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
            var (ldoc, expected, llog) = LegacyGiRemoval.Run(legacyGiFile);
            foreach (var l in llog) Console.WriteLine(l);
            if (ldoc.ObjectCount != expected) { Console.WriteLine($"載入 {ldoc.ObjectCount} 個，預期 {expected} 個：還有其他物件沒有載入，不寫檔。"); return 1; }
            var larchive = new GH_Archive(); larchive.AppendObject(ldoc, "Definition"); larchive.WriteToFile(target, false, false);
            var (lagain, lrec) = Load(target);
            Console.WriteLine($"新檔：記錄 {lrec}、載入 {lagain.ObjectCount}");
            return lrec == lagain.ObjectCount ? 0 : 1;
        }
        string file = Opt("--inspect") is { Length: > 0 } i ? i : Opt("--apply");
        if (file.Length == 0) { Console.WriteLine("用法：--inspect <file.gh> 或 --apply <file.gh> --out <new.gh>"); return 2; }
        var (doc, recorded) = Load(file);
        Console.WriteLine($"檔案：{file}");
        Console.WriteLine($"封存檔記錄物件 {recorded} 個；實際載入 {doc.ObjectCount} 個");
        bool complete = recorded == doc.ObjectCount;
        if (!complete) Console.WriteLine("有物件沒有載入（使用了未載入的外掛）；為避免存檔遺失資料，不做任何修改。");
        Inspect(doc);
        if (args.Contains("--inspect")) return complete ? 0 : 1;
        if (!complete) return 1;
        string output = Opt("--out");
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var added = Apply(doc);
        foreach (var line in added) Console.WriteLine("新增：" + line);
        var archive = new GH_Archive();
        archive.AppendObject(doc, "Definition");
        archive.WriteToFile(output, false, false);
        var (again, againRecorded) = Load(output);
        Console.WriteLine($"重新讀取新檔：記錄 {againRecorded}，載入 {again.ObjectCount}（原本 {recorded} + 新增物件 {newObjects}）");
        Inspect(again);
        return againRecorded == again.ObjectCount && again.ObjectCount == recorded + newObjects ? 0 : 1;
    }

    public static (GH_Document Doc, int Recorded) LoadDocument(string path) => Load(path);

    static (GH_Document Doc, int Recorded) Load(string path)
    {
        var archive = new GH_Archive();
        if (!archive.ReadFromFile(path)) throw new InvalidDataException("無法讀取 GH 檔：" + path);
        int recorded = archive.GetRootNode.FindChunk("Definition")?.FindChunk("DefinitionObjects")?.GetInt32("ObjectCount") ?? -1;
        var doc = new GH_Document();
        if (!archive.ExtractObject(doc, "Definition")) throw new InvalidDataException("無法解析 GH 檔內容：" + path);
        return (doc, recorded);
    }

    /// <summary>Every object of the original keeps its position and its input wires; only the expected additions differ.</summary>
    /// <summary>重新驗證 Fract 目錄（ready、缺圖警告等以目前的 Core 計算），路徑寫回成相對於輸出檔所在資料夾。</summary>
    static int RefreshCatalog(string input, string output)
    {
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var snapshot = Mandelhopper.Core.FractCoverageCatalog.Read(Path.GetFullPath(input));
        string folder = Path.GetDirectoryName(Path.GetFullPath(output))!;
        string Rel(string p) => p.Length == 0 ? p : Path.GetRelativePath(folder, p).Replace('\\', '/');
        var portable = snapshot with { SharedDirectory = Rel(snapshot.SharedDirectory), Entries = snapshot.Entries.Select(e => e with { Path = Rel(e.Path) }).ToArray() };
        var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        File.WriteAllText(output, System.Text.Json.JsonSerializer.Serialize(portable, options), new UTF8Encoding(false));
        Console.WriteLine($"目錄 {portable.Entries.Length} 項：可用 {portable.Entries.Count(e => e.Ready)}、缺圖警告 {portable.Entries.Count(e => e.MissingImageWarnings.Length > 0)}、重新驗證 {snapshot.RevalidatedForCurrentCore}、Core {portable.CoreSha256} → {output}");
        return 0;
    }

    static int Compare(string before, string after)
    {
        var (a, _) = Load(before); var (b, _) = Load(after);
        int moved = 0, rewired = 0, missing = 0, extraWires = 0;
        var wires = new List<string>();
        foreach (var o in a.Objects)
        {
            var n = b.FindObject(o.InstanceGuid, false);
            if (n is null) { missing++; continue; }
            if (o.Attributes.Pivot != n.Attributes.Pivot) moved++;
            IEnumerable<IGH_Param> Inputs(IGH_DocumentObject x) => x is IGH_Component c ? c.Params.Input : x is IGH_Param p ? new[] { p } : Array.Empty<IGH_Param>();
            var ia = Inputs(o).ToArray(); var ib = Inputs(n).ToArray();
            for (int k = 0; k < ib.Length; k++)
            {
                var sa = k < ia.Length ? ia[k].Sources.Select(s => s.InstanceGuid).ToArray() : Array.Empty<Guid>();
                var sb = ib[k].Sources.Select(s => s.InstanceGuid).ToArray();
                if (!sa.All(sb.Contains)) rewired++;
                else if (sb.Length > sa.Length) { extraWires++; wires.Add($"{n.NickName}.{ib[k].NickName}"); }
            }
        }
        Console.WriteLine($"原有物件 {a.ObjectCount}：遺失 {missing}、位置改變 {moved}、原有接線被改 {rewired}；新增接線的輸入 {extraWires}（{string.Join("、", wires)}）；新檔物件 {b.ObjectCount}");
        return missing == 0 && moved == 0 && rewired == 0 ? 0 : 1;
    }

    /// <summary>Every Mandelhopper component (ribbon panel, exposure) and UserObject, as a tab-separated list.</summary>
    static int Inventory(GH_ComponentServer server, string output, string userObjects)
    {
        var lines = new List<string> { "kind	subcategory	exposure	name	nickname	guid	type" };
        foreach (var proxy in server.ObjectProxies.Where(p => p.Desc.Category.StartsWith("Mandelhopper", StringComparison.Ordinal)))
            lines.Add($"component	{proxy.Desc.Category}/{proxy.Desc.SubCategory}	{proxy.Exposure}	{proxy.Desc.Name}	{proxy.Desc.NickName}	{proxy.Guid}	{proxy.Type?.Name}");
        if (userObjects.Length > 0)
            foreach (var file in Directory.GetFiles(userObjects, "*.ghuser", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                var uo = new GH_UserObject(file);
                lines.Add($"userobject	{uo.Description.SubCategory}	{uo.Exposure}	{uo.Description.Name}	{uo.Description.NickName}	{uo.Guid}	{Path.GetFileName(file)}");
            }
        File.WriteAllLines(output, lines);
        foreach (var g in lines.Skip(1).Select(l => l.Split('	')).GroupBy(f => (f[0], f[1])).OrderBy(g => g.Key.Item2))
            Console.WriteLine($"{g.Key.Item1,-10} {g.Key.Item2,-22} {g.Count(),4}（隱藏 {g.Count(f => f[2] == "hidden")}）");
        return 0;
    }

    /// <summary>唯讀：列出 GH 檔中的 Cluster（公式 Cluster 遷移的範圍）：名稱、位置、有接線的輸入與來源、輸出的接收者。</summary>
    static int Clusters(string file)
    {
        var (doc, recorded) = Load(file);
        Console.WriteLine($"檔案：{file}（記錄 {recorded}，載入 {doc.ObjectCount}）");
        var clusters = doc.Objects.OfType<GH_Cluster>().ToArray();
        Console.WriteLine($"Cluster {clusters.Length} 個");
        foreach (var g in clusters.GroupBy(c => c.Name).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            Console.WriteLine($"== {g.Key} × {g.Count()}");
            foreach (var c in g)
            {
                var p = c.Attributes.Pivot;
                string Src(IGH_Param x) => string.Join("+", x.Sources.Select(s => { var o = s.Attributes.GetTopLevel.DocObject; return o is Grasshopper.Kernel.Special.GH_NumberSlider n ? "Slider " + n.CurrentValue : o.Name + (o is IGH_Component ? "." + s.NickName : ""); }));
                Console.WriteLine($"  @({p.X:0},{p.Y:0}) 輸入 {c.Params.Input.Count}：" + string.Join("、", c.Params.Input.Where(x => x.SourceCount > 0).Select(x => x.Name + "←" + Src(x))));
                Console.WriteLine("    輸出 → " + string.Join("、", c.Params.Output.SelectMany(o => o.Recipients).Select(r => r.Attributes.GetTopLevel.DocObject.Name + "." + r.Name)));
                // 下游三層（判斷依功能接線時新元件該接到哪裡）
                var frontier = c.Params.Output.SelectMany(o => o.Recipients).Select(r => r.Attributes.GetTopLevel.DocObject).Distinct().ToList();
                for (int depth = 2; depth <= 4 && frontier.Count > 0; depth++)
                {
                    var next = frontier.SelectMany(o => o is IGH_Component k ? k.Params.Output.SelectMany(p => p.Recipients) : o is IGH_Param q ? q.Recipients : Enumerable.Empty<IGH_Param>())
                        .Select(r => (r.Attributes.GetTopLevel.DocObject, r.Name)).Distinct().ToList();
                    if (next.Count > 0) Console.WriteLine($"    第 {depth} 層 → " + string.Join("、", next.Select(n => n.DocObject.Name + "." + n.Name)));
                    frontier = next.Select(n => n.DocObject).Distinct().ToList();
                }
            }
        }
        return 0;
    }

    /// <summary>舊公式 Cluster（174 個）的埠與對應的原版公式元件輸入（依名稱），供遷移對照表使用。</summary>
    static bool IsMandelhopper(IGH_DocumentObject o) => o.GetType().Assembly.GetName().Name?.StartsWith("Mandelhopper", StringComparison.Ordinal) == true;

    static void Inspect(GH_Document doc)
    {
        var mh = doc.Objects.Where(IsMandelhopper).ToArray();
        Console.WriteLine($"Mandelhopper 物件 {mh.Length} 個；其他 {doc.ObjectCount - mh.Length} 個");
        foreach (var g in mh.GroupBy(o => o.GetType().Name).OrderBy(g => g.Key)) Console.WriteLine($"  {g.Key}（{g.First().Name}）× {g.Count()}");
        foreach (var o in mh.OfType<GH_Component>().Where(c => c is RayMarchPresetPreview or OfficialKernelPreviewComponent || c.GetType().Name.StartsWith("Fract", StringComparison.Ordinal)))
        {
            var p = o.Attributes.Pivot;
            Console.WriteLine($"  * {o.Name} [{o.NickName}] @({p.X:0},{p.Y:0}) 輸入 {o.Params.Input.Count}：" +
                string.Join("、", o.Params.Input.Select(x => x.NickName + (x.SourceCount > 0 ? "←" + string.Join("+", x.Sources.Select(s => s.Attributes.GetTopLevel.DocObject.Name)) : ""))));
        }
    }

    /// <summary>docs/GH_COMPONENT_CHANGES.md: Engine Value List on each Ray March Preview; Official Kernel Preview after each
    /// Fract Load. Inputs added by Read() upgrades are already present after loading.</summary>
    static int newObjects;

    static List<string> Apply(GH_Document doc)
    {
        var added = new List<string>();
        foreach (var preview in doc.Objects.OfType<RayMarchPresetPreview>().ToArray())
        {
            var engine = preview.Params.Input.FirstOrDefault(p => p.NickName == "EN");
            if (engine is null || engine.SourceCount > 0) continue;
            var list = new GH_ValueList();
            list.CreateAttributes();
            list.ListItems.Clear();
            list.ListItems.Add(new GH_ValueListItem("Mandelhopper", "0"));
            list.ListItems.Add(new GH_ValueListItem("Auto", "1"));
            list.SelectItem(0); // keeps the earlier behaviour; switch to Auto in Rhino to use the original kernel
            list.NickName = "Engine";
            var anchor = engine.Attributes.Bounds;
            list.Attributes.Pivot = new PointF(anchor.Left - 160, anchor.Top + anchor.Height / 2);
            doc.AddObject(list, false);
            engine.AddSource(list);
            added.Add($"{preview.NickName} 的 Engine ← Value List（Mandelhopper／Auto，選 Mandelhopper）"); newObjects++;
        }
        // Official Kernel Preview already in the file: its new Field / Capture Preset inputs follow the Preview's sources
        // (D, when connected, still takes precedence, so the current behaviour does not change)
        var existing = doc.Objects.OfType<OfficialKernelPreviewComponent>().ToArray();
        var reference = doc.Objects.OfType<RayMarchPresetPreview>().FirstOrDefault();
        foreach (var official in existing)
        {
            if (reference is null || official.Params.Input.Count < 6) continue;
            foreach (var (mine, theirs) in new[] { (4, 0), (5, 5) })
            {
                var target = official.Params.Input[mine];
                if (target.SourceCount > 0) continue;
                foreach (var source in reference.Params.Input[theirs].Sources) target.AddSource(source);
                if (target.SourceCount > 0) added.Add($"{official.NickName} 的 {target.NickName} ← 與 {reference.NickName} 的 {reference.Params.Input[theirs].NickName} 相同的來源");
            }
        }
        if (existing.Length > 0) return added;
        foreach (var load in doc.Objects.OfType<GH_Component>().Where(c => c.Name == "Fract Load").ToArray())
        {
            var output = load.Params.Output.FirstOrDefault(p => p is FractParameter);
            if (output is null || output.Recipients.Any(r => r.Attributes.GetTopLevel.DocObject is OfficialKernelPreviewComponent)) continue;
            var official = new OfficialKernelPreviewComponent();
            official.CreateAttributes();
            var b = load.Attributes.Bounds;
            official.Attributes.Pivot = new PointF(b.Right + 220, b.Bottom + 90);
            doc.AddObject(official, false);
            official.Params.Input[0].AddSource(output);
            added.Add($"{load.NickName} 的 Document → Official Kernel Preview（Enabled=False）"); newObjects++;
        }
        return added;
    }

    static string PluginFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string c = Path.Combine(dir.FullName, "src", "Mandelhopper.Grasshopper", "bin", "Release", "net8.0-windows");
            if (Directory.Exists(c)) return c;
        }
        throw new DirectoryNotFoundException("找不到 Mandelhopper.Grasshopper 的 Release 建置輸出");
    }
}
