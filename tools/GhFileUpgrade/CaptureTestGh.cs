// SPDX-License-Identifier: GPL-3.0-or-later
// GhFileUpgrade --make-capture-test-gh <新 .gh> <輸出資料夾>：Rhino 實機驗收用的獨立測試檔。
// Mandelbulb 公式元件 → Preset／Batch／Projection／Large Image／Animation Capture（Engine=1 Auto），
// 相機取作用中視窗（Capture Camera）與繞軸 3 個相機（Capture Orbit Cameras），每個 Capture 接一顆按鈕，Status 接 Panel。
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Mandelhopper.Grasshopper;

static class CaptureTestGh
{
    public static int Run(string target, string folder)
    {
        if (File.Exists(target)) { Console.WriteLine("目標檔已存在，不覆寫：" + target); return 2; }
        Directory.CreateDirectory(folder);
        var doc = new GH_Document();
        T Add<T>(T o, float x, float y) where T : IGH_DocumentObject { o.CreateAttributes(); o.Attributes.Pivot = new System.Drawing.PointF(x, y); doc.AddObject(o, false); return o; }
        void Set(IGH_Param p, object value)
        {
            dynamic d = p; d.PersistentData.Clear();
            switch (value)
            {
                case int i: ((Param_Integer)p).SetPersistentData(i); break;
                case double v: ((Param_Number)p).SetPersistentData(v); break;
                case bool b: ((Param_Boolean)p).SetPersistentData(b); break;
                case string s: ((Param_String)p).SetPersistentData(s); break;
                case double[] list: foreach (var v in list) ((Param_Number)p).PersistentData.Append(new GH_Number(v)); break;
            }
        }
        IGH_Param In(GH_Component c, string name) => c.Params.Input.First(p => p.Name == name);
        IGH_Param Out(GH_Component c, string name) => c.Params.Output.First(p => p.Name == name);
        void Button(GH_Component c, string input, float x, float y, string label) { var b = Add(new GH_ButtonObject(), x, y); b.NickName = label; In(c, input).AddSource(b); }
        void Panel(GH_Component c, float x, float y) { var p = Add(new GH_Panel(), x, y); p.Properties.Multiline = true; p.Attributes.Bounds = new System.Drawing.RectangleF(x, y, 420, 90); p.AddSource(Out(c, "Status")); }

        var t = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_mandelbulb")!;
        var bulb = Add((GH_Component)Activator.CreateInstance(t)!, 60, 60);
        var cam = Add(new CaptureCameraSettings(), 60, 260);
        var orbit = Add(new CaptureOrbitCameras(), 300, 260); In(orbit, "Camera").AddSource(Out(cam, "Camera")); Set(In(orbit, "Count"), 3); Set(In(orbit, "Sweep Degrees"), 60.0);
        var preset = Add(new CapturePresetSettings(), 60, 460); Set(In(preset, "Match Display Mode"), false);
        IGH_Param field = bulb.Params.Output[0], camera = Out(cam, "Camera"), cameras = orbit.Params.Output[0], presetOut = preset.Params.Output[0];
        float x = 620;

        var pc = Add(new RayMarchPresetCapture(), x, 40);
        In(pc, "Field").AddSource(field); In(pc, "Capture Preset").AddSource(presetOut); Set(In(pc, "Width"), 960); Set(In(pc, "Height"), 540);
        Set(In(pc, "Path"), Path.Combine(folder, "preset.png")); Set(In(pc, "Engine"), 1); Button(pc, "Capture", x - 160, 60, "Preset Capture"); Panel(pc, x + 260, 40);

        var batch = Add(new BatchCapture(), x, 240);
        In(batch, "Field").AddSource(field); In(batch, "Cameras").AddSource(cameras); In(batch, "Preset").AddSource(presetOut);
        Set(In(batch, "Width"), 480); Set(In(batch, "Height"), 270); Set(In(batch, "Folder"), folder); Set(In(batch, "Name"), "batch"); Set(In(batch, "Engine"), 1);
        Button(batch, "Run", x - 160, 300, "Batch"); Panel(batch, x + 260, 240);

        var proj = Add(new ProjectionCaptureComponent(), x, 480);
        In(proj, "Field").AddSource(field); In(proj, "Camera").AddSource(camera); In(proj, "Preset").AddSource(presetOut);
        Set(In(proj, "Width"), 1024); Set(In(proj, "Folder"), folder); Set(In(proj, "Name"), "projection"); Set(In(proj, "Engine"), 1);
        Button(proj, "Capture", x - 160, 540, "Projection"); Panel(proj, x + 260, 480);

        var large = Add(new TiledCaptureComponent(), x, 720);
        In(large, "Field").AddSource(field); In(large, "Camera").AddSource(camera); In(large, "Preset").AddSource(presetOut);
        Set(In(large, "Width"), 1920); Set(In(large, "Height"), 1080); Set(In(large, "Folder"), folder); Set(In(large, "Name"), "large"); Set(In(large, "Engine"), 1);
        Button(large, "Capture", x - 160, 780, "Large Image"); Panel(large, x + 260, 720);

        var anim = Add(new AnimationCapture(), x, 960);
        In(anim, "Fields").AddSource(field); In(anim, "Cameras").AddSource(cameras); In(anim, "Presets").AddSource(presetOut); Set(In(anim, "Times"), new[] { 0.0, 0.5, 1.0 });
        Set(In(anim, "Width"), 480); Set(In(anim, "Height"), 270); Set(In(anim, "Folder"), folder); Set(In(anim, "Name"), "animation"); Set(In(anim, "Engine"), 1);
        Button(anim, "Run", x - 160, 1020, "Animation"); Panel(anim, x + 260, 960);

        var archive = new GH_IO.Serialization.GH_Archive(); archive.AppendObject(doc, "Definition"); archive.WriteToFile(target, false, false);
        Console.WriteLine($"測試檔：{target}（{doc.ObjectCount} 個物件）；輸出資料夾：{folder}");
        return 0;
    }
}
