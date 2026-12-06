// SPDX-License-Identifier: GPL-3.0-or-later
// 02 Clusters（docs/FORMULA_COMPONENTS_PLAN.md 第 4、7 節）：只放真正的多公式組合，以原版公式元件重建。
// 每個組合都寫成原版參數（官方範例或公式縮圖場景的 .fract，或合成的最小 .fract），交給 GH 匯出器產生
// 「公式元件 → Hybrid Slot → Nine Slot Hybrid」的圖，再包成 Cluster。不另寫任何公式實作或排程。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed record FormulaHybridDefinition(string Name, string Source, string Notes, Func<string, FractDocument> Document);

public static class FormulaHybridClusters
{
    public const string SubCategory = "02 Clusters";

    /// <summary>舊 Cluster 名稱 → 新組合（名稱沿用，使用者依名稱找得到）。</summary>
    public static IReadOnlyList<FormulaHybridDefinition> Definitions { get; } = new FormulaHybridDefinition[]
    {
        Custom("Mandelbulb + Menger", "Mandelbulb (Power 8) and Menger Sponge alternate once each / Mandelbulb（Power 8）與 Menger Sponge 輪流各 1 次", ("mandelbulb", new() { ["power"] = "8" }), ("menger_sponge", new())),
        Custom("Mandelbox + Sierpinski3D", "Mandelbox (Scale -2) and Sierpinski 3D alternate once each / Mandelbox（Scale -2）與 Sierpinski 3D 輪流各 1 次", ("mandelbox", new() { ["mandelbox_scale"] = "-2" }), ("sierpinski3d", new())),
        Custom("Quaternion3D + Menger", "Quaternion 3D and Menger Sponge alternate once each / Quaternion 3D 與 Menger Sponge 輪流各 1 次", ("quaternion3d", new()), ("menger_sponge", new())),
        Custom("Amazing Surf + Menger", "Amazing Surf (rotation 15/25/10°) and Menger Sponge alternate once each / Amazing Surf（旋轉 15／25／10 度）與 Menger Sponge 輪流各 1 次", ("amazing_surf", new() { ["transf_rotation"] = "15 25 10" }), ("menger_sponge", new())),
        Custom("Mandelbulb + Amazing Surf", "Mandelbulb (Power 8) and Amazing Surf (rotation 15/25/10°) alternate once each / Mandelbulb（Power 8）與 Amazing Surf（旋轉 15／25／10 度）輪流各 1 次", ("mandelbulb", new() { ["power"] = "8" }), ("amazing_surf", new() { ["transf_rotation"] = "15 25 10" })),
        Example("Mandelbox + Mandelbulb Power2", "Hybrid 1.fract"),
        Example("Mandelbulb Power2 + Kaleidoscopic IFS", "hybrid23.fract"),
        Example("Mandelbox + Box Fold Bulb Pow2", "hybrid005.fract"),
        Example("Quaternion + Menger (Official)", "hybrid14.fract", ("formula_iterations_1", "1"), ("formula_iterations_2", "1")),
        Example("Mandelbox + Menger + Mandelbulb Power2", "hybrid002.fract"),
        Thumbnail("Menger + Abs Add Conditional", "transf_abs_add_conditional.fract"),
        Thumbnail("Menger 4D + Abs Add Multi 4D", "transf_abs_add_multi4d.fract"),
        Thumbnail("Menger Mod1 + Add Constant Mod1", "transf_add_constant_mod1.fract"),
        Thumbnail("Menger Cross KIFS + Diagonal Fold", "transf_diagonal_fold.fract"),
    };

    static FormulaHybridDefinition Custom(string name, string notes, params (string Formula, Dictionary<string, string> Values)[] slots) =>
        new(name, "CUSTOM", notes + ". Official Hybrid mode, 250 iterations. / 原版 Hybrid 模式、迭代 250。", _ =>
        {
            var d = new FractDocument(FractScenes.Header).Set("main_parameters", "hybrid_fractal_enable", "true");
            for (int i = 0; i < 9; i++) d = d.Set("main_parameters", "formula_" + (i + 1), i < slots.Length ? OfficialFormulaCatalog.Get(slots[i].Formula).Id.ToString(CultureInfo.InvariantCulture) : "0");
            for (int i = 0; i < slots.Length; i++)
                foreach (var pair in slots[i].Values) d = d.Set("fractal_" + (i + 1), pair.Key, pair.Value);
            return d;
        });

