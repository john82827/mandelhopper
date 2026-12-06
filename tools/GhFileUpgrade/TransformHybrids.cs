// SPDX-License-Identifier: GPL-3.0-or-later
// GhFileUpgrade --t-hybrids <in.gh> --out <new.gh> [--render <資料夾>]
// T> 變換公式（withoutDEFunction）單獨接 Preview 是全黑：它們只變換座標、沒有距離估算。
// 這裡替每個 T> 元件各建一組最簡 hybrid：T>X.Program → Hybrid Slot 1、Mandelbulb.Program → Hybrid Slot 2，
// 兩個 slot 依序接到 Nine Slot Hybrid 的 S；Nine Slot Hybrid.Field 即可接到 Preview。
// 排版：T> 元件移到右側新分區（每組一個 Group，標題「T>X + Mandelbulb」），原本只裝它一個的小 Group 移除。
// 其他既有物件位置與接線不變；--render 會用 NVIDIA 原版 kernel 出小圖確認不是全黑。
using System.Drawing;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class TransformHybrids
{
    static readonly string[] Order =
    {
        "transf_box_fold", "transf_spherical_fold", "transf_abs_add_tglad_fold",
        "transf_menger_fold", "transf_rotation", "transf_benesi_t1",
    };

    const float Left = 3660, Top = 1060, RightLimit = 5440, Gap = 30, BlockGap = 60;

    public static int Run(string input, string output, string renderFolder)
    {
        if (output.Length == 0 || File.Exists(output)) { Console.WriteLine("--out 必須是不存在的新檔案"); return 2; }
        var (doc, recorded) = GhFileUpgrade.LoadDocument(input);
        if (doc.ObjectCount != recorded) { Console.WriteLine($"載入 {doc.ObjectCount} 個，記錄 {recorded} 個：有物件沒有載入，不寫檔。"); return 1; }
        int Wires(GH_Document d) => d.Objects.OfType<GH_Component>().SelectMany(c => c.Params.Input).Concat(d.Objects.OfType<IGH_Param>()).Sum(p => p.SourceCount);
        int wiresBefore = Wires(doc);

        var transforms = new List<OfficialFormulaComponent>();
        foreach (var key in Order)
        {
            var c = doc.Objects.OfType<OfficialFormulaComponent>().Where(o => o.GetType().Name == "OfficialFormula_" + key).ToList();
            if (c.Count != 1) { Console.WriteLine($"找到 {c.Count} 個 OfficialFormula_{key}（預期 1 個），不寫檔。"); return 1; }
            if (c[0].Params.Output.First(p => p.Name == "Program").Recipients.Count > 0) { Console.WriteLine($"{c[0].NickName} 的 Program 已經接線，不寫檔。"); return 1; }
            transforms.Add(c[0]);
        }
        var moving = transforms.Select(t => t.InstanceGuid).ToHashSet();
        var pivotsBefore = doc.Objects.ToDictionary(o => o.InstanceGuid, o => o.Attributes.Pivot);

        // 原本只裝一個 T> 元件的小 Group：移除；外層 Group 也把它們拿掉
        var groups = doc.Objects.OfType<GH_Group>().ToList();
        var removeGroups = groups.Where(g => g.ObjectIDs.Count == 1 && moving.Contains(g.ObjectIDs[0])).ToList();
        foreach (var g in groups.Except(removeGroups))
            foreach (var id in g.ObjectIDs.ToList())
                if (moving.Contains(id) || removeGroups.Any(r => r.InstanceGuid == id)) { g.RemoveObject(id); Console.WriteLine($"Group「{g.NickName}」移出 {id}"); }
        foreach (var g in removeGroups) { Console.WriteLine($"移除只裝 T> 元件的小 Group「{g.NickName}」"); doc.RemoveObject(g, false); }

        var bulbType = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_mandelbulb")!;
        var colour = Color.FromArgb(-1761621786);
        var obstacles = doc.Objects.Where(o => o is not GH_Group && !moving.Contains(o.InstanceGuid)).Select(o => o.Attributes.Bounds).ToList();
        var rowGroups = new List<GH_Group>();
        var nines = new List<(string Name, NineSlotHybridComponent Nine)>();
        var added = new List<IGH_DocumentObject>();

        static void Place(IGH_DocumentObject o, float x, float y)
        {
            o.Attributes.ExpireLayout(); o.Attributes.PerformLayout();
            var b = o.Attributes.Bounds;
            o.Attributes.Pivot = new PointF(o.Attributes.Pivot.X + x - b.Left, o.Attributes.Pivot.Y + y - b.Top);
            o.Attributes.ExpireLayout(); o.Attributes.PerformLayout();
        }
        T Add<T>(T o) where T : IGH_DocumentObject { o.CreateAttributes(); doc.AddObject(o, false); added.Add(o); return o; }

        float x0 = Left, y0 = Top, rowHeight = 0;
        foreach (var t in transforms)
        {
            var bulb = Add((OfficialFormulaComponent)Activator.CreateInstance(bulbType)!);
            var s1 = Add(new HybridSlotComponent()); var s2 = Add(new HybridSlotComponent());
            var nine = Add(new NineSlotHybridComponent());
            s1.Params.Input[1].AddSource(t.Params.Output.First(p => p.Name == "Program"));
            s2.Params.Input[1].AddSource(bulb.Params.Output.First(p => p.Name == "Program"));
            nine.Params.Input[0].AddSource(s1.Params.Output[0]);
            nine.Params.Input[0].AddSource(s2.Params.Output[0]);
            foreach (var o in new IGH_DocumentObject[] { t, bulb, s1, s2, nine }) { o.Attributes.ExpireLayout(); o.Attributes.PerformLayout(); }

            float colA = Math.Max(t.Attributes.Bounds.Width, bulb.Attributes.Bounds.Width);
            float colB = Math.Max(s1.Attributes.Bounds.Width, s2.Attributes.Bounds.Width);
            float width = colA + 50 + colB + 50 + nine.Attributes.Bounds.Width + 20;
            float height = Math.Max(Math.Max(t.Attributes.Bounds.Height + Gap + bulb.Attributes.Bounds.Height, s1.Attributes.Bounds.Height + Gap + s2.Attributes.Bounds.Height), nine.Attributes.Bounds.Height) + 40;
            if (x0 + width > RightLimit) { x0 = Left; y0 += rowHeight + BlockGap; rowHeight = 0; }
            float yc = y0 + 30; // Group 標題的空間
            Place(t, x0 + 10, yc);
            Place(bulb, x0 + 10, yc + t.Attributes.Bounds.Height + Gap);
            float xb = x0 + 10 + colA + 50;
            Place(s1, xb, yc);
            Place(s2, xb, Math.Max(yc + s1.Attributes.Bounds.Height + Gap, bulb.Attributes.Bounds.Top));
            Place(nine, xb + colB + 50, yc);
            string name = t.NickName + " + Mandelbulb";
            var g = new GH_Group { NickName = name, Colour = colour, Border = GH_GroupBorder.Box };
            g.CreateAttributes();
            foreach (var o in new IGH_DocumentObject[] { t, bulb, s1, s2, nine }) g.AddObject(o.InstanceGuid);
            doc.AddObject(g, false); added.Add(g); rowGroups.Add(g);
            nines.Add((name, nine));
            Console.WriteLine($"{name}：x {x0:0}～{x0 + width:0}、y {y0:0}～{y0 + height + 30:0}");
            x0 += width + BlockGap; rowHeight = Math.Max(rowHeight, height + 30);
        }
        var outer = new GH_Group { NickName = "T> Transform + Mandelbulb (minimal Hybrid) — connect Nine Slot Hybrid F to Preview", Colour = colour, Border = GH_GroupBorder.Box };
        outer.CreateAttributes();
        foreach (var g in rowGroups) outer.AddObject(g.InstanceGuid);
        doc.AddObject(outer, false); added.Add(outer);

        // 重疊檢查：新物件與搬過來的 T> 不可壓到任何既有的非 Group 物件
        var placed = added.Where(o => o is not GH_Group).Concat(transforms).Select(o => (o, b: o.Attributes.Bounds)).ToList();
        var hits = placed.Where(p => obstacles.Any(b => b.IntersectsWith(p.b))).ToList();
        foreach (var h in hits) Console.WriteLine($"重疊：{h.o.NickName} {h.b}");
        var self = placed.SelectMany((p, i) => placed.Skip(i + 1).Where(q => q.b.IntersectsWith(p.b)).Select(q => p.o.NickName + "／" + q.o.NickName)).ToList();
        foreach (var s in self) Console.WriteLine("新物件互相重疊：" + s);
        if (hits.Count > 0 || self.Count > 0) { Console.WriteLine("有重疊，不寫檔。"); return 1; }

        // 無視窗求解檢查
        int failures = 0;
        foreach (var (name, nine) in nines)
        {
            FormulaMigration.SolveUpstream(nine);
            var errs = new IGH_ActiveObject[] { nine }.Concat(nine.Params.Input[0].Sources.Select(s => (IGH_ActiveObject)s.Attributes.GetTopLevel.DocObject))
                .SelectMany(o => o.RuntimeMessages(GH_RuntimeMessageLevel.Error).Select(m => o.Name + "：" + m)).ToList();
            var field = nine.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
            var report = nine.Params.Output[3].VolatileData.AllData(true).Select(d => d.ToString()).Take(3);
            Console.WriteLine($"[{name}] Field {(field is null ? "無" : "有")}；錯誤 {errs.Count}；{string.Join(" | ", report)}");
            foreach (var e in errs) Console.WriteLine("  錯誤 " + e);
            if (field is null || errs.Count > 0) failures++;
        }
        if (failures > 0) { Console.WriteLine($"{failures} 組求解失敗，不寫檔。"); return 1; }

        if (renderFolder.Length > 0 && Render(nines, renderFolder) > 0) { Console.WriteLine("出圖檢查失敗，不寫檔。"); return 1; }

        var archive = new GH_IO.Serialization.GH_Archive(); archive.AppendObject(doc, "Definition"); archive.WriteToFile(output, false, false);
        var (again, againRec) = GhFileUpgrade.LoadDocument(output);
        int movedOthers = again.Objects.Count(o => !moving.Contains(o.InstanceGuid) && pivotsBefore.TryGetValue(o.InstanceGuid, out var pv) && pv != o.Attributes.Pivot && o is not GH_Group);
        int expectedObjects = recorded - removeGroups.Count + added.Count, expectedWires = wiresBefore + transforms.Count * 4;
        Console.WriteLine($"新檔：記錄 {againRec}、載入 {again.ObjectCount}（預期 {expectedObjects}）；接線 {wiresBefore} → {Wires(again)}（預期 {expectedWires}）；其他既有物件位置改變 {movedOthers} 個");
        return againRec == again.ObjectCount && again.ObjectCount == expectedObjects && Wires(again) == expectedWires && movedOthers == 0 ? 0 : 1;
    }

    static int Render(List<(string Name, NineSlotHybridComponent Nine)> nines, string folder)
    {
        Directory.CreateDirectory(folder);
        var devices = OpenClMandelbulb.EnumerateGpuDevices();
        int gpu = devices.Select((d, i) => (d, i)).First(x => x.d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || x.d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)).i;
        Console.WriteLine($"GPU：{devices[gpu].Name}");
        var preset = new CapturePreset(MatchDisplayMode: false);
        using var renderer = new OfficialKernelRenderer(devices[gpu]);
        int bad = 0;
        foreach (var (name, nine) in nines)
        {
            var field = nine.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().First().Value.Snapshot();
            var prepared = OfficialKernelPreset.Prepare(field, preset, 100, out _);
            var table = OfficialKernelRenderer.ComposeParameters(field, prepared, out string? why);
            if (table is null) { Console.WriteLine($"[{name}] 原版 kernel 無法表達：{why}"); bad++; continue; }
            var cam = Cam(-1.1, 4.0 / 3);
            var mapped = OfficialKernelCamera.FromRayCamera(cam, table, out string? cw);
            if (mapped is null) { Console.WriteLine($"[{name}] 相機無法對應：{cw}"); bad++; continue; }
            using var scene = OfficialKernelRenderer.Prepare(table, 320, 240, mapped.ForCapture());
            var (frame, stats) = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = 4 }, default);
            string png = Path.Combine(folder, name.Replace(">", "").Replace(" ", "_") + ".png");
            PngWriter.Save(frame, png);
            double mean = Brightness(png, out double spread);
            Console.WriteLine($"[{name}] 平均亮度 {mean:0.0}、亮度標準差 {spread:0.0}；{png}");
            if (mean < 1 || spread < 2) { Console.WriteLine($"  [{name}] 畫面全黑或單色！"); bad++; }
        }
        return bad;
    }

    static RayCamera Cam(double angle, double aspect, double dist = 6.7)
    {
        var eye = new Vector4d(dist * Math.Cos(angle), dist * Math.Sin(angle), 2 * dist / 6.7);
        double fx = -eye.X, fy = -eye.Y, fz = -eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fl; fy /= fl; fz /= fl;
        double rx = fy, ry = -fx, rl = Math.Sqrt(rx * rx + ry * ry); rx /= rl; ry /= rl;
        double ux = ry * fz, uy = -rx * fz, uz = rx * fy - ry * fx;
        double s = 0.45;
        return new RayCamera(eye, new(fx, fy, fz), new(ux, uy, uz), new(rx, ry, 0), 1, -s * aspect, s * aspect, -s, s, true);
    }

    static double Brightness(string png, out double spread)
    {
        using var bmp = new Bitmap(png); var v = new List<double>();
        for (int y = 0; y < bmp.Height; y += 2) for (int x = 0; x < bmp.Width; x += 2) { var c = bmp.GetPixel(x, y); v.Add((c.R + c.G + c.B) / 3.0); }
        double mean = v.Average(); spread = Math.Sqrt(v.Average(a => (a - mean) * (a - mean))); return mean;
    }
}
