// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class CameraDispersionShaderSource{
 internal const string Helper="""
float3 mh_ca_hsv(float hue){float3 rgb=(float3)(1);float h=hue/60.0f;int i=(int)h;float f=h-i,p=0.0f,q=1.0f-f,t=f;switch(i){case 0:rgb=(float3)(1,t,p);break;case 1:rgb=(float3)(q,1,p);break;case 2:rgb=(float3)(p,1,t);break;case 3:rgb=(float3)(p,q,1);break;case 4:rgb=(float3)(t,p,1);break;case 5:rgb=(float3)(1,p,q);break;}return rgb;}
float3 mh_ca_spectrum(float hue){return mh_ca_hsv(fmod(360.0f+hue-60.0f,360.0f))*2.0f;}
float mh_ca_factor(float hue,float gain){float strength=gain*0.01f;return 1.0f-strength+strength*hue/180.0f;}
float3 mh_ca_ray(float3 view,float3 forward,float hue,float strength){return normalize(view-forward*(hue/20000.0f*strength));}
""";
 internal static string Build(string source,bool optics){
  int k=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(k<0)throw new InvalidOperationException("Camera dispersion kernel missing");string prefix=source[..k];source=source[k..];
  void One(string a,string b){int i=source.IndexOf(a,StringComparison.Ordinal);if(i<0||source.IndexOf(a,i+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Camera dispersion anchor drift: "+a);source=source[..i]+b+source[(i+a.Length)..];}
  const string aperture="if(mc>0&&cam[mc+2]!=0.0f)mh_mc_dof(&start,&view,right,up,cam[mc+3],cam[mc+4],(int)cam[17]==1,&randomSeed);";
  One(aperture,aperture+"\nfloat mhMcHueEffect=1.0f;float3 mhMcSpectrum=(float3)(1);if(mc>0&&cam[mc+6]!=0.0f){float hue=mh_random(3600,&randomSeed)/10.0f;mhMcSpectrum=mh_ca_spectrum(hue);mhMcHueEffect=mh_ca_factor(hue,cam[mc+7]);view=mh_ca_ray(view,f,hue,cam[mc+8]);}\n");
  if(optics)One("float spectralIorDivisor=1.0f,materialIor=","float spectralIorDivisor=mhMcHueEffect,materialIor=");
  One("o[k]=colour.x;o[k+1]=colour.y;o[k+2]=colour.z;","colour*=mhMcSpectrum;o[k]=colour.x;o[k+1]=colour.y;o[k+2]=colour.z;");
  return Helper+"\n"+prefix+source;
 }
}
public sealed partial class OpenClMandelbulb{
 readonly bool cameraDispersionProgram;OpenClMandelbulb? cameraDispersionEngine;
 OpenClMandelbulb GetCameraDispersionEngine()=>cameraDispersionEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,true,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,true,volumeLightingProgram,iridescenceProgram,true,stereoProgram,volumeFogGiProgram));
}
