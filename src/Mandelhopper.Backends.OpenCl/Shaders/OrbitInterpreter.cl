// SPDX-License-Identifier: GPL-3.0-or-later
// Typed GH program instructions. Parameters are buffers; slider edits never require rebuilding the kernel.
// Scator: keep upstream arithmetic order across separately editable GH steps.
// Contracting the final multiply/add changes chaotic long orbits; scope this
// precision rule to Scator only, leaving other formula kernels unchanged.
#pragma OPENCL FP_CONTRACT OFF
float4 mh_scator_map(float4 z,int imaginary,float4 multiplier){float4 zz=z*z,q=z;if(imaginary){q.x=zz.x-zz.y-zz.z;q.y=z.x*z.y;q.z=z.x*z.z;q*=multiplier;q.x+=zz.y*zz.z/zz.x;q.y*=1.0f-zz.z/zz.x;q.z*=1.0f-zz.y/zz.x;}else{q.x=zz.x+zz.y+zz.z;q.y=z.x*z.y;q.z=z.x*z.z;q*=multiplier;q.x+=zz.y*zz.z/zz.x;q.y*=1.0f+zz.z/zz.x;q.z*=1.0f+zz.y/zz.x;}return q;}
float mh_scator_derivative(float r,float de,float scale,float offset,int standard){return standard?r*de*2.0f*scale+offset:2.0f*r*de*scale+offset;}
#pragma OPENCL FP_CONTRACT ON
typedef struct {float dist,pkRadius,josHeight,josTweak,josMinDE,josSpheres,metric,entryRadius,logDistance,treeHeight,treeZ;float customDistance,scatorCSet,metricMode,phase;int hybridSlot,hybridCounter,hybridSelected;float boxScale,colorTrapMin,latticeDistance;int stableFoldColor;float3 foldEvents;float4 donutSeed,events,snapshots[3],scatorC,entryZ,squareWeights,productWeights;} MhOrbitState;
MhOrbitState mh_orbit_state(){MhOrbitState s={.dist=1000.0f,.colorTrapMin=1000.0f,.pkRadius=1,.josHeight=2,.josTweak=.05f,.josMinDE=1,.josSpheres=1,.phase=1,.squareWeights=(float4)(1),.productWeights=(float4)(2,2,2,1)};return s;}
__attribute__((noinline)) float4 mh_next_atomic_step(float4 z,__constant float*p,int i,float*de,float*color,float4 cv,MhOrbitState*state,int op){
  if(op==189){float r=length(z);z.xyz=asin(z.xyz/r)*p[5];r=pow(r,p[4]);z*=p[4];z.xyz=sin(z.xyz);z=z*r/length(z);}
  if(op==190){float4 q=state->snapshots[(int)p[4]];if(length(q)<length(z))z=q;}
  if(op==191){state->entryRadius=length(z);if(i==0){float4 q=z;z=(float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z);z=fabs(z)+(float4)(p[4])+vload4(0,p+5);if(p[13]!=0)z=fabs(z);state->donutSeed=z*vload4(0,p+9);float r=length(z);if(p[14]!=0)*de*=r/state->entryRadius*p[15];else z=(float4)(0);state->entryRadius=r;}}
  if(op==192){float4 q=z;float t=2.0f*q.w*q.z;z.x=q.x*q.x-q.y*q.y;z.y=t-z.x;z.x+=t;t=2.0f*q.x*q.y;z.z=q.z*q.z-q.w*q.w;z.w=t-z.z;z.z+=t;}
  if(op==193){float4 q=z;float4 zz=z*z;float r=p[4]!=0?sqrt(zz.x+zz.y+zz.z):length(q);*de=r*(*de)*2.0f+1.0f;float t=zz.y+zz.z;z=zz;z.x-=t;if(t>0){q.x=2.0f*q.x/sqrt(t);z.z=q.x*(zz.y-zz.z);z.y=2.0f*q.x*q.y*q.z;}else{z.z=zz.y-zz.z;z.y=2.0f*q.y*q.z;}if(p[4]!=0)z.w=q.w;}
  if(op==194){float4 q=z;float a=0.816496580927726f,b=0.577350269189626f,c=0.707106781186548f;if(p[4]==0){float t=q.x*a-q.z*b;z=(float4)((t-q.y)*c,(t+q.y)*c,q.x*b+q.z*a,q.w);}else{float t=(q.y+q.x)*c;z=(float4)(q.z*b+t*a,(q.y-q.x)*c,q.z*a-t*b,q.w);}}
  if(op==195){float r=length(z);z=fabs(z)*vload4(0,p+4);float m=length(z)/r;*de=*de*m+p[8];}
  if(op==196){float m=z.x*z.x+z.y*z.y;*de=*de*2.0f*sqrt(m+z.z*z.z)+1.0f;if(m==0){z.y=-z.z*z.z;z.z=0;}else{float t=m-z.z*z.z;z.z=2.0f*sqrt(m)*z.z;m=t/m;t=2.0f*z.x*z.y*m;z.y=(z.y*z.y-z.x*z.x)*m;z.x=-t;}}
  if(op==197){z.xyz-=vload4(0,p+4).xyz*sign(cv.xyz);}
  if(op==188){
#pragma OPENCL FP_CONTRACT OFF
if(i==0)state->boxScale=p[6];state->boxScale=p[4]+p[5]*(fabs(state->boxScale)-1.0f);
  }else
  if(op==180){
#pragma OPENCL FP_CONTRACT OFF
if(i==0){float4 q=z;z=(float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z);z=fabs(fabs(z)-vload4(0,p+4));state->donutSeed=z;}
  }else
  if(op==181){
#pragma OPENCL FP_CONTRACT OFF
state->snapshots[0]=z;float4 lim=vload4(0,p+4),times=vload4(0,p+8),starts=vload4(0,p+12),fac=vload4(0,p+16);int mask=p[21]!=0?(int)p[20]:15;for(int a=0;a<4;a++)if(mask&(1<<a)){if(p[21]!=0&&i>starts[a])lim[a]*=(1.0f-1.0f/(1.0f+(i-starts[a])/times[a]))*fac[a];z[a]=fabs(z[a]+lim[a])-fabs(z[a]-lim[a])-z[a];}state->snapshots[1]=z;
  }else
  if(op==182){
#pragma OPENCL FP_CONTRACT OFF
float lo=p[4],hi=p[5];if(p[6]!=0&&i>(int)p[10])lo*=(1.0f-1.0f/(1.0f+(i-p[10])/p[8]))*p[12];if(p[7]!=0&&i>(int)p[11])hi*=(1.0f-1.0f/(1.0f+(i-p[11])/p[9]))*p[13];float rr=dot(z,z);state->metric=rr;float4 off=vload4(0,p+14);z+=off;if(rr<lo){float m=hi/lo;z*=m;*de*=m;}else if(rr<hi){float m=hi/rr;z*=m;*de*=m;}z-=off;
  }else
  if(op==183){
#pragma OPENCL FP_CONTRACT OFF
float r=state->entryRadius;float4 v=z;int order=(int)p[8];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;float th=p[7]+1e-30f+(p[9]!=0?asin(v.x/r):acos(v.x/r)),ph=p[6]+(p[10]!=0?atan2(v.y,v.z):atan(v.y/v.z));th*=p[4]*p[5];state->events.x=th;state->events.y=ph;float s=p[11]!=0?cos(th):sin(th);z=r*(p[11]!=0?(float4)(s*sin(ph),cos(ph)*s,sin(th),0):(float4)(s*cos(ph),sin(ph)*s,cos(th),0));
  }else
  if(op==184){
#pragma OPENCL FP_CONTRACT OFF
float r=state->entryRadius;float4 v=z;int order=(int)p[7];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;if(v.x*v.x+v.y*v.y==0){v.y=v.z*v.z;v.z=0;}float th=p[8]!=0?state->events.x+asin(v.x/r)+p[6]:acos(v.x/r)+p[6],ph=state->events.y+(p[9]!=0?atan2(v.y,v.z):atan(v.y/v.z));ph*=p[4]*p[5]*.5f;float s=p[10]!=0?cos(th):sin(th);z=pow(r,p[4])*(p[10]!=0?(float4)(s*sin(ph),cos(ph)*s,sin(th),0):(float4)(s*cos(ph),sin(ph)*s,cos(th),0));
  }else
  if(op==185){
#pragma OPENCL FP_CONTRACT OFF
float rr=dot(z,z);if(p[6]!=0&&i>=(int)p[8]&&i<(int)p[9])rr-=z.z*z.z*p[7];float m=state->boxScale;if(rr<p[4])m=m/p[4];else if(rr<1.0f)m=m/rr;state->metric=rr;state->events.w=m;z*=m;*de=*de*fabs(m)+p[5];
  }else
  if(op==186){
#pragma OPENCL FP_CONTRACT OFF
float4 delta=fabs(state->snapshots[1]-state->snapshots[0]),lim=vload4(0,p+4),weights=vload4(0,p+8);float add=0;for(int a=0;a<2;a++)if(delta[a]>0)add+=weights[a]*(delta[a]/lim[a]-1.0f);add+=weights.z*fabs(z.z);add+=weights.w*state->events.w;*color+=add;
  }else
  if(op==187){
#pragma OPENCL FP_CONTRACT OFF
float r=length(z),rn=p[13]/r;float4 temp=z*rn;*de*=fabs(rn);for(int a=0;a<4;a++)temp[a]=((int)p[16]&(1<<a))?acos(temp[a]):asin(temp[a]);temp=vload4(0,p+5)*3.141592653589793f+p[4]*vload4(0,p+9)*temp;for(int a=0;a<4;a++)z[a]=((int)p[17]&(1<<a))?cos(temp[a]):sin(temp[a]);if(p[15]!=0){rn=1.0f/length(z);z*=rn;*de*=rn;}z*=pow(r,p[4]-p[14]);
  }
return z;
}
#pragma OPENCL FP_CONTRACT ON
// Shared atomic box operations: same arithmetic for generic and accelerated programs.
float4 mh_box_atomic_step(float4 z,__constant float *p,int i,float *de,float *color,float4 cv,MhOrbitState *state,int op){
  if(op==79){
#pragma OPENCL FP_CONTRACT OFF
if(p[7]==0){if(i==0)state->boxScale=p[4];state->boxScale=p[4]+p[5]*(fabs(state->boxScale)-1.0f);}else state->boxScale-=p[5]*(fabs(state->boxScale)-p[6]);
}
  else if(op==80){
#pragma OPENCL FP_CONTRACT OFF
float m=state->boxScale+p[4];z*=m;*de=*de*fabs(m)+1.0f;
}
  else if(op==81){
#pragma OPENCL FP_CONTRACT OFF
state->snapshots[0]=z;float4 limit=vload4(0,p+4);state->foldEvents=(float3)(0);for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))state->foldEvents[a]=fabs(z[a])>limit[a]?1.0f:0.0f;for(int a=0;a<4;a++)if(((int)p[8])&(1<<a))z[a]=fabs(z[a]+limit[a])-fabs(z[a]-limit[a])-z[a];state->snapshots[1]=z;
}
  else if(op==82){
#pragma OPENCL FP_CONTRACT OFF
float rr=p[11]!=0?z.x*z.x+z.y*z.y+z.z*z.z+z.w*z.w:dot(z,z);state->metric=rr;if(p[6]!=1||p[11]!=0)rr=pow(rr,p[6]);float4 center=vload4(0,p+7);if(p[11]!=0){float m=state->boxScale;if(rr<p[4])m=state->boxScale/p[4];else if(rr<1)m=state->boxScale/rr;z*=m;*de=*de*fabs(m)+1.0f;}else{z+=center;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=center;}
}
  else if(op==83){
#pragma OPENCL FP_CONTRACT OFF
float4 weights=vload4(0,p+7);for(int a=0;a<3;a++){float upper=native_recip(1.0f+native_exp(p[6]*(p[4]-z[a]))),lower=native_recip(1.0f+native_exp(p[6]*(z[a]+p[4])));z[a]=z[a]*(1.0f-upper)+(p[5]-z[a])*upper;z[a]=z[a]*(1.0f-lower)+(-p[5]-z[a])*lower;*color+=(upper+lower)*weights[a];}
}
  else if(op==84){
#pragma OPENCL FP_CONTRACT OFF
float rr=dot(z,z),f=p[5]/rr,k1=native_recip(1.0f+native_exp(p[6]*(rr-p[4]))),k2=native_recip(1.0f+native_exp(p[6]*(rr-p[5]))),k21=(1.0f-k1)*k2,inner=p[5]/p[4];z=z*(1.0f-k1)+z*(inner*k1);z=z*(1.0f-k21)+z*(f*k21);*de=*de*(1.0f-k1)+*de*(inner*k1);*de=*de*(1.0f-k21)+*de*(f*k21);*color+=k1*p[7];*color+=k21*p[8];state->events.xyz=(float3)(rr,dot(z,z),(inner*k1+1.0f-k1)*(1.0f-k21+f*k21));
}
  else if(op==85){
#pragma OPENCL FP_CONTRACT OFF
if(i==0){float angle=atan2(z.x,z.y)*p[5],radius=sqrt(z.x*z.x+z.y*z.y),tr=radius-p[4],t=radius*radius;float4 blend=vload4(0,p+12);int mask=(int)p[11];float4 ct=(float4)(sin(angle)*radius,cos(angle)*radius,z.z-p[6],tr*tr+z.z*z.z);if(mask&1)ct.x=sin(angle)*(t+(radius-t)*blend.x);if(mask&2)ct.y=cos(angle)*(t+(radius-t)*blend.y);if(mask&4)ct.w=tr+(tr*tr-tr)*blend.w+z.z*z.z;if(mask&8)ct.w=ct.w+(length(z)-ct.w)*p[17];float4 signs=sign(ct);z=fabs(ct)-vload4(0,p+7);if(p[16]!=0)z=signs*z;state->donutSeed=z;}
}
  else if(op==86){
#pragma OPENCL FP_CONTRACT OFF
z+=state->donutSeed*vload4(0,p+4);
}
  else if(op==87){
#pragma OPENCL FP_CONTRACT OFF
float4 weights=vload4(0,p+4);float add=0;for(int a=0;a<4;a++)if(state->stableFoldColor&&a<3?state->foldEvents[a]!=0:state->snapshots[1][a]!=state->snapshots[0][a])add+=weights[a];float rr=state->metric;if(p[12]!=1)rr=pow(rr,p[12]);if(rr<p[8])add+=p[10];else if(rr<p[9])add+=p[11];*color+=add;
}
  else if(op==88){
#pragma OPENCL FP_CONTRACT OFF
float4 angles=vload4(0,p+4),wa=vload4(0,p+8);int2 axes[6]={(int2)(0,1),(int2)(1,2),(int2)(0,2),(int2)(0,3),(int2)(1,3),(int2)(2,3)};for(int j=0;j<6;j++){float deg=j<3?angles[j]:wa[j-3];if(deg!=0){int a=axes[j].x,b=axes[j].y;float alpha=deg*0.017453292519943295f,x=z[a],y=z[b];z[a]=x*cos(alpha)+y*sin(alpha);z[b]=x*-sin(alpha)+y*cos(alpha);}}
}
  else if(op==89){
#pragma OPENCL FP_CONTRACT OFF
state->snapshots[0]=z;float4 off=vload4(0,p+4);for(int a=0;a<4;a++)if(((int)p[8])&(1<<a))z[a]=off[a]-fabs(z[a]);state->snapshots[1]=z;
}
  else if(op==90){
#pragma OPENCL FP_CONTRACT OFF
float rr=dot(z,z),dividend=rr<p[5]?p[5]:fmin(rr,p[6]),m=p[4];state->metric=dividend;state->events.w=rr<p[5]?p[8]:rr<p[6]?p[9]:0;if(p[7]!=0){if(rr<p[5])m=m/p[5];else if(rr<p[6])m=m/rr;else if(p[6]!=1)m=m/p[6];}else if(rr<p[5])m*=p[6]/p[5];else if(rr<p[6])m*=p[6]/rr;z*=m;*de=*de*fabs(m)+1.0f;
}
  else if(op==91){
#pragma OPENCL FP_CONTRACT OFF
float4 weights=vload4(0,p+4),a=state->snapshots[0],b=state->snapshots[1];float add=0;for(int k=0;k<3;k++)if(p[8]!=0?b[k]-a[k]<1.0f:(state->stableFoldColor?state->foldEvents[k]!=0:b[k]!=a[k]))add+=weights[k];if(p[9]!=0)add+=state->events.w;*color+=add;
}
  else if(op==92){
#pragma OPENCL FP_CONTRACT OFF
*color+=p[4]*state->metric;
}
  else if(op==93){
#pragma OPENCL FP_CONTRACT OFF
for(int a=0;a<3;a++)if(((int)p[4])&(1<<a))z[a]*=sign(state->snapshots[0][a]);
}
  else if(op==94){
#pragma OPENCL FP_CONTRACT OFF
float4 c=cv;for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))c[a]=fabs(c[a]);c*=vload4(0,p+4);z.xyz+=sign(z.xyz)*c.xyz;
}
  else if(op==95){
#pragma OPENCL FP_CONTRACT OFF
float3 a=vload4(0,p+4).xyz;if(p[12]!=0){if(i>=(int)p[13]&&i<(int)p[14]&&p[14]!=p[13])a+=vload4(0,p+8).xyz*(i-p[13])/(p[14]-p[13]);if(i>=(int)p[14])a+=a+vload4(0,p+8).xyz;}a*=0.017453292519943295f;float3 c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;
}
  else if(op==96){
#pragma OPENCL FP_CONTRACT OFF
float4 c=cv*vload4(0,p+4),off=vload4(0,p+8);if(p[12]!=0)z+=p[13]!=0?c:off;else z+=p[13]!=0?off-c:c+off;
}
  else if(op==97){
#pragma OPENCL FP_CONTRACT OFF
int a=(int)p[6];if(fabs(z[a])>p[4]){z[a]=sign(z[a])*p[5]-z[a];*color+=p[7];}
}
  else if(op==144){
#pragma OPENCL FP_CONTRACT OFF
float4 w=vload4(0,p+4),d=fabs(state->snapshots[1]-state->snapshots[0]);*color+=dot(w.xyz,d.xyz)+w.w*fabs(state->events.y-state->events.x)+p[8]*state->events.z*p[9];
}
  else if(op==138){
#pragma OPENCL FP_CONTRACT OFF
state->snapshots[0]=z;float4 lim=vload4(0,p+4),off=vload4(0,p+8);for(int a=0;a<4;a++)if((int)p[12]&(1<<a))z[a]=lim[a]-fabs(fabs(z[a]+off[a])-lim[a])-fabs(off[a]);state->snapshots[1]=z;
}
  else if(op==139){
#pragma OPENCL FP_CONTRACT OFF
float t=fabs(z.z)-p[4],rr=z.x*z.x+z.y*z.y;if(t>0)rr+=t*t*p[5];state->metric=p[6]==1?rr:pow(rr,p[6]);
}
  else if(op==140){
#pragma OPENCL FP_CONTRACT OFF
float rr=(int)p[6]==2?state->metric:(int)p[6]==1?z.x*z.x+z.y*z.y+z.z*z.z:dot(z,z);if(p[7]!=1)rr=pow(rr,p[7]);state->metric=rr;float4 off=vload4(0,p+8);z+=off;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=off;
}
  else if(op==141){
#pragma OPENCL FP_CONTRACT OFF
state->snapshots[0]=z;float4 lim=vload4(0,p+4);for(int a=0;a<4;a++)if((int)p[9]&(1<<a)){float hi=native_recip(1.0f+native_exp(p[8]*(lim[a]-z[a]))),lo=native_recip(1.0f+native_exp(p[8]*(z[a]+lim[a])));z[a]=z[a]*(1-hi)+(2*lim[a]-z[a])*hi;z[a]=z[a]*(1-lo)+(-2*lim[a]-z[a])*lo;}state->snapshots[1]=z;
}
  else if(op==142){
#pragma OPENCL FP_CONTRACT OFF
if(i==0){z[(int)p[4]]=length(cv)*p[5]+p[6];state->donutSeed=z;}
}
  else if(op==143){
#pragma OPENCL FP_CONTRACT OFF
float rr=dot(z,z),m=rr<p[4]?1.0f/p[4]:rr<p[5]?1.0f/fmax(rr,1e-30f):1.0f/p[5];state->metric=m;z*=m;*de*=m;
}
 return z;
}
float4 mh_box_legacy_step(float4 z,__constant float*p,float*de,float*color,float4 cv,MhOrbitState*state,int op){
  if(op==0)z+=vload4(0,p+4);
  else if(op==1){for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]=fabs(z[a]);}
  else if(op==5){z*=p[4];*de*=p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1.0f;}
  else if(op==8){int a=(int)p[4],b=(int)p[5];if(z[a]+z[b]<0){float q=-z[b];z[b]=-z[a];z[a]=q;}}
  else if(op==6){float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));}
  else if(op==10)z+=cv*vload4(0,p+4);
  else if(op==14)*de=(*de)*p[4]+p[5];
  else if(op==19){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;}
  else if(op==7){int a=(int)p[4],b=(int)p[5];if(z[a]<z[b]){float q=z[a];z[a]=z[b];z[b]=q;*color+=p[6];}}
  else if(op==63){float4 c=cv;if(p[5]!=0){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}c=state->scatorC;}int o=(int)p[4];c=(float4)(o==0?c.xyz:o==1?c.xzy:o==2?c.yxz:o==3?c.yzx:o==4?c.zxy:c.zyx,c.w);if(p[5]!=0)state->scatorC=c;z+=c*vload4(0,p+6);}
  else if(op==67){int o=(int)p[4];z=(float4)(o==0?z.xyz:o==1?z.xzy:o==2?z.yxz:o==3?z.yzx:o==4?z.zxy:z.zyx,z.w);}
  else if(op==25)z[(int)p[4]]*=p[5];