    static FormulaHybridDefinition Example(string name, string file, params (string Key, string Value)[] curated) =>
        new(name, "examples/" + file, "Formula part of official example " + file + " / 原版範例 " + file + " 的公式部分" + (curated.Length == 0 ? "" : "; display adjustments kept from the old Cluster / 延續舊 Cluster 的展示修正: " + string.Join(", ", curated.Select(c => c.Key + "=" + c.Value))),
            vendor =>
            {
                var path = Directory.GetFiles(Path.Combine(vendor, "deploy", "share", "mandelbulber2", "examples"), file, SearchOption.AllDirectories).Single();
                var d = FractDocument.Read(path);
                foreach (var (key, value) in curated) d = d.Set("main_parameters", key, value);
                return d;
            });

    static FormulaHybridDefinition Thumbnail(string name, string file) =>
        new(name, "formula/img/" + file, "Formula part of official thumbnail scene formula/img/" + file + " / 原版公式縮圖場景 formula/img/" + file + " 的公式部分", vendor => FractDocument.Read(Path.Combine(vendor, "formula", "img", file)));

    /// <summary>範例檔常留著公式不會讀的參數（例如另一個公式用過的 IFS／generalized fold 設定）。這些參數不在該公式的原版 UI，
    /// 也不在它的參數相依清單（registry parameterDependencies）中，對這個公式沒有作用；組合 Cluster 只是展示組合，改回原版預設，
    /// 讓匯出器能用公式元件表示。在相依清單中的參數保留（匯出器會退回 Official Formula Source，Make 會拒絕）。</summary>
    static FractDocument DropInactive(FractDocument document, out List<string> dropped)
    {
        dropped = new List<string>();
        for (int i = 1; i <= 9; i++)
        {
            var raw = document.Find("main_parameters", "formula_" + i)?.Value;
            if (raw is null || !int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || OfficialFormulaCatalog.Find(id) is not { } d) continue;
            var deps = new HashSet<string>(Mandelhopper.OfficialCore.OfficialGpuSources.ParameterDependencies(id), StringComparer.Ordinal);
            foreach (var e in document.Entries.Where(e => e.Section == "fractal_" + i).ToArray())
            {
                if (e.Key == "formula_code" || d.Inputs.Any(x => x.Key == e.Key) || deps.Contains(e.Key) && e.Key != "info") continue;
                if (FractSchema.Default("fractal_" + i, e.Key) is not { } value || value == e.Value) continue;
                document = document.Set("fractal_" + i, e.Key, value);
                dropped.Add("fractal_" + i + "/" + e.Key);
            }
        }
        return document;
    }

    /// <summary>組合的原版參數：先讓匯入器正規化（舊版檔名稱轉換），再以正規化後的參數去掉公式不會讀的值。</summary>
    internal static FractDocument Document(FormulaHybridDefinition definition, string vendor, out List<string> dropped)
    {
        var first = FractScenes.Read(definition.Document(vendor), "", true);
        var normalized = new FractDocument(FractScenes.Header);
        foreach (var p in first.Model!.Parameters) normalized = normalized.Set(p.Section, p.Key, p.Value);
        return DropInactive(normalized, out dropped);
    }

    /// <summary>專用建構器（FormulaHybridClusterBuilder）：只建用到的欄位、露出可調輸入、依欄位分區塊排版。</summary>
    public static GH_Cluster Make(FormulaHybridDefinition definition, string vendor)
    {
        var document = Document(definition, vendor, out var dropped);
        var cluster = FormulaHybridClusterBuilder.Build(document, definition.Name);
        cluster.Description = "Official formula components combined in Nine Slot Hybrid. Exposed inputs keep the combination's values when unconnected. " + definition.Notes + " (source / 來源: " + definition.Source + ")" + (dropped.Count == 0 ? "" : "; parameters these formulas do not read were reset to defaults / 來源檔中這些公式不會讀的參數改回預設: " + string.Join(", ", dropped));
        return cluster;
    }

