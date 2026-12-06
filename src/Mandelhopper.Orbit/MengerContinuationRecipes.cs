// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record IterationAxisOffsetStep(Axis Axis=Axis.W,Vec4? Coefficients=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Cpara parabolic axis offset / menger4d_mod1";}
public static partial class Recipes {
 public static OrbitRecipe MengerV4()=>MengerOrdered(false);
 public static OrbitRecipe MengerV5()=>MengerOrdered(true);
 private static OrbitRecipe MengerOrdered(bool yFold){
  var off=yFold?new Vec4(1,.5,1):new Vec4(1,1,.5);
  var p=new OrbitProgram().Append(new TetraPairStep(Axis.X,Axis.Y,new(false,0,250))).Append(new TetraPairStep(Axis.X,Axis.Z,new(false,0,250))).Append(new SortPairStep(Axis.X,Axis.Y,Gate:new(false,0,250))).Append(new SortPairStep(Axis.X,Axis.Z,Gate:new(false,0,250))).Append(new AbsoluteStep(true,false,false,false,new(false,0,250))).Append(new AffineOffsetStep(new(1,0,0),Scale:2,Gate:new(false,0,250)))
   .Append(new AbsoluteStep()).Append(new TranslateStep(new())).Append(new EulerRotationStep(new(),new(false,0,250)))
   .Append(new SmoothSortPairStep(Axis.X,yFold?Axis.Z:Axis.Y,0)).Append(new SmoothSortPairStep(Axis.X,yFold?Axis.Y:Axis.Z,0)).Append(new SmoothSortPairStep(yFold?Axis.Z:Axis.Y,yFold?Axis.Y:Axis.Z,0))
   .Append(new EulerRotationStep(new())).Append(new OffsetAxisFoldStep(off,Fraction:1,Scaling:1,Negative:true,Axis:yFold?Axis.Y:Axis.Z)).Append(new AffineOffsetStep(off,Mask:yFold?5:3)).Append(new AxisScaleStep(yFold?Axis.Y:Axis.Z,3)).Append(new DerivativeAffineStep()).Append(new SignedOffsetStep(new(),Gate:new(false,0,250)));
  return new(yFold?"Menger V5":"Menger V4",p,DistanceProfile.Ifs,OrbitColorProfile.Ifs,10,"Official default difference ordering and shifted negative axis fold; editable optional octahedral pre-fold, rotations and signed offset. Variable-scale and additional distance branches remain pending.");
 }
 public static OrbitRecipe MengerOcto()=>new("Menger Octo",new OrbitProgram().Append(new TetraPairStep(Axis.X,Axis.Y)).Append(new TetraPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new AbsoluteStep(true,false,false,false)).Append(new AffineOffsetStep(new(1,0,0),Scale:2))
  .Append(new SignedOffsetStep(new(),Gate:new(false,0,250))).Append(new SphericalFoldStep(Gate:new(false,0,250))).Append(new ScaleStep(.8,DerivativePolicy.MultiplyAbsolute,new(false,0,250))).Append(new EulerRotationStep(new(),new(false,0,250)))
  .Append(new AbsoluteStep()).Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.Y,Axis.Z)).Append(new ScaleStep(3,DerivativePolicy.MultiplySigned)).Append(new SelectiveOffsetStep(new(2,2,2))).Append(new TranslateStep(new())).Append(new IterationWeightStep(Gate:new(false))),DistanceProfile.Ifs,OrbitColorProfile.Default,10,"Official octahedral fold followed by selectable Menger core. Optional sphere fold and rotation; animated sphere radius and event-color windows pending.");
 public static OrbitRecipe Menger4DMod1(){var p=Menger4D().Program;return new("Menger 4D Mod1",new OrbitProgram(new OrbitStep[]{new IterationAxisOffsetStep(Gate:new(false))}.Concat(p.Steps)),DistanceProfile.Ifs,OrbitColorProfile.Default,10,"Official default 4D Mod1 ordering, parabolic W axis offset and affine/Z mapping. Alternate W mapping and dimension-selective sphere metric pending.");}
 public static OrbitRecipe Menger4DMod2()=>new("Menger 4D Mod2",new OrbitProgram().Append(new AbsoluteStep()).Append(new TranslateStep(new(),new(true,0,250)))
  .Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.Y,Axis.Z)).Append(new SortPairStep(Axis.X,Axis.W)).Append(new SortPairStep(Axis.Y,Axis.W)).Append(new SortPairStep(Axis.Z,Axis.W))
  .Append(new PlaneRotationGroupStep(Gate:new(false,0,250))).Append(new AxisScaleStep(Axis.X,1)).Append(new AxisScaleStep(Axis.Y,1)).Append(new AxisScaleStep(Axis.W,1))
  .Append(new AffineOffsetStep(new(1,1,1,.5),Relative:false,Mask:11)).Append(new AxisScaleStep(Axis.Z,1)).Append(new OffsetAxisFoldStep(new(1,1,1,.5),Fraction:.5,Scaling:2,Negative:true)).Append(new AxisScaleStep(Axis.Z,3))
  .Append(new SphericalFoldStep(Gate:new(false,0,250))).Append(new DerivativeAffineStep()),DistanceProfile.Ifs,OrbitColorProfile.Default,100,"Official anisotropic XYW affine map, pre/post Z scaling and inverse-scale Z fold. Initial dimension embedding, separate Z height multiplier and event colors pending.");
}
