// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class PrimarySamplingShaderSource{
 internal const string Helper="""
void mh_mc_dof(__private float3*start,__private float3*view,float3 right,float3 up,float radius,float focus,int perspective,__private int*seed){
 float r=.0015f*radius*focus*sqrt(mh_random(65536,seed)/65536.0f),angle=mh_random(65536,seed);
 float3 offset;if(perspective)offset=right*(r*sin(angle))+up*(r*cos(angle));else{float3 side=normalize(cross(*view,up)),top=normalize(cross(side,*view));offset=side*(r*sin(angle))+top*(r*cos(angle));}
 *view-=offset/focus;*start+=offset;
}
""";
 internal static string Build(string source){
  const string kernel="__kernel void render_fast(";int at=source.IndexOf(kernel,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Primary sampling render anchor missing.");source=source.Insert(at,Helper+"\n");
  const string start="float3 start=eye, view;";if(!source.Contains(start,StringComparison.Ordinal))throw new InvalidOperationException("Primary sampling camera anchor drifted.");
  source=source.Replace(start,"int mc=(int)cam[29];if(mc>0){randomSeed=(int)(x+y*width)+(int)cam[mc]*747796405+(int)cam[mc+1]*1103515245;for(int ri=0;ri<10;ri++)mh_random_int(&randomSeed);sx+=(mh_random(1000,&randomSeed)/1000.0f-1.0f)*(cam[14]-cam[13])/width;sy+=(mh_random(1000,&randomSeed)/1000.0f)*(cam[16]-cam[15])/height;}\n    "+start,StringComparison.Ordinal);
  const string beforeMarch="    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.";int pos=source.IndexOf(beforeMarch,StringComparison.Ordinal);if(pos<0)throw new InvalidOperationException("Primary sampling aperture anchor missing.");source=source.Insert(pos,"    if(mc>0&&cam[mc+2]!=0.0f)mh_mc_dof(&start,&view,right,up,cam[mc+3],cam[mc+4],(int)cam[17]==1,&randomSeed);\n");
  const string step="if(cam[36]!=0.0f||c[cloudStart]!=0.0f)step*=1.0f-mh_random(1000,&randomSeed)/10000.0f;";if(!source.Contains(step,StringComparison.Ordinal))throw new InvalidOperationException("Primary MC march jitter anchor drifted.");return MonteCarloAmbientOcclusionSource.Build(source.Replace(step,"if(mc>0)step*=1.0f-mh_random(1000,&randomSeed)/5000.0f;else "+step,StringComparison.Ordinal));
 }
 internal static string Finish(string source){const string tone="colour=fmax((colour*c[textureStart+40]";int at=source.IndexOf(tone,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Primary sampling linear-radiance anchor missing.");int a=source.LastIndexOf('\n',at)+1,b=source.IndexOf('\n',at);if(b<0)throw new InvalidOperationException("Primary sampling tone line incomplete.");return source[..a]+"    if(mc==0){"+source[a..b].Trim()+"}\n"+source[b..];}
}
