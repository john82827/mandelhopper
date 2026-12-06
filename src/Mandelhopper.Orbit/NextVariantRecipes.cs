// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record StrictNearestOffsetStep(Vec4? A=null,Vec4? B=null,Vec4? C=null,Vec4? D=null,bool Fourth=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_v7 strict nearest offset";}
public sealed record PrimitiveDistanceStep(int Metric=0,double Radius=1,double Scale=1,bool Minimum=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_v6 / menger_v7 terminal primitive distance";}
public sealed record PositiveReflectStep(Axis Axis=Axis.X,double Offset=1,bool Negate=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"positive half-axis reflection and affine offset";}
public sealed record PositiveDiagonalStep(Axis A=Axis.X,Axis B=Axis.Y,double OffsetA=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_v6 diagonal half-plane reflection";}
public sealed record ComponentPolynomialStep(Vec4? Constant=null,Vec4? Linear=null,Vec4? Quadratic=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_pwr2_poly component polynomial";}
public sealed record SineSeparationStep(double Height=2,double Offset=0,double ZOffset=0,double Width=1,double Amplitude=.2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"jos_kleinian_v2 sinusoidal separation surface";}
public sealed record FoldConditionColorStep(int Mode=0,Vec4? Weights=null,int Start=0,int Stop=4,double XBound=3,double OtherBound=1,bool Alternate=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_v6 conditional fold events / menger_v7 persistent nearest flags";}
public static partial class Recipes {
 public static OrbitRecipe MengerV6()=>new("Menger V6",new OrbitProgram()
 .Append(new AxisScaleStep(Axis.Y,1)).Append(new ComponentScaleStep(new(.5,.5,.5,.5)))
 .Append(new RepeatBeginStep(8,true)).Append(new ScaleStep(3,DerivativePolicy.MultiplyAbsolute))
 .Append(new PositiveReflectStep(Axis.Y,2)).Append(new PositiveReflectStep(Axis.X,2,true))
 .Append(new IfsPlaneFoldStep(new(0,0,-1))).Append(new AxisTranslationStep(Axis.Z,2))
 .Append(new IfsPlaneFoldStep(new(0,.7071067811865476,-.7071067811865476)))
 .Append(new PositiveDiagonalStep(OffsetA:2)).Append(new FoldConditionColorStep(0))
 .Append(new PositiveReflectStep(Axis.X,1)).Append(new PositiveReflectStep(Axis.X,1)).Append(new FoldConditionColorStep(1))
 .Append(new PositiveDiagonalStep()).Append(new EulerRotationStep(new(0,20,0)))
 .Append(new RepeatEndStep()).Append(new PrimitiveDistanceStep()),DistanceProfile.Custom,OrbitColorProfile.ABoxEscape,100,
 "Official default eight-pass folded KIFS and outside-box distance. Plane normals, scale, offsets, repeat count and inner rotation are editable. Distinctive inner Y rotation preset and bounded official event coloring; optional pre-transform and polyfold pending.");
 public static OrbitRecipe MengerV7()=>new("Menger V7",new OrbitProgram()
 .Append(new ScaleStep(1.5,DerivativePolicy.MultiplySigned)).Append(new RepeatBeginStep(8,true))
 .Append(new AbsoluteStep(true,true,true,true)).Append(new EulerRotationStep(new()))
 .Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.Y,Axis.Z))
 .Append(new StrictNearestOffsetStep()).Append(new EulerRotationStep(new(0,0,15)))
 .Append(new ScaleStep(3,DerivativePolicy.MultiplySigned)).Append(new DerivativeAffineStep(1,0)).Append(new FoldConditionColorStep(2,Stop:4))
 .Append(new RepeatEndStep()).Append(new PrimitiveDistanceStep(1,0,Minimum:true)),DistanceProfile.Custom,OrbitColorProfile.ABoxEscape,100,
 "Official strict three-of-four nearest-offset selection, both rotation stages, signed DE scale and minimum Chebyshev distance. Distinctive post Z rotation preset and bounded official nearest-event coloring; optional early breaks, offset switching, sphere/mixed metric and C clipping pending.");
 public static OrbitRecipe MengerCrossKifs()=>new("Menger Cross KIFS",new OrbitProgram()
 .Append(new AbsoluteStep(false,true,true,false)).Append(new IfsPlaneFoldStep(new(.8660254037844386,-.5,0)))
 .Append(new AbsoluteStep(false,true,false,false)).Append(new IfsPlaneFoldStep(new(0,-.7071067811865476,.7071067811865476)))
 .Append(new OffsetAxisFoldStep(new(0,.5,0),Fraction:1,Axis:Axis.Y))
 .Append(new AffineOffsetStep(new(.8660254037844386,1.5,1.5)))
 .Append(new TranslateStep(new())).Append(new EulerRotationStep(new(),new(false))),DistanceProfile.Ifs,OrbitColorProfile.Default,10,
 "Official main triangular KIFS, reflected Y floor and scale about the cross offset. Optional first prism pass, extra X absolute/reflection and event-color branches pending.");
 public static OrbitRecipe MengerPwr2Poly()=>new("Menger Pwr2 Polynomial",new OrbitProgram()
 .Append(new ComponentPolynomialStep()).Append(new ComponentScaleStep(new(.25,.25,.25,.25)))
 .Append(new DerivativeAffineStep(4,1)).Append(new PermutedCPixelStep(Gate:new(false)))
 .Append(new RepeatBeginStep(1,true)).Append(new AbsoluteStep(true,true,true,true))
 .Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.Y,Axis.Z))
 .Append(new ScaleStep(3,DerivativePolicy.MultiplySigned)).Append(new SelectiveOffsetStep(new(2,2,2)))
 .Append(new EulerRotationStep(new(),new(false))).Append(new TranslateStep(new())).Append(new RepeatEndStep()),DistanceProfile.Ifs,OrbitColorProfile.Ifs,10,
 "Official default component polynomial (1+3z-2z squared)/4, affine DE and repeated Menger sponge. Polynomial coefficients are elementary editable controls. Optional cosine, Rodrigues rotation and signed/absolute polynomial branches pending.");
 public static OrbitRecipe JosKleinianV2()=>new("JosLeys-Kleinian V2",new OrbitProgram()
 .Append(new PeriodicWrapStep(new(2,1.9,2),new(-1,0,-1))).Append(new SineSeparationStep(Height:1.9,Offset:.073043))
 .Append(new QuadrayMinColorStep()).Append(new ReciprocalInversionStep())
 .Append(new ComponentScaleStep(new(1,-1,1,-1))).Append(new TranslateStep(new(-.073043,1.9)))
 .Append(new JosDistanceStep(1.9,.281385)),DistanceProfile.JosKleinian,OrbitColorProfile.Default,100000000,
 "Official V2 sinusoidal separation and XZ-preserving inversion. Practical cusp-preserving bailout preset 100000000 (upstream formula default is 10). Optional initial inversion, trigonometric warp, XZ swap and final signed Z fold pending.");
}
