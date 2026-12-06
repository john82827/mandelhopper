// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Orbit;
namespace Mandelhopper.Backends.OpenCl;
// Official2.34 nebula.cl: pre-step history, escape classification, seed/iteration
// gradients, projection and density. Replay avoids per-workitem history arrays;
// CAS accumulation removes upstream's racing non-atomic image updates.
public static class NebulaShaderSource{
 public static string Build(OrbitProgram program){bool official=System.Linq.Enumerable.Any(program.Steps,s=>s is OfficialKernelStep);string body=official?OfficialNebulaBindings.Body(program):OpenClEmitter.Body(program);if(body.Contains("return ",StringComparison.Ordinal))throw new ArgumentException("Nebula cannot replay this early-return orbit operation.");string state=NineHybridCode.IsNine(program)?NineHybridCode.StateSource:CoreStepCode.StateSource;if(official)state=OfficialNebulaBindings.State(program,state);string result=state+"\n"+"""
float4 nebula_step(float4 z,float4 const_c,int i,__private float *D,__private float*C,__private float*A,__private float*AA,__private float4*seed,__private MhOrbitState*state){float de=*D,color=*C,actual_scale=*A,actual_scale_a=*AA;float4 aexion_seed=*seed;
"""+body+"\n*D=de;*C=color;*A=actual_scale;*AA=actual_scale_a;*seed=aexion_seed;return z;}\n"+"""
uint nb_hash(uint x){x^=x>>16;x*=0x7feb352du;x^=x>>15;x*=0x846ca68bu;return x^(x>>16);}
float nb_unit(uint x){return ((float)(nb_hash(x)>>8)+.5f)/16777216.0f;}
void nb_add(__global float* address,float value){volatile __global uint*p=(volatile __global uint*)address;uint before=atomic_cmpxchg(p,0u,0u);for(;;){uint after=as_uint(as_float(before)+value);uint actual=atomic_cmpxchg(p,before,after);if(actual==before)return;before=actual;}}
float3 nb_gradient(__constant float*c,int slot,float value,int mode){int base=47+slot*66;if(c[base]==0.0f)return (float3)(mode==0?0.0f:1.0f);int count=(int)c[base+1];float3 result=vload3(0,c+base+3);if(count==1||value<=c[base+2])return result;for(int i=1;i<count;i++){int at=base+2+i*4;float3 next=vload3(0,c+at+1);if(value<=c[at])return mix(result,next,clamp((value-c[at-4])/(c[at]-c[at-4]),0.0f,1.0f));result=next;}return result;}
__kernel void nebula(__global float*image,__global uint*counts,__constant float*c,__global uint*stats,__global const uint*range){uint workIndex=(uint)get_global_id(0);if(workIndex>=range[1])return;uint n=range[0]+workIndex,key=nb_hash(n+nb_hash(range[2]^0x9e3779b9u));float3 lo=vload3(0,c+8),hi=vload3(0,c+11);float3 p=lo+(hi-lo)*(float3)(nb_unit(key^0x12345678u),nb_unit(key^0x87654321u),nb_unit(key^0x2468abcdu));
 if(c[7]!=0.0f){float3 grid=vload3(0,c+14);int axis=(int)(nb_hash(key^0x79327521u)%3u);if(axis!=2)p.x=clamp(floor(p.x/grid.x)*grid.x,lo.x,hi.x);if(axis!=1)p.y=clamp(floor(p.y/grid.y)*grid.y,lo.y,hi.y);if(axis!=0)p.z=clamp(floor(p.z/grid.z)*grid.z,lo.z,hi.z);}
 float4 seedPoint=(float4)(p,c[17]),seedConstant=(c[18]!=0.0f?vload4(0,c+24):seedPoint)*vload4(0,c+20),z=seedPoint,stored=(float4)(0);float de=1,color=1,scale=2,scaleA=0;MhOrbitState storage=mh_orbit_state();int terminal=(int)c[3]-1;
 for(int i=0;i<(int)c[3];i++){z=nebula_step(z,seedConstant,i,&de,&color,&scale,&scaleA,&stored,&storage);if(!all(isfinite(z))){atomic_inc(stats);return;}if(length(z)>c[4]){terminal=i;break;}}
 int inner=terminal==(int)c[3]-1;if((inner&&c[5]==0.0f)||(!inner&&c[6]==0.0f))return;atomic_inc(stats+(inner?1:2));
 z=seedPoint;stored=(float4)(0);de=1;color=1;scale=2;scaleA=0;storage=mh_orbit_state();float3 eye=vload3(0,c+28),forward=vload3(0,c+31),up=vload3(0,c+34),right=vload3(0,c+37);int width=(int)c[0],height=(int)c[1],mode=(int)c[46];
 float3 normalized=(float3)(hi.x>lo.x?(p.x-lo.x)/(hi.x-lo.x):.5f,hi.y>lo.y?(p.y-lo.y)/(hi.y-lo.y):.5f,hi.z>lo.z?(p.z-lo.z)/(hi.z-lo.z):.5f);
 float3 gx=nb_gradient(c,0,normalized.x,mode),gy=nb_gradient(c,1,normalized.y,mode),gz=nb_gradient(c,2,normalized.z,mode);
 for(int i=0;i<terminal;i++){
  if(i>=(int)c[2]){float3 delta=z.xyz-eye;float depth=dot(delta,forward),sx=dot(delta,right),sy=dot(delta,up);if(depth>0.0f){if(c[45]!=0.0f){sx*=c[40]/depth;sy*=c[40]/depth;}float x=(sx-c[41])/(c[42]-c[41])*width,y=(c[44]-sy)/(c[44]-c[43])*height;
   if(isfinite(x)&&isfinite(y)&&x>=0&&x<width&&y>=0&&y<height){int pixel=(int)x+(int)y*width;float3 gi=nb_gradient(c,3,(float)(i-(int)c[2])/(c[3]-c[2]),mode),rgb;
    if(mode==0)rgb=gx+gy+gz+gi;else if(mode==1)rgb=gx*gy*gz*gi;else rgb=dot(gx,(float3)(.3333f))*dot(gy,(float3)(.3333f))*dot(gz,(float3)(.3333f))*dot(gi,(float3)(.3333f))*(gx+gy+gz+gi);
    nb_add(image+pixel*3,rgb.x);nb_add(image+pixel*3+1,rgb.y);nb_add(image+pixel*3+2,rgb.z);uint old=atomic_inc(counts+pixel);if(old>=16777216u)atomic_or(stats+5,1u);atomic_inc(stats+3);
   }else atomic_inc(stats+4);
  }else atomic_inc(stats+4);}
  z=nebula_step(z,seedConstant,i,&de,&color,&scale,&scaleA,&stored,&storage);
 }
}
""";return official?OfficialNebulaBindings.Finish(program,result):result;}
}
