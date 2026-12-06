// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class ColoredReflectionShaderSource {
 internal static string Build(string source){
  // ray_recursion.cl899..900 uses RGB only for reflected radiance;
  // local/transmitted radiance uses the scalar mean of reflectDiffused.
  // The base Q2 shader already implements this exact law. Keep this private
  // family for per-object tint/HDR packing. Preserve scalar local weights;
  // the official shader has no upper clamp on authored reflectance.
  if(!source.Contains("float tw=c[tr]*reflectanceN,localWeight=(1.0f-reflectAvg*fresnel)*(1.0f-tw);",StringComparison.Ordinal))throw new InvalidOperationException("Official RGB reflection blend anchor drift");
  const string clipped="float3 reflectRgb=clamp((float3)(c[envStart+3])*mh_gradient_point(point,c,cam,colorStart+655,textureStart,(float3)(1)),(float3)(0),(float3)(1));";
  if(!source.Contains(clipped,StringComparison.Ordinal))throw new InvalidOperationException("HDR reflection RGB boundary drift");
  return source.Replace(clipped,"float3 reflectRgb=fmax((float3)(c[envStart+3])*mh_gradient_point(point,c,cam,colorStart+655,textureStart,(float3)(1)),(float3)(0));",StringComparison.Ordinal);
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool coloredReflectionProgram;OpenClMandelbulb? coloredReflectionEngine;
 static bool WantsColoredReflection(MaterialControls? material,ColoringControls? coloring){
  bool Own(MaterialControls? current,ColoringControls? colors){
   if(current?.HasSignedTransmission==true)return true;
   if(!MaterialControls.NeedsOwnOptics(current))return false;if(current!.HasReflectancePerlin)return true;if(current.EffectiveTextureLayers.Any(t=>t.Enabled&&t.Type is TextureLayerType.Reflectance or TextureLayerType.Diffusion))return true;if(current.Reflectance<=0)return false;if(current.Reflectance>1||current.HasReflectionTint||current.EffectiveIridescence.Enabled)return true;
   var layer=current.EffectiveGradientLayers.FirstOrDefault(x=>x.Type==MaterialGradientChannel.Reflectance);var gradient=layer?.EffectiveGradient??colors?.Gradient(MaterialGradientChannel.Reflectance);
   return (layer?.Enabled??colors?.Enabled??false)&&gradient?.Enabled==true&&gradient.Colors.Any(c=>c.X!=c.Y||c.Y!=c.Z);
  }
  return Own(material,coloring)||material?.SceneMaterials?.Entries.Any(e=>Own(e.Material,e.Coloring??coloring))==true;
 }
 static bool HasOpticalReflectancePerlin(MaterialControls? material)=>
  material is not null&&(MaterialControls.NeedsOwnOptics(material)&&material.HasReflectancePerlin||material.SceneMaterials?.Entries.Any(e=>MaterialControls.NeedsOwnOptics(e.Material)&&e.Material.HasReflectancePerlin)==true);
 OpenClMandelbulb GetColoredReflectionEngine()=>coloredReflectionEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,true,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,true,deltaPrecisionProgram,linearDeOffsetProgram,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
