

float mh_smooth_union(float d1,float d2,float k){float h=clamp(0.5f+0.5f*(d2-d1)/k,0.0f,1.0f);return d2+(d1-d2)*h-k*h*(1.0f-h);}

float mh_repeat_axis(float x,float r){return r>0.0f?fmod(fmod(x-r*0.5f,r)+r,r)-r*0.5f:x;}

float mh_primitive_distance_mode(float3 world,__constant float *s,int k,int signedMode){

    float3 p=world-(float3)(s[k+3],s[k+4],s[k+5]);float3 a=(float3)(s[k+6],s[k+7],s[k+8])*M_PI_F/180.0f;

    float cy=cos(a.x),sy=sin(a.x);p=(float3)(p.x,p.y*cy-p.z*sy,p.y*sy+p.z*cy);

    cy=cos(a.y);sy=sin(a.y);p=(float3)(p.x*cy+p.z*sy,p.y,-p.x*sy+p.z*cy);

    cy=cos(a.z);sy=sin(a.z);p=(float3)(p.x*cy-p.y*sy,p.x*sy+p.y*cy,p.z);

    float3 repeat=(float3)(s[k+9],s[k+10],s[k+11]);int kind=(int)s[k];if((kind==3||kind==4||kind==7||kind==8||kind==9||kind==10||kind==11)&&any(repeat!=(float3)(0)))p=(float3)(mh_repeat_axis(p.x,repeat.x),mh_repeat_axis(p.y,repeat.y),mh_repeat_axis(p.z,repeat.z));

    float distance;

    if(kind==1){distance=s[k+15]!=0.0f?fabs(p.z):p.z;distance-=s[k+16];}

    else if(kind==3){distance=length(p)-s[k+12];if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    else if(kind==4){float3 size=(float3)(s[k+12],s[k+13],s[k+14]);if(s[k+15]!=0.0f){float box=fmax(fmax(fabs(p.x)-size.x*0.5f,-1.0e10f),fmax(fabs(p.y)-size.y*0.5f,fabs(p.z)-size.z*0.5f));distance=fabs(box);}else{float3 signedQ=fabs(p)-size*0.5f,q=fmax(signedQ,(float3)(0));distance=length(q)+(signedMode!=0?fmin(fmax(signedQ.x,fmax(signedQ.y,signedQ.z)),0.0f):0.0f)-s[k+17];}distance-=s[k+16];}

    else if(kind==5){float2 q=fmax(fabs(p.xy)-(float2)(s[k+12]*0.5f,s[k+13]*0.5f),(float2)(0));distance=length((float3)(q.x,q.y,p.z));}

    else if(kind==6){distance=fmax(fabs(p.z),length(p.xy)-s[k+12]);}

    else if(kind==7){float h=s[k+13],r=s[k+12],n=rsqrt(1.0f+r*r/(h*h));p.z-=h;distance=length(p.xy)*n+p.z*r/h*n;if(s[k+28]==0.0f)distance=fabs(distance);distance=fmax(-p.z-h,distance);if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    else if(kind==9){float pr=pow(2.0f,s[k+32]),pt=pow(2.0f,s[k+33]);float d1=pow(pow(p.x,pr)+pow(p.y,pr),1.0f/pr)-s[k+12];distance=pow(pow(d1,pt)+pow(p.z,pt),1.0f/pt)-s[k+31];if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    else if(kind==10){float angle=s[k+34]*M_PI_F/360.0f,t=s[k+35]*sin(angle);distance=fmax(fabs(p.z)-s[k+13]*0.5f,fmax(fabs(p.x)*cos(angle)+p.y*sin(angle),-p.y+t)-t);if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    else if(kind==11){float3 size=(float3)(s[k+12],s[k+13],s[k+14]);float k0=length(p/size),k1=length(p/(size*size));distance=k0*(k0-1.0f)/k1;if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    else{float radial=length(p.xy)-s[k+12];if(s[k+28]==0.0f)radial=fabs(radial);distance=fmax(fabs(p.z)-s[k+13]*0.5f,radial);if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}

    if(s[k+18]!=0.0f && (kind==3 || kind==4 || kind==7 || kind==8 || kind==9 || kind==11)){float3 maximum=(float3)(s[k+19],s[k+20],s[k+21]),minimum=(float3)(s[k+22],s[k+23],s[k+24]),q=fmax(p-maximum,minimum-p);distance=fmax(distance,fmax(q.x,fmax(q.y,q.z)));}

    return signedMode!=0?distance:fmax(distance,0.0f);

}

float mh_primitive_distance(float3 world,__constant float *s,int k){return mh_primitive_distance_mode(world,s,k,0);}

float mh_primitive_signed_distance(float3 world,__constant float *s,int k){return mh_primitive_distance_mode(world,s,k,1);}



#define MH_NODE_STRIDE 96

int mh_graph_count(__constant float *g){int n=(int)g[0];return n<0?min(-n,64):min(n,64);}


/* MH_ORBIT_INTERPRETER */
int mh_has_iteration_fog_mask(__constant float *g){for(int i=0;i<mh_graph_count(g);i++){int k=1+i*MH_NODE_STRIDE;if((int)g[k]==2&&g[k+6+29]!=0.0f)return 1;}return 0;}

int mh_iteration_fog_mask_allows(float3 point,__constant float *g,float threshold){for(int i=0;i<mh_graph_count(g);i++){int k=1+i*MH_NODE_STRIDE;if((int)g[k]==2&&g[k+6+29]!=0.0f){float d=mh_primitive_distance(point,g,k+6);return g[k+36]!=0.0f?d>threshold:d<=threshold;}}return 1;}

typedef struct { float4 z; float de; float r; float distance; int iters; int maxiter; float signedDistance; } MhSample;
// A single fused Jos field does not need the generic 64-node evaluation stack.
__attribute__((noinline)) MhSample mh_jos_v2_sample(float3 point,__constant float *g,float detail){
 const int k=1;__constant float*f=g+k+6;__constant float*p=g+(int)g[k+1];
 const float3 period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz;
 const float height=p[36],offset=p[37],zOffset=p[32]==41?0.0f:p[38],width=p[32]==41?p[38]:p[39],amplitude=p[32]==41?.2f:p[40];
 const float numerator=p[100];const float4 scale=vload4(0,p+132),translation=vload4(0,p+164);
 const float h=p[196],tweak=p[197],minDE=p[198],spheres=p[199];
 float4 z=(float4)(point,f[14]),lastZ=z,lastLastZ=z;float de=1;int it,maxiter=1;
 for(it=0;it<(int)f[3];it++){
  // In the default separation cell, two inversions form an analytic involution.
  // Both endpoints must stay inside the same cell: no wrap or branch transition.
  int involution=offset==0&&zOffset==0&&height==2&&numerator==1&&width!=0
   &&all(period==(float3)(2))&&all(lower==(float3)(-1,0,-1))
   &&all(scale==(float4)(1,-1,1,-1))&&all(translation==(float4)(0,2,0,0))&&z.w==0;
  float4 cycleStart=z;float cycleDE=de;
  int sameCell=involution&&z.x>=-1&&z.x<1&&z.z>=-1&&z.z<1&&z.y>=1&&z.y<2;
  lastLastZ=lastZ;lastZ=z;
  z.xyz-=period*floor((z.xyz-lower)/period);
  if(z.y>=height*(.5f+amplitude*sin(sign(offset)*M_PI_F*(z.x+offset*.5f)/width))){z.x=-z.x-offset;z.y=-z.y+height;z.z=-z.z-zOffset;}
  float m=numerator/dot(z,z);z*=m;de*=m;z*=scale;z+=translation;
  float radius=length(z);maxiter=0;
  if(radius>f[4])break;
  if(length(z-lastZ)/radius<.1f/f[4]||length(z-lastLastZ)/radius<.1f/f[4])break;
  if(sameCell&&(int)f[3]-it>=2&&z.x>=-1&&z.x<1&&z.z>=-1&&z.z<1&&z.y>=1&&z.y<2){
   z=cycleStart;de=cycleDE;it+=1;break;
  }
 }
 float r=length(z),d=0;
 if(de>0){float y=spheres!=0?fmin(z.y,h-z.y):z.y;d=fmin(y,tweak)/fmax(de,minDE);}
 return (MhSample){z,de,r,fmax(d,0.0f),it+1,maxiter,maxiter!=0?-detail:d};
}


// Single-field path, identical escape/cycle and signed distance policy to mh_eval_graph.
__attribute__((noinline)) MhSample mh_mandalay_variant_sample(float3 point,__constant float*g,float detail){
 const int k=1;__constant float*f=g+k+6;float4 z=(float4)(point,f[14]);float4 cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);
 float de=1,color=1;int it,maxiter=1,profile=(int)g[k+3];float4 lastZ=z,lastLastZ=z;MhOrbitState state=mh_orbit_state();
 for(it=0;it<(int)f[3];it++){lastLastZ=lastZ;lastZ=z;z=mh_mandalay_variant_step(z,g,k,&de,&color,cv,&state);float radius=length(z);if(radius>f[4]){maxiter=0;break;}if(profile==4){maxiter=0;if(length(z-lastZ)/radius<.1f/f[4]||length(z-lastLastZ)/radius<.1f/f[4])break;}}
 float r=length(z),d=0;if(de>0){if(profile==4){float rxy=length(z.xy);d=fmax(rxy-state.pkRadius,fabs(rxy*z.z)/r)/de;}else d=r/de;}
 float signedD=maxiter!=0?-detail:d;return (MhSample){z,de,r,fmax(d,0),it+1,maxiter,signedD};
}
// Piecewise derivative of the exact seven-step V3/V4 distance field.
// Jacobian columns are divided by DE; gd is grad(DE)/DE^2 to avoid overflow.
float3 mh_jos_axis_normal(float3 point,__constant float*g,float3 fallback){
 __constant float*f=g+7;__constant float*p=g+(int)g[2];
 float3 z=point,jx=(float3)(1,0,0),jy=(float3)(0,1,0),jz=(float3)(0,0,1),gd=(float3)(0);
 float de=1.0f;float4 box=vload4(0,p+4);float height=p[8];
 for(int it=0;it<(int)f[3];it++){
  if(p[9]==0){z.x+=box.x;z.y+=box.y;z.x=z.x-2*box.x*floor(z.x/2*box.x)-box.x;z.y=z.y-2*box.y*floor(z.y/2*box.y)-box.y;}
  z.z+=box.z-1;z.z=z.z-height*box.z*floor(z.z/height*box.z);z.z-=box.z-1;
  __constant float*t=p+32;
  if(z.z>=t[4]*(.5f+t[7]*sin(sign(t[5])*M_PI_F*(z.x+t[5]*.5f)/t[6]))){z.x=-z.x-t[5];z.z=-z.z+t[4];jx.xz=-jx.xz;jy.xz=-jy.xz;jz.xz=-jz.xz;}
  t=p+64;float sc=t[4],asc=fabs(sc);if(asc==0)return fallback;
  z*=sc;de*=asc;jx*=sign(sc);jy*=sign(sc);jz*=sign(sc);gd/=asc;
  float rr=dot(z,z),m=p[100]/rr;if(!(m>0)||!isfinite(m))return fallback;
  float3 dots=(float3)(dot(z,jx),dot(z,jy),dot(z,jz));
  gd=(gd-2*dots/rr)/m;
  jx-=z*(2*dots.x/rr);jy-=z*(2*dots.y/rr);jz-=z*(2*dots.z/rr);
  z*=m;de*=m;float3 mirror=vload4(0,p+132).xyz;
  z*=mirror;jx*=mirror;jy*=mirror;jz*=mirror;z+=vload4(0,p+164).xyz;
  if(length(z)>f[4])break;
 }
 __constant float*t=p+192;float side=t[8]!=0&&z.z>t[4]-z.z?-1.0f:1.0f;
 float q=(t[8]!=0?fmin(z.z,t[4]-z.z):z.z)+t[5];
 float3 dq=side*(float3)(jx.z,jy.z,jz.z);if(q>t[6]){q=t[6];dq=(float3)(0);}
 float3 gradient=de>=t[7]?dq-q*gd:dq*(de/t[7]);
 return all(isfinite(gradient))&&dot(gradient,gradient)>1e-30f?normalize(gradient):fallback;
}

// Normal of the first orbit branch boundary crossed by a refined ray bracket.
// Positive DE rescales Jacobian columns without changing boundary orientation.
float3 mh_jos_boundary_normal(float3 a,float3 b,__constant float*g,float3 fallback){
 __constant float*f=g+7;__constant float*p=g+(int)g[2];float3 outward=b-a;
 float3 jx=(float3)(1,0,0),jy=(float3)(0,1,0),jz=(float3)(0,0,1);
 float3 box=vload4(0,p+4).xyz;float height=p[8];
 for(int it=0;it<(int)f[3];it++){
  float3 ca=a,cb=b;float3 n=(float3)(0);
  if(p[9]==0){
   ca.xy+=box.xy;cb.xy+=box.xy;
   float2 ia=floor(ca.xy/2*box.xy),ib=floor(cb.xy/2*box.xy);
   if(ia.x!=ib.x)n=(float3)(jx.x,jy.x,jz.x);else if(ia.y!=ib.y)n=(float3)(jx.y,jy.y,jz.y);
   ca.xy=ca.xy-2*box.xy*ia-box.xy;cb.xy=cb.xy-2*box.xy*ib-box.xy;
  }
  ca.z+=box.z-1;cb.z+=box.z-1;
  float za=floor(ca.z/height*box.z),zb=floor(cb.z/height*box.z);
  if(dot(n,n)==0&&za!=zb)n=(float3)(jx.z,jy.z,jz.z);
  ca.z=ca.z-height*box.z*za-box.z+1;cb.z=cb.z-height*box.z*zb-box.z+1;
  if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}
  __constant float*t=p+32;float k=sign(t[5])*M_PI_F/t[6];
  int sa=ca.z>=t[4]*(.5f+t[7]*sin(k*(ca.x+t[5]*.5f)));
  int sb=cb.z>=t[4]*(.5f+t[7]*sin(k*(cb.x+t[5]*.5f)));
  if(sa!=sb){float slope=t[4]*t[7]*k*cos(k*(ca.x+t[5]*.5f));n=(float3)(jx.z-slope*jx.x,jy.z-slope*jy.x,jz.z-slope*jz.x);if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}}
  if(sa){ca.x=-ca.x-t[5];ca.z=-ca.z+t[4];jx.xz=-jx.xz;jy.xz=-jy.xz;jz.xz=-jz.xz;}
  if(sb){cb.x=-cb.x-t[5];cb.z=-cb.z+t[4];}
  float sc=p[68];ca*=sc;cb*=sc;jx*=sign(sc);jy*=sign(sc);jz*=sign(sc);
  float rr=dot(ca,ca),rb=dot(cb,cb);if(!(rr>0&&rb>0))return fallback;
  float3 dots=(float3)(dot(ca,jx),dot(ca,jy),dot(ca,jz));
  jx-=ca*(2*dots.x/rr);jy-=ca*(2*dots.y/rr);jz-=ca*(2*dots.z/rr);
  ca*=p[100]/rr;cb*=p[100]/rb;
  float3 mirror=vload4(0,p+132).xyz,offset=vload4(0,p+164).xyz;
  a=ca*mirror+offset;b=cb*mirror+offset;jx*=mirror;jy*=mirror;jz*=mirror;
  int ea=length(a)>f[4],eb=length(b)>f[4];
  if(ea!=eb){n=(float3)(dot(a,jx),dot(a,jy),dot(a,jz));if(dot(n,n)>0&&all(isfinite(n))){if(dot(n,outward)<0)n=-n;return normalize(n);}}
  if(ea||eb)break;
 }
 return fallback;
}

// A single custom Kleinian field can avoid the generic graph stack and dispatch.
__attribute__((noinline)) MhSample mh_lattice_kleinian_sample(float3 point,__constant float*g){
 const int k=1;__constant float*f=g+k+6;float4 z=(float4)(point,f[14]);float de=1;int it;
 MhOrbitState state=mh_orbit_state();
 for(it=0;it<(int)f[3];it++){z=g[k+5]==23.0f?mh_menger_v2_step(z,g,k,&de,&state):mh_lattice_kleinian_step(z,g,k,&de,&state);if(length(z)>f[4])break;}
 float d=isfinite(state.dist)?state.dist:1.0e20f;
 return (MhSample){z,de,length(z),fmax(d,0.0f),it+1,0,d};
}

// Mandelbulber 2.34: formula/opencl/mandelbox_fast.cl and menger_sponge.cl.

// Only the default unrotated Mandelbox Fast branch is exposed here.

float4 mh_official_step(float4 z,int kind,int iteration,__constant float *f,float *de,float *color,float4 constantPoint){

    if(kind>=6)return mh_polynomial_step(z,kind,iteration,f,de,constantPoint);

    if(kind==1){

        float4 ones=(float4)(1.0f);z=fabs(z+ones)-fabs(z-ones)-z;

        float r2=dot(z,z),min2=f[1]*f[1],fixed2=f[2]*f[2];

        if(r2<min2){float factor=fixed2/min2;z*=factor;*de*=factor;}

        else if(r2<fixed2){float factor=fixed2/r2;z*=factor;*de*=factor;}

        z*=f[0];*de=*de*fabs(f[0])+1.0f;

    }else if(kind==5){

        float limit=f[23],fold=f[24];

        if(fabs(z.x)>limit){z.x=(z.x>0.0f?fold:-fold)-z.x;*color+=f[25];}

        if(fabs(z.y)>limit){z.y=(z.y>0.0f?fold:-fold)-z.y;*color+=f[26];}

        if(fabs(z.z)>limit){z.z=(z.z>0.0f?fold:-fold)-z.z;*color+=f[27];}

        float r2=dot(z,z);z+=(float4)(f[15],f[16],f[17],f[18]);

        float min2=f[1]*f[1],fixed2=f[2]*f[2];

        if(r2<min2){float factor=fixed2/min2;z*=factor;*de*=factor;*color+=f[28];}

        else if(r2<fixed2){float factor=fixed2/r2;z*=factor;*de*=factor;*color+=f[29];}

        z-=(float4)(f[15],f[16],f[17],f[18]);

        z*=f[0];*de=*de*fabs(f[0])+1.0f;

    }else if(kind==2){

        z=fabs(z);

        if(z.x<z.y){float t=z.y;z.y=z.x;z.x=t;}

        if(z.x<z.z){float t=z.z;z.z=z.x;z.x=t;}

        if(z.y<z.z){float t=z.z;z.z=z.y;z.y=t;}

        z*=f[0];z.x-=2.0f;z.y-=2.0f;if(z.z>1.0f)z.z-=2.0f;

        *de*=f[0];

    }else if(kind==3){

        if(f[19]!=0.0f){

            if(z.x+z.y<0.0f){float t=-z.y;z.y=-z.x;z.x=t;}

            if(z.x+z.z<0.0f){float t=-z.z;z.z=-z.x;z.x=t;}

            if(z.y+z.z<0.0f){float t=-z.z;z.z=-z.y;z.y=t;}

        }

        if(f[20]!=0.0f){

            if(z.x-z.y<0.0f){float t=z.y;z.y=z.x;z.x=t;}

            if(z.x-z.z<0.0f){float t=z.z;z.z=z.x;z.x=t;}

            if(z.y-z.z<0.0f){float t=z.z;z.z=z.y;z.y=t;}

        }

        z*=f[0];

        if(iteration>=(int)f[21]&&iteration<(int)f[22])z-=(float4)(f[15],f[16],f[17],0.0f);

        *de*=fabs(f[0]);

    }else{

        if(z.x+z.y<0.0f){float t=z.x;z.x=-z.y;z.y=-t;}

        if(z.x+z.z<0.0f){float t=z.x;z.x=-z.z;z.z=-t;}

        if(z.y+z.z<0.0f){float t=z.z;z.z=-z.y;z.y=-t;}

        if(z.x+z.w<0.0f){float t=z.x;z.x=-z.w;z.w=-t;}

        if(z.y+z.w<0.0f){float t=z.y;z.y=-z.w;z.w=-t;}

        if(z.z+z.w<0.0f){float t=z.z;z.z=-z.w;z.w=-t;}

        z*=f[0];

        if(iteration>=(int)f[21]&&iteration<(int)f[22])z-=(float4)(f[15],f[16],f[17],f[18]);

        *de*=fabs(f[0]);

    }

    return z;

}

MhSample mh_base_field(float3 point,__constant float *c){float4 z=(float4)(point,c[14]);float4 cv=c[6]!=0?(float4)(c[7],c[8],c[9],0):z;cv*=(float4)(c[10],c[11],c[12],1);sExtendedAuxCl aux;aux.r=length(z);aux.DE=1;int it,maxiter=1;for(it=0;it<(int)c[3];it++){z=MandelbulbIteration(z,(__constant sFractalCl*)c,&aux);if(c[5]!=0)z+=cv;aux.r=length(z);if(aux.r>c[4]){maxiter=0;break;}}float d=aux.DE>0&&aux.r>1?0.5f*aux.r*native_log(aux.r)/aux.DE:0.0f;if(d<0)d=0;return (MhSample){z,aux.DE,aux.r,d,it+1,maxiter,maxiter!=0?-1.0e-6f:d};}

// GH rendering profile: exact forward differentiation of the official

// polynomial orbit, including c-pixel and four-dimensional rotations.

// Formula output/aux.DE remain the unmodified upstream calculation.

float4 mh_polynomial_tangent(float4 z,float4 v,float4 cp,int kind,int it,__constant float *f){

    if(kind==9||(kind==11&&f[46]!=0.0f))for(int a=0;a<4;a++)if(f[47+a]!=0.0f){v[a]*=z[a]<0.0f?-1.0f:1.0f;z[a]=fabs(z[a]);}

    float4 d;

    if(kind==6)d=(float4)(2.0f*(z.x*v.x-z.y*v.y-z.z*v.z),2.0f*(z.x*v.y+z.y*v.x),2.0f*(z.x*v.z+z.z*v.x),v.w);

    else if(kind==10||kind==11){float4 m=kind==10?(float4)(1,2,2,2):(float4)(f[31],f[32],f[33],f[34]);

        d=(float4)(2.0f*(m.x*z.x*v.x-z.y*v.y-z.z*v.z-z.w*v.w),

            2.0f*(z.x*v.y+z.y*v.x)-m.y*(z.w*v.z+z.z*v.w),

            2.0f*(z.x*v.z+z.z*v.x)-m.z*(z.y*v.w+z.w*v.y),

            2.0f*(z.x*v.w+z.w*v.x)-m.w*(z.z*v.y+z.y*v.z));}

    else {float4 q=kind==9?(float4)(f[40],f[41],f[42],f[43]):(float4)(1);

        d=(float4)(2.0f*(q.x*z.x*v.x-q.y*z.y*v.y-q.z*z.z*v.z-(kind==7?0.0f:q.w*z.w*v.w)),z.x*v.y+z.y*v.x,z.x*v.z+z.z*v.x,kind==9?z.x*v.w+z.w*v.x:v.w);

        if(kind==9)d.x+=cp.y*f[44];d*=(float4)(f[31],f[32],f[33],f[34]);if(kind==9)d.y+=cp.x*f[45];}

    if(kind==7&&f[53]!=0.0f){float w=d.w;d=(float4)(dot((float3)(f[62],f[63],f[64]),d.xyz),dot((float3)(f[65],f[66],f[67]),d.xyz),dot((float3)(f[68],f[69],f[70]),d.xyz),w);}

    else if(kind!=6&&kind!=10&&f[53]!=0.0f&&it>=(int)f[54]&&it<(int)f[55]){

        int axesA[6]={0,1,0,0,1,2},axesB[6]={1,2,2,3,3,3};

        for(int a=0;a<6;a++){float angle=f[56+a]*M_PI_180_F;if(angle==0.0f)continue;int aa=axesA[a],bb=axesB[a];float u=d[aa],v0=d[bb],co=native_cos(angle),si=native_sin(angle);d[aa]=u*co+v0*si;d[bb]=-u*si+v0*co;}}

    if(f[5]!=0.0f&&f[6]==0.0f)d+=cp*(float4)(f[10],f[11],f[12],f[80]);return d;

}

__kernel void polynomial_tangent_probe(__global const float *input,__constant float *config,__global float *output){

    int i=get_global_id(0),axis=(int)config[102];float4 v=(float4)(0);v[axis]=1.0f;

    float4 z=(float4)(input[i*5],input[i*5+1],input[i*5+2],input[i*5+3]);

    float4 d=mh_polynomial_tangent(z,v,v,(int)config[2],(int)config[97],config+7);

    output[i*4]=d.x;output[i*4+1]=d.y;output[i*4+2]=d.z;output[i*4+3]=d.w;

}

// Mandelbulber calculate_distance.cl Delta DE: freeze the center orbit's
// iteration count, evaluate six displaced orbits, and take the smaller
// one-sided radius difference on each axis before logarithmic DE.
float mh_stable_jacobian_norm(float4 a,float4 b,float4 c){float4 m=fmax(fabs(a),fmax(fabs(b),fabs(c)));float scale=fmax(fmax(m.x,m.y),fmax(m.z,m.w));if(scale==0||!isfinite(scale))return scale; a/=scale;b/=scale;c/=scale;return scale*sqrt(dot(a,a)+dot(b,b)+dot(c,c));}
// Scator's rational map has spatial poles. An escaped orbit near a pole is
// not a surface merely because its derivative makes the estimated DE tiny.
int mh_orbit_has_scator(__constant float *g,int k){
    int base=(int)g[k+1],count=(int)g[k+2];
    for(int n=0;n<count;n++){__constant float *p=g+base+n*32;if((int)p[0]==47&&p[1]!=0.0f)return 1;}
    return 0;
}
int mh_orbit_requires_delta(__constant float *g,int k){
    int base=(int)g[k+1],count=(int)g[k+2];
    for(int n=0;n<count;n++){__constant float *p=g+base+n*32;if(((int)p[0]==38||(int)p[0]==72||(int)p[0]==198||((int)p[0]==234&&p[17]!=0)||((int)p[0]==242&&p[4]!=0))&&p[1]!=0.0f)return 1;}
    return 0;
}
float mh_orbit_radius_fixed(float3 point,__constant float *f,__constant float *g,int k,int steps){
    float4 z=(float4)(point,f[14]);
    float4 cv=f[6]!=0.0f?(float4)(f[7],f[8],f[9],f[79]):z;
    cv*=(float4)(f[10],f[11],f[12],f[80]);
    float de=1.0f,color=1.0f;float4 seed=(float4)(0);float2 scaleState=(float2)(2.0f,0.0f);MhOrbitState orbitState=mh_orbit_state();
    for(int i=0;i<steps;i++)z=mh_orbit_step(z,g,k,i,&de,&color,cv,&seed,&scaleState,&orbitState);
    return length(z);
}
float mh_newton_delta_distance(float3 point,float r,float detail,int steps,__constant float *f,__constant float *g,int k){
    float delta=fmax(length(point)*1.0e-6f,detail*0.1f);
    float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);
    float3 dr=(float3)(
        fmin(fabs(mh_orbit_radius_fixed(point+dx,f,g,k,steps)-r),fabs(mh_orbit_radius_fixed(point-dx,f,g,k,steps)-r))/delta,
        fmin(fabs(mh_orbit_radius_fixed(point+dy,f,g,k,steps)-r),fabs(mh_orbit_radius_fixed(point-dy,f,g,k,steps)-r))/delta,
        fmin(fabs(mh_orbit_radius_fixed(point+dz,f,g,k,steps)-r),fabs(mh_orbit_radius_fixed(point-dz,f,g,k,steps)-r))/delta);
    float derivative=length(dr);
    if(!isfinite(r)||!isfinite(derivative)||derivative==0.0f)return 0.0f;
    return clamp(((g[(int)g[k+1]]==234||g[(int)g[k+1]]==242)&&g[k+3]==0?r:0.5f*r*log(r))/derivative,0.0f,5.0f);
}
// Interactive preview only: a tetrahedral finite difference needs four
// displaced orbits rather than the official six. The settled render always
// uses mh_newton_delta_distance above.
float mh_newton_fast_delta_distance(float3 point,float r,float detail,int steps,__constant float *f,__constant float *g,int k){
    float delta=fmax(length(point)*1.0e-6f,detail*0.1f);
    float a=mh_orbit_radius_fixed(point+(float3)(delta,delta,delta),f,g,k,steps);
    float b=mh_orbit_radius_fixed(point+(float3)(delta,-delta,-delta),f,g,k,steps);
    float c=mh_orbit_radius_fixed(point+(float3)(-delta,delta,-delta),f,g,k,steps);
    float e=mh_orbit_radius_fixed(point+(float3)(-delta,-delta,delta),f,g,k,steps);
    float3 dr=(float3)(a+b-c-e,a-b+c-e,a-b-c+e)/(4.0f*delta);
    float derivative=length(dr);
    if(!isfinite(r)||!isfinite(derivative)||derivative==0.0f)return 0.0f;
    return clamp(((g[(int)g[k+1]]==234||g[(int)g[k+1]]==242)&&g[k+3]==0?r:0.5f*r*log(r))/derivative,0.0f,5.0f);
}

/* MH_OFFICIAL_HYBRID */
__attribute__((noinline)) MhSample mh_eval_kleinian4d(float3 point,__constant float*g){
 __constant float*f=g+7;float4 z=(float4)(point,f[14]);float de=1;MhOrbitState state=mh_orbit_state();int it;
 for(it=0;it<(int)f[3];it++){z=mh_kleinian4d_step(z,g,1,it,&de,&state);if(length(z)>f[4])break;}
 float d=isfinite(state.dist)?state.dist:1.0e20f;
 return (MhSample){z,de,length(z),fmax(d,0.0f),it+1,0,d};
}
// AO-only estimate: orbit positions remain official; conservative derivative padding
// is excluded from the visibility metric, never from primary or shadow marching.
__attribute__((noinline)) float mh_kleinian4d_ao_distance(float3 point,__constant float*g){
 __constant float*f=g+7;float4 z=(float4)(point,f[14]);float de=1;MhOrbitState state=mh_orbit_state();
 for(int it=0;it<(int)f[3];it++){z=mh_kleinian4d_step_for_distance(z,g,1,it,&de,&state,1);if(length(z)>f[4])break;}
 return isfinite(state.dist)?clamp(state.dist,0.0f,5.0f):0.0f;
}
__attribute__((noinline)) MhSample mh_eval_graph(float3 point,__constant float *c,__constant float *g,float detail,int normalMode,int polynomialMethod){
    // Avoid the generic 64-node evaluation stack for a single exact 4D program.
    if(mh_graph_count(g)==1&&mh_kleinian4d_fast_layout(g,1))return mh_eval_kleinian4d(point,g);

    MhSample stack[64];int count=mh_graph_count(g);MhSample firstFractal=(MhSample){(float4)(point,0),1,length(point),1.0e20f,0,1,1.0e20f};int hasFractal=0;
    int detailInput=-1,detailNode=-1,detailBody=-1;float detailThickness=0.0f;
    if(count>0){int root=1+(count-1)*MH_NODE_STRIDE;if((int)g[root]==3&&(int)g[root+1]==2){int b=(int)g[root+3],bk=1+b*MH_NODE_STRIDE;if((int)g[bk]==6&&g[bk+3]!=0.0f){detailNode=b;detailInput=(int)g[bk+1];detailBody=(int)g[root+2];detailThickness=g[bk+2];}}}

    for(int i=0;i<count;i++){
        // Exact SUB bound, opt-in simple leaf cutters only. Preserve the
        // already evaluated first-fractal metadata; never skip an interior
        // main sample whose signed and unsigned distances disagree.
        if(i==detailInput&&hasFractal!=0&&detailBody<i&&stack[detailBody].signedDistance==stack[detailBody].distance&&stack[detailBody].signedDistance>detailThickness+detail){MhSample empty=stack[detailBody];empty.distance=1.0e20f;empty.signedDistance=1.0e20f;stack[detailNode]=empty;i=detailNode;continue;}

        int k=1+i*MH_NODE_STRIDE,type=(int)g[k];

        if(type==5){__constant float *f=g+k+6;float4 z=(float4)(point,f[14]);float4 cv=f[6]!=0?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);float de=1,color=1;int treeStable=mh_orbit_tree_fixed_point_safe(g,k);int pk4d=mh_kleinian4d_fast_layout(g,k);int profile=(int)g[k+3],it,maxiter=1,track=polynomialMethod==0&&mh_orbit_polynomial_tangent_supported(g,k),scatorGuard=track&&profile==5&&mh_orbit_has_scator(g,k);float4 lastZ=z,lastLastZ=z;float4 jx=(float4)(1,0,0,0),jy=(float4)(0,1,0,0),jz=(float4)(0,0,1,0);float4 cx=f[6]!=0?(float4)(0):(float4)(f[10],0,0,0),cy=f[6]!=0?(float4)(0):(float4)(0,f[11],0,0),cz=f[6]!=0?(float4)(0):(float4)(0,0,f[12],0);float4 aexionSeed=(float4)(0);float2 scaleState=(float2)(2.0f,0.0f);MhOrbitState orbitState=mh_orbit_state();for(it=0;it<(int)f[3];it++){float previousDE=de,previousColor=color,previousDistance=orbitState.dist;lastLastZ=lastZ;lastZ=z;if(track){jx=mh_orbit_tangent(z,jx,cv,cx,g,k,it);jy=mh_orbit_tangent(z,jy,cv,cy,g,k,it);jz=mh_orbit_tangent(z,jz,cv,cz,g,k,it);}z=pk4d?mh_kleinian4d_step(z,g,k,it,&de,&orbitState):g[k+5]==20.0f?mh_jos_v2_step(z,g,k,&de,&color,&orbitState):mh_orbit_step(z,g,k,it,&de,&color,cv,&aexionSeed,&scaleState,&orbitState);if(g[(int)g[k+1]]==234&&orbitState.hybridSelected>=3){z=(float4)(f[4]*10);de=1;it=0;maxiter=0;orbitState.customDistance=1;orbitState.dist=10;break;}if(g[(int)g[k+1]]==234&&any(isnan(z))){z=lastZ;break;}float radius=length(z);if(radius>f[4]||(scatorGuard&&!all(isfinite(z)))){maxiter=0;break;}if(treeStable&&all(z==lastZ)&&de==previousDE&&color==previousColor&&orbitState.dist==previousDistance){it=(int)f[3];break;}if(profile==3||profile==4){maxiter=0;if(length(z-lastZ)/radius<.1f/f[4]||length(z-lastLastZ)/radius<.1f/f[4])break;}}float r=length(z),d=0;
 if(profile==5){d=orbitState.logDistance!=0?(de>0&&r>1?.5f*r*log(r)/de:0):(isfinite(orbitState.dist)?orbitState.dist:1.0e20f);if(orbitState.logDistance==0)maxiter=0;}
 else if(de>0){if(profile==1)d=r>1?.5f*r*log(r)/de:0;else if(profile==3){float y=orbitState.josSpheres!=0?fmin(z.y,orbitState.josHeight-z.y):z.y;d=fmin(y,orbitState.josTweak)/fmax(de,orbitState.josMinDE);}else if(profile==4){float rxy=length(z.xy);d=fmax(rxy-orbitState.pkRadius,fabs(rxy*z.z)/r)/de;}else d=(profile==2?r-2:r)/de;}if(orbitState.customDistance!=0){d=orbitState.dist;maxiter=0;}if(track&&r>1){float bound=mh_stable_jacobian_norm(jx,jy,jz);if(bound>0&&isfinite(bound))d=fmin(d,0.5f*(r/bound)*log(r));}if((polynomialMethod==2||polynomialMethod==3||(g[(int)g[k+1]]==234&&g[(int)g[k+1]+17]!=0))&&mh_orbit_requires_delta(g,k)&&orbitState.customDistance==0)d=polynomialMethod!=3?mh_newton_delta_distance(point,r,detail,min(it+1,(int)f[3]),f,g,k):mh_newton_fast_delta_distance(point,r,detail,min(it+1,(int)f[3]),f,g,k);if(scatorGuard&&orbitState.logDistance!=0){
    if(normalMode!=0){float bound=mh_stable_jacobian_norm(jx,jy,jz);d=r>0&&bound>0&&isfinite(bound)?fmax(0.5f*(r/bound)*log(r/f[4]),0.0f):0.0f;}
    else d=maxiter!=0?0.0f:(isfinite(d)?fmax(d,detail*2.0f):detail*2.0f);
}float signedD=profile==5&&orbitState.logDistance==0?d:(maxiter!=0?-detail:d);d=fmax(d,0);stack[i]=(MhSample){z,de,r,d,it+1,maxiter,signedD};if(hasFractal==0){firstFractal=stack[i];hasFractal=1;}}
        else if(type==1||type==4){__constant float *f=g+k+6;float4 z=(float4)(point,f[14]);float4 cv=f[6]!=0?(float4)(f[7],f[8],f[9],0):z;cv*=(float4)(f[10],f[11],f[12],1);cv.w=(f[6]!=0?f[79]:z.w)*f[80];sExtendedAuxCl aux;aux.r=length(z);aux.DE=1;aux.color=1;int it,maxiter=1;int track=type==4&&(int)g[k+1]>=6&&polynomialMethod==0;float4 jx=(float4)(1,0,0,0),jy=(float4)(0,1,0,0),jz=(float4)(0,0,1,0);for(it=0;it<(int)f[3];it++){if(track){jx=mh_polynomial_tangent(z,jx,(float4)(1,0,0,0),(int)g[k+1],it,f);jy=mh_polynomial_tangent(z,jy,(float4)(0,1,0,0),(int)g[k+1],it,f);jz=mh_polynomial_tangent(z,jz,(float4)(0,0,1,0),(int)g[k+1],it,f);}if(type==1)z=MandelbulbIteration(z,(__constant sFractalCl*)f,&aux);else z=mh_official_step(z,(int)g[k+1],it,f,&aux.DE,&aux.color,(float4)(point,f[14]));if(f[5]!=0)z+=cv;aux.r=length(z);if(aux.r>f[4]){maxiter=0;break;}}float d=(type==1||(int)g[k+1]>=6)?(aux.DE>0&&aux.r>1?0.5f*aux.r*native_log(aux.r)/aux.DE:0.0f):(aux.DE>0?((int)g[k+1]!=1&&(int)g[k+1]!=5?aux.r-2.0f:aux.r)/aux.DE:0.0f);if(track&&aux.r>1.0f){float bound=sqrt(dot(jx,jx)+dot(jy,jy)+dot(jz,jz));if(bound>0.0f)d=fmin(d,0.5f*aux.r*native_log(aux.r)/bound);}if(d<0)d=0;stack[i]=(MhSample){z,aux.DE,aux.r,d,it+1,maxiter,maxiter!=0?-detail:d};if(hasFractal==0){firstFractal=stack[i];hasFractal=1;}}

        else if(type==2){float sd=mh_primitive_signed_distance(point,g,k+6),d=fmax(sd,0.0f);stack[i]=(MhSample){(float4)(point,0),1,length(point),d,1,0,sd};}

        else if(type==6){MhSample out=stack[(int)g[k+1]];if(g[k+2]>0.0f){out.distance=fmax(out.distance-g[k+2],0.0f);out.signedDistance-=g[k+2];}stack[i]=out;}
        else if(type==3){int ai=(int)g[k+2],bi=(int)g[k+3],op=(int)g[k+1];MhSample a=stack[ai],b=stack[bi],out=a;float d=a.distance,sd=a.signedDistance;int chooseA=1;

            if(op==0){d=fmax(a.distance,b.distance);sd=fmax(a.signedDistance,b.signedDistance);chooseA=a.distance>=b.distance;}

            else if(op==1){d=fmin(a.distance,b.distance);sd=fmin(a.signedDistance,b.signedDistance);chooseA=a.distance<=b.distance;if(g[k+4]!=0){d=mh_smooth_union(a.distance,b.distance,g[k+5]);sd=mh_smooth_union(a.signedDistance,b.signedDistance,g[k+5]);}}

            else if(op==2){sd=fmax(a.signedDistance,-b.signedDistance);d=fmax(sd,0.0f);chooseA=a.signedDistance>=-b.signedDistance;}

            else {sd=fmax(b.signedDistance,-a.signedDistance);d=fmax(sd,0.0f);chooseA=-a.signedDistance>b.signedDistance;}

            out=chooseA?a:b;out.distance=d;out.signedDistance=sd;stack[i]=out;

        }

    }

    MhSample result=count>0?stack[count-1]:(MhSample){(float4)(point,0),1,length(point),1.0e20f,0,1,1.0e20f};if(g[0]<0.0f){MhSample metadata=hasFractal!=0?firstFractal:mh_base_field(point,c);metadata.distance=result.distance;metadata.signedDistance=result.signedDistance;return metadata;}return result;

}



