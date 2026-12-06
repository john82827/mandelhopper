// SPDX-License-Identifier: GPL-3.0-or-later
// Field-side parameter patches (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase C). Each function takes a
// component's own inputs (plus the node it built from exactly those inputs) and returns the upstream values
// it is responsible for. Raw official choices that the component receives (Official DE Method/Function, the
// official formula's named parameters, Check For Bailout) are written as given; nothing is inferred from
// the rendered result when the input exists.
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Orbit;
using Mandelhopper.OfficialCore;

namespace Mandelhopper.Core;

public static class OfficialFieldPatches
{
    /// <summary>Nine Slot Hybrid: slots (each carrying its Official Formula Source), shared iterations, Repeat From
    /// (1-based), Official DE Method (-1 = inherit Force Delta), Official DE Function, Official Hybrid and Use Default
    /// Bailout (-1 = automatic, 0 off, 1 on), and the node it built.</summary>
    public static OfficialParameterPatch NineSlots(IReadOnlyList<HybridOrbitSlot> slots, int repeatFrom, int method, int function, OrbitProgramFieldNode built, int officialHybrid = -1, int useDefaultBailout = -1)
    {
        ArgumentNullException.ThrowIfNull(slots); ArgumentNullException.ThrowIfNull(built);
        const string owner = OfficialParameterOwnership.NineSlots, source = OfficialParameterOwnership.FormulaSource;
        var patch = OfficialParameterPatch.Empty;
        if (slots.Count > 9) return patch.Block(owner, "⟦The official engine supports at most 9 slots‖原版最多 9 個欄位⟧");
        var header = built.Program.Steps.FirstOrDefault() as NineHybridHeaderStep;
        if (header is null) return patch.Block(owner, "⟦Output is not a nine-slot program‖輸出不是九欄位程式⟧");
        int n = built.Iteration.MaximumIterations;

        var active = new List<(int Index, HybridOrbitSlot Slot, OfficialKernelStep Kernel, bool Add)>();
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (!slot.Enabled) continue;
            var steps = slot.Program.Steps;
            var kernels = steps.OfType<OfficialKernelStep>().ToArray();
            var additions = steps.OfType<CPixelStep>().ToArray();
            if (kernels.Length != 1 || steps[0] is not OfficialKernelStep || additions.Length > 1 || steps.Any(s => s is not (OfficialKernelStep or CPixelStep))
                || additions.Any(c => c.Multiplier != new Vec4(1, 1, 1, 1)) || steps.Any(s => !s.Window.Enabled || s.Window.Start != 0 || s.Window.Stop < n))
                return patch.Block(source, $"⟦Slot {i + 1} is not a single official formula (plus optional unit C); custom Step combinations have no official parameter form‖欄位 {i + 1} 不是單一原版公式（加上可選的單位 C）；自訂 Step 組合沒有原版參數形式⟧");
            var k = kernels[0];
            if (k.SourceParameters is null || k.CoreContract != OfficialGpuSources.Contract || k.SourceHash != OfficialGpuSources.FormulaHash(k.FormulaId))
                return patch.Block(source, $"⟦Slot {i + 1} is missing official named parameters or its source version does not match‖欄位 {i + 1} 缺少原版具名參數或原始碼版本不符⟧");
            if (k.CustomCode is not null && CustomGpuFormula.Register(k.CustomCode).Id != k.FormulaId)
                return patch.Block(source, $"⟦Slot {i + 1} custom formula code does not match its identity‖欄位 {i + 1} 的自訂公式代碼與識別不符⟧");
            active.Add((i, slot, k, additions.Length == 1));
        }
        if (active.Count == 0) return patch.Block(owner, "⟦No enabled official formula slot‖沒有啟用的原版公式欄位⟧");

        // Hybrid uses one global Julia / constant multiplier / initial W (Boolean mode has per-slot values).
        var first = active[0].Slot.Iteration;
        if (active.Any(a => a.Slot.Iteration.Julia != first.Julia || a.Slot.Iteration.JuliaConstant != first.JuliaConstant
                || a.Slot.Iteration.ConstantMultiplier != first.ConstantMultiplier || a.Slot.Iteration.InitialW != first.InitialW))
            return patch.Block(owner, "⟦Official Hybrid has only one global Julia / constant multiplier / initial W, but the slots use different values‖原版 Hybrid 只有一組全域 Julia／常數倍率／初始 W，各欄位的值不同⟧");
        if (first.JuliaConstant.W != 0 || first.ConstantMultiplier.W != 1)
            return patch.Block(owner, "⟦The official Julia constant and constant multiplier have only XYZ; the W component cannot be expressed‖原版 Julia 常數與常數倍率只有 XYZ，W 分量無法表示⟧");

