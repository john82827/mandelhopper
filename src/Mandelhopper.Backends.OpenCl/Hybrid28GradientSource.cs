// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 private static string Hybrid28FusedSample(Func<int,string> op){
  string source=Hybrid28GradientSource(op),signature="__attribute__((noinline)) float4 mh_h28_gradient_result(";
  int at=source.IndexOf(signature,StringComparison.Ordinal),begin=source.IndexOf('{',at),end=begin,depth=1;
  while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}
  string body=source[(begin+1)..end];
  body=body.Replace("int base=(int)g[k+1];if(!mh_h28_gradient_supported(g,k))return (float4)(0,0,0,-1);","__constant float*f=g+k+6;int steps=(int)f[3],base=(int)g[k+1],it,maxiter=1;");
  body=body.Replace("for(int i=0;i<steps;i++){float orbit_r=length(z);","for(it=0;it<steps;it++){int i=it;float4 previous=z;float orbit_r=length(z);");
  body=body.Replace("state->phase=hybridScale.x;state->boxScale=hybridScale.y;}","state->phase=hybridScale.x;state->boxScale=hybridScale.y;if(state->hybridSelected>=3)return (MhSample){(float4)(f[4]*10),1,f[4]*20,10,1,0,10};if(any(isnan(z))){z=previous;unstable=1;break;}if(length(z)>f[4]){maxiter=0;break;}}");
  int last=body.IndexOf("float r=length(z);",StringComparison.Ordinal);
  body=body[..last]+"""
   float r=length(z),d=-1;if(!unstable&&isfinite(r)&&r>0){float4 unit=z/r;float3 gradient=(float3)(dot(unit,jx),dot(unit,jy),dot(unit,jz));float norm=length(gradient);if(isfinite(norm)&&norm>0)d=clamp(r/norm,0.0f,5.0f);}
   if(d<0)d=.5f*mh_official_hybrid_delta(point,r,detail,min(it+1,steps),f,g,k,0);
   return (MhSample){z,deValue,r,d,it+1,maxiter,maxiter?-detail:d};
  """;
  return "__attribute__((noinline)) MhSample mh_h28_fused_sample(float3 point,__constant float*g,int k,float detail){"+body+"}\n";
 }
 // Spatial radius derivative of the SAME editable elementary orbit. This is
 // an optional estimator for the exact Box/BoxFoldBulb layout, not the old
 // incomplete scalar analytic DE. Official six-sample Delta remains selectable.
 private static string Hybrid28GradientSource(Func<int,string> operation){
  var b=new StringBuilder("""
  #ifndef MH_H28_GRADIENT_DEFINED
  #define MH_H28_GRADIENT_DEFINED
  int mh_h28_gradient_supported(__constant float*g,int k){if(g[k+2]!=16||g[k+3]!=0)return 0;
   int base=(int)g[k+1];const int codes[16]={234,216,235,2,4,5,10,236,235,2,4,17,66,25,10,236};
   for(int i=0;i<16;i++)if(g[base+i*32]!=codes[i])return 0;
   return g[base+12*32+4]==0&&g[base+12*32+5]==0&&g[base+12*32+6]==0&&g[base+12*32+7]==0&&g[base+12*32+8]==0&&g[base+12*32+9]==1;}
  __attribute__((always_inline)) float4 mh_h28_quad_tangent(float4 z,float4 v){float s=z.x*z.x+z.y*z.y,h=sqrt(s),t=1-z.z*z.z/s;
   float dt=-2*z.z*v.z/s+z.z*z.z*(2*z.x*v.x+2*z.y*v.y)/(s*s);
   return (float4)((2*z.x*v.x-2*z.y*v.y)*t+(z.x*z.x-z.y*z.y)*dt,2*(v.x*z.y+z.x*v.y)*t+2*z.x*z.y*dt,-2*(v.z*h+z.z*(z.x*v.x+z.y*v.y)/h),v.w);}
  __attribute__((noinline)) float4 mh_h28_gradient_result(float3 point,float expectedRadius,int steps,__constant float*f,__constant float*g,int k){
   int base=(int)g[k+1];if(!mh_h28_gradient_supported(g,k))return (float4)(0,0,0,-1);
   float4 z=(float4)(point,f[14]),cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
   float4 jx=(float4)(1,0,0,0),jy=(float4)(0,1,0,0),jz=(float4)(0,0,1,0);float cSeed=f[6]!=0?0:1;
   int unstable=0;float deValue=1,colorValue=1;float*de=&deValue;float*color=&colorValue;MhOrbitState storage=mh_orbit_state();MhOrbitState*state=&storage;
   float2 hybridScale=(float2)(2,0);float2*scaleState=&hybridScale;
   for(int i=0;i<steps;i++){float orbit_r=length(z);
  """);
  var ops=AboxContinuationLayouts[28];
  for(int n=0;n<ops.Length;n++){
   int op=ops[n];if(op==235){b.Append("{__constant float*p=g+base+").Append(n*32).Append(";if(state->hybridSelected==(int)p[4]&&p[1]!=0&&i>=p[2]&&i<p[3]){\n");continue;}
   if(op==236){b.Append("}}\n");continue;}
   b.Append("{__constant float*p=g+base+").Append(n*32).Append(";if(p[1]!=0&&i>=p[2]&&i<p[3]){\n");
   string tangent=op switch{
    2=>"for(int a=0;a<3;a++){if(fabs(fabs(z[a])-p[4])<1e-6f*fmax(1.0f,fabs(z[a])))unstable=1;if(fabs(z[a])>p[4]){jx[a]=-jx[a];jy[a]=-jy[a];jz[a]=-jz[a];}}",
    4=>"float rr=dot(z,z);if(fabs(rr-p[4])<1e-6f*fmax(1.0f,rr)||fabs(rr-p[5])<1e-6f*fmax(1.0f,rr))unstable=1;if(rr<p[4]){float q=p[5]/p[4];jx*=q;jy*=q;jz*=q;}else if(rr<p[5]){float q=p[5]/rr;float4 v=z+vload4(0,p+6);jx=q*(jx-v*(2*dot(z,jx)/rr));jy=q*(jy-v*(2*dot(z,jy)/rr));jz=q*(jz-v*(2*dot(z,jz)/rr));}",
    5=>"jx*=p[4];jy*=p[4];jz*=p[4];",
    10=>"jx.x+=cSeed*f[10]*p[4];jy.y+=cSeed*f[11]*p[5];jz.z+=cSeed*f[12]*p[6];",
    17=>"float4 q=vload4(0,p+4);jx*=q;jy*=q;jz*=q;",
    25=>"jx[(int)p[4]]*=p[5];jy[(int)p[4]]*=p[5];jz[(int)p[4]]*=p[5];",
    66=>"jx=mh_h28_quad_tangent(z,jx);jy=mh_h28_quad_tangent(z,jy);jz=mh_h28_quad_tangent(z,jz);",
    _=>""};
   b.Append(tangent).Append(operation(op)).Append("}}\n");
  }
  return b.Append("""
   state->phase=hybridScale.x;state->boxScale=hybridScale.y;}
   float r=length(z);if(unstable||!isfinite(r)||r<=0||fabs(r-expectedRadius)>1e-4f*fmax(r,1.0f))return (float4)(0,0,0,-1);
   float4 unit=z/r;float3 gradient=(float3)(dot(unit,jx),dot(unit,jy),dot(unit,jz));float norm=length(gradient);
   if(!isfinite(norm)||norm<=0)return (float4)(0,0,0,-1);return (float4)(gradient/norm,clamp(r/norm,0.0f,5.0f));}
  float mh_h28_gradient_distance(float3 point,float r,int steps,__constant float*f,__constant float*g,int k){return mh_h28_gradient_result(point,r,steps,f,g,k).w;}
  #endif
  """).ToString();
 }
}