MhSample mh_field(float3 point, __constant float *c, __constant float *graph,float detail,int normalMode) { if(mh_graph_count(graph)==1&&graph[1]==5.0f&&graph[6]>=24.0f&&graph[6]<=28.0f)return mh_mandalay_variant_sample(point,graph,detail);if(mh_graph_count(graph)==1&&graph[1]==5.0f&&graph[6]==20.0f)return mh_jos_v2_sample(point,graph,detail);if(mh_graph_count(graph)==1&&graph[1]==5.0f&&(graph[6]==21.0f||graph[6]==22.0f||graph[6]==23.0f))return mh_lattice_kleinian_sample(point,graph);return mh_eval_graph(point,c,graph,detail,normalMode,1); }

MhSample mh_field_profile(float3 point,__constant float *c,__constant float *graph,float detail,int normalMode,int method){if(mh_graph_count(graph)==1&&graph[1]==5.0f&&graph[6]>=24.0f&&graph[6]<=28.0f)return mh_mandalay_variant_sample(point,graph,detail);if(mh_graph_count(graph)==1&&graph[1]==5.0f&&graph[6]==20.0f)return mh_jos_v2_sample(point,graph,detail);if(mh_graph_count(graph)==1&&graph[1]==5.0f&&(graph[6]==21.0f||graph[6]==22.0f||graph[6]==23.0f))return mh_lattice_kleinian_sample(point,graph);return mh_eval_graph(point,c,graph,detail,normalMode,method);}

