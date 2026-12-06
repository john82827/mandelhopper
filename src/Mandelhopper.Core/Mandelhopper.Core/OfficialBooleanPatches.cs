// SPDX-License-Identifier: GPL-3.0-or-later
// Boolean patches (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase C). Upstream calculate_distance.cpp combines the
// enabled slots in order 1..9; the import builds a left-nested chain of Boolean Fields, each operand a single
// official formula inside its local placement (position / rotation / scale / repeat) and the shared global placement.
using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mandelhopper.Core;

public static class OfficialBooleanPatches
{
    /// <summary>Boolean component: A (slot 1, or an earlier Boolean holding slots 1..k-1), B (slot k), its operator and
    /// smooth inputs. Null when an input has no patch. The operands' Nine Slot patches are renumbered into slot k
    /// (single-formula keys become formula_maxiter_k, julia_mode_k, ...) and each operand's placement chain is read
    /// back into formula_position/rotation/scale/repeat_k plus the shared global placement.</summary>
    public static OfficialParameterPatch? Combine(FieldGraph a, FieldGraph b, CsgOperation operation, bool smooth, double smoothDistance, bool officialEvaluation, int officialIterations = 0)
    {
        ArgumentNullException.ThrowIfNull(a); ArgumentNullException.ThrowIfNull(b);
        const string owner = OfficialParameterOwnership.Boolean;
        if (a.OfficialPatch is not { } pa || b.OfficialPatch is not { } pb) return null;
        var patch = OfficialParameterPatch.Empty;
        if (pa.Document is not null || pb.Document is not null) return patch.Block(owner, "⟦A loaded scene (Fract Scene) combined with other Fields has no official parameter form‖載入的場景（Fract Scene）再和其他 Field 組合，沒有原版參數形式⟧");
        // B a (placed) primitive: the scene's primitive list, not the formula Boolean mode. Placement wrappers around a
        // primitive are folded into its own center / rotation, so their global-placement entries are dropped.
        if (OfficialPrimitivePatches.Placed(b.Root, out var placementReason) is { } primitive)
        {
            static bool NotPlacement(string o) => o != OfficialParameterOwnership.ScenePlacement;
            var left = OfficialPrimitivePatches.Placed(a.Root, out _) is not null ? pa.Only(NotPlacement) : pa;
            return OfficialPrimitivePatches.Join(a, left, pb.Only(NotPlacement), primitive, placementReason, operation, smooth, smoothDistance, officialEvaluation);
        }
        if (OfficialPrimitivePatches.Placed(a.Root, out _) is not null || OfficialPrimitivePatches.Chain(a.Root).Count > 0)
            return patch.Block(owner, "⟦The official engine combines formula Booleans first, then adds primitives; formula operands cannot follow a primitive‖原版先組合公式 Boolean，再加上 primitive；公式運算元不能接在 primitive 之後⟧");
        // 原版 OR／AND 與 Mandelhopper 的距離規則相同（min／max）；只有減法在 OE 關閉時是 Mandelhopper 的 CSG 距離
        if (!officialEvaluation && operation is not (CsgOperation.Union or CsgOperation.Intersection))
            return patch.Block(owner, "⟦Subtraction needs the Boolean's Official Evaluation (OE) on to use the official subtraction distance‖減法要打開 Boolean 的 Official Evaluation（OE）才是原版的減法距離⟧");
        // 原版 enumBooleanOperator：AND 0、OR 1、SUB 2（fractparams.hpp）
        int op = operation switch { CsgOperation.Intersection => 0, CsgOperation.Union => 1, CsgOperation.Subtraction => 2, _ => -1 };
        if (op < 0) return patch.Block(owner, "⟦Official Boolean has no reverse subtraction‖原版 Boolean 沒有反向減法⟧");
        if (b.Root is BooleanFieldNode) return patch.Block(owner, "⟦The official engine merges slots in order; the right side (B) cannot be another Boolean‖原版依欄位順序逐一合併，右側（B）不能是另一個 Boolean⟧");
        int count = a.Root is BooleanFieldNode ab ? Leaves(ab) : 1;
        if (count < 0) return patch.Block(owner, "⟦The left Boolean's right side is not a single operand‖左側 Boolean 的右側不是單一運算元⟧");
        int k = count + 1;
        if (k > 9) return patch.Block(owner, "⟦The official engine supports at most 9 Boolean operands‖原版最多 9 個 Boolean 運算元⟧");
        // One placement on every operand, all the same matrix: the scene's global placement (each local one is identity).
        // The import nests global inside local, so a single placement node alone cannot tell the two apart.
        var leaves = (a.Root is BooleanFieldNode chain ? Operands(chain) : new[] { a.Root }).Append(b.Root).ToArray();
        var singles = leaves.Select(Single).ToArray();
        // an operand with local AND global placement shows the global one (the inner node)
        var globals = leaves.Select(n => n is FieldTransformNode { Input: FieldTransformNode { Input: OrbitProgramFieldNode } inner } ? inner.Transform : null).Where(x => x is not null).ToArray();
        FieldAffine? knownGlobal = globals.Length > 0 && globals.All(x => Same(x!, globals[0]!)) ? globals[0]
            : singles.All(x => x is not null) && singles.All(x => Same(x!, singles[0]!)) ? singles[0] : null;
        bool shared = knownGlobal is not null;
        bool GlobalOnly(FieldNode n) => shared && Single(n) is { } t && Same(t, knownGlobal!);
        var leftPatch = a.Root is BooleanFieldNode ? pa : Operand(pa, a.Root, 1, GlobalOnly(a.Root));
        var rightPatch = Operand(pb, b.Root, k, GlobalOnly(b.Root));
        patch = leftPatch.Then(rightPatch);
        if (!patch.Expressible) return patch;
        // values every operand shares (delta DE policy, bailout, global placement, folds ...) must agree
        foreach (var g in patch.Entries.Where(e => e.Section == "main_parameters" && !SlotKey.IsMatch(e.Key)).GroupBy(e => e.Key))
        {
            var distinct = g.Select(e => e.Value).Distinct().ToArray();
            if (distinct.Length > 1) return patch.Block(owner, Mandelhopper.Core.Bilingual.T($"Operands use different shared setting {g.Key} ({string.Join(" / ", distinct)}); official Boolean has only one value", $"運算元的共用設定 {g.Key} 不同（{string.Join("／", distinct)}），原版 Boolean 只有一個值"));
        }
        // upstream's global N in Boolean mode is independent of each formula's formula_maxiter_k (Official Iterations input)
        if (officialIterations > 0) patch = patch.Main(OfficialParameterOwnership.NineSlots, "N", officialIterations);
        return patch.Main(owner, "boolean_operators", true).Main(owner, "boolean_operator_" + (k - 1), op)
            .Main(owner, "smooth_de_combine_enable_" + k, smooth).Main(owner, "smooth_de_combine_distance_" + k, smoothDistance);
    }

