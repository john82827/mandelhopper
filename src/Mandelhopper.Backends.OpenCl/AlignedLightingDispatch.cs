// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 readonly bool alignedLightingProgram;OpenClMandelbulb? alignedLightingEngine;string? alignedLightingKey;int lightingWorkGroup;
 bool WantsAlignedLighting(int[] ids,PreviewQuality? quality,FogControls? fog,AmbientOcclusionControls? ao)=>!alignedLightingProgram&&ids.Length>0&&quality?.Interactive!=true&&Device.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase)&&(ao is{Enabled:true,Mode:AmbientOcclusionMode.MultipleRays}||fog?.EffectiveIteration.Enabled==true);
 OpenClMandelbulb GetAlignedLighting(int[] ids,bool exit,bool trans,bool gi,bool visible,bool hybrid,FieldGraph field){var program=StaticLightingProgram(field);string key=StaticLightingShape(program)+"/"+string.Join(',',ids)+"/"+exit+"/"+trans+"/"+gi+"/"+visible+"/"+hybrid;if(alignedLightingEngine is not null&&key!=alignedLightingKey){alignedLightingEngine.Dispose();alignedLightingEngine=null;}alignedLightingKey=key;return alignedLightingEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,trans,gi,true,program,0,ids,exit,visible,hybrid,true));}
 static string AlignedLightingSource(string source){const string signature="__kernel void render_fast(";int begin=source.IndexOf(signature,StringComparison.Ordinal);if(begin<0||source.IndexOf(signature,begin+1,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Aligned render kernel anchor drift.");int brace=source.IndexOf('{',begin);return source[..(brace+1)]+"\nif(get_global_id(0)>=(size_t)c[31])return;\n"+source[(brace+1)..];}
 void ConfigureLightingWorkGroup(){if(!alignedLightingProgram)return;var bytes=new byte[8];int code=Native.clGetKernelWorkGroupInfo(renderKernel,Device.Handle,0x11B0,8,bytes,out _);if(code==0&&BitConverter.ToUInt64(bytes)>=32)lightingWorkGroup=32;}
 nuint[]? LightingLocal(int count)=>lightingWorkGroup>0&&count%lightingWorkGroup==0?new nuint[]{(nuint)lightingWorkGroup}:null;
}