return z;
}
// Restricted dispatch accepts arbitrary parameter values and iteration windows.
// Any added step outside this set retains the general interpreter.
float4 mh_box_orbit_step(float4 z,__constant float *g,int k,int i,float *de,float *color,float4 cv,MhOrbitState *state){
 int base=(int)g[k+1],count=(int)g[k+2];
 if(g[k+5]==10.0f){
  {__constant float*p=g+base+0;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,79);}
  {__constant float*p=g+base+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,81);}
  {__constant float*p=g+base+64;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,82);}
  {__constant float*p=g+base+96;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,80);}
  {__constant float*p=g+base+128;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,88);}
  {__constant float*p=g+base+160;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,0);}
  {__constant float*p=g+base+192;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,87);}
  {__constant float*p=g+base+224;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,10);}
 return z;}
 if(g[k+5]==11.0f){
  {__constant float*p=g+base+0;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,79);}
  {__constant float*p=g+base+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,81);}
  {__constant float*p=g+base+64;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,82);}
  {__constant float*p=g+base+96;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,88);}
  {__constant float*p=g+base+128;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,87);}
  {__constant float*p=g+base+160;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,10);}
 return z;}
 if(g[k+5]==12.0f){
  {__constant float*p=g+base+0;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,83);}
  {__constant float*p=g+base+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,84);}
  {__constant float*p=g+base+64;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,19);}
  {__constant float*p=g+base+96;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,80);}
  {__constant float*p=g+base+128;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,10);}
 return z;}
 if(g[k+5]==13.0f){
  {__constant float*p=g+base+0;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,85);}
  {__constant float*p=g+base+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,81);}
  {__constant float*p=g+base+64;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,82);}
  {__constant float*p=g+base+96;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,80);}
  {__constant float*p=g+base+128;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,0);}
  {__constant float*p=g+base+160;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,86);}
  {__constant float*p=g+base+192;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,87);}
  {__constant float*p=g+base+224;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,14);}
 return z;}
 if(g[k+5]==14.0f){
  {__constant float*p=g+base+0;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,85);}
  {__constant float*p=g+base+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,81);}
  {__constant float*p=g+base+64;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,25);}
  {__constant float*p=g+base+96;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,82);}
  {__constant float*p=g+base+128;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,80);}
  {__constant float*p=g+base+160;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,79);}
  {__constant float*p=g+base+192;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,88);}
  {__constant float*p=g+base+224;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,0);}
  {__constant float*p=g+base+256;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,86);}
  {__constant float*p=g+base+288;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_atomic_step(z,p,i,de,color,cv,state,87);}
  {__constant float*p=g+base+320;if(p[1]!=0&&i>=p[2]&&i<p[3])z=mh_box_legacy_step(z,p,de,color,cv,state,14);}
 return z;}
 for(int n=0;n<count;n++){
  __constant float *p=g+base+n*32;
  if(p[1]==0||i<p[2]||i>=p[3])continue;
  int op=(int)p[0];
  if(op<79)z=mh_box_legacy_step(z,p,de,color,cv,state,op);
  else z=mh_box_atomic_step(z,p,i,de,color,cv,state,op);
 }
 return z;
}
// Fused seven-step Jos V2 sequence. Packing checks every opcode and full gate.
// Parameters remain editable; structural/window edits use the interpreter.
float4 mh_jos_v2_step(float4 z,__constant float *g,int k,float *de,float *color,MhOrbitState *state){
 __constant float *p=g+(int)g[k+1];
 float3 period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz;
 z.xyz-=period*floor((z.xyz-lower)/period);
 p+=32;float f=sign(p[5]);float width=p[0]==41?p[6]:p[7],amplitude=p[0]==41?.2f:p[8],zOffset=p[0]==41?0.0f:p[6];
 if(z.y>=p[4]*(.5f+amplitude*sin(f*3.141592653589793f*(z.x+p[5]*.5f)/width))){z.x=-z.x-p[5];z.y=-z.y+p[4];z.z=-z.z-zOffset;}
 *color=fmin(*color,length((float4)(z.xyz,dot(z,z))));
 p+=64;float m=p[4]/dot(z,z);z*=m;*de*=m;
 p+=32;z*=vload4(0,p+4);
 p+=32;z+=vload4(0,p+4);
 p+=32;state->josHeight=p[4];state->josTweak=p[5];state->josMinDE=p[6];state->josSpheres=p[7];
 return z;
}
// Exact twelve-step Menger V2 layout. All controls are read from packed steps.
float4 mh_menger_v2_step(float4 z,__constant float*g,int k,float*de,MhOrbitState*state){
 __constant float*p=g+(int)g[k+1];int mask=(int)p[4];
 for(int a=0;a<4;a++)if(mask&(1<<a))z[a]=fabs(z[a]);
 __constant float*s=p+32;z*=s[4];*de*=(int)s[5]==0?s[4]:fabs(s[4]);if((int)s[5]==2)*de+=1;
 float4 original=z;*de+=p[69];float4 cell=z*.5f+(float4)(.5f,.5f,.5f,0);
 float4 q=fabs(cell-(float4)(.5f,.5f,.5f,0))-(float4)(.5f,.5f,.5f,0);
 float distance=fmax(q.x,fmax(q.y,q.z));int count=(int)p[100];
 for(int n=0;n<count;n++){
  s=p+128;if(s[1]!=0)cell+=vload4(0,s+4);
  float period=p[165];q=(float4)(0);q.xyz=(float3)(.5f)-fabs(fmod(period*cell.xyz*(*de),(float3)(period))-(float3)(1.5f));float rr=dot(q,q);
  float d=fmin(fmax(q.x,q.z),fmin(fmax(q.x,q.y),fmax(q.y,q.z)))/(*de);distance=fmax(distance,d);
  if(p[198]!=0){d=fmax(d,p[199]-length(q))/(*de);distance=fmax(distance,d);}
  s=p+224;*de*=(int)s[5]==0?s[4]:fabs(s[4]);if((int)s[5]==2)*de+=1;
  s=p+256;*de=(*de)*s[4]+s[5];if(rr>=10.0f)break;
 }
 s=p+352;float d=distance;if(s[4]!=0)d=fmax(d,clamp(length(original)-s[5],0.0f,100.0f));d*=s[6];
 state->dist=s[7]!=0?fmin(state->dist,d):d;state->customDistance=1;state->latticeDistance=distance;return original;
}
// Fixed-layout fusion preserves the packed parameters and the official arithmetic.
float4 mh_lattice_kleinian_step(float4 z,__constant float *g,int k,float *de,MhOrbitState *state){
 __constant float*p=g+(int)g[k+1];
 if(g[k+5]==21.0f){
  float4 box=vload4(0,p+4);
  if(p[9]==0){z.x+=box.x;z.y+=box.y;z.x=z.x-2.0f*box.x*floor(z.x/2.0f*box.x)-box.x;z.y=z.y-2.0f*box.y*floor(z.y/2.0f*box.y)-box.y;}
  z.z+=box.z-1.0f;z.z=z.z-p[8]*box.z*floor(z.z/p[8]*box.z);z.z-=box.z-1.0f;
  p+=32;if(z.z>=p[4]*(.5f+p[7]*sin(sign(p[5])*3.141592653589793f*(z.x+p[5]*.5f)/p[6]))){z.x=-z.x-p[5];z.z=-z.z+p[4];}
  p+=32;z*=p[4];*de*=(int)p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1;
  p+=32;float m=p[4]/dot(z,z);z*=m;*de*=m;
  p+=32;z*=vload4(0,p+4);p+=32;z+=vload4(0,p+4);
  p+=32;float q=p[8]!=0?fmin(z.z,p[4]-z.z):z.z;state->dist=fmin(q+p[5],p[6])/fmax(*de,p[7]);
 }else{
  float3 size=vload4(0,p+4).xyz;z.xyz=2.0f*clamp(z.xyz,-size,size)-z.xyz;
  p+=32;float m=fmax(p[4]/dot(z,z),1.0f);z*=m;*de*=m+p[5];state->pkRadius=p[6];
  p+=32;z+=vload4(0,p+4);state->dist=length(z.xy)/(*de);
 }
 state->customDistance=1;return z;
}
// Exact fixed-layout acceleration of editable Mandalay / PK atomic programs.
float4 mh_mandalay_variant_step(float4 z,__constant float*g,int k,float*de,float*color,float4 cv,MhOrbitState*state){
__constant float*p=g+(int)g[k+1];int tag=(int)g[k+5];
if(tag==24){
if(p[1]!=0){int m=(int)p[8];for(int a=0;a<4;a++)if(m&(1<<a))z[a]=fabs(z[a]+p[4+a])-fabs(z[a]-p[4+a])-z[a];}
p+=32;if(p[1]!=0){float3 signs=sign(z.xyz);z=fabs(z);float4 fo=vload4(0,p+4),gap=vload4(0,p+8),q=z,v=z;
 if(v.z>v.y){float t=v.y;v.y=v.z;v.z=t;}float t1=v.x-2*fo.x,t2=v.y-4*fo.x;float a=fmax(fabs(t1+fo.x)-fo.x,t2),b=fmax(t1-gap.x,v.y);q.x=fmin(fmin(a,b),v.x);
 v=p[12]!=0?q:z;if(v.x>v.z){float t=v.z;v.z=v.x;v.x=t;}t1=v.y-2*fo.y;t2=v.z-4*fo.y;a=fmax(fabs(t1+fo.y)-fo.y,t2);b=fmax(t1-gap.y,v.z);q.y=fmin(fmin(a,b),v.y);
 v=p[12]!=0?q:z;if(v.y>v.x){float t=v.x;v.x=v.y;v.y=t;}t1=v.z-2*fo.z;t2=v.x-4*fo.z;a=fmax(fabs(t1+fo.z)-fo.z,t2);b=fmax(t1-gap.z,v.x);q.z=fmin(fmin(a,b),v.z);z=q;z.xyz*=signs;}
p+=32;if(p[1]!=0){float r2=dot(z,z);float4 offset=vload4(0,p+6);z+=offset;if(r2<p[4]){float f=p[5]/p[4];z*=f;*de*=f;*color+=p[10];}else if(r2<p[5]){float f=p[5]/r2;z*=f;*de*=f;*color+=p[11];}z-=offset;}
p+=32;if(p[1]!=0){z*=p[4];*de*=p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1.0f;}
p+=32;if(p[1]!=0){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;}
p+=32;if(p[1]!=0){z+=cv*vload4(0,p+4);}
}
else if(tag==25){
if(p[1]!=0){int m=(int)p[8];for(int a=0;a<4;a++)if(m&(1<<a))z[a]=fabs(z[a]+p[4+a])-fabs(z[a]-p[4+a])-z[a];}
p+=32;if(p[1]!=0){for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]=fabs(z[a]);}
p+=32;if(p[1]!=0){float fo=p[4],g=p[5];if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}if(p[7]!=0&&z.z>z.y){float t=z.y;z.y=z.z;z.z=t;}if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}float4 q=z;float fx=z.x-2.0f*fo; q.x=fo-fabs(z.x-fo);q.y=fo-fabs(z.y-fo);q.z=p[8]!=0?p[6]-fabs(z.z-fo):p[6]+z.z;float gy=g+z.y;if(fx>0&&fx>z.y){if(fx>gy){q.x+=g;q.y=fo-fabs(g-fo+z.y);}else{q.x=-z.y;q.y=fo-fabs(z.x-3.0f*fo);}}z=q;}
p+=32;if(p[1]!=0){float r2=dot(z,z);float4 offset=vload4(0,p+6);z+=offset;if(r2<p[4]){float f=p[5]/p[4];z*=f;*de*=f;*color+=p[10];}else if(r2<p[5]){float f=p[5]/r2;z*=f;*de*=f;*color+=p[11];}z-=offset;}
p+=32;if(p[1]!=0){z*=p[4];*de*=p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1.0f;}
p+=32;if(p[1]!=0){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;}
p+=32;if(p[1]!=0){z+=cv*vload4(0,p+4);}
}
else if(tag==26){
if(p[1]!=0){float4 q=z;float3 size=vload4(0,p+4).xyz;q.xyz=clamp(z.xyz,-size,size);z*=p[8];*de*=fabs(p[8]);z=q*2.0f-z;}
p+=32;if(p[1]!=0){float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+p[5];state->pkRadius=p[6];}
p+=32;if(p[1]!=0){z[(int)p[4]]*=p[5];}
p+=32;if(p[1]!=0){z+=vload4(0,p+4);}
}
else if(tag==27){
if(p[1]!=0){float r=length(z);z.xyz+=sign(z.xyz)*vload4(0,p+4).xyz;if(p[8]!=0)*de=*de*(length(z)/r)+1;}
p+=32;if(p[1]!=0){int m=(int)p[8];for(int a=0;a<4;a++)if(m&(1<<a))z[a]=fabs(z[a]+p[4+a])-fabs(z[a]-p[4+a])-z[a];}
p+=32;if(p[1]!=0){float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+p[5];state->pkRadius=p[6];}
p+=32;if(p[1]!=0){z+=vload4(0,p+4);}
}
else if(tag==28){
if(p[1]!=0){float3 size=vload4(0,p+4).xyz;z.xyz=2.0f*clamp(z.xyz,-size,size)-z.xyz;}
p+=32;if(p[1]!=0){float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+p[5];state->pkRadius=p[6];}
p+=32;if(p[1]!=0){z*=p[4];*de*=p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1.0f;}
p+=32;if(p[1]!=0){z[(int)p[4]]*=p[5];}
p+=32;if(p[1]!=0){z+=vload4(0,p+4);}
}
return z;
}
__attribute__((noinline)) float4 mh_orbit_step(float4 z,__constant float *g,int k,int i,float *de,float *color,float4 cv,float4 *aexionSeed,float2 *scaleState,MhOrbitState *state){
 if(g[k+5]>=24.0f&&g[k+5]<=28.0f)return mh_mandalay_variant_step(z,g,k,de,color,cv,state);
 if(g[k+5]==23.0f)return mh_menger_v2_step(z,g,k,de,state);
 if(g[k+5]==20.0f)return mh_jos_v2_step(z,g,k,de,color,state);
 if(g[k+5]==21.0f||g[k+5]==22.0f)return mh_lattice_kleinian_step(z,g,k,de,state);
 // Default Abs Power2 fusion proved numerically identical on both GPUs:
 // artifacts/abs-fusion/proof.json; all 12 recipe steps accounted for.
 if((int)g[k]==5 && g[k+5]==1.0f){
  // 0/1 disabled; 2 radius derivative; 3 absolute mask zero.
  *de*=2*length(z);float4 q=z,zz=z*z;
  // 4 exact map, including official axial handling.
  if(zz.x+zz.y==0){q.y=zz.z;q.z=0;zz=q*q;}
  float xy=zz.x+zz.y;if(xy==0)z.xyz=(float3)(0);
  else{float t=1-zz.z/xy;z.xyz=(float3)((zz.x-zz.y)*t,2*q.x*q.y*t,-2*q.z*sqrt(xy));}
  // 5 absolute mask zero; 6 zero offset; 7 identity rotation retained.
  z+=(float4)(0);float3 a=z.xyz;z.xyz=(float3)(dot((float3)(1,0,0),a),dot((float3)(0,1,0),a),dot((float3)(0,0,1),a));
  // 8/9/10 disabled; 11 full C pixel addition retained (including W).
  return z+cv*(float4)(1);
 }
 float orbit_r=length(z);int repeat_i=0,repeat_active=1,repeat_start=-1,repeat_count=0;
 int base=(int)g[k+1],count=(int)g[k+2];
 int slot_active=1;for(int n=0;n<count;n++){__constant float *p=g+base+n*32;int op=(int)p[0];if(op==235){slot_active=state->hybridSelected==(int)p[4]&&p[1]!=0&&i>=p[2]&&i<p[3];continue;}if(op==236){slot_active=1;continue;}if(op==232){int period=(int)p[4]+(int)p[5],pos=i%period;slot_active=p[1]!=0&&i>=p[2]&&i<p[3]&&((int)p[6]==0?pos<(int)p[4]:pos>=(int)p[4]);continue;}if(op==233){slot_active=1;continue;}if(!slot_active)continue;if(op==223){repeat_i=0;repeat_start=n;repeat_count=(int)p[4];repeat_active=p[1]!=0&&i>=p[2]&&i<p[3]&&repeat_count>0;continue;}if(op==224){if(repeat_active&&++repeat_i<repeat_count)n=repeat_start;else{repeat_start=-1;repeat_active=1;}continue;}if(p[1]==0||i<p[2]||i>=p[3])continue;if(op==49){repeat_i=0;repeat_active=1;repeat_start=n;repeat_count=(int)p[4];state->events=(float4)(0);if(p[5]==0)*de=1;continue;}if(op==50){if(repeat_active&&++repeat_i<repeat_count)n=repeat_start;else repeat_start=-1;continue;}if(repeat_start>=0&&!repeat_active)continue;

  if(op==234){if(p[16]==0&&(int)p[15]==(p[6]>0?7:3)&&p[4]>0&&p[5]>0&&p[7]==0&&p[8]==0&&(p[6]==0||p[9]==0)&&i<=p[11]&&i<=p[12]&&(p[6]==0||i<=p[13])){int a=(int)p[4],b=(int)p[5],c=(int)p[6],pos=i%(a+b+c),slot=pos<a?0:pos<a+b?1:2,offset=slot==0?0:slot==1?a:a+b;state->hybridSelected=slot;state->hybridCounter=pos-offset+1;if(state->hybridCounter>=p[4+slot]){state->hybridCounter=0;slot++;}state->hybridSlot=slot;}else{if(i==0){state->hybridSlot=0;state->hybridCounter=0;}state->hybridCounter++;int slot=state->hybridSlot,attempt=0;while((slot>=3||(((int)p[15]>>slot)&1)==0||p[4+slot]==0||i<p[7+slot]||i>p[11+slot])&&attempt<9){slot++;if(slot>=9)slot=(int)p[16];attempt++;}state->hybridSelected=slot;if(state->hybridCounter>=(slot<3?p[4+slot]:1)){state->hybridCounter=0;slot++;if(slot>=9)slot=(int)p[16];}state->hybridSlot=slot;}continue;}
  if(op==249){
#pragma OPENCL FP_CONTRACT OFF
float4 off=vload4(0,p+4),sc=vload4(0,p+8);for(int a=0;a<3;a++)if(((int)p[12]>>a)&1)z[a]=sign(z[a])*(off[a]-fabs(z[a])+fabs(z[a])*sc[a]);*de*=p[13];continue;}
  if(op==250){
#pragma OPENCL FP_CONTRACT OFF
float4 pa=vload4(0,p+4),nb=vload4(0,p+8),sc=vload4(0,p+12),a=(float4)(0),b=(float4)(0);for(int q=0;q<4;q++){if(((int)p[20]>>q)&1)a[q]=fabs(z[q]+pa[q]);int enabled=q==3?(((int)p[21]>>2)&1):(((int)p[21]>>q)&1);if(enabled)b[q]=fabs(z[q]-nb[q]);}z=a-b-z*sc;z+=vload4(0,p+16);if(p[22]!=0)*de=(*de)*p[23]+p[24];continue;}
  if(op==251){
#pragma OPENCL FP_CONTRACT OFF
z+=vload4(0,p+4);if((int)p[12]!=0&&i>=(int)p[15]&&i<(int)p[16]){float4 c=vload4(0,p+8),cc=c*c,zz=z*z*p[13];for(int a=0;a<3;a++){float n=(int)p[12]==1?c[a]*cc[a]:cc[a];z[a]-=(n/(zz[a]+cc[a])-2.0f*c[a])*p[14];}}continue;}
  if(op==252){
#pragma OPENCL FP_CONTRACT OFF
float4 starts=vload4(0,p+6),stops=vload4(0,p+10);int2 pairs[3]={(int2)(0,1),(int2)(1,2),(int2)(2,0)};for(int q=0;q<3;q++)if((((int)p[4]>>q)&1)&&(p[5]==0||(i>=(int)starts[q]&&i<(int)stops[q]))){int a=pairs[q].x,b=pairs[q].y;if(z[a]>z[b]){float t=z[a];z[a]=z[b];z[b]=t;}}if(p[14]!=0)*de=(*de)*p[15]+p[16];continue;}
  if(op==247){
#pragma OPENCL FP_CONTRACT OFF
float4 q=z;z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);continue;}
  if(op==244){
#pragma OPENCL FP_CONTRACT OFF
float tempL=length(z);z*=vload4(0,p+4);float4 avg=(float4)(z.x,z.y/2.0f,z.z/2.0f,z.w);float tempAux=(*de)*length(avg)/tempL;*de=*de+(tempAux-*de)*p[8];continue;}
  if(op==245){
#pragma OPENCL FP_CONTRACT OFF
float r=length(z),th0=asin(z.z/r)+p[6],ph0=atan2(z.y,z.x)+p[5],rp=pow(r,p[4]-1.0f),th=th0*p[4],ph=ph0*p[4],c=cos(th);*de=(rp*(*de))*p[4];rp*=r;z.xyz=(float3)(c*cos(ph)*rp,c*sin(ph)*rp,sin(th)*rp);continue;}
  if(op==238){float4 q=z,zz=z*z;float yz=zz.y+zz.z,l=sqrt(yz);state->entryRadius=sqrt(zz.x+yz);*de*=2.0f*state->entryRadius;float t=zz.x-yz;z.x=-sign(state->donutSeed.x)*t;if(q.x<l)z.x=t;float m=-1.0f/l*2.0f*fabs(q.x);z.y=m*(zz.y-zz.z);z.z=m*2.0f*q.y*q.z;continue;}
  if(op==239){z[(int)p[4]]+=sin(((float)i+p[5])/p[6])*p[7];continue;}
  if(op==240){float4 q=z;z=(float4)(q.x*cos(q.y*p[4]),q.x*sin(q.y*p[4]),q.z*p[5],q.w)*p[6];*de*=fabs(p[6]);continue;}
  if(op==241){if(p[4]!=0&&i>=(int)p[5]&&i<(int)p[6])z.z=fabs(z.z+p[7])-fabs(z.z-p[7])-z.z;else{float t=z.y;z.y=z.z;z.z=t;}continue;}
  if(op==242){/* Metadata only: choose official delta estimator, no orbit change. */continue;}
  if(op==243){*de=(*de+p[6])*p[4]*state->entryRadius+p[5];continue;}
  if(op==237){float4 dir=vload4(0,p+4);float proj=dot(z,dir);if(proj<p[8])z-=dir*(2.0f*(proj-p[8])*p[9]);continue;}
  if(op>=216&&op<=231){
#pragma OPENCL FP_CONTRACT OFF
    if(op==216){if(i==0){state->donutSeed=z;state->scatorC=z;}state->entryZ=state->donutSeed;state->logDistance=0;state->snapshots[0]=z;state->snapshots[1]=z;state->metric=0;}
    else if(op==217){float4 c=p[5]==1?state->scatorC:p[5]==2?state->entryZ:state->donutSeed;int order=(int)p[4];if(order==1)c=c.xzyw;else if(order==2)c=c.yxzw;else if(order==3)c=c.yzxw;else if(order==4)c=c.zxyw;else if(order==5)c=c.zyxw;if(p[5]==1)state->scatorC=c;else if(p[5]==2)state->entryZ=c;z+=c*vload4(0,p+6);}
    else if(op==218){int mode=(int)p[4];if(mode==0)state->snapshots[0]=z;else if(mode==1)state->snapshots[1]=z;else if(mode==2)state->metric=dot(z,z);else if(mode==3)state->treeZ=z.w;else state->entryRadius=length(z);}
    else if(op==219){float4 q=state->snapshots[1],old=state->snapshots[0],w=vload4(0,p+5),lim=vload4(0,p+9);float c=0;int mode=(int)p[4];if(mode==3){*color+=state->logDistance;}else{if(mode==0||mode==1||mode==4){for(int a=0;a<3;a++)if(q[a]!=old[a])c+=mode==0?w[a]:w[a]*(fabs(q[a])-lim[a]);if(mode==4)c+=w.w*state->events.w;}if(mode==2){if(state->metric<p[13])c+=p[15];else if(state->metric<p[14])c+=p[16];}if(mode==5){if(state->metric<p[13])c+=p[15]*(p[13]-state->metric)+p[16]*(p[14]-p[13]);else if(state->metric<p[14])c+=p[16]*(p[14]-state->metric);}if(mode==4)*color+=c;else state->logDistance+=c;}}
    else if(op==220){float rr=dot(z,z),dividend=rr<p[5]?p[5]:fmin(rr,1.0f),sc=(scaleState->y+p[4])/dividend;z*=sc;*de=*de*fabs(sc)+p[6];state->events.w=sc;if(p[7]!=0)scaleState->y-=p[8]*(fabs(scaleState->y)-p[9]);}
    else if(op==221){float r=length(z);*de=r*(*de)*(p[4]!=0?5.0f:8.0f)*p[5]*p[6]*native_sqrt(p[7]*p[7]+2.0f+p[8])/(p[4]!=0?1.0f:1.7320508075688772f)+p[9];}
    else if(op==222){float r=state->entryRadius;float4 v=z;int order=(int)p[5];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;if(v.x*v.x+v.y*v.y==0){v.y=v.z*v.z;v.z=0;}float th0=p[9]+(p[6]!=0?asin(v.x/r):acos(v.x/r)),ph0=p[8]+(p[7]!=0?atan2(v.y,v.z):atan(v.y/v.z)),rp=pow(r,p[4]-1.0f),th=th0*p[4]*p[10],ph=ph0*p[4]*p[11];*de=rp*(*de)*p[4]+1.0f;rp*=r;float t=p[13]!=0?th0:th;if(p[12]!=0){float s=sin(t);z=rp*(float4)(s*sin(ph),cos(ph)*s,cos(th),0);}else{float c=cos(t);z=rp*(float4)(c*cos(ph),sin(ph)*c,sin(th),0);}}
    else if(op==231){float tempL=length(z);z*=vload4(0,p+4);float3 avg=(float3)(z.x,z.y/2.0f,z.z/2.0f);float avgScale=length(avg)/tempL;float tempAux=(*de)*avgScale;*de=*de+(tempAux-*de)*p[8];}
    else if(op==230){float4 q=z;z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);}
    else if(op==225){z[(int)p[4]]=p[5];}
    else if(op==226){float r=length(z);state->treeZ=z.w;z*=vload4(0,p+4);*de*=length(z)/r;}
    else if(op==227){z*=1.0f+p[4]/(-length(z));}
    else if(op==228){z.w=state->treeZ;}
    else if(op==229){int a=(int)p[4];float3 x=vload4(0,p+8).xyz,y=vload4(0,p+12).xyz,w=vload4(0,p+16).xyz,b=z.xyz,q=(float3)(dot(x,b),dot(y,b),dot(w,b));int hit=q[a]>p[5];if(hit)q[a]=p[6]-q[a];else{x=vload4(0,p+20).xyz;y=vload4(0,p+24).xyz;w=vload4(0,p+28).xyz;q=(float3)(dot(x,b),dot(y,b),dot(w,b));hit=q[a]<-p[5];if(hit)q[a]=-p[6]-q[a];}if(hit){z.xyz=(float3)(dot((float3)(x.x,y.x,w.x),q),dot((float3)(x.y,y.y,w.y),q),dot((float3)(x.z,y.z,w.z),q));state->logDistance+=p[7];}}
    continue;
  }
  if(op>=180&&op<=197)z=mh_next_atomic_step(z,p,i,de,color,cv,state,op);else
  if(op==179){
#pragma OPENCL FP_CONTRACT OFF
float minr=p[4]+i*p[6],rr=dot(z,z);state->metric=rr;float4 off=vload4(0,p+7);z+=off;if(rr<minr){float m=p[5]/minr;z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=off;}
  else if(op==178){
#pragma OPENCL FP_CONTRACT OFF
float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));}
  else if(op==171){
#pragma OPENCL FP_CONTRACT OFF
float4 lim=vload4(0,p+4),weights=vload4(0,p+8);for(int a=0;a<3;a++){float q=fabs(z[a]),l=lim[a],len=2.0f*l,invlen=1.0f/len,add=0.0f;if(q<l)add=z[a]*z[a]*invlen;if(q>l&&q<len)add=(len-q)*(len-q)*invlen;add*=weights[a];z[a]-=sign(z[a])*add;}}
  else if(op==172){
#pragma OPENCL FP_CONTRACT OFF
float4 c=cv*vload4(0,p+4);float r=1.0f/dot(c,c);z+=c*r;}
  else if(op==173){
#pragma OPENCL FP_CONTRACT OFF
float m=p[4]+(p[6]!=0?state->boxScale:0.0f);z*=m;*de=*de*fabs(m)+p[5];}
  else if(op==174){
#pragma OPENCL FP_CONTRACT OFF
float vary=p[4]*(fabs(state->boxScale)-p[5]);if(p[6]!=0)state->boxScale=-vary;else state->boxScale-=vary;}
  else if(op==175){
#pragma OPENCL FP_CONTRACT OFF
float rr=dot(z,z),m=rr<p[4]?p[6]:(rr<p[5]?1.0f/rr:p[7]);state->metric=rr;state->events.w=m;z*=m;*de*=m;}
  else if(op==176){
#pragma OPENCL FP_CONTRACT OFF
float4 c=p[10]!=0?cv*cv:fabs(cv),bias=vload4(0,p+6);float minr=p[4]+c.x*bias.x+c.y*bias.y+c.z*bias.z;if(p[11]!=0)minr=fmin(minr,p[5]);float rr=dot(z,z),m=1.0f;state->metric=rr;state->events.z=minr;if(rr<minr)m=p[5]/minr;else if(rr<p[5])m=p[5]/rr;state->events.w=m;z*=m;*de*=fabs(m);}
  else if(op==177){
#pragma OPENCL FP_CONTRACT OFF
float add=p[4]==2?(state->metric<state->events.z?p[5]:(state->metric<p[9]?p[10]:0.0f)):p[10]*state->events.w;if(p[4]==0){float4 delta=fabs(state->snapshots[1]-state->snapshots[0]),weights=vload4(0,p+5);add+=delta.x*weights.x+delta.y*weights.y+delta.z*weights.z;if(state->metric>p[9])add+=weights.w*(state->metric-p[9])/100.0f;}*color+=add;}

  else if(op==0)z+=vload4(0,p+4);
  else if(op==1){int m=(int)p[4];for(int a=0;a<4;a++)if(m&(1<<a))z[a]=fabs(z[a]);}
  else if(op==2){for(int a=0;a<3;a++)if(fabs(z[a])>p[4]){z[a]=sign(z[a])*p[5]-z[a];*color+=p[6+a];}}
  else if(op==3){int m=(int)p[8];for(int a=0;a<4;a++)if(m&(1<<a))z[a]=fabs(z[a]+p[4+a])-fabs(z[a]-p[4+a])-z[a];}
  else if(op==4){float r2=dot(z,z);float4 offset=vload4(0,p+6);z+=offset;if(r2<p[4]){float f=p[5]/p[4];z*=f;*de*=f;*color+=p[10];}else if(r2<p[5]){float f=p[5]/r2;z*=f;*de*=f;*color+=p[11];}z-=offset;}
  else if(op==5){z*=p[4];*de*=(int)p[5]==0?p[4]:fabs(p[4]);if((int)p[5]==2)*de+=1;}
  else if(op==6){float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));}
  else if(op==7){int a=(int)p[4],b=(int)p[5];if(z[a]<z[b]){float q=z[a];z[a]=z[b];z[b]=q;*color+=p[6];}}
  else if(op==8){int a=(int)p[4],b=(int)p[5];if(z[a]+z[b]<0){float q=-z[b];z[b]=-z[a];z[a]=q;}}
  else if(op==9){int a=(int)p[4];if(z[a]>p[5])z[a]+=p[6];}
  else if(op==10)z+=cv*vload4(0,p+4);
  else if(op==11){float r=p[7]!=0?orbit_r:length(z),th=asin(z.z/r)+p[6],ph=atan2(z.y,z.x)+p[5],rp=pow(r,p[4]-1);*de=rp*(*de)*p[4]+1;rp*=r;th*=p[4];ph*=p[4];z.xyz=rp*(float3)(cos(th)*cos(ph),cos(th)*sin(ph),sin(th));}
  else if(op==12){float4 q=z;*de*=2*length(z);if((int)p[4]==0)z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,2*q.x*q.y,2*q.x*q.z);else z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,2*q.x*q.y-2*q.w*q.z,2*q.x*q.z-2*q.y*q.w,2*q.x*q.w-2*q.y*q.z);}
  else if(op==13){int a=(int)p[4],b=(int)p[5];float q=z[a],v=z[b],angle=p[6]*0.017453292519943295f;z[a]=q*cos(angle)+v*sin(angle);z[b]=-q*sin(angle)+v*cos(angle);}
  else if(op==14)*de=(*de)*p[4]+p[5];
  else if(op==15)*de*=p[4]==2?2*orbit_r:p[4]*pow(orbit_r,p[4]-1);
  else if(op==16){float4 q=z,h=vload4(0,p+5);int kind=(int)p[4];if(kind==0)z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);else if(kind==1)z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,q.x*q.y,q.x*q.z,q.w);else if(kind==2){float4 mul=q*h;z=(float4)(mul.x*q.x-mul.y*q.y-mul.z*q.z-mul.w*q.w,q.y*q.x,q.z*q.x,q.w*q.x);}else if(kind==3)z=(float4)(q.x*q.x*h.x-q.y*q.y-q.z*q.z-q.w*q.w,2*q.x*q.y-h.y*q.w*q.z,2*q.x*q.z-h.z*q.y*q.w,2*q.x*q.w-h.w*q.z*q.y);else if(kind==4)z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.y*(2.0f*q.x-q.z),q.z*(2.0f*q.x+q.y));else z=(float4)(h.x*q.x*q.x-q.y*q.y-q.z*q.z,-h.y*q.x*q.y,h.z*q.x*q.z,h.w);}
  else if(op==17){float before=length(z);z*=vload4(0,p+4);if(p[8]!=0){float avg=length(z/(float4)(1,2,2,1))/before;*de=(*de)+((*de)*avg-(*de))*p[9];}}
  else if(op==18)z[(int)p[4]]+=cv[(int)p[5]]*p[6];
  else if(op==19){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;}
  else if(op==20){float4 fac=p[9]!=0?vload4(0,p+5):(float4)(1);float h=0.5773502691896258f;float4 a=(float4)(0,0,h,0)*fac.x,b=(float4)(0,-2*h,-1,0)*fac.y,c=(float4)(-1,h,-1,0)*fac.z,d=(float4)(1,h,-1,0)*fac.w,v=a;float best=dot(z-a,z-a),r=dot(z-b,z-b);if(r<best){v=b;best=r;}r=dot(z-c,z-c);if(r<best){v=c;best=r;}r=dot(z-d,z-d);if(r<best)v=d;z=v+p[4]*(z-v);*de*=fabs(p[4]);}
  else if(op==21){float rr=dot(z,z),m=rr<p[4]?1.0f/p[4]:(rr<p[5]?1.0f/rr:1.0f/p[5]);z*=m;*de*=m;}
  else if(op==22){float m=p[4]/dot(z,z);z*=m;*de*=m;}
  else if(op==23)z[(int)p[4]]+=p[5];
  else if(op==24){int mode=(int)p[4];*de*=2.0f*orbit_r;float sign2=z.x<0?-1.0f:1.0f;
   float tempR=sqrt(z.x*z.x+z.y*z.y),temp;if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.y*z.y;z.y=2.0f*z.x*z.y;z.x=temp;z*=tempR;}
   if(mode==0){tempR=sqrt(z.y*z.y+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.y*z.y-z.z*z.z;z.z=2.0f*z.y*z.z;z.y=temp;z*=tempR;}
    tempR=sqrt(z.x*z.x+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.z*z.z;z.z=2.0f*z.x*z.z;z.x=temp;z*=tempR;}}
   else{float sign1=z.x<0?-1.0f:1.0f;tempR=sqrt(z.x*z.x+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.z*z.z;z.z=2.0f*z.x*z.z*sign2;z.x=temp*sign1;z*=tempR;}}
   z*=orbit_r;}
  else if(op==7){int a=(int)p[4],b=(int)p[5];if(z[a]<z[b]){float q=z[a];z[a]=z[b];z[b]=q;*color+=p[6];}}
  else if(op==63){float4 c=cv;if(p[5]!=0){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}c=state->scatorC;}int o=(int)p[4];c=(float4)(o==0?c.xyz:o==1?c.xzy:o==2?c.yxz:o==3?c.yzx:o==4?c.zxy:c.zyx,c.w);if(p[5]!=0)state->scatorC=c;z+=c*vload4(0,p+6);}
  else if(op==67){int o=(int)p[4];z=(float4)(o==0?z.xyz:o==1?z.xzy:o==2?z.yxz:o==3?z.yzx:o==4?z.zxy:z.zyx,z.w);}
  else if(op==25)z[(int)p[4]]*=p[5];
  else if(op==26){float4 q=z;float tp=sqrt(q.y*q.y+q.z*q.z),mul=p[8]!=0?0.1f:cv.x,sx=mul<0.0f||q.x<tp?1.0f:-1.0f,k=-2.0f*fabs(q.x)/tp;z=(float4)(sx*(q.x*q.x-q.y*q.y-q.z*q.z+p[4]),k*(q.y*q.y-q.z*q.z)+p[5],k*2.0f*q.y*q.z+p[6],q.w);}
  else if(op==27){float r=orbit_r,rp=pow(r,p[4]-1.0f);*de=rp*(*de)*p[4]+1.0f;rp*=r;float th=(atan2(z.y,z.x)+p[6])*p[4],ph=acos(z.z/r)+p[5];if(fabs(ph)>1.5707963267948966f)ph=sign(ph)*3.141592653589793f-ph;ph*=p[4];z.xyz=rp*(float3)(cos(th)*sin(ph),sin(th)*sin(ph),cos(ph));}
  else if(op==28){float r=orbit_r,inv=1.0f/r;*de*=inv;float4 q=z;float shift=p[5]*3.141592653589793f;z.xyz=(float3)(cos(shift+p[4]*acos(q.x*inv)),cos(shift+p[4]*acos(q.y*inv)),cos(shift+p[4]*acos(q.z*inv)));if(p[7]!=0){float inv2=1.0f/length(z);z*=inv2;*de*=inv2;}z*=pow(r,p[4]-p[6]);}
  else if(op==29){if(i==0){float4 q=z;z=fabs((float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z))+p[4];*aexionSeed=z;}}
  else if(op==30){float4 q=z;float a=2.0f*q.w*q.z,b=q.x*q.x-q.y*q.y,c=2.0f*q.x*q.y,d=q.z*q.z-q.w*q.w;z=(float4)(b+a,a-b,d+c,c-d)+*aexionSeed;if(p[6]!=0){float de1=1.1f*orbit_r;de1+=(length(z)/orbit_r-de1)*p[4];*de=de1*2.0f*(*de)+p[5];}}
  else if(op==31)*de=(*de)*p[4]*length(z)+1.0f;
  else if(op==32){float4 dir=vload4(0,p+4);float len=length(dir.xyz);if(len>0.0f){dir.xyz/=len;float projection=dot(z,dir);if(projection<p[8])z-=dir*(2.0f*(projection-p[8])*p[9]);}}
  else if(op==33){float4 offset=vload4(0,p+4);float s=p[8]-1.0f;if(p[9]!=0){z.xy-=offset.xy*s;if(z.z>0.5f*offset.z*s)z.z-=offset.z*s;}else z-=offset*s;}
  else if(op==34){for(int a=0;a<3;a++)if(p[4+a]>0)z[a]=p[4+a]-fabs(p[4+a]-z[a]);}
  else if(op==35){if(i==0)scaleState->x=p[4];scaleState->x=p[4]+p[5]*(fabs(scaleState->x)-1.0f);float rr=dot(z,z);if(p[8]!=0)rr-=z.z*z.z;float minimum=sqrt(p[6]);float dividend=rr<minimum?minimum:fmin(rr,1.0f);float m=scaleState->x/dividend;z*=1.0f+(m-1.0f)*p[7];*de=*de*fabs(m)+1.0f;}
  else if(op==36){float rr=dot(z,z),dividend=rr<p[5]?p[5]:fmin(rr,1.0f);float m=(scaleState->y+p[4])/dividend;z*=m;*de=*de*fabs(m)+p[6];scaleState->y-=p[7]*(fabs(scaleState->y)-p[8]);}
  else if(op==37)z+=(float4)(cv.y,cv.x,cv.z,cv.w)*vload4(0,p+4);
  else if(op==38){float sqr=p[4]/(orbit_r*orbit_r);z.xyz=(float3)(z.x*sqr+1.0f,-z.y*sqr,-z.z*sqr);float4 tp=z*z;sqr=1.0f/(3.0f*pown(tp.x+tp.y+tp.z,2));float rxy=tp.x+tp.y,h=1.0f-tp.z/rxy;float4 inv=(float4)(-h*(tp.x-tp.y)*sqr,2.0f*h*z.x*z.y*sqr,2.0f*z.z*sqrt(rxy)*sqr,tp.w);z=0.6666666666f*z-inv;float4 q=(float4)(z.x-1.0f,z.y,z.z,tp.w);sqr=p[5]/dot(q,q);z.xyz=(float3)(q.x*sqr,-q.y*sqr,-q.z*sqr);}
  else if(op==39){float4 lim=vload4(0,p+4);if(z.x>lim.x*0.5f)z.x-=lim.x*p[8];if(z.y>lim.y*0.5f)z.y-=lim.y;if(z.z>lim.z)z.z-=2.0f*lim.z;z.x+=p[9];}

  else if(op==40){float3 period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz;z.xyz-=period*floor((z.xyz-lower)/period);}
  else if(op==41){if(z.y>=p[4]*(.5f+.2f*sin(sign(p[5])*3.141592653589793f*(z.x+p[5]*.5f)/p[6])))z=(float4)(-p[5],p[4],0,z.w)-z;}
  else if(op==42){state->josHeight=p[4];state->josTweak=p[5];state->josMinDE=p[6];state->josSpheres=p[7];}
  else if(op==43){float3 signs=sign(z.xyz);z=fabs(z);float4 fo=vload4(0,p+4),gap=vload4(0,p+8),q=z,v=z;
 if(v.z>v.y){float t=v.y;v.y=v.z;v.z=t;}float t1=v.x-2*fo.x,t2=v.y-4*fo.x;float a=fmax(fabs(t1+fo.x)-fo.x,t2),b=fmax(t1-gap.x,v.y);q.x=fmin(fmin(a,b),v.x);
 v=p[12]!=0?q:z;if(v.x>v.z){float t=v.z;v.z=v.x;v.x=t;}t1=v.y-2*fo.y;t2=v.z-4*fo.y;a=fmax(fabs(t1+fo.y)-fo.y,t2);b=fmax(t1-gap.y,v.z);q.y=fmin(fmin(a,b),v.y);
 v=p[12]!=0?q:z;if(v.y>v.x){float t=v.x;v.x=v.y;v.y=t;}t1=v.z-2*fo.z;t2=v.x-4*fo.z;a=fmax(fabs(t1+fo.z)-fo.z,t2);b=fmax(t1-gap.z,v.x);q.z=fmin(fmin(a,b),v.z);z=q;z.xyz*=signs;}
  else if(op==44){float3 size=vload4(0,p+4).xyz;z.xyz=2.0f*clamp(z.xyz,-size,size)-z.xyz;}
  else if(op==45){float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+p[5];state->pkRadius=p[6];}
  else if(op==46){state->metricMode=p[4];state->entryZ=z;state->entryRadius=length(z);float4 zz=z*z;state->metric=(int)p[4]==2?length(z):sqrt(((int)p[4]==1?zz.x+zz.y+zz.z:zz.x-zz.y-zz.z)+zz.y*zz.z/zz.x);}
  else if(op==47){z=mh_scator_map(z,p[4]!=0,vload4(0,p+5));}
  else if(op==48){state->logDistance=p[7];float r=p[7]!=0?state->entryRadius:state->metric;if(p[8]!=0){float4 zz=z*z;float rd=p[7]!=0||state->metricMode==2?length(z):sqrt((state->metricMode==1?zz.x+zz.y+zz.z:zz.x-zz.y-zz.z)+zz.y*zz.z/zz.x);float vec=p[9]*rd/(p[7]!=0?length(state->entryZ):r);*de=p[7]!=0?fmax(r,vec)*(*de)*2.0f*p[4]+p[5]:fmax(r*2.0f,vec)*(*de)*p[4]+p[5];}else *de=mh_scator_derivative(r,*de,p[4],p[5],p[7]!=0);if(p[7]==0){state->dist=.5f*r*log(r)/(*de);if(r>p[6])z.z+=100000.0f;}}
  else if(op==198){
#pragma OPENCL FP_CONTRACT OFF
state->entryRadius=length(z);float4 q=z;z.x=q.x*q.z*p[4];z.y=(q.x*q.x-q.z*q.z)*p[5];z.z=q.y;}
  else if(op==199){float4 q=cv;for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))q[a]=fabs(q[a]);z.xyz+=sign(z.xyz)*q.xyz*vload4(0,p+4).xyz;}
  else if(op==200){*de=*de*p[4]*2.0f*length(z)/state->entryRadius+p[5];}
  else if(op==201){float4 q=z,v=q;int m=(int)p[4];if(m==2){v.xyz=(float3)(length(q.yz),length(q.xz),length(q.xy));z=fabs(v-vload4(0,p+5));float r=length(z);z=fabs(z)*vload4(0,p+9);*de*=length(z)/r;}else{if(m==3)v.xyz=(float3)(q.y+q.z,q.x+q.z,q.x+q.y);else if(m==4)v.xyz=(float3)(q.y*q.y+q.z*q.z,q.x*q.x+q.z*q.z,q.x*q.x+q.y*q.y);else{v.x=fabs(pow(pow(q.y,p[13])+pow(q.z,p[13]),p[17]));v.y=fabs(pow(pow(q.x,p[14])+pow(q.z,p[14]),p[18]));v.z=fabs(pow(pow(q.x,p[15])+pow(q.y,p[15]),p[19]));}z=fabs(v-vload4(0,p+5))*vload4(0,p+9);*de*=length(z)/length(v);}}
  else if(op==202){float k=p[4],s=p[8]!=0?1.7320508075688772f:1.0f,inner=k*s/(k*k+s);float4 b=z-(float4)(0,0,inner*.5f,0),c=z-(float4)(0,0,p[5]*k,0);state->treeHeight=repeat_i==0?-100.0f:.4f*p[6];if((p[7]!=0&&dot(b,b)<inner*inner*.25f)||(z.z>state->treeHeight&&dot(c,c)>p[5]*p[5]*k*k))repeat_active=0;}
  else if(op==203){float mid=.25f*(p[4]+1.0f),s=p[6]!=0?1.7320508075688772f:1.0f,shift=(p[4]*p[4]+s)/(p[4]*(1.0f+s));float4 q=z-(float4)(0,0,mid,0);float inv=p[5]/dot(z,z);int sphere=z.z<state->treeHeight&&dot(q,q)>mid*mid;z*=inv;*de*=inv;if(sphere)state->events.x+=1;else{state->events.y+=1;z.z=shift-z.z;z*=s;*de*=s;z.z+=shift;if(p[6]!=0){float a=3.141592653589793f/p[7],x=z.x*cos(a)+z.y*sin(a),y=-z.x*sin(a)+z.y*cos(a);z.x=x;z.y=y;}}}
  else if(op==204){state->treeZ=z.z*p[5];z*=p[4];*de*=p[4];float4 n1=(float4)(-.5f,-.8660254037844386f,0,0),n2=(float4)(-.5f,.8660254037844386f,0,0),t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0);float x=dot(z,-n2)*p[6]/1.7320508075688772f,y=dot(z,-n1)*p[6]/1.7320508075688772f;x-=floor(x);y-=floor(y);if(x+y>1){x=1-x;y=1-y;state->events.z+=1;}z=x*t1-y*t2;}
  else if(op==205){float d=length(z-(float4)(0,0,.5f*p[4],0))-.5f*p[4];state->events.w=d;d/=p[5]*2.0f*(*de);state->dist=p[6]!=0?fmin(state->dist,d):d;state->customDistance=1;*color+=state->events.x*p[7]+state->events.y*p[8]+state->colorTrapMin*p[9]+state->events.w*p[10];}
  else if(op==206){
#pragma OPENCL FP_CONTRACT OFF
float n=p[4],o=n<=4?5.0f:n<=6?4.0f:3.0f,sec=1.0f/cos(3.141592653589793f/o),csc=1.0f/sin(3.141592653589793f/n),r=sec/sqrt(csc*csc-sec*sec),l=sqrt(1.0f+r*r),t=sin(3.141592653589793f-3.141592653589793f/p[5]),theta=asin(r*t/l),L=l*sin(3.141592653589793f/p[5]-theta)/t;state->snapshots[1]=(float4)(r,l,L,L*L*p[6]);state->snapshots[2]=(float4)(p[7],0,0,p[8]);state->events=(float4)(0);state->metric=0;}
  else if(op==207){
#pragma OPENCL FP_CONTRACT OFF
float4 b=state->snapshots[2];if(repeat_i==0||p[4]!=0){float omega=1.5707963267948966f-b.x;b.y=1.0f/cos(omega);b.z=tan(omega);}if(b.w!=0&&repeat_i>=(int)p[5]&&repeat_i<(int)p[6]){z.z+=b.z+b.y;float sc=4.0f*b.y*b.y/dot(z,z);z*=sc;*de*=sc;z.z+=-2.0f*b.y;z.z=-z.z;float s=(b.y+b.z)/(2.0f*b.y);z*=s;*de*=s;b.w=0;}state->snapshots[2]=b;}
  else if(op==208){
#pragma OPENCL FP_CONTRACT OFF
float a=atan2(z.y,z.x);if(a<0)a+=6.283185307179586f;a=fmod(a,6.283185307179586f/p[4]);float r=length(z.xy);z.x=r*cos(a);z.y=r*sin(a);}
  else if(op==209){
#pragma OPENCL FP_CONTRACT OFF
float a=3.141592653589793f/p[4];float4 g=state->snapshots[1],center=g.y*(float4)(cos(a),sin(a),0,0),v=z-center;float len=length(v);if(len<g.x){state->events.x+=1;float sc=g.x*g.x/(len*len);v*=sc;*de*=sc;}z=v+center;}
  else if(op==210){
#pragma OPENCL FP_CONTRACT OFF
float4 g=state->snapshots[1],b=state->snapshots[2],v=z;float a=b.x*.5f,R=g.w/cos(a);v.z-=g.w*tan(a)*p[4];if(length(v)<=R-p[5]&&repeat_i>=(int)p[6]&&repeat_i<(int)p[7]){state->events.z+=1;float t=1.0f/g.w;z*=t;*de*=t;b.w=1;}else if(length(z)<g.z){float sc=g.z*g.z/dot(z,z);z*=sc;*de*=sc;}state->snapshots[2]=b;}
  else if(op==211){
#pragma OPENCL FP_CONTRACT OFF
if(repeat_i>=(int)p[6]&&repeat_i<(int)p[7])state->snapshots[2].x=state->snapshots[2].x*p[4]+p[5];}
  else if(op==212){
#pragma OPENCL FP_CONTRACT OFF
if(repeat_i>=(int)p[8]&&repeat_i<(int)p[9]){float t=length(z);state->colorTrapMin=fmin(state->colorTrapMin,t);state->metric+=state->events.x*p[4]+state->colorTrapMin*p[5]+state->events.z*p[6]+t*p[7];}}
  else if(op==213){
#pragma OPENCL FP_CONTRACT OFF
*de+=p[4];if(p[5]!=0){float t=length(z);*de*=t/(t-p[5]);state->dist=t/(*de);}if(p[6]!=0)*color=state->metric;else *color+=state->metric;}
  else if(op==214){
#pragma OPENCL FP_CONTRACT OFF
float dt=length(z);if(p[5]!=0){float4 q=z-vload4(0,p+6);if(p[10]!=0)q=fabs(q);dt=fmax(q.x,fmax(q.y,q.z));}dt-=p[4];if(p[11]!=0)dt/=*de;state->dist=p[12]!=0?fmin(state->dist,dt):dt;state->customDistance=1;if(p[13]!=0)*color=state->metric;else *color+=state->metric;}
  else if(op==215){state->colorTrapMin=fmin(state->colorTrapMin,dot(z,z));}
  else if(op==51){float inner=1.7320508075688772f/(1.0f+1.7320508075688772f);float4 b=z-(float4)(0,0,inner*.5f,0),c=z-(float4)(0,0,p[4],0);state->treeHeight=repeat_i==0?-100.0f:.4f*p[5];if((p[6]!=0&&dot(b,b)<inner*inner*.25f)||(z.z>state->treeHeight&&dot(c,c)>p[4]*p[4]))repeat_active=0;}
  else if(op==52){float4 d=z-(float4)(0,0,.5f,0);float inv=p[4]/dot(z,z);int sphere=z.z<state->treeHeight&&dot(d,d)>.25f;z*=inv;*de*=inv;if(sphere)state->events.x+=1;else{state->events.y+=1;z.z=1.0f-z.z;z*=1.7320508075688772f;*de*=1.7320508075688772f;z.z+=1.0f;float angle=3.141592653589793f/p[5],xx=z.x*cos(angle)+z.y*sin(angle),yy=-z.x*sin(angle)+z.y*cos(angle);z.x=xx;z.y=yy;}}
  else if(op==53){state->treeZ=z.z*p[5];float4 n1=(float4)(-.5f,-.8660254037844386f,0,0),n2=(float4)(-.5f,.8660254037844386f,0,0),t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0);float x=dot(z,-n2)*p[4]/1.7320508075688772f,y=dot(z,-n1)*p[4]/1.7320508075688772f;x-=floor(x);y-=floor(y);if(x+y>1){x=1-x;y=1-y;state->events.z+=1;}z=x*t1-y*t2;}
  else if(op==54){float4 t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0),a=z-t1,b=z+t2;float l0=dot(z,z),l1=dot(a,a),l2=dot(b,b);if(l1<l0&&l1<l2)z-=t1*(2*dot(z,t1)-1);else if(l2<l0&&l2<l1)z-=t2*(2*dot(z,t2)+1);z.z=state->treeZ;}
  else if(op==55){float d=length(z-(float4)(0,0,.5f,0))-.5f;state->events.w=d;d/=p[4]*2.22f*(*de);state->dist=p[5]!=0?fmin(state->dist,d):d;*color+=dot(state->events,vload4(0,p+6));}
  else if(op==58){if(p[16]!=0){float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));}}
  else if(op==59){int slot=(int)p[4];if(p[5]!=0)z=state->snapshots[slot];else{state->snapshots[slot]=z;if(p[6]!=0)state->snapshots[2]=(float4)(0);}}
  else if(op==60){float4 q=z;q.x-=p[4];float r=length(q)+p[4],d=.5f*log(r)*r/(*de);state->dist=p[5]!=0?fmin(state->dist,d):d;state->customDistance=p[6];}
  else if(op==61){float4 za=i==(int)p[5]?z:(float4)(0),zb=i==(int)p[6]?z:(float4)(0);z=z*p[4]+za*p[7]+zb*p[8];*de*=p[4];}
  else if(op==62){float4 old=state->snapshots[0],zc=state->snapshots[1],weights=vload4(0,p+5),bias=vload4(0,p+9);float rr=dot(state->snapshots[2],state->snapshots[2]),add=0;if(p[4]!=0){for(int a=0;a<3;a++)if(zc[a]!=old[a])add+=weights[a]*(fabs(zc[a])-bias[a]);if(rr<p[15])add+=rr<p[14]?p[13]*(p[14]-rr)+p[16]*(p[15]-p[14]):p[16]*(p[15]-rr);}else{for(int a=0;a<3;a++)if(zc[a]!=old[a])add+=weights[a];if(rr<p[14])add+=p[13];else if(rr<p[15])add+=p[16];}*color+=add;}
  else if(op==63){float4 c=cv;if(p[5]!=0){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}c=state->scatorC;}int o=(int)p[4];c=(float4)(o==0?c.xyz:o==1?c.xzy:o==2?c.yxz:o==3?c.yzx:o==4?c.zxy:c.zyx,c.w);if(p[5]!=0)state->scatorC=c;z+=c*vload4(0,p+6);}
  else if(op==56)*color=fmin(*color,length((float4)(z.xyz,dot(z,z))));
  else if(op==57)state->dist=fmax(fabs(z.x),fmax(fabs(z.y),fabs(z.z)))/(*de);
  else if(op==64){if(p[9]==0)state->entryRadius=length(z);state->entryZ=z;float r=state->entryRadius;
if(p[8]!=0){float t=dot(z,z);t=t*t*t*r;*de=(t*(*de)*8.0f+1.0f)*p[6];}
else *de=pow(r,p[4]-p[5])*(*de)*(p[10]!=0?fabs(p[4]):p[4])*p[6]+p[7];}
  else if(op==65){float r=state->entryRadius,power=p[5];float3 a=(float3)(p[6],p[7],p[8]),s=(float3)(p[9],p[10],p[11]);int mode=(int)p[4];
if(r==0.0f){z=(float4)(0);}
else if(mode==0){float az=(atan2(z.y,z.x)+a.x)*(power-1),ay=(atan2(z.z,z.x)+a.y)*(power-1),ax=(atan2(z.z,z.y)+a.z)*(power-1);float3 q=z.xyz;
float x=q.x*cos(az)-q.y*sin(az),y=q.x*sin(az)+q.y*cos(az);q.x=x;q.y=y;
x=q.x*cos(ay)+q.z*sin(ay);float zz=-q.x*sin(ay)+q.z*cos(ay);q.x=x;q.z=zz;
y=q.y*cos(ax)-q.z*sin(ax);zz=q.y*sin(ax)+q.z*cos(ax);q.y=y;q.z=zz;z.xyz=q;z*=pow(r,power-1);}
else if(mode==2){float4 q=z,z2=z*z,z4=z2*z2;float k3=z2.x+z2.y;
if(k3==0){z.xyz=(float3)(0,0,pow(z.z,8.0f)*s.z);}
else{float t=k3*k3;t=t*t*t*k3;float k2=s.x/sqrt(t);t=z2.x*z2.y;float k1=z4.x+z4.y+z4.z-6.0f*z2.z*k3+2.0f*t,k4=k3-z2.z,k12=k1*k2;
z.x=s.y*64.0f*q.x*q.y*q.z*k4*(z2.x-z2.y)*(z4.x-6.0f*t+z4.y)*k12;
z.y=-8.0f*q.z*k4*(z4.x*z4.x-28.0f*t*(z4.x+z4.y)+70.0f*z4.x*z4.y+z4.y*z4.y)*k12;
z.z=(-16.0f*z2.z*k3*k4*k4+k1*k1)*s.z;}}
else if(mode==4){float th=(acos(clamp(z.z/r,-1.0f,1.0f))+a.y)*power*s.x,ph=atan(z.y/z.x)+a.x;
z=r*(float4)(sin(th)*cos(ph),sin(ph)*sin(th),cos(th),0);
if(z.x*z.x+z.y*z.y==0){z.y=z.z*z.z;z.z=0;}
th=acos(clamp(z.z/r,-1.0f,1.0f))+a.z;ph=atan(z.y/z.x)*power*s.y;z=pow(r,power)*(float4)(sin(th)*cos(ph),sin(ph)*sin(th),cos(th),0);}
else{float t=clamp(z.z/r,-1.0f,1.0f);int lat=(int)p[12];float th=lat==0?asin(t):lat==1?acos(t):acos(t)*(1.0f-p[13])+asin(t)*p[13];
if(mode==1){th=(th+a.y)*power;float ph=(int)p[14]==0?atan2(z.y,z.x):(int)p[14]==1?atan2(z.y*z.y,z.x*z.x):atan2(z.x,sqrt(z.x*z.x+z.y*z.y));if(p[15]!=0&&z.y<0)ph=-ph;ph=(ph+a.x)*power;float rp=pow(r,power-1)*r;z.xyz=(float3)(cos(th)*cos(ph)*rp,cos(th)*sin(ph)*rp,sin(th)*rp);}
else{th*=power*s.y;float ph=atan2(z.x,z.y)*power*s.x;z.xyz=(float3)(sin(th)*sin(ph),sin(th)*cos(ph),cos(th));z*=pow(r,power);}}}
  else if(op==66){int mode=(int)p[4];float4 q=z,zz=z*z;
if(mode==0){float t=1.0f-zz.z/(zz.x+zz.y);z.xyz=(float3)((zz.x-zz.y)*t,2.0f*q.x*q.y*t,-2.0f*q.z*sqrt(zz.x+zz.y));}
else if(mode==1||mode==2){int a=mode==1?0:1,b=mode==1?2:0,c=mode==1?1:2;float m=zz[a]+zz[b];
if(m==0){z[a]=-zz[c];z[c]=0;}else{float t=(mode==1?-1.0f:1.0f)*(m-zz[c]);z[c]=2.0f*sqrt(m)*q[c];m=t/m;t=2.0f*q[a]*q[b]*m;if(mode==1){z[b]=(zz[b]-zz[a])*m;z[a]=p[5]!=0?-t:t;}else{z[a]=(zz[a]-zz[b])*m;z[b]=p[5]!=0?-t:t;}if(p[6]!=0){if(p[7]!=0)state->phase=-state->phase;z[c]*=state->phase;state->phase=-state->phase;}}}
else if(mode>=3&&mode<=6){zz*=state->squareWeights;float4 s=state->productWeights,v=z;
if(mode==3){float x=zz.x-zz.y-zz.z;v.x=(p[5]!=0?fabs(x):x)*-s.x*.5f;q=fabs(q);v.y=q.x*q.y*-s.y;v.z=q.x*q.z*-s.z;}
else if(mode==4){v.x=zz.x-s.x*q.y*q.z;v.y=zz.z+s.y*q.x*q.y;v.z=zz.y-s.z*q.x*q.z;}
else if(mode==5){v.x=zz.x+s.x*q.y*q.z;v.y=-zz.y-s.y*q.x*q.z;v.z=-zz.z+s.z*q.x*q.y;*de+=1.0f;}
else{q=fabs(q);v.x=(zz.x-zz.y-zz.z)*s.x*.5f-q.x;v.y=q.x*q.y*s.y-q.y;v.z=q.x*q.z*s.z-q.z;}z=v;}
else if(mode==7){float rr=zz.x+zz.y,th=atan2(q.z,sqrt(rr)),ph=atan2(q.y,q.x)*2.0f+3.141592653589793f;rr+=zz.z;int lat=(int)p[8];float tp=lat==0?th+4.71238898038469f:2.0f*th+(lat==1?.7853981633974483f:lat==2?1.5707963267948966f:3.141592653589793f);float st=rr*sin(tp);z.xyz=(float3)(st*cos(ph),st*sin(ph),rr*cos(tp));}
else if(mode==9){if(zz.x+zz.y==0){q.y=zz.z;q.z=0;zz=q*q;}float xy=zz.x+zz.y;if(xy==0){z.xyz=(float3)(0);}else{float t=1.0f-zz.z/xy;z.xyz=(float3)((zz.x-zz.y)*t,2*q.x*q.y*t,(p[5]!=0?2.0f:-2.0f)*q.z*sqrt(xy));}}
else {float xy=sqrt(zz.x+zz.y),t1=atan2(xy,q.z),t2=-atan2(xy,-q.z),ph=atan2(q.y,q.x)*p[9],rr=dot(q,q),si=sin(2.0f*t1);z.xyz=(float3)(si*cos(2.0f*ph),si*sin(2.0f*ph),-cos(t1+t2));z*=rr;}
}
  else if(op==67){int o=(int)p[4];z=(float4)(o==0?z.xyz:o==1?z.xzy:o==2?z.yxz:o==3?z.yzx:o==4?z.zxy:z.zyx,z.w);}
  else if(op==68){if(p[4]!=0)state->productWeights=vload4(0,p+5);else state->squareWeights=vload4(0,p+5);}
  else if(op==69){state->entryRadius=p[4]!=0?length(z.xyz):length(z);state->entryZ=z;*de=*de*2.0f*state->entryRadius+p[5];}
  else if(op==70){float rr=dot(z.xyz,z.xyz),xy=length(z.xy),th=atan2(xy,z.z)*p[4]+atan2(xy,-z.z)*p[5],ph=atan2(z.y,z.x);ph=ph*p[6]+(p[7]!=0?3.141592653589793f-ph:atan2(-z.y,z.x));z.xyz=rr*(float3)(sin(th)*cos(ph),sin(th)*sin(ph),cos(th));}
  else if(op==71){float power=p[4];if(i>=(int)p[6]&&i<(int)p[7]&&p[7]!=p[6])power+=p[5]*(i-p[6])/(p[7]-p[6]);if(i>=(int)p[7])power+=p[5];float r=length(z),th=(asin(clamp(z.z/r,-1.0f,1.0f))+p[9])*power,ph=(atan2(z.y,z.x)+p[8])*power,rp=pow(r,power-1);*de=rp*(*de)*power+1;rp*=r;if(r==0)z=(float4)(0);else z=rp*(float4)(cos(th)*cos(ph),cos(th)*sin(ph),sin(th),0);}
  else if(op==72){float4 q=z;float den=(int)p[4]==0?dot(q,q):(int)p[4]==1?length(q):state->entryRadius;q.x=-q.x;q.z=-q.z;q*=vload4(0,p+5)/den;*de+=1.0f/(*de);z=(z+q)*p[9];*de*=p[9];}
  else if(op==107){int mode=(int)p[4],mask=(int)p[13];float4 lim=vload4(0,p+5),sec=vload4(0,p+9),weights=vload4(0,p+14);for(int a=0;a<4;a++)if(mask&(1<<a)){float q=z[a],l=lim[a],s=sec[a];if(mode==0)z[a]=fabs(q+l)-fabs(q-l)-q;else if(mode==1)z[a]=l-fabs(fabs(q)-l);else if(mode==2)z[a]=fabs(q+l);else if(mode==3){if(fabs(q)>l)z[a]=sign(q)*s-q;}else if(mode==4)z[a]=s-fabs(fabs(q+l)-s)-l;else{float t=fabs(q+l)-fabs(q-l)-q;z[a]-=sign(q)*fmin(fabs(sign(q)*(q-t)),s);}int rule=(int)p[18];float reference=rule==2?state->snapshots[0][a]:q;float tolerance=4.76837158203125e-7f*fmax(1.0f,fmax(fabs(z[a]),fabs(reference)));int changed=mode==0&&reference==q?fabs(q)>l:fabs(z[a]-reference)>tolerance;if(rule==3&&z[a]!=q)*color+=weights[a];else if(rule==4&&mode!=2&&(mode==3?fabs(q)>l:z[a]!=state->snapshots[0][a]))*color+=weights[a];else if(rule==1&&changed)*color+=weights[a];else if(rule==2&&mode!=2&&(mode==3?fabs(q)>l:changed))*color+=weights[a];}}
  else if(op==109){float4 q=z,zz=z*z,a=z,b=z;int pre=(int)p[9],cross=(int)p[10],flags=(int)p[11];for(int k=0;k<3;k++){if(pre&(1<<k))a[k]=fabs(a[k]);if(cross&(1<<k))b[k]=fabs(b[k]);}if(p[4]!=0){z=(float4)(zz.x-zz.y-zz.z-zz.w,q.y*(2*q.x-q.z-q.w),q.z*(2*q.x+q.y-q.w),q.w*(2*q.x+q.y+q.z));}else{float sg=1;if((flags&1)&&zz.z>=zz.y)sg=-1;if(!(pre&2)&&(flags&2)&&a.x<0)sg=-sg;if(flags&4)sg=-sg;z.x=zz.x-zz.y-zz.z;z.y=a.y*(a.x*2-b.z*sg*p[5]);z.z=a.z*(a.x*2+b.y*sg*p[6]);}}
  else if(op==110){float r=p[20]!=0?length(z):length(state->snapshots[0]);if(r==0){z.xyz=(float3)(0);*de=p[19];}else{float ratio=clamp(z.z/r,-1.0f,1.0f),t=((int)p[13]==0?asin(ratio):acos(ratio))+p[6];float th=t*p[4]*p[9],ph=(atan2(z.y,z.x)+p[5])*p[4]*p[10],rp=pow(r,p[4]-p[18]);if(i>=(int)p[16]&&i<(int)p[17]){if(((int)p[15]&1)&&cos(th)<0)ph+=3.141592653589793f;if((int)p[15]&2){if(fabs(t)>1.5707963267948966f)t=sign(t)*3.141592653589793f-t;th=t*p[4]*p[9];}}*de=rp*(*de)*fabs(p[4])+p[19];rp*=r;if(p[14]==0)z.xyz=(float3)(cos(th)*cos(ph)*rp,cos(th)*sin(ph)*rp,sin(th)*rp);else z.xyz=(float3)(sin(th)*cos(ph)*rp,sin(th)*sin(ph)*rp,cos(th)*rp);}}
  else if(op==111){float r=length(z);if(r==0){z=(float4)(0);*de=0;}else{float rn=p[13]/r;*de*=fabs(rn);for(int a=0;a<3;a++)if((int)p[18]&(1<<a))z[a]=fabs(z[a]);float4 temp=z*rn,shift=vload4(0,p+5)*3.141592653589793f,dual=vload4(0,p+9);for(int a=0;a<3;a++)temp[a]=((int)p[16]&(1<<a))?acos(clamp(temp[a],-1.0f,1.0f)):asin(clamp(temp[a],-1.0f,1.0f));temp=shift+p[4]*dual*temp;for(int a=0;a<3;a++)z[a]=((int)p[17]&(1<<a))?cos(temp[a]):sin(temp[a]);if(p[15]!=0){float len=length(z);if(len>0){rn=1.0f/len;z*=rn;*de*=rn;}else *de=0;}z*=pow(r,p[4]-p[14]);}}
  else if(op==112){float4 lim=vload4(0,p+4);z=z+fabs(z-lim)-fabs(z+lim);}
  else if(op==115){state->entryRadius=length(z);state->entryZ=z;float d=pow(state->entryRadius,p[4]-1.0f)*(*de)*p[4];int m=(int)p[6];*de=m==0?d+p[5]:m==1?(*de)+d:fmax((*de)*p[5],d+1.0f);}
  else if(op==116){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}float4 diff=(float4)(.001f,.001f,.001f,0)+state->scatorC-z;state->scatorC=z;float t=p[4]*.01f/(length(diff)+p[5]*.01f);t=p[6]!=0?t+(1.0f-t)*p[7]:1.0f-t;state->metric=p[8]!=0?asin(clamp(z.z/state->entryRadius*t,-1.0f,1.0f)):atan2(length(z.xy)*t,z.z);}
  else if(op==117){float th=(state->metric+p[5])*p[4]*p[6],ph=atan2(z.y,z.x)*p[4],rp=pow(state->entryRadius,p[4]);float s=p[7]!=0?cos(th):sin(th);float3 q=p[7]!=0?(float3)(s*sin(ph),s*cos(ph),sin(th)):(float3)(s*cos(ph),s*sin(ph),cos(th));z.xyz=p[8]!=0?z.xyz+q*rp:q*rp;}
  else if(op==118){float4 q=z,m=vload4(0,p+4);int a=p[14]!=0?2:0,c=p[14]!=0?0:2;float rr=q[a]*q[a]+q.y*q.y+p[9];if(rr==0)z=cv;else if(rr<0)z=(float4)(0);else{float f=p[8]-q[c]*q[c]/rr;z=(float4)(0);z[a]=m[a]*(q[a]*q[a]-q.y*q.y)*f;z.y=m.y*q[a]*q.y*f;z[c]=-m[c]*q[c]*sqrt(rr);z+=vload4(0,p+10);}}
  else if(op==119){float4 lc=vload4(0,p+4),q=z;for(int k=0;k<2;k++)if(lc[k]>-1e-6f&&lc[k]<1e-6f)lc[k]=lc[k]>0?1e-6f:-1e-6f;float r1=length(q.xy),r2=length(lc.xy);if(p[8]!=0)q.z=-q.z;float a=1.0f-q.z*lc.z/(r1*r2);z.x=a*(q.x*lc.x-q.y*lc.y);z.y=a*(lc.x*q.y+q.x*lc.y);z.z=r2*q.z+r1*lc.z;}
  else if(op==123){int a=(int)p[4],b=(int)p[5];if(fabs(z[a])<fabs(z[b])){float q=z[a];z[a]=z[b];z[b]=q;}}
  else if(op==124){int a=(int)p[4],b=(int)p[5];if(z[a]*z[b]<0)z[b]=-z[b];}
  else if(op==125){float before=length(z);z*=vload4(0,p+4);if(before!=0)*de*=length(z)/before;}
  else if(op==126){float r=length(z);if(r!=0)z*=1.0f-p[4]/r;}
  else if(op==127){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}if(i==(int)p[8])state->scatorC=(float4)(0);z+=state->scatorC*vload4(0,p+4);state->scatorC=i>=(int)p[9]?state->snapshots[0]:(float4)(0);}
  else if(op==128){float r=state->entryRadius;float4 weights=vload4(0,p+4),q=z,sum[4]={(float4)(0),(float4)(0),(float4)(0),(float4)(0)};int mask=(int)p[8];if(mask&1)sum[0]=q*weights.x;if(r!=0){float ratio=clamp(q.z/r,-1.0f,1.0f),th0=p[10]+(p[17]!=0?acos(ratio):asin(ratio)),ph0=p[9]+(p[17]!=0?atan(q.y/q.x):atan2(q.y,q.x));for(int n=2;n<=4;n++){if(mask&(1<<(n-1))){float th=th0*n*p[13],ph=ph0*n*p[14],rp=n==2?r*r:n==3?r*r*r:r*r*r*r;float4 v=p[17]!=0?(float4)(sin(th)*sin(ph),cos(ph)*sin(th),cos(th),0):(float4)(cos(th)*cos(ph),sin(ph)*cos(th),sin(th),0);sum[n-1]=rp*v;sum[n-1]*=weights[n-1];}}}z=sum[0]+sum[1]+sum[2]+sum[3];}
  else if(op==129){float r=state->entryRadius,old=*de;float4 w=vload4(0,p+4),d=(float4)(0);int mask=(int)p[8];if(mask&1)d.x=w.x;if(mask&2)d.y=(r*old*2.0f+1.0f)*w.y;if(mask&4)d.z=(r*r*old*3.0f+1.0f)*w.z;if(mask&8)d.w=(r*r*r*old*4.0f+1.0f)*w.w;*de=fabs(d.x+d.y+d.z+d.w);}
  else if(op==130){float ph=p[16]!=0?atan2(z.x,z.y):atan2(z.y,z.x),a=fabs(cos(p[4]*ph)*p[5]),b=fabs(sin(p[4]*ph)*p[6]);int mask=(int)p[12];if(mask&1)a=pow(a,p[8]);if(mask&2)b=pow(b,p[9]);float r=a+b;if(mask&4)r=pow(r,p[10]);if(p[13]!=0)r=1.0f/fmax(r,1e-30f);r*=p[15];state->entryRadius=state->entryRadius*p[14]+r;*de=*de*p[14]+r;}
  else if(op==131){float r=state->entryRadius,ratio=r!=0?clamp(z.z/r,-1.0f,1.0f):0,th=(int)p[9]==0?asin(ratio):(int)p[9]==1?acos(ratio):acos(ratio)+(asin(ratio)-acos(ratio))*p[10];th=(th+p[6])*p[4];float ph=(p[12]!=0?atan2(z.x,z.y):atan2(z.y,z.x));ph=(ph+p[5])*p[4];float c=cos(th),s=sin(th),rp=pow(r,p[4]-1.0f)*r;float4 trg=p[11]!=0?(float4)(s*sin(ph),s*cos(ph),c,0):(float4)(c*cos(ph),c*sin(ph),s,0);if(p[13]!=0&&((int)p[14]&1)&&i>=p[15]&&i<p[16])trg=trg.xzyw;state->snapshots[1]=trg;state->snapshots[2]=(float4)(s,c,ph,rp);}
  else if(op==132){float4 target=state->snapshots[(int)p[4]];if(p[9]!=0)target*=state->snapshots[2].w;z+=(target-z)*vload4(0,p+5);}
  else if(op==133){z[(int)p[4]]=state->snapshots[2][p[5]!=0?1:0];}
  else if(op==134){float4 q=state->snapshots[2];z.xyz=(float3)(cos(q.z),sin(q.z),p[4]!=0?q.x:q.y);}
  else if(op==135){float v=state->snapshots[2][p[5]!=0?1:0];float4 weights=vload4(0,p+6);for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]*=p[10]!=0?1.0f+(v-1.0f)*weights[a]:v;}
  else if(op==136){z*=state->snapshots[2].w;}
  else if(op==137){float4 off=vload4(0,p+5);for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]=sign(z[a])*(off[a]-fabs(z[a]));}
  else if(op==121){state->entryRadius=length(z);state->entryZ=z;}
  else if(op==122){int a=(int)p[4];z[a]=fmin(z[a],p[5]-z[a]);}
  else if(op==120){z=state->snapshots[(int)p[4]]-z;}
  else if(op==113){float r=state->entryRadius;if(r==0){z=(float4)(0);}else{float v=clamp(z[(int)p[18]]/r,-1.0f,1.0f),base=(int)p[12]==0?asin(v):(int)p[12]==1?acos(v):acos(v)+(asin(v)-acos(v))*p[13];base+=p[9];float th=base*p[4],ph=(p[14]!=0?atan(z[(int)p[19]]/z.x):atan2(z[(int)p[19]],z.x))+p[8];ph*=p[5];if(p[23]!=0&&i>=p[26]&&i<p[29]&&cos(th)<0)ph+=3.141592653589793f;float t=p[16]!=0?base:th,st=sin(t),ct=cos(t),rp=pow(r,p[6]-1.0f)*r*p[7],w=p[17]!=0?z.w:0;int o=(int)p[15];float tx=o==0||o==3?ct:st,ty=tx;if(p[21]!=1&&i>=p[24]&&i<p[27])tx=1.0f+(tx-1.0f)*p[21];if(p[22]!=1&&i>=p[25]&&i<p[28])ty=1.0f+(ty-1.0f)*p[22];z=(float4)(o==0||o==2?tx*cos(ph):tx*sin(ph),o==0||o==2?ty*sin(ph):ty*cos(ph),o==0||o==3?sin(th):cos(th),0)*rp;z.w=w*(p[20]!=0?rp:1.0f);}}
  else if(op==114){int a=(int)p[4];z[a]=fmod(z[a],p[5]);}
  else if(op==108){float rr=dot(z,z)+(p[10]-1.0f)*z.z*z.z;float4 center=vload4(0,p+6);z+=center;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;*color+=p[11];}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;*color+=p[12];}z-=center;}
  else if(op==145){float4 a=z-vload4(0,p+4),b=z-vload4(0,p+8),c=z-vload4(0,p+12),d=z-vload4(0,p+16);float da=dot(a,a),db=dot(b,b),dc=dot(c,c),dd=dot(d,d);if(da<db&&da<dc&&da<dd){z=a;state->events.x=1;}else if(db<da&&db<dc&&db<dd){z=b;state->events.y=1;}else if(dc<da&&dc<db&&dc<dd){z=c;state->events.z=1;}else if(p[20]!=0){z=d;state->events.w=1;}}
  else if(op==152){state->snapshots[2]=z;state->metric=0;*de+=p[5];if(p[4]!=0){z+=(float4)(1,1,1,0);}else{z=z*.5f+(float4)(.5f,.5f,.5f,0);float4 q=fabs(z-(float4)(.5f,.5f,.5f,0))-(float4)(.5f,.5f,.5f,0);state->latticeDistance=fmax(q.x,fmax(q.y,q.z));}}
  else if(op==153){state->snapshots[1]=z;float4 q=state->snapshots[2];if(p[4]!=0)q.xyz=fmod(z.xyz*(*de),(float3)(p[5]))-(float3)(.5f*p[5]);else{q=(float4)(0);q.xyz=(float3)(.5f)-fabs(fmod(p[5]*z.xyz*(*de),(float3)(p[5]))-(float3)(1.5f));}z=q;state->metric=dot(q,q);}
  else if(op==154){float d=p[4]!=0?(p[5]-length(z))/(*de):fmin(fmax(z.x,z.z),fmin(fmax(z.x,z.y),fmax(z.y,z.z)))/(*de);state->latticeDistance=fmax(state->latticeDistance,d);if(p[6]!=0){d=fmax(d,p[7]-length(z))/(*de);state->latticeDistance=fmax(state->latticeDistance,d);}}
  else if(op==155){z=state->snapshots[1];if(state->metric>=10.0f)repeat_active=0;}
  else if(op==156){float d=state->latticeDistance;if(p[4]!=0)d=fmax(d,clamp(length(state->snapshots[2])-p[5],0.0f,100.0f));d*=p[6];state->dist=p[7]!=0?fmin(state->dist,d):d;state->customDistance=1;z=state->snapshots[2];}
  else if(op==157){float4 box=vload4(0,p+4);if(p[9]==0){z.x+=box.x;z.y+=box.y;z.x=z.x-2.0f*box.x*floor(z.x/2.0f*box.x)-box.x;z.y=z.y-2.0f*box.y*floor(z.y/2.0f*box.y)-box.y;}z.z+=box.z-1.0f;z.z=z.z-p[8]*box.z*floor(z.z/p[8]*box.z);z.z-=box.z-1.0f;}
  else if(op==158){if(z.z>=p[4]*(.5f+p[7]*sin(sign(p[5])*3.141592653589793f*(z.x+p[5]*.5f)/p[6]))){z.x=-z.x-p[5];z.z=-z.z+p[4];}}
  else if(op==159){float q=p[8]!=0?fmin(z.z,p[4]-z.z):z.z;state->dist=fmin(q+p[5],p[6])/fmax(*de,p[7]);state->customDistance=1;}
  else if(op==161){float fo=p[4],g=p[5];if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}if(p[7]!=0&&z.z>z.y){float t=z.y;z.y=z.z;z.z=t;}if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}float4 q=z;float fx=z.x-2.0f*fo; q.x=fo-fabs(z.x-fo);q.y=fo-fabs(z.y-fo);q.z=p[8]!=0?p[6]-fabs(z.z-fo):p[6]+z.z;float gy=g+z.y;if(fx>0&&fx>z.y){if(fx>gy){q.x+=g;q.y=fo-fabs(g-fo+z.y);}else{q.x=-z.y;q.y=fo-fabs(z.x-3.0f*fo);}}z=q;}
  else if(op==170){z[(int)p[4]]+=p[5]*sign(z[(int)p[4]]);}
  else if(op==163){float4 size=vload4(0,p+4);for(int a=0;a<3;a++){if(z[a]>size[a])z[a]=2.0f*size[a]-z[a];if(z[a]<-size[a])z[a]=-2.0f*size[a]-z[a];}}
  else if(op==164){float4 period=vload4(0,p+4);for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))z[a]-=period[a]*round(z[a]/period[a]);}
  else if(op==165){float3 q=pow(fabs(z.xyz),(float3)(p[4]));float norm=pow(q.x+q.y+q.z,1.0f/p[4]);norm=fmax(pow(norm,p[5]),p[6]);float mul=p[7]/norm;z*=mul;*de*=fabs(mul);}
  else if(op==166){float4 q=z*z;float d=(int)p[4]==0?sqrt(fmin(q.x+q.y,fmin(q.y+q.z,q.z+q.x))):(int)p[4]==1?sqrt(q.x+q.y):(int)p[4]==2?sqrt(q.x+q.y+q.w):sqrt(fmin(fmin(q.x+q.y,q.y+q.z),fmin(q.z+q.w,q.w+q.x)));d=fmin(d-p[5],fabs(z.z));d=p[7]*(d-p[6])/(*de);state->dist=p[8]!=0?fmin(state->dist,d):d;state->customDistance=1;}
  else if(op==167){float rr=z.x*z.x+z.y*z.y+z.z*z.z,rxy=sqrt(z.x*z.x+z.y*z.y);float d=(fabs(rxy*z.z)-p[4])/((p[6]!=0?rr:sqrt(rr))+p[5]);if(p[7]!=0){float plane=fabs(p[8]*fabs(z.z-p[9]));d=p[12]!=0?plane:fmin(d,plane);}d=fabs(d)/(*de)-p[11];state->dist=p[10]!=0?fmin(state->dist,d):d;state->customDistance=1;}
  else if(op==168){z.w=length(z);*de+=p[4];}
  else if(op==169){z.x=fabs(z.x);z.y=fabs(z.y);float x=z.x;z.x=z.x+z.y-p[4];z.y=x-z.y-p[5];if(p[8]!=0)z.y=-fabs(z.y);x=z.x;z.x=(z.x+z.y)*.5f;z.y=(x-z.y)*.5f;if(p[7]!=0)z.x=p[6]-fabs(z.x+p[6]);}
  else if(op==162){float4 q=z;float3 size=vload4(0,p+4).xyz;q.xyz=clamp(z.xyz,-size,size);z*=p[8];*de*=fabs(p[8]);z=q*2.0f-z;}
  else if(op==160){state->dist=length(z.xy)/(*de);state->customDistance=1;}
  else if(op==151){int mode=(int)p[4];if(repeat_i==0&&(mode==0||mode==2))*color=0;if(repeat_i>=(int)p[9]&&repeat_i<(int)p[10]){float4 w=vload4(0,p+5);if(mode==0){if(p[13]!=0?z.y<1:z.z>-1)*color+=w.y;if(z.x>-p[11]&&z.y>-p[12])*color+=w.z;if(z.x>-p[11]&&z.z>-p[12])*color+=w.w;}else if(mode==1){if(z.x+z.y<0)*color+=w.x;}else {*color+=dot(state->events,w);state->colorTrapMin=fmin(state->colorTrapMin,length(z));}}}
  else if(op==146){float4 q=fabs(z);float d;if((int)p[4]==0){q-=(float4)(p[5],p[5],p[5],0);q.xyz=fmax(q.xyz,(float3)(0));d=length(q);}else if((int)p[4]==1)d=fmax(q.x,fmax(q.y,q.z))-p[5];else d=length(z)-p[5];d*=p[6]/(*de);state->dist=p[7]!=0?fmin(state->dist,d):d;state->customDistance=1;}
  else if(op==147){int a=(int)p[4];float v=z[a]-2.0f*fmax(z[a],0.0f)+p[5];z[a]=p[6]!=0?-v:v;}
  else if(op==148){int a=(int)p[4],b=(int)p[5];float t=fmax(z[a]+z[b],0.0f);z[b]=z[b]-t;z[a]=z[a]-t+p[6];}
  else if(op==149){float4 old=z;z=vload4(0,p+4)+old*vload4(0,p+8)+old*old*vload4(0,p+12);}
  else if(op==150){float f=sign(p[5]);if(z.y>=p[4]*(.5f+p[8]*sin(f*3.141592653589793f*(z.x+p[5]*.5f)/p[7]))){z.x=-z.x-p[5];z.y=-z.y+p[4];z.z=-z.z-p[6];}}
  else if(op==104){int a=(int)p[4];if(z[a]>p[5]){int mask=(int)p[6];float4 f=vload4(0,p+7);for(int k=0;k<4;k++)if(mask&(1<<k))z[k]=fmax(0.0f,z[k])*f[k];}}
  else if(op==105){float dy=0,dz=0;if(z.y>p[5]&&z.z>p[5]){dy=p[6];dz=p[6];}else if(z.z<z.y)dy=p[6];else dz=p[6];z.y-=dy;z.z-=dz;z*=p[4];*de*=p[4];z.y+=dy;z.z+=dz;}
  else if(op==106){float v=z[(int)p[4]];z+=v*vload4(0,p+5);}
  else if(op==103){int a=(int)p[4];z[a]+=p[5]+(float)i*p[6]+((float)i*(float)i)*p[7];}
  else if(op==98){if(p[5]!=0){float q=z.x;z.x=z.y;z.y=q;}float F=z.y!=0?z.x/z.y:0,t=0;if(z.y==0)t=z.x>0?0:4;else if(fabs(F)<1)t=z.y>0?2-F:6-F;else{F=z.y/z.x;t=z.x>0?fmod(F,8.0f):4+F;}t+=p[4];float r=fmax(fabs(z.x),fabs(z.y)),C=t-8*floor(t/8),S=t-2;C=fabs(C-4)-2;S=S-8*floor(S/8);S=fabs(S-4)-2;z.x=clamp(C,-1.0f,1.0f)*r;z.y=clamp(S,-1.0f,1.0f)*r;*de*=1.4142135623730951f;}
  else if(op==99){int a=(int)p[4],b=(int)p[5];if(p[7]!=0&&z[b]<0)z[a]=-z[a];float psi=3.141592653589793f/p[6],angle=z[a]==0&&z[b]==0?0:atan(z[b]/z[a]);psi=fabs(fmod(angle+psi,2*psi)-psi);float r=sqrt(z[a]*z[a]+z[b]*z[b]);z[a]=cos(psi)*r;z[b]=sin(psi)*r;}
  else if(op==100){float r=length(z);z.xyz+=sign(z.xyz)*vload4(0,p+4).xyz;if(p[8]!=0)*de=*de*(length(z)/r)+1;}
  else if(op==101){float4 off=vload4(0,p+4);z.x-=off.x;z.y-=off.y;if(z.z>p[8])z.z-=off.z;}
  else if(op==102){int a=(int)p[4];if(fmod(z[a],p[5])>p[6])z[a]+=p[7];}
  else if(op>=79&&op<=97||op>=138&&op<=144)z=mh_box_atomic_step(z,p,i,de,color,cv,state,op);
  else if(op==74){z.xyz=sqrt(z.xyz*z.xyz+(float3)(p[4]));}
  else if(op==75){int a=(int)p[4],b=(int)p[5];float t=z[a]-z[b];t=p[7]*(t-sqrt(t*t+p[6]));z[a]=z[a]-t;z[b]=z[b]+t;}
  else if(op==76){int a=(int)p[12];float4 off=vload4(0,p+4);float t=off[a]*p[9];if((int)p[10]==1)t=off[a]*((p[8]-1.0f)/p[8])*p[9];else if((int)p[10]==2)t=off[a]*p[9]/p[8];float q=z[a]-t;z[a]=(p[11]!=0?-1.0f:1.0f)*(p[13]==0?fabs(q):sqrt(q*q+p[13]))+t;}
  else if(op==77){float4 off=vload4(0,p+4);float m=p[9]!=0?p[8]-1.0f:1.0f;for(int a=0;a<4;a++)if(((int)p[10])&(1<<a))z[a]=p[8]*z[a]-off[a]*m;*de*=p[8];}
  else if(op==78){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;}
  else if(op==73){float r=length(z),d=r>1?.5f*log(r)*r/(*de):p[4];state->dist=i>=(int)p[5]&&i<(int)p[6]?fmin(state->dist,d):d;state->customDistance=1;}
 }return z;
}
// Only an untimed, standalone SphereTree block is eligible for exact fixed-point
// termination. Equal z/DE/color/distance means repeating this deterministic
// block cannot change the Field; preserve its configured iteration metadata.
int mh_orbit_tree_fixed_point_safe(__constant float *g,int k){
 int base=(int)g[k+1],count=(int)g[k+2],tree=0;
 for(int n=0;n<count;n++){__constant float *p=g+base+n*32;int op=(int)p[0];
  if(p[1]==0)continue;if(p[2]!=0||p[3]<2147483000.0f)return 0;
  if(op==51)tree=1;
  if(!(op==49||op==50||op==51||op==52||op==53||op==54||op==55||op==5||op==0||op==59&&p[5]==0))return 0;
 }
 return tree;
}
// Tangent of the same packed atomic program. Only polynomial recipes made of
// explicitly supported steps enable this Jacobian bound; other fields pay no cost.
int mh_orbit_polynomial_tangent_supported(__constant float *g,int k){
 int base=(int)g[k+1],count=(int)g[k+2],polynomial=0;
 for(int n=0;n<count;n++){__constant float *p=g+base+n*32;int op=(int)p[0];if(p[1]==0)continue;
  if(op==12||op==47||(op==16&&(int)p[4]<4))polynomial=1;
  if(!(op==0||op==1||op==10||op==12||op==13||op==14||op==15||op==16||op==17||op==18||op==19||op==46||op==47||op==48&&p[7]==1)||(op==16&&(int)p[4]>=4))return 0;
 }
 return polynomial;
}
float4 mh_orbit_tangent(float4 z,float4 v,float4 cv,float4 cvT,__constant float *g,int k,int i){
 int base=(int)g[k+1],count=(int)g[k+2];
 for(int n=0;n<count;n++){__constant float *p=g+base+n*32;if(p[1]==0||i<p[2]||i>=p[3])continue;int op=(int)p[0];
  if(op==0)z+=vload4(0,p+4);
  else if(op==1){int m=(int)p[4];for(int a=0;a<4;a++)if(m&(1<<a)){v[a]*=z[a]<0?-1.0f:1.0f;z[a]=fabs(z[a]);}}
  else if(op==10){float4 mul=vload4(0,p+4);z+=cv*mul;v+=cvT*mul;}
  else if(op==12){float4 q=z,t=v;int mode=(int)p[4];if(mode==0){v.xyz=(float3)(2*(q.x*t.x-q.y*t.y-q.z*t.z),2*(q.x*t.y+q.y*t.x),2*(q.x*t.z+q.z*t.x));z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,2*q.x*q.y,2*q.x*q.z);}else{v=(float4)(2*(q.x*t.x-q.y*t.y-q.z*t.z-q.w*t.w),2*(q.x*t.y+q.y*t.x-q.w*t.z-q.z*t.w),2*(q.x*t.z+q.z*t.x-q.y*t.w-q.w*t.y),2*(q.x*t.w+q.w*t.x-q.z*t.y-q.y*t.z));z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,2*q.x*q.y-2*q.w*q.z,2*q.x*q.z-2*q.y*q.w,2*q.x*q.w-2*q.y*q.z);}}
  else if(op==13){int a=(int)p[4],b=(int)p[5];float angle=p[6]*0.017453292519943295f,c=cos(angle),si=sin(angle),q=z[a],t=v[a];z[a]=q*c+z[b]*si;z[b]=-q*si+z[b]*c;v[a]=t*c+v[b]*si;v[b]=-t*si+v[b]*c;}
  else if(op==16){float4 q=z,t=v,h=vload4(0,p+5);int mode=(int)p[4];if(mode==0){v.xyz=(float3)(2*(q.x*t.x-q.y*t.y-q.z*t.z),q.x*t.y+q.y*t.x,q.x*t.z+q.z*t.x);z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);}else if(mode==1){v=(float4)(2*(q.x*t.x-q.y*t.y-q.z*t.z-q.w*t.w),q.x*t.y+q.y*t.x,q.x*t.z+q.z*t.x,t.w);z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,q.x*q.y,q.x*q.z,q.w);}else if(mode==2){v=(float4)(2*(h.x*q.x*t.x-h.y*q.y*t.y-h.z*q.z*t.z-h.w*q.w*t.w),q.x*t.y+q.y*t.x,q.x*t.z+q.z*t.x,q.x*t.w+q.w*t.x);z=(float4)(h.x*q.x*q.x-h.y*q.y*q.y-h.z*q.z*q.z-h.w*q.w*q.w,q.x*q.y,q.x*q.z,q.x*q.w);}else{v=(float4)(2*(h.x*q.x*t.x-q.y*t.y-q.z*t.z-q.w*t.w),2*(q.x*t.y+q.y*t.x)-h.y*(q.w*t.z+q.z*t.w),2*(q.x*t.z+q.z*t.x)-h.z*(q.y*t.w+q.w*t.y),2*(q.x*t.w+q.w*t.x)-h.w*(q.z*t.y+q.y*t.z));z=(float4)(h.x*q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,2*q.x*q.y-h.y*q.w*q.z,2*q.x*q.z-h.z*q.y*q.w,2*q.x*q.w-h.w*q.z*q.y);}}
  // Differentiate the exact rational map; W is retained/scaled by the upstream multiplier.
  else if(op==47){float4 q=z,t=v,m=vload4(0,p+5);float x=q.x,y=q.y,zz=q.z,ix=1.0f/x,ix2=ix*ix,ix3=ix2*ix,sg=p[4]!=0?-1.0f:1.0f;
   v.x=(2*m.x*x-2*y*y*zz*zz*ix3)*t.x+(sg*2*m.x*y+2*y*zz*zz*ix2)*t.y+(sg*2*m.x*zz+2*zz*y*y*ix2)*t.z;
   v.y=m.y*(y*(1-sg*zz*zz*ix2)*t.x+(x+sg*zz*zz*ix)*t.y+sg*2*y*zz*ix*t.z);
   v.z=m.z*(zz*(1-sg*y*y*ix2)*t.x+sg*2*zz*y*ix*t.y+(x+sg*y*y*ix)*t.z);v.w=t.w*m.w;
   z=mh_scator_map(q,p[4]!=0,m);}
  else if(op==17){float4 mul=vload4(0,p+4);z*=mul;v*=mul;}
  else if(op==18){int a=(int)p[4],b=(int)p[5];z[a]+=cv[b]*p[6];v[a]+=cvT[b]*p[6];}
  else if(op==19){float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),si=sin(a);float3 q=z.xyz,t=v.xyz;z.y=q.y*c.x-q.z*si.x;z.z=q.y*si.x+q.z*c.x;v.y=t.y*c.x-t.z*si.x;v.z=t.y*si.x+t.z*c.x;q=z.xyz;t=v.xyz;z.x=q.x*c.y+q.z*si.y;z.z=-q.x*si.y+q.z*c.y;v.x=t.x*c.y+t.z*si.y;v.z=-t.x*si.y+t.z*c.y;q=z.xyz;t=v.xyz;z.x=q.x*c.z-q.y*si.z;z.y=q.x*si.z+q.y*c.z;v.x=t.x*c.z-t.y*si.z;v.y=t.x*si.z+t.y*c.z;}
 }
 return v;
}
int mh_graph_size(__constant float *g){int end=1+mh_graph_count(g)*MH_NODE_STRIDE;for(int n=0;n<mh_graph_count(g);n++){int k=1+n*MH_NODE_STRIDE;if((int)g[k]==5)end=max(end,(int)g[k+1]+(int)g[k+2]*32);}return end;}

