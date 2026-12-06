// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class FogSamplingShaderSource {
 internal const string ColorFactor="float mh_iteration_color_factor(float value,float low,float high){return low==high?(value>low?1.0f:0.0f):clamp((value-low)/(high-low),0.0f,1.0f);}";
 // Applied only to a private sampling engine. Full-quality shader/cache bytes stay unchanged.
 internal static string Build(string source){
  // Official shader_volumetric.cl evaluates color only at positive opacity.
  // There L>Trim: a collapsed first interval therefore has +infinity, clamped
  // to1. At zero opacity the color is unused; avoid evaluating0/0 there.
  const string first="clamp((iters-c[64])/(c[66]-c[64]),0.0f,1.0f)";
  const string second="clamp((iters-c[66])/(c[67]-c[66]),0.0f,1.0f)";
  if(!source.Contains(first,StringComparison.Ordinal)||!source.Contains(second,StringComparison.Ordinal))throw new InvalidOperationException("Iteration fog color anchors missing");
  source=ColorFactor+"\n"+source.Replace(first,"mh_iteration_color_factor((float)iters,c[64],c[66])",StringComparison.Ordinal).Replace(second,"mh_iteration_color_factor((float)iters,c[66],c[67])",StringComparison.Ordinal);

  const string init="int marchSteps=0;";
  if(!source.Contains(init,StringComparison.Ordinal))throw new InvalidOperationException("Fog sampling state anchor missing");
  source=source.Replace(init,"int fogLastSample=-1000,fogLastKind=-1;float3 fogCachedLight=(float3)(0),fogCachedShadow=(float3)(0),fogCachedCloud=(float3)(0),fogCachedCloudShadow=(float3)(0),fogCachedAO=(float3)(0);\n"+init,StringComparison.Ordinal);
  const string start="if(!fastVolumetricFog&&(iterationOpacity>0.0f||cloudsOpacity>0.0f||(basicOpacity>0.0f&&c[23]!=0.0f)||(distanceOpacity>0.0f&&c[24]!=0.0f)))mh_fog_lighting";
  int a=source.IndexOf(start,StringComparison.Ordinal);bool mcAo=source.Contains("void mh_mc_ao_replay(",StringComparison.Ordinal);string end="if(!fastVolumetricFog&&iterationOpacity>0.0f)volumeAO=mh_fog_ambient_occlusion(point,eye,threshold,cam,c,textureStart,displacementTexture"+(mcAo?",&randomSeed":"")+");";
  int b=source.IndexOf(end,a,StringComparison.Ordinal);if(a<0||b<0)throw new InvalidOperationException("Fog sampling lighting anchor missing");
  string original=source[a..(b+end.Length)];
  string replacement="""
int fogKind=(iterationOpacity>0.0f?1:0)|(cloudsOpacity>0.0f?2:0)|(basicOpacity>0.0f&&c[23]!=0.0f?4:0)|(distanceOpacity>0.0f&&c[24]!=0.0f?8:0);
if(!fastVolumetricFog&&fogKind!=0){
 if(fogKind!=fogLastKind||count-fogLastSample>=(int)cam[28]){
 FOG_ORIGINAL
 fogCachedLight=volumeLights;fogCachedShadow=volumeLightsWithShadows;fogCachedCloud=volumeLightsClouds;fogCachedCloudShadow=volumeLightsCloudsWithShadows;fogCachedAO=volumeAO;fogLastSample=count;fogLastKind=fogKind;
 }else{
 volumeLights=fogCachedLight;volumeLightsWithShadows=fogCachedShadow;volumeLightsClouds=fogCachedCloud;volumeLightsCloudsWithShadows=fogCachedCloudShadow;volumeAO=fogCachedAO;
 // Preserve the random stream consumed by enabled Beam light sampling. Cloud
 // march jitter and subsequent stochastic surface shading must not shift.
 int fogLightCount=(int)c[textureStart+53];for(int li=0;li<fogLightCount;li++){int k=textureStart+54+li*35;if(c[k]!=0.0f&&(int)c[k+1]==4)for(int n=0;n<max((int)c[k+34],1);n++)mh_random(10000,&randomSeed);}
 }
}else fogLastKind=-1;
""";
  // Match full lighting first, AO second: beam/soft-shadow draws precede the
  // AO-vector draw. The MC light builder later replaces this legacy replay loop.
  const string lightReplay="int fogLightCount=(int)c[textureStart+53];for(int li=0;li<fogLightCount;li++){int k=textureStart+54+li*35;if(c[k]!=0.0f&&(int)c[k+1]==4)for(int n=0;n<max((int)c[k+34],1);n++)mh_random(10000,&randomSeed);}";
  if(mcAo)replacement=replacement.Replace(lightReplay,lightReplay+"\nif(iterationOpacity>0.0f)mh_mc_ao_replay(cam,c,&randomSeed);",StringComparison.Ordinal);
  return source[..a]+replacement.Replace("FOG_ORIGINAL",original,StringComparison.Ordinal)+source[(b+end.Length)..];
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool fogSamplingProgram;
 OpenClMandelbulb? fogSamplingEngine;
 readonly Mandelhopper.Orbit.OrbitProgram? fogFixedProgram;
 readonly int fogFixedIterations;
 OpenClMandelbulb GetFogSamplingEngine()=>fogSamplingEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,BoxProgramsOnly,Kleinian4DProgramsOnly,AboxProgramsOnly,AboxProgramLayout,transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,true,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,deltaPrecisionProgram,linearDeOffsetProgram,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
