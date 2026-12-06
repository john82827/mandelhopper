// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Backends.OpenCl;
// Shared packed-light geometry for official volume emission and interior SSS.
// Point-light photometry differs between the two official shader contexts.
internal static class SceneLightSamplingShaderSource{
 internal const string Helper="""
typedef struct {float3 direction,radiance;float distance,intensity,range,cone,sourceIntensity;int enabled,type,castShadow,penetrating;} MhSceneLight;
__attribute__((noinline)) MhSceneLight mh_scene_light_sample(int index,float3 point,MH_C_STORAGE*c,int ts,__global const uchar*auxiliaryTexture,__private int*seed,int volumeMode,float directionalLimit){
 MhSceneLight sample={0};int main=index<0,k=ts+54+index*35;sample.enabled=main?(int)c[90]:(int)c[k];if(!sample.enabled)return sample;sample.type=main?0:(int)c[k+1];sample.intensity=main?c[97]:c[k+20];sample.sourceIntensity=sample.intensity;sample.direction=normalize(main?vload3(0,c+91):vload3(0,c+k+8));sample.radiance=main?vload3(0,c+94):vload3(0,c+k+17);sample.castShadow=main?(int)c[121]:(int)c[k+25];sample.penetrating=main?(int)c[122]:(int)c[k+33];sample.cone=main?tan(c[123]*M_PI_F/180.0f):tan(c[k+26]);sample.distance=c[19];float3 textureColor=(float3)(1);
 if(sample.type!=0){float3 position=vload3(0,c+k+2);if(sample.type==4)position=mix(position,vload3(0,c+k+5),mh_random(10000,seed)/10000.0f);float3 relative=point-position,delta=-relative;sample.distance=length(delta);if(sample.distance<=0){sample.enabled=0;sample.radiance=(float3)(0);return sample;}float3 axis=sample.direction;sample.direction=delta/sample.distance;
  if(sample.type==2){float tip=c[k+24]*.5f,radial=length(cross(relative,axis)),inner=sample.distance*c[k+22],outer=sample.distance*c[k+23],weight=0;if(dot(relative,axis)<=0){if(radial<tip+inner)weight=1;else if(radial<tip+outer&&outer>inner)weight=(tip+outer-radial)/(outer-inner);}float denominator=tip+inner;sample.intensity*=10.0f*weight*(denominator>0?tip*tip/(denominator*denominator):0);}
  else sample.intensity*=(volumeMode?4.0f:100.0f/6.0f)/pow(sample.distance,c[k+21]+1.0f);
  if(sample.type==3){float axiality=dot(sample.direction,axis),horizontal=c[k+31],vertical=c[k+32];if(axiality<=0||horizontal<=0||vertical<=0)sample.intensity=0;else{float2 uv=(float2)(dot(vload3(0,c+k+11),sample.direction)/horizontal/axiality+.5f,dot(vload3(0,c+k+14),sample.direction)/vertical/axiality+.5f);if(c[k+30]==0&&(uv.x<=0||uv.x>=1||uv.y<=0||uv.y>=1))sample.intensity=0;else textureColor=mh_auxiliary_sample(auxiliaryTexture,(int)c[k+27],uv,(int)c[k+28],(int)c[k+29]);}}
 }else if(sample.penetrating)sample.distance=directionalLimit;
 sample.range=sample.type==0?sample.cone:sqrt(sample.sourceIntensity)*c[k+24]/sample.distance;sample.radiance*=textureColor*sample.intensity;return sample;
}
""";
}
