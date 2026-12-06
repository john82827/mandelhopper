// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public static partial class Recipes {
 // Official "aboxMod1 V2.11.fract": suppress outer C; use windowed internal C.
 public static OrbitRecipe AboxMod1()=>OfficialRecipeDefaults.Edit(AboxMod1Neutral(),
  (0,new VaryScaleUpdateStep(Vary:.3)),(2,new MetricSphereScaleStep(.1,1,1,.7)),
  (3,new FoldEventColorStep(Minimum:.1)),(5,new PermutedCPixelStep(Gate:new(true,1,250))),
  (6,new EulerRotationStep(new(5,1,9),new(true,0,250))),(7,new PermutedCPixelStep(Order:2,Multiplier:new()))) with{Coverage="Official aboxMod1 V2.11 example defaults: radius power .7, min radius squared .1, scale variation .3, internal C from iteration 1, Euler rotation (5,1,9), outer C disabled. Editable neutral source recipe retained."};
 public static OrbitRecipe AboxMod2()=>AboxMod2Neutral() with{Color=OrbitColorProfile.ABoxEscape};
 public static OrbitRecipe AboxSmooth(){var r=AboxSmoothNeutral();return r with{Color=OrbitColorProfile.ABoxEscape,Program=new OrbitProgram(r.Program.Steps.Take(10)).Append(new FoldDeltaColorStep(new(.03,.05,.07,0),SphereWeight:.05,Gate:new(true,0,6))).Append(r.Program.Steps[10]),Coverage="Official smooth-fold weighted displacement (XYZ .03/.05/.07, sphere .05; first 6 color iterations) and sphere-scale coloring enabled. Geometry unchanged. Optional inversion/deformation/variation remain pending; radial color term is for soft-sphere-only path."};}
 // Active formula-1 controls in official abox_tetra.fract; unused fields are not imported.
 public static OrbitRecipe AboxTetra(){var r=OfficialRecipeDefaults.Edit(AboxTetraNeutral(),
  (5,new SortPairStep(Axis.X,Axis.Y,Gate:new(true,1,3))),
  (6,new SortPairStep(Axis.X,Axis.Z,Gate:new(true,1,3))),
  (7,new SortPairStep(Axis.Y,Axis.Z,Gate:new(true,1,3))),
  (11,new ScaleStep(1.3,DerivativePolicy.MultiplyAbsolute)),
  (13,new EulerRotationStep(new(0,8,20.136303),new(true,4,250))));
  return r with{Color=OrbitColorProfile.ABoxEscape,Program=r.Program.Append(new RadiusColorStep(.2,new(true,0,250))),Coverage="Official abox_tetra.fract active shape defaults: scale 1.3, sorting only iterations 1..2, rotation (0,8,20.136303) from iteration 4, maximum 83. Official reciprocal-factor event coloring enabled. Variable scale and alternating offset remain pending."};}
}
