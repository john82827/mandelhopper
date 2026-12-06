// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text.RegularExpressions;using Mandelhopper.Core;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
internal static class DeltaPrecisionShaderSource {
 internal static string Build(string source){
  foreach(string name in new[]{"mh_newton_delta_distance","mh_newton_fast_delta_distance"}){
   var matches=Regex.Matches(source,@"float "+name+@"\(([^)]*)\)\{");if(matches.Count!=1)throw new InvalidOperationException("Delta helper signature drifted");var match=matches[0];int open=match.Index+match.Length-1,end=open,depth=1;while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}if(depth!=0)throw new InvalidOperationException("Delta helper braces drifted");
   string body=source[(open+1)..end];const string epsilon="float delta=fmax(length(point)*1.0e-6f,detail*0.1f);";if(body.Split(epsilon,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Delta epsilon anchor drifted");
   const string axes="float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);";
   body=body.Replace(axes,"",StringComparison.Ordinal);
   const string worldAxes="float delta=fmax(worldRadius*1.0e-6f,worldDetail*(g[k+89]>0.0f?g[k+89]:0.1f));int tf=(int)g[k+95];float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);if(tf>0){dx=delta*(float3)(g[tf],g[tf+4],g[tf+8]);dy=delta*(float3)(g[tf+1],g[tf+5],g[tf+9]);dz=delta*(float3)(g[tf+2],g[tf+6],g[tf+10]);}";
   body=body.Replace(epsilon,worldAxes,StringComparison.Ordinal).Replace("point+(float3)(delta,delta,delta)","point+dx+dy+dz",StringComparison.Ordinal).Replace("point+(float3)(delta,-delta,-delta)","point+dx-dy-dz",StringComparison.Ordinal).Replace("point+(float3)(-delta,delta,-delta)","point-dx+dy-dz",StringComparison.Ordinal).Replace("point+(float3)(-delta,-delta,delta)","point-dx-dy+dz",StringComparison.Ordinal);
   const string finish="/derivative,0.0f,5.0f);";if(body.Split(finish,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Delta final scale anchor drifted");body=body.Replace(finish,"/derivative,0.0f,5.0f)/(tf>0?g[tf+12]:1.0f);",StringComparison.Ordinal);
   string replacement="float "+name+"("+match.Groups[1].Value+",float worldRadius,float worldDetail){"+body+"}";source=source[..match.Index]+replacement+source[(end+1)..];
   string call=name+"(point,r,detail,min(it+1,(int)f[3]),f,g,k)";
   if(source.Contains("MhSample mh_eval_graph(",StringComparison.Ordinal)&&!source.Contains(call,StringComparison.Ordinal))throw new InvalidOperationException("Delta caller world-coordinate contract drifted");
   source=source.Replace(call,name+"(point,r,detail,min(it+1,(int)f[3]),f,g,k,length(worldPoint),worldDetail)",StringComparison.Ordinal);
  }return source;
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool deltaPrecisionProgram;OpenClMandelbulb? deltaPrecisionEngine;
 static bool WantsDeltaPrecision(FieldGraph field,PolynomialDistanceMethod method=PolynomialDistanceMethod.OrbitJacobian)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>n.DeltaRelativeStep is double r&&(float)r!=.1f&&((int)method is 2 or 3||!NineHybridCode.IsNine(n.Program)||((NineHybridHeaderStep)n.Program.Steps[0]).Delta));
 OpenClMandelbulb GetDeltaPrecisionEngine()=>deltaPrecisionEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,false,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