    /// <summary>單一公式的等比縮放擺放（Field Transform／Field Place）：原版 fractal_position／rotation 沒有縮放，
    /// 改用只有欄位 1 的原版 Boolean 模式（formula_position／rotation／scale_1）。不是單一原版公式或不是等比縮放時傳回 null。</summary>
    public static OfficialParameterPatch? Scaled(FieldGraph input, FieldGraph placed)
    {
        ArgumentNullException.ThrowIfNull(input); ArgumentNullException.ThrowIfNull(placed);
        if (input.OfficialPatch is not { Expressible: true } source || source.Document is not null) return null;
        // 局部擺放（含等比縮放）在外、可能再包一層全域剛體擺放：由 Operand 依原版 Boolean 模式的鏈拆解，拆不開就不是原版能表達的
        if (placed.Root is not FieldTransformNode) return null;
        if (source.Entries.Any(e => e.Key == "hybrid_fractal_enable" && e.Value != "false")) return null;
        var patch = Operand(source, placed.Root, 1);
        if (!patch.Expressible) return null;
        const string owner = OfficialParameterOwnership.Boolean;
        return patch.Main(owner, "boolean_operators", true).Main(owner, "smooth_de_combine_enable_1", false);
    }

    static readonly string[] SlotOneKeys = { "formula_maxiter_1", "julia_mode_1", "julia_c_1", "fractal_constant_factor_1", "initial_waxis_1", "formula_material_id_1" };

    static readonly Regex SlotKey = new("_[1-9]$", RegexOptions.CultureInvariant);

