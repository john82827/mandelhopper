// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record KifsEdgeFoldStep(double Size=1,double Gap=1,double ZOffset=0,bool SortZ=true,bool FoldZ=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandalay_kifs / sorted edge fold";}
public sealed record ScaledClampFoldStep(Vec4 Size,double Scale=1.2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"pseudo_kleinian_mod1 / clamp before scale";}
public static partial class Recipes {
 public static OrbitRecipe MandalayBoxV2()=>new("Mandalay Box V2",new OrbitProgram()
 .Append(new TgladFoldStep(new(1,1,1),true,true,false,false,new(false)))
 .Append(new MandalayFoldStep(new(.5,.5,.5),new(.15,.15,.15),false))
 .Append(new SphericalFoldStep(.25,1.25)).Append(new ScaleStep(2,DerivativePolicy.MultiplyAbsolutePlusOne))
 .Append(new EulerRotationStep(new())).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.Ifs,100,
 "Official V2 signed sequential fold and independently adjustable maximum spherical radius. Representative preset: sequential=false, gap=.15, maxR2=1.25. Optional varying scale, partial absolute axes and event color pending.");
 public static OrbitRecipe MandalayKifs()=>new("Mandalay KIFS",new OrbitProgram()
 .Append(new TgladFoldStep(new(),true,true,false,false,new(false)))
 .Append(new AbsoluteStep()).Append(new KifsEdgeFoldStep(Gap:.3,ZOffset:-.2))
 .Append(new SphericalFoldStep(.4,1)).Append(new ScaleStep(2.3,DerivativePolicy.MultiplyAbsolutePlusOne))
 .Append(new EulerRotationStep(new())).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.Ifs,100,
 "Official sorted octahedral edges, optional Z edge reflection, spherical scale and C pixel. Optional varying scale, partial absolute axes and custom max-axis distance pending.");
 public static OrbitRecipe PseudoKleinianMod1()=>new("Pseudo Kleinian Mod 1",new OrbitProgram()
 .Append(new ScaledClampFoldStep(new(.7,.7,.7),1))
 .Append(new MinimumRadiusScaleStep()).Append(new AxisScaleStep(Axis.Z,-1,new(false)))
 .Append(new TranslateStep(new())),DistanceProfile.PseudoKleinian,OrbitColorProfile.Ifs,100,
 "Official clamp-before-scale branch: scaleB1=1 and zero translation representative preset. Optional prism/Benesi/alternate folds/Menger transforms and event color pending.");
 public static OrbitRecipe PseudoKleinianMod4()=>new("Pseudo Kleinian Mod 4",new OrbitProgram()
 .Append(new SignedOffsetStep(new()))
 .Append(new TgladFoldStep(new(.7,.8,.7),true,true,true,true))
 .Append(new MinimumRadiusScaleStep()).Append(new TranslateStep(new())),DistanceProfile.PseudoKleinian,OrbitColorProfile.Ifs,100,
 "Official box-offset followed by Tglad reflection and minimum-radius inversion; zero box offset and Y fold limit=.8. Optional initial inversion, alternating translation, diamond folds and event color pending.");
 public static OrbitRecipe PseudoKleinianMod7()=>new("Pseudo Kleinian Mod 7",new OrbitProgram()
 .Append(new ClampBoxFoldStep(new(.7,.7,.7))).Append(new MinimumRadiusScaleStep())
 .Append(new ScaleStep(-1,DerivativePolicy.MultiplyAbsolute)).Append(new AxisScaleStep(Axis.Z,-1))
 .Append(new TranslateStep(new())),DistanceProfile.PseudoKleinian,OrbitColorProfile.Ifs,100,
 "Official negative scaled inversion with restored Z sign; representative scaleB1=1. Optional prism/Benesi/alternate folds and periodic event color pending.");
}
