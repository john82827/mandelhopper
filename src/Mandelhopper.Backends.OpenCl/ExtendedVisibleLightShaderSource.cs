// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class ExtendedVisibleLightShaderSource {
 // Official shader_volumetric + CalculateLightCone. Keep the old Point/Directional
 // shader assembly untouched; only Spot/Projection visibility selects this engine.
 internal const string Helper="""
float4 mh_visible_point_segment(float3 point,float3 view,float segment,__global const float*cam,__constant float*c,int ts,__global const uchar*auxiliaryTexture,__private int*randomSeed){
 float4 sum=(float4)(0);int offset=(int)cam[27],count=(int)c[ts+53];float3 endpoint=point+view*segment;
 for(int li=0;li<count;li++){int k=ts+54+li*35,type=(int)c[k+1];float visibility=cam[offset+li];if(c[k]==0||type<1||type>4||c[k+20]<=0||visibility<=0)continue;float size=sqrt(c[k+20])*c[k+24];if(size<=0)continue;
  float3 position=vload3(0,c+k+2),color=vload3(0,c+k+17),direction=normalize(vload3(0,c+k+8));float mini=0;
  if(type==4)position+=(vload3(0,c+k+5)-position)*(mh_random(10000,randomSeed)/10000.0f);
  for(int n=0;n<102&&mini<segment;n++){
   float3 delta=endpoint-view*mini-position;float distance=length(delta),surface=fmax(distance-size,0.0f);float step=fmax(clamp(.11f*surface,segment*.01f,segment-mini),1e-6f);
   float r=distance/size,bell=type==2?1.0f:1.0f/(1.0f+pown(r,((int)c[k+21]+1)*2));float3 textureColor=(float3)(1);
   if(type==2){
    float3 relative=endpoint-position;float cone=0.0f;
    if(dot(relative,direction)<=0.0f){float tip=c[k+24]*.5f,axis=length(cross(relative,direction)),lengthFromLight=length(relative),inner=lengthFromLight*c[k+22],outer=lengthFromLight*c[k+23];if(axis<tip+inner)cone=1.0f;else if(axis<tip+outer&&outer>inner)cone=(tip+outer-axis)/(outer-inner);float denominator=tip+inner;cone*=denominator>0.0f?tip*tip/(denominator*denominator):0.0f;}bell*=cone;
   }else if(type==3&&(int)c[k+27]>=0){
    float3 lightVector=distance>0.0f?-delta/distance:(float3)(0);float axiality=dot(lightVector,direction),horizontal=c[k+31],vertical=c[k+32];
    if(axiality<=0.0f||horizontal<=0.0f||vertical<=0.0f)bell=0.0f;
    else{float2 uv=(float2)(dot(vload3(0,c+k+11),lightVector)/horizontal/axiality+.5f,dot(vload3(0,c+k+14),lightVector)/vertical/axiality+.5f);if(c[k+30]==0.0f&&(uv.x<=0.0f||uv.x>=1.0f||uv.y<=0.0f||uv.y>=1.0f))bell=0.0f;else textureColor=mh_auxiliary_sample(auxiliaryTexture,(int)c[k+27],uv,(int)c[k+28],(int)c[k+29]);}
   }
   float density=step*bell*visibility/size;sum+=(float4)(density*color*textureColor,density);mini+=step;
  }
 }return sum;
}
""";
 internal static string Build(string source){
  source=VisiblePointLightShaderSource.Build(source);
  const string call="cam,c,textureStart);fogAccum+=fogTrans*visibleSample.xyz;";
  if(!source.Contains(VisiblePointLightShaderSource.Helper,StringComparison.Ordinal)||!source.Contains(call,StringComparison.Ordinal))throw new InvalidOperationException("Extended visible light anchors drifted");
  return source.Replace(VisiblePointLightShaderSource.Helper,Helper,StringComparison.Ordinal).Replace(call,"cam,c,textureStart,auxiliaryTexture,&randomSeed);fogAccum+=fogTrans*visibleSample.xyz;",StringComparison.Ordinal);
 }
}
public sealed partial class OpenClMandelbulb {
 readonly bool extendedVisibleProgram;
 OpenClMandelbulb? extendedVisibleEngine;
 static bool WantsExtendedVisible(AuxiliaryLightingControls? lights)=>lights?.Lights.Any(l=>l.Enabled&&(l.Type==AuxiliaryLightType.Spot||l.Type==AuxiliaryLightType.Projection||l.Type==AuxiliaryLightType.Beam)&&l.Visibility>0&&l.Intensity>0)==true;
 OpenClMandelbulb GetExtendedVisibleEngine()=>extendedVisibleEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,BoxProgramsOnly,Kleinian4DProgramsOnly,AboxProgramsOnly,AboxProgramLayout,transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,extendedOfficialExitPolicy,true,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,true,fieldLimitsProgram,coloredReflectionProgram,deltaPrecisionProgram,linearDeOffsetProgram,spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,volumeFogGiProgram));
}
