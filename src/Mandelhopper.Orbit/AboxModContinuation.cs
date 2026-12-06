// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record QuadraticFoldSmoothStep(Vec4 Limits,Vec4 Weights,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod11.cpp / quadratic fold smoothing / Mandelbulber 2.34";}
public sealed record InvertedCPixelStep(Vec4 Multiplier,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod13.cpp / constant inversion / Mandelbulber 2.34";}
public sealed record AccumulatorScaleStep(double Base=2,double DEOffset=1,bool UseAccumulator=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod12.cpp / accumulated scale / Mandelbulber 2.34";}
public sealed record AccumulatorUpdateStep(double Vary=0,double Pivot=1,bool Replace=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod12.cpp, fractal_abox_mod14.cpp / scale recurrence / Mandelbulber 2.34";}
public sealed record ReciprocalRangeStep(double Minimum=0,double Maximum=1,double Inner=0,double Outer=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod14.cpp / hollow radial fold / Mandelbulber 2.34";}
public sealed record BiasedSphereScaleStep(double Minimum=.25,double Maximum=1,Vec4? Bias=null,bool Squared=false,bool Cap=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod12.cpp / C-biased radius / Mandelbulber 2.34";}
public sealed record FoldScaleColorStep(int Mode=0,Vec4? Weights=null,double Maximum=1,double SphereWeight=.2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod14.cpp, fractal_abox_mod15.cpp / fold and radial scale coloring / Mandelbulber 2.34";}
public sealed record MatrixEulerRotationStep(Vec4 Degrees,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"algebra.cpp / precomputed rotation matrix / Mandelbulber 2.34";}
public sealed record LinearSphereScaleStep(double Minimum=.25,double Maximum=1.370809,double Slope=.004,Vec4? Center=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"fractal_abox_mod11.cpp / first linear Cpara radius segment / Mandelbulber 2.34";}
public static partial class Recipes {
 static StepGate AboxGate(bool enabled=true)=>new(enabled,0,250);
 public static OrbitRecipe AboxMod11()=>new("ABox Mod 11",new OrbitProgram()
  .Append(new VaryScaleUpdateStep()).Append(new PlanarFoldStep(Limits:new(1.394687,.806452,1),Mask:7,Gate:AboxGate(),ColorWeights:new(.03,.05,.07),ColorRule:1))
  .Append(new QuadraticFoldSmoothStep(new(1.394687,.806452,1),new(0,.321285,0),AboxGate()))
  .Append(new AxisPermutationStep(5,AboxGate(false)))
  .Append(new LinearSphereScaleStep(Center:new(-.094737,0,0),Gate:AboxGate()))
  .Append(new StoredScaleStep(Gate:AboxGate())).Append(new TranslateStep(new(-.483871,.806452,-.502846)))
  .Append(new PermutedCPixelStep(Gate:AboxGate(false))).Append(new MatrixEulerRotationStep(new(17.53,53.75,0),AboxGate()))
  .Append(new ScaleStep(1,DerivativePolicy.MultiplyAbsolute,AboxGate()))
  .Append(new FoldEventColorStep(Weights:new(),Minimum:.25,Maximum:1.370809,Gate:AboxGate())).Append(new CPixelStep(new(1,1,1,1))),
  DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official Mod11 thumbnail geometry: quadratic smoothing, centered sphere fold, scale recurrence and two separate C stages. Official first Cpara linear segment included; additional piecewise/curve/parabolic segments and analytic scale offset remain pending.");
 public static OrbitRecipe AboxMod12()=>new("ABox Mod 12",new OrbitProgram()
  .Append(new FoldSnapshotStep(new(1,1,1),7,AboxGate())).Append(new QuadraticFoldSmoothStep(new(1,1,1),new(),AboxGate(false)))
  .Append(new AxisPermutationStep(5,AboxGate(false))).Append(new BiasedSphereScaleStep(Cap:true,Gate:AboxGate()))
  .Append(new FoldScaleColorStep(Mode:2,Weights:new(.2,0,0),Gate:AboxGate())).Append(new AccumulatorScaleStep(UseAccumulator:false))
  .Append(new AccumulatorUpdateStep(Gate:AboxGate(false))).Append(new TranslateStep(new()))
  .Append(new PermutedCPixelStep(Gate:AboxGate(false))).Append(new EulerRotationStep(new(),AboxGate(false)))
  .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,
  "Official UI defaults and C-biased spherical fold; variable scale and optional smoothing/rotation/internal C. Cuboid fold/fallback combination remains pending.");
 public static OrbitRecipe AboxMod13()=>new("ABox Mod 13",new OrbitProgram()
  .Append(new InvertedCPixelStep(new(-.1,-.030942,-.022422),AboxGate()))
  .Append(new FoldSnapshotStep(new(1,1,1),7,AboxGate())).Append(new QuadraticFoldSmoothStep(new(1,1,1),new(),AboxGate(false)))
  .Append(new AxisPermutationStep(5,AboxGate(false))).Append(new MetricSphereScaleStep(Gate:AboxGate()))
  .Append(new FoldEventColorStep(Weights:new(),Gate:AboxGate())).Append(new AccumulatorScaleStep(UseAccumulator:false))
  .Append(new AccumulatorUpdateStep(Gate:AboxGate(false))).Append(new TranslateStep(new(),AboxGate()))
  .Append(new PermutedCPixelStep(Gate:AboxGate(false))).Append(new EulerRotationStep(new(),AboxGate(false)))
  .Append(new DerivativeAffineStep(1,0,AboxGate(false))).Append(new CPixelStep(new(1,1,1,1))),
  DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official Mod13 thumbnail inverted C. Persistent inverted C, alternating offset and continuous color branch remain pending.");
 public static OrbitRecipe AboxMod14()=>new("ABox Mod 14",new OrbitProgram()
  .Append(new FoldSnapshotStep(new(1,1,1),7,AboxGate())).Append(new QuadraticFoldSmoothStep(new(1,1,1),new(),AboxGate(false)))
  .Append(new TranslateStep(new())).Append(new ReciprocalRangeStep(Gate:AboxGate()))
  .Append(new AccumulatorScaleStep(DEOffset:0,UseAccumulator:false)).Append(new AccumulatorUpdateStep(Replace:true,Gate:AboxGate(false)))
  .Append(new TranslateStep(new(),AboxGate(false))).Append(new CPixelStep(new(1,1,1,1),AboxGate()))
  .Append(new EulerRotationStep(new(),AboxGate(false))).Append(new FoldScaleColorStep(Mode:1,Gate:AboxGate(false))),
  DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official UI defaults: hollow reciprocal fold, zero DE addition and internal C only. Signed alternating offset and sign-aligned internal C remain pending.");
 public static OrbitRecipe AboxMod15()=>new("ABox Mod 15",new OrbitProgram()
  .Append(new AbsoluteStep(true,true,true,false,AboxGate(false))).Append(new AxisPermutationStep(0,AboxGate(false)))
  .Append(new TranslateStep(new(),AboxGate(false))).Append(new ReciprocalInversionStep(1,AboxGate(false)))
  .Append(new TranslateStep(new(),AboxGate(false))).Append(new ScaleStep(1,DerivativePolicy.MultiplySigned,AboxGate(false)))
  .Append(new FoldSnapshotStep(new(1,1,1),7,AboxGate())).Append(new TranslateStep(new(),AboxGate()))
  .Append(new BiasedSphereScaleStep(Gate:AboxGate())).Append(new AccumulatorScaleStep(Gate:AboxGate()))
  .Append(new AccumulatorUpdateStep(Replace:true,Gate:AboxGate(false))).Append(new EulerRotationStep(new(),AboxGate(false)))
  .Append(new CPixelStep(new(1,1,1,1),AboxGate(false))).Append(new TranslateStep(new(),AboxGate()))
  .Append(new EulerRotationStep(new(),AboxGate())).Append(new FoldScaleColorStep(Gate:AboxGate(false)))
  .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,
  "Official UI defaults, sphere inversion and two rotations, fold displacement coloring and scale recurrence. Optional diamond/negative-axis branch remains pending. Outer C follows compute_fractal.cpp without swap despite the stale formula header.");
}
