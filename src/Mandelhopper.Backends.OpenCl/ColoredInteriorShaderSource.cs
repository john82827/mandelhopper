// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class ColoredInteriorShaderSource{
 internal const string Signature="float mh_medium_color(float3 endpoint,float3 view,float depth,float delta,int maximum,float3 mediumNormal,__global const uchar*opticalAtlas,MH_C_STORAGE*c,__global const float*cam,int ts,int primitiveSurface,float3 reflectionTint,__private int*seed,__private int*limited,__private float3*emission)";
 internal const string Body="""
{
 MH_C_STORAGE*g=c+mh_scene_start(c,ts);int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE,gs=ts+54+(int)c[ts+53]*35;float baseTransparency=g[root+43];float3 interior=vload3(0,g+root+44);*emission=(float3)(0);if(depth<=0)return 1;
 float startStep=fmin(fmax(depth/10.0f,delta),delta*100.0f),step=startStep,scan=0,remaining=1;int count;
 for(count=0;count<maximum;count++){
  if(scan>=depth)break;float3 point=endpoint-view*scan;
  float3 color=interior*(g[root+48]!=0?MH_SURFACE:(float3)(1));
  float opacityGradient=g[root+48]!=0&&c[gs+262]!=0.0f?MH_DIFFUSE.x:1.0f,transparency=baseTransparency*opacityGradient;
  int opticalRoot=mh_optical_root(c,ts);
  if(opticalRoot>=0&&c[opticalRoot+90]!=0){
   float amount=c[opticalRoot+92];color*=mh_optical_image(point,mediumNormal,c,ts,7,opticalAtlas)*amount+(1.0f-amount);
  }
  if(opticalRoot>=0&&c[opticalRoot+91]!=0){
   float mask=(1.0f-mh_optical_image(point,mediumNormal,c,ts,8,opticalAtlas).x)*c[opticalRoot+93]+1e-6f;
   transparency=transparency*(1.0f-mask)+mask;
  }
  float opacity=fmin((-1.0f+1.0f/transparency)*step,1.0f);*emission=opacity*color+(1.0f-opacity)*(*emission);remaining*=1.0f-opacity;
  step=fmax((transparency*delta-startStep)*(scan/depth)+startStep,fmax(depth/1000.0f,1e-6f));if(cam[29]>0)step*=1.0f-mh_random(1000,seed)/4000.0f;scan+=step;
 }
 if(scan<depth)*limited=1;return remaining;
}
""";
 internal static string Helper(bool tint){string Call(string target,string fallback)=>"mh_gradient_point(point,c,cam,primitiveSurface,"+(tint?"reflectionTint,":"")+target+",ts,"+fallback+")";return Signature+Body.Replace("MH_SURFACE",Call("gs","vload3(0,c+77)"),StringComparison.Ordinal).Replace("MH_DIFFUSE",Call("gs+262","(float3)(1)"),StringComparison.Ordinal);}
}
