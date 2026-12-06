// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Collections.Generic;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class OrbitTrapLightingShaderSource {
 internal const string Helpers="""
// Pinned 2.34 orbit_trap_shape.cl. Cube intentionally retains upstream z.z term.
float mh_trap_shape(float4 z,__global const float*cam,int v){
 float3 q=z.xyz-vload3(0,cam+v+3);int shape=(int)cam[v+15];float size=cam[v+16];
 if(shape!=0)q=(float3)(dot(vload3(0,cam+v+6),q),dot(vload3(0,cam+v+9),q),dot(vload3(0,cam+v+12),q));
 float d=length(q);
 if(shape==1)d=length(q.yz);
 else if(shape==2)d=length((float2)(length(q.yz)-size,q.x));
 else if(shape==3){float dy=fmax(fabs(fabs(q.y)-size),fabs(q.z)-size),dz=fmax(fabs(fabs(q.z)-size),fabs(q.y)-size);d=length((float2)(fmin(dy,dz),q.x));}
 else if(shape==4)d=fmin(length((float2)(length(q.yz)-size,q.x)),fmin(length((float2)(length(q.xz)-size,q.y)),length((float2)(length(q.xy)-size,q.z))));
 else if(shape==5){float dy=fmax(fabs(fabs(q.y)-size),fabs(q.z)-size),dz=fmax(fabs(fabs(q.z)-size),fabs(q.y)-size),dx=fmax(fabs(fabs(q.y)-size),fabs(q.x)-size);d=fmin(length((float2)(fmin(dy,dz),fabs(fabs(q.x)-size))),length((float2)(dx,fabs(fabs(z.z)-size))));}
 return d/cam[v+17];
}
float mh_trap_total(float3 point,__constant float*c,int ts,__global const float*cam,int channel){
 int v=(int)cam[31];if(v==0||cam[v+2]==0)return 0;__constant float*g=c+mh_scene_start(c,ts);
 int k=-1,type=0;for(int n=0;n<mh_graph_count(g);n++){int a=1+n*MH_NODE_STRIDE;int t=(int)g[a];if(t==1||t==4||t==5){k=a;type=t;break;}}if(k<0)return 0;
 int tf=(int)g[k+95];if(tf>0){float4 hp=(float4)(point,1);point=(float3)(dot(vload4(0,g+tf),hp),dot(vload4(0,g+tf+4),hp),dot(vload4(0,g+tf+8),hp));}
 if(type==5)point=mh_repeat_seed(point,g,k);
 __constant float*f=g+k+6;float4 z=(float4)(point,f[14]),seedPoint=z,cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=vload4(0,(float[]){f[10],f[11],f[12],f[80]});
 float de=1,color=1,total=0;float4 seed=(float4)(0);float2 scale=(float2)(2,0);MhOrbitState state=mh_orbit_state();TRAP_OFFICIAL_SEED
 sExtendedAuxCl aux={0};aux.c=seedPoint;aux.const_c=seedPoint;aux.old_z=z;aux.pos_neg=1;aux.DE=1;aux.color=1;aux.dist=1000;aux.temp1000=1000;
 int lo=(int)cam[v+19],hi=(int)cam[v+20];if(channel==0&&cam[v+24]!=0)hi=lo;else if(channel==1){lo++;hi=max(lo,hi);if(cam[v+25]!=0)hi=lo;}else if(channel==2){lo+=2;hi=max(lo,hi);}
 for(int i=0;i<(int)f[3];i++){
  if(type==5)z=mh_orbit_step(z,g,k,i,&de,&color,cv,&seed,&scale,&state);
  else{aux.i=i;aux.r=length(z);if(type==1)z=MandelbulbIteration(z,(__constant sFractalCl*)f,&aux);else z=mh_official_step(z,(int)g[k+1],i,f,&aux.DE,&aux.color,seedPoint);if(f[5]!=0)z+=cv;}
  int enabled=1;if(type==5){int b=(int)g[k+1];if((int)g[b]==253){int slot=state.nineSelected;enabled=slot>=0&&slot<9&&g[b+(slot+1)*32+19]==0;}}
  if(!enabled)continue;
  float d=mh_trap_shape(cam[v+18]!=0?z-seedPoint:z,cam,v);if(i>=lo&&i<=hi)total+=1.0f/(d*d);
  // The official GPU publishes the total only on trap-distance bailout.
  if(d>f[4])return total;
 }return 0;
}
float3 mh_trap_color(__global const float*cam,int v,int channel){return vload3(0,cam+v+26+channel*3);}
float3 mh_trap_surface(float3 point,float3 normal,float threshold,__constant float*c,int ts,__global const float*cam){
 int v=(int)cam[31];if(v==0||cam[v+2]==0||cam[v+21]==0)return (float3)(0);
 int count=cam[v+25]!=0?3:cam[v+24]!=0?2:1;float3 sum=(float3)(0);float delta=threshold*c[22];
 for(int n=0;n<count;n++){float rr=mh_trap_total(point,c,ts,cam,n),r=1.0f/(rr+1e-20f);float3 q=(float3)(r-1.0f/(mh_trap_total(point+(float3)(delta,0,0),c,ts,cam,n)+1e-30f),r-1.0f/(mh_trap_total(point+(float3)(0,delta,0),c,ts,cam,n)+1e-30f),r-1.0f/(mh_trap_total(point+(float3)(0,0,delta),c,ts,cam,n)+1e-30f));if(dot(q,q)>0)sum+=fmax(dot(normal,normalize(q)),0.0f)*cam[v+21]/r*mh_trap_color(cam,v,n);}
 return sum;
}
""";
 internal static string Build(string source){
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(kernel<0)throw new InvalidOperationException("Trap shader kernel missing.");
  string h=Helpers.Replace("TRAP_OFFICIAL_SEED",source.Contains("float4 officialSeed",StringComparison.Ordinal)?"state.officialSeed=z;":"",StringComparison.Ordinal).Replace("cv*=vload4(0,(float[]){f[10],f[11],f[12],f[80]});","cv*=(float4)(f[10],f[11],f[12],f[80]);",StringComparison.Ordinal);
  int gi=source.IndexOf("void mh_gi_ray(",StringComparison.Ordinal);if(gi>=0)kernel=Math.Min(kernel,gi);source=source.Insert(kernel,h+"\n");
  const string anchor="colour=surface*((float3)(c[98],c[99],c[100])+ambientOcclusion)+directLight*shadow+luminosity;";
  if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Trap surface shader anchor missing.");
  return source.Replace(anchor,anchor+"colour+=surface*mh_trap_surface(point,normal,threshold,c,textureStart,cam);",StringComparison.Ordinal);
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool volumeLightingProgram,volumeFogGiProgram;
 OpenClMandelbulb? volumeLightingEngine,volumeFogGiEngine;
 OpenClMandelbulb GetVolumeLightingEngine(bool fogGi){
  ref var engine=ref (fogGi?ref volumeFogGiEngine:ref volumeLightingEngine);
  return engine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,true,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,true,true,iridescenceProgram,cameraDispersionProgram,stereoProgram,fogGi));
 }
 static bool WantsVolumeLighting(FogControls? fog,LightingControls? light,AuxiliaryLightingControls? aux,bool fogGi=false,bool interactive=false){
  bool traps=light?.OrbitTrapLights is{Enabled:true},volumes=light is{Enabled:true,Volumetric:true}||aux?.Lights.Any(x=>x.Enabled&&x.Volumetric)==true;
  // SIMPLE_GLOW never reads volumetricLightDEFactor. A saved inactive factor or
  // cloud light boost must not switch an otherwise simple glow into integration.
  bool medium=fog?.Basic.Enabled==true||fog?.Distance is{Enabled:true,Density:>0}||fog?.EffectiveIteration.Enabled==true||fog?.EffectiveClouds.EffectiveField.Enabled==true;
  bool visible=aux?.Lights.Any(x=>x.Enabled&&x.Type!=AuxiliaryLightType.Directional&&x.Visibility>0&&x.Intensity>0)==true;
  // Keep the existing inexpensive motion policy. Settled/Capture rays use the
  // native endpoint-to-camera pass for ordinary media and visible lamps too.
  bool previous=fogGi||traps||volumes||fog is{VolumetricStepFactor:not 1}&&(medium||visible);
  return previous||!interactive&&(medium||visible);
 }
 static void PackVolumeLighting(List<float> cam,FogControls fog,LightingControls light,AuxiliaryLightingControls aux,bool fogGi=false){
  cam[31]=cam.Count;var t=light.OrbitTrapLights??new();t.Validate();
  cam.AddRange(new[]{(float)fog.VolumetricStepFactor,(float)fog.CloudsLightsBoost,t.Enabled?1f:0f,(float)t.EffectiveCenter.X,(float)t.EffectiveCenter.Y,(float)t.EffectiveCenter.Z});
  // Official algebra.cpp: SetRotation(x,y,z) = Rz(x) * Rx(y) * Ry(z).
  var r=t.EffectiveRotationDegrees*(Math.PI/180);double cx=Math.Cos(r.X),sx=Math.Sin(r.X),cy=Math.Cos(r.Y),sy=Math.Sin(r.Y),cz=Math.Cos(r.Z),sz=Math.Sin(r.Z);
  cam.AddRange(new[]{(float)(cx*cz-sx*sy*sz),(float)(-sx*cy),(float)(cx*sz+sx*sy*cz),(float)(sx*cz+cx*sy*sz),(float)(cx*cy),(float)(sx*sz-cx*sy*cz),(float)(-cy*sz),(float)sy,(float)(cy*cz)});
  cam.AddRange(new[]{(float)t.Shape,(float)t.Size,(float)t.Thickness,t.RelativeCenter?1f:0f,t.MinimumIteration,t.MaximumIteration,(float)t.Intensity,(float)t.Visibility,(float)t.VisibilitySize,t.Color2Enabled?1f:0f,t.Color3Enabled?1f:0f});
  foreach(var c in new[]{t.EffectiveColor,t.EffectiveColor2,t.EffectiveColor3})cam.AddRange(new[]{(float)c.X,(float)c.Y,(float)c.Z});
  cam.Add(light.Enabled&&light.Volumetric?1:0);cam.Add((float)light.VolumetricVisibility);cam.Add(aux.Lights.Length);foreach(var a in aux.Lights){cam.Add(a.Enabled&&a.Volumetric?1:0);cam.Add((float)a.VolumetricVisibility);}cam.Add(fogGi?1f:0f);
 }
}
