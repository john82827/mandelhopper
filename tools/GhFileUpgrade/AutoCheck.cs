// SPDX-License-Identifier: GPL-3.0-or-later
// 唯讀實驗：以公式元件組出小型 GH 圖，檢查 Ray March Preview 的 Engine=Auto 能否走原版 kernel（同一個合成函式與前處理）。
//   GhFileUpgrade --auto-check
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;
using Rhino.Geometry;

static class AutoCheck
{
    public static int Run(string? dump = null)
    {
        if (dump is not null) Directory.CreateDirectory(dump);
        string? Table(FieldGraph? field) => field is null ? null : Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(field, OfficialKernelPreset.Prepare(field, new CapturePreset(), 100, out _), out _)?.ToText();
        using var doc = new GH_Document { Enabled = false };
        T Add<T>(T o) where T : IGH_DocumentObject { o.CreateAttributes(); doc.AddObject(o, false); return o; }
        OfficialFormulaComponent Formula(string name)
        {
            var t = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_" + name)!;
            return Add((OfficialFormulaComponent)Activator.CreateInstance(t)!);
        }
        FieldGraph? Solve(GH_Component c, int output = 0)
        {
            FormulaMigration.SolveUpstream(c);
            foreach (var m in c.RuntimeMessages(GH_RuntimeMessageLevel.Error)) Console.WriteLine($"   {c.Name} 錯誤：{m}");
            return c.Params.Output[output].VolatileData.AllData(true).OfType<FieldGoo>().FirstOrDefault()?.Value;
        }
        void Report(string label, FieldGraph? field)
        {
            if (field is null) { Console.WriteLine($"[{label}] 沒有 Field"); return; }
            var preset = OfficialKernelPreset.Prepare(field, new CapturePreset(), 100, out _);
            var table = Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(field, preset, out string? why);
            Console.WriteLine($"[{label}] " + (table is null ? "原版 kernel 無法表達：\n      " + why?.Replace("；", "\n      ") : "可用原版 kernel"));
        }

        var bulb = Formula("mandelbulb");
        Report("Mandelbulb 單獨", Solve(bulb));

        var transform = Add(new FieldTransformComponent());
        transform.Params.Input[0].AddSource(bulb.Params.Output[0]);
        var x = Rhino.Geometry.Transform.Translation(1, 2, 3) * Rhino.Geometry.Transform.Rotation(0.3, Vector3d.ZAxis, Point3d.Origin);
        ((Param_Transform)transform.Params.Input[1]).PersistentData.Clear(); ((Param_Transform)transform.Params.Input[1]).SetPersistentData(new GH_Transform(x));
        Report("Field Transform（Scene Placement，GH Transform）", Solve(transform));

        foreach (var (label, xf) in new[] { ("等比縮放 2", Rhino.Geometry.Transform.Scale(Point3d.Origin, 2)), ("不等比縮放 (1,2,1)", Rhino.Geometry.Transform.Scale(Plane.WorldXY, 1, 2, 1)), ("鏡射", Rhino.Geometry.Transform.Mirror(Plane.WorldYZ)) })
        {
            var t2 = Add(new FieldTransformComponent());
            t2.Params.Input[0].AddSource(bulb.Params.Output[0]);
            ((Param_Transform)t2.Params.Input[1]).PersistentData.Clear(); ((Param_Transform)t2.Params.Input[1]).SetPersistentData(new GH_Transform(xf));
            Report("Field Transform：" + label, Solve(t2));
        }
        var place = Add(new FieldPlaceComponent());
        place.Params.Input[0].AddSource(bulb.Params.Output[0]);
        ((Param_Plane)place.Params.Input[1]).PersistentData.Clear(); ((Param_Plane)place.Params.Input[1]).SetPersistentData(new GH_Plane(new Plane(new Point3d(1, 2, 3), Vector3d.ZAxis)));
        Report("Field Place（Plane 平移）", Solve(place));

        var menger = Formula("menger_sponge");
        var boolean = Add(new BooleanFieldSettings());
        boolean.Params.Input[0].AddSource(bulb.Params.Output[0]);
        boolean.Params.Input[1].AddSource(menger.Params.Output[0]);
        Report("Boolean：Mandelbulb ∪ Menger（預設）", Solve(boolean));

        var primitive = Add(new ScenePrimitiveSettings());
        var boolean2 = Add(new BooleanFieldSettings());
        boolean2.Params.Input[0].AddSource(bulb.Params.Output[0]);
        boolean2.Params.Input[1].AddSource(primitive.Params.Output[0]);
        Report("Boolean：Mandelbulb ∪ Primitive（預設）", Solve(boolean2));

        Report("Boolean：Mandelbulb ∪ Menger（Official Evaluation 開）", Solve(boolean));
        ((Param_Boolean)primitive.Params.Input[18]).PersistentData.Clear(); ((Param_Boolean)primitive.Params.Input[18]).SetPersistentData(new GH_Boolean(true));
        Report("Boolean：Mandelbulb ∪ Primitive（OE 開、OC 開）", Solve(boolean2));
        // Field Join：Field Place 的多個複本（含等比縮放）
        foreach (var (label, planes, scale) in new[] { ("2 個平移複本", 2, 1.0), ("3 個平移複本", 3, 1.0), ("3 個複本、等比縮放 0.5", 3, 0.5) })
        {
            var p2 = Add(new FieldPlaceComponent());
            p2.Params.Input[0].AddSource(bulb.Params.Output[0]);
            var pp = (Param_Plane)p2.Params.Input[1]; pp.PersistentData.Clear();
            for (int i = 0; i < planes; i++) pp.PersistentData.Append(new GH_Plane(new Plane(new Point3d(3 * i, 0, 0), Vector3d.ZAxis)));
            ((Param_Vector)p2.Params.Input[3]).PersistentData.Clear(); ((Param_Vector)p2.Params.Input[3]).SetPersistentData(new GH_Vector(new Vector3d(scale, scale, scale)));
            var join = Add(new FieldJoinComponent());
            join.Params.Input[0].AddSource(p2.Params.Output[0]);
            var joined = Solve(join);
            Report("Field Join：" + label, joined);
            if (dump is not null && Table(joined) is { } jt) File.WriteAllText(Path.Combine(dump, "join_" + planes + "_" + scale.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".fract"), jt);
        }
        var pScale = Add(new FieldPlaceComponent());
        pScale.Params.Input[0].AddSource(bulb.Params.Output[0]);
        ((Param_Vector)pScale.Params.Input[3]).PersistentData.Clear(); ((Param_Vector)pScale.Params.Input[3]).SetPersistentData(new GH_Vector(new Vector3d(2, 2, 2)));
        var scaledField = Solve(pScale);
        Report("Field Place：等比縮放 2", scaledField);
        if (dump is not null && Table(Solve(bulb)) is { } plain && Table(scaledField) is { } scaled)
        {
            // 影像配對：單欄 Boolean 模式、縮放 1 必須與一般模式逐像素相同（證明 Boolean 模式本身不改變畫面）
            File.WriteAllText(Path.Combine(dump, "boolean_single_scale1.original.fract"), plain);
            File.WriteAllText(Path.Combine(dump, "boolean_single_scale1.gh.txt"), System.Text.RegularExpressions.Regex.Replace(scaled, @"(?m)^formula_scale_1 .*$", "formula_scale_1 1;"));
            File.WriteAllText(Path.Combine(dump, "scale2.view.fract"), scaled);
        }
        var b3 = Add(new BooleanFieldSettings());
        b3.Params.Input[0].AddSource(bulb.Params.Output[0]);
        b3.Params.Input[1].AddSource(menger.Params.Output[0]);
        ((Param_Integer)b3.Params.Input[2]).PersistentData.Clear(); ((Param_Integer)b3.Params.Input[2]).SetPersistentData(new GH_Integer(2));
        Report("Boolean：SUB、OE 關閉", Solve(b3));
        // GI Settings（原版 MC GI）與 Monte Carlo Settings 的 Official Global Illumination 寫出的原版參數表比較
        {
            var bulbField = Solve(bulb)!;
            var gi = new GlobalIlluminationControls(true, 1, 5, 1, 10) { OfficialMonteCarlo = true };
            var viaLighting = new CapturePreset { Lighting = new LightingControls { GlobalIllumination = gi, ShadowDistance = 3 } };
            var viaMc = new CapturePreset { CameraEffects = new CameraEffectsControls { MonteCarlo = new MonteCarloControls(true) { GlobalIllumination = new OfficialMonteCarloGiControls(true, 5, 10) } } };
            OfficialParameterTable? Compose(CapturePreset preset, out string? why, out IReadOnlyList<string> notes)
            { var prepared = OfficialKernelPreset.Prepare(bulbField, preset, 100, out var n); notes = n; return Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(bulbField, prepared, out why); }
            var ta = Compose(viaLighting, out var whyA, out var notesA); var tb = Compose(viaMc, out var whyB, out _);
            Console.WriteLine($"[GI Settings（原版 MC GI）＋Shadow Distance 3] {(ta is null ? "無法表達：" + whyA : "可用原版 kernel")}；前處理：{string.Join("、", notesA)}");
            if (ta is not null && tb is not null)
            {
                var diff = ta.Differences(tb).Select(x => $"{x.Section}/{x.Key}：{x.Mine}≠{x.Other}").ToArray();
                Console.WriteLine("   與 Monte Carlo Settings 的 Official GI 相比：" + (diff.Length == 0 ? "原版參數表完全相同" : string.Join("、", diff)));
                foreach (var k in new[] { "DOF_monte_carlo", "DOF_MC_global_illumination", "reflections_max", "MC_GI_radiance_limit", "DOF_samples" }) Console.WriteLine($"   {k} = {ta.Get("main_parameters", k)}");
            }
            else Console.WriteLine("   Monte Carlo 路徑：" + whyB);
        }
        // iteration fog 遮罩：Mandelbulb ∪ 遮罩 primitive（霧只在 primitive 內）
        foreach (var (label, op) in new[] { ("交集", 0), ("聯集（反向遮罩）", 1) })
        {
            var maskPrim = Add(new ScenePrimitiveSettings());
            ((Param_Boolean)maskPrim.Params.Input[11]).PersistentData.Clear(); ((Param_Boolean)maskPrim.Params.Input[11]).SetPersistentData(new GH_Boolean(true));
            var bm = Add(new BooleanFieldSettings());
            bm.Params.Input[0].AddSource(bulb.Params.Output[0]); bm.Params.Input[1].AddSource(maskPrim.Params.Output[0]);
            ((Param_Integer)bm.Params.Input[2]).PersistentData.Clear(); ((Param_Integer)bm.Params.Input[2]).SetPersistentData(new GH_Integer(op));
            var mf = Solve(bm);
            Report("iteration fog 遮罩：" + label, mf);
            if (Table(mf) is { } mt) Console.WriteLine("   " + string.Join("；", mt.Split('\n').Where(x => x.StartsWith("iteration_fog_primitive") || x.StartsWith("primitive_") && x.Contains("_enabled"))));
        }
        if (dump is not null && Solve(bulb) is { } nb && Mandelhopper.Backends.OpenCl.OfficialKernelRenderer.ComposeParameters(nb, new CapturePreset(MatchDisplayMode: false), out _) is { } nt)
            File.WriteAllText(Path.Combine(dump, "nebula_gh.fract"), OfficialNebulaPatches.Apply(nt, new NebulaControls(SamplesPerPixel: 100)).ToText());
        Report("Newton Pow3 單獨", Solve(Formula("newton_pow3")));
        Report("Kaleidoscopic IFS 單獨", Solve(Formula("kaleidoscopic_ifs")));
        return 0;
    }
}