// GH adaptation for discontinuous Mandelbox folds. The derivative rows

// follow the official unrotated XYZ box/sphere/scale/c-pixel iteration.

// When hit refinement brackets a jump, differentiate the fold boundary

// itself; the DE difference across that jump is not a surface gradient.

int mh_box_branch(float x,float limit){return x>limit?1:x< -limit?-1:0;}

float3 mh_mandelbox_fold_normal(float3 inside,float3 outside,__constant float *g,float3 fallback){

    int k=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;

    if((int)g[k]!=4||(int)g[k+1]!=5)return fallback;

    __constant float *f=g+k+6;

    if(f[24]==2.0f*f[23]||length(outside-inside)==0.0f)return fallback;

    float4 a=(float4)(inside,f[14]),b=(float4)(outside,f[14]);

    float4 ca=f[6]!=0.0f?(float4)(f[7],f[8],f[9],f[79]):a,cb=f[6]!=0.0f?ca:b;

    float4 multiplier=(float4)(f[10],f[11],f[12],f[80]);ca*=multiplier;cb*=multiplier;

    float3 j[4]={(float3)(1,0,0),(float3)(0,1,0),(float3)(0,0,1),(float3)(0)};

    for(int it=0;it<(int)f[3];it++){

        int axis=-1;float greatest=0.0f;

        for(int dim=0;dim<3;dim++)if(mh_box_branch(a[dim],f[23])!=mh_box_branch(b[dim],f[23])){

            float jl=length(j[dim]);float crossing=jl>0.0f?fabs(dot(j[dim],outside-inside))/jl:0.0f;

            if(crossing>greatest){greatest=crossing;axis=dim;}

        }

        if(axis>=0&&all(isfinite(j[axis]))){float3 n=normalize(j[axis]);return dot(n,outside-inside)<0.0f?-n:n;}

        for(int dim=0;dim<3;dim++)if(fabs(a[dim])>f[23]){a[dim]=(a[dim]>0.0f?f[24]:-f[24])-a[dim];j[dim]*=-1.0f;}

        float r2=dot(a,a),min2=f[1]*f[1],fixed2=f[2]*f[2];

        float4 shifted=a+(float4)(f[15],f[16],f[17],f[18]);

        if(r2<min2){float factor=fixed2/min2;a=shifted*factor;for(int dim=0;dim<4;dim++)j[dim]*=factor;}

        else if(r2<fixed2){float factor=fixed2/r2;float3 dr=a.x*j[0]+a.y*j[1]+a.z*j[2]+a.w*j[3];

            for(int dim=0;dim<4;dim++)j[dim]=j[dim]*factor-dr*(2.0f*factor*shifted[dim]/r2);a=shifted*factor;}

        else a=shifted;

        a-=(float4)(f[15],f[16],f[17],f[18]);a*=f[0];

        for(int dim=0;dim<4;dim++)j[dim]*=f[0];

        float de=1.0f,color=1.0f;b=mh_official_step(b,5,it,f,&de,&color,(float4)(outside,f[14]));

        if(f[5]!=0.0f){a+=ca;b+=cb;if(f[6]==0.0f){j[0]+=(float3)(f[10],0,0);j[1]+=(float3)(0,f[11],0);j[2]+=(float3)(0,0,f[12]);}}

        if(!all(isfinite(a))||!all(isfinite(b))||length(a)>f[4]||length(b)>f[4])break;

    }

    return fallback;

}



