// Only programs starting with new opcode234 use this path. Old formula samples
// and distance contracts remain unchanged. Settings select analytic/Delta DE.
__attribute__((noinline)) float mh_official_hybrid_radius(float3 point,__constant float*f,__constant float*g,int k,int steps){
 float4 z=(float4)(point,f[14]),cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;
 cv*=(float4)(f[10],f[11],f[12],f[80]);
 float de=1,color=1;float4 seed=(float4)(0);float2 scale=(float2)(2,0);MhOrbitState state=mh_orbit_state();
 for(int i=0;i<steps;i++)z=mh_orbit_step(z,g,k,i,&de,&color,cv,&seed,&scale,&state);
 return length(z);
}
__attribute__((noinline)) float mh_official_hybrid_delta(float3 point,float r,float detail,int steps,__constant float*f,__constant float*g,int k,int fast){
 float delta=fmax(length(point)*1.0e-6f,detail*.1f);float3 dr;
 if(fast){
  float a=mh_official_hybrid_radius(point+(float3)(delta,delta,delta),f,g,k,steps),b=mh_official_hybrid_radius(point+(float3)(delta,-delta,-delta),f,g,k,steps);
  float c=mh_official_hybrid_radius(point+(float3)(-delta,delta,-delta),f,g,k,steps),e=mh_official_hybrid_radius(point+(float3)(-delta,-delta,delta),f,g,k,steps);
  dr=(float3)(a+b-c-e,a-b+c-e,a-b-c+e)/(4*delta);
 }else{
  float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);
  dr=(float3)(fmin(fabs(mh_official_hybrid_radius(point+dx,f,g,k,steps)-r),fabs(mh_official_hybrid_radius(point-dx,f,g,k,steps)-r)),fmin(fabs(mh_official_hybrid_radius(point+dy,f,g,k,steps)-r),fabs(mh_official_hybrid_radius(point-dy,f,g,k,steps)-r)),fmin(fabs(mh_official_hybrid_radius(point+dz,f,g,k,steps)-r),fabs(mh_official_hybrid_radius(point-dz,f,g,k,steps)-r)))/delta;
 }
 float derivative=length(dr);if(!isfinite(r)||!isfinite(derivative)||derivative==0)return 0;
 return clamp((g[k+3]==1?.5f*r*log(r):r)/derivative,0.0f,5.0f);
}
__attribute__((noinline)) MhSample mh_official_hybrid_sample(float3 point,__constant float*g,int k,float detail,int method){
 __constant float*f=g+k+6;float4 z=(float4)(point,f[14]),cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;
 cv*=(float4)(f[10],f[11],f[12],f[80]);float de=1,color=1;float4 seed=(float4)(0);float2 scale=(float2)(2,0);MhOrbitState state=mh_orbit_state();
 int it,maxiter=1;for(it=0;it<(int)f[3];it++){
  float4 previous=z;z=mh_orbit_step(z,g,k,it,&de,&color,cv,&seed,&scale,&state);
  if(state.hybridSelected>=3)return (MhSample){(float4)(f[4]*10),1,f[4]*20,10,1,0,10};
  if(any(isnan(z))){z=previous;break;}
  if(length(z)>f[4]){maxiter=0;break;}
 }
 float r=length(z),d=de>0?(g[k+3]==1?(r>1?.5f*r*log(r)/de:0):r/de):0;
 if(g[(int)g[k+1]+17]!=0)d=mh_official_hybrid_delta(point,r,detail,min(it+1,(int)f[3]),f,g,k,method==3);
 return (MhSample){z,de,r,fmax(d,0.0f),it+1,maxiter,maxiter?-detail:d};
}
