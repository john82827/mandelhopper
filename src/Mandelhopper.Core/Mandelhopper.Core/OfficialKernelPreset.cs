// SPDX-License-Identifier: GPL-3.0-or-later
// 給原版 kernel 的 Preset 前處理（Ray March Preview 的 Engine=Auto）：GH 的 Capture Preset 含有 Mandelhopper 引擎自己的設定，
// 原版場景沒有對應。只影響效能、取樣或 Rhino 顯示的項目換成原版的等效值並回報；會改變場景意義的項目（GI、陰影距離…）不動，
// 由合成函式照常拒絕並說明原因。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mandelhopper.Core;

public static class OfficialKernelPreset
{
    /// <summary>背景的 Viewport Alpha（0 透明～1 不透明）；沒有背景設定時為不透明。</summary>
    public static double BackgroundOpacity(CapturePreset? preset) => Math.Clamp(preset?.Background?.Alpha ?? 1.0, 0, 1);

    /// <summary>march 先與公式預設合併（部分覆寫）並以視窗距離解析自動距離；notes 回傳換掉的項目（顯示在 Status）。</summary>
    public static CapturePreset Prepare(FieldGraph field, CapturePreset preset, double viewportDistance, out List<string> notes)
    {
        notes = new List<string>();
        var march = FieldMarchProfile.Resolve(field, preset.March);
        if (march.Distance == 0 && viewportDistance > 0) march = march with { Distance = viewportDistance };
        var p = preset with { March = march };
        if (p.MatchDisplayMode) { p = p with { MatchDisplayMode = false }; notes.Add("⟦Match Display Mode not applied‖Match Display Mode 不套用⟧"); }
        // Shadow Distance 是 Mandelhopper 陰影光線的長度上限（原版陰影一律追到光源或最大視距）：原版路徑不套用
        if (p.Lighting is { ShadowDistance: not 0 } light) { p = p with { Lighting = light with { ShadowDistance = 0 } }; notes.Add("⟦Shadow Distance not applied (official shadows have no length limit)‖Shadow Distance 不套用（原版陰影沒有長度上限）⟧"); }
        // 背景的 Viewport Alpha 是 Rhino 視窗合成的透明度，不是原版場景參數（原版 alpha_enabled 只是存圖設定）：
        // 由原版視窗預覽以原版的 alpha 通道合成（BackgroundOpacity），參數表一律以不透明背景合成
        if (p.Background is { } bg && bg.Alpha != 1) p = p with { Background = bg with { Alpha = 1 } };
        if (p.Fog is { } fog)
        {
            var f = fog;
            if (f.LightingSampleStride != 1) { f = f with { LightingSampleStride = 1 }; notes.Add("⟦Fog lighting sample stride set to official per-step sampling‖霧的光照取樣間隔改為原版逐點⟧"); }
            if (f.ShadowStepScale != 1 || f.ShadowMaxSteps != 0) { f = f with { ShadowStepScale = 1, ShadowMaxSteps = 0 }; notes.Add("⟦Fog shadow budget set to official‖霧的陰影預算改為原版⟧"); }
            if (f.Clouds is { } clouds && clouds.Lighting is { } cl && (cl.ShadowStepScale != 1 || cl.ShadowMaxSteps != 0))
            { f = f with { Clouds = clouds with { Lighting = cl with { ShadowStepScale = 1, ShadowMaxSteps = 0 } } }; notes.Add("⟦Cloud shadow budget set to official‖雲的陰影預算改為原版⟧"); }
            p = p with { Fog = f };
        }
        // 原版材質 Perlin 與雲共用 clouds_random_seed；雲關閉時雲的種子沒有作用 → 設成材質 Perlin 的種子
        if (p.Fog is { } fog2 && p.Material is { } mat)
        {
            var seeds = mat.EffectivePerlinLayers.Where(l => l.Enabled).Select(l => l.Seed).Distinct().ToArray();
            var clouds = fog2.Clouds ?? new CloudsControls();
            var field2 = clouds.Field ?? new CloudFieldControls();
            if (seeds.Length == 1 && !field2.Enabled && field2.Seed != seeds[0])
            {
                p = p with { Fog = fog2 with { Clouds = clouds with { Field = field2 with { Seed = seeds[0] } } } };
                notes.Add("⟦Clouds off; the cloud seed uses the material Perlin seed‖雲關閉，雲的種子改為材質 Perlin 的種子⟧");
            }
        }
        if (p.AuxiliaryLights is { } aux && aux.Lights.Any(l => l.Type == AuxiliaryLightType.Beam && l.BeamSamples != 1))
        {
            var lights = aux.Lights.Select(l => l.Type == AuxiliaryLightType.Beam && l.BeamSamples != 1 ? l with { BeamSamples = 1 } : l).ToArray();
            p = p with { AuxiliaryLights = new AuxiliaryLightingControls(lights) { RandomDistribution = aux.RandomDistribution } };
            notes.Add("⟦Beam lights use official single sampling‖Beam 光源改為原版單一取樣⟧");
        }
        // 輔助光源的原版編號重複（或與主光源的 1 號重複）：後面的改成下一個沒人用的編號（編號只是原版的光源名稱，不影響畫面）
        if (p.AuxiliaryLights is { } aux2 && aux2.Lights.Any(l => l.OfficialIndex > 0))
        {
            var taken = new HashSet<int>(aux2.Lights.Where(l => l.OfficialIndex > 0).Select(l => l.OfficialIndex));
            if ((p.Lighting ?? new LightingControls()).Enabled) taken.Add(1);
            var used = new HashSet<int>();
            if ((p.Lighting ?? new LightingControls()).Enabled) used.Add(1);
            int next = 2; bool changed = false;
            var lights = aux2.Lights.Select(l =>
            {
                if (l.OfficialIndex <= 0 || used.Add(l.OfficialIndex)) return l;
                while (taken.Contains(next) || used.Contains(next)) next++;
                used.Add(next); changed = true; return l with { OfficialIndex = next };
            }).ToArray();
            if (changed) { p = p with { AuxiliaryLights = new AuxiliaryLightingControls(lights) { RandomDistribution = aux2.RandomDistribution } }; notes.Add("⟦Duplicate official auxiliary light numbers moved to the next free number‖重複的輔助光源原版編號改成下一個空號⟧"); }
        }
        // 舊的 Surface Texture（一組貼圖座標給所有通道）＝原版材質的貼圖通道：材質沒有同類型的貼圖圖層時轉過去
        if (p.Texture is { } tx && (tx.ColorEnabled || tx.LuminosityEnabled || tx.DiffusionEnabled || tx.RoughnessEnabled || tx.NormalMapEnabled || tx.ReflectanceEnabled || tx.DisplacementEnabled))
        {
            var baseMaterial = p.Material ?? new MaterialControls();
            TextureLayerControls Layer(TextureLayerType type, double amount, string path) => new(type, true, amount, path, tx.Mapping, tx.EffectiveCenter, tx.EffectiveScale, tx.EffectiveRotationDegrees);
            var layers = new List<TextureLayerControls>();
            if (tx.ColorEnabled) layers.Add(Layer(TextureLayerType.Color, tx.ColorIntensity, tx.ColorPath));
            if (tx.LuminosityEnabled) layers.Add(Layer(TextureLayerType.Luminosity, tx.LuminosityIntensity, tx.LuminosityPath));
            if (tx.DiffusionEnabled) layers.Add(Layer(TextureLayerType.Diffusion, tx.DiffusionIntensity, tx.DiffusionPath));
            if (tx.RoughnessEnabled) layers.Add(Layer(TextureLayerType.Roughness, tx.RoughnessIntensity, tx.RoughnessPath));
            if (tx.NormalMapEnabled) layers.Add(Layer(TextureLayerType.NormalMap, tx.NormalMapHeight, tx.NormalMapPath) with { FromBumpmap = tx.NormalMapFromBumpmap, InvertGreen = tx.NormalMapInvertGreen });
            if (tx.ReflectanceEnabled) layers.Add(Layer(TextureLayerType.Reflectance, tx.ReflectanceIntensity, tx.ReflectancePath));
            if (tx.DisplacementEnabled) layers.Add(Layer(TextureLayerType.Displacement, tx.DisplacementHeight, tx.DisplacementPath));
            var existing = baseMaterial.TextureLayers ?? Array.Empty<TextureLayerControls>();
            if (!existing.Any(e => e.Enabled && layers.Any(l => l.Type == e.Type)))
            {
                p = p with { Texture = null, Material = baseMaterial with { TextureLayers = existing.Where(e => !layers.Any(l => l.Type == e.Type)).Concat(layers).ToArray() } };
                notes.Add("⟦Surface Texture converted to official material texture channels‖Surface Texture 轉成原版材質貼圖通道⟧");
            }
        }
        // 透明材質的 Mandelhopper 品質設定：原版只有 Q2 光學路徑、沒有每材質取樣與內部取樣上限（共用 max_raymarching_steps）
        if (p.Material is { } material)
        {
            var glassNotes = new SortedSet<string>(StringComparer.Ordinal);
            // 原版一個材質只有一組碎形著色（coloring_speed／palette_offset／演算法），各通道漸層只有自己的顏色：
            // 開啟的通道漸層統一用 Surface 漸層（沒有就用第一個開啟的）的速度／偏移／來源
            MaterialControls Gradients(MaterialControls m)
            {
                var on = m.EffectiveGradientLayers.Where(l => l.Enabled).ToArray();
                if (on.Length < 2) return m;
                var f = on.FirstOrDefault(l => l.Type == MaterialGradientChannel.Surface) ?? on[0];
                GradientLayerControls Same(GradientLayerControls l)
                {
                    if (!l.Enabled || ReferenceEquals(l, f)) return l;
                    var u = l with { Speed = f.Speed, PaletteOffset = f.PaletteOffset, Source = f.Source, Extra = f.Extra };
                    if (u != l) glassNotes.Add("⟦Channel gradients use the Surface gradient's speed/offset/source (official shares one set)‖各通道漸層改用 Surface 漸層的著色速度／偏移／來源（原版共用一組）⟧");
                    return u;
                }
                m = m with { GradientLayers = m.GradientLayers?.Select(Same).ToArray() };
                if (m.Transmission is { ColorGradient: { } tg }) m = m with { Transmission = m.Transmission with { ColorGradient = Same(tg) } };
                return m;
            }
            MaterialControls Glass(MaterialControls m)
            {
                m = Gradients(m);
                if (m.Transmission is not { } t) return m;
                if (t.Quality != 2) { t = t with { Quality = 2 }; glassNotes.Add("⟦Transparent material uses the official optical path (Q2)‖透明材質改用原版光學路徑（Q2）⟧"); }
                if (t.Sampling is { Enabled: true }) { t = t with { Sampling = t.Sampling with { Enabled = false } }; glassNotes.Add("⟦Transparent material sampling is handled by official Monte Carlo‖透明材質的取樣改由原版 Monte Carlo 負責⟧"); }
                if (t.InteriorMedium is { MaximumSamples: not 0 } medium) { t = t with { InteriorMedium = medium with { MaximumSamples = 0 } }; glassNotes.Add("⟦Interior sample limit set to official (shared maximum steps)‖內部取樣上限改為原版（共用最大步數）⟧"); }
                return m with { Transmission = t };
            }
            var glass = Glass(material);
            if (glass.SceneMaterials is { } table) glass = glass with { SceneMaterials = table with { Entries = table.Entries.Select(e => e with { Material = Glass(e.Material) }).ToArray() } };
            if (glassNotes.Count > 0) { p = p with { Material = glass }; notes.AddRange(glassNotes); }
        }
        return p;
    }
}
