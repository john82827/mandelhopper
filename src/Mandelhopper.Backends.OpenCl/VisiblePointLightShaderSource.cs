// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class VisiblePointLightShaderSource {
 internal const string Helper="""
float4 mh_visible_point_segment(float3 point,float3 view,float segment,__global const float*cam,__constant float*c,int ts){
 float4 sum=(float4)(0);int offset=(int)cam[27],count=(int)c[ts+53];
 for(int li=0;li<count;li++){int k=ts+54+li*35;float visibility=cam[offset+li];if(c[k]==0||c[k+1]!=1||c[k+20]<=0||visibility<=0)continue;float size=sqrt(c[k+20])*c[k+24];if(size<=0)continue;
  float3 position=vload3(0,c+k+2),color=vload3(0,c+k+17);float mini=0;
  for(int n=0;n<102&&mini<segment;n++){float distance=length(point+view*(segment-mini)-position),surface=fmax(distance-size,0.0f);float step=clamp(.11f*surface,segment*.01f,segment-mini);step=fmax(step,1e-6f);float r=distance/size;float bell=1.0f/(1.0f+pown(r,((int)c[k+21]+1)*2));float density=step*bell*visibility/size;sum+=(float4)(density*color,density);mini+=step;}
 }
 return sum;
}
""";
 internal const string DirectionalHelper="""
float3 mh_visible_directional_sky(float3 view,__global const float*cam,__constant float*c,int ts){
 float3 result=(float3)(0);int offset=(int)cam[27],count=(int)c[ts+53];
 for(int li=0;li<count;li++){int k=ts+54+li*35;float visibility=cam[offset+li];if(c[k]==0||c[k+1]!=0||visibility<=0||c[k+20]<=0||c[k+24]<=0)continue;
  float3 direction=normalize(vload3(0,c+k+8));float angle=-(dot(normalize(view),direction)-1.0f)*360.0f/c[k+24];float contour=cam[offset+count+li];float intensity=1.0f/(1.0f+pow(angle,6.0f*contour))*visibility*c[k+20];result+=intensity*vload3(0,c+k+17);
 }return result;
}
""";
 internal static string Build(string source){int kernel=source.IndexOf("__kernel void render_fast",StringComparison.Ordinal);if(kernel<0)throw new InvalidOperationException("Visible light kernel anchor missing");source=source.Insert(kernel,Helper+"\n"+DirectionalHelper+"\n");source=source.Replace("float alpha=c[113]; float depth=-1;","colour+=mh_visible_directional_sky(view,cam,c,textureStart);float alpha=c[113]; float depth=-1;",StringComparison.Ordinal);source=source.Replace("float fogTrans=1.0f;","float fogTrans=1.0f;float visibleOpacity=0.0f;",StringComparison.Ordinal).Replace("||c[cloudStart]!=0.0f)","||c[cloudStart]!=0.0f||cam[27]>0)",StringComparison.Ordinal).Replace("alpha=1.0f-(fogTrans*(1.0f-alpha));","alpha=clamp(1.0f-(fogTrans*(1.0f-alpha))+visibleOpacity,0.0f,1.0f);",StringComparison.Ordinal);const string anchor="float basicOpacity=0.0f,distanceOpacity=0.0f,iterationOpacity=0.0f;";int at=source.IndexOf(anchor,StringComparison.Ordinal);if(at<0||source.IndexOf(anchor,at+anchor.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Visible-light volume anchor drift");return source[..at]+"float4 visibleSample=mh_visible_point_segment(point,view,fmin(step,fmax(c[19]-scan,0.0f)),cam,c,textureStart);fogAccum+=fogTrans*visibleSample.xyz;visibleOpacity+=fogTrans*visibleSample.w;\n        "+source[at..];}
}
public sealed partial class OpenClMandelbulb {
 static bool WantsVisibleAuxiliary(AuxiliaryLightingControls? lights)=>lights?.Lights.Any(l=>l.Enabled&&(l.Type==AuxiliaryLightType.Point||l.Type==AuxiliaryLightType.Directional||l.Type==AuxiliaryLightType.Spot||l.Type==AuxiliaryLightType.Projection||l.Type==AuxiliaryLightType.Beam)&&l.Visibility>0&&l.Intensity>0)==true;
 readonly bool visibleLightProgram;OpenClMandelbulb? visibleEngine;string? visibleEngineKey;
 OpenClMandelbulb GetVisibleEngine(int[] ids,bool exit,bool transmission,bool gi,bool nine){string key=string.Join(',',ids)+"/"+exit+"/"+transmission+"/"+gi+"/"+nine;if(visibleEngine is not null&&visibleEngineKey!=key){visibleEngine.Dispose();visibleEngine=null;}visibleEngineKey=key;return visibleEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmission,gi,nine,null,0,ids.Length>0?ids:null,exit,true,hybridColorProgram));}
}