    /// <summary>驗證基準：以 GH 匯出器建立同一個組合（舊做法，所有欄位設定都接控制項）。</summary>
    public static GH_Cluster MakeReference(FormulaHybridDefinition definition, string vendor)
    {
        var document = Document(definition, vendor, out var dropped);
        var scene = FractScenes.Read(document, "", true);
        if (scene.Field is null) throw new InvalidOperationException(definition.Name + ": scene has no Field / 場景沒有 Field");
        var canvas = new FractGraphCanvas { AllowRgb8 = true };
        var builder = new FractGraphBuilder(canvas, scene);
        var field = builder.Field(scene.Field.Root);
        int formulas = canvas.Document.Objects.OfType<OfficialFormulaComponent>().Count();
        if (formulas < 2) throw new InvalidOperationException($"{definition.Name}: produced only {formulas} formula components, not a multi-formula combination / 只產生 {formulas} 個公式元件，不是多公式組合（{string.Join("、", canvas.Document.Objects.OfType<GH_Component>().Select(c => c.GetType().Name).Distinct())}；{string.Join("；", canvas.Notes)}）");
        if (canvas.Document.Objects.OfType<OfficialFormulaSourceComponent>().Any()) throw new InvalidOperationException(definition.Name + ": some parameters are not on the official formula UI (still Official Formula Source) / 有參數不在原版公式 UI 上（仍是 Official Formula Source）");
        canvas.SolveData();
        var top = field.Attributes.GetTopLevel.DocObject;
        var output = new GH_ClusterOutputHook { Name = "Field", NickName = "F", Description = "Shared-orbit Field from official formula components." };
        output.CreateAttributes();
        output.Attributes.Pivot = new PointF(top.Attributes.Pivot.X + 460, top.Attributes.Pivot.Y);
        canvas.Document.AddObject(output, false);
        output.AddSource(field);
        canvas.Document.Enabled = true;
        var cluster = new GH_Cluster();
        cluster.CreateAttributes();
        cluster.CreateFromDocument(canvas.Document);
        cluster.Name = definition.Name; cluster.NickName = definition.Name;
        cluster.Description = "Official formula components combined in Nine Slot Hybrid. " + definition.Notes + " (source / 來源: " + definition.Source + ")" + (dropped.Count == 0 ? "" : "; parameters these formulas do not read were reset to defaults / 來源檔中這些公式不會讀的參數改回預設: " + string.Join(", ", dropped));
        if (cluster.Params.Output.Count != 1) throw new InvalidOperationException(definition.Name + ": Cluster output is not a single Field / Cluster 輸出不是一個 Field");
        return cluster;
    }

    public static IReadOnlyList<string> Export(string directory, string vendor)
    {
        directory = Path.GetFullPath(directory); Directory.CreateDirectory(directory);
        var paths = new List<string>();
        foreach (var definition in Definitions)
        {
            string path = Path.Combine(directory, definition.Name + ".ghuser");
            if (File.Exists(path)) throw new IOException("UserObject already exists / UserObject 已存在: " + path);
            var cluster = Make(definition, vendor);
            var user = new GH_UserObject { Description = new GH_InstanceDescription(cluster.Name, cluster.NickName, cluster.Description, "Mandelhopper", SubCategory), Exposure = GH_Exposure.primary, BaseGuid = cluster.ComponentGuid, Path = path };
            user.SetDataFromObject(cluster);
            if (global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForKey("02 Clusters|" + cluster.Name) is { } icon) { cluster.SetIconOverride(icon); user.SetDataFromObject(cluster); user.Icon = icon; }
            if (!user.SaveToFile()) throw new IOException("UserObject write failed / UserObject 寫入失敗: " + path);
            var loaded = new GH_UserObject(path); loaded.ReadFromFile();
            if (loaded.InstantiateObject() is not GH_Cluster restored || restored.Params.Output.Count != 1) throw new IOException("UserObject read-back failed / UserObject 讀回失敗: " + path);
            paths.Add(path);
        }
        return paths;
    }
}
