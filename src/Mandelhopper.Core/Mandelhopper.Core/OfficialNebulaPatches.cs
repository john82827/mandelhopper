// SPDX-License-Identifier: GPL-3.0-or-later
// Nebula Settings → 原版 nebula 參數（FractScenes 匯入 nebula_mode 的反向）：Nebula Capture 的 Engine=Auto 用原版
// cOpenClEngineRenderNebula 出圖時寫進原版參數表。
using System;
using System.Globalization;

namespace Mandelhopper.Core;

public static class OfficialNebulaPatches
{
    /// <summary>table 加上 nebula_mode 與 Nebula Settings 的原版參數。種子（Seed）原版沒有對應（原版每次用亂數）。</summary>
    public static OfficialParameterTable Apply(OfficialParameterTable table, NebulaControls nebula)
    {
        ArgumentNullException.ThrowIfNull(table); ArgumentNullException.ThrowIfNull(nebula);
        nebula.Validate();
        static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        static string V(Vector4d v) => F(v.X) + " " + F(v.Y) + " " + F(v.Z);
        static string B(bool v) => v ? "true" : "false";
        const string m = "main_parameters";
        // 匯入時 limits 關閉的場景用 ±2 的範圍：同樣的範圍寫回 limits 關閉
        bool limits = nebula.EffectiveMin != new Vector4d(-2, -2, -2) || nebula.EffectiveMax != new Vector4d(2, 2, 2);
        var t = table.SetOrAdd(m, "nebula_mode", "true")
            .SetOrAdd(m, "nebula_samples_per_pixel", nebula.SamplesPerPixel.ToString(CultureInfo.InvariantCulture))
            .SetOrAdd(m, "nebula_min_iteration", nebula.MinimumIteration.ToString(CultureInfo.InvariantCulture))
            .SetOrAdd(m, "nebula_inner_enabled", B(nebula.Inner)).SetOrAdd(m, "nebula_outer_enabled", B(nebula.Outer))
            .SetOrAdd(m, "limits_enabled", B(limits));
        if (limits) t = t.SetOrAdd(m, "limit_min", V(nebula.EffectiveMin)).SetOrAdd(m, "limit_max", V(nebula.EffectiveMax));
        var grid = nebula.EffectiveGrid;
        t = t.SetOrAdd(m, "nebula_grid_domain_enabled", B(nebula.GridDomain))
            .SetOrAdd(m, "nebula_x_grid_size", F(grid.X)).SetOrAdd(m, "nebula_y_grid_size", F(grid.Y)).SetOrAdd(m, "nebula_z_grid_size", F(grid.Z))
            .SetOrAdd(m, "nebula_color_mixing", ((int)nebula.ColorMix).ToString(CultureInfo.InvariantCulture))
            .SetOrAdd(m, "nebula_brightness", F(nebula.Brightness)).SetOrAdd(m, "gamma", F(nebula.Gamma))
            .SetOrAdd(m, "nebula_constant_brightness", B(nebula.ConstantBrightness));
        var gradients = nebula.Gradients;
        string[] prefixes = { "x_axis", "y_axis", "z_axis", "iterations" };
        for (int i = 0; i < 4; i++)
            t = t.SetOrAdd(m, "nebula_" + prefixes[i] + "_colors", FractNative.Gradient(OfficialPresetPatches.Cyclic(gradients[i])))
                .SetOrAdd(m, "nebula_" + prefixes[i] + "_colors_enabled", B(gradients[i].Enabled));
        return t;
    }
}
