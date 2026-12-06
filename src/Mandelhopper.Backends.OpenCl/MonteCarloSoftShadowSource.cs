// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class MonteCarloSoftShadowSource{
 internal const string Helper="""
int mh_mc_soft(__global const float*cam){int k=(int)cam[29];return k>0&&cam[k+5]!=0.0f;}
float mh_mc_shadow_range(int type,float intensity,float size,float distance,float cone){return type==0?tan(cone):sqrt(intensity)*size/distance;}
float3 mh_mc_shadow_direction(float3 direction,float range,__private int*seed){float3 random;random.x=mh_random(10000,seed)/5000.0f-1.0f;random.y=mh_random(10000,seed)/5000.0f-1.0f;random.z=mh_random(10000,seed)/5000.0f-1.0f;float radius=pow(mh_random(10000,seed)/10000.0f,1.0f/3.0f),len=length(random);return len>0?normalize(direction+random*(range*radius/len)):direction;}
float mh_mc_fog_shadow(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,__constant float*c,int ts,__global const uchar*tex,float range,__global const float*cam,__private int*seed){if(mh_mc_soft(cam)){direction=mh_mc_shadow_direction(direction,range,seed);softRange=0;}return mh_fog_shadow(point,direction,limit,threshold,softRange,penetrating,scale,maximum,c,ts,tex);}
""";
 static int End(string s,int brace){int depth=1,i=brace;while(depth>0&&++i<s.Length){if(s[i]=='{')depth++;else if(s[i]=='}')depth--;}if(depth!=0)throw new InvalidOperationException("MC shadow brace drift.");return i+1;}
 static string One(string source,string a,string b){int i=source.IndexOf(a,StringComparison.Ordinal);if(i<0||source.IndexOf(a,i+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("MC shadow anchor drift:"+a);return source[..i]+b+source[(i+a.Length)..];}
 internal static string Build(string source,bool transmission){
  const string fog="void mh_fog_lighting(";int f=source.IndexOf(fog,StringComparison.Ordinal),brace=source.IndexOf('{',f),end=End(source,brace);if(f<0)throw new InvalidOperationException("MC fog light anchor missing.");string body=source[f..end];body=One(body,"float3 cloudNormal)","float3 cloudNormal,__global const float*cam)");
  int position=0,calls=0;while((position=body.IndexOf("mh_fog_shadow(",position,StringComparison.Ordinal))>=0){int begin=position+"mh_fog_shadow(".Length,close=begin,depth=1;while(depth>0&&close<body.Length){if(body[close]=='(')depth++;else if(body[close]==')')depth--;if(depth>0)close++;}string args=body[begin..close];string range=args.StartsWith("point,direction,",StringComparison.Ordinal)?"tan(c[123]*M_PI_F/180.0f)":"mh_mc_shadow_range(type,c[lk+20],c[lk+24],distance,c[lk+26])";string replacement="mh_mc_fog_shadow("+args+","+range+",cam,randomSeed)";body=body[..position]+replacement+body[(close+1)..];position+=replacement.Length;calls++;}if(calls!=4)throw new InvalidOperationException("Expected four MC fog shadow calls.");string storage=source.Substring(source.IndexOf("float mh_fog_shadow(",StringComparison.Ordinal),source.IndexOf("{",source.IndexOf("float mh_fog_shadow(",StringComparison.Ordinal),StringComparison.Ordinal)-source.IndexOf("float mh_fog_shadow(",StringComparison.Ordinal)).Replace(" ","",StringComparison.Ordinal).Contains("__globalconstfloat*c",StringComparison.Ordinal)?"__global const float*c":"__constant float*c";source=source[..f]+Helper.Replace("__constant float*c",storage,StringComparison.Ordinal)+"\n"+body+source[end..];
  if(source.Contains("fogCachedLight",StringComparison.Ordinal)){
   // A cached lighting value must not skip RNG draws used by the next march
   // step or surface shader. Reuse the exact light selection/photometry path,
   // replacing only expensive distance-field shadow tracing with its RNG law.
   string replay=body.Replace("void mh_fog_lighting(","void mh_fog_lighting_rng(",StringComparison.Ordinal).Replace("mh_mc_fog_shadow(","mh_mc_fog_shadow_rng(",StringComparison.Ordinal);
   const string replayShadow="float mh_mc_fog_shadow_rng(float3 point,float3 direction,float limit,float threshold,float softRange,int penetrating,float scale,int maximum,__constant float*c,int ts,__global const uchar*tex,float range,__global const float*cam,__private int*seed){if(mh_mc_soft(cam))mh_mc_shadow_direction(direction,range,seed);return 1.0f;}";
   int insert=source.IndexOf("void mh_fog_lighting(",StringComparison.Ordinal);
   source=source.Insert(insert,replayShadow.Replace("__constant float*c",storage,StringComparison.Ordinal)+"\n"+replay+"\n");
   const string old="int fogLightCount=(int)c[textureStart+53];for(int li=0;li<fogLightCount;li++){int k=textureStart+54+li*35;if(c[k]!=0.0f&&(int)c[k+1]==4)for(int n=0;n<max((int)c[k+34],1);n++)mh_random(10000,&randomSeed);}";
   source=One(source,old,"float3 replayLight,replayShadow,replayCloud,replayCloudShadow;mh_fog_lighting_rng(point,threshold,normalize(eye-point),c,textureStart,cloudStart+544,auxiliaryTexture,displacementTexture,&randomSeed,&replayLight,&replayShadow,&replayCloud,&replayCloudShadow,cloudNormal,cam);");
  }
  // The call signature is augmented before the GI builder clones the kernel.
  int call=source.IndexOf("mh_fog_lighting(",source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal),StringComparison.Ordinal);if(call<0)throw new InvalidOperationException("MC fog render call missing.");int open=call+"mh_fog_lighting(".Length,tail=open,d=1;while(d>0){if(source[tail]=='(')d++;else if(source[tail]==')')d--;if(d>0)tail++;}source=source.Insert(tail,",cam");
  if(transmission){
   source=One(source,"shadow=mh_trans_shadow(point+normal*(2.0f*threshold)+light*threshold,light,limit,","float3 shadowLight=light;if(mh_mc_soft(cam))shadowLight=mh_mc_shadow_direction(light,tan(c[123]*M_PI_F/180.0f),&randomSeed);shadow=mh_trans_shadow(point+normal*(2.0f*threshold)+shadowLight*threshold,shadowLight,limit,");
   source=One(source,"if(c[lk+25]!=0.0f)auxShadow=mh_trans_shadow(point+normal*(2.0f*threshold)+auxLight*threshold,auxLight,lightDistance,c,textureStart,displacementTexture,threshold,tr,&shadowFailures);","if(c[lk+25]!=0.0f){float3 shadowLight=auxLight;if(mh_mc_soft(cam))shadowLight=mh_mc_shadow_direction(auxLight,mh_mc_shadow_range(lightType,c[lk+20],c[lk+24],lightDistance,c[lk+26]),&randomSeed);auxShadow=mh_trans_shadow(point+normal*(2.0f*threshold)+shadowLight*threshold,shadowLight,lightDistance,c,textureStart,displacementTexture,threshold,tr,&shadowFailures);}");
  }else{
   source=One(source,"float3 sp=point+light*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));","float3 shadowLight=light;if(mh_mc_soft(cam)){shadowLight=mh_mc_shadow_direction(light,softRange,&randomSeed);softRange=0;}float3 sp=point+shadowLight*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));");
   source=One(source,"sp+=light*sstep;","sp+=shadowLight*sstep;");
   source=One(source,"float3 sp=point+auxLight*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));","float3 shadowLight=auxLight;if(mh_mc_soft(cam)){shadowLight=mh_mc_shadow_direction(auxLight,mh_mc_shadow_range(lightType,c[lk+20],c[lk+24],lightDistance,c[lk+26]),&randomSeed);softRange=0;}float3 sp=point+shadowLight*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));");
   source=One(source,"sp+=auxLight*sstep;","sp+=shadowLight*sstep;");
  }
  return source;
 }
}
