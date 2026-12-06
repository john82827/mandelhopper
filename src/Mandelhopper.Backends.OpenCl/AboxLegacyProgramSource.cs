// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Text;
using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
// Preserve the delivered Mod11/13 shader bytes and cache keys.
public sealed partial class OpenClMandelbulb {
 private static string AboxOnlyLegacyProgramSource(string source){
  source=LegacyAboxProgramSource(source);
  string Body(string signature,string body){
   int at=source.IndexOf(signature,StringComparison.Ordinal),start=source.IndexOf('{',at),end=start,depth=1;
   if(at<0)throw new InvalidOperationException("Missing ABox program function "+signature);
   while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}
   if(depth!=0)throw new InvalidOperationException("Malformed ABox program function");
   return source[..(start+1)]+body+source[end..];
  }
  source=Body("float4 mh_orbit_step(","return g[k+5]==29.0f?mh_abox_continuation_step_0(z,g,k,i,de,color,cv,state):mh_abox_continuation_step_1(z,g,k,i,de,color,cv,state);");
  source=Body("float4 mh_orbit_tangent(","return v;");
  source=Body("int mh_orbit_tree_fixed_point_safe(","return 0;");
  source=Body("int mh_orbit_polynomial_tangent_supported(","return 0;");
  source=Body("MhSample mh_eval_graph(","return mh_abox_continuation_sample(point,g,detail);");
  source=Body("MhSample mh_field(","return mh_abox_continuation_sample(point,graph,detail);");
  source=Body("MhSample mh_field_profile(","return mh_abox_continuation_sample(point,graph,detail);");
  // The family validator excludes legacy metadata and all non-Orbit nodes.
  // Keep coloring's existing Orbit arithmetic, but eliminate unrelated formula
  // dispatch and its register pressure from this dedicated GPU program.
  return source.Replace("int formulaType=1,kind=0,programK=0;","int formulaType=5,kind=0,programK=0;",StringComparison.Ordinal)
   .Replace("formulaType=type;","formulaType=5;",StringComparison.Ordinal);
 }
 private static readonly int[][] LegacyAboxContinuationLayouts = [
  [79,107,171,67,179,80,0,63,178,5,87,10],
  [172,81,171,67,140,87,173,174,0,63,19,14,10]
 ];
 // Unroll only the operation order. Reuse the interpreter's exact arithmetic;
 // every parameter and gate remains in the native Cluster's runtime buffer.
 private static string LegacyAboxProgramSource(string source) {
  string Operation(int op) {
   int function=source.IndexOf((op>=79&&op<=97||op>=138&&op<=144)?"float4 mh_box_atomic_step(":"__attribute__((noinline)) float4 mh_orbit_step(",StringComparison.Ordinal);
   int at=source.IndexOf("if(op=="+op+")",function,StringComparison.Ordinal);
   if(at<0)throw new InvalidOperationException("Missing ABox elementary operation "+op);
   int begin=at+("if(op=="+op+")").Length,end=begin;
   if(source[begin]=='{') {int depth=1;while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}}
   else end=source.IndexOf(';',begin);
   if(end<begin)throw new InvalidOperationException("Malformed ABox elementary operation "+op);
   return source[begin..(end+1)];
  }
  var steps=new StringBuilder();
  for(int layout=0;layout<LegacyAboxContinuationLayouts.Length;layout++) {
   steps.Append("__attribute__((always_inline)) float4 mh_abox_continuation_step_").Append(layout).Append("(float4 z,__constant float*g,int k,int i,float*de,float*color,float4 cv,MhOrbitState*state){int base=(int)g[k+1];\n");
   for(int j=0;j<LegacyAboxContinuationLayouts[layout].Length;j++)steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";if(p[1]!=0&&i>=p[2]&&i<p[3])").Append(Operation(LegacyAboxContinuationLayouts[layout][j])).Append("}\n");
   steps.Append("return z;}\n");
  }
  const string stepSignature="__attribute__((noinline)) float4 mh_orbit_step(";
  int stepAt=source.IndexOf(stepSignature,StringComparison.Ordinal);
  source=source.Insert(stepAt,steps.ToString());
  stepAt=source.IndexOf(stepSignature,StringComparison.Ordinal);
  int stepBody=source.IndexOf('{',stepAt)+1;
  source=source.Insert(stepBody,"if(g[k+5]==29.0f)return mh_abox_continuation_step_0(z,g,k,i,de,color,cv,state);if(g[k+5]==30.0f)return mh_abox_continuation_step_1(z,g,k,i,de,color,cv,state);\n");
  const string sample="""
  __attribute__((always_inline)) MhSample mh_abox_continuation_sample(float3 point,__constant float*g,float detail){
   const int k=1;__constant float*f=g+7;float4 z=(float4)(point,f[14]);float4 cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
   float de=1,color=1;int it,maxiter=1;MhOrbitState state=mh_orbit_state();
   for(it=0;it<(int)f[3];it++){z=g[6]==29.0f?mh_abox_continuation_step_0(z,g,k,it,&de,&color,cv,&state):mh_abox_continuation_step_1(z,g,k,it,&de,&color,cv,&state);if(length(z)>f[4]){maxiter=0;break;}}
   float r=length(z),d=de>0?r/de:0;return (MhSample){z,de,r,fmax(d,0.0f),it+1,maxiter,maxiter!=0?-detail:d};
  }
  """;
  const string sampleSignature="__attribute__((noinline)) MhSample mh_eval_graph(";
  int sampleAt=source.IndexOf(sampleSignature,StringComparison.Ordinal);source=source.Insert(sampleAt,sample);
  sampleAt=source.IndexOf(sampleSignature,StringComparison.Ordinal);int sampleBody=source.IndexOf('{',sampleAt)+1;
  source=source.Insert(sampleBody,"if(mh_graph_count(g)==1&&g[1]==5.0f&&(g[6]==29.0f||g[6]==30.0f))return mh_abox_continuation_sample(point,g,detail);\n");
  // Render sampling bypasses the generic 64-node stack and its call frame.
  foreach(string signature in new[]{"MhSample mh_field(","MhSample mh_field_profile("}){
   int at=source.IndexOf(signature,StringComparison.Ordinal),body=source.IndexOf('{',at)+1;
   if(at<0)throw new InvalidOperationException("Missing ABox field dispatcher");
   source=source.Insert(body,"if(mh_graph_count(graph)==1&&graph[1]==5.0f&&(graph[6]==29.0f||graph[6]==30.0f))return mh_abox_continuation_sample(point,graph,detail);");
  }
  return source;
 }
}
