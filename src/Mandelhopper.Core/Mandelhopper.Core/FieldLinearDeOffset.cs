// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Orbit;
namespace Mandelhopper.Core;
/// <summary>Official Hybrid analytic linear DE numerator: (radius-offset)/abs(DE).</summary>
public static class FieldLinearDeOffset {
 public static bool Supports(OrbitProgramFieldNode node)=>NineHybridCode.IsNine(node.Program)&&node.Distance==DistanceProfile.Linear&&!((NineHybridHeaderStep)node.Program.Steps[0]).Delta;
 public static bool RequiresAbsoluteDerivative(OrbitProgramFieldNode node){if(!Supports(node))return false;var enabled=node.Program.Steps.Skip(1).Take(9).Cast<NineHybridDescriptorStep>().Select(d=>d.Enabled).ToArray();bool found=false;int slot=-1;foreach(var step in node.Program.Steps){if(step is NineHybridBeginStep b)slot=b.Slot;else if(step is NineHybridEndStep)slot=-1;else if(step is OfficialKernelStep k&&k.Window.Enabled&&slot>=0&&enabled[slot]){found=true;if(k.OfficialDeFunction!=99)return false;}}return found;}
 public static void Validate(double offset){if(!double.IsFinite(offset)||!float.IsFinite((float)offset))throw new ArgumentException("Linear DE Offset needs a finite FLOAT32 number.");}
 public static FieldGraph Apply(FieldGraph field,double offset){field.Validate();Validate(offset);if(!field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(Supports))throw new ArgumentException("Linear DE Offset needs a completed analytic Linear-DE nine-slot Field. Delta/log/custom DE does not use the official offset; no estimator is forced.");
  FieldNode Visit(FieldNode n)=>n switch{OrbitProgramFieldNode o when Supports(o)=>o with{LinearDeOffset=offset},CameraDistanceFieldNode x=>x with{Input=Visit(x.Input)},FieldLimitNode x=>x with{Input=Visit(x.Input)},FieldTransformNode x=>x with{Input=Visit(x.Input)},FieldRepeatNode x=>x with{Input=Visit(x.Input)},FieldThicknessNode x=>x with{Input=Visit(x.Input)},BooleanFieldNode x=>x with{A=Visit(x.A),B=Visit(x.B)},_=>n};
  var result=field with{Root=Visit(field.Root)};result.Validate();return result;
 }
}
