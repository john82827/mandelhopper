// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Official complete-scene limits: L-infinity early distance outside;
/// max with that distance only inside the detail band. Not a Euclidean box CSG.</summary>
public sealed record FieldLimitNode(FieldNode Input,Vector4d Minimum,Vector4d Maximum):FieldNode {
 public override void Validate(int depth=0){
  if(depth>64||Input is null||!Minimum.IsFinite||!Maximum.IsFinite||Minimum.W!=0||Maximum.W!=0||Minimum.X>Maximum.X||Minimum.Y>Maximum.Y||Minimum.Z>Maximum.Z||new[]{Minimum.X,Minimum.Y,Minimum.Z,Maximum.X,Maximum.Y,Maximum.Z}.Any(x=>Math.Abs(x)>float.MaxValue/4))throw new ArgumentException("Field Limits requires finite ordered XYZ bounds and a source Field.");
  Input.Validate(depth+1);if(Input.PostOrder().Any(n=>n is FieldLimitNode))throw new ArgumentException("Use one outermost Field Limits around the complete scene.");
 }
 internal override void Flatten(List<FieldNode> nodes){Input.Flatten(nodes);nodes.Add(this);}
 public double BoxDistance(Vector4d point)=>Math.Max(Math.Max(Math.Max(point.X-Maximum.X,Minimum.X-point.X),Math.Max(point.Y-Maximum.Y,Minimum.Y-point.Y)),Math.Max(point.Z-Maximum.Z,Minimum.Z-point.Z));
 public static FieldGraph Apply(FieldGraph field,Vector4d minimum,Vector4d maximum){field.Validate();var result=field with{Root=new FieldLimitNode(field.Root,minimum,maximum)};result.Validate();return result;}
}
