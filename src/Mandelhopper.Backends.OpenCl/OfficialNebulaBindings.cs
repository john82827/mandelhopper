// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;using Mandelhopper.Orbit;using Mandelhopper.OfficialCore;
namespace Mandelhopper.Backends.OpenCl;
internal static class OfficialNebulaBindings{
 internal static OfficialKernelStep[] Steps(OrbitProgram p)=>p.Steps.OfType<OfficialKernelStep>().Where(s=>s.Window.Enabled).ToArray();
 internal static string Body(OrbitProgram p){var steps=Steps(p);foreach(var s in steps){s.ValidateBinding();if(s.CustomCode is not null&&CustomGpuFormula.Register(s.CustomCode).Id!=s.FormulaId)throw new InvalidOperationException("Custom Nebula source identity mismatch.");if(s.SourceHash!=OfficialGpuSources.FormulaHash(s.FormulaId)||s.CoreContract!=OfficialGpuSources.Contract)throw new InvalidOperationException("Nebula official source revision mismatch.");}return OpenClEmitter.BodyWithOfficialBinding(p,true,(s,index)=>{int n=Array.FindIndex(steps,x=>ReferenceEquals(x,s));if(n<0)throw new InvalidOperationException("Nebula parameter binding missing.");return $"z=mh_nebula_official_step(z,officialParameters,{n},i,&de,&color,state);";});}
 internal static string State(OrbitProgram p,string state){string support=OfficialGpuSources.Build(Steps(p).Select(s=>s.FormulaId));state=state.Replace("float boxScale,colorTrapMin,latticeDistance;","sExtendedAuxCl officialAux;int officialInitialized;float4 officialSeed;float boxScale,colorTrapMin,latticeDistance;",StringComparison.Ordinal);return support+"\n"+state+"\n"+Helper;}
 internal const string Helper="""
float4 mh_nebula_official_step(float4 z,__constant float*data,int index,int i,float*de,float*color,MhOrbitState*state){
 __constant MhOfficialFractalCl*f=(__constant MhOfficialFractalCl*)(data+index*1596);
 if(!state->officialInitialized){__constant MhOfficialFractalCl*initial=(__constant MhOfficialFractalCl*)data;sExtendedAuxCl a={0};a.c=state->officialSeed;a.const_c=state->officialSeed;a.old_z=state->officialSeed;a.pos_neg=1;a.DE=1;a.dist=1000;a.pseudoKleinianDE=1;a.actualScale=initial->mandelbox.scale;a.color=1;a.temp1000=1000;state->officialAux=a;state->officialInitialized=1;}
 state->officialAux.i=i;state->officialAux.r=length(z);state->officialAux.DE=*de;state->officialAux.color=*color;
 int id=MH_IDS;z=mhoc_dispatch(z,id,f,&state->officialAux);*de=state->officialAux.DE;*color=state->officialAux.color;state->pkRadius=state->officialAux.pseudoKleinianDE;state->dist=state->officialAux.dist;return z;
}
""";
 internal static string Finish(OrbitProgram p,string source){var steps=Steps(p);string ids="((int[]){"+string.Join(",",steps.Select(s=>s.FormulaId))+"})[index]";source=source.Replace("MH_IDS",ids,StringComparison.Ordinal).Replace("__private MhOrbitState*state)","__private MhOrbitState*state,__constant float*officialParameters)",StringComparison.Ordinal).Replace(",&storage);",",&storage,c+312);",StringComparison.Ordinal).Replace("storage=mh_orbit_state();","storage=mh_orbit_state();storage.officialSeed=seedPoint;",StringComparison.Ordinal);return source;}
 internal static float[] Config(FieldGraph field,float[] config){var steps=Steps(NebulaControls.Resolve(field).Program);if(steps.Length==0)return config;Array.Resize(ref config,checked(312+steps.Length*1596));for(int i=0;i<steps.Length;i++)Buffer.BlockCopy(steps[i].ParameterBlock,0,config,(312+i*1596)*4,6384);return config;}
}
