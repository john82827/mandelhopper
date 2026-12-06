// SPDX-License-Identifier: GPL-3.0-or-later
// Scene primitive patches (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase C). Upstream primitives are numbered per
// shape (primitive_water_1, primitive_plane_2, ...) and combined with the fractal in calculation_order; the import
// builds a left-nested chain of Boolean Fields whose right side is a primitive (optionally under Scene Placement).
// The Primitive Field record holds exactly the component's inputs, so the values are written from it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mandelhopper.Core;

public static class OfficialPrimitivePatches
{
    const string Owner = OfficialParameterOwnership.ScenePrimitive;

    /// <summary>Primitive Field / Water Waves output: no keys yet (numbering is decided by the Boolean chain).</summary>
    public static OfficialParameterPatch Base(FieldGraph field)
    {
        // iteration fog 遮罩：寫成一般 primitive，最後由 IterationFog 指定原版 iteration_fog_primitive（原版不把它畫成表面）
        return OfficialParameterPatch.Empty;
    }

    /// <summary>Mandelhopper 的 iteration fog 遮罩 → 原版 iteration_fog_primitive（primitive 名稱依原版參數表字母順序編號，0 是 None）。
    /// 原版只保留 primitive 內（距離 ≤ delta）的霧；Mandelhopper 也只看第一個遮罩，反向遮罩（霧在外）原版沒有。</summary>
    public static OfficialParameterPatch IterationFog(FieldGraph field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var patch = OfficialParameterPatch.Empty;
        if (field.IterationFogMasks is not { Count: > 0 } masks) return patch;
        var mask = masks[0];
        if (mask.InvertIterationFogMask) return patch.Block(Owner, "⟦The iteration fog mask is inverted (fog outside the primitive for Boolean union/subtraction); official iteration_fog_primitive keeps fog only inside the primitive, use intersection (AND)‖iteration fog 遮罩是反向的（Boolean 聯集／減法時霧在 primitive 外）；原版 iteration_fog_primitive 只保留 primitive 內的霧，請用交集（AND）⟧");
        var chain = Chain(field.Root);
        var names = new List<string>();
        foreach (var node in chain) { string shape = node.Primitive.Kind.ToString().ToLowerInvariant(); names.Add("primitive_" + shape + "_" + (names.Count(n => n.StartsWith("primitive_" + shape + "_", StringComparison.Ordinal)) + 1)); }
        int at = chain.FindIndex(x => x.Primitive.IterationFogMask && x.Primitive with { Center = mask.Primitive.Center, RotationDegrees = mask.Primitive.RotationDegrees } == mask.Primitive);
        if (at < 0) return patch.Block(Owner, "⟦The iteration fog mask is not in the official primitive list (connect it after the formula with a Boolean)‖iteration fog 遮罩不在原版的 primitive 清單裡（要用 Boolean 接在公式之後）⟧");
        var sorted = names.Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        return patch.Main(OfficialParameterOwnership.CapturePreset, "iteration_fog_primitive", sorted.IndexOf(names[at]) + 1);
    }

    /// <summary>The primitive at the end of a placement chain, with the placement folded into its center / rotation
    /// (the same rule as the import), or null when the chain is not a placed primitive.</summary>
    public static PrimitiveFieldNode? Placed(FieldNode node, out string? reason)
    {
        reason = null;
        if (node is PrimitiveFieldNode direct) return direct;
        if (node is not FieldTransformNode) return null;
        var total = FieldAffine.Identity; var input = node;
        while (input is FieldTransformNode t) { total = total.Compose(t.Transform); input = t.Input; }
        if (input is not PrimitiveFieldNode local) return null;
        var p = local.Primitive;
        var map = FractPlacementAdapter.Rotation(p.RotationDegrees).Compose(new FieldAffine(M03: -p.Center.X, M13: -p.Center.Y, M23: -p.Center.Z)).Compose(total.Inverse());
        var wrapped = new FieldGraph(new FieldTransformNode(new PrimitiveFieldNode(p with { Center = new(), RotationDegrees = new() }), map.Inverse()));
        if (!FractPlacementAdapter.TryUnwrap(wrapped, out _, out var position, out var rotation)) { reason = "⟦Primitive placement is not a rigid transform (scale/shear have no official parameters)‖primitive 的擺放不是剛體變換（縮放／斜切沒有原版參數）⟧"; return local; }
        return local with { Primitive = p with { Center = position, RotationDegrees = rotation } };
    }

