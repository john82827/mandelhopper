// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class DistanceModesShaderSource{
 internal static string Build(string source){
  const string signature="MhSample mh_eval_graph(";int start=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",start,StringComparison.Ordinal);if(start<0||end<0)throw new InvalidOperationException("Distance-mode graph anchor drifted.");
  string body=source[start..end];const string begin="if(type==5){";int leaf=body.IndexOf(begin,StringComparison.Ordinal),leafEnd=body.IndexOf("else if(type==1||type==4)",leaf,StringComparison.Ordinal);if(leaf<0||leafEnd<0)throw new InvalidOperationException("Distance-mode orbit branch drifted.");string orbit=body[leaf..leafEnd];
  // Only a completed nine-slot header opts into this policy. Existing fields
  // still execute the old arithmetic and retain their old iteration budget.
  orbit=orbit.Replace(begin,begin+"int modeBase=(int)g[k+1],iterMode=(int)g[modeBase]==253&&g[modeBase+12]!=0.0f,interiorMode=(int)g[modeBase]==253&&g[modeBase+13]!=0.0f;int evaluationN=(int)g[k+9]*(normalMode==1&&iterMode?5:1);",StringComparison.Ordinal);
  orbit=orbit.Replace("(int)f[3]","evaluationN",StringComparison.Ordinal);
  const string finish="float signedD=";if(!orbit.Contains(finish,StringComparison.Ordinal))throw new InvalidOperationException("Distance-mode output anchor drifted.");
  orbit=orbit.Replace(finish,"if(normalMode!=2&&(iterMode||interiorMode)){int distanceMaxiter=iterMode&&normalMode==0?maxiter:0;if(distanceMaxiter)d=0.0f;if(interiorMode){if(normalMode==0){if(d<0.5f*detail||distanceMaxiter){d=detail;maxiter=0;}}else if(d<0.9f*detail){d=detail-d;maxiter=0;}}if(iterMode&&normalMode==0&&!distanceMaxiter&&d<detail)d=detail*1.01f;if(isinf(d))d=0.0f;d=clamp(d,0.0f,5.0f);}"+finish,StringComparison.Ordinal);
  orbit=orbit.Replace("float signedD=profile==5","float signedD=(iterMode||interiorMode)&&normalMode!=0?d:profile==5",StringComparison.Ordinal);
  const string deltaStart="if((polynomialMethod==2||polynomialMethod==3||";int ds=orbit.IndexOf(deltaStart,StringComparison.Ordinal);if(ds<0)throw new InvalidOperationException("Raw orbit Delta guard anchor missing.");int open=ds+2,close=open,depth=1;while(depth>0&&++close<orbit.Length){if(orbit[close]=='(')depth++;else if(orbit[close]==')')depth--;}if(depth!=0)throw new InvalidOperationException("Raw orbit Delta condition unbalanced.");orbit=orbit[..open]+"(normalMode!=2&&"+orbit[open..(close+1)]+")"+orbit[(close+1)..];
  body=body[..leaf]+orbit+body[leafEnd..];source=source[..start]+body+source[end..];
  source=source.Replace("if(nearDistance>worldDetail)","if(normalMode!=2&&nearDistance>worldDetail)",StringComparison.Ordinal).Replace("if((int)g[vk]==9&&","if(normalMode!=2&&(int)g[vk]==9&&",StringComparison.Ordinal);
  const string threshold="float mh_threshold(";int at=source.IndexOf(threshold,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Distance-mode threshold anchor missing.");
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  string helpers="int mh_common_mode("+storage+"*g,int mode){for(int i=0;i<mh_graph_count(g);i++){int k=1+i*MH_NODE_STRIDE;if((int)g[k]==5){int b=(int)g[k+1];if((int)g[b]==253&&g[b+mode]!=0.0f)return 1;}}return 0;}\n"+
   "int mh_render_mode("+storage+"*c,int mode){int ts=153+(int)c[146]*6;return mh_common_mode(c+mh_scene_start(c,ts),mode);}\n";
  source=source.Insert(at,helpers);
  const string fixedThreshold="if(cam[18]!=0.0f)threshold=cam[19];";if(!source.Contains(fixedThreshold,StringComparison.Ordinal))throw new InvalidOperationException("Distance-mode threshold selection drifted.");
  source=source.Replace(fixedThreshold,"if(mh_render_mode(c,12))threshold*=c[20];else "+fixedThreshold,StringComparison.Ordinal);
  const string normalDelta="float delta=threshold*c[22];";if(!source.Contains(normalDelta,StringComparison.Ordinal))throw new InvalidOperationException("Interior normal stencil anchor missing.");
  source=source.Replace(normalDelta,normalDelta+"if(mh_render_mode(c,13))delta*=0.2f;",StringComparison.Ordinal);
  const string march="-0.5f*threshold)*c[21]";if(!source.Contains(march,StringComparison.Ordinal))throw new InvalidOperationException("Interior marching anchor missing.");
  source=source.Replace(march,"-(mh_render_mode(c,13)?0.8f:0.5f)*threshold)*c[21]",StringComparison.Ordinal);
  foreach(string cone in new[]{"tan(c[123]*M_PI_F/180.0f)","tan(c[lk+26])"}){
   string anchor="softRange="+cone;if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Interior shadow cone anchor missing.");
   source=source.Replace(anchor,"softRange=(mh_render_mode(c,12)||mh_render_mode(c,13)?0.0f:"+cone+")",StringComparison.Ordinal);
  }
  const string fogShadow="){if(maxDistance<=threshold)return 1.0f;int stepLimit=";if(!source.Contains(fogShadow,StringComparison.Ordinal))throw new InvalidOperationException("Interior volume shadow anchor missing.");
  return source.Replace(fogShadow,"){if(mh_render_mode(c,12)||mh_render_mode(c,13))softRange=0.0f;if(maxDistance<=threshold)return 1.0f;int stepLimit=",StringComparison.Ordinal);
 }
 internal static string FinishReflectionOrigins(string source){
  if(!source.Contains("int mh_render_mode(",StringComparison.Ordinal))return source;
  // Official ray_recursion.cl starts an opaque reflected ray one threshold
  // along its new direction. Iteration/interior/slow orbit shading is not a signed DE contour
  // normal, so the generic material-side verification can reject valid rays.
  // Transmission with these distance modes is still rejected by Core.
  const string spawn="__private float3*origin){";
  int spawnAt=source.IndexOf("int mh_trans_spawn(",StringComparison.Ordinal);
  if(spawnAt>=0){int body=source.IndexOf(spawn,spawnAt,StringComparison.Ordinal);if(body<0)throw new InvalidOperationException("Distance-mode reflected origin anchor drifted.");source=source.Insert(body+spawn.Length,"if(!inside&&(mh_render_mode(c,12)||mh_render_mode(c,13)||mh_render_mode(c,14))){float3 candidate=point+direction*threshold;if(all(isfinite(candidate))){*origin=candidate;return 1;}}\n");}
  return source;
 }
 internal static string Finish(string source){
  source=source.Replace("if(limitDistance>detail)","if(normalMode!=2&&limitDistance>detail)",StringComparison.Ordinal);
  const string kernel="__kernel void render_fast(";int at=source.IndexOf(kernel,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Slow normal render anchor missing.");
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  string helper="__attribute__((noinline)) float3 mh_slow_orbit_normal(float3 point,float delta,"+storage+"*c,"+storage+"*g){int count=mh_graph_count(g),N=0;for(int q=0;q<count;q++){int k=1+q*MH_NODE_STRIDE;if((int)g[k]==5){N=(int)g[k+9];break;}}float3 normal=(float3)(0);for(float x=-1.0f;x<=1.0f;x+=0.2f)for(float y=-1.0f;y<=1.0f;y+=0.2f)for(float z=-1.0f;z<=1.0f;z+=0.2f){float3 offset=(float3)(x,y,z);MhSample s=mh_field_profile(point+offset*delta,c,g,delta,2,(int)c[29]);normal+=offset*(1.0f+N-s.iters);}return normalize(normal);}\n";
  source=source.Insert(at,helper);
  const string delta="float delta=threshold*c[22];";if(!source.Contains(delta,StringComparison.Ordinal))throw new InvalidOperationException("Slow normal delta anchor missing.");source=source.Replace(delta,"int slowNormal=mh_render_mode(c,14);"+delta,StringComparison.Ordinal);
  bool found=false;foreach(string condition in new[]{"!axisNormal||dot(normal,normal)==0.0f","(!axisNormal&&!josOriginalNormal)||dot(normal,normal)==0.0f"}){string anchor="if("+condition+"){";if(source.Contains(anchor,StringComparison.Ordinal)){found=true;source=source.Replace(anchor,"if(!slowNormal&&("+condition+")){",StringComparison.Ordinal);}}if(!found)throw new InvalidOperationException("Slow normal stencil selection anchor missing.");
  const string correction="if(c[28]==0.0f&&c[textureStart+36]==0.0f&&";
  if(source.Split(correction,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Slow normal fold-correction anchor drifted.");source=source.Replace(correction,"if(!slowNormal&&c[28]==0.0f&&c[textureStart+36]==0.0f&&",StringComparison.Ordinal);
  const string shading="float3 surfaceGradient=mh_gradient_point(";if(!source.Contains(shading,StringComparison.Ordinal))throw new InvalidOperationException("Slow normal final selection anchor missing.");
  return source.Replace(shading,"if(slowNormal)normal=mh_slow_orbit_normal(point,delta,c,pkGraph);\n        "+shading,StringComparison.Ordinal);
 }

}
