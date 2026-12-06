// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
// Mandelbulber 2.34 shader_aux_shadow.cl and ray_recursion.cl: separate
// light RNG from medium-step RNG, material-dependent penetration and all fog terms.
internal static class SubsurfaceShaderSource{
 internal const string Signature="float mh_medium_sss(float3 endpoint,float3 view,float depth,float delta,int maximum,float3 mediumNormal,__global const uchar*opticalAtlas,MH_C_STORAGE*c,__global const float*cam,int ts,int primitiveSurface,float3 reflectionTint,__global const uchar*auxiliaryTexture,__global const uchar*displacementTexture,__private int*seed,__private int*limited,__private float3*emission)";
 internal const string ShadowSignature="float mh_sss_shadow(float3 point,float3 direction,float limit,float threshold,MhSceneLight light,int lightVolume,float stepScale,int maximum,MH_C_STORAGE*c,__global const float*cam,int ts,__global const uchar*tex,float3 mediumNormal,__global const uchar*opticalAtlas,int primitiveSurface,float3 reflectionTint,__private int*seed,__private int*limited)";
 internal const string Shadow="""
float mh_sss_delta(float3 point,__global const float*cam,MH_C_STORAGE*c){float projection=cam[17],distance=length(point-vload3(0,cam)),fov=cam[16]-cam[15];return fmax(distance*fov/(cam[12]*c[16])*(projection==3?.5f:1.0f),1e-6f);}
"""+"__attribute__((noinline)) "+ShadowSignature+"""
{
 int cs=ts+54+(int)c[ts+53]*35+786+2112+70,gs=ts+54+(int)c[ts+53]*35,v=(int)cam[31];MH_C_STORAGE*g=c+mh_scene_start(c,ts);int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;
 float inputTransparency=g[root]==11.0f&&g[root+42]!=0.0f?g[root+43]:1.0f;
 float scan=threshold,step=0,totalOpacity=0,shadow=1,lastCloudDistance=1e6f,factor=c[21];
 int clouds=c[cs]!=0;
 if(c[62]!=0||c[24]!=0||lightVolume)factor=1;if(clouds)factor=c[21]*(v>0?cam[v]:1);
 float3 samplePoint=point+direction*scan,unmodified=direction;int wentThrough=0,mc=(int)cam[29]>0&&cam[(int)cam[29]+5]!=0;
 if(mc)direction=mh_mc_shadow_direction(direction,light.range,seed);unmodified=direction;samplePoint=point+direction*scan;
 int goThrough=g[root]==11.0f&&g[root+49]!=0.0f;int count=0;for(;scan<limit;){
  samplePoint+=direction*step;float detail=c[62]!=0||c[24]!=0||lightVolume||clouds||goThrough?mh_threshold(samplePoint,vload3(0,cam),cam,c):threshold;int iters=0;float dist=mh_distance_iters(samplePoint,c,&iters,ts,tex,detail,0);if(!isfinite(dist)){*limited=1;return 0;}
  float fade=(limit-scan)/limit,opacity=0;
#ifdef MH_VOLUME_RAY_HEADER
  totalOpacity=mh_shadow_media_sample(totalOpacity,samplePoint,dist,iters,detail,step,fade,c,cs,mh_shadow_media_mask(c,cs),g,&lastCloudDistance);
#else
  if(c[62]!=0){float q=fmax(((float)iters-c[64])/c[3],0.0f);if(iters>c[65])q*=fmax(c[65]+1.0f-iters,0.0f);opacity=fmin(q*q*step*c[63],1.0f);if(opacity>0&&mh_has_iteration_fog_mask(g)&&!mh_iteration_fog_mask_allows(samplePoint,g,detail))opacity=0;opacity=fmin(opacity*fade,1.0f);totalOpacity=opacity+(1-opacity)*totalOpacity;}
  if(c[47]!=0&&c[24]!=0){float shifted=fabs(dist-c[61])+.1f*c[61],q=step*c[60]/(shifted*shifted+c[60]*c[60]);opacity=fmax(.3f*c[48]*q/(1+c[48]*q)-.001f,0.0f);opacity=fmin(opacity*fade,1.0f);totalOpacity=opacity+(1-opacity)*totalOpacity;}
  if(c[42]!=0&&c[23]!=0){opacity=fmin(step/c[43]*fade,1.0f);totalOpacity=opacity+(1-opacity)*totalOpacity;}
  if(clouds){mh_cloud_opacity(samplePoint,dist,detail,c,cs,&opacity,&lastCloudDistance);opacity=fmin(opacity*step*fade,1.0f);totalOpacity=opacity+(1-opacity)*totalOpacity;}
#endif
  MH_C_STORAGE*owner=mh_object_material_at(samplePoint,c,ts,detail);
  MH_C_STORAGE*og=owner+mh_scene_start(owner,ts);
  int oroot=1+(mh_graph_count(og)-1)*MH_NODE_STRIDE;
  goThrough=og[oroot]==11&&og[oroot+49]!=0;
  if(goThrough&&dist<detail){float opacityFactor=1;if(mc){if(!wentThrough){wentThrough=1;direction=mh_mc_shadow_direction(unmodified,.95f,seed);}opacityFactor=dot(direction,unmodified);}
   float gradient=1;if(og[oroot+48]!=0&&owner[gs+262]!=0)gradient=MH_DIFFUSE.x;
   int opticalRoot=mh_optical_root(owner,ts);
   if(opticalRoot>=0&&owner[opticalRoot+91]!=0){
    float3 sampleNormal=mediumNormal;
    if(dot(sampleNormal,sampleNormal)==0.0f){
     float3 gradientNormal=mh_trans_normal(samplePoint,owner,ts,detail);
     if(dot(gradientNormal,gradientNormal)>0.0f)sampleNormal=normalize(gradientNormal);
    }
    float mask=(1.0f-mh_optical_image(samplePoint,sampleNormal,owner,ts,8,opticalAtlas).x)*owner[opticalRoot+93]+1e-6f;
    gradient=gradient*(1.0f-mask)+mask;
   }
   float transparency=gradient*(lightVolume?og[oroot+43]:inputTransparency);
   opacity=0.0f;
   if(step>0&&opacityFactor>0)opacity=transparency>0?fmin((-1.0f+1.0f/transparency)*step*opacityFactor*fade,1.0f):1.0f;
   totalOpacity=opacity+(1-opacity)*totalOpacity;dist=mh_sss_delta(samplePoint,cam,c);
  }else{direction=unmodified;wentThrough=0;}
  shadow=1-totalOpacity;if((!goThrough&&(dist<detail||shadow<0))||(goThrough&&shadow<.0001f)){shadow=light.penetrating?fmax(shadow-fade,0.0f):0;break;}
  step=fmax(fmin(dist,lastCloudDistance)*factor*stepScale,1e-6f);scan+=step;count++;if(count>=(maximum>0?min(maximum,(int)c[18]):(int)c[18]+1)){if(scan<limit)*limited=1;break;}
 }return shadow;
}
""";
 internal static string Helper(bool tint){
  string Call(string point,string context,string target,string fallback)=>"mh_gradient_point("+point+","+context+",cam,primitiveSurface,"+(tint?"reflectionTint,":"")+target+",ts,"+fallback+")";
  string shadow=Shadow.Replace("MH_DIFFUSE",Call("samplePoint","owner","gs+262","(float3)(1)"),StringComparison.Ordinal);
  string body=ColoredInteriorShaderSource.Body.Replace("int count;","int count,lightSeed=*seed;",StringComparison.Ordinal);
  const string at="float opacity=fmin(";
  if(!body.Contains(at,StringComparison.Ordinal))throw new InvalidOperationException("Subsurface interior integration boundary drifted.");
  // Upstream ray_recursion.cl gates SSS shadow rays with iterFogShadows.
  body=body.Replace(at,"float3 lighting=(float3)(0);int volume=(int)cam[31];for(int li=-1;li<(int)c[ts+53];li++){MhSceneLight light=mh_scene_light_sample(li,point,c,ts,auxiliaryTexture,&lightSeed,0,mh_sss_delta(endpoint,cam,c)*c[16]);if(!light.enabled)continue;float shadow=1;int volumetric=volume>0?(li<0?cam[volume+35]!=0:cam[volume+38+li*2]!=0):0;if(c[26]!=0.0f&&light.castShadow&&light.intensity>1e-3f)shadow=mh_sss_shadow(point,light.direction,light.distance,delta,light,volumetric,1.0f,0,c,cam,ts,displacementTexture,mediumNormal,opticalAtlas,primitiveSurface,reflectionTint,&lightSeed,limited);lighting+=light.radiance*shadow;}color*=lighting;\n  "+at,StringComparison.Ordinal);
  return shadow+"\n"+Signature+body.Replace("MH_SURFACE",Call("point","c","gs","vload3(0,c+77)"),StringComparison.Ordinal).Replace("MH_DIFFUSE",Call("point","c","gs+262","(float3)(1)"),StringComparison.Ordinal);
 }
}