    /// <summary>Primitives already combined in <paramref name="node"/> (left chain), in calculation order.</summary>
    public static List<PrimitiveFieldNode> Chain(FieldNode node)
    {
        var found = new List<PrimitiveFieldNode>();
        while (node is BooleanFieldNode b && Placed(b.B, out _) is { } p) { found.Add(p); node = b.A; }
        if (Placed(node, out _) is { } first) found.Add(first);
        found.Reverse();
        return found;
    }

    /// <summary>Upstream keys of one primitive: shape number <paramref name="id"/>, calculation order, operator.</summary>
    public static OfficialParameterPatch Write(OfficialParameterPatch patch, PrimitiveFieldNode node, int id, int order, CsgOperation operation, bool smooth, double distance, bool official)
    {
        var p = node.Primitive;
        if (!p.OfficialSurfaceColoring && !p.IterationFogMask) return patch.Block(Owner, "⟦Primitive OC (official surface coloring) is off; Mandelhopper's old orbit palette coloring has no official parameters‖primitive 的 OC（原版表面著色）關閉；Mandelhopper 舊的軌道色盤著色沒有原版參數⟧");
        if (operation is not (CsgOperation.Union or CsgOperation.Intersection) && !official) return patch.Block(Owner, "⟦Primitive subtraction needs official Boolean evaluation‖primitive 減法需要原版 Boolean 評估⟧");
        string shape = p.Kind.ToString().ToLowerInvariant();
        string n = "primitive_" + shape + "_" + id + "_";
        var keys = FractSchema.PrimitiveKeys(shape);
        OfficialParameterPatch S(OfficialParameterPatch q, string k, object value) => keys.Contains(k, StringComparer.Ordinal) ? q.Main(Owner, n + k, value) : q;
        if (p.Kind == PrimitiveKind.Water)
        {
            var w = p.Water ?? new();
            patch = S(patch, "length", w.Length); patch = S(patch, "relative_amplitude", w.RelativeAmplitude); patch = S(patch, "iterations", w.Iterations);
            patch = S(patch, "anim_speed", w.AnimationSpeed); patch = S(patch, "anim_progression_speed", w.ProgressionSpeed); patch = S(patch, "wave_from_objects_enable", false);
            // frame_no is the animation frame (not stored in the scene's parameter table); the import reads it as the wave phase
        }
        foreach (var (k, v) in new (string, object)[] {
            ("enabled", p.Enabled), ("material_id", p.MaterialId), ("calculation_order", order), ("boolean_operator", operation),
            ("position", p.Center), ("rotation", p.RotationDegrees), ("repeat", p.Repeat), ("smooth_de_combine_enable", smooth), ("smooth_de_combine_distance", distance),
            ("empty", p.Empty), ("wall_thickness", p.WallThickness), ("rounding", p.Rounding), ("limits_enable", p.LimitsEnabled), ("limits_max", p.LimitsMax), ("limits_min", p.LimitsMin),
            ("caps", p.CylinderCaps), ("radius", p.Dimensions.X), ("size", p.Dimensions), ("width", p.Dimensions.X), ("height", p.Dimensions.Y),
            ("tube_radius", p.TorusTubeRadius), ("radius_lpow", p.TorusRadiusLPow), ("tube_radius_lpow", p.TorusTubeRadiusLPow), ("prism_angle", p.PrismAngleDegrees), ("trangle_height", p.PrismTriangleHeight) })
            patch = S(patch, k, v);
        return patch;
    }

    /// <summary>Boolean component whose B is a (placed) primitive: A's patch followed by this primitive. A bare primitive A
    /// is the first object of a primitive-only scene (fractal slot 1 disabled, as upstream stores it).</summary>
    public static OfficialParameterPatch Join(FieldGraph a, OfficialParameterPatch pa, OfficialParameterPatch pb, PrimitiveFieldNode b, string? placementReason, CsgOperation operation, bool smooth, double distance, bool official)
    {
        var patch = pa.Then(pb);
        if (placementReason is not null) return patch.Block(Owner, placementReason);
        var before = Chain(a.Root);
        if (Placed(a.Root, out var firstReason) is { } first)
        {
            if (firstReason is not null) return patch.Block(Owner, firstReason);
            patch = Write(patch.Main(OfficialParameterOwnership.NineSlots, "fractal_enable_1", false), first, 1, 1, CsgOperation.Union, false, first.Primitive.SmoothDeCombineDistance, true);
        }
        int id = before.Count(x => x.Primitive.Kind == b.Primitive.Kind) + 1;
        return Write(patch, b, id, before.Count + 1, operation, smooth, distance, official);
    }
}