// Official normal_vector.cl SLOW_SHADING iteration-volume method.

// 11 samples/axis is the official .2 grid; reduced odd grids are offline diagnostic variants.

float3 mh_iteration_field_normal(float3 point,float delta,float threshold,__constant float *c,__constant float *g,int samples,float3 fallback) {

    int last=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE,type=(int)g[last];

    if(type!=1&&type!=4)return fallback;

    int maximum=(int)g[last+6+3];float3 result=(float3)(0);

    for(int ix=0;ix<samples;ix++)for(int iy=0;iy<samples;iy++)for(int iz=0;iz<samples;iz++){

        float3 offset=(float3)(-1.0f+2.0f*ix/(samples-1),-1.0f+2.0f*iy/(samples-1),-1.0f+2.0f*iz/(samples-1));

        MhSample orbit=mh_field(point+offset*delta,c,g,threshold,1);

        result+=offset*(float)(1+maximum-orbit.iters);

    }

    return dot(result,result)>1e-30f&&all(isfinite(result))?normalize(result):fallback;

}

float mh_normal_probe_distance(float3 point,__constant float *c,__constant float *g,float delta) {

    float d=mh_field(point,c,g,delta,1).distance;

    if(isinf(d))d=0;

    return clamp(d,0.0f,5.0f);

}

