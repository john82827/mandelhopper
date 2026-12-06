// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class ProjectionLensShaderSource{
 internal static string Build(string source){
  const string kernel="__kernel void render_fast(";int at=source.IndexOf(kernel,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Lens render anchor missing.");
  source=source.Insert(at,"float3 mh_native_lens(float2 v,float fov,int mode){if(mode==3){v*=0.5f;return normalize((float3)(sin(fov*v.x)*cos(fov*v.y),cos(fov*v.x)*cos(fov*v.y),sin(fov*v.y)));}float r=length(v);if(r==0.0f)return (float3)(0,1,0);return normalize((float3)(v.x/r*sin(r*fov),cos(r*fov),v.y/r*sin(r*fov)));}\n");
  const string ray="if(cam[17]!=0) { view=normalize(f*cam[12]+right*sx+up*sy); scan=1e-10f; }";if(!source.Contains(ray,StringComparison.Ordinal))throw new InvalidOperationException("Lens primary ray anchor drifted.");
  source=source.Replace(ray,"int lensCut=0;if(cam[17]>1.0f){float fov=cam[16]-cam[15];float2 uv=(float2)(sx,sy)/fov;float3 lensVector=mh_native_lens(uv,fov,(int)cam[17]);view=normalize(right*lensVector.x+f*lensVector.y+up*lensVector.z);lensCut=(int)cam[17]==4&&length((float2)(sx,sy))>M_PI_F*0.5f;scan=1e-10f;}else "+ray,StringComparison.Ordinal);
  const string march="marchSteps=count+1;";if(source.Split(march,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Lens primary march anchor drifted.");source=source.Replace(march,"if(lensCut)break;"+march,StringComparison.Ordinal);
  const string threshold="if(cam[18]!=0.0f)threshold=cam[19];";if(!source.Contains(threshold,StringComparison.Ordinal))throw new InvalidOperationException("Lens threshold anchor drifted.");source=source.Replace(threshold,threshold+"if((int)cam[17]==3)threshold*=0.5f;",StringComparison.Ordinal);
  const string output="int k=localIndex*11;";if(!source.Contains(output,StringComparison.Ordinal))throw new InvalidOperationException("Lens output anchor drifted.");return source.Replace(output,"if(lensCut){colour=(float3)(0);alpha=0.0f;depth=-1.0f;point=(float3)(0);aoBase=(float3)(0);}"+output,StringComparison.Ordinal);
 }
}
