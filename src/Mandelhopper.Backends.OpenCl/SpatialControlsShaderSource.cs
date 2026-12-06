// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text.RegularExpressions;using Mandelhopper.Core;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
internal static class SpatialControlsShaderSource {
 internal static string Build(string source){
  // Repeated/placed neighbour sampling requires the shared world-space Delta
  // contract even when a legacy factory did not set its optional feature flag.
  if(!source.Contains(",float worldRadius,float worldDetail){",StringComparison.Ordinal))source=DeltaPrecisionShaderSource.Build(source);
  source += "\n__kernel void placement_probe(__global const float*p,__constant float*c,__global float*o){int i=(int)get_global_id(0);MhSample v=mh_field_profile(vload3(0,p+4*i),c,c+15,0.0f,0,1);o[i]=clamp(v.distance,0.0f,5.0f); }\n";
  const string folded="state->customDistance=1;}continue;}if(op==254)";
  if(!source.Contains(folded,StringComparison.Ordinal))throw new InvalidOperationException("Global folding schedule anchor drifted.");
  source=source.Replace(folded,"state->customDistance=1;}if(state->nineSelected>=0){"+GlobalFoldControls.PackedCode+"}continue;}if(op==254)",StringComparison.Ordinal);
  var radius=Regex.Match(source,@"float mh_orbit_radius_fixed\([^)]*\)\s*\{");if(!radius.Success)throw new InvalidOperationException("Seed radius helper anchor drifted.");string storage=radius.Value.Contains("__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  string helper="float3 mh_repeat_seed(float3 point,"+storage+"*g,int k){float3 r=vload3(0,g+k+91);return (float3)(mh_repeat_axis(point.x,r.x),mh_repeat_axis(point.y,r.y),mh_repeat_axis(point.z,r.z));}\n";
  source=source.Insert(radius.Index,helper);source=source.Replace(radius.Value,radius.Value+"point=mh_repeat_seed(point,g,k);",StringComparison.Ordinal);
  const string signature="MhSample mh_eval_graph(";int start=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",start,StringComparison.Ordinal);if(start<0||end<0)throw new InvalidOperationException("Spatial evaluator anchor drifted.");string body=source[start..end];
  const string orbit="if(type==5){";if(body.Split(orbit,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Initial orbit point anchor drifted.");body=body.Replace(orbit,orbit+"float3 unwrappedSeed=point;point=mh_repeat_seed(point,g,k);",StringComparison.Ordinal);
  // Each finite-difference neighbour must map the original local seed once.
  // Mapping an already-wrapped centre again introduces FLOAT32 seam drift.
  body=body.Replace("mh_newton_delta_distance(point,r,","mh_newton_delta_distance(unwrappedSeed,r,",StringComparison.Ordinal).Replace("mh_newton_fast_delta_distance(point,r,","mh_newton_fast_delta_distance(unwrappedSeed,r,",StringComparison.Ordinal);
  const string branch="else if(type==6)";if(!body.Contains(branch,StringComparison.Ordinal))throw new InvalidOperationException("Camera-distance node branch drifted.");body=body.Replace(branch,"else if(type==9){MhSample v=stack[(int)g[k+1]];float nearDistance=g[k+5]-length(worldPoint-vload3(0,g+k+2));v.distance=fmax(v.distance,nearDistance);v.signedDistance=fmax(v.signedDistance,nearDistance);if(nearDistance>worldDetail){v.maxiter=0;v.iters=0;}stack[i]=v;}"+branch,StringComparison.Ordinal);
  // Legacy metadata restoration must not resurrect interior/maxiter fog inside
  // the camera exclusion. Outside that exclusion its old metadata is retained.
  const string restore="return metadata;";if(!body.Contains(restore,StringComparison.Ordinal))throw new InvalidOperationException("Near-distance metadata restore anchor drifted.");body=body.Replace(restore,"for(int vi=0;vi<count;vi++){int vk=1+vi*MH_NODE_STRIDE;if((int)g[vk]==9&&g[vk+5]-length(worldPoint-vload3(0,g+vk+2))>worldDetail){metadata.maxiter=0;metadata.iters=0;break;}}return metadata;",StringComparison.Ordinal);source=source[..start]+body+source[end..];
  const string color="    float4 z=(float4)(point.x,point.y,point.z,f[14]),point4=";if(!source.Contains(color,StringComparison.Ordinal))throw new InvalidOperationException("Seed coloring point anchor drifted.");return OfficialBooleanShaderSource.Build(FieldRepeatShaderSource.Build(WaterPrimitiveShaderSource.Build(PrimarySamplingShaderSource.Build(ProjectionLensShaderSource.Build(DistanceModesShaderSource.Build(source.Replace(color,"    if(formulaType==5&&programK>0)point=mh_repeat_seed(point,g,programK);\n"+color,StringComparison.Ordinal)))))));
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool spatialControlsProgram;OpenClMandelbulb? spatialControlsEngine;
 static bool WantsSpatialControls(FieldGraph field)=>field.Root.PostOrder().Any(n=>n is BooleanFieldNode{OfficialEvaluation:true}||n is FieldRepeatNode||n is CameraDistanceFieldNode||n is PrimitiveFieldNode{Primitive:{OfficialSurfaceColoring:true}}||n is PrimitiveFieldNode{Primitive:{Kind:PrimitiveKind.Water}}||n is OrbitProgramFieldNode orbit&&(FieldSeedRepeat.Active(orbit.SeedRepeat)||orbit.Program.Steps.FirstOrDefault() is NineHybridHeaderStep{GlobalFolds:{Active:true}}||orbit.Program.Steps.FirstOrDefault() is NineHybridHeaderStep{DistanceModes:{Active:true}}));
 OpenClMandelbulb GetSpatialControlsEngine()=>spatialControlsEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,true,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,false,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,true,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
