// SPDX-License-Identifier: GPL-3.0-or-later
// Preset-side patches (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase D). Capture Preset assembles the renderer
// settings components' Controls (records of exactly their inputs); their upstream values are written by the same
// code the Writer uses (FractNative.WritePreset), so the two never disagree. Keys a Field component already wrote
// (formula_material_id from Orbit Material ID) are left to it.
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mandelhopper.Core;

public static class OfficialPresetPatches
{
    const string Main = "main_parameters";

    /// <summary>The preset's upstream values; <paramref name="field"/> is the scene Field the preset renders (material
    /// bindings), <paramref name="fieldPatch"/> its patch.</summary>
    public static OfficialParameterPatch FromPreset(CapturePreset preset, FieldGraph field, OfficialParameterPatch? fieldPatch)
    {
        ArgumentNullException.ThrowIfNull(preset); ArgumentNullException.ThrowIfNull(field);
        var patch = OfficialParameterPatch.Empty;
        try
        {
            preset = Fold(preset, ref patch);
            if (!patch.Expressible) return patch;
            FractNative.WritePreset(preset, field, (key, value) =>
            {
                // application / UI settings (alpha channel, image format ...) are not part of the scene's parameter table
                if (FractSchema.Spec(Main, key) is { StorageClass: not "paramStandard" }) return;
                // an empty texture path means "no file": upstream keeps its built-in default path, which is unused while disabled
                if (value is string { Length: 0 } && key.Contains("file", StringComparison.Ordinal)) return;
                // upstream's own built-in texture ($SHARED_DIR/textures/x.jpg), resolved by the import against some shared folder.
                // 只有預設參數表本來就有的欄位才能略過（mat1 與其他固定參數）；光源與第 2 個以後的材質是動態容器，
                // 預設表沒有這些欄位，略過會讓原版拿不到貼圖（例如 light types 的投影光 water_caustics、menger v7 的地面材質）
                if (value is string path && !(OfficialParameterTable.IsDynamic(Main, key) && !key.StartsWith("mat1_", StringComparison.Ordinal))
                    && FractSchema.Spec(Main, key)?.Default is { } builtIn && builtIn.StartsWith("$SHARED_DIR/textures/", StringComparison.Ordinal)
                    && path.Replace(System.IO.Path.DirectorySeparatorChar, '/').EndsWith("/textures/" + builtIn["$SHARED_DIR/textures/".Length..], StringComparison.OrdinalIgnoreCase)) return;
                string owner = OfficialParameterOwnership.OwnerOf(Main, key) ?? throw new InvalidOperationException("⟦No owning component‖沒有負責元件⟧: " + key);
                if (owner != OfficialParameterOwnership.CapturePreset)
                {
                    if (fieldPatch?.Entries.Any(e => e.Section == Main && e.Key == key) == true) return;
                    patch = patch.Main(owner, key, value);
                }
                else patch = patch.Main(OfficialParameterOwnership.CapturePreset + "/" + Group(key), key, value);
            }, (key, why) => patch = patch.Block(OfficialParameterOwnership.CapturePreset + "/" + Group(key), key + "：" + why));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or NotSupportedException or FormatException or System.IO.InvalidDataException or OverflowException)
        {
            patch = patch.Block(OfficialParameterOwnership.CapturePreset, e.Message);
        }
        // Boolean-mode operands without an Orbit Material ID render with the base material: upstream needs it per slot
        if (fieldPatch?.Entries.Any(e => e.Key == "boolean_operators" && e.Value == "true") == true)
        {
            int baseId = preset.Material?.SceneMaterials?.BaseId ?? 1;
            for (int k = 1; k <= 9; k++)
                if (fieldPatch.Entries.Any(e => e.Section == Main && e.Key == "fractal_enable_" + k && e.Value == "true") && !fieldPatch.Entries.Any(e => e.Key == "formula_material_id_" + k))
                    patch = patch.Main(OfficialParameterOwnership.Boolean, "formula_material_id_" + k, baseId);
        }
        return patch;
    }

    /// <summary>原版漸層是循環色盤：位置 1 固定是第一色（位置以 1/10000 為單位）。GH 漸層在位置 1 放了不同的顏色時，
    /// 把它移到 0.9999，只有最後 0.01% 的色段與 Mandelhopper 引擎不同（使用者 2026-11-26 回報的場景）。</summary>
    internal static MaterialGradientControls Cyclic(MaterialGradientControls g)
    {
        var p = g.Positions; var c = g.Colors;
        if (p.Length < 2 || p[^1] < 1) return g;
        static string Rgb(Vector4d v) => string.Concat(new[] { v.X, v.Y, v.Z }.Select(x => ((byte)Math.Round(Math.Clamp(x, 0, 1) * 255)).ToString("x2")));
        if (Rgb(c[^1]) == Rgb(c[0]) || p[^2] >= 0.9999) return g;
        var positions = p.ToArray(); positions[^1] = 0.9999;
        return new MaterialGradientControls(g.Channel, g.Enabled, c.ToArray(), positions);
    }