    static FieldNode[] Operands(BooleanFieldNode node) => (node.A is BooleanFieldNode inner ? Operands(inner) : new[] { node.A }).Append(node.B).ToArray();

    /// <summary>The placement of an operand that has exactly one placement node directly above its orbit.</summary>
    static FieldAffine? Single(FieldNode node) => node is FieldTransformNode { Input: OrbitProgramFieldNode } t ? t.Transform : null;

    static bool Same(FieldAffine x, FieldAffine y) => x.Values.Zip(y.Values).All(p => Math.Abs(p.First - p.Second) <= 1e-12 * Math.Max(1, Math.Abs(p.First)));

    static int Leaves(BooleanFieldNode node)
    {
        if (node.B is BooleanFieldNode) return -1;
        if (node.A is BooleanFieldNode inner) { int n = Leaves(inner); return n < 0 ? -1 : n + 1; }
        return 2;
    }

    static readonly string[] OperandOwners = { OfficialParameterOwnership.NineSlots, OfficialParameterOwnership.FormulaSource,
        OfficialParameterOwnership.GlobalFolds, OfficialParameterOwnership.DistanceModes, OfficialParameterOwnership.DeltaPrecision, OfficialParameterOwnership.LinearDeOffset };

    /// <summary>One operand renumbered into slot k. Placement / repeat entries of wrapper components are dropped and
    /// re-derived from the operand's Field chain (their meaning differs inside Boolean mode).</summary>
    static OfficialParameterPatch Operand(OfficialParameterPatch source, FieldNode root, int k, bool sharedGlobal = false)
    {
        const string boolean = OfficialParameterOwnership.Boolean, nine = OfficialParameterOwnership.NineSlots, formula = OfficialParameterOwnership.FormulaSource;
        var patch = OfficialParameterPatch.Empty;
        foreach (var reason in source.Unexpressible)
            if (OperandOwners.Any(o => reason.StartsWith(o + ":", StringComparison.Ordinal))) patch = patch.Block(nine, Mandelhopper.Core.Bilingual.T("Operand " + k, "運算元 " + k) + ": " + reason);
        if (!patch.Expressible) return patch;

        // chain (outer to inner): [T local] [Repeat local over T scale] [T global] [Repeat global] Orbit
        var node = root; FieldAffine? local = null, scale = null, global = null; Vector4d? localRepeat = null, globalRepeat = null;
        if (node is FieldTransformNode t1 && !(sharedGlobal && t1.Input is OrbitProgramFieldNode)) { local = t1.Transform; node = t1.Input; }
        if (local is not null && node is FieldRepeatNode r1 && r1.Input is FieldTransformNode s1 && IsUniformScale(s1.Transform)) { localRepeat = r1.Periods; scale = s1.Transform; node = s1.Input; }
        // 縮放為 1 時匯入不建縮放節點：[T local][Repeat] Orbit 視為局部 repeat（全域 repeat 會作用到所有運算元，局部才只屬於這個欄位；單一運算元時兩者相同）
        if (local is not null && localRepeat is null && node is FieldRepeatNode r3 && r3.Input is not FieldTransformNode) { localRepeat = r3.Periods; node = r3.Input; }
        // 局部位置／旋轉都是 0 時匯入不建外層擺放：[Repeat local over T scale] 直接在最外層
        if (local is null && node is FieldRepeatNode r0 && r0.Input is FieldTransformNode s0 && IsUniformScale(s0.Transform)) { local = FieldAffine.Identity; localRepeat = r0.Periods; scale = s0.Transform; node = s0.Input; }
        if (node is FieldTransformNode t2) { global = t2.Transform; node = t2.Input; }
        if (node is FieldRepeatNode r2) { globalRepeat = r2.Periods; node = r2.Input; }
        if (node is not OrbitProgramFieldNode orbit) return patch.Block(boolean, $"⟦Operand {k} is not a single (placed) official formula: {node.GetType().Name}‖運算元 {k} 不是（擺放後的）單一原版公式：{node.GetType().Name}⟧");

        foreach (var e in source.Entries)
        {
            if (e.Owner == formula)
            {
                if (e.Section == "fractal_1") patch = patch.Set(formula, "fractal_" + k, e.Key, e.Value);
                continue;
            }
            // 已是單欄 Boolean 模式（Scaled）的運算元：欄位 1 的值移到欄位 k，擺放與 Boolean 設定由 Field 鏈重新推導
            if (e.Owner == boolean) { if (SlotOneKeys.Contains(e.Key)) patch = patch.Main(boolean, e.Key[..^1] + k, e.Value); continue; }
            if (e.Owner != nine) { if (OperandOwners.Contains(e.Owner)) patch = patch.Set(e.Owner, e.Section, e.Key, e.Value); continue; }
            switch (e.Key)
            {
                case "hybrid_fractal_enable": if (e.Value != "false") return patch.Block(boolean, $"⟦Operand {k} is a Hybrid; official Boolean and Hybrid cannot be used together‖運算元 {k} 是 Hybrid；原版 Boolean 與 Hybrid 不能同時使用⟧"); break;
                case "formula_1": patch = patch.Main(nine, "formula_" + k, e.Value); break;
                case "dont_add_c_constant_1": patch = patch.Main(nine, "dont_add_c_constant_" + k, e.Value); break;
                case "N": patch = patch.Main(boolean, "formula_maxiter_" + k, e.Value); break;
                case "julia_mode": patch = patch.Main(boolean, "julia_mode_" + k, e.Value); break;
                case "julia_c": patch = patch.Main(boolean, "julia_c_" + k, e.Value); break;
                case "fractal_constant_factor": patch = patch.Main(boolean, "fractal_constant_factor_" + k, e.Value); break;
                case "initial_waxis": patch = patch.Main(boolean, "initial_waxis_" + k, e.Value); break;
                case "use_default_bailout" or "bailout" or "delta_DE_method" or "delta_DE_function": patch = patch.Main(nine, e.Key, e.Value); break;
                default: break; // other slots' formula None and Hybrid-only schedule keys do not apply to one operand
            }
        }
        patch = patch.Main(nine, "fractal_enable_" + k, true);
        if (orbit.SceneMaterialId > 0) patch = patch.Main(boolean, "formula_material_id_" + k, orbit.SceneMaterialId);

        var position = new Vector4d(); var rotation = new Vector4d(); double s = 1;
        if (local is { } l)
        {
            if (!FractPlacementAdapter.TryDecompose(l, out position, out rotation, out double ls))
                return patch.Block(boolean, $"⟦Operand {k} placement is not an official position/rotation/uniform scale‖運算元 {k} 的擺放不是原版的位置／旋轉／等比縮放⟧");
            if (scale is { } sc)
            {
                if (Math.Abs(ls - 1) > 1e-9) return patch.Block(boolean, $"⟦When operand {k} repeats, the outer placement cannot scale‖運算元 {k} 重複時，外層擺放不能再縮放⟧");
                s = sc.M00;
            }
            else s = ls;
        }
        patch = patch.Main(boolean, "formula_position_" + k, position).Main(boolean, "formula_rotation_" + k, rotation)
            .Main(boolean, "formula_scale_" + k, s).Main(boolean, "formula_repeat_" + k, localRepeat ?? new Vector4d());
        if (global is { } g)
        {
            // the import wraps the orbit in coordinates^-1, coordinates = Rotation(r) * translate(-p): same form as a local placement
            if (!FractPlacementAdapter.TryDecompose(g, out var gp, out var gr, out var gs) || Math.Abs(gs - 1) > 1e-9)
                return patch.Block(OfficialParameterOwnership.ScenePlacement, $"⟦Global placement of operand {k} is not a rigid transform‖運算元 {k} 的全域擺放不是剛體變換⟧");
            patch = patch.Main(OfficialParameterOwnership.ScenePlacement, "fractal_position", gp).Main(OfficialParameterOwnership.ScenePlacement, "fractal_rotation", gr);
        }
        if (globalRepeat is { } periods) patch = patch.Main(OfficialParameterOwnership.SeedRepeat, "repeat", periods);
        return patch;
    }

    static bool IsUniformScale(FieldAffine t) => t.M00 > 0 && t.M00 == t.M11 && t.M11 == t.M22 && t.M01 == 0 && t.M02 == 0 && t.M10 == 0 && t.M12 == 0
        && t.M20 == 0 && t.M21 == 0 && t.M03 == 0 && t.M13 == 0 && t.M23 == 0;
}