        bool required = active.Count > 1 || active[0].Slot.Start != 0 || active[0].Slot.Stop < n - 1 || repeatFrom > 1 || built.LinearDeOffset != 0;
        // Official Hybrid: automatic = only when the schedule needs it; on = upstream hybrid even for one formula (a
        // different official kernel); off is impossible when the schedule needs hybrid.
        if (officialHybrid == 0 && required) return patch.Block(owner, "⟦Official Hybrid is off, but the slot schedule (multiple formulas, start/stop, Repeat From or linear DE offset) needs Hybrid‖Official Hybrid 設為關閉，但欄位排程（多個公式、起訖、Repeat From 或 linear DE offset）需要 Hybrid⟧");
        bool hybrid = officialHybrid == 1 || required;
        patch = patch.Main(owner, "hybrid_fractal_enable", hybrid).Main(owner, "N", n);

        // Bailout: no "use default" input exists; the file form is kept when the value equals the formulas' default.
        // 自訂 OpenCL 公式（原版 cFractalCustom）的預設 bailout 是 100
        var defaults = active.Select(a => a.Kernel.CustomCode is null ? FractSchema.Formula(a.Kernel.FormulaId)?.DefaultBailout : 100.0).ToArray();
        bool matchesDefault = defaults.All(b => b is not null) && defaults.Max() == built.Iteration.Bailout;
        if (useDefaultBailout == 1 && !matchesDefault) return patch.Block(owner, "⟦Use Default Bailout is on, but bailout differs from the formula default‖Use Default Bailout 開啟，但 bailout 不等於公式預設值⟧");
        bool defaultBailout = useDefaultBailout < 0 ? matchesDefault : useDefaultBailout == 1;
        // With use_default_bailout upstream ignores the bailout value, so it keeps its default text.
        patch = patch.Main(owner, "use_default_bailout", defaultBailout);
        if (!defaultBailout) patch = patch.Main(owner, "bailout", built.Iteration.Bailout);
        patch = patch.Main(owner, "julia_mode", first.Julia).Main(owner, "julia_c", first.JuliaConstant with { W = 0 })
            .Main(owner, "fractal_constant_factor", first.ConstantMultiplier with { W = 0 }).Main(owner, "initial_waxis", first.InitialW);

        // Official DE method: the raw input when given; "inherit" maps Force Delta through nine_fractals.cpp's preferred rule.
        if (method >= 0) patch = patch.Main(owner, "delta_DE_method", method);
        else
        {
            bool preferredDelta = active.Any(a => a.Kernel.DeType == 1);
            patch = patch.Main(owner, "delta_DE_method", header.Delta == preferredDelta ? 0 : header.Delta ? 1 : 2);
        }
        if (function != 0) patch = patch.Main(owner, "delta_DE_function", function);
        else
        {
            // Preferred, unless an explicit Profile chose a different output function than the preferred rule gives.
            var counts = new int[7];
            foreach (var a in active) if (a.Kernel.OfficialDeFunction is > 0 and <= 6) counts[a.Kernel.OfficialDeFunction] += a.Slot.Repeats;
            int preferredFunction = counts[5] > 0 ? 5 : Enumerable.Range(1, 6).OrderByDescending(i => counts[i]).ThenBy(i => i).First();
            int preferredOutput = preferredFunction switch { 1 => 1, 2 => 2, 3 => 4, 4 => 5, 5 => 6, 6 => 7, _ => 0 };
            int output = built.OfficialOutputFunction;
            patch = patch.Main(owner, "delta_DE_function", output == preferredOutput ? 0 : output switch { 1 => 1, 2 => 2, 3 => 0, 4 => 3, 5 => 4, 6 => 5, 7 => 6, _ => 0 });
        }
        if (hybrid) patch = patch.Main(owner, "repeat_from", repeatFrom);

