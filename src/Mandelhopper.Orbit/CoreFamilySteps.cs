// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record PeriodicWrapStep(Vec4 Period,Vec4 Lower,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"jos_kleinian";}
public sealed record SeparationFoldStep(double Height=2,double Offset=0,double Width=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"jos_kleinian";}
public sealed record JosDistanceStep(double Height=2,double Tweak=.05,double MinimumDE=1,bool Spheres=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"compute_fractal / jos_kleinian";}
public sealed record MandalayFoldStep(Vec4 Size,Vec4 Gaps,bool Sequential=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandalay_box_v1";}
public sealed record ClampBoxFoldStep(Vec4 Size,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"pseudo_kleinian";}
public sealed record MinimumRadiusScaleStep(double RadiusSquared=.5,double Tweak=.05,double DistanceRadius=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"pseudo_kleinian";}
public sealed record ScatorMetricStep(int Mode=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"scator_power2";}
public sealed record ScatorPowerStep(bool Imaginary=false,Vec4? Multiplier=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"scator_power2";}
public sealed record MetricDistanceStep(double DEFactor=1,double DEOffset=1,double EscapeRadius=2,StepGate? Gate=null,int DistanceModel=0,bool VectorDE=false,double VectorScale=1):OrbitStep(Gate){public override string SourceKey=>"scator_power2";}
public sealed record RepeatBeginStep(int Count=8,bool InheritDE=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record RepeatEndStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record SphereTreeStopStep(double Radius=.6,double HeightScale=1,bool InsideTest=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record SpherePlaneInverseStep(double Numerator=1,double RotationDivisor=6,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record HexagonalWrapStep(double Scale=2,double HeightScale=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record KiteFoldStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}
public sealed record SphereDistanceStep(double DEFactor=1,bool Minimum=true,Vec4? EventColor=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree";}

public sealed record QuadrayMinColorStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"jos_kleinian";}
public sealed record MaxAxisDistanceStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandalay_box_v1";}
public static partial class Recipes
{
 public static OrbitRecipe JosKleinian()=>new("JosLeys-Kleinian",new OrbitProgram()
  .Append(new PeriodicWrapStep(new(2,1.9,2),new(-1,0,-1)))
  .Append(new SeparationFoldStep(1.9,.073043)).Append(new QuadrayMinColorStep()).Append(new ReciprocalInversionStep())
  .Append(new ComponentScaleStep(new(1,-1,-1,-1))).Append(new TranslateStep(new(-.073043,1.9)))
  .Append(new JosDistanceStep(1.9,.281385)),DistanceProfile.JosKleinian,OrbitColorProfile.Default,10,
  "Official jos_kleinian 001.fract core preset: height 1.9, offset .073043 and distance tweak .281385. Optional initial sphere inversion and specialized fold coloring remain pending.");
 public static OrbitRecipe MandalayBox()=>new("Mandalay Box V1",new OrbitProgram()
  .Append(new TgladFoldStep(new(1,1,1),true,true,true,true,new(false)))
  .Append(new MandalayFoldStep(new(.5,.5,.5),new()))
  .Append(new SphericalFoldStep()).Append(new ScaleStep(2,DerivativePolicy.MultiplyAbsolutePlusOne))
  .Append(new EulerRotationStep(new())).Append(new DerivativeAffineStep(1,0,new(false)))
  .Append(new MaxAxisDistanceStep()).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.Default,100,
  "Official signed axis fold, optional sequential folds, radial scale, rotation, DE correction and C pixel.");
 public static OrbitRecipe PseudoKleinian()=>new("Pseudo Kleinian",new OrbitProgram()
  .Append(new TgladFoldStep(new(1,1,1),true,true,false,false,new(false)))
  .Append(new ClampBoxFoldStep(new(.7,.7,.7))).Append(new MinimumRadiusScaleStep())
  .Append(new AxisScaleStep(Axis.Z,-1,new(false))).Append(new EulerRotationStep(new(),new(false)))
  .Append(new TranslateStep(new())),DistanceProfile.PseudoKleinian,OrbitColorProfile.Default,100,
  "Official core clamp fold/inversion and Pseudo Kleinian distance. Optional initial inversion, prism, alternate box fold and specialized fold coloring remain pending.");
 public static OrbitRecipe ScatorPower2(bool standardRadius=true)=>new("Scator Power2",new OrbitProgram()
  .Append(new ScatorMetricStep()).Append(new ScatorPowerStep())
  .Append(new PermutedCPixelStep(Gate:new(false))).Append(new MetricDistanceStep(DistanceModel:standardRadius?1:0)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Custom,OrbitColorProfile.Default,100,
  "Official scator coordinate map and C pixel; default StdR logarithmic DE with optional original custom metric DE. Vector-DE and alternating/permuted internal C are editable inside the native Cluster.");
 public static OrbitRecipe SphereTree()=>new("SphereTree",new OrbitProgram()
  .Append(new OrbitCaptureStep()).Append(new RepeatBeginStep()).Append(new SphereTreeStopStep())
  .Append(new SpherePlaneInverseStep()).Append(new HexagonalWrapStep()).Append(new KiteFoldStep())
  .Append(new ScaleStep(1,DerivativePolicy.MultiplySigned)).Append(new TranslateStep(new()))
  .Append(new RepeatEndStep()).Append(new SphereDistanceStep()).Append(new OrbitCaptureStep(Restore:true,Gate:new(false))),DistanceProfile.Custom,OrbitColorProfile.Default,100,
  "Official recursive sphere/plane inversion decomposed into repeat, stop test, hex wrap, kite fold, scale, offset and custom distance. Optional original-orbit restoration and full event-color weights are editable inside the native Cluster.");
}

public sealed record IfsRotationStep(Vec4 Degrees,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"algebra.cpp / SetRotation3";}
public sealed record OrbitCaptureStep(int Slot=0,bool Restore=false,bool ResetContext=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"spheretree / vicsek oldZ";}
public sealed record LogRadiusDistanceStep(double Offset=1,bool Minimum=true,bool UseForRendering=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"newton_pow3";}
public sealed record IterationWeightStep(double Scale=1,int IterationA=0,int IterationB=0,double WeightA=0,double WeightB=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"vicsek";}
public sealed record VicsekColorStep(bool Scaled=false,Vec4? Weights=null,Vec4? Bias=null,double Inner=.2,double Outer=.2,double MinimumRadius=.25,double MaximumRadius=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"vicsek";}
public sealed record PermutedCPixelStep(int Order=0,bool Alternate=false,Vec4? Multiplier=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"scator_power2";}
