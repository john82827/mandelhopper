// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // Expand occurrences only for transformed graphs: the same source Field may be instanced
 // under several different parents. Reference identity must never alias their coordinates.
 private static FieldGraph ExpandTransforms(FieldGraph field,out Dictionary<FieldNode,(FieldAffine Inverse,double Scale)> frames){
  var map=new Dictionary<FieldNode,(FieldAffine,double)>(ReferenceEqualityComparer.Instance);frames=map;
  if(!field.Root.PostOrder().OfType<FieldTransformNode>().Any())return field;
  FieldNode Visit(FieldNode n,FieldAffine frame,double scale){
   FieldNode result=n switch{
    FieldTransformNode t=>t with{Input=Visit(t.Input,t.Transform.Inverse().Compose(frame),scale*t.Transform.DistanceScale)},
    CameraDistanceFieldNode view=>view with{Input=Visit(view.Input,frame,scale)},FieldLimitNode limits=>limits with{Input=Visit(limits.Input,frame,scale)},
    BooleanFieldNode b=>b with{A=Visit(b.A,frame,scale),B=Visit(b.B,frame,scale)},
    FieldThicknessNode t=>t with{Input=Visit(t.Input,frame,scale)},
    MandelbulbFieldNode x=>x with{},OfficialFormulaFieldNode x=>x with{},OrbitProgramFieldNode x=>x with{},PrimitiveFieldNode x=>x with{},
    _=>throw new ArgumentException("Unsupported transformed Field node.")};
   frame.Validate();if(scale<1e-6||scale>1e6)throw new ArgumentException("Nested Field Transform scale exceeds 1e-6..1e6.");
   if((n is BooleanFieldNode{OfficialEvaluation:true}||n is not BooleanFieldNode)&&n is not CameraDistanceFieldNode&&n is not FieldLimitNode&&n is not FieldTransformNode&&n is not FieldThicknessNode&&(frame!=FieldAffine.Identity||scale!=1))map.Add(result,(frame,scale));
   return result;
  }
  return field with{Root=Visit(field.Root,FieldAffine.Identity,1)};
 }
 // Slot95 is reserved in the 96-float node ABI; existing untransformed packing stays exact.
 private static string FieldTransformShaderSource(string source){
  const string signature="__attribute__((noinline)) MhSample mh_eval_graph(";
  int start=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",start,StringComparison.Ordinal);
  if(start<0||end<0)throw new InvalidOperationException("Missing Field evaluator for scene transforms.");
  string body=source[start..end];
  const string marker="int k=1+i*MH_NODE_STRIDE,type=(int)g[k];";
  if(!body.Contains(marker)||!body.Contains("else if(type==6)"))throw new InvalidOperationException("Field transform shader contract changed.");
  body=body.Replace("for(int i=0;i<count;i++){","float3 worldPoint=point;float worldDetail=detail;for(int i=0;i<count;i++){")
   .Replace(marker,marker+"int tf=(int)g[k+95];float3 point=worldPoint;float detail=worldDetail;if(tf>0){float4 hp=(float4)(worldPoint,1);point=(float3)(dot(vload4(0,g+tf),hp),dot(vload4(0,g+tf+4),hp),dot(vload4(0,g+tf+8),hp));detail=worldDetail/g[tf+12];}")
   .Replace("else if(type==6)","else if(type==7){MhSample out=stack[(int)g[k+1]];out.distance*=g[k+2];out.signedDistance*=g[k+2];stack[i]=out;}else if(type==6)");
  return FieldTransformColorSource(source[..start]+body+source[end..]);
 }
}