        // Unused slots: a disabled slot that still holds an official source keeps its formula, disabled; an empty slot
        // (or one beyond the list) is formula None with upstream's default enable flag, as a new Mandelbulber scene has it.
        for (int i = 1; i <= 9; i++)
        {
            var kernel = i <= slots.Count && !slots[i - 1].Enabled ? slots[i - 1].Program.Steps.OfType<OfficialKernelStep>().FirstOrDefault() : null;
            if (kernel is null || !hybrid) { patch = patch.Main(owner, "formula_" + i, 0); continue; }
            patch = patch.Main(owner, "formula_" + i, kernel.CustomCode is null ? kernel.FormulaId : 10000).Main(owner, "fractal_enable_" + i, false);
        }
        foreach (var a in active)
        {
            int index = hybrid ? a.Index + 1 : 1;
            patch = patch.Main(owner, "formula_" + index, a.Kernel.CustomCode is null ? a.Kernel.FormulaId : 10000).Main(owner, "fractal_enable_" + index, true);
            if (hybrid)
                patch = patch.Main(owner, "formula_iterations_" + index, a.Slot.Repeats).Main(owner, "formula_weight_" + index, a.Slot.Weight)
                    .Main(owner, "formula_start_iteration_" + index, a.Slot.Start).Main(owner, "formula_stop_iteration_" + index, a.Slot.Stop)
                    .Main(owner, "check_for_bailout_" + index, a.Slot.CheckForBailout);
            int policy = OfficialGpuSources.Metadata(a.Kernel.FormulaId).ConstantPolicy;
            if (policy == 2 && a.Add) return patch.Block(source, $"⟦Slot {a.Index + 1} formula already adds C; an extra external C cannot be expressed with the official switch‖欄位 {a.Index + 1} 的公式本身已含 C，另外加上的外部 C 無法用原版開關表示⟧");
            patch = patch.Main(owner, "dont_add_c_constant_" + index, policy == 1 ? a.Add : !a.Add);
            foreach (var pair in a.Kernel.SourceParameters!.OrderBy(p => p.Key, StringComparer.Ordinal))
                patch = patch.Set(source, "fractal_" + index, pair.Key, pair.Value);
        }
        return patch;
    }

    /// <summary>A component wrapping an input Field: the input's patch followed by the wrapper's own values, bound
    /// to the wrapper's output root. Without an input patch the output carries none (scene not expressible yet).</summary>
    public static FieldGraph Wrap(FieldGraph input, FieldGraph output, string owner, Func<OfficialParameterPatch, OfficialParameterPatch> own)
    {
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(output); ArgumentNullException.ThrowIfNull(own);
        if (input.OfficialPatch is not { } inner) return output;
        if (ReferenceEquals(input, output)) return output;
        return output.WithOfficialPatch(inner.Then(OfficialPatchGuard.Compute(owner, () => own(OfficialParameterPatch.Empty))));
    }

    public static OfficialParameterPatch GlobalFolds(OfficialParameterPatch p, GlobalFoldControls f)
    {
        const string o = OfficialParameterOwnership.GlobalFolds;
        return p.Main(o, "box_folding", f.Box).Main(o, "box_folding_limit", f.Limit).Main(o, "box_folding_value", f.Value)
            .Main(o, "spherical_folding", f.Sphere).Main(o, "spherical_folding_inner", f.Inner).Main(o, "spherical_folding_outer", f.Outer);
    }

    public static OfficialParameterPatch DistanceModes(OfficialParameterPatch p, OrbitDistanceModes m)
    {
        const string o = OfficialParameterOwnership.DistanceModes;
        return p.Main(o, "iteration_threshold_mode", m.IterationThreshold).Main(o, "interior_mode", m.Interior).Main(o, "slow_shading", m.SlowShading);
    }

    public static OfficialParameterPatch DeltaPrecision(OfficialParameterPatch p, double relativeDelta)
        => p.Main(OfficialParameterOwnership.DeltaPrecision, "deltade_relative_delta", relativeDelta);

    /// <summary>Upstream applies the offset only to Hybrid analytic linear DE (Nine Slot Hybrid decides hybrid).</summary>
    public static OfficialParameterPatch LinearDeOffset(OfficialParameterPatch p, OfficialParameterPatch input, double offset)
    {
        const string o = OfficialParameterOwnership.LinearDeOffset;
        bool hybrid = input.Entries.LastOrDefault(e => e.Section == "main_parameters" && e.Key == "hybrid_fractal_enable")?.Value == "true";
        if (offset != 0 && !hybrid) return p.Block(o, "⟦The official engine applies linear DE offset only in Hybrid mode; Nine Slot Hybrid outputs a non-Hybrid scene‖原版只在 Hybrid 模式套用 linear DE offset，Nine Slot Hybrid 輸出的是非 Hybrid 場景⟧");
        return p.Main(o, "linear_DE_offset", offset);
    }

    public static OfficialParameterPatch SeedRepeat(OfficialParameterPatch p, Vector4d periods)
        => p.Main(OfficialParameterOwnership.SeedRepeat, "repeat", periods);

    public static OfficialParameterPatch SceneLimits(OfficialParameterPatch p, Vector4d minimum, Vector4d maximum)
    {
        const string o = OfficialParameterOwnership.SceneLimits;
        return p.Main(o, "limits_enabled", true).Main(o, "limit_min", minimum).Main(o, "limit_max", maximum);
    }

    /// <summary>Scene Placement: the composed rigid placement of the output as upstream fractal_position / fractal_rotation.</summary>
    public static OfficialParameterPatch ScenePlacement(OfficialParameterPatch p, FieldGraph placed)
    {
        const string o = OfficialParameterOwnership.ScenePlacement;
        if (!FractPlacementAdapter.TryUnwrap(placed, out _, out var position, out var rotation)) return p.Block(o, "⟦Placement is not a rigid transform expressible by official fractal_position / fractal_rotation‖擺放不是原版 fractal_position／fractal_rotation 能表示的剛體變換⟧");
        return p.Main(o, "fractal_position", position).Main(o, "fractal_rotation", rotation);
    }
}
