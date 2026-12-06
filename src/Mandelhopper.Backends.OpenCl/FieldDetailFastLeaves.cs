// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // For these profiles escape radius >=2 gives d>=0 outside, and the
 // iteration-interior signed surrogate is -detail. Thus after dilation
 // the cutter satisfies signedDistance >= -Thickness-detail.
 static bool DetailSignedBound(FieldNode input)=>input is OrbitProgramFieldNode n
  &&n.Iteration.Bailout>=2&&n.Distance is DistanceProfile.Linear or DistanceProfile.Logarithmic or DistanceProfile.Ifs
  &&n.Program.Steps.Where(s=>s.Window.Enabled).All(s=>s is BoxFoldStep or SphericalFoldStep or ScaleStep or CPixelStep or TgladFoldStep or SurfScaleStep or EulerRotationStep or AbsoluteStep or SortPairStep or TetraPairStep or TranslateStep or ConditionalOffsetStep or BulbPowerStep);
 // Only opt-in detail graphs; edited or unmatched steps stay in the interpreter.
 static FieldNode ExactDetailLeaf(OrbitProgramFieldNode leaf){
  if(leaf.RadiusColorFactor!=0)return null;var steps=leaf.Program.Steps.Where(s=>s.Window.Enabled).ToArray();if(steps.Any(s=>s.Window.Start!=0||s.Window.Stop!=int.MaxValue))return null;
  var it=leaf.Iteration;
  if(it.InitialW!=0||it.Julia||it.ConstantMultiplier!=new Vector4d(1,1,1,1))return null;
  if(leaf.Distance==DistanceProfile.Linear&&steps is [BoxFoldStep box,SphericalFoldStep sphere,ScaleStep {Derivative:DerivativePolicy.MultiplyAbsolutePlusOne} scale,CPixelStep cp]&&scale.Factor is -2 or 2&&box.Limit==1&&box.Value==2&&sphere.MinRadiusSquared==.25&&sphere.FixedRadiusSquared==1&&(sphere.Center??new())==new Vec4()&&cp.Multiplier==new Vec4(1,1,1,1)){var m=it.ConstantMultiplier;var c=cp.Multiplier;return new OfficialFormulaFieldNode(new(OfficialFormulaKind.Mandelbox,scale.Factor,Math.Sqrt(sphere.MinRadiusSquared),Math.Sqrt(sphere.FixedRadiusSquared),new((sphere.Center??new()).X,(sphere.Center??new()).Y,(sphere.Center??new()).Z,(sphere.Center??new()).W),FoldingLimit:box.Limit,FoldingValue:box.Value,BoxFoldColor:new((box.EventColor??new()).X,(box.EventColor??new()).Y,(box.EventColor??new()).Z),InnerSphereColor:sphere.InnerColor,OuterSphereColor:sphere.OuterColor),it with{AddConstant=true,ConstantMultiplier=new(m.X*c.X,m.Y*c.Y,m.Z*c.Z,m.W*c.W)});}
  // Menger remains interpreted: the existing direct kernel fuses scale/offset
  // and amplifies a small float difference over its recursive passes.
  if(leaf.Distance==DistanceProfile.Ifs&&steps is [TetraPairStep {A:Axis.X,B:Axis.Y},TetraPairStep {A:Axis.X,B:Axis.Z},TetraPairStep {A:Axis.Y,B:Axis.Z},ScaleStep {Derivative:DerivativePolicy.MultiplyAbsolute,Factor:2} sc,TranslateStep off]&&off.Offset.W==0)return new OfficialFormulaFieldNode(new(OfficialFormulaKind.Sierpinski3D,sc.Factor,Offset:new(-off.Offset.X,-off.Offset.Y,-off.Offset.Z),OffsetStop:int.MaxValue),it);
  return null;
 }
}
