// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Transient camera-relative official view_distance_min; it is not the frustum near plane.</summary>
public sealed record CameraDistanceFieldNode(FieldNode Input,Vector4d Eye,double MinimumDistance):FieldNode {
 public override void Validate(int depth=0){if(depth>64||Input is null||!Eye.IsFinite||Eye.W!=0||new[]{Eye.X,Eye.Y,Eye.Z}.Any(v=>!float.IsFinite((float)v))||!double.IsFinite(MinimumDistance)||MinimumDistance<1e-15||MinimumDistance>1e15)throw new ArgumentException("View Minimum Distance needs finite XYZ camera and1e-15..1e15 distance.");Input.Validate(depth+1);if(Input.PostOrder().Any(n=>n is CameraDistanceFieldNode))throw new ArgumentException("Use one final camera-distance limit, inside any outer Field Limits.");}
 internal override void Flatten(List<FieldNode> nodes){Input.Flatten(nodes);nodes.Add(this);}
 public static FieldGraph Apply(FieldGraph field,Vector4d eye,double minimum){field.Validate();FieldNode Inner(FieldNode n)=>n is CameraDistanceFieldNode old?new CameraDistanceFieldNode(old.Input,eye,minimum):new CameraDistanceFieldNode(n,eye,minimum);var result=field with{Root=field.Root is FieldLimitNode l?l with{Input=Inner(l.Input)}:Inner(field.Root)};result.Validate();return result;}
}