// Exact exposed PK variant layouts, independent of fusion/gate eligibility.
int mh_pk_variant_layout(__constant float*g,int k){
 if((int)g[k]!=5||(int)g[k+3]!=4)return 0;int s=(int)g[k+1],n=(int)g[k+2];
 if(n==4&&g[s]==162&&g[s+32]==45&&g[s+64]==25&&g[s+96]==0)return 1;
 if(n==4&&g[s]==100&&g[s+32]==3&&g[s+64]==45&&g[s+96]==0)return 4;
 if(n==5&&g[s]==44&&g[s+32]==45&&g[s+64]==5&&g[s+96]==25&&g[s+128]==0)return 7;
 return 0;
}

// Exact continuation layouts, independent of the fused evaluator tags.
// Keep their surface trap bounded without changing the orbit or any user colors.
__attribute__((noinline)) int mh_kleinian_continuation_layout(__constant float*g,int k){
 if((int)g[k]!=5)return 0;int s=(int)g[k+1],n=(int)g[k+2],profile=(int)g[k+3];
 if(profile==4&&n==8&&g[s]==4&&g[s+32]==5&&g[s+64]==44&&g[s+96]==45&&g[s+128]==163&&g[s+160]==45&&g[s+192]==0&&g[s+224]==3)return 2;
 if(profile==4&&n==5&&g[s]==164&&g[s+32]==165&&g[s+64]==169&&g[s+96]==45&&g[s+128]==14)return 5;
 if(profile==5&&n==8&&g[s]==49&&g[s+32]==100&&g[s+64]==3&&g[s+96]==45&&g[s+128]==0&&g[s+160]==19&&g[s+192]==50&&g[s+224]==167)return 6;
 if(profile==5&&n==6&&g[s]==168&&g[s+32]==170&&g[s+64]==3&&g[s+96]==45&&g[s+128]==88&&g[s+160]==166)return 4;
 return 0;
}
// Surface-only policy for the exposed stdDE and Jos layouts. No DE/orbit changes.
int mh_kleinian4d_fast_layout(__constant float*g,int k){
 if(mh_kleinian_continuation_layout(g,k)!=4)return 0;
 int p=(int)g[k+1]+128;
 // Rotated long orbits retain the generic arithmetic path: tiny trig
 // rounding differences otherwise accumulate beyond the parity tolerance.
 return g[p+4]==0&&g[p+5]==0&&g[p+6]==0&&g[p+8]==0&&g[p+9]==0&&g[p+10]==0;
}
// Exact six-step 4D layout. Gates and parameters remain live; reordered or
// extended native programs keep the generic interpreter.
float4 mh_kleinian4d_step_for_distance(float4 z,__constant float*g,int k,int i,float*de,MhOrbitState*state,int aoDistance){
 int s=(int)g[k+1];__constant float*p=g+s;
 if(p[1]!=0&&i>=p[2]&&i<p[3]){z.w=length(z);*de+=p[4];}
 p=g+s+32;if(p[1]!=0&&i>=p[2]&&i<p[3])z[(int)p[4]]+=p[5]*sign(z[(int)p[4]]);
 p=g+s+64;if(p[1]!=0&&i>=p[2]&&i<p[3]){int mask=(int)p[8];for(int a=0;a<4;a++)if(mask&(1<<a))z[a]=fabs(z[a]+p[4+a])-fabs(z[a]-p[4+a])-z[a];}
 p=g+s+96;if(p[1]!=0&&i>=p[2]&&i<p[3]){float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+(aoDistance?0.0f:p[5]);state->pkRadius=p[6];}
 p=g+s+128;if(p[1]!=0&&i>=p[2]&&i<p[3]){float4 angles=vload4(0,p+4),wa=vload4(0,p+8);int2 axes[6]={(int2)(0,1),(int2)(1,2),(int2)(0,2),(int2)(0,3),(int2)(1,3),(int2)(2,3)};for(int j=0;j<6;j++){float deg=j<3?angles[j]:wa[j-3];if(deg!=0){int a=axes[j].x,b=axes[j].y;float alpha=deg*0.017453292519943295f,x=z[a],y=z[b];z[a]=x*cos(alpha)+y*sin(alpha);z[b]=x*-sin(alpha)+y*cos(alpha);}}}
 p=g+s+160;if(p[1]!=0&&i>=p[2]&&i<p[3]){float4 q=z*z;float d=(int)p[4]==0?sqrt(fmin(q.x+q.y,fmin(q.y+q.z,q.z+q.x))):(int)p[4]==1?sqrt(q.x+q.y):(int)p[4]==2?sqrt(q.x+q.y+q.w):sqrt(fmin(fmin(q.x+q.y,q.y+q.z),fmin(q.z+q.w,q.w+q.x)));d=fmin(d-p[5],fabs(z.z));d=p[7]*(d-p[6])/(*de);state->dist=p[8]!=0?fmin(state->dist,d):d;state->customDistance=1;}
 return z;
}
float4 mh_kleinian4d_step(float4 z,__constant float*g,int k,int i,float*de,MhOrbitState*state){
 return mh_kleinian4d_step_for_distance(z,g,k,i,de,state,0);
}
// Do not rely on fusion tags: finite gates must use identical surface coloring.
int mh_kleinian_surface_layout(__constant float*g,int k){
 if(mh_kleinian_continuation_layout(g,k)!=0)return 3;
 if(mh_pk_variant_layout(g,k)!=0)return 1;
 if((int)g[k]!=5)return 0;int s=(int)g[k+1],n=(int)g[k+2],profile=(int)g[k+3];
 if(profile==5&&n==4&&g[s]==44&&g[s+32]==45&&g[s+64]==0&&g[s+96]==160)return 2;
 if(profile==3&&n==7&&g[s]==40&&(g[s+32]==41||g[s+32]==150)&&g[s+64]==56&&g[s+96]==22&&g[s+128]==17&&g[s+160]==0&&g[s+192]==42)return 2;
 if(profile==5&&n==7&&g[s]==157&&g[s+32]==158&&g[s+64]==5&&g[s+96]==22&&g[s+128]==17&&g[s+160]==0&&g[s+192]==159)return 2;
 return 0;
}

