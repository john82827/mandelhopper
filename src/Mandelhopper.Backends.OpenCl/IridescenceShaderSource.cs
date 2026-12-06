// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Collections.Generic;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class IridescenceShaderSource{
 internal const string Helper="""
float3 mh_ir_hsv(float hue,float sat,float val){float3 rgb=(float3)(1);float h=hue/60.0f;int i=(int)h;float f=h-i,p=val*(1.0f-sat),q=val*(1.0f-sat*f),t=val*(1.0f-sat*(1.0f-f));switch(i){case 0:rgb=(float3)(val,t,p);break;case 1:rgb=(float3)(q,val,p);break;case 2:rgb=(float3)(p,val,t);break;case 3:rgb=(float3)(p,q,val);break;case 4:rgb=(float3)(t,p,val);break;case 5:rgb=(float3)(val,p,q);break;}return rgb;}
float3 mh_ir_color(float dist1,float dist2,float delta,float intensity,float thickness){if(intensity<=0)return (float3)(1);float diff=fabs(dist1-dist2),surfaceThickness=diff>0.0f?delta*thickness/diff:1e6f;float rainbowIndex=fmod(surfaceThickness,1.0f)*360.0f;float sat=intensity/(0.1f+surfaceThickness);if(sat>1.0f)sat=1.0f;return mh_ir_hsv(rainbowIndex,sat,1.0f);}
""";
 internal static string Build(string source,bool optics){
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(kernel<0)throw new InvalidOperationException("Iridescence render kernel missing.");string prefix=source[..kernel];source=source[kernel..];
  int gi=prefix.IndexOf("void mh_gi_ray(",StringComparison.Ordinal);if(gi>=0){int end=prefix.IndexOf("float3 mh_gi_integrate(",gi,StringComparison.Ordinal);if(end<0)throw new InvalidOperationException("Iridescence GI boundary missing.");prefix=prefix[..gi]+Shade(prefix[gi..end],false)+prefix[end..];}
  return Helper+"\n"+prefix+Shade(source,optics);
 }
 static string Shade(string source,bool optics){
  string One(string a,string b){int n=source.IndexOf(a,StringComparison.Ordinal);if(n<0||source.IndexOf(a,n+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Iridescence anchor drift: "+a);return source=source[..n]+b+source[(n+a.Length)..];}
  One("float3 start=eye, view;","float3 mhIrColor=(float3)(1);float3 start=eye, view;");
  const string hit="float3 lightColor=(float3)(c[94],c[95],c[96]);";
  string compute="""
mhIrColor=(float3)(1);int ir=(int)cam[32],irIndex=(int)((c-sceneC)/(int)cam[ir]),irSlot=ir+1+irIndex*3;
if(cam[irSlot]!=0.0f){float irSpan=cam[16]-cam[15];float irDelta=cam[17]!=0.0f?length(point-eye)*(irSpan/cam[12])/c[16]:irSpan/c[16];if((int)cam[17]==3)irDelta*=0.5f;irDelta=fmax(irDelta,1e-6f);float irDist=mh_distance(point-view*irDelta,c,textureStart,displacementTexture,threshold,0);mhIrColor=mh_ir_color(dist,irDist,irDelta,cam[irSlot+1],cam[irSlot+2]);}
plastic*=mhIrColor;metal*=mhIrColor;
""";
  One(hit,compute+hit);
  One("(auxPlastic+auxMetal)*auxIntensity","(auxPlastic+auxMetal)*mhIrColor*auxIntensity");
  // Environment-map shading is not modulated by iridescence in shader_object.cl.
  // Recursive reflection reflectDiffused is, before Fresnel and local weights.
  if(optics)One("float reflectAvg=(reflectRgb.x+reflectRgb.y+reflectRgb.z)/3.0f;","reflectRgb*=mhIrColor;float reflectAvg=(reflectRgb.x+reflectRgb.y+reflectRgb.z)/3.0f;");
  return source;
 }
}
public sealed partial class OpenClMandelbulb{
 readonly bool iridescenceProgram;OpenClMandelbulb? iridescenceEngine;
 static bool WantsIridescence(MaterialControls? m)=>m?.EffectiveIridescence.Enabled==true||m?.SceneMaterials?.Entries.Any(e=>e.Material.EffectiveIridescence.Enabled)==true;
 OpenClMandelbulb GetIridescenceEngine()=>iridescenceEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,true,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,true,volumeLightingProgram,true,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
 static void PackIridescence(List<float> camera,MaterialControls material){camera[32]=camera.Count;camera.Add(0);foreach(var m in (material.SceneMaterials?.Entries??Array.Empty<SceneMaterialEntry>()).Select(e=>e.Material).Prepend(material)){var i=m.EffectiveIridescence;i.Validate();camera.AddRange(new[]{i.Enabled?1f:0f,(float)i.Intensity,(float)i.SubsurfaceThickness});}}
}
