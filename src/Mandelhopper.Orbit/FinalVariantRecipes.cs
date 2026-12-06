// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record NormalizedTrigPowerStep(double Power=8,double Dual=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelnest_full / normalized sine of scaled inverse sine";}
public sealed record ShortestSnapshotStep(int Slot=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"strict shortest candidate selection";}
public sealed record QuadrayCaptureStep(double Add=-1.3,Vec4? Offset=null,Vec4? Multiplier=null,bool AbsoluteAgain=false,bool KeepOrbit=false,double DEScale=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"aexion4d_v2 / initial quadray seed capture";}
public sealed record CrossPairSquareStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"aexion4d_v2 / paired complex square";}
public sealed record PineSquareStep(bool ThreeDimensionalRadius=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"benesi_pine_tree / quadratic YZ plane map";}
public sealed record BenesiBasisStep(bool Inverse=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"benesi_t1 / orthonormal basis change";}
public sealed record MagnitudeScaleStep(Vec4? Scale=null,double DEOffset=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"absolute scale with radial derivative ratio";}
public sealed record MandelbarSquareStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbar_v2 / conjugated quadratic plane map";}
public sealed record SeedSignOffsetStep(Vec4? Offset=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"component offset directed by initial C sign";}
public static partial class Recipes {
 public static OrbitRecipe MandelnestFull()=>new("Mandelnest Full",new OrbitProgram()
 .Append(new PowerDerivativeStep()).Append(new OrbitCaptureStep(0))
 .Append(new NormalizedTrigPowerStep()).Append(new TranslateStep(new()))
 .Append(new OrbitCaptureStep(1)).Append(new OrbitCaptureStep(0,true))
 .Append(new NormalizedTrigPowerStep(Dual:-1)).Append(new TranslateStep(new()))
 .Append(new ShortestSnapshotStep()).Append(new CPixelStep(new(1,1,1,1)))
 .Append(new SeedSignOffsetStep(new(),new(true))).Append(new DerivativeAffineStep(1,0,new(false))),
 DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official mandelnest_full.fract geometry: dual +/- normalized sine candidates, C after strict minimum-length selection. Optional C-before-selection branch remains pending; material/camera are independent.");
 public static OrbitRecipe Aexion4DV2()=>new("Aexion 4D V2",new OrbitProgram()
 .Append(new QuadrayCaptureStep()).Append(new PowerDerivativeStep(2,PreserveRadius:true))
 .Append(new CrossPairSquareStep()).Append(new DerivativeAffineStep(1,0))
 .Append(new CapturedSeedAddStep()),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10000,
 "Official raw defaults: capture absolute quadray C only at iteration zero, clear initial orbit, paired complex square and captured C. Keep Orbit exposes the official alternative seed and derivative adjustment.");
 public static OrbitRecipe BenesiPineTree()=>new("Benesi Pine Tree",new OrbitProgram()
 .Append(new PineSquareStep()).Append(new PermutedCPixelStep(1,false,new(1,.745614,.526316,0)))
 .Append(new PlaneRotationStep(Axis.Y,Axis.Z,0)),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,
 "Official benesi_pine_tree_001.fract C multiplier 1/.526316/.745614 applied before YZ swap; clockwise YZ angle remains editable.");
 public static OrbitRecipe BenesiT1PineTree()=>new("Benesi T1 Pine Tree",new OrbitProgram()
 .Append(new BenesiBasisStep(Gate:new(true,0,250))).Append(new MagnitudeScaleStep(Gate:new(true,0,250)))
 .Append(new EulerRotationStep(new(),new(false,0,250))).Append(new BenesiBasisStep(true,new(true,0,250)))
 .Append(new TranslateStep(new(-2,0,0),new(true,0,250))).Append(new PineSquareStep(true,new(true,0,250)))
 .Append(new PermutedCPixelStep(1,false,new(1,0,0,1),new(true,0,250)))
 .Append(new TranslateStep(new(),new(false))).Append(new EulerRotationStep(new(),new(false))),
 DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official benesi_t1_pine_tree_001.fract/raw defaults: T1 basis, absolute scale2, optional inner rotation, inverse basis/offset200, pine square and X-only C. Optional alternating C and timed cylindrical map pending.");
 public static OrbitRecipe MandelbarV2()=>new("Mandelbar V2",new OrbitProgram()
 .Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new MandelbarSquareStep())
 .Append(new TranslateStep(new())).Append(new EulerRotationStep(new()))
 .Append(new DerivativeAffineStep(1,1,new(false))).Append(new CPixelStep(new(1,1,1,1))),
 DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official raw defaults including the XY-axis zero branch, unconditional rotation and outer C; optional absolute axes and DE correction editable.");
}
