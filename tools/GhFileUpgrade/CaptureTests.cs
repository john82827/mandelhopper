// SPDX-License-Identifier: GPL-3.0-or-later
// GhFileUpgrade --capture-tests <空資料夾>：Batch／Projection／Large Image／Animation Capture 的 Engine=Auto 原版 kernel 路徑實測（NVIDIA）。
// 用 Mandelbulb 公式元件的 Field 與預設 Capture Preset，各出一組圖，回報引擎、時間與輸出檔。
using System.Diagnostics;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Mandelhopper.Grasshopper;

static class CaptureTests
{
    static RayCamera Cam(double angle, double aspect, double dist = 6.7)
    {
        var eye = new Vector4d(dist * Math.Cos(angle), dist * Math.Sin(angle), 2 * dist / 6.7);
        double fx = -eye.X, fy = -eye.Y, fz = -eye.Z, fl = Math.Sqrt(fx * fx + fy * fy + fz * fz); fx /= fl; fy /= fl; fz /= fl;
        double rx = fy, ry = -fx, rl = Math.Sqrt(rx * rx + ry * ry); rx /= rl; ry /= rl;
        double ux = ry * fz, uy = -rx * fz, uz = rx * fy - ry * fx;
        double s = 0.45;
        return new RayCamera(eye, new(fx, fy, fz), new(ux, uy, uz), new(rx, ry, 0), 1, -s * aspect, s * aspect, -s, s, true);
    }

