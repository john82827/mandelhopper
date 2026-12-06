// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Text;
using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 public bool AboxProgramsOnly {get;}
 public int AboxProgramLayout {get;}
 public static int GetAboxProgramLayout(Mandelhopper.Core.FieldGraph field)=>CanUseAboxContinuationProgram(field)?AboxContinuationLayout(((Mandelhopper.Core.OrbitProgramFieldNode)field.Root).Program):-1;
 private static string AboxOnlyProgramSource(string source,int fixedLayout=-1){
  source=AboxProgramSource(source,fixedLayout);
  string Body(string signature,string body){
   int at=source.IndexOf(signature,StringComparison.Ordinal),start=source.IndexOf('{',at),end=start,depth=1;
   if(at<0)throw new InvalidOperationException("Missing ABox program function "+signature);
   while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}
   if(depth!=0)throw new InvalidOperationException("Malformed ABox program function");
   return source[..(start+1)]+body+source[end..];
  }
  source=Body("float4 mh_orbit_step(",AboxStepDispatch("g[k+5]","i","return ",fixedLayout)+"return z;");
  source=Body("float4 mh_orbit_tangent(","return v;");
  source=Body("int mh_orbit_tree_fixed_point_safe(","return 0;");
  source=Body("int mh_orbit_polynomial_tangent_supported(","return 0;");
  source=Body("MhSample mh_eval_graph(",fixedLayout>=26?"return mh_official_hybrid_sample(point,g,1,detail,polynomialMethod);":fixedLayout==15?"return mh_octopus_sample(point,g,detail,polynomialMethod);":"return mh_abox_continuation_sample(point,g,detail);");
  source=Body("MhSample mh_field(",fixedLayout>=26?"return mh_official_hybrid_sample(point,graph,1,detail,1);":fixedLayout==15?"return mh_octopus_sample(point,graph,detail,1);":"return mh_abox_continuation_sample(point,graph,detail);");
  source=Body("MhSample mh_field_profile(",fixedLayout>=26?"return mh_official_hybrid_sample(point,graph,1,detail,method);":fixedLayout==15?"return mh_octopus_sample(point,graph,detail,method);":"return mh_abox_continuation_sample(point,graph,detail);");
  // The family validator excludes legacy metadata and all non-Orbit nodes.
  // Keep coloring's existing Orbit arithmetic, but eliminate unrelated formula
  // dispatch and its register pressure from this dedicated GPU program.
  return source.Replace("int formulaType=1,kind=0,programK=0;","int formulaType=5,kind=0,programK=0;",StringComparison.Ordinal)
   .Replace("formulaType=type;","formulaType=5;",StringComparison.Ordinal);
 }
 private static readonly int[][] AboxContinuationLayouts = [
  [79,107,171,67,179,80,0,63,178,5,87,10],
  [172,81,171,67,140,87,173,174,0,63,19,14,10],
  Layout(Recipes.AboxMod12().Program),
  Layout(Recipes.AboxMod14().Program),
  Layout(Recipes.AboxMod15().Program),
  Layout(Recipes.AboxTetra4D().Program),
  Layout(Recipes.MandelboxVariable().Program),
  Layout(Recipes.AmazingSurfM3D().Program),
  Layout(Recipes.MandelnestFull().Program),
  Layout(Recipes.Aexion4DV2().Program),
  Layout(Recipes.BenesiPineTree().Program),
  Layout(Recipes.BenesiT1PineTree().Program),
  Layout(Recipes.MandelbarV2().Program),
  Layout(Recipes.SphereTreeV4().Program),
  Layout(Recipes.SphereTreeV5().Program),
  Layout(Recipes.AexionOctopusMod().Program),
  Layout(Recipes.MandelboxMenger().Program),Layout(Recipes.BoxFoldBulbMenger().Program),Layout(Recipes.MandelbulbQuaternion().Program),Layout(Recipes.AboxKlein().Program),Layout(Recipes.AmazingSurfKlein().Program),
  Layout(Recipes.Hybrid(151).Recipe.Program),Layout(Recipes.Hybrid(152).Recipe.Program),Layout(Recipes.Hybrid(153).Recipe.Program),Layout(Recipes.Hybrid(154).Recipe.Program),Layout(Recipes.Hybrid(155).Recipe.Program),
  Layout(Recipes.Hybrid(156).Recipe.Program),Layout(Recipes.Hybrid(157).Recipe.Program),Layout(Recipes.Hybrid(158).Recipe.Program),Layout(Recipes.Hybrid(159).Recipe.Program),Layout(Recipes.Hybrid(160).Recipe.Program),
  Layout(Recipes.ImageHybrid(161).Recipe.Program),Layout(Recipes.ImageHybrid(162).Recipe.Program),Layout(Recipes.ImageHybrid(163).Recipe.Program),Layout(Recipes.ImageHybrid(164).Recipe.Program),Layout(Recipes.ImageHybrid(165).Recipe.Program),Layout(Recipes.Image99(166).Recipe.Program),Layout(Recipes.Image99(167).Recipe.Program),Layout(Recipes.Image99(168).Recipe.Program),Layout(Recipes.Image99(169).Recipe.Program),Layout(Recipes.FractalTransform100(170).Recipe.Program),Layout(Recipes.FractalTransform100(171).Recipe.Program),Layout(Recipes.FractalTransform100(172).Recipe.Program),Layout(Recipes.FractalTransform100(173).Recipe.Program)
 ];
 private static int[] Layout(OrbitProgram program)=>InstructionPacking.Pack(program).Where((v,j)=>j%32==0).Select(v=>(int)v).ToArray();
 private static string AboxStepDispatch(string tag,string iteration,string prefix,int fixedLayout=-1)=>string.Concat((fixedLayout<0?Enumerable.Range(0,5):new[]{fixedLayout}).Select(j=>$"{(fixedLayout<0?$"if({tag}=={29+j}.0f)":"")}{prefix}mh_abox_continuation_step_{j}(z,g,k,{iteration},de,color,cv,state);"));
 public static bool CanUseAboxContinuationProgram(Mandelhopper.Core.FieldGraph field)=>(field.IterationFogMasks?.Count??0)==0&&!field.PreserveLegacyIterationMetadata&&field.LegacyMetadataSource is null&&field.Root is Mandelhopper.Core.OrbitProgramFieldNode n&&AboxDistanceMatches(AboxContinuationLayout(n.Program),n.Distance);
 internal static bool AboxDistanceMatches(int layout,DistanceProfile distance)=>layout switch{>=0 and <8=>distance==DistanceProfile.Linear,>=8 and <13=>distance==DistanceProfile.Logarithmic,13=>distance==DistanceProfile.Linear,14=>distance==DistanceProfile.Custom,15=>distance==DistanceProfile.Logarithmic,16 or 19 or 20=>distance==DistanceProfile.Linear,17 or 18 or 21 or 23 or 25=>distance==DistanceProfile.Logarithmic,22 or 24 or 26 or 28 or 29 or 30=>distance==DistanceProfile.Linear,27 or 33 or 34 or 36 or 37 or 38 or 39=>distance==DistanceProfile.Logarithmic,31 or 32 or 35 or 40 or 41 or 42 or 43=>distance==DistanceProfile.Linear,_=>false};
 private static int AboxContinuationLayout(OrbitProgram program) {
  var ops=InstructionPacking.Pack(program).Where((v,j)=>j%32==0).Select(v=>(int)v);
  return Array.FindIndex(AboxContinuationLayouts,layout=>ops.SequenceEqual(layout));
 }
 private static string ExtractAboxOperation(string source,int op) {
   if(op>=216)return "{"+CoreStepCode.Code(op)+"}";
   int function=source.IndexOf(op>=180&&op<=197?"float4 mh_next_atomic_step(":(op>=79&&op<=97||op>=138&&op<=144)?"float4 mh_box_atomic_step(":"__attribute__((noinline)) float4 mh_orbit_step(",StringComparison.Ordinal);
   int at=source.IndexOf("if(op=="+op+")",function,StringComparison.Ordinal);
   if(at<0)throw new InvalidOperationException("Missing ABox elementary operation "+op);
   int begin=at+("if(op=="+op+")").Length,end=begin;
   if(source[begin]=='{') {int depth=1;while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}}
   else end=source.IndexOf(';',begin);
   if(end<begin)throw new InvalidOperationException("Malformed ABox elementary operation "+op);
   return source[begin..(end+1)];
  }

 // Unroll only the operation order. Reuse the interpreter's exact arithmetic;
 // every parameter and gate remains in the native Cluster's runtime buffer.
 private static string AboxProgramSource(string source,int fixedLayout) {
  string Operation(int op)=>ExtractAboxOperation(source,op);
  var steps=new StringBuilder();
  foreach(int layout in fixedLayout>=5?new[]{fixedLayout}:Enumerable.Range(0,5)) {
   if(layout is 13 or 14 || layout>=16&&layout<21)steps.Append("#pragma OPENCL FP_CONTRACT OFF\n");if(layout>=21)steps.Append(layout>=31&&layout!=33?"#pragma OPENCL FP_CONTRACT OFF\n":"#pragma OPENCL FP_CONTRACT ON\n");
   steps.Append("__attribute__((always_inline)) float4 mh_abox_continuation_step_").Append(layout).Append("(float4 z,__constant float*g,int k,int i,float*de,float*color,float4 cv,MhOrbitState*state){int base=(int)g[k+1];\n");
   if(layout>=21)steps.Append("float orbit_r=length(z);\n");if(layout>=16)steps.Append(layout>=21?"float2 hybridScale=(float2)(i==0?2:state->phase,state->boxScale);float2*scaleState=&hybridScale;int repeat_active=1;\n":"float2 hybridScale=(float2)(2,state->boxScale);float2*scaleState=&hybridScale;int repeat_active=1;\n");bool repeating=false;
   for(int j=0;j<AboxContinuationLayouts[layout].Length;j++){
    int op=AboxContinuationLayouts[layout][j];
    if(op==235){steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";if(state->hybridSelected==(int)p[4]&&p[1]!=0&&i>=p[2]&&i<p[3]){\n");continue;}if(op==236){steps.Append("}}\n");continue;}
    if(op==232){steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";int period=(int)p[4]+(int)p[5],pos=i%period;if(p[1]!=0&&i>=p[2]&&i<p[3]&&((int)p[6]==0?pos<(int)p[4]:pos>=(int)p[4])){\n");continue;}if(op==233){steps.Append("}}\n");continue;}
    if(op==223){steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";if(p[1]!=0&&i>=p[2]&&i<p[3]){for(int repeat_i=0;repeat_i<(int)p[4];repeat_i++){\n");repeating=true;continue;}if(op==224){steps.Append("}}}\n");repeating=false;continue;}
    if(layout>=13&&op==49){steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";state->events=(float4)(0);if(p[5]==0)*de=1;float child_angle=3.141592653589793f/g[base+196];float4 child_unit=(float4)(cos(child_angle),sin(child_angle),0,0);int bend_cached=0;float cached_bend=0,cached_radius=0,cached_offset=0;int repeat_active=1;for(int repeat_i=0;repeat_i<(int)p[4]&&repeat_active;repeat_i++){\n");repeating=true;continue;}
    if(layout>=13&&op==50){steps.Append("}}\n");repeating=false;continue;}
    string operation=Operation(op);
    if(layout>=13&&op==209)operation=operation.Replace("float a=3.141592653589793f/p[4];float4 g=state->snapshots[1],center=g.y*(float4)(cos(a),sin(a),0,0)","float4 g=state->snapshots[1],center=g.y*child_unit",StringComparison.Ordinal);
    if(layout>=13&&op==210)operation=operation.Replace("float a=b.x*.5f,R=g.w/cos(a);v.z-=g.w*tan(a)*p[4];","if(!bend_cached||cached_bend!=b.x){float a=b.x*.5f;cached_radius=g.w/cos(a);cached_offset=g.w*tan(a);cached_bend=b.x;bend_cached=1;}float R=cached_radius;v.z-=cached_offset*p[4];",StringComparison.Ordinal);
    if(layout>=40&&op is 13 or 77 or 237)operation="{\n#pragma OPENCL FP_CONTRACT ON\n"+operation+"\n}"; // Match retained generic elementary arithmetic; new Transforms remain OFF.
    if(layout==38&&op==10)operation="{\n#pragma OPENCL FP_CONTRACT ON\n"+operation+"\n}"; // Match generic outer-C arithmetic for nonunit1.1 multiplier.
    steps.Append("{__constant float*p=g+base+").Append(j*32).Append(";if(").Append(repeating?"repeat_active&&":"").Append("p[1]!=0&&i>=p[2]&&i<p[3])").Append(operation).Append("}\n");
   }
   if(layout>=21)steps.Append("state->phase=hybridScale.x;\n");if(layout>=16&&!(layout>=36&&layout<=38))steps.Append("state->boxScale=hybridScale.y;\n");steps.Append("return z;}\n");
   if(layout is 13 or 14 || layout>=16)steps.Append("#pragma OPENCL FP_CONTRACT ON\n");
  }
  const string stepSignature="__attribute__((noinline)) float4 mh_orbit_step(";
  int stepAt=source.IndexOf(stepSignature,StringComparison.Ordinal);
  source=source.Insert(stepAt,steps.ToString());
  stepAt=source.IndexOf(stepSignature,StringComparison.Ordinal);
  int stepBody=source.IndexOf('{',stepAt)+1;
  source=source.Insert(stepBody,AboxStepDispatch("g[k+5]","i","return ",fixedLayout)+"\n");
  const string sample="""
  __attribute__((always_inline)) MhSample mh_abox_continuation_sample(float3 point,__constant float*g,float detail){
   const int k=1;__constant float*f=g+7;float4 z=(float4)(point,f[14]);float4 cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
   float de=1,color=1;int it,maxiter=1;MhOrbitState state=mh_orbit_state();
   for(it=0;it<(int)f[3];it++){DISPATCH;if(length(z)>f[4]){maxiter=0;break;}}
   float r=length(z),d=de>0?r/de:0;return (MhSample){z,de,r,fmax(d,0.0f),it+1,maxiter,maxiter!=0?-detail:d};
  }
  """;
  const string sampleSignature="__attribute__((noinline)) MhSample mh_eval_graph(";
  if(fixedLayout==15)source=OctopusDistanceSource(source);
  if(fixedLayout>=26){var official=ReadEmbeddedShader("OfficialHybrid");
   if(fixedLayout>=31&&fixedLayout<=39){official=official.Replace("if(state.hybridSelected>=3)return (MhSample){(float4)(f[4]*10),1,f[4]*20,10,1,0,10};","").Replace("if(any(isnan(z))){z=previous;break;}","").Replace("if(g[(int)g[k+1]+17]!=0)","if((method==2||method==3)&&g[(int)g[k+1]]==242&&g[(int)g[k+1]+4]!=0)");}
foreach(string variable in new[]{"i","it"})official=official.Replace($"mh_orbit_step(z,g,k,{variable},&de,&color,cv,&seed,&scale,&state)",$"mh_abox_continuation_step_{fixedLayout}(z,g,k,{variable},&de,&color,cv,&state)",StringComparison.Ordinal);
   if(fixedLayout==28){official=Hybrid28GradientSource(Operation)+official;const string sig="__attribute__((noinline)) MhSample mh_official_hybrid_sample(";int at=official.IndexOf(sig,StringComparison.Ordinal);official=official.Insert(at,Hybrid28FusedSample(Operation));at=official.IndexOf(sig,StringComparison.Ordinal);int body=official.IndexOf('{',at)+1;official=official.Insert(body,"if(method<2&&mh_h28_gradient_supported(g,k))return mh_h28_fused_sample(point,g,k,detail);\n");}
   source=source.Insert(source.IndexOf(sampleSignature,StringComparison.Ordinal),official);}
  int sampleAt=source.IndexOf(sampleSignature,StringComparison.Ordinal);source=source.Insert(sampleAt,(fixedLayout is 17 or 18 or 21 or 23 or 25?sample.Replace("de>0?r/de:0","de>0&&r>1?.5f*r*log(r)/de:0"):fixedLayout>=13?sample.Replace("float r=length(z),d=de>0?r/de:0;return", "float r=length(z),d=de>0?r/de:0;if(state.customDistance!=0){d=state.dist;maxiter=0;}return"):fixedLayout>=8?sample.Replace("de>0?r/de:0","de>0&&r>1?.5f*r*log(r)/de:0"):sample).Replace("DISPATCH",AboxStepDispatch("g[6]","it","z=",fixedLayout).Replace(",de,color,cv,state)",",&de,&color,cv,&state)"),StringComparison.Ordinal));
  if(fixedLayout==14)source=source.Replace("float r=length(z),d=de>0?r/de:0;if(state.customDistance!=0)","float r=length(z),d=isfinite(state.dist)?state.dist:1.0e20f;maxiter=0;if(state.customDistance!=0)",StringComparison.Ordinal);
  sampleAt=source.IndexOf(sampleSignature,StringComparison.Ordinal);int sampleBody=source.IndexOf('{',sampleAt)+1;
  source=source.Insert(sampleBody,"if(mh_graph_count(g)==1&&g[1]==5.0f&&(g[6]>=29.0f&&g[6]<=33.0f))return mh_abox_continuation_sample(point,g,detail);\n");
  // Render sampling bypasses the generic 64-node stack and its call frame.
  foreach(string signature in new[]{"MhSample mh_field(","MhSample mh_field_profile("}){
   int at=source.IndexOf(signature,StringComparison.Ordinal),body=source.IndexOf('{',at)+1;
   if(at<0)throw new InvalidOperationException("Missing ABox field dispatcher");
   source=source.Insert(body,"if(mh_graph_count(graph)==1&&graph[1]==5.0f&&(graph[6]>=29.0f&&graph[6]<=33.0f))return mh_abox_continuation_sample(point,graph,detail);");
  }
  return source;
 }
}