    /// <summary>The Material component takes one gradient layer per channel and one Perlin layer per channel (the GH
    /// exporter splits the official material that way). Upstream has one fractal colouring and one Perlin field per
    /// material: layers that share them fold back into the official form; layers that differ have no upstream form.</summary>
    static CapturePreset Fold(CapturePreset preset, ref OfficialParameterPatch patch)
    {
        if (preset.Material is not { } baseMaterial) return preset;
        const string owner = OfficialParameterOwnership.CapturePreset + "/Material";
        string? reason = null;
        (MaterialControls, ColoringControls?) One(MaterialControls m, ColoringControls? coloring, string label)
        {
            var g = m.EffectiveGradientLayers;
            if (g.Length > 0)
            {
                // 關閉的圖層＝原版該通道不用漸層（*_gradient_enable false），它的速度／偏移／來源沒有作用，不參與比對
                var on = g.Where(l => l.Enabled).ToArray();
                var f = on.FirstOrDefault() ?? g[0];
                string Shared(GradientLayerControls l) => System.Text.Json.JsonSerializer.Serialize(new { l.Speed, l.PaletteOffset, l.EffectiveSource, l.EffectiveExtra });
                if (on.Any(l => Shared(l) != Shared(f)) || g.Select(l => l.Type).Distinct().Count() != g.Length)
                    reason ??= label + "⟦: enabled channel gradient layers use different coloring settings (speed/offset/source); an official material has only one fractal coloring‖開啟的各通道漸層圖層著色設定（速度／偏移／來源）不同；原版一個材質只有一組碎形著色⟧";
                else
                {
                    coloring = new ColoringControls(on.Length > 0, f.Speed, f.PaletteOffset, f.EffectiveSource, g.Select(l => Cyclic(l.EffectiveGradient)).ToArray(), f.EffectiveExtra);
                    m = m with { GradientLayers = null, Transmission = m.Transmission is { } t ? t with { ColorGradient = null } : null };
                }
            }
            var p = m.EffectivePerlinLayers;
            if (p.Length > 0)
            {
                // 同上：關閉的 Perlin 圖層＝原版該通道關閉，雜訊場設定不參與比對
                var on = p.Where(l => l.Enabled).ToArray();
                var f = on.FirstOrDefault() ?? p[0];
                string Field(PerlinLayerControls l) => System.Text.Json.JsonSerializer.Serialize(new { l.Seed, l.Octaves, l.Period, l.PositionOffset, l.RotationDegrees, l.ValueOffset, l.Absolute });
                if (on.Any(l => Field(l) != Field(f)) || p.Select(l => l.Type).Distinct().Count() != p.Length)
                    reason ??= label + "⟦: enabled channel Perlin layers use different noise fields; an official material has only one Perlin noise field‖開啟的各通道 Perlin 圖層雜訊場設定不同；原版一個材質只有一個 Perlin 雜訊場⟧";
                else
                {
                    PerlinNoiseChannelControls? Channel(PerlinLayerType type) => p.FirstOrDefault(l => l.Type == type)?.Channel;
                    m = m with { PerlinLayers = null, PerlinNoise = new PerlinNoiseControls(new PerlinNoiseFieldControls(on.Length > 0, f.Seed, f.Octaves, f.Period, f.PositionOffset, f.RotationDegrees, f.ValueOffset, f.Absolute),
                        Channel(PerlinLayerType.Surface), Channel(PerlinLayerType.Luminosity), Channel(PerlinLayerType.Displacement), Channel(PerlinLayerType.Reflectance)) };
                }
            }
            return (m, coloring);
        }
        var (folded, coloring) = One(baseMaterial with { SceneMaterials = null }, preset.Coloring, "⟦Base material‖基本材質⟧");
        SceneMaterialControls? table = null;
        if (baseMaterial.SceneMaterials is { } scene)
            table = scene with { Entries = scene.Entries.Select(e => { var (em, ec) = One(e.Material, e.Coloring ?? preset.Coloring, "⟦Material‖材質⟧ " + e.Id); return e with { Material = em, Coloring = ec }; }).ToArray() };
        if (reason is not null) { patch = patch.Block(owner, reason); return preset; }
        return preset with { Material = folded with { SceneMaterials = table }, Coloring = coloring };
    }

    /// <summary>Settings group of a key (the GH component family that owns it), for reports.</summary>
    public static string Group(string key) => key switch
    {
        _ when Regex.IsMatch(key, "^mat[0-9]+_") => "Material",
        _ when key.StartsWith("light1_", StringComparison.Ordinal) || key == "fill_light_color" || key.Contains("orbit_trap_light", StringComparison.Ordinal) => "Lighting",
        _ when Regex.IsMatch(key, "^light[0-9]+_") || key.StartsWith("random_lights_", StringComparison.Ordinal) || key.StartsWith("aux_light", StringComparison.Ordinal) => "Auxiliary Lights",
        _ when key.StartsWith("ambient_occlusion", StringComparison.Ordinal) || key.StartsWith("SSAO", StringComparison.Ordinal) || key.StartsWith("ao_", StringComparison.Ordinal) || key == "file_lightmap" => "Ambient Occlusion",
        _ when key.Contains("background", StringComparison.Ordinal) => "Background",
        _ when key.StartsWith("env_", StringComparison.Ordinal) || key == "file_envmap" => "Environment",
        _ when key.Contains("fog", StringComparison.Ordinal) || key.StartsWith("volumetric", StringComparison.Ordinal) => "Fog",
        _ when key.StartsWith("DOF", StringComparison.Ordinal) || key.StartsWith("antialiasing", StringComparison.Ordinal) || key.StartsWith("MC_", StringComparison.Ordinal)
            || key is "perspective_type" or "fov" or "legacy_coordinate_system" || key.StartsWith("monte_carlo", StringComparison.Ordinal) => "Camera Effects",
        _ when key is "brightness" or "contrast" or "gamma" or "hdr" or "saturation" || key.StartsWith("glow", StringComparison.Ordinal) || key.StartsWith("hdr_blur", StringComparison.Ordinal) || key.StartsWith("post_", StringComparison.Ordinal) => "Effects",
        _ => "March"
    };
}
