// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class OfficialStereoShaderSource{
 internal const string Helper="""
void mh_stereo_eye(__private float3*start,__private float3*view,float3 f,float3 right,float3 up,float sy,float fov,int projection,__global const float*cam,int st){
 float sign=cam[st]==0.0f?1.0f:-1.0f;float swap=cam[st+3]!=0.0f?-1.0f:1.0f;float distance=cam[st+1]*swap;float3 side=normalize(cross(*view,up));
 if(projection==4){*start+=.5f*sign*distance*(right+side);return;}
 float intensity=projection==3?1.0f-pow(sy/fov*2.0f,10.0f):1.0f;*start+=side*(distance*intensity*sign);
 float correction=cam[st+2]*swap*intensity;float3 q=(float3)(dot(*view,right),dot(*view,f),dot(*view,up));
 if(projection<=1){float rxz2=q.x*q.x+q.z*q.z;float dx=rxz2<1.0f?correction/10.0f*sqrt(1.0f-rxz2):0.0f;q.x-=sign*dx;}
 else{float angle=sign*correction/10.0f/M_PI_F;float c=cos(angle),s=sin(angle);q=(float3)(q.x*c-q.y*s,q.x*s+q.y*c,q.z);}
 *view=normalize(right*q.x+f*q.y+up*q.z);
}
""";
 internal static string Build(string source,bool optics){int at=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Stereo main kernel missing");string prefix=source[..at],kernel=source[at..];string anchor=optics?"float3 primaryStart=start,primaryView=view;":"    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.";int p=kernel.IndexOf(anchor,StringComparison.Ordinal);if(p<0||kernel.IndexOf(anchor,p+anchor.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Stereo primary ray anchor drift");kernel=kernel.Insert(p,"int stereo=(int)cam[33];if(stereo>0)mh_stereo_eye(&start,&view,f,right,up,sy,cam[16]-cam[15],(int)cam[17],cam,stereo);\n");return Helper+"\n"+prefix+kernel;}
}
public sealed partial class OpenClMandelbulb{
 readonly bool stereoProgram;OpenClMandelbulb? stereoEngine;
 OpenClMandelbulb GetStereoEngine()=>stereoEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmissionProgram,giProgram,true,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,true,linearDeOffsetProgram,true,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,true,volumeFogGiProgram));
}
