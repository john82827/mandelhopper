// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
public static class ImageHybridPreviewPolicy {
 private static readonly Type[][] Image99Layouts=Enumerable.Range(166,4).Select(i=>Recipes.Image99(i).Recipe.Program.Steps.Select(s=>s.GetType()).ToArray()).ToArray();
 public static bool IsTransform100(OrbitProgram p)=>p.Steps.Any(s=>s is AbsAddConditionalStep or AbsAddMulti4DStep or AddConstantMod1Step or DiagonalFoldStep)&&p.Steps.Any(s=>s is OfficialHybridScheduleStep);
 public static bool IsImage99(OrbitProgram p)=>Image99Layouts.Any(layout=>p.Steps.Select(s=>s.GetType()).SequenceEqual(layout));
 public static bool Matches(OrbitProgram p)=>NineHybridCode.IsNine(p)||IsTransform100(p)||IsImage99(p)||p.Steps.Any(s=>s is HybridContextStep)&&p.Steps.Any(s=>s is SurfFoldSwitchStep or BenesiOriginalSquareStep or SinusoidalAxisOffsetStep or OfficialDistancePolicyStep or PlanarFoldStep {Kind:PlanarFoldKind.LimitedTglad});
 public static int MinimumDynamicSteps(FieldGraph field)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>IsImage99(n.Program)||IsTransform100(n.Program))?1024:field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>Matches(n.Program)&&n.Program.Steps.Any(s=>s is SurfFoldSwitchStep or SinusoidalAxisOffsetStep or OfficialDistancePolicyStep))?512:0;
}