    static string Brightness(string png)
    {
        using var bmp = new System.Drawing.Bitmap(png); double sum = 0; int n = 0;
        for (int y = 0; y < bmp.Height; y += 4) for (int x = 0; x < bmp.Width; x += 4) { var c = bmp.GetPixel(x, y); sum += (c.R + c.G + c.B) / 3.0; n++; }
        double mean = sum / n; return $"平均亮度 {mean:0.0}" + (mean < 1 ? "（全黑！）" : "");
    }

    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        using var doc = new Grasshopper.Kernel.GH_Document { Enabled = false };
        var t = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_mandelbulb")!;
        var bulb = (OfficialFormulaComponent)Activator.CreateInstance(t)!; bulb.CreateAttributes(); doc.AddObject(bulb, false);
        FormulaMigration.SolveUpstream(bulb);
        var live = bulb.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().First().Value;
        // 與 GH 元件相同：開始工作時先凍結拷貝；原版補丁必須跟著保留，否則 Engine=Auto 會誤退回 Mandelhopper
        var field = live.Snapshot();
        Console.WriteLine("凍結拷貝保留原版補丁：" + (field.OfficialPatch is not null ? "是" : "否（錯誤）"));
        if (field.OfficialPatch is null) return 1;
        var preset = new CapturePreset(MatchDisplayMode: false);
        var devices = OpenClMandelbulb.EnumerateGpuDevices();
        int gpu = devices.Select((d, i) => (d, i)).First(x => x.d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || x.d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase)).i;
        Console.WriteLine($"GPU {gpu}：{devices[gpu].Name}");
        var prepared = OfficialKernelPreset.Prepare(field, preset, 100, out _);
        var table = OfficialKernelRenderer.ComposeParameters(field, prepared, out string? why);
        Console.WriteLine("原版參數表：" + (table is null ? "無法表達 " + why : "可用"));
        int failures = 0;
        void Step(string label, Func<string> work)
        {
            var clock = Stopwatch.StartNew();
            try { string result = work(); Console.WriteLine($"[{label}] 成功（{clock.Elapsed.TotalSeconds:0.0} 秒）：{result}"); }
            catch (Exception e) { failures++; Console.WriteLine($"[{label}] 失敗（{clock.Elapsed.TotalSeconds:0.0} 秒）：{e.GetBaseException().Message}"); }
        }
        Step("Batch Capture", () =>
        {
            var cams = new[] { Cam(-1.1, 16.0 / 9), Cam(-0.6, 16.0 / 9), Cam(-0.1, 16.0 / 9) };
            var r = BatchCaptureRenderer.RunResumable(field, cams, preset, 480, 270, gpu, 100, folder, "batch", "Meters", "capture test", "", null, default, null, table, 1);
            return $"{r.State}，{r.Frames.Length}/{r.Requested} 格；{r.Folder}" + (r.Error.Length > 0 ? "；錯誤 " + r.Error : "");
        });
        Step("Projection Capture", () =>
        {
            string status = "";
            var r = ProjectionCaptureRenderer.RunWithDisplay(field, Cam(-1.1, 1), preset, CaptureProjection.Equirectangular, 1024, 384, 180, gpu, 100, folder, "projection", "Meters", null, "off", default, null, true, s => status = s);
            return status + "；" + string.Join("、", r.GetType().GetProperties().Select(p => p.Name + "=" + p.GetValue(r)).Take(3));
        });
        Step("Projection Capture（魚眼＋Monte Carlo）", () =>
        {
            string status = "";
            var mc = preset with { CameraEffects = new CameraEffectsControls { MonteCarlo = new MonteCarloControls(true, 4, 8) } };
            var r = ProjectionCaptureRenderer.RunWithDisplay(field, Cam(-1.1, 1), mc, CaptureProjection.EquidistantFisheye, 640, 256, 180, gpu, 100, folder, "fisheye-mc", "Meters", null, "off", default, null, true, s => status = s);
            return status + "；" + r.Image;
        });
        Step("Large Image Capture", () =>
        {
            string status = "";
            var r = TiledCaptureRenderer.Run(field, Cam(-1.1, 16.0 / 9), preset, 1920, 1080, 64, gpu, 100, folder, "large", "Meters", null, "off", default, null, true, s => status = s);
            return status + "；" + r.Image;
        });
        // Preset Preview 接 Nebula Settings（Engine=Auto）：與 Preview 相同的流程，移動中 1 樣本、靜止完整樣本
        foreach (var (label, max) in new[] { ("移動中", 1), ("靜止", 0) })
            Step($"Preview 原版 nebula（{label}）", () =>
            {
                var nt = OfficialNebulaPatches.Apply(table!, new NebulaControls());
                var cam = Cam(-1.1, 16.0 / 9);
                var mapped = OfficialKernelCamera.FromRayCamera(cam, nt, out string? cw) ?? throw new InvalidOperationException(cw);
                using var renderer = new OfficialKernelRenderer(devices[gpu]);
                using var scene = OfficialKernelRenderer.Prepare(nt, 480, 270, mapped.ForCapture());
                if (!scene.IsNebula) throw new InvalidOperationException("場景不是 nebula");
                int progress = 0;
                var (frame, stats) = renderer.Render(scene, new OfficialKernelRenderOptions { MaximumSamples = max, Progress = _ => progress++ }, default);
                string png = Path.Combine(folder, $"preview-nebula-{(max == 1 ? "moving" : "settled")}.png");
                PngWriter.Save(frame, png);
                return $"每像素 {stats.Samples} 樣本、進度更新 {progress} 次；{Brightness(png)}；{png}";
            });
        // Rhino 實機的作用中視窗相機通常很遠、視窗最大距離也很大：檢查原版路徑不會出全黑圖
        foreach (var (dist, maxDistance) in (Environment.GetEnvironmentVariable("MH_FAR_CASES") ?? "6.7:100").Split(",").Select(c => (double.Parse(c.Split(":")[0]), double.Parse(c.Split(":")[1]))))
            Step($"Preset 路徑（相機距離 {dist}，最大距離 {maxDistance}）", () =>
            {
                var prep = OfficialKernelPreset.Prepare(field, preset, maxDistance, out _);
                var tab = OfficialKernelRenderer.ComposeParameters(field, prep, out string? w2) ?? throw new InvalidOperationException(w2);
                if (Environment.GetEnvironmentVariable("MH_DUMP_TABLE") == "1") File.WriteAllText(Path.Combine(folder, $"table-{maxDistance}.txt"), tab.ToText());
                string status = "";
                var r = TiledCaptureRenderer.Run(field, Cam(-1.1, 16.0 / 9, dist), preset, 480, 270, 64, gpu, maxDistance, folder, $"far-{dist}-{maxDistance}", "Meters", null, "off", default, null, true, s => status = s);
                return status + "；" + Brightness(r.Image);
            });
        Step("Animation Capture", () =>
        {
            var cams = new[] { Cam(-1.1, 16.0 / 9), Cam(-0.8, 16.0 / 9), Cam(-0.5, 16.0 / 9) };
            var seq = ParameterAnimation.Snapshot(new[] { live }, cams, new[] { preset }, new[] { 0.0, 0.5, 1.0 });
            int fallbacks = 0; string example = "";
            var r = AnimationCaptureRenderer.Run(seq, 480, 270, gpu, 100, folder, "animation", "Meters", "off", "", null, default, null, true, (i, w) => { fallbacks++; example = w; });
            return $"{r.State}，{r.Frames.Length}/{r.Requested} 格；改用 Mandelhopper {fallbacks} 格{(example.Length > 0 ? "（" + example + "）" : "")}；{r.Folder}" + (r.Error.Length > 0 ? "；錯誤 " + r.Error : "");
        });
        Console.WriteLine(failures == 0 ? "四種 Capture 全部成功" : $"失敗 {failures} 種");
        return failures == 0 ? 0 : 1;
    }

    // --far-experiment <資料夾>：同一張原版參數表，套上 MH_OVERRIDES（"section/key=value;..."，多組以 | 分隔）後用遠距相機出圖，回報平均亮度
    public static int FarExperiment(string folder)
    {
        Directory.CreateDirectory(folder);
        using var doc = new Grasshopper.Kernel.GH_Document { Enabled = false };
        var t = typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_mandelbulb")!;
        var bulb = (OfficialFormulaComponent)Activator.CreateInstance(t)!; bulb.CreateAttributes(); doc.AddObject(bulb, false);
        FormulaMigration.SolveUpstream(bulb);
        var field = bulb.Params.Output[0].VolatileData.AllData(true).OfType<FieldGoo>().First().Value;
        var preset = new CapturePreset(MatchDisplayMode: false);
        var devices = OpenClMandelbulb.EnumerateGpuDevices();
        var device = devices.First(d => d.Vendor.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || d.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));
        double maxDistance = double.Parse(Environment.GetEnvironmentVariable("MH_MAX_DISTANCE") ?? "100");
        string? fract = Environment.GetEnvironmentVariable("MH_FRACT");
        var baseTable = fract is { Length: > 0 }
            ? OfficialKernelRenderer.DecodeParameters(File.ReadAllText(fract)).SetOrAdd("main_parameters", "view_distance_max", maxDistance.ToString(System.Globalization.CultureInfo.InvariantCulture))
            : OfficialKernelRenderer.ComposeParameters(field, OfficialKernelPreset.Prepare(field, preset, maxDistance, out _), out string? why) ?? throw new InvalidOperationException(why);
        File.WriteAllText(Path.Combine(folder, "base-table.txt"), baseTable.ToText());
        var dists = (Environment.GetEnvironmentVariable("MH_DISTANCES") ?? "6.7,150").Split(',').Select(double.Parse).ToArray();
        int n = 0;
        foreach (string group in (Environment.GetEnvironmentVariable("MH_OVERRIDES") ?? "").Split('|'))
        {
            var table = baseTable;
            foreach (string item in group.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = item.Split('=', 2); var sk = kv[0].Split('/', 2);
                table = table.SetOrAdd(sk[0], sk[1], kv[1]);
            }
            foreach (double dist in dists)
            {
                var cam = TiledCapture.FitCamera(Cam(-1.1, 16.0 / 9, dist), 480, 270);
                var mapped = OfficialKernelCamera.FromRayCamera(cam, table, out string? w) ?? throw new InvalidOperationException(w);
                using var renderer = new OfficialKernelRenderer(device); using var scene = OfficialKernelRenderer.Prepare(table, 480, 270, mapped.ForCapture());
                if (Environment.GetEnvironmentVariable("MH_PRINT_OPTIONS") == "1") Console.WriteLine("   編譯選項：" + scene.Options);
                var (frame, _) = renderer.Render(scene, new OfficialKernelRenderOptions(), default);
                {
                    var px = frame.Pixels; int cnt = frame.Width * frame.Height, nan = 0, hit = 0; double r = 0, a = 0; var depths = new List<float>();
                    for (int i = 0; i < cnt; i++) { if (!float.IsFinite(px[i * 8])) nan++; else r += px[i * 8]; a += px[i * 8 + 3]; float d = px[i * 8 + 4]; if (d < 1e19f) { hit++; depths.Add(d); } }
                    depths.Sort();
                    Console.WriteLine($"   原始：R 平均 {r / cnt:0.###}、NaN {nan}、alpha 平均 {a / cnt:0.###}、命中 {hit}/{cnt}" + (depths.Count > 0 ? $"、深度 最小 {depths[0]:0.###} 中位 {depths[depths.Count / 2]:0.###}" : ""));
                }
                frame = OfficialKernelRenderer.WithWorldFromDepth(frame, cam, 1);
                string png = Path.Combine(folder, $"exp{n}-{dist}.png");
                CaptureOutput.Write(frame, cam, "Meters", png, false, default);
                Console.WriteLine($"[{(group.Length == 0 ? "原樣" : group)}] 相機距離 {dist}：{Brightness(png)}");
            }
            n++;
        }
        return 0;
    }
}
