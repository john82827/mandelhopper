// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text.RegularExpressions;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class SimpleGlowShaderSource{
 internal const int CameraFlag=35;
 // opencl_engine_render_fractal.cpp: SIMPLE_GLOW is selected by enabled
 // volumetric effects, not by Glow intensity or the light's intensity.
 internal static bool UsesSimple(FogControls fog,LightingControls light,AuxiliaryLightingControls aux)=>
  !(fog.Basic.Enabled||fog.Distance is{Enabled:true,Density:>0}||fog.EffectiveIteration.Enabled||fog.EffectiveClouds.EffectiveField.Enabled||light.OrbitTrapLights is{Enabled:true}||light is{Enabled:true,Volumetric:true}||aux.Lights.Any(l=>l.Enabled&&(l.Volumetric||l.Type!=AuxiliaryLightType.Directional&&l.Visibility>0)));
 internal const string Helper="""
int mh_uses_simple_glow(__global const float*cam,MH_C_STORAGE*c,int ts){return c[ts+45]!=0.0f&&cam[35]!=0.0f;}
void mh_simple_glow(int steps,MH_C_STORAGE*c,int ts,float3*emission,float*transmittance,float*alpha){
 float glow=(float)steps*c[ts+46]/512.0f*c[21],glowN=fmax(1.0f-glow,0.0f);
 float3 glowColor=glowN*vload3(0,c+ts+47)+glow*vload3(0,c+ts+50);
 glow*=.7f;float opacity=fmin(glow,1.0f);
 *emission=glow*glowColor;*transmittance=1.0f-opacity;*alpha+=opacity;
}
""";
 static string One(string s,string key,string replacement){int at=s.IndexOf(key,StringComparison.Ordinal);if(at<0||s.IndexOf(key,at+key.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Simple Glow boundary drift: "+key);return s[..at]+replacement+s[(at+key.Length)..];}
 internal static string Build(string source,bool transmission){
  const string body="float glow=clamp((float)marchSteps*c[textureStart+46]/512.0f*c[21],0.0f,1.0f);colour+=mix((float3)(c[textureStart+47],c[textureStart+48],c[textureStart+49]),(float3)(c[textureStart+50],c[textureStart+51],c[textureStart+52]),glow)*glow;";
  source=One(source,body,"float glow=0;if(mh_uses_simple_glow(cam,c,textureStart)){float3 simpleEmission;float simpleTrans;mh_simple_glow(marchSteps,c,textureStart,&simpleEmission,&simpleTrans,&alpha);colour=simpleEmission+simpleTrans*colour;}else{"+body+"}");
  // Fog-GI can select a volume-capable program even when native SIMPLE_GLOW
  // applies. Skip the full pass and permit the simple tail in that situation.
  source=Regex.Replace(source,@"if\(cam\[31\]>0\.0f([^{}]*?)\)\{mh_official_volume",m=>"if(cam[31]>0.0f&&!mh_uses_simple_glow(cam,c,textureStart)"+m.Groups[1].Value+"){mh_official_volume");
  source=source.Replace("if(cam[31]==0.0f&&c[textureStart+45]!=0.0f){float glow=","if((cam[31]==0.0f||mh_uses_simple_glow(cam,c,textureStart))&&c[textureStart+45]!=0.0f){float glow=",StringComparison.Ordinal);
  const string anchor="float alpha=c[113]; float depth=-1;";int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(kernel<0)throw new InvalidOperationException("Simple Glow kernel missing.");
  string prefix=source[..kernel],main=source[kernel..];
  if(transmission){
   // Q2 shades Glow on every exterior ray below. The post-stack tail is
   // retained for Q0/Q1 and the unchanged non-simple fallback, otherwise
   // Q2 receives SIMPLE_GLOW twice.
   int tails=0;
   main=Regex.Replace(main,@"if\(([^{}\r\n]+)\)\{float glow=0;",m=>{tails++;return "if((!official||!mh_uses_simple_glow(cam,c,textureStart))&&("+m.Groups[1].Value+")){float glow=0;";});
   if(tails!=1)throw new InvalidOperationException("Simple Glow optical tail boundary drifted.");
   main=One(main,anchor,anchor+"float simpleGlowAlpha=found?1.0f:alpha;if(official&&!inside&&mh_uses_simple_glow(cam,c,textureStart))mh_simple_glow(marchSteps,c,textureStart,&fogAccum,&fogTrans,&simpleGlowAlpha);");
   const string coverage="clearSum+=fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z))*";
   int at=main.IndexOf(coverage,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Simple Glow optical coverage missing.");int end=main.IndexOf(';',at);
   main=main[..at]+coverage+"(1.0f-(mh_uses_simple_glow(cam,c,textureStart)?simpleGlowAlpha:"+(main.Contains("float volumeAlpha",StringComparison.Ordinal)||main.Contains(",volumeAlpha=",StringComparison.Ordinal)?"(cam[31]>0.0f?volumeAlpha:alpha)":"alpha")+"));"+main[(end+1)..];
  }
  int gi=prefix.IndexOf("void mh_gi_ray(",StringComparison.Ordinal),giEnd=gi<0?-1:prefix.IndexOf("float3 mh_gi_integrate(",gi,StringComparison.Ordinal);
  if(gi>=0&&giEnd>gi){
   string ray=prefix[gi..giEnd];ray=One(ray,anchor,anchor+"float simpleGlowAlpha=found?1.0f:alpha;if(giVolume"+(transmission?"&&!inside":"")+"&&mh_uses_simple_glow(cam,c,textureStart))mh_simple_glow(marchSteps,c,textureStart,&fogAccum,&fogTrans,&simpleGlowAlpha);");
   // SIMPLE_GLOW needs no media pass. A Glow-only GI ray must still compose
   // its affine radiance when camera slot 31 and every media flag are zero.
   if(!transmission){
    const string composite="colour=fogAccum+fogTrans*colour;";
    int at=ray.IndexOf(composite,StringComparison.Ordinal);
    if(at<0)throw new InvalidOperationException("Simple Glow GI composition missing.");
    int condition=ray.LastIndexOf("if(",at,StringComparison.Ordinal),brace=ray.IndexOf('{',condition);
    if(condition<0||brace>at)throw new InvalidOperationException("Simple Glow GI composition condition missing.");
    ray=ray[..condition]+"if((giVolume&&mh_uses_simple_glow(cam,c,textureStart))||("+ray[(condition+3)..(brace-1)]+")){"+ray[(brace+1)..];
   }
   ray=Regex.Replace(ray,@"o\[27\]=giVolume[^;]+;",m=>m.Value+"if(giVolume&&mh_uses_simple_glow(cam,c,textureStart))o[27]=0.0f;");
   prefix=prefix[..gi]+ray+prefix[giEnd..];
  }
  source=prefix+main;kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);gi=source.IndexOf("void mh_gi_ray(",StringComparison.Ordinal);int insert=gi>=0?source.LastIndexOf('\n',gi)+1:kernel;
  var declaration=Regex.Match(source,@"__kernel\s+void\s+render_fast\([^)]*\)");bool global=Regex.IsMatch(declaration.Value,@"__global\s+const\s+float\s*\*\s*c\b");
  return source.Insert(insert,Helper.Replace("MH_C_STORAGE",global?"__global const float":"__constant float",StringComparison.Ordinal)+"\n");
 }
}
