// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record ConditionalClampFoldStep(Vec4 Size,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record NearestCellWrapStep(Vec4 Period,int Mask=7,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record LpNormScaleStep(double Power=2,double Exponent=2,double Minimum=.1,double Scale=1.1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record TubePlaneDistanceStep(int Metric=0,double Radius=0,double Offset=0,double Scale=.5,bool Minimum=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record ProductDistanceStep(double ProductOffset=0,double DenominatorOffset=.1,bool SquaredDenominator=false,bool Plane=false,double PlaneScale=.5,double PlaneOffset=0,bool Minimum=false,double Offset=0,StepGate? Gate=null,bool PlaneOnly=false):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record RadiusLiftStep(double DEOffset=.5,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record DiamondPlaneFoldStep(double Offset=0,double YOffset=0,double Limit=1,bool ReflectX=true,bool NegativeY=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 / reusable Kleinian operation";}
public sealed record SignedAxisOffsetStep(Axis Axis=Axis.W,double Offset=-.29,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"pseudo_kleinian4d / signed axis offset";}
public static partial class Recipes {
 public static OrbitRecipe PseudoKleinianMod2()=>new("Pseudo Kleinian Mod 2",new OrbitProgram()
 .Append(new SphericalFoldStep(.25,1,Gate:new(false))).Append(new ScaleStep(1,DerivativePolicy.MultiplyAbsolute,Gate:new(false)))
 .Append(new ClampBoxFoldStep(new(.7,.7,.7))).Append(new MinimumRadiusScaleStep())
 .Append(new ConditionalClampFoldStep(new(.7,.7,.7),new(false))).Append(new MinimumRadiusScaleStep(Gate:new(false)))
 .Append(new TranslateStep(new())).Append(new TgladFoldStep(new(.7,0,.6),Gate:new(false))),
 DistanceProfile.PseudoKleinian,OrbitColorProfile.Ifs,100,"Mod2 official thumbnail core with zero translation. Conditional reflection and post-fold remain independently editable; the Caves scene smoothing/hybrid preset is not substituted into this core. Optional prism, Benesi, varying spherical radius and event color pending.");
 public static OrbitRecipe PseudoKleinianMod3()=>new("Pseudo Kleinian Mod 3",new OrbitProgram()
 .Append(new SignedOffsetStep(new())).Append(new ClampBoxFoldStep(new(.7,.7,.7)))
 .Append(new MinimumRadiusScaleStep(Tweak:0)).Append(new TranslateStep(new()))
 .Append(new EulerRotationStep(new())).Append(new TubePlaneDistanceStep()),
 DistanceProfile.Custom,OrbitColorProfile.Ifs,100,"Mod3 nearest axis-cylinder/plane custom DE; optional sphere inversion, alternating offset, signed C, orbit-minimum and axis rotation are distinct editable operations. Bundled Mod3 pictures use additional DIFS stages, not represented by this standalone core.");
 public static OrbitRecipe PseudoKleinianMod5()=>new("Pseudo Kleinian Mod 5",new OrbitProgram()
 .Append(new NearestCellWrapStep(new(1.7,1.4,1.2)))
 .Append(new LpNormScaleStep(2.9,1.6,.1,.8,new(false,1,6)))
 .Append(new DiamondPlaneFoldStep(.6,Gate:new(false,1,7)))
 .Append(new MinimumRadiusScaleStep(.7,0,Gate:new(true,0,250)))
 .Append(new DerivativeAffineStep(1.1,0)),
 DistanceProfile.PseudoKleinian,OrbitColorProfile.Ifs,100,"Mod5 stable official wrap/inversion branch; Lp and diamond stages are independently enabled native operations. The complex bundled core is restored with Norm=True, Diamond=True, Inversion Stop=2. Optional initial inversion/polygon, varying scale, seed-signed offsets and alternate custom DE/color pending.");
 public static OrbitRecipe PseudoKleinianMod6()=>new("Pseudo Kleinian Mod 6",new OrbitProgram()
 .Append(new RepeatBeginStep(32,false)).Append(new SignedOffsetStep(new()))
 .Append(new TgladFoldStep(new(.7,.7,.7))).Append(new MinimumRadiusScaleStep(Tweak:0))
 .Append(new TranslateStep(new())).Append(new EulerRotationStep(new())).Append(new RepeatEndStep())
 .Append(new ProductDistanceStep(DenominatorOffset:.2,Plane:true,PlaneScale:.4,PlaneOnly:true)),
 DistanceProfile.Custom,OrbitColorProfile.Ifs,100,"Mod6 internal iterations keep their own derivative before product/plane DE. Plane scale derives from bundled example. Its second KaliBoxMod branch and optional initial inversion/alternating C/event colors are pending, not reproduced by this core.");
 public static OrbitRecipe PseudoKleinian4D()=>new("Pseudo Kleinian 4D",new OrbitProgram()
 .Append(new RadiusLiftStep(Gate:new(true,0,1))).Append(new SignedAxisOffsetStep())
 .Append(new TgladFoldStep(new(.7,.7,.7,1.9),true,true,true,true,new(true,0,50)))
 .Append(new MinimumRadiusScaleStep(.7)).Append(new PlaneRotationGroupStep())
 .Append(new TubePlaneDistanceStep(2)),
 DistanceProfile.Custom,OrbitColorProfile.Ifs,100,"4D radial W lift, four-axis fold, four-dimensional minimum radius, six-plane rotation and XYW cylinder/plane DE. Fold/radius derive from bundled 4D example. Optional inversion, alternating translation and event color pending.");
}
