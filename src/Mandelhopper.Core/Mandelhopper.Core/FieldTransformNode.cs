// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
namespace Mandelhopper.Core;

/// <summary>Scene placement of a complete field, independent of orbit steps.</summary>
public sealed record FieldTransformNode(FieldNode Input,FieldAffine Transform):FieldNode {
 public override void Validate(int depth=0){
  if(depth>64||Input is null||Transform is null)throw new ArgumentException("Field Transform requires an input and affine transform, depth <=64.");
  Transform.Validate();Input.Validate(depth+1);
  if(HasMask(Input))throw new ArgumentException("Transform iteration fog masks separately; Field Transform does not accept embedded iteration fog masks.");
 }
 private static bool HasMask(FieldNode n)=>n switch{PrimitiveFieldNode p=>p.Primitive.IterationFogMask,FieldRepeatNode r=>HasMask(r.Input),FieldTransformNode t=>HasMask(t.Input),FieldThicknessNode t=>HasMask(t.Input),BooleanFieldNode b=>HasMask(b.A)||HasMask(b.B),_=>false};
 internal override void Flatten(List<FieldNode> nodes){Input.Flatten(nodes);nodes.Add(this);}
 public static FieldGraph Apply(FieldGraph field,FieldAffine transform){
  field.Validate();transform.Validate();
  if(field.IterationFogMasks?.Count>0)throw new ArgumentException("Field Transform does not accept auxiliary iteration fog masks.");
  if(transform==FieldAffine.Identity)return field;
  var result=field with{Root=new FieldTransformNode(field.Root,transform)};result.Validate();return result;
 }
}
