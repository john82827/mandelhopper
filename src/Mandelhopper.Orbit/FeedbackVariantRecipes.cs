// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record RadialDerivativeBoundStep(double Power=9,double Bias=1,int Mode=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"radial power derivative with additive or maximum bound";}
public sealed record PreviousLatitudeStep(double Gain=1,double Offset=0,bool BlendMode=false,double Blend=1,bool Asin=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"kosalos previous-orbit latitude";}
public sealed record FeedbackPolarStep(double Power=9,double LatitudeOffset=0,double SecondPower=1,bool CosineOutput=false,bool Additive=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"feedback latitude Cartesian power";}
public sealed record TriplexSquareStep(Vec4? Multiplier=null,double RadialBase=1,double RadiusShift=0,Vec4? Offset=null,bool Reverse=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"triplex squaring with hyperbolic planar radius";}
public sealed record TriplexProductStep(Vec4? Constant=null,bool FlipZ=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"non-trigonometric triplex product";}
public sealed record SnapshotDifferenceStep(int Slot=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"captured coordinate minus current coordinate";}
public sealed record RadiusCaptureStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"capture radius before optional folds";}
public sealed record AxisMinimumFoldStep(Axis Axis=Axis.Y,double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"minimum of coordinate and offset minus coordinate";}
public static partial class Recipes {
 public static OrbitRecipe MandelbulbKosalos()=>Kosalos(false);
 public static OrbitRecipe MandelbulbKosalosV2()=>Kosalos(true);
 private static OrbitRecipe Kosalos(bool v2)=>new(v2?"Mandelbulb Kosalos V2":"Mandelbulb Kosalos",new OrbitProgram().Append(new RadialDerivativeBoundStep()).Append(new PreviousLatitudeStep()).Append(new FeedbackPolarStep()).Append(new AxisTranslationStep(Axis.Z,0)).Append(new DerivativeAffineStep(1,1)).Append(new CPixelStep(new())),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official additive old-orbit latitude feedback, offset and derivative affine. V2 latitude alternatives are editable. Replacement/internal-C branches require paired internal derivative/map changes; pending in this release.");
 public static OrbitRecipe MandelbulbLambda()=>new("Mandelbulb Lambda",new OrbitProgram().Append(new RadialDerivativeBoundStep(Mode:2)).Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new OrbitCaptureStep()).Append(new ComponentScaleStep(new(1,1,1,1))).Append(new PolarCoordinateStep()).Append(new SnapshotDifferenceStep()).Append(new TriplexProductStep()).Append(new AxisPermutationStep(2,new(false,0,250))).Append(new AxisPermutationStep(5,new(false,0,250))).Append(new ComponentScaleStep(new(1,1,1,1))).Append(new IfsRotationStep(new(),new(false,0,250))).Append(new DerivativeAffineStep(1,0)).Append(new CPixelStep(new())),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official z minus polar power, followed by triplex multiplication. Max-bound derivative, captures, map, differences, swaps/signs and rotation are separate editable steps. Per-axis timed pre-abs remain pending.");
 public static OrbitRecipe MandelbulbPupukuNeutral()=>new("Mandelbulb Pupuku",new OrbitProgram()
 .Append(new RadiusCaptureStep())
 .Append(new AbsoluteStep(false,false,false,false,new(false,0,250)))
 .Append(new TranslateStep(new(),new(false,0,250)))
 .Append(new RadiusCaptureStep(new(false,0,250)))
 .Append(new PowerDerivativeStep(9,PreserveRadius:true,AbsolutePower:true))
 .Append(new PolarCoordinateStep(PreserveW:true))
 .Append(new AxisMinimumFoldStep(Gate:new(false)))
 .Append(new TranslateStep(new()))
 .Append(new ScaleStep(1,DerivativePolicy.MultiplyAbsolute,new(true,0,250)))
 .Append(new DerivativeAffineStep(1,0,new(false)))
 .Append(new WindowedLogDistanceStep(0,0,0,new(false)))
 .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Pupuku polar map with independent timed X/Y latitude mixing and cosine phase, pre-absolute/offset with optional radius recapture, minimum-Y fold, scale and optional distance. Default remains the upstream neutral map.");
 public static OrbitRecipe MandelbulbQuadrat()=>new("Mandelbulb Quadrat",new OrbitProgram().Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new RadiusDerivativeStep()).Append(new DerivativeAffineStep(1,1)).Append(new TriplexSquareStep()).Append(new IfsRotationStep(new())).Append(new DerivativeAffineStep(1,0,new(false))).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official planar triplex square, zero/negative-radius branches, offset and rotation. Optional second-axis pass and independently timed radial shifts remain pending.");
}
