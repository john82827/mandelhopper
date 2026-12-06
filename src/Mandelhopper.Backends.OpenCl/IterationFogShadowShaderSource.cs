// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
/// <summary>Official shader_aux_shadow.cl iteration-fog integration in the
/// private volume-lighting program. Surface geometry/primary marching stay intact.</summary>
internal static class IterationFogShadowShaderSource{
 static int Close(string source,int at,char open,char close){int depth=1;while(depth>0&&++at<source.Length){if(source[at]==open)depth++;else if(source[at]==close)depth--;}if(depth!=0)throw new InvalidOperationException("Iteration fog shadow delimiter drift.");return at;}
 internal static string Build(string source){
  const string name="void mh_fog_lighting(";int start=source.IndexOf(name,StringComparison.Ordinal);if(start<0)throw new InvalidOperationException("Iteration fog lighting anchor missing.");int brace=source.IndexOf('{',start),end=Close(source,brace,'{','}');string body=source[start..(end+1)];bool mc=source.Contains("float mh_mc_fog_shadow(",StringComparison.Ordinal);bool hasCamera=body[..(brace-start)].Contains("*cam",StringComparison.Ordinal)||body[..(brace-start)].Contains("* cam",StringComparison.Ordinal);string storage=Regex.IsMatch(body[..(brace-start)],@"__global\s+const\s+float\s*\*\s*c\b")?"__global const float":"__constant float";
  if(!hasCamera){body=body.Replace("float3 cloudNormal)","float3 cloudNormal,__global const float*cam)",StringComparison.Ordinal);}
  string old=mc?"mh_mc_fog_shadow(":"mh_fog_shadow(";string replacement=mc?"mh_iter_mc_fog_shadow(":"mh_iter_fog_shadow(";int cursor=0,calls=0;while((cursor=body.IndexOf(old,cursor,StringComparison.Ordinal))>=0){int open=cursor+old.Length-1,close=Close(body,open,'(',')');string args=body[(open+1)..close];string call=replacement+args+(mc?"":",cam")+")";body=body[..cursor]+call+body[(close+1)..];cursor+=call.Length;calls++;}if(calls!=4)throw new InvalidOperationException("Expected four volume-shadow calls.");
  const string cloud="c[scatteringStart+4]!=c[scatteringStart+2]||c[scatteringStart+5]!=c[scatteringStart+3]";if(body.Split(cloud,StringSplitOptions.None).Length!=3)throw new InvalidOperationException("Expected two optional cloud-shadow calls.");body=body.Replace(cloud,"(mediaMask&2)!=0&&c[scatteringStart-528]!=0.0f&&(c[scatteringStart+4]!=c[scatteringStart+2]||c[scatteringStart+5]!=c[scatteringStart+3])",StringComparison.Ordinal);
  // Fog's own CastShadows controls must avoid shadow tracing, not merely
  // discard the traced result. Cloud enable is distinct from cloud Cast Shadows.
  // shader_volumetric.cl tests the opacity at this sample, rather than merely
  // whether an effect exists somewhere in the scene.
  int signatureEnd=body.LastIndexOf(')',body.IndexOf('{'));body=body.Insert(signatureEnd,",int mediaMask");
  string wants="int fogWantsShadows=((mediaMask&1)!=0&&c[26]!=0.0f)||((mediaMask&4)!=0&&c[23]!=0.0f)||((mediaMask&8)!=0&&c[24]!=0.0f)||((mediaMask&2)!=0&&c[scatteringStart-528]!=0.0f);";
  int bodyBrace=body.IndexOf('{');body=body.Insert(bodyBrace+1,wants);
  body=body.Replace("if(c[121]!=0.0f)","if(c[121]!=0.0f&&fogWantsShadows)",StringComparison.Ordinal);
  body=body.Replace("if(c[lk+25]!=0.0f)","if(c[lk+25]!=0.0f&&fogWantsShadows)",StringComparison.Ordinal);
  string helper=ShadowMediaShaderSource.Helpers.Replace("__constant float*",storage+"*",StringComparison.Ordinal)+"\n"+Helper.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);if(mc)helper+=McHelper.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);source=source[..start]+helper+body+source[(end+1)..];
  if(mc){
   const string replayName="void mh_fog_lighting_rng(";int replay=source.IndexOf(replayName,StringComparison.Ordinal);
   if(replay>=0){int replayEnd=Close(source,source.IndexOf('{',replay),'{','}');string updated=body.Replace(name,replayName,StringComparison.Ordinal).Replace("mh_iter_mc_fog_shadow(","mh_mc_fog_shadow_rng(",StringComparison.Ordinal);source=source[..replay]+updated+source[(replayEnd+1)..];}
  }
  foreach(string call in new[]{"mh_fog_lighting(","mh_fog_lighting_rng("}){int position=0;while((position=source.IndexOf(call,position,StringComparison.Ordinal))>=0){int open=position+call.Length-1,close=Close(source,open,'(',')');if(position>=5&&source[(position-5)..position]=="void "){position=close+1;continue;}string extra=(!hasCamera?",cam":"")+",(iterationOpacity>0.0f?1:0)|(cloudsOpacity>0.0f?2:0)|(basicOpacity>0.0f?4:0)|(distanceOpacity>0.0f?8:0)";source=source.Insert(close,extra);position=close+extra.Length+1;}}
  return source;
 }
 internal const string Helper="""
__attribute__((noinline)) float mh_official_media_shadow(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,MH_C_STORAGE*c,int ts,__global const uchar*tex,__global const float*cam,int unitDe){
 int cs=ts+54+(int)c[ts+53]*35+786+2112+70,mediaMask=mh_shadow_media_mask(c,cs),clouds=mediaMask&8,iteration=mediaMask&1,basic=mediaMask&4,distanceFog=mediaMask&2;
 if(!iteration&&!clouds&&!basic&&!distanceFog&&!unitDe)return mh_fog_shadow(point,direction,limit,threshold,softRange,penetrating,scale,maximum,c,ts,tex);
 if(limit<=threshold)return 1.0f;
 int count=maximum>0?min(maximum,(int)c[18]):(int)c[18]+1;
 float scan=threshold,step=0.0f,totalOpacity=0.0f,shadow=1.0f;
 float3 samplePoint=point+direction*scan,eye=vload3(0,cam);
 MH_C_STORAGE*g=c+mh_scene_start(c,ts);float lastCloudDistance=1e6f,volumeFactor=1.0f;
#ifdef MH_VOLUME_RAY_HEADER
 if(cam[31]>0)volumeFactor=cam[(int)cam[31]];
#endif
 float deFactor=clouds?c[21]*volumeFactor:(iteration||distanceFog||unitDe)?1.0f:c[21];
 int soft=!clouds&&!iteration&&!distanceFog&&!basic&&softRange>0;float maxSoft=0;
 if(soft)for(int node=0;node<mh_graph_count(g);node++){int k=1+node*MH_NODE_STRIDE;if(g[k]==5.0f){int b=(int)g[k+1];if(g[b]==253.0f&&(g[b+12]!=0.0f||g[b+13]!=0.0f)){soft=0;break;}}}
 for(int i=0;i<count&&scan<limit;i++){
  samplePoint+=direction*step;
  float localThreshold=iteration||distanceFog||clouds||unitDe?mh_threshold(samplePoint,eye,cam,c):threshold;
  int iters=0;float distance=mh_distance_iters(samplePoint,c,&iters,ts,tex,localThreshold,0);
  if(soft){float angle=fmax((distance-localThreshold)/scan,0.0f);if(distance<localThreshold)angle=0;float value=1.0f-angle/softRange;if(penetrating)value*=(limit-scan)/limit;maxSoft=fmax(maxSoft,fmax(value,0.0f));}
  totalOpacity=mh_shadow_media_sample(totalOpacity,samplePoint,distance,iters,localThreshold,step,(limit-scan)/limit,c,cs,mediaMask,g,&lastCloudDistance);
  shadow=1.0f-totalOpacity;
  // Exactly opaque: all later opacity factors keep transmission zero.
  if(shadow<=0.0f)return 0.0f;
  if(distance<localThreshold||shadow<0.0f){shadow=penetrating!=0?fmax(shadow-(limit-scan)/limit,0.0f):0.0f;break;}
  step=fmax(fmin(distance,lastCloudDistance)*deFactor*scale,1e-6f);scan+=step;
 }
 return soft?1.0f-maxSoft:shadow;
}
float mh_iter_fog_shadow(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,MH_C_STORAGE*c,int ts,__global const uchar*tex,__global const float*cam){return mh_official_media_shadow(point,direction,limit,threshold,softRange,penetrating,scale,maximum,c,ts,tex,cam,0);}
""";
 internal const string McHelper="""
float mh_iter_mc_fog_shadow(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,MH_C_STORAGE*c,int ts,__global const uchar*tex,float range,__global const float*cam,__private int*seed){
 if(mh_mc_soft(cam)){direction=mh_mc_shadow_direction(direction,range,seed);softRange=0.0f;}
 return mh_iter_fog_shadow(point,direction,limit,threshold,softRange,penetrating,scale,maximum,c,ts,tex,cam);
}
float mh_volume_mc_fog_shadow(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,MH_C_STORAGE*c,int ts,__global const uchar*tex,float range,__global const float*cam,__private int*seed){if(mh_mc_soft(cam)){direction=mh_mc_shadow_direction(direction,range,seed);softRange=0;}return mh_official_media_shadow(point,direction,limit,threshold,softRange,penetrating,scale,maximum,c,ts,tex,cam,1);}
""";
}


