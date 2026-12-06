// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class FieldLimitsShaderSource {
 internal static string Build(string source){
  const string signature="__attribute__((noinline)) MhSample mh_eval_graph(";int at=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",at,StringComparison.Ordinal);
  if(at<0||end<0)throw new InvalidOperationException("Field Limits evaluator anchor missing");string body=source[at..end];
  const string start="MhSample stack[64];int count=mh_graph_count(g);";
  const string branch="else if(type==6)";
  if(!body.Contains(start,StringComparison.Ordinal)||!body.Contains(branch,StringComparison.Ordinal))throw new InvalidOperationException("Field Limits node ABI drift");
  body=body.Replace(start,start+"int limitRoot=count>0?1+(count-1)*MH_NODE_STRIDE:0;float limitDistance=0.0f;if(limitRoot>0&&(int)g[limitRoot]==8){float3 box=max(point-vload3(0,g+limitRoot+5),vload3(0,g+limitRoot+2)-point);limitDistance=fmax(fmax(box.x,box.y),box.z);if(limitDistance>detail){MhSample outside=(MhSample){0};outside.z=(float4)(point,0);outside.de=1;outside.r=length(point);outside.distance=limitDistance;outside.signedDistance=limitDistance;outside.maxiter=0;outside.iters=0;outside.sourceNode=-1;return outside;}}",StringComparison.Ordinal);
  body=body.Replace(branch,"else if(type==8){MhSample limited=stack[(int)g[k+1]];if(limitDistance<detail){limited.distance=fmax(limited.distance,limitDistance);limited.signedDistance=fmax(limited.signedDistance,limitDistance);}stack[i]=limited;}"+branch,StringComparison.Ordinal);
  return source[..at]+body+source[end..];
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool fieldLimitsProgram;OpenClMandelbulb? fieldLimitsEngine;
 OpenClMandelbulb GetFieldLimitsEngine()=>fieldLimitsEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,true,coloredReflectionProgram,deltaPrecisionProgram,linearDeOffsetProgram,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
