// SPDX-License-Identifier: GPL-3.0-or-later
// Scene ray/bounce architecture and radiance limiting: Mandelbulber2.34
// shader_global_illumination.cl, commit109fd69ae62f81ef199575d201a7f381fa5a5744.
// Field adapter uses cosine-weighted Lambertian sampling/cumulative throughput.
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class GlobalIlluminationShaderSource {
 static int EndBrace(string s,int start){int depth=0;for(int i=start;i<s.Length;i++){if(s[i]=='{')depth++;else if(s[i]=='}'&&--depth==0)return i+1;}throw new InvalidOperationException("GI shader unmatched braces");}
 static string Once(string s,string a,string b){int k=s.IndexOf(a,StringComparison.Ordinal);if(k<0||s.IndexOf(a,k+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("GI shader anchor drift: "+a);return s[..k]+b+s[(k+a.Length)..];}
 public static string Build(string source,bool transmission){
  string offset="return ts+54+(int)c[ts+53]*35+786+2112+70+551"+(transmission?"+21":"")+";";
  source=Once(source,offset,offset[..^1]+"+8;");
  int begin=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal),brace=source.IndexOf('{',begin),end=EndBrace(source,brace);
  string kernel=source[begin..end],helper=kernel;
  string args=kernel[(kernel.IndexOf('(')+1)..kernel.IndexOf(") {")];
  string output=transmission?"__global float *o,__global const uchar *activeMask":"__global float *o";
  string helperArgs=Once(args,output,"__private float *o"+(transmission?",__global const uchar *activeMask":""))+",float3 rayOrigin,float3 rayDirection,int raySeed,int rayInversion";
  helper="__attribute__((noinline)) void mh_gi_ray("+helperArgs+") "+helper[helper.IndexOf('{')..];
  helper=Once(helper,"int localIndex=(int)get_global_id(0)","int localIndex=0");
  if(transmission){int mask=helper.IndexOf("if(c[sampleMaskStart+15]",StringComparison.Ordinal);if(mask<0)throw new InvalidOperationException("GI mask anchor");helper=helper[..mask]+helper[EndBrace(helper,helper.IndexOf('{',mask))..];helper=Once(helper,"int sampled=c[tr+15]!=0.0f;","int sampled=0;");}
  // Primary lens/aperture state must never change a secondary GI ray.
  // Disable primary film jitter/aperture before it runs; override the final ray
  // after projection setup, and clear fisheye screen clipping for this world ray.
  bool primarySampling=helper.Contains("int mc=(int)cam[29];",StringComparison.Ordinal);
  if(primarySampling)helper=Once(helper,"int mc=(int)cam[29];","int mc=0;");
  const string secondaryStart="    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.";
  helper=Once(helper,secondaryStart,(helper.Contains("int lensCut=0;",StringComparison.Ordinal)?"lensCut=0;":"")+"start=rayOrigin;view=rayDirection;scan=1e-10f;randomSeed=raySeed;float3 giNormal=(float3)(0);float giThreshold=mh_threshold(start,eye,cam,c);\n"+secondaryStart);

  helper=Once(helper,"        alpha=1.0f; depth=dot(point-start,view);", "giNormal=normal;giThreshold=threshold;        alpha=1.0f; depth=dot(point-start,view);");
  int tone=helper.IndexOf("colour=fmax((colour*c[textureStart+40]",StringComparison.Ordinal);if(tone<0)throw new InvalidOperationException("GI linear radiance anchor");int toneEnd=helper.IndexOf('\n',tone);int toneLine=helper.LastIndexOf('\n',tone)+1;helper=helper[..toneLine]+helper[toneEnd..];
  int glow=helper.IndexOf("    if(c[textureStart+45]",StringComparison.Ordinal);if(glow>=0)helper=helper[..glow]+helper[EndBrace(helper,helper.IndexOf('{',glow))..];
  // Secondary footprints must not widen into the emitting surface on grazing rays.
  helper=helper.Replace("mh_threshold(point,eye,cam,c)","fmin(mh_threshold(point,eye,cam,c),giThreshold)");
  if(transmission){helper=Once(helper,"float3 firstNormal=(float3)(0);","float3 firstNormal=(float3)(0);float giFirstThreshold=0.0f;");helper=helper.Replace("firstNormal=found?geometricNormal:(float3)(0);","firstNormal=found?geometricNormal:(float3)(0);giFirstThreshold=threshold;");}
  // Official primary-MC GI reuses the scene evaluator, with its own ray law and march.
  helper=Once(helper,"float giThreshold=mh_threshold(start,eye,cam,c);","float giThreshold=mh_threshold(start,eye,cam,c);int giOfficial=c[mh_scene_start(c,textureStart)-2]!=0.0f,giVolume=giOfficial&&c[mh_scene_start(c,textureStart)-1]!=0.0f;if(giOfficial)scan=giThreshold;");
  if(transmission)helper=Once(helper,"int giOfficial=","giFirstThreshold=giThreshold;int giOfficial=");
  if(transmission){
   helper=Once(helper,"if(giOfficial)scan=giThreshold;","if(giOfficial){inside=0;scan=giThreshold;}");
   // Upstream GI keeps the primary shader input's invertMode for normals,
   // while CalculateDistance itself always follows the ordinary exterior DE.
   helper=Once(helper,"normal=geometricNormal;","if(giOfficial&&rayInversion)geometricNormal=-geometricNormal;normal=geometricNormal;");
   // shader_global_illumination.cl shades one hit per GI bounce. Recursive
   // primary reflection/refraction branches are NOT another GI estimator.
   const string terminal="        trEvents=event+1;trSteps+=marchSteps;";
   int at=helper.IndexOf(terminal,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Official GI optical handoff boundary drifted.");
   helper=helper.Insert(at,"if(giOfficial){float3 radiance=colour;if(giVolume)radiance=fogAccum+fogTrans*radiance;o[0]=radiance.x;o[1]=radiance.y;o[2]=radiance.z;o[3]=alpha;o[4]=found?scan:-1.0f;o[5]=point.x;o[6]=point.y;o[7]=point.z;o[8]=aoBase.x;o[9]=aoBase.y;o[10]=aoBase.z;o[22]=geometricNormal.x;o[23]=geometricNormal.y;o[24]=geometricNormal.z;o[25]=!found&&scan<c[19]?2.0f:0.0f;o[26]=threshold;o[27]=giVolume?1.0f-fogTrans:0.0f;return;}\n");
   const string advance="step=mh_advanced_march_step(step,threshold,cam);";if(!helper.Contains(advance,StringComparison.Ordinal))throw new InvalidOperationException("Official optical GI marching boundary drifted.");helper=helper.Replace(advance,advance+"if(giOfficial&&!giVolume)step=dist*c[21];",StringComparison.Ordinal);
  }

  // shader_global_illumination.cl uses the hit material's RAW reflectance and
  // reflectionsColor, not Fresnel, a palette lookup, or the primary material.
  // Keep these in private secondary-ray outputs; the public film ABI is unchanged.
  helper=Once(helper,"float3 start=eye, view;","float3 start=eye, view;float giHitReflectance=0;float3 giHitTint=(float3)(0);");
  string reflectanceMetadata="giHitReflectance=c[textureStart-3];";
  if(helper.Contains("__constant float*sceneC=c;",StringComparison.Ordinal))reflectanceMetadata+="if((((int)c[mh_scene_start(c,textureStart)-2])&2)!=0&&cam[29]>0){int tint=(int)cam[(int)cam[29]+9],selected=0;if(cam[30]>0){int mt=(int)cam[30];for(int mi=0;mi<(int)cam[mt];mi++)if(c==sceneC+(int)cam[mt+3+mi*2]){selected=mi+1;break;}}giHitTint=vload3(0,cam+tint+selected*3);}";
  helper=Once(helper,"giNormal=normal;giThreshold=threshold;", "giNormal=normal;giThreshold=threshold;"+reflectanceMetadata);
  helper=helper.Replace("o[27]=giVolume?1.0f-fogTrans:0.0f;return;","o[27]=giVolume?1.0f-fogTrans:0.0f;o[28]=giHitReflectance;o[29]=giHitTint.x;o[30]=giHitTint.y;o[31]=giHitTint.z;o[32]=as_float(randomSeed);return;",StringComparison.Ordinal);

  helper=helper.Replace("fmin(mh_threshold(point,eye,cam,c),giThreshold)","(giOfficial?mh_threshold(point,eye,cam,c):fmin(mh_threshold(point,eye,cam,c),giThreshold))",StringComparison.Ordinal);
  if(!transmission){int march=helper.IndexOf("        step=((c[cloudStart]",StringComparison.Ordinal),advance=helper.IndexOf("scan+=step;",march,StringComparison.Ordinal);if(march<0||advance<0)throw new InvalidOperationException("Official MC GI march anchor drift.");helper=helper[..march]+"if(giOfficial&&!giVolume){scan+=dist*c[21];}else{\n"+helper[march..(advance+"scan+=step;".Length)]+"\n}"+helper[(advance+"scan+=step;".Length)..];helper=helper.Replace("if(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f)","if((!giOfficial||giVolume)&&(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f))",StringComparison.Ordinal);}
  if(!transmission)helper=helper.Replace("step=mh_advanced_march_step(step,threshold,cam);","step=mh_advanced_march_step(step,threshold,cam);if(giOfficial)step=dist*c[21];",StringComparison.Ordinal);
  string normals=transmission?"o[22]=firstNormal.x;o[23]=firstNormal.y;o[24]=firstNormal.z;":"o[22]=giNormal.x;o[23]=giNormal.y;o[24]=giNormal.z;";
  string flags=transmission?"o[25]=(float)(trStop&95);":"o[25]=(!found&&scan<c[19])?2.0f:0.0f;";
  helper=helper[..^1]+normals+flags+(transmission?"o[26]=giFirstThreshold;o[27]=0.0f;\n}":"o[26]=giThreshold;o[27]=giVolume?1.0f-fogTrans:0.0f;\n}");
  helper=helper[..^1]+"o[28]=giHitReflectance;o[29]=giHitTint.x;o[30]=giHitTint.y;o[31]=giHitTint.z;o[32]=as_float(randomSeed);\n}";
  string textures="backgroundTexture,environmentTexture,colorTexture,luminosityTexture,diffusionTexture,roughnessTexture,normalMapTexture,reflectanceTexture,displacementTexture,auxiliaryTexture";
  string commonArgs="__global const float *cam,__constant float*c,"+string.Join(',',Array.ConvertAll(textures.Split(','),x=>"__global const uchar*"+x))+(transmission?",__global const uchar*activeMask":"");
  string rayCall="mh_gi_ray(cam,c,"+textures+",sample"+(transmission?",activeMask":"")+",origin,direction,seed,inversion);";
  string function="float3 mh_gi_integrate(float3 point,float3 normal,float3 albedo,float threshold,"+commonArgs+",int seed,__private float* rays,__private float* hits,__private int*flags,int inversion,__private int*resultSeed){\n"+"""
 int ts=147+(int)c[146]*6+6,gs=mh_scene_start(c,ts)-8;
 if(c[gs]==0.0f||c[gs+3]==0.0f)return (float3)(0);
 if(!all(isfinite(normal))||dot(normal,normal)<.5f){*flags|=4;return (float3)(0);}
 seed^=(int)c[gs+5]*1103515245;float3 sum=(float3)(0);
 for(int si=0;si<(int)c[gs+1];si++){
  float3 p=point,n=normal,weight=clamp(albedo,0.0f,1.0f);float t=threshold;
  for(int b=0;b<(int)c[gs+2];b++){
   float u=((float)mh_random(16777214,&seed)+.5f)/16777215.0f,v=((float)mh_random(16777214,&seed)+.5f)/16777215.0f;
   float3 tangent=normalize(cross(fabs(n.z)<.9f?(float3)(0,0,1):(float3)(0,1,0),n)),bitangent=cross(n,tangent);
   float radius=sqrt(u),angle=2.0f*M_PI_F*v;float3 direction=normalize(tangent*(radius*cos(angle))+bitangent*(radius*sin(angle))+n*sqrt(1.0f-u));
   float offset=fmax(t*.125f,9.5367432e-7f*fmax(1.0f,length(p)));float3 origin=p;int verified=0;
   for(int attempt=0;attempt<8;attempt++){origin=p+(direction+n)*offset;float d=mh_distance(origin,c,ts,displacementTexture,t,0);if(isfinite(d)&&d>t*1.001f){verified=1;break;}offset*=2.0f;}
   if(!verified){*flags|=4;break;}
   float sample[33];for(int j=0;j<33;j++)sample[j]=0;(*rays)++;
""" + rayCall + "\n"+"""
   int partial=(int)sample[25]!=0;if(partial)*flags|=2;
   __GI_PARTIAL_POLICY__
   float3 radiance=(float3)(sample[0],sample[1],sample[2]);
   if(sample[4]<0.0f){
    int es=147+(int)c[146]*6;
    if(c[es]!=0.0f){float2 uv=(float2)((-atan2(direction.y,direction.x)+M_PI_F)/(2.0f*M_PI_F)+8.25f,-atan2(direction.z,length(direction.xy))/M_PI_F+.5f+8.0f);radiance=mh_environment_sample(environmentTexture,uv,(int)c[es+1],(int)c[es+2]);}
   }
   if(!all(isfinite(radiance))){*flags|=4;break;}
   sum+=weight*clamp(radiance,0.0f,c[gs+4]);
   if(partial||sample[4]<0.0f)break;
   (*hits)++;p=(float3)(sample[5],sample[6],sample[7]);n=(float3)(sample[22],sample[23],sample[24]);t=sample[26];
   if(!all(isfinite(n))||dot(n,n)<.5f){*flags|=4;break;}
   if(dot(n,direction)>0.0f)n=-n;
   weight*=clamp((float3)(sample[8],sample[9],sample[10]),0.0f,1.0f);
""" +(transmission?"weight*=1.0f-c[gs-21];\n":"")+"""
   if(fmax(weight.x,fmax(weight.y,weight.z))<1e-8f)break;
   if(b+1==(int)c[gs+2])*flags|=1;
  }
 }
 return sum*(c[gs+3]/c[gs+1]);
}
""";
  const string officialLoop="""
 if(c[gs+6]!=0.0f){
  float3 p=point,n=normal,color=albedo,sumOfficial=(float3)(0),lastTint=(float3)(0),lastDirection=(float3)(0);float t=threshold,totalOpacity=0.0f,lastReflectance=0;
  for(int b=0;b<(int)c[gs+2];b++){
   float3 randomVector;randomVector.x=(mh_random(20000,&seed)-10000)/10000.0f;randomVector.y=(mh_random(20000,&seed)-10000)/10000.0f;randomVector.z=(mh_random(20000,&seed)-10000)/10000.0f;randomVector*=1.2f;
   float3 direction=normalize(n+randomVector),origin=p;
   if((((int)c[gs+6])&2)!=0&&lastReflectance>0&&mh_random(1000,&seed)/1000.0f<lastReflectance)direction=lastDirection-2.0f*dot(lastDirection,n)*n;
   float sample[33];for(int j=0;j<33;j++)sample[j]=0;(*rays)++;
   __OFFICIAL_RAY_CALL__
   int partial=(int)sample[25]!=0;if(partial){*flags|=2;break;}
   if(sample[4]>=0.0f&&sample[4]<sample[26]*2.0f)break;
   float3 radiance=(float3)(sample[0],sample[1],sample[2]);if(!all(isfinite(radiance))){*flags|=4;break;}
   if((((int)c[gs+6])&2)!=0&&sample[4]>=0){lastReflectance=sample[28];lastTint=(float3)(sample[29],sample[30],sample[31]);lastDirection=direction;}
   float influence=clamp(1.0f-totalOpacity,0.0f,1.0f);sumOfficial+=clamp(radiance,0.0f,c[gs+4])*(color+lastReflectance*lastTint)*influence;totalOpacity+=sample[27];
   if(sample[4]<0.0f||totalOpacity>1.0f)break;
   (*hits)++;p=(float3)(sample[5],sample[6],sample[7]);n=(float3)(sample[22],sample[23],sample[24]);t=sample[26];color=(float3)(sample[8],sample[9],sample[10]);
   if(!all(isfinite(n))||dot(n,n)<.5f){*flags|=4;break;}
   if(b+1==(int)c[gs+2])*flags|=1;
  }
  *resultSeed=seed;return sumOfficial;
 }
""";
  function=Once(function," seed^=(int)c[gs+5]*1103515245;",officialLoop.Replace("__OFFICIAL_RAY_CALL__",rayCall+"seed=as_int(sample[32]);",StringComparison.Ordinal)+" seed^=(int)c[gs+5]*1103515245;");
  function=function.Replace("__GI_PARTIAL_POLICY__",transmission?"":"if(partial)break;");
  kernel=Once(kernel,"float3 start=eye, view;","float3 start=eye, view;float giRays=0,giHits=0;int giFlags=0;");
  string call="colour+=mh_gi_integrate(point,c[mh_scene_start(c,textureStart)-2]!=0.0f?normal:(dot(normal,view)>0.0f?-normal:normal),surface,threshold,cam,c,"+textures+(transmission?",activeMask":"")+",randomSeed,&giRays,&giHits,&giFlags,"+(transmission?"inside":"0")+",&randomSeed);";
  kernel=Once(kernel,"        alpha=1.0f; depth=dot(point-start,view);",call+"\n        alpha=1.0f; depth=dot(point-start,view);");
  int stride=transmission?21:11;
  if(transmission)kernel=Once(kernel,"int k=localIndex*21;for(int mi=0;mi<21;mi++)","int k=localIndex*24;for(int mi=0;mi<24;mi++)");
  kernel=Once(kernel,"int k=localIndex*"+stride+";","int k=localIndex*"+(stride+3)+";");
  kernel=kernel[..^1]+$"o[k+{stride}]=giRays;o[k+{stride+1}]=giHits;o[k+{stride+2}]=(float)giFlags;\n}}";
  if(!transmission&&source.Contains("int mh_mc_soft(",StringComparison.Ordinal)){
   kernel=Once(kernel,"float giRays=0,giHits=0;int giFlags=0;","float giRays=0,giHits=0;int giFlags=0;float3 giPrimaryNormal=(float3)(0);");
   kernel=Once(kernel,call,"giPrimaryNormal=normal;"+call);
   kernel=Once(kernel,"int k=localIndex*14;","int k=localIndex*17;");
   kernel=kernel[..^1]+"o[k+14]=giPrimaryNormal.x;o[k+15]=giPrimaryNormal.y;o[k+16]=giPrimaryNormal.z;\n}";
  }
  return source[..begin]+helper+"\n"+function+"\n"+kernel+source[end..];
 }
}

