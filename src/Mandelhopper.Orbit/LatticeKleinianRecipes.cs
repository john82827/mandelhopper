// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record LatticeSeedStep(bool SphereCells=false,double DEOffset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record LatticeRemainderStep(bool SphereCells=false,double Period=3,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record LatticeDistanceStep(bool SphereCells=false,double Radius=1,StepGate? Gate=null,bool SphereCut=false,double CutRadius=1):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record LatticeRestoreStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record LatticeFinishStep(bool Crop=false,double Radius=1,double Scale=1,bool Minimum=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record LegacyCellWrapStep(Vec4? Box=null,double Height=2,bool SkipXY=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record TwoAxisSeparationStep(double Height=2,double Offset=0.25,double Width=1,double Amplitude=.2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record PlaneDEStep(double Height=2,double Offset=0,double Tweak=.05,double MinimumDE=1,bool Spheres=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public sealed record CylinderDEStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber official lattice / Kleinian elementary operation";}
public static partial class Recipes {
 public static OrbitRecipe MengerV2()=>LatticeMenger(false);
 public static OrbitRecipe MengerV3()=>LatticeMenger(true);
 static OrbitRecipe LatticeMenger(bool sphere)=>new(sphere?"Menger V3":"Menger V2",new OrbitProgram()
 .Append(new AbsoluteStep(true,true,sphere,false)).Append(new ScaleStep(1,sphere?DerivativePolicy.MultiplySigned:DerivativePolicy.MultiplyAbsolute))
 .Append(new LatticeSeedStep(sphere)).Append(new RepeatBeginStep(8,true))
 .Append(new TranslateStep(new(),sphere?null:new(false)))
 .Append(new LatticeRemainderStep(sphere)).Append(new LatticeDistanceStep(sphere))
 .Append(new ScaleStep(1,DerivativePolicy.MultiplySigned))
 .Append(new DerivativeAffineStep(3,0)).Append(new LatticeRestoreStep()).Append(new RepeatEndStep())
 .Append(new LatticeFinishStep(sphere,sphere?2:1)),DistanceProfile.Custom,OrbitColorProfile.Default,100,
 "Official eight-pass periodic cross carving (V2) or persistent spherical void distance (V3). Outer orbit is preserved. V2 keeps spherical carving optional; the default is the solid cross-carved form. Pre polyfold, rotation, alternate cropping and optional event coloring pending.");
 public static OrbitRecipe JosKleinianV3()=>JosAxisRecipe(false);
 public static OrbitRecipe JosKleinianV4()=>JosAxisRecipe(true);
 static OrbitRecipe JosAxisRecipe(bool v4)=>new(v4?"JosLeys-Kleinian V4":"JosLeys-Kleinian V3",new OrbitProgram()
 .Append(new LegacyCellWrapStep(new(1,1,1),Height:v4?1.933333:1.98))
 .Append(new TwoAxisSeparationStep(Height:v4?1.933333:1.98,Offset:v4?.1:-.05,Amplitude:v4?.1:.2))
 .Append(new ScaleStep(v4?1:.93,DerivativePolicy.MultiplyAbsolute)).Append(new ReciprocalInversionStep())
 .Append(new ComponentScaleStep(new(1,-1,-1,-1))).Append(new TranslateStep(new(v4?-.1:.05,0,v4?1.933333:1.98)))
 .Append(new PlaneDEStep(Height:v4?1.933333:1.98)),DistanceProfile.Custom,OrbitColorProfile.Default,10,
 "Official Z-height wrapped Kleinian map with independent plane DE. Core parameter subset from the bundled V3 SphereGrid and V4 sphInv examples. These are not the complete hybrid/inverted scenes. Initial inversion, varying scale, extra folds and optional event color pending.");
 public static OrbitRecipe PseudoKleinianStdDE()=>new("Pseudo Kleinian stdDE",new OrbitProgram()
 .Append(new ClampBoxFoldStep(new(.7,.7,.7))).Append(new MinimumRadiusScaleStep())
 .Append(new TranslateStep(new())).Append(new CylinderDEStep()),DistanceProfile.Custom,OrbitColorProfile.Default,100,
 "Official clamp reflection, minimum radius inversion and cylindrical standard distance, distinct from the Pseudo Kleinian product distance. Pre Benesi/prism/Menger transforms, scaleB1 and alternate sequential folds pending.");
}
