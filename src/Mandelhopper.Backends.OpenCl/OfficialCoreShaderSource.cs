// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Text.RegularExpressions;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.OfficialCore;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb
{
 static readonly OrbitStep[] compatibleBasics={new TranslateStep(new()),new AbsoluteStep(),new BoxFoldStep(),new TgladFoldStep(new(1,1,1)),new SphericalFoldStep(),new ScaleStep(1,DerivativePolicy.MultiplyAbsolute),new MatrixRotationStep(new(1,0,0),new(0,1,0),new(0,0,1)),new SortPairStep(Axis.X,Axis.Y),new TetraPairStep(Axis.X,Axis.Y),new ConditionalOffsetStep(Axis.Z,1,-2),new CPixelStep(new(1,1,1,1)),new DerivativeAffineStep(),new EulerRotationStep(new()),new IfsRotationStep(new())};
 readonly int[]? officialFormulaIds;
 readonly bool extendedOfficialExitPolicy;
 static bool HasExtendedExitPolicy(FieldGraph field)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().SelectMany(n=>n.Program.Steps).OfType<NineHybridDescriptorStep>().Any(d=>d.Enabled&&!d.CheckForBailout);
 OpenClMandelbulb? officialEngine;
 static int[] OfficialIds(FieldGraph field){var nodes=field.Root.PostOrder().OfType<OrbitProgramFieldNode>().ToArray();var sources=nodes.SelectMany(n=>n.Program.Steps).OfType<OfficialKernelStep>().Where(s=>s.Window.Enabled).ToArray();if(sources.Length>0){foreach(var node in nodes)foreach(var step in node.Program.Steps)if(step is not (OfficialKernelStep or NineHybridHeaderStep or NineHybridDescriptorStep or NineHybridBeginStep or NineHybridEndStep)&&!compatibleBasics.Any(b=>b.GetType()==step.GetType()))throw new NotSupportedException("Legacy operation needs an audited official-core translation: "+step.GetType().Name);foreach(var step in sources){if(step.CustomCode is not null&&CustomGpuFormula.Register(step.CustomCode).Id!=step.FormulaId)throw new InvalidOperationException("Serialized custom formula identity mismatch.");var meta=OfficialGpuSources.Metadata(step.FormulaId);if(step.CoreContract!=OfficialGpuSources.Contract||step.SourceHash!=OfficialGpuSources.FormulaHash(step.FormulaId)||step.AnalyticFunction!=meta.AnalyticFunction||step.DeType!=meta.DeType)throw new InvalidOperationException("Serialized official formula binding uses different source/metadata; rebuild it from its named parameters.");}}return sources.Select(s=>s.FormulaId).Distinct().Order().ToArray();}
 bool OfficialMatches(int[] ids,bool extendedExit=false)=>officialFormulaIds is not null&&officialFormulaIds.SequenceEqual(ids)&&extendedOfficialExitPolicy==extendedExit;
 OpenClMandelbulb GetOfficialEngine(int[] ids,bool transmission=false,bool gi=false,bool extendedExit=false){
  if(officialEngine is not null&&(!officialEngine.OfficialMatches(ids,extendedExit)||officialEngine.TransmissionProgram!=transmission||officialEngine.GlobalIlluminationProgram!=gi)){officialEngine.Dispose();officialEngine=null;}
  return officialEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmission,gi,true,null,0,ids,extendedExit,visibleLightProgram,hybridColorProgram));
 }
 static string ReplaceOfficialBody(string source,string signature,string replacement){int at=source.IndexOf(signature,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Official core shader anchor drift: "+signature);int begin=source.IndexOf('{',at),end=begin,depth=1;while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}if(depth!=0)throw new InvalidOperationException("Unbalanced shader function.");return source[..(begin+1)]+replacement+source[end..];}
 static string OfficialProgramSource(string source,int[] ids,bool extendedExit=false){
  string support=OfficialGpuSources.Build(ids,true);
  // Native instruction parameters follow the fixed-width step table. Probe
  // options are appended after the entire graph, including these raw blocks.
  var graphSize=Regex.Match(source,@"int mh_graph_size\([^)]*\)\{[^\r\n]*?return end;\}");
  if(!graphSize.Success)throw new InvalidOperationException("Official payload graph-size anchor drifted.");
  source=source.Replace(graphSize.Value,graphSize.Value.Replace("return end;","for(int n=0;n<mh_graph_count(g);n++){int k=1+n*MH_NODE_STRIDE;if((int)g[k]!=5)continue;int b=(int)g[k+1];for(int i=0;i<(int)g[k+2];i++){int p=b+i*32;if((int)g[p]==257)end=max(end,b+(int)g[p+5]+1596);}}return end;"),StringComparison.Ordinal);

  const string stateStart="typedef struct {float dist,pkRadius";
  int at=source.IndexOf(stateStart,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Missing shared Orbit state anchor.");
  source=source.Insert(at,support+"\n");
  source=source.Replace("float boxScale,colorTrapMin,latticeDistance;","sExtendedAuxCl officialAux;int officialInitialized,officialOffset,officialFinal;float4 officialSeed;float boxScale,colorTrapMin,latticeDistance;",StringComparison.Ordinal);
  source=Regex.Replace(source,@"MhOrbitState (\w+)=mh_orbit_state\(\);",m=>m.Value+m.Groups[1].Value+".officialSeed=z;");
  const string signature="__attribute__((noinline)) float4 mh_orbit_step(";
  at=source.IndexOf(signature,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Missing shared Orbit evaluator anchor.");
  const string helper="""
float4 mh_official_payload_step(float4 z,__constant float*g,int k,int index,int i,float*de,float*color,float4 cv,MhOrbitState*state){
 int base=(int)g[k+1];__constant float*p=g+base+index*32;__constant MhOfficialFractalCl*f=(__constant MhOfficialFractalCl*)(g+base+(int)p[5]);
 if(!state->officialInitialized){__constant MhOfficialFractalCl*initial=(__constant MhOfficialFractalCl*)(g+base+(int)g[k+88]);sExtendedAuxCl a={0};a.c=state->officialSeed;a.const_c=state->officialSeed;a.old_z=state->officialSeed;a.pos_neg=1;a.DE=1;a.dist=1000;a.pseudoKleinianDE=1;a.actualScale=initial->mandelbox.scale;a.color=1;a.temp1000=1000;state->officialAux=a;state->officialInitialized=1;}
 state->officialAux.i=i;state->officialAux.r=length(z);state->officialAux.DE=*de;state->officialAux.color=*color;
 z=mhoc_dispatch(z,(int)p[4],f,&state->officialAux);*de=state->officialAux.DE;*color=state->officialAux.color;
 state->pkRadius=state->officialAux.pseudoKleinianDE;state->dist=state->officialAux.dist;
 if((int)p[6]>0){state->officialFinal=(int)p[6];state->officialOffset=base+(int)p[5];}
 state->josSpheres=f->transformCommon.spheresEnabled;state->josHeight=f->transformCommon.foldingValue;state->josTweak=f->analyticDE.tweak005;state->josMinDE=f->analyticDE.offset1;
 return z;
}
""";
  source=source.Insert(at,helper+"\n");
  const string gate="if(repeat_start>=0&&!repeat_active)continue;";
  if(!source.Contains(gate,StringComparison.Ordinal))throw new InvalidOperationException("Missing shared dispatch gate.");
  source=source.Replace(gate,gate+"if(op==257){z=mh_official_payload_step(z,g,k,n,i,de,color,cv,state);continue;}",StringComparison.Ordinal);
  source=source.Replace("((int)p[0]==38||","(((int)p[0]==257&&p[7]!=0)||(int)p[0]==38||",StringComparison.Ordinal);
  const string final="if(profile==5){d=orbitState.logDistance";
  if(!source.Contains(final,StringComparison.Ordinal))throw new InvalidOperationException("Missing final DE anchor.");
  source=source.Replace(final,"if(orbitState.officialInitialized&&profile==5){orbitState.officialAux.DE=de;orbitState.dist=mhoc_final_distance(z,(__constant MhOfficialFractalCl*)(g+orbitState.officialOffset),orbitState.officialAux,g[k+87]>0?(int)g[k+87]:orbitState.officialFinal);orbitState.customDistance=1;}"+final,StringComparison.Ordinal);
  // This family has an explicit, validated operation contract. Do not make every
  // official formula compile all legacy custom recipes/derivative fast paths.
  source=ReplaceOfficialBody(source,signature,CompactOfficialOrbit());
  source=ReplaceOfficialBody(source,"int mh_orbit_polynomial_tangent_supported(","return 0;");
  source=ReplaceOfficialBody(source,"int mh_orbit_tree_fixed_point_safe(","return 0;");
  source=ReplaceOfficialBody(source,"int mh_h28_gradient_supported(","return 0;");
  source=ReplaceOfficialBody(source,"MhSample mh_field(","return mh_eval_graph(point,c,graph,detail,normalMode,1);");
  source=ReplaceOfficialBody(source,"MhSample mh_field_profile(","return mh_eval_graph(point,c,graph,detail,normalMode,method);");
  source=source.Replace("if(mh_graph_count(g)==1&&mh_kleinian4d_fast_layout(g,1))return mh_eval_kleinian4d(point,g);","",StringComparison.Ordinal);
  const string oldCall="z=pk4d?mh_kleinian4d_step(z,g,k,it,&de,&orbitState):g[k+5]==20.0f?mh_jos_v2_step(z,g,k,&de,&color,&orbitState):mh_orbit_step(z,g,k,it,&de,&color,cv,&aexionSeed,&scaleState,&orbitState);";
  source=source.Replace(oldCall,"z=mh_orbit_step(z,g,k,it,&de,&color,cv,&aexionSeed,&scaleState,&orbitState);",StringComparison.Ordinal);
  // Full nine-slot parameter blocks exceed some devices' 64KiB constant-buffer
  // limit. Only this generated program family uses read-only global buffers;
  // all existing shader families and their binary cache keys remain unchanged.
  source=Regex.Replace(source,@"\b__constant\s+((?:const\s+)?\w+\s*\*)",m=>"__global const "+m.Groups[1].Value.Replace("const ","",StringComparison.Ordinal));
  return extendedExit?OfficialExitShaderSource.Apply(source):source;
 }
 static string CompactOfficialOrbit(){
  string scheduler=NineHybridCode.Scheduler("__constant float*d=g+base+(1+ns)*32;int ne=(int)d[5],nr=(int)d[6],nb=(int)d[7],nt=(int)d[8];","(int)p[4]");
  string blend=NineHybridCode.Blend.Replace("de=de","*de=(*de)").Replace("color=color","*color=(*color)");
  return "int base=(int)g[k+1],count=(int)g[k+2],nine_active=-1;float4 nine_base_cv=cv,nine_old_z=z;float nine_old_de=*de,nine_old_color=*color,nine_weight=1;for(int n=0;n<count;n++){__constant float*p=g+base+n*32;int op=(int)p[0];"+
   "if(op==253){"+scheduler+"if(state->nineSelected<0){z=(float4)(1e10f);state->dist=10;state->customDistance=1;}continue;}if(op==254)continue;"+
   "if(op==255){int q=(int)p[4];__constant float*d=g+base+(1+q)*32;if(state->nineSelected!=q||d[9]<=0){n=(int)p[5];continue;}nine_active=q;nine_old_z=z;nine_old_de=*de;nine_old_color=*color;nine_weight=d[9];cv=(d[10]!=0?vload4(0,d+11):nine_base_cv)*vload4(0,d+15);continue;}"+
   "if(op==256){if(nine_active>=0){"+blend+"}nine_active=-1;cv=nine_base_cv;continue;}if((int)g[base]==253&&nine_active<0)continue;if(p[1]==0||i<p[2]||i>=p[3])continue;"+
   "if(op==257)z=mh_official_payload_step(z,g,k,n,i,de,color,cv,state);else{"+CommonBasicDispatch()+"else z=(float4)(NAN);}}return z;";
 }
 static string CommonBasicDispatch(){
  string raw=ReadEmbeddedShader("OrbitInterpreter");int start=raw.IndexOf("__attribute__((noinline)) float4 mh_orbit_step(",StringComparison.Ordinal);if(start<0)throw new InvalidOperationException("Missing common basic-operation source.");raw=raw[start..];var result=new System.Text.StringBuilder();
  foreach(var example in compatibleBasics){int opcode=(int)InstructionPacking.Pack(new OrbitProgram().Append(example))[0];var match=Regex.Match(raw,@"if\(op=="+opcode+@"\)");if(!match.Success)throw new InvalidOperationException("Missing existing basic opcode "+opcode);int begin=match.Index+match.Length;while(char.IsWhiteSpace(raw[begin]))begin++;int end=begin;
   if(raw[begin]=='{'){int depth=1;while(depth>0&&++end<raw.Length){if(raw[end]=='{')depth++;else if(raw[end]=='}')depth--;}if(depth!=0)throw new InvalidOperationException("Unbalanced common opcode.");end++;}else{end=raw.IndexOf(';',begin)+1;if(end==0)throw new InvalidOperationException("Missing common opcode statement.");}
   if(result.Length>0)result.Append("else ");result.Append("if(op==").Append(opcode).Append(')').Append(raw[begin..end]);
  }return result.ToString();
 }

}
