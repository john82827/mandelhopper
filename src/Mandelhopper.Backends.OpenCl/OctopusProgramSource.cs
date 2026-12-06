// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // Keep the official six displaced orbits and existing interactive four-orbit
 // estimator. Only replace each fixed-order native sequence's interpreter call.
 private static string OctopusDistanceSource(string source){
  int start=source.IndexOf("float mh_newton_delta_distance(",StringComparison.Ordinal);
  int end=source.IndexOf("__attribute__((noinline)) MhSample mh_eval_kleinian4d(",start,StringComparison.Ordinal);
  string delta=source[start..end].Replace("mh_newton_delta_distance","mh_octopus_delta_distance",StringComparison.Ordinal)
   .Replace("mh_newton_fast_delta_distance","mh_octopus_fast_delta_distance",StringComparison.Ordinal)
   .Replace("mh_orbit_radius_fixed","mh_octopus_radius_fixed",StringComparison.Ordinal);
  const string helpers="""
  __attribute__((always_inline)) float mh_octopus_radius_fixed(float3 point,__constant float*f,__constant float*g,int k,int steps){
   float4 z=(float4)(point,f[14]),cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
   float de=1,color=1;MhOrbitState state=mh_orbit_state();
   for(int i=0;i<steps;i++)z=mh_abox_continuation_step_15(z,g,k,i,&de,&color,cv,&state);
   return length(z);
  }
  DELTA_HELPERS
  __attribute__((always_inline)) MhSample mh_octopus_sample(float3 point,__constant float*g,float detail,int method){
   const int k=1;__constant float*f=g+7;float4 z=(float4)(point,f[14]),cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
   float de=1,color=1;int it,maxiter=1;MhOrbitState state=mh_orbit_state();
   for(it=0;it<(int)f[3];it++){z=mh_abox_continuation_step_15(z,g,k,it,&de,&color,cv,&state);if(length(z)>f[4]){maxiter=0;break;}}
   float r=length(z),d=de>0&&r>1?.5f*r*log(r)/de:0;
   if((method==2||method==3)&&g[(int)g[k+1]+1]!=0)d=method==2?mh_octopus_delta_distance(point,r,detail,min(it+1,(int)f[3]),f,g,k):mh_octopus_fast_delta_distance(point,r,detail,min(it+1,(int)f[3]),f,g,k);
   return (MhSample){z,de,r,fmax(d,0.0f),it+1,maxiter,maxiter!=0?-detail:d};
  }
  """;
  int at=source.IndexOf("__attribute__((noinline)) MhSample mh_eval_graph(",StringComparison.Ordinal);
  return source.Insert(at,helpers.Replace("DELTA_HELPERS",delta,StringComparison.Ordinal)+"\n");
 }
}
