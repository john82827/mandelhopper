// SPDX-License-Identifier: GPL-3.0-or-later
// Which component owns which upstream parameters (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md 3.2). A key belongs to
// at most one owner; OfficialParameterPatch.Set refuses keys outside the writer's range. Extended phase by phase
// (C: Field side, D: Preset side) in order of frequency in the 742 examples.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mandelhopper.Core;

public static class OfficialParameterOwnership
{
    public const string FormulaSource = "Official Formula Source";
    public const string NineSlots = "Nine Slot Hybrid";
    public const string GlobalFolds = "Global Orbit Folds";
    public const string DistanceModes = "Orbit Distance Modes";
    public const string LinearDeOffset = "Final Linear DE Offset";
    public const string SeedRepeat = "Seed Repeat";
    public const string DeltaPrecision = "Final Delta Precision";
    public const string SceneLimits = "Scene Limits";
    public const string ScenePlacement = "Scene Placement";
    public const string Boolean = "Boolean";
    public const string OrbitMaterial = "Orbit Material ID";
    public const string ScenePrimitive = "Scene Primitive";
    /// <summary>Phase D: every other main parameter belongs to the renderer settings that Capture Preset assembles
    /// (owners are written "Capture Preset/&lt;group&gt;", e.g. Capture Preset/Material, for reporting).</summary>
    public const string CapturePreset = "Capture Preset";
    /// <summary>Complete Field Repeat writes no key of its own: it has an upstream form only as a Boolean operand repeat.</summary>
    public const string CompleteRepeat = "Complete Field Repeat";

    const string Slot = "[1-9]";

    // owner -> (section pattern, key pattern), anchored
    static readonly (string Owner, Regex Section, Regex Key)[] rules = new (string, string, string)[]
    {
        (FormulaSource, "fractal_" + Slot, ".+"),
        (NineSlots, "main_parameters", "hybrid_fractal_enable|N|use_default_bailout|bailout|julia_mode|julia_c|fractal_constant_factor|initial_waxis|delta_DE_method|delta_DE_function|repeat_from"
            + "|(formula|fractal_enable|formula_iterations|formula_weight|formula_start_iteration|formula_stop_iteration|check_for_bailout|dont_add_c_constant)_" + Slot),
        (GlobalFolds, "main_parameters", "box_folding|box_folding_limit|box_folding_value|spherical_folding|spherical_folding_inner|spherical_folding_outer"),
        (DistanceModes, "main_parameters", "iteration_threshold_mode|interior_mode|slow_shading"),
        (LinearDeOffset, "main_parameters", "linear_DE_offset"),
        (SeedRepeat, "main_parameters", "repeat"),
        (DeltaPrecision, "main_parameters", "deltade_relative_delta"),
        (SceneLimits, "main_parameters", "limits_enabled|limit_min|limit_max"),
        (ScenePlacement, "main_parameters", "fractal_position|fractal_rotation"),
        (OrbitMaterial, "main_parameters", "formula_material_id"),
        (ScenePrimitive, "main_parameters", "primitive_[a-z]+_[1-9][0-9]*_[A-Za-z0-9_]+"),
        (Boolean, "main_parameters", "boolean_operators|(boolean_operator|smooth_de_combine_enable|smooth_de_combine_distance)_" + Slot
            + "|(formula_position|formula_rotation|formula_repeat|formula_scale|formula_maxiter|formula_material_id|julia_mode|julia_c|fractal_constant_factor|initial_waxis)_" + Slot),
    }.Select(r => (r.Item1, new Regex("^(" + r.Item2 + ")$", RegexOptions.CultureInvariant), new Regex("^(" + r.Item3 + ")$", RegexOptions.CultureInvariant))).ToArray();

    public static IEnumerable<string> Owners => rules.Select(r => r.Owner).Distinct().Append(CapturePreset);

    /// <summary>The owner of an upstream key, or null when no implemented component writes it yet.</summary>
    public static string? OwnerOf(string section, string key)
    {
        string? found = null;
        foreach (var r in rules)
            if (r.Section.IsMatch(section) && r.Key.IsMatch(key))
            {
                if (found is not null && found != r.Owner) throw new InvalidOperationException($"⟦Ownership overlap: {section}/{key} belongs to both {found} and {r.Owner}‖負責範圍重疊：{section}/{key} 同時屬於 {found} 與 {r.Owner}⟧");
                found = r.Owner;
            }
        return found ?? (section == "main_parameters" ? CapturePreset : null);
    }

    internal static void Require(string owner, string section, string key)
    {
        string? actual = OwnerOf(section, key);
        if (actual != owner.Split('/')[0]) throw new InvalidOperationException($"⟦{owner} does not own {section}/{key}‖{owner} 不負責 {section}/{key}⟧" + (actual is null ? " (⟦no owner assigned‖尚未指定負責元件⟧)" : " (⟦owned by‖屬於⟧ " + actual + ")"));
    }
}
