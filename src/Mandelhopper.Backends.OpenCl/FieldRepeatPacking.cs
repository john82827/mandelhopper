// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 // Negative node slot95 identifies an ordered transform/repeat coordinate program.
 // Existing positive affine payloads and graphs without repeats remain byte exact.
 static FieldGraph ExpandRepeats(FieldGraph field,out Dictionary<FieldNode,float[]> programs){
  var map=new Dictionary<FieldNode,float[]>(ReferenceEqualityComparer.Instance);programs=map;
  FieldNode Visit(FieldNode n,List<float[]> ops,double scale){
   List<float[]> Add(float[] op){var next=new List<float[]>(ops){op};return next;}
   FieldNode result=n switch{
    FieldTransformNode t=>t with{Input=Visit(t.Input,Add(new[]{0f}.Concat(t.Transform.Inverse().Values.Select(v=>(float)v)).Append(0f).ToArray()),scale*t.Transform.DistanceScale)},
    FieldRepeatNode r=>r with{Input=Visit(r.Input,Add(new[]{1f,(float)r.Periods.X,(float)r.Periods.Y,(float)r.Periods.Z,0,0,0,0,0,0,0,0,0,0}),scale)},
    FieldLimitNode x=>x with{Input=Visit(x.Input,ops,scale)},CameraDistanceFieldNode x=>x with{Input=Visit(x.Input,ops,scale)},FieldThicknessNode x=>x with{Input=Visit(x.Input,ops,scale)},
    BooleanFieldNode x=>x with{A=Visit(x.A,ops,scale),B=Visit(x.B,ops,scale)},
    OrbitProgramFieldNode x=>x with{},MandelbulbFieldNode x=>x with{},OfficialFormulaFieldNode x=>x with{},PrimitiveFieldNode x=>x with{},_=>throw new NotSupportedException("Unknown repeated field node.")};
   if(scale<1e-6||scale>1e6||!double.IsFinite(scale)||ops.Count>64)throw new ArgumentException("Repeated transform scale requires1e-6..1e6 and <=64 coordinate operations.");
   if(n is OrbitProgramFieldNode or MandelbulbFieldNode or OfficialFormulaFieldNode or PrimitiveFieldNode||n is BooleanFieldNode{OfficialEvaluation:true})map.Add(result,new[]{(float)scale,(float)ops.Count}.Concat(ops.SelectMany(x=>x)).ToArray());
   return result;
  }
  return field with{Root=Visit(field.Root,new(),1)};
 }
}
