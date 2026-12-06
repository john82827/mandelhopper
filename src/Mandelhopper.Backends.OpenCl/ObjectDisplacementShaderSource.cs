// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class ObjectDisplacementShaderSource{
 internal static string Build(string source)=>BuildForRender(source,true);
 internal static string BuildForRender(string source,bool enableDisplacement){
  const string signature="__attribute__((noinline)) MhSample mh_eval_graph(";
  int begin=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",begin,StringComparison.Ordinal);if(begin<0||end<0)throw new InvalidOperationException("Object displacement evaluator missing.");
  string body=source[begin..end];const string tag="if(type==1||type==2||type==4||type==5)stack[i].sourceNode=i;";
  if(!body.Contains(tag,StringComparison.Ordinal))throw new InvalidOperationException("Object displacement provenance boundary drift.");
  body=body.Replace("else if(type==10)","else if(type==11){stack[i]=stack[(int)g[k+1]];}else if(type==10)",StringComparison.Ordinal);
  if(!enableDisplacement)return source[..begin]+body+source[end..];
  const string booleanResult="out=chooseA?a:b;out.distance=d;out.signedDistance=sd;stack[i]=out;";
  if(!body.Contains(booleanResult,StringComparison.Ordinal))throw new InvalidOperationException("Signed smooth union result missing.");
  body=body.Replace(booleanResult,"int context=1+(count-1)*MH_NODE_STRIDE;if(op==1&&g[context]==11.0f&&g[context+40]==2.0f){d=fmax(sd,0.0f);chooseA=a.signedDistance<=b.signedDistance;}"+booleanResult,StringComparison.Ordinal);
  const string apply="""
if(type==1||type==2||type==4||type==5){int mr=1+(count-1)*MH_NODE_STRIDE;if(g[mr]==11.0f&&g[mr+40]!=0.0f){int id=type==2?(int)g[k+2]:type==5?(int)g[k+7]:0;if(id==0)id=(int)g[mr+4];__constant float*mc=g-mh_scene_start(c,153+(int)c[146]*6)-(int)g[mr+2];for(int mi=0;mi<(int)g[mr+5];mi++)if((int)g[mr+6+mi]==id){mc+=(mi+1)*(int)g[mr+3];break;}int mts=153+(int)mc[146]*6,ps=mh_perlin_start(mc,mts)+1056;float bump=0.0f;if(mc[ps]!=0.0f&&mc[ps+13]!=0.0f){float value;if(mh_texture_binding(mc+mh_scene_start(mc,mts))<0){float3 localPoint=point;if(type==5){float3 repeat=vload3(0,g+k+91);localPoint=(float3)(mh_repeat_axis(point.x,repeat.x),mh_repeat_axis(point.y,repeat.y),mh_repeat_axis(point.z,repeat.z));}value=mh_perlin_value(localPoint,mc,ps);}else value=mh_fractal_perlin(worldPoint,mc,ps);if(mc[ps+15]!=0.0f)value=1.0f-value;bump=clamp(value,0.0f,1.0f)*mc[ps+14];}bump+=mh_object_image_bump(worldPoint,mc,g,k);if(bump!=0.0f){stack[i].distance=(type==2?stack[i].signedDistance:stack[i].distance)-bump;stack[i].signedDistance-=bump;}}}
""";
  body=body.Replace(tag,apply+tag,StringComparison.Ordinal);source=source[..begin]+body+source[end..];
  source=source.Insert(begin,"int mh_scene_start(__constant float*c,int ts);\nfloat mh_object_image_bump(float3 point,__constant float*c,__constant float*g,int k);\nint mh_perlin_start(__constant float*c,int ts);\nint mh_texture_binding(__constant float*g);\nfloat mh_perlin_value(float3 point,__constant float*c,int ps);\nfloat mh_fractal_perlin(float3 point,__constant float*c,int ps);\n");
  var displacement=Regex.Match(source,@"float mh_apply_displacement\(float distance,float3 point,(?:__constant float|__global const float) \*c,int ts,__global const uchar \*texture\)\{");
  if(!displacement.Success)throw new InvalidOperationException("Object displacement post-CSG boundary drift.");
  return source.Insert(displacement.Index+displacement.Length,"__constant float*mg=c+mh_scene_start(c,ts);int mr=1+(mh_graph_count(mg)-1)*MH_NODE_STRIDE;if(mg[mr]==11.0f&&mg[mr+40]!=0.0f)return fmax(distance,0.0f);");
 }
}
