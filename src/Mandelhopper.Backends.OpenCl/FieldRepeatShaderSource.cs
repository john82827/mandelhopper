// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class FieldRepeatShaderSource{
 const string Helpers="""
float3 mh_coordinates(float3 p,__constant float*g,int at){int count=(int)g[at+1];for(int i=0;i<count;i++){int op=at+2+i*14;if(g[op]==0.0f){float4 hp=(float4)(p,1);p=(float3)(dot(vload4(0,g+op+1),hp),dot(vload4(0,g+op+5),hp),dot(vload4(0,g+op+9),hp));}else{p=(float3)(mh_repeat_axis(p.x,g[op+1]),mh_repeat_axis(p.y,g[op+2]),mh_repeat_axis(p.z,g[op+3]));}}return p;}
""";
 internal static string Build(string source){
  const string signature="float mh_newton_delta_distance(";int at=source.IndexOf(signature,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Repeat derivative helper boundary missing");source=source.Insert(at,Helpers+"\n");
  const string affine="int tf=(int)g[k+95];float3 point=worldPoint;float detail=worldDetail;if(tf>0){float4 hp=(float4)(worldPoint,1);point=(float3)(dot(vload4(0,g+tf),hp),dot(vload4(0,g+tf+4),hp),dot(vload4(0,g+tf+8),hp));detail=worldDetail/g[tf+12];}";
  if(!source.Contains(affine,StringComparison.Ordinal))throw new InvalidOperationException("Repeat evaluator transform anchor drift");source=source.Replace(affine,affine+"else if(tf<0){point=mh_coordinates(worldPoint,g,-tf);detail=worldDetail/g[-tf];}",StringComparison.Ordinal);
  const string branch="else if(type==6)";int begin=source.IndexOf("MhSample mh_eval_graph(",StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",begin,StringComparison.Ordinal);string body=source[begin..end];body=body.Replace(branch,"else if(type==10){stack[i]=stack[(int)g[k+1]];}"+branch,StringComparison.Ordinal);source=source[..begin]+body+source[end..];
  foreach(string name in new[]{"mh_newton_delta_distance","mh_newton_fast_delta_distance"}){
   var m=Regex.Match(source,@"float "+name+@"\(([^)]*)\)\{");if(!m.Success)throw new InvalidOperationException("Repeat Delta signature missing");int open=m.Index+m.Length-1,stop=open,depth=1;while(depth>0&&++stop<source.Length){if(source[stop]=='{')depth++;else if(source[stop]=='}')depth--;}
   string f=source[(open+1)..stop];string Map(string expr,string offset)=>$"(tf<0?mh_coordinates(sampleWorld+{offset},g,-tf):{expr})";
   foreach(var tuple in new[]{("point+dx+dy+dz","(float3)(delta,delta,delta)"),("point+dx-dy-dz","(float3)(delta,-delta,-delta)"),("point-dx+dy-dz","(float3)(-delta,delta,-delta)"),("point-dx-dy+dz","(float3)(-delta,-delta,delta)"),("point+dx","(float3)(delta,0,0)"),("point-dx","(float3)(-delta,0,0)"),("point+dy","(float3)(0,delta,0)"),("point-dy","(float3)(0,-delta,0)"),("point+dz","(float3)(0,0,delta)"),("point-dz","(float3)(0,0,-delta)" )})f=f.Replace("mh_orbit_radius_fixed("+tuple.Item1+",","mh_orbit_radius_fixed("+Map(tuple.Item1,tuple.Item2)+",",StringComparison.Ordinal);
   f=f.Replace("/(tf>0?g[tf+12]:1.0f)","/(tf>0?g[tf+12]:tf<0?g[-tf]:1.0f)",StringComparison.Ordinal);source=source[..m.Index]+"float "+name+"("+m.Groups[1].Value+",float3 sampleWorld){"+f+"}"+source[(stop+1)..];
   source=source.Replace(",f,g,k,length(worldPoint),worldDetail)",",f,g,k,length(worldPoint),worldDetail,worldPoint)",StringComparison.Ordinal);
  }
  var size=Regex.Match(source,@"int mh_graph_size\([^)]*\)\{[^\r\n]*?return end;\}");if(!size.Success)throw new InvalidOperationException("Repeat graph size anchor missing");source=source.Replace(size.Value,size.Value.Replace("return end;","for(int n=0;n<mh_graph_count(g);n++){int tf=(int)g[1+n*MH_NODE_STRIDE+95];if(tf<0)end=max(end,-tf+2+(int)g[-tf+1]*14);else if(tf>0)end=max(end,tf+13);}return end;"),StringComparison.Ordinal);
  return source;
 }
 internal static string Finish(string source){const string map="if(tf>0){float4 hp=(float4)(point,1);point=(float3)(dot(vload4(0,g+tf),hp),dot(vload4(0,g+tf+4),hp),dot(vload4(0,g+tf+8),hp));}";return source.Replace(map,map+"else if(tf<0)point=mh_coordinates(point,g,-tf);",StringComparison.Ordinal);}
}
