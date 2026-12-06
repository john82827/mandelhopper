// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record ScaleRecurrenceStep(double Base=1.5,double Vary=0,double Initial=2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"amazing_surf_m3d / persistent scale recurrence";}
public static partial class Recipes {
 public static OrbitRecipe AboxTetra4D()=>new("ABox Tetra 4D",new OrbitProgram()
 .Append(new TetraSeed4DStep()).Append(new FoldSnapshotStep(new(1,1,1,1),15))
 .Append(new MetricSphereScaleStep()).Append(new AccumulatorScaleStep())
 .Append(new AccumulatorUpdateStep(Gate:new(false,0,250))).Append(new PlaneRotationGroupStep(Gate:new(false,0,250)))
 .Append(new TranslateStep(new())).Append(new CapturedSeedAddStep(new(1,1,1,1)))
 .Append(new FoldEventColorStep(new(.03,.05,.07,0))).Append(new DerivativeAffineStep(1,0,new(false))),
 DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official raw defaults: tetra seed capture, four-axis folding, centered sphere fold, accumulated scale and captured C. All six rotation planes are editable.");
 public static OrbitRecipe MandelboxVariable()=>new("Mandelbox Variable",new OrbitProgram()
 .Append(new RationalFoldStep()).Append(new RationalSphereScaleStep())
 .Append(new EulerRotationStep(new(),new(false))).Append(new AccumulatorScaleStep())
 .Append(new AccumulatorUpdateStep(Gate:new(false,0,250))).Append(new PermutedCPixelStep(Gate:new(false)))
 .Append(new DerivativeAffineStep(1,0,new(false)))
 .Append(new FoldEventColorStep(new(),Inner:0,Outer:4,Gate:new(false))).Append(new CPixelStep(new(1,1,1,1))),
 DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official thumbnail fractal_2 geometry/defaults: variable maximum squared radius, time -0.5; other hybrid stages are not embedded. Optional rotated folds, C variation/rotation, rotation ramp and continuous coloring remain pending.");
 public static OrbitRecipe MandelbulbKaliMulti()=>new("Mandelbulb Kali Multi",new OrbitProgram()
 .Append(new PowerDerivativeStep()).Append(new AbsoluteStep(false,false,true,false))
 .Append(new PolarFirstStageStep(Order:4))
 .Append(new PolarSecondStageStep(Order:5,Asin:true,Atan2:true,Beta:-33.71*Math.PI/180))
 .Append(new PermutedCPixelStep(Gate:new(false))).Append(new CPixelStep(new(1,1,1,1))),
 DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official icon settings from commit 57bdc83de880945ea2731d2335ae2e7a2374b053: power 8, abs Z, ZXY first acos/atan, ZYX second asin/atan2, second beta -33.71 degrees, ordinary outer C. Material/camera/lighting remain independent.");
 public static OrbitRecipe AmazingSurfM3D()=>new("Amazing Surf M3D",new OrbitProgram()
 .Append(new ScaleRecurrenceStep()).Append(new FoldSnapshotStep(new(1,1,1),3))
 .Append(new TranslateStep(new())).Append(new StoredRadialScaleStep())
 .Append(new CPixelStep(new(1,1,1))).Append(new TranslateStep(new()))
 .Append(new ReverseEulerRotationStep(new())).Append(new SurfFoldColorStep(Gate:new(false,0,250))),
 DistanceProfile.Linear,OrbitColorProfile.ABoxEscape,100,"Official raw defaults: XY-only fold, stored radial scale, internal C and M3D rotation order. Optional timed axis sign flips remain pending; hybrid example lighting/materials are not embedded.");
 public static OrbitRecipe Mandelnest4D()=>new("Mandelnest 4D",new OrbitProgram()
 .Append(new SymmetricDifferenceFoldStep(new(),new(false))).Append(new AbsoluteStep(false,false,false,false,new(false)))
 .Append(new AxisTrigPower4DStep(Power:9,OutputCosMask:0)).Append(new TranslateStep(new(),new(true,0,250)))
 .Append(new CPixelStep(new(1,1,1,1),new(false))).Append(new MandelnestDerivativeStep(9))
 .Append(new DerivativeAffineStep(1,0,new(false))).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,
 "Official mandelnest4D IQbulbV2.fract fractal_1 parameters: power 9, sine W, external C enabled, full four-axis map, normalization, translation and final radial DE. The second IQbulb formula is not embedded. Optional radius/tetra seed replacement and hybrid distance accumulator remain pending.");
}