__kernel void field_normal_probe(__global const float *p,__constant float *c,__global float *o) {

    int i=(int)get_global_id(0);__constant float *g=c+15;

    int extra=15+mh_graph_size(g);

    float delta=c[extra];int samples=(int)c[extra+1];float3 point=(float3)(p[i*4],p[i*4+1],p[i*4+2]);

    float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);

    float3 normal=normalize((float3)(

        mh_normal_probe_distance(point+dx,c,g,delta)-mh_normal_probe_distance(point-dx,c,g,delta),

        mh_normal_probe_distance(point+dy,c,g,delta)-mh_normal_probe_distance(point-dy,c,g,delta),

        mh_normal_probe_distance(point+dz,c,g,delta)-mh_normal_probe_distance(point-dz,c,g,delta)));

    if(samples>0)normal=mh_iteration_field_normal(point,delta,delta,c,g,samples,normal);

    o[i*3]=normal.x;o[i*3+1]=normal.y;o[i*3+2]=normal.z;

}

__kernel void mask_probe(__global const float *p, __constant float *g, __global float *o) {

    size_t i=get_global_id(0);

    o[i]=(float)mh_iteration_fog_mask_allows((float3)(p[4*i],p[4*i+1],p[4*i+2]),g,1.0e-4f);

}

__kernel void field_probe(__global const float *p, __constant float *c, __global float *o) {

    size_t i = get_global_id(0);

    MhSample s = mh_field((float3)(p[4*i],p[4*i+1],p[4*i+2]),c,c+15,1.0e-6f,0);

    o[9*i]=s.z.x; o[9*i+1]=s.z.y; o[9*i+2]=s.z.z; o[9*i+3]=s.z.w;

    o[9*i+4]=s.de; o[9*i+5]=s.r; o[9*i+6]=s.distance; o[9*i+7]=s.iters; o[9*i+8]=s.maxiter;

}


