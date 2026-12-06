// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Assign scene material identity independently of iteration/DE math.</summary>
public static class FieldOrbitMaterial{
 public static FieldGraph Apply(FieldGraph field,int id){
  field.Validate();if(id<0||id>65535)throw new ArgumentException("Orbit Material ID requires0(inherit) or1..65535.");
  if(!field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any())throw new ArgumentException("Orbit Material ID needs an Orbit Field from Steps, UserObjects or Fract Scene.");
  if(field.Root.PostOrder().Any(n=>n is PrimitiveFieldNode or MandelbulbFieldNode or OfficialFormulaFieldNode))throw new ArgumentException("Assign Orbit Material IDs before joining primitives or legacy formula fields; primitive material IDs use Primitive Field settings.");
  FieldNode Visit(FieldNode n)=>n switch{OrbitProgramFieldNode o=>o with{SceneMaterialId=id},FieldTransformNode x=>x with{Input=Visit(x.Input)},FieldRepeatNode x=>x with{Input=Visit(x.Input)},FieldLimitNode x=>x with{Input=Visit(x.Input)},CameraDistanceFieldNode x=>x with{Input=Visit(x.Input)},FieldThicknessNode x=>x with{Input=Visit(x.Input)},BooleanFieldNode x=>x with{A=Visit(x.A),B=Visit(x.B)},_=>n};
  var result=field with{Root=Visit(field.Root)};result.Validate();return result;
 }
}
