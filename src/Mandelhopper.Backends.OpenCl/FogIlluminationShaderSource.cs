// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
// Mandelbulber 2.34 shader_global_illumination.cl volumetricMode=true:
// an isotropic first direction, at most two surface bounces, and no recursive
// volume integration. This separate call graph prevents OpenCL recursion.
internal static class FogIlluminationShaderSource {
 internal const string Textures="backgroundTexture,environmentTexture,colorTexture,luminosityTexture,diffusionTexture,roughnessTexture,normalMapTexture,reflectanceTexture,displacementTexture,auxiliaryTexture";
 static string Change(string s,string a,string b){if(!s.Contains(a,StringComparison.Ordinal))throw new InvalidOperationException("Fog GI source anchor drifted: "+a);return s.Replace(a,b,StringComparison.Ordinal);}
 internal static string Build(string source){
  int ray=source.IndexOf("void mh_gi_ray(",StringComparison.Ordinal),integrate=source.IndexOf("float3 mh_gi_integrate(",StringComparison.Ordinal),kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);
  if(ray<0||integrate<ray||kernel<integrate)return "";
  string helper=source[ray..integrate];
  helper=Change(helper,"void mh_gi_ray(","__attribute__((noinline)) void mh_fog_gi_ray(");
  helper=Change(helper,"giOfficial=c[mh_scene_start(c,textureStart)-2]!=0.0f","giOfficial=1");
  helper=Change(helper,"giVolume=giOfficial&&c[mh_scene_start(c,textureStart)-1]!=0.0f","giVolume=0");
  // Return the exact RNG bits after secondary shading, not a lossy FP32 int.
  helper=helper.Replace("return;","o[32]=as_float(randomSeed);return;",StringComparison.Ordinal);
  int last=helper.LastIndexOf('}');helper=helper.Insert(last,"o[32]=as_float(randomSeed);");
  string function=source[integrate..kernel];
  function=Change(function,"float3 mh_gi_integrate(","__attribute__((noinline)) float3 mh_fog_gi_integrate(");
  function=Change(function,"int seed,__private float* rays","__private int* fogSeed,__private float* rays");
  function=Change(function,"int ts=147+","int seed=*fogSeed;int ts=147+");
  function=Change(function,"if(!all(isfinite(normal))||dot(normal,normal)<.5f){*flags|=4;return (float3)(0);}","");
  function=Change(function,"b<(int)c[gs+2]","b<2");
  function=Change(function,"normalize(n+randomVector)","normalize(b==0?randomVector:n+randomVector)");
  function=Change(function,"mh_gi_ray(","mh_fog_gi_ray(");
  function=Change(function,"return sumOfficial;","*fogSeed=seed;return sumOfficial;");
  // The native Lambertian branch is inactive for this official-only caller.
  // This caller is exclusively official fog GI; omit the inactive native estimator.
  function=Change(function,"if(c[gs+6]!=0.0f){","{");
  int native=function.IndexOf(" seed^=(int)c[gs+5]*1103515245;",StringComparison.Ordinal);if(native<0)throw new InvalidOperationException("Fog GI native fallback boundary drifted.");function=function[..native]+"}\n";
  return helper+function;
 }
 internal static string ExtraDeclarations(bool transmission)=>",__global const uchar*backgroundTexture,__global const uchar*environmentTexture,__global const uchar*colorTexture,__global const uchar*luminosityTexture,__global const uchar*diffusionTexture,__global const uchar*roughnessTexture,__global const uchar*normalMapTexture,__global const uchar*reflectanceTexture"+(transmission?",__global const uchar*activeMask":"");
 internal static string ExtraArguments(bool transmission)=>",backgroundTexture,environmentTexture,colorTexture,luminosityTexture,diffusionTexture,roughnessTexture,normalMapTexture,reflectanceTexture"+(transmission?",activeMask":"");
 internal static string Lighting(bool transmission)=>"if(cam[v+38+2*(int)cam[v+37]]!=0.0f){float fogRays=0,fogHits=0;int fogFlags=0;int fogGiLocalSeed=randomSeed;__private int*fogGiSeed=&randomSeed;if(cam[28]>1){uint fogGiMix=(uint)randomSeed^((uint)count*0x9e3779b9u)^0x46474931u;fogGiMix^=fogGiMix>>16;fogGiMix*=0x7feb352du;fogGiMix^=fogGiMix>>15;fogGiMix*=0x846ca68bu;fogGiMix^=fogGiMix>>16;fogGiLocalSeed=(int)(fogGiMix&0x7fffffffu);fogGiSeed=&fogGiLocalSeed;}float3 fogGi=mh_fog_gi_integrate(point,(float3)(0),(float3)(1),threshold,cam,c,"+Textures+(transmission?",activeMask":"")+",fogGiSeed,&fogRays,&fogHits,&fogFlags,0,fogGiSeed);volumeLights+=fogGi;volumeLightsWithShadows+=fogGi;}";
}

