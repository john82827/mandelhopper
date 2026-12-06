// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record MagnitudeSortPairStep(Axis A=Axis.X,Axis B=Axis.Z,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sort two coordinates by descending magnitude";}
public sealed record AlignAxisSignStep(Axis Reference=Axis.X,Axis Target=Axis.Y,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"align target coordinate sign with reference";}
public sealed record MetricComponentScaleStep(Vec4? Multiplier=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"coordinate scale with length ratio derivative";}
public sealed record RadialOffsetStep(double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"subtract radial offset without modifying derivative";}
public sealed record PreviousOrbitConstantStep(Vec4? Multiplier=null,int Reset=0,int SaveStart=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"add previous captured orbit and advance memory";}
public sealed record PolarPowerSumStep(Vec4? Weights=null,int Mask=15,Vec4? Angles=null,Vec4? Scales=null,bool Alternate=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"weighted Cartesian sum of polar powers one through four";}
public sealed record PowerSumDerivativeStep(Vec4? Weights=null,int Mask=15,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"weighted analytic derivative for powers one through four";}
public sealed record AngularRadiusStep(Vec4? Harmonics=null,Vec4? Powers=null,int PowerMask=0,bool Reciprocal=false,double RadiusFactor=1,double Amplitude=0,bool Swap=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"azimuth harmonics modifying captured radius and derivative";}
public static partial class Recipes {
 public static OrbitRecipe MandelbulbJuliabulb()=>new("Mandelbulb Juliabulb",new OrbitProgram()
 .Append(new PowerDerivativeStep(9,Gate:new(true,0,250)))
 .Append(new PolarCoordinateStep(Gate:new(true,0,250)))
 .Append(new PowerDerivativeStep(2,Offset:0,Gate:new(true,0,250)))
 .Append(new MetricComponentScaleStep(Gate:new(true,0,250)))
 .Append(new MagnitudeSortPairStep(Axis.X,Axis.Z,new(true,0,250)))
 .Append(new MagnitudeSortPairStep(Axis.X,Axis.Y,new(true,0,250)))
 .Append(new MagnitudeSortPairStep(Axis.Y,Axis.Z,new(true,0,250)))
 .Append(new AlignAxisSignStep(Axis.X,Axis.Z,new(true,0,250)))
 .Append(new AlignAxisSignStep(Axis.X,Axis.Y,new(true,0,250)))
 .Append(new QuadraticStep(QuadraticKind.Products3D,new(1,1,1,1),new(true,0,250)))
 .Append(new ComponentScaleStep(new(1,2,2,1),Gate:new(true,0,250)))
 .Append(new TranslateStep(new(),new(true,0,250)))
 .Append(new RadialOffsetStep()).Append(new ScaleStep(1,DerivativePolicy.MultiplyAbsolute))
 .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official polar power followed by enabled Sym4: metric scale, magnitude sort, sign alignment and quadratic product are separate. Optional Sym3 and internal C remain pending.");
 public static OrbitRecipe MandelbulbPlusZ()=>new("Mandelbulb Plus Z",new OrbitProgram()
 .Append(new PowerDerivativeStep(2)).Append(new AbsoluteStep(false,false,false,false,new(false)))
 .Append(new OrbitCaptureStep()).Append(new PolarCoordinateStep(2,2,2,Output:2))
 .Append(new PreviousOrbitConstantStep()).Append(new TranslateStep(new(),new(true,0,250)))
 .Append(new AxisScaleStep(Axis.Z,1)).Append(new DerivativeAffineStep(1,0,new(false)))
 .Append(new CPixelStep(new())),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official previous-orbit feedback with reset/save controls, two output layouts, timed offset and Z scale. Outer C is disabled by official default.");
 public static OrbitRecipe MandelbulbPower1234Neutral()=>new("Mandelbulb Power 1234",new OrbitProgram()
 .Append(new RadiusCaptureStep()).Append(new AbsoluteStep(false,false,false,false,new(false)))
 .Append(new PowerSumDerivativeStep()).Append(new PolarPowerSumStep())
 .Append(new AxisPermutationStep(2,new(false,0,250))).Append(new AxisPermutationStep(5,new(false,0,250)))
 .Append(new ComponentScaleStep(new(1,1,1,1))).Append(new TranslateStep(new()))
 .Append(new IfsRotationStep(new(),new(false,0,250))).Append(new DerivativeAffineStep(1,0,new(false)))
 .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official weighted powers 1/2/3/4 and separate analytic derivative. Shared weights/mask drive both operations. Optional internal C remains pending.");
 public static OrbitRecipe MandelbulbSinCosV2Neutral()=>SinCosContinuation(false);
 public static OrbitRecipe MandelbulbSinCosV3Neutral()=>SinCosContinuation(true);
 private static OrbitRecipe SinCosContinuation(bool v3)=>new(v3?"Mandelbulb Sin Cos V3":"Mandelbulb Sin Cos V2",new OrbitProgram()
 .Append(new RadiusCaptureStep())
 .Append(new SignedAxisInsetStep(Gate:new(false,0,250)))
 .Append(new AngularRadiusStep(Gate:new(false,0,250)))
 .Append(new PowerDerivativeStep(9,PreserveRadius:true))
 .Append(new PolarBasisStep())
 .Append(new OrbitCaptureStep(1,true,Gate:new(true,0,250)))
 .Append(new CachedRadialScaleStep(v3?new(true,0,250):new(false,0,250)))
 .Append(new SnapshotBlendStep(Weights:v3?new(1,1,1,1):new(1,1,0,0),Scaled:v3,Gate:new(false,0,250)))
 .Append(new CachedTrigAxisStep(Gate:new(false,0,250)))
 .Append(new CachedCylinderStep(v3,new(false,0,250)))
 .Append(new CachedTrigScaleStep(Cosine:v3,Blend:v3,Gate:new(false,0,250)))
 .Append(new CachedRadialScaleStep(v3?new(false,0,250):new(true)))
 .Append(new TranslateStep(new())).Append(new CPixelStep(new(1,1,1,1)))
 .Append(new AxisScaleStep(Axis.Z,1)).Append(new DerivativeAffineStep(1,0,new(false)))
 .Append(new WindowedLogDistanceStep(0,0,250,new(false))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official T/G/J target, interpolation and cylindrical stages with shared cached polar basis; V3 signed pre-inset and radius harmonics, separate DE/C and optional auxiliary distance. Neutral official defaults retained.");
}
