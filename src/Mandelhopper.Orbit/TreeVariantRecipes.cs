// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public static partial class Recipes {
 public static OrbitRecipe AexionOctopusMod()=>new("Aexion Octopus Mod",new OrbitProgram()
  .Append(new OctopusMapStep(new(1,1,1))).Append(new AbsoluteStep(true,true,true,false))
  .Append(new EulerRotationStep(new(),new(false))).Append(new TranslateStep(new()))
  .Append(new SignedSeedAddStep(Gate:new(false))).Append(new OrbitRatioDerivativeStep(Gate:new(false))),
  DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official raw scale 1/1/1 gives the compact icon-like geometry. Bundled aexion_octopus_001 uses .609756/1.077236/1 and remains an alternate reference. Delta-DE; editable internal sign-directed C and optional analytic ratio.");
 public static OrbitRecipe BenesiMagTransforms(){
  var p=new OrbitProgram().Append(new BenesiBasisStep(Gate:new(true,0,250)))
   .Append(new MagnitudeScaleStep(DEOffset:0,Gate:new(true,0,250)))
   .Append(new BenesiBasisStep(true,new(true,0,250))).Append(new TranslateStep(new(-2,0,0),new(true,0,250)))
   .Append(new EulerRotationStep(new(),new(false))).Append(new PineSquareStep(true,new(true,0,250)))
   .Append(new PermutedCPixelStep(1,false,new(1,0,0,1),new(true,0,250)))
   .Append(new TranslateStep(new(),new(false)));
  // Raw official defaults disable all five additional slots. T1/T1Mod slots
  // read an uninitialized upstream temporary; do not manufacture their DE.
  for(int j=0;j<5;j++)p=p.Append(new BenesiBasisStep(Gate:new(false,0,250)))
   .Append(new PairMagnitudeStep(Gate:new(false,0,250)))
   .Append(new BenesiBasisStep(true,new(false,0,250)));
  p=p.Append(new DerivativeAffineStep(1,1));
  return new("Benesi Mag Transforms",p,DistanceProfile.Linear,OrbitColorProfile.Default,10,
   "Official raw T1/pine defaults and five editable timed magnitude slots T2/T3/T4/T5b. Undefined upstream T1/T1Mod slots and alternating-C remain pending; bundled 001 uses those undefined slots and is a reference, not a reproduced preset.");
 }
 public static OrbitRecipe SphereTreeV2()=>new("SphereTree V2",new OrbitProgram()
  .Append(new OrbitCaptureStep()).Append(new RepeatBeginStep(8))
  .Append(new TreeV2StopStep()).Append(new TreeV2InverseStep()).Append(new TreeHexScaleStep())
  .Append(new KiteFoldStep()).Append(new ScaleStep(1,DerivativePolicy.MultiplySigned))
  .Append(new TranslateStep(new())).Append(new TreeMinimumTrapStep()).Append(new RepeatEndStep())
  .Append(new TreeV2DistanceStep()).Append(new OrbitCaptureStep(Restore:true,Gate:new(false))),
  DistanceProfile.Custom,OrbitColorProfile.Default,100,"Official V2 K/stretch-dependent inside/outside stops, inversion, modulo/scale order and signed custom sphere distance. Initial signed pre-inversion remains pending. Single native outer iteration, editable inner passes.");
 static OrbitProgram TreeRecursiveProgram(bool v5)=>new OrbitProgram()
  .Append(new OrbitCaptureStep()).Append(new ScaleStep(1,DerivativePolicy.MultiplySigned))
  .Append(new TreeGeometryStep(Children:v5?16:8,Order:v5?3:12,Bend:v5?2.331278:1))
  .Append(new RepeatBeginStep(16,true)).Append(new TreeRecurseStep(RecomputeBend:v5))
  .Append(new SectorModuloStep(v5?16:8)).Append(new ChildSphereInverseStep(v5?16:8))
  .Append(new TreeRecursionSelectStep()).Append(new TreeBendUpdateStep(Scale:v5?.5:1))
  .Append(new ScaleStep(1,DerivativePolicy.MultiplyAbsolute))
  .Append(new DerivativeAffineStep(v5?1:1.03,0))
  .Append(new TreeOrbitColorStep(Gate:new(false))).Append(new RepeatEndStep());
 public static OrbitRecipe SphereTreeV4()=>new("SphereTree V4",TreeRecursiveProgram(false)
  .Append(new TreeV4FinishStep()).Append(new OrbitCaptureStep(Restore:true,Gate:new(false))),
  DistanceProfile.Linear,OrbitColorProfile.Default,100,"Official spheretreeV4 aaa1 scene: order12,bend1,DE scale1.03,N1. Native recursive sphere inversion and bend update; seed reset remains pending.");
 public static OrbitRecipe SphereTreeV5()=>new("SphereTree V5",TreeRecursiveProgram(true)
  .Append(new TreeCustomDistanceStep()).Append(new OrbitCaptureStep(Restore:true)),
  DistanceProfile.Custom,OrbitColorProfile.Default,100,"Official spheretreeV5 aaa5 geometry: children16,bend2.331278,bend scale.5,N1,restore orbit. Radial/box custom distance supported; K3 inverse-target distance, clipping and seed reset remain pending.");
}
