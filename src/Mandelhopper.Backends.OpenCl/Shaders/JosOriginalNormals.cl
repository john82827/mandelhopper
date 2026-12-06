// SPDX-License-Identifier: GPL-3.0-or-later
// Original seven-step Jos map: normalized orbit Jacobian, same early stops/DE.
float3 mh_jos_original_normal(float3 point,__constant float*g,float3 fallback){
 __constant float*f=g+7;__constant float*p=g+(int)g[2];
 float3 z=point,last=z,last2=z,jx=(float3)(1,0,0),jy=(float3)(0,1,0),jz=(float3)(0,0,1),gd=(float3)(0);
 float de=1;float3 period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz,mirror=vload4(0,p+132).xyz,translation=vload4(0,p+164).xyz;
 for(int it=0;it<(int)f[3];it++){
  last2=last;last=z;z-=period*floor((z-lower)/period);
  if(z.y>=p[36]*(.5f+.2f*sin(sign(p[37])*M_PI_F*(z.x+p[37]*.5f)/p[38]))){z=(float3)(-p[37],p[36],0)-z;jx=-jx;jy=-jy;jz=-jz;}
  float rr=dot(z,z),m=p[100]/rr;if(!(m>0)||!isfinite(m))return fallback;
  float3 dots=(float3)(dot(z,jx),dot(z,jy),dot(z,jz));gd=(gd-2*dots/rr)/m;
  jx-=z*(2*dots.x/rr);jy-=z*(2*dots.y/rr);jz-=z*(2*dots.z/rr);
  z=z*m*mirror+translation;de*=m;jx*=mirror;jy*=mirror;jz*=mirror;
  float radius=length(z);if(radius>f[4])break;
  if(length(z-last)/radius<.1f/f[4]||length(z-last2)/radius<.1f/f[4])break;
 }
 float h=p[196],tweak=p[197],minDE=p[198],side=p[199]!=0&&z.y>h-z.y?-1.0f:1.0f;
 float q=p[199]!=0?fmin(z.y,h-z.y):z.y;float3 dq=side*(float3)(jx.y,jy.y,jz.y);
 if(q>tweak){q=tweak;dq=(float3)(0);}
 float3 gradient=de>=minDE?dq-q*gd:dq*(de/minDE);
 return all(isfinite(gradient))&&dot(gradient,gradient)>1e-30f?normalize(gradient):fallback;
}
float3 mh_jos_original_boundary_normal(float3 a,float3 b,__constant float*g,float3 fallback){
 __constant float*f=g+7;__constant float*p=g+(int)g[2];float3 outward=b-a;
 float3 jx=(float3)(1,0,0),jy=(float3)(0,1,0),jz=(float3)(0,0,1),period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz;
 for(int it=0;it<(int)f[3];it++){
  float3 ia=floor((a-lower)/period),ib=floor((b-lower)/period),n=(float3)(0);
  if(ia.x!=ib.x)n=(float3)(jx.x,jy.x,jz.x);else if(ia.y!=ib.y)n=(float3)(jx.y,jy.y,jz.y);else if(ia.z!=ib.z)n=(float3)(jx.z,jy.z,jz.z);
  if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}
  float3 ca=a-period*ia,cb=b-period*ib;float k=sign(p[37])*M_PI_F/p[38];
  int sa=ca.y>=p[36]*(.5f+.2f*sin(k*(ca.x+p[37]*.5f))),sb=cb.y>=p[36]*(.5f+.2f*sin(k*(cb.x+p[37]*.5f)));
  if(sa!=sb){float slope=p[36]*.2f*k*cos(k*(ca.x+p[37]*.5f));n=(float3)(jx.y-slope*jx.x,jy.y-slope*jy.x,jz.y-slope*jz.x);if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}}
  if(sa){ca=(float3)(-p[37],p[36],0)-ca;jx=-jx;jy=-jy;jz=-jz;}if(sb)cb=(float3)(-p[37],p[36],0)-cb;
  float rr=dot(ca,ca),rb=dot(cb,cb);if(!(rr>0&&rb>0))return fallback;
  float3 dots=(float3)(dot(ca,jx),dot(ca,jy),dot(ca,jz));jx-=ca*(2*dots.x/rr);jy-=ca*(2*dots.y/rr);jz-=ca*(2*dots.z/rr);
  float3 mirror=vload4(0,p+132).xyz,translation=vload4(0,p+164).xyz;a=ca*(p[100]/rr)*mirror+translation;b=cb*(p[100]/rb)*mirror+translation;jx*=mirror;jy*=mirror;jz*=mirror;
  int ea=length(a)>f[4],eb=length(b)>f[4];if(ea!=eb){n=(float3)(dot(a,jx),dot(a,jy),dot(a,jz));if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}}if(ea||eb)break;
 }
 return fallback;
}
