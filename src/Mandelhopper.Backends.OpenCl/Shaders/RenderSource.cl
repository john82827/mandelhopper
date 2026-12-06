

// calculate_distance.cl specialization: analytic, minN=1, iter threshold off.

int mh_scene_start(__constant float *c,int ts){return ts+54+(int)c[ts+53]*35+786+2112+70+551;}

float mh_base_distance(float3 p,__constant float *c,int ts,float detail,int normalMode) {

    float d=mh_field_profile(p,c,c+mh_scene_start(c,ts),detail,normalMode,(int)c[29]).distance;

    if(isinf(d)) d=0;

    if(d<0) d=0;

    if(d>5) d=5;

    return d;

}

float mh_base_distance_iters(float3 p,__constant float *c,int *iters,int ts,float detail,int normalMode) {

    MhSample s=mh_field_profile(p,c,c+mh_scene_start(c,ts),detail,normalMode,(int)c[29]);*iters=s.iters;float d=s.distance;if(isinf(d))d=0;if(d<0)d=0;if(d>5)d=5;return d;

}

float mh_threshold(float3 p,float3 eye,__global const float *cam,__constant float *c) {

    float span=cam[16]-cam[15];

    // Perspective uses official resolution*fov/detaiI; parallel uses fixed pixel footprint.

    float threshold=cam[17]!=0 ? length(p-eye)*(span/cam[12])/c[16]/c[20] : span/c[16]/c[20];

    if(cam[18]!=0.0f)threshold=cam[19];
    return cam[20]!=0.0f?clamp(threshold,cam[21],cam[22]):fmax(threshold,1e-6f);

}

float mh_advanced_march_step(float step,float threshold,__global const float *cam){
 if(cam[20]==0.0f)return step;
 step=clamp(step,cam[23],cam[24]);
 if(threshold>cam[23])step=clamp(step,cam[25]*threshold,cam[26]*threshold);
 return step;
}

float3 mh_rotate_x(float3 v,float a){float s=sin(a),co=cos(a);return (float3)(v.x,v.y*co-v.z*s,v.y*s+v.z*co);}

float3 mh_rotate_y(float3 v,float a){float s=sin(a),co=cos(a);return (float3)(v.x*co+v.z*s,v.y,-v.x*s+v.z*co);}

float3 mh_rotate_z(float3 v,float a){float s=sin(a),co=cos(a);return (float3)(v.x*co-v.y*s,v.x*s+v.y*co,v.z);}

float3 mh_background_rotation(float3 v,__constant float *c){v=mh_rotate_y(v,c[139]);v=mh_rotate_x(v,c[138]);return mh_rotate_z(v,c[137]);}

int mh_wrap(int value,int size){value%=size;return value<0?value+size:value;}

float3 mh_background_texel(__global const uchar *texture,int x,int y,__constant float *c){int width=(int)c[144],height=(int)c[145],i=(mh_wrap(x,width)+mh_wrap(y,height)*width)*3;return convert_float3((uchar3)(texture[i],texture[i+1],texture[i+2]))/256.0f;}

float3 mh_background_sample(__global const uchar *texture,float2 uv,__constant float *c){int width=(int)c[144],height=(int)c[145];uv-=floor(uv);float px=uv.x*width-0.5f,py=uv.y*height-0.5f;int x0=(int)floor(px),y0=(int)floor(py);float tx=px-floor(px),ty=py-floor(py);float3 a=mix(mh_background_texel(texture,x0,y0,c),mh_background_texel(texture,x0+1,y0,c),tx);float3 b=mix(mh_background_texel(texture,x0,y0+1,c),mh_background_texel(texture,x0+1,y0+1,c),tx);return mix(a,b,ty);}

// Official bicubic texture addressing repeats both axes. Normalize UV

// before sampling: the upstream +8 offsets are whole texture periods.

float3 mh_environment_texel(__global const uchar *texture,int x,int y,int width,int height){int i=(mh_wrap(x,width)+mh_wrap(y,height)*width)*3;return convert_float3((uchar3)(texture[i],texture[i+1],texture[i+2]))/256.0f;}

// Catmull-Rom form adapted from upstream bicubic_interpolation.cl, with

// the same periodic addressing and pixel coordinates as upstream.

float3 mh_cubic(float3 p0,float3 p1,float3 p2,float3 p3,float x){return p1+.5f*x*(p2-p0+x*(2.0f*p0-5.0f*p1+4.0f*p2-p3+x*(3.0f*(p1-p2)+p3-p0)));}

float3 mh_environment_sample(__global const uchar *texture,float2 uv,int width,int height){uv-=floor(uv);float px=uv.x*width,py=uv.y*height;int ix=(int)floor(px),iy=(int)floor(py);float rx=px-ix,ry=py-iy;float3 rows[4];for(int yy=0;yy<4;yy++){float3 p0=mh_environment_texel(texture,ix-1,iy+yy-1,width,height),p1=mh_environment_texel(texture,ix,iy+yy-1,width,height),p2=mh_environment_texel(texture,ix+1,iy+yy-1,width,height),p3=mh_environment_texel(texture,ix+2,iy+yy-1,width,height);rows[yy]=mh_cubic(p0,p1,p2,p3,rx);}return fmax(mh_cubic(rows[0],rows[1],rows[2],rows[3],ry),(float3)(0));}

float3 mh_auxiliary_texel(__global const uchar *texture,int offset,int x,int y,int width,int height){int i=(offset+mh_wrap(x,width)+mh_wrap(y,height)*width)*3;return convert_float3((uchar3)(texture[i],texture[i+1],texture[i+2]))/256.0f;}

float3 mh_auxiliary_sample(__global const uchar *texture,int offset,float2 uv,int width,int height){uv-=floor(uv);float px=uv.x*width,py=uv.y*height;int ix=(int)floor(px),iy=(int)floor(py);float rx=px-ix,ry=py-iy;float3 rows[4];for(int yy=0;yy<4;yy++){float3 p0=mh_auxiliary_texel(texture,offset,ix-1,iy+yy-1,width,height),p1=mh_auxiliary_texel(texture,offset,ix,iy+yy-1,width,height),p2=mh_auxiliary_texel(texture,offset,ix+1,iy+yy-1,width,height),p3=mh_auxiliary_texel(texture,offset,ix+2,iy+yy-1,width,height);rows[yy]=mh_cubic(p0,p1,p2,p3,rx);}return fmax(mh_cubic(rows[0],rows[1],rows[2],rows[3],ry),(float3)(0));}

int mh_texture_transform_start(__constant float *c,int ts){return ts+54+(int)c[ts+53]*35+786+2112;}

float2 mh_material_uv(float3 point,float3 normal,__constant float *c,int ts,int channel){int ms=mh_texture_transform_start(c,ts)+channel*10;

    float3 rotation=(float3)(c[ms+7],c[ms+8],c[ms+9]);point=mh_rotate_y(point,rotation.z);point=mh_rotate_x(point,rotation.y);point=mh_rotate_z(point,rotation.x);

    float3 center=(float3)(c[ms+1],c[ms+2],c[ms+3]),scale=(float3)(c[ms+4],c[ms+5],c[ms+6]);float2 uv=(float2)(0);int mapping=(int)c[ms];

    if(mapping==3)uv=(float2)(point.x/-scale.x-center.x,point.y/scale.y-center.y);

    else if(mapping==2){float a=fmod(atan2(point.y,point.x)+2.0f*M_PI_F,2.0f*M_PI_F);uv=(float2)(a/(2.0f*M_PI_F)/scale.x-center.x,-point.z/scale.y-center.y);}

    else if(mapping==0){float a=fmod(atan2(point.y,point.x)+2.0f*M_PI_F,2.0f*M_PI_F),b=-atan2(point.z,length(point.xy));uv=(float2)(a/(2.0f*M_PI_F)/scale.x-center.x,b/M_PI_F/scale.y-center.y);}

    else {point/=scale;point-=center;if(fabs(normal.x)>fabs(normal.y)&&fabs(normal.x)>fabs(normal.z))uv=normal.x>0?(float2)(point.y,-point.z):(float2)(-point.y,-point.z);else if(fabs(normal.y)>fabs(normal.z))uv=normal.y>0?(float2)(-point.x,-point.z):(float2)(point.x,-point.z);else uv=normal.z>0?(float2)(-point.x,point.y):(float2)(point.x,point.y);}

    return uv+.5f;

}

// Mandelbulber 2.34 perlin_noise.cl and shader_perlin_noise_for_shaders.cl.

float mh_perlin_fade(float t){return t*t*t*(t*(t*6.0f-15.0f)+10.0f);}

float mh_perlin_lerp(float t,float a,float b){return a+t*(b-a);}

float mh_perlin_grad(int hash,float x,float y,float z){int h=hash&15;float u=h<8?x:y;float v=h<4?y:(h==12||h==14?x:z);return ((h&1)==0?u:-u)+((h&2)==0?v:-v);}

int mh_perlin_perm(__constant float *c,int ps,int i){return (int)c[ps+16+(i&511)];}

float mh_perlin_noise3(float x,float y,float z,__constant float *c,int ps){int X=((int)floor(x))&255,Y=((int)floor(y))&255,Z=((int)floor(z))&255;x-=floor(x);y-=floor(y);z-=floor(z);float u=mh_perlin_fade(x),v=mh_perlin_fade(y),w=mh_perlin_fade(z);int A=mh_perlin_perm(c,ps,X)+Y,AA=mh_perlin_perm(c,ps,A)+Z,AB=mh_perlin_perm(c,ps,A+1)+Z,B=mh_perlin_perm(c,ps,X+1)+Y,BA=mh_perlin_perm(c,ps,B)+Z,BB=mh_perlin_perm(c,ps,B+1)+Z;return mh_perlin_lerp(w,mh_perlin_lerp(v,mh_perlin_lerp(u,mh_perlin_grad(mh_perlin_perm(c,ps,AA),x,y,z),mh_perlin_grad(mh_perlin_perm(c,ps,BA),x-1.0f,y,z)),mh_perlin_lerp(u,mh_perlin_grad(mh_perlin_perm(c,ps,AB),x,y-1.0f,z),mh_perlin_grad(mh_perlin_perm(c,ps,BB),x-1.0f,y-1.0f,z))),mh_perlin_lerp(v,mh_perlin_lerp(u,mh_perlin_grad(mh_perlin_perm(c,ps,AA+1),x,y,z-1.0f),mh_perlin_grad(mh_perlin_perm(c,ps,BA+1),x-1.0f,y,z-1.0f)),mh_perlin_lerp(u,mh_perlin_grad(mh_perlin_perm(c,ps,AB+1),x,y-1.0f,z-1.0f),mh_perlin_grad(mh_perlin_perm(c,ps,BB+1),x-1.0f,y-1.0f,z-1.0f))));}

float mh_perlin_value(float3 point,__constant float *c,int ps){if(c[ps]==0.0f)return 0.0f;point=mh_rotate_y(point,c[ps+10]);point=mh_rotate_x(point,c[ps+9]);point=mh_rotate_z(point,c[ps+8]);point/=(float3)(c[ps+2],c[ps+3],c[ps+4]);float3 shift=(float3)(c[ps+5],c[ps+6],c[ps+7]);int octaves=(int)c[ps+1];float result=0.0f,amp=1.0f,weight=0.0f;for(int i=0;i<octaves;i++){float3 sv=shift*((float)(octaves-i)/octaves+1.13f)*.597f;point-=sv*.2f;result+=mh_perlin_noise3(point.x-sv.x,point.y-sv.y,point.z-sv.z,c,ps)*amp;weight+=amp;point*=2.0f;amp*=.5f;}float value=result/weight*.5f+.5f+c[ps+11];if(c[ps+12]!=0.0f)value=fabs(value-.5f)*2.0f;return clamp(value,0.0f,1.0f);}

int mh_perlin_start(__constant float *c,int ts){return ts+54+(int)c[ts+53]*35+786;}

// Mandelbulber 2.34 displacement_map.cl: fixed +Z mapping normal,

// sampled height subtraction, then clamp the distance at zero. This

// RGB8 port follows displacement_map.cpp and reads the red channel.

float mh_apply_displacement(float distance,float3 point,__constant float *c,int ts,__global const uchar *texture){

    if(c[ts+36]!=0.0f){float2 uv=mh_material_uv(point,(float3)(0,0,1),c,ts,6);float bump=mh_environment_sample(texture,uv,(int)c[ts+37],(int)c[ts+38]).x;distance-=bump*c[ts+39];}int ps=mh_perlin_start(c,ts)+2*528;if(c[ps]!=0.0f&&c[ps+13]!=0.0f){float value=mh_perlin_value(point,c,ps);if(c[ps+15]!=0.0f)value=1.0f-value;distance-=value*c[ps+14];}return fmax(distance,0.0f);

}

float mh_distance(float3 point,__constant float *c,int ts,__global const uchar *texture,float detail,int normalMode){return mh_apply_displacement(mh_base_distance(point,c,ts,detail,normalMode),point,c,ts,texture);}

float mh_distance_iters(float3 point,__constant float *c,int *iters,int ts,__global const uchar *texture,float detail,int normalMode){return mh_apply_displacement(mh_base_distance_iters(point,c,iters,ts,detail,normalMode),point,c,ts,texture);}
// Purpose-specific policy. Unrecognized/composite/displaced fields retain their
// original AO evaluation. No scene serialization or GH parameter is changed.
float mh_ao_distance(float3 point,__constant float*c,int ts,__global const uchar*texture,float detail){
 __constant float*g=c+mh_scene_start(c,ts);
 int ps=mh_perlin_start(c,ts)+2*528;
 if(c[ts+36]==0.0f&&(c[ps]==0.0f||c[ps+13]==0.0f)&&mh_graph_count(g)==1&&mh_kleinian4d_fast_layout(g,1)&&g[(int)g[2]+96+5]>=0.0f)
  return mh_kleinian4d_ao_distance(point,g);
 return mh_distance(point,c,ts,texture,detail,0);
}

float3 mh_inverse_texture_rotation(float3 v,__constant float *c,int ms){v=mh_rotate_z(v,-c[ms+7]);v=mh_rotate_x(v,-c[ms+8]);return mh_rotate_y(v,-c[ms+9]);}

void mh_material_basis(float3 point,float3 normal,__constant float *c,int ts,float3 *texX,float3 *texY){int ms=mh_texture_transform_start(c,ts)+4*10;

    float3 rotation=(float3)(c[ms+7],c[ms+8],c[ms+9]);point=mh_rotate_y(point,rotation.z);point=mh_rotate_x(point,rotation.y);point=mh_rotate_z(point,rotation.x);int mapping=(int)c[ms];float3 x=(float3)(1,0,0),y=(float3)(0,-1,0);

    if(mapping==2){y=(float3)(0,0,1);x=cross(point,y);}

    else if(mapping==0){y=(float3)(0,0,-1);x=normalize(cross(y,point));y=cross(x,point);}

    else if(mapping==1){if(fabs(normal.x)>fabs(normal.y)&&fabs(normal.x)>fabs(normal.z)){x=normal.x>0?(float3)(0,-1,0):(float3)(0,1,0);y=(float3)(0,0,1);}else if(fabs(normal.y)>fabs(normal.z)){x=normal.y>0?(float3)(1,0,0):(float3)(-1,0,0);y=(float3)(0,0,1);}else{x=normal.z>0?(float3)(1,0,0):(float3)(-1,0,0);y=(float3)(0,-1,0);}}

    *texX=mh_inverse_texture_rotation(x,c,ms);*texY=mh_inverse_texture_rotation(y,c,ms);

}

float3 mh_normal_map(float3 point,float3 normal,float2 uv,__global const uchar *texture,__constant float *c,int ts){

    int width=(int)c[ts+27],height=(int)c[ts+28];float3 tn;

    if(c[ts+30]==0.0f){float3 p=mh_environment_sample(texture,uv,width,height);tn=(float3)(p.x*2.0f-1.0f,p.y*2.0f-1.0f,p.z);tn.x*=-c[ts+29];tn.y*=-c[ts+29];if(c[ts+31]!=0.0f)tn.y*=-1.0f;tn=normalize(tn);}

    else {float m[3][3];float2 q=uv-floor(uv);int px=(int)(q.x*width),py=(int)(q.y*height);for(int yy=0;yy<3;yy++)for(int xx=0;xx<3;xx++)m[xx][yy]=mh_environment_texel(texture,px+xx-1,py+yy-1,width,height).x;tn.x=c[ts+29]*(m[2][2]-m[0][2]+2.0f*(m[2][1]-m[0][1])+m[2][0]-m[0][0]);tn.y=c[ts+29]*(m[0][0]-m[0][2]+2.0f*(m[1][0]-m[1][2])+m[2][0]-m[2][2]);tn.z=1.0f;tn=normalize(tn);}

    float3 tx,ty;mh_material_basis(point,normal,c,ts,&tx,&ty);float3 t=cross(normal,tx),b=cross(normal,ty);if(length(t)<1e-15f||length(b)<1e-15f)return normal;t=normalize(t);b=normalize(b);return normalize(b*tn.x+t*tn.y+normal*tn.z);

}

float mh_reflectance(float3 normal,float3 incident,float n1,float n2){float n=n1/n2,cosI=-dot(normal,incident),sinT2=n*n*(1.0f-cosI*cosI);if(sinT2>1.0f)return 1.0f;float cosT=sqrt(fmax(1.0f-sinT2,0.0f)),r0=(n1*cosI-n2*cosT)/(n1*cosI+n2*cosT),rp=(n2*cosI-n1*cosT)/(n2*cosI+n1*cosT);return (r0*r0+rp*rp)*.5f;}

int mh_random_int(int *seed){int s=*seed;s=(s*0x5DEECE66DL+0xBL)&((1L<<48)-1);if(s<0)s=-s;return *seed=s;}

int mh_random(int max,int *seed){return mh_random_int(seed)%(max+1);}

// compute_fractal.cl calcModeColouring, using the formula connected to this FieldGraph.

float mh_color_index(float3 point,__constant float *c,int cs,int ts){

    __constant float *g=c+mh_scene_start(c,ts);

    __constant float *f=c;

    int formulaType=1,kind=0,programK=0;

    for(int node=0;node<mh_graph_count(g);node++){

        int k=1+node*MH_NODE_STRIDE,type=(int)g[k];

        if(type==1||type==4||type==5){f=g+k+6;formulaType=type;programK=k;kind=type==5?((int)g[k+4]==1?5:((int)g[k+4]==2?2:((int)g[k+4]==3?6:0))):(type==4?(int)g[k+1]:0);break;}

    }

    float4 z=(float4)(point.x,point.y,point.z,f[14]),point4=(float4)(point.x,point.y,point.z,f[14]),constantValue=f[6]!=0?(float4)(f[7],f[8],f[9],0):point4;constantValue*=(float4)(f[10],f[11],f[12],1);if(f!=c)constantValue.w=(f[6]!=0?f[79]:point4.w)*f[80];

    sExtendedAuxCl aux;aux.i=0;aux.c=point4;aux.const_c=point4;aux.old_z=z;aux.pos_neg=1.0f;aux.r=length(z);aux.DE=1.0f;aux.DE0=0.0f;aux.dist=1000.0f;aux.pseudoKleinianDE=1.0f;aux.actualScale=0.0f;aux.actualScaleA=0.0f;aux.color=1.0f;aux.colorHybrid=0.0f;aux.temp1000=1000.0f;

    float colorMin=1000.0f;int maximum=(int)f[3]*4;int pkTrap=formulaType==5&&c[cs+3]==0.0f&&c[cs+76]==0.0f&&mh_kleinian_surface_layout(g,programK)!=0;
    int boundedKleinianTrap=formulaType==5&&c[cs+3]==0.0f&&mh_kleinian_surface_layout(g,programK)>=2;float surfaceTrapMin=1000.0f;
    if(pkTrap)maximum=min(maximum,4);
    // This exact seven-op plane layout never writes auxiliary color. With only
    // initial values, bounded trap, constant aux color and value curves selected,
    // later orbit passes cannot affect any requested color channel.
    int extra=cs+76,planeStart=(int)g[programK+1];
    if(boundedKleinianTrap&&(int)g[programK+2]==7&&(int)g[planeStart]==157&&c[extra]!=0.0f
        &&c[extra+15]==0.0f&&c[extra+19]==0.0f&&c[extra+23]==0.0f&&c[extra+33]==0.0f)
        maximum=min(maximum,4);
    // Bounded representative orbit trap for exposed Mandalay/Kleinian layouts.
    // Match operations independently of fusion tags so finite gates retain the same coloring.
    // Explicit alternate coloring algorithms / Extra Coloring keep their full orbit policy.
    if(formulaType==5&&c[cs+3]==0.0f&&c[cs+76]==0.0f){int start=(int)g[programK+1],count=(int)g[programK+2];if((count==6&&g[start+0]==3.0f&&g[start+32]==43.0f&&g[start+64]==4.0f&&g[start+96]==5.0f&&g[start+128]==19.0f&&g[start+160]==10.0f)||(count==7&&g[start+0]==3.0f&&g[start+32]==1.0f&&g[start+64]==161.0f&&g[start+96]==4.0f&&g[start+128]==5.0f&&g[start+160]==19.0f&&g[start+192]==10.0f)||(count==4&&g[start+0]==162.0f&&g[start+32]==45.0f&&g[start+64]==25.0f&&g[start+96]==0.0f)||(count==4&&g[start+0]==100.0f&&g[start+32]==3.0f&&g[start+64]==45.0f&&g[start+96]==0.0f)||(count==5&&g[start+0]==44.0f&&g[start+32]==45.0f&&g[start+64]==5.0f&&g[start+96]==25.0f&&g[start+128]==0.0f))maximum=min(maximum,4);}

    if(formulaType==5){int start=(int)g[programK+1],count=(int)g[programK+2];for(int step=0;step<count;step++)if((int)g[start+step*32]==151&&g[start+step*32+1]!=0){maximum=1;break;}}
    // Official Surf is not formula 8 (Mandelbox): use its own bailout for coloring.
    int mandelboxColorBailout=kind==5;if(formulaType==5&&kind==5){int start=(int)g[programK+1],count=(int)g[programK+2];for(int step=0;step<count;step++)if((int)g[start+step*32]==107){mandelboxColorBailout=0;break;}}

    float4 aexionSeed=(float4)(0);float2 scaleState=(float2)(2.0f,0.0f);MhOrbitState orbitState=mh_orbit_state();orbitState.stableFoldColor=kind==6;for(int i=0;i<maximum;i++){aux.i=i;float4 previousZ=z;if(formulaType==1)z=MandelbulbIteration(z,(__constant sFractalCl*)f,&aux);else if(formulaType==5)z=mh_orbit_step(z,g,programK,i,&aux.DE,&aux.color,constantValue,&aexionSeed,&scaleState,&orbitState);else z=mh_official_step(z,kind,i,f,&aux.DE,&aux.color,point4);if(f[5]!=0)z+=constantValue;aux.r=length(z);float4 colorZ=z;if(c[cs+4]==0.0f)colorZ.w=0.0f;if(boundedKleinianTrap&&i<4)surfaceTrapMin=fmin(surfaceTrapMin,2.0f*(fabs(colorZ.x)+fabs(colorZ.y)+fabs(colorZ.z)));float len=0.0f;int algorithm=(int)c[cs+3];if(algorithm==0)len=pkTrap?2.0f*(fabs(colorZ.x)+fabs(colorZ.y)+fabs(colorZ.z)):length(colorZ);else if(algorithm==1)len=fabs(dot(point4,colorZ));else if(algorithm==2)len=fabs(length(colorZ-point4)-c[cs+5]);else if(algorithm==3){len=fmin(fmin(fabs(colorZ.x),fabs(colorZ.y)),fabs(colorZ.z));if(c[cs+4]!=0.0f)len=fmin(len,fabs(colorZ.w));}else len=fabs(dot((float4)(c[cs+6],c[cs+7],c[cs+8],c[cs+9]),colorZ));if(mandelboxColorBailout&&algorithm==0){
            if(aux.r>1.0e15f || (aux.r>0.0f&&length(z-previousZ)/aux.r<1.0e-15f))break;

        }else{

            colorMin=fmin(colorMin,len);if(aux.r>f[4])break;

        }}

    // Native repeated Menger V7: sample the orbit trap inside the same bounded
    // color window, rather than only the chaotic final point after all repeats.
    if((int)c[cs+3]==0&&orbitState.colorTrapMin<1000.0f)colorMin=orbitState.colorTrapMin;
    // Extra Coloring retains its complete auxiliary/radius/iteration orbit.
    // Only its selected standard Orbit Trap receives the bounded surface sample.
    if(boundedKleinianTrap)colorMin=surfaceTrapMin;
    int es=cs+76;if(c[es]<=0.0f){

        if(kind==5||kind==6)return aux.color*100.0f+aux.r*f[30]/1.0e13f+((int)c[cs+3]!=0?colorMin*1000.0f:0.0f);

        return colorMin*((kind==1||kind==2)?1000.0f:5000.0f);

    }

    float colorValue=c[es+1];

    if(c[es+2]!=0.0f){float3 initialPoint=aux.c.xyz;float initialValue=0.0f;if(c[es+3]!=0.0f)initialValue=length(initialPoint)*c[es+4];if(c[es+5]!=0.0f){float3 weighted=(c[es+6]!=0.0f?initialPoint:fabs(initialPoint))*(float3)(c[es+7],c[es+8],c[es+9]);initialValue+=weighted.x+weighted.y+weighted.z;}colorValue+=initialValue;}

    if(c[es+10]!=0.0f)colorValue+=colorMin*c[es+11];

    if(c[es+12]!=0.0f)colorValue+=aux.color*c[es+13]+aux.colorHybrid*c[es+14];

    if(c[es+15]!=0.0f){float radius=aux.r;if(c[es+18]!=0.0f)radius/=1.0e13f;if(c[es+17]!=0.0f)radius*=radius;colorValue+=radius*c[es+16];}

    if(c[es+19]!=0.0f){float radiusDe=aux.r;if(c[es+22]!=0.0f)radiusDe/=1.0e13f;if(c[es+21]!=0.0f)radiusDe*=radiusDe;radiusDe/=aux.DE;colorValue+=radiusDe*c[es+20];}

    if(c[es+23]!=0.0f){float3 axis=z.xyz;if(c[es+28]!=0.0f)axis/=1.0e13f;axis=(c[es+27]!=0.0f?axis:fabs(axis))*(float3)(c[es+24],c[es+25],c[es+26]);if(c[es+29]!=0.0f)axis.x*=axis.x;if(c[es+30]!=0.0f)axis.y*=axis.y;if(c[es+31]!=0.0f)axis.z*=axis.z;colorValue+=(axis.x+axis.y+axis.z)*(1.0f+c[es+32]*aux.i);}

    if(c[es+33]!=0.0f){int start=(int)c[es+34],used=aux.i-start;if(c[es+35]!=0.0f&&aux.i>start)colorValue+=c[es+36]*used;if(c[es+37]!=0.0f&&aux.i>=start)colorValue*=used*c[es+38]+1.0f;}

    if(c[es+39]!=0.0f){if(c[es+40]!=0.0f&&colorValue>c[es+43])colorValue+=(1.0f-1.0f/(1.0f+(colorValue-c[es+43])/c[es+42]))*c[es+41];if(c[es+44]!=0.0f&&colorValue>c[es+46]){float parab=colorValue-c[es+50];colorValue+=parab*parab*c[es+45];}if(c[es+47]!=0.0f&&colorValue>c[es+50])colorValue+=(0.5f-0.5f*cos((colorValue-c[es+50])*M_PI_F/(c[es+48]*2.0f)))*c[es+49];if(c[es+51]!=0.0f){colorValue/=c[es+52];colorValue=round(colorValue)*c[es+52];}}

    if(colorValue<c[es+53])colorValue=c[es+53];if(colorValue>c[es+54])colorValue=c[es+54];return colorValue*256.0f;

}

float4 mh_gradient_knot(__constant float*c,__global const float*cam,int base,int pointer,int index){return pointer<0?vload4(0,cam-pointer+1+index*4):vload4(0,c+base+2+index*4);}
float3 mh_gradient(__constant float *c,__global const float *cam,int cs,float position,float3 fallback){
 int b=cs+10;if(c[b]==0.0f)return fallback;int pointer=(int)c[b+1],count=pointer<0?(int)cam[-pointer]:pointer;if(count<1)return fallback;
 int index=0;while(index<count-1&&position>mh_gradient_knot(c,cam,b,pointer,index+1).w)index++;
 float4 a=mh_gradient_knot(c,cam,b,pointer,index);if(index==count-1)return a.xyz;
 float4 n=mh_gradient_knot(c,cam,b,pointer,index+1);float d=n.w>a.w?(position-a.w)/(n.w-a.w):0.0f;return mix(a.xyz,n.xyz,d);
}

float3 mh_gradient_point(float3 point,__constant float *c,__global const float *cam,int gs,int ts,float3 fallback){if(c[gs]==0.0f)return fallback;float nCol=fmod(fabs(mh_color_index(point,c,gs,ts)),248.0f*256.0f);float p=fmod(nCol/256.0f/10.0f*c[gs+1]+c[gs+2],1.0f);if(p<0.0f)p+=1.0f;return mh_gradient(c,cam,gs,p,fallback);}

float3 mh_gradient_value(float value,__constant float *c,__global const float *cam,int gs,float3 fallback){if(c[gs]==0.0f)return fallback;float p=fmod(value*c[gs+1]+c[gs+2],1.0f);if(p<0.0f)p+=1.0f;return mh_gradient(c,cam,gs,p,fallback);}

float mh_cloud_noise(float3 point,__constant float *c,int cs){int octaves=(int)c[cs+1];float3 shift=(float3)(c[cs+24],c[cs+25],c[cs+26])*(float)c[cs+29];float result=0.0f,amplitude=1.0f,weight=0.0f;float3 p=point/c[cs+4];for(int i=0;i<octaves;i++){float3 sv=shift*((float)(octaves-i)/(float)octaves+1.13f)*0.597f;p-=sv*0.2f;result+=mh_perlin_noise3(p.x-sv.x,p.y-sv.y,p.z-sv.z,c,cs+16)*amplitude;weight+=amplitude;p*=2.0f;amplitude*=0.5f;}return result/weight*0.5f+0.5f;}

void mh_cloud_opacity(float3 point,float distance,float detail,__constant float *c,int cs,__private float *opacity,__private float *distanceOut){float h=1.0f;float3 point2=point;float geometryDistance=0.0f;if(c[cs+17]!=0.0f){point2-= (float3)(c[cs+6],c[cs+7],c[cs+8]);point2=mh_rotate_y(point2,c[cs+11]);point2=mh_rotate_x(point2,c[cs+10]);point2=mh_rotate_z(point2,c[cs+9]);float z=point2.z/c[cs+5]*2.0f;h=clamp(1.0f/(pow(z,6.0f)+0.99f)-0.01f,0.0f,1.0f);geometryDistance=fmax(fabs(point2.z)-c[cs+5]*2.0f,0.0f)*c[cs+22];}if(c[cs+18]!=0.0f){float q=(distance-c[cs+19])/c[cs+20]*2.0f;h=clamp(1.0f/(pow(q,6.0f)+0.99f)-0.01f,0.0f,1.0f);geometryDistance=fmax(geometryDistance,fmax(fabs(distance-c[cs+19])-c[cs+20]*2.0f,0.0f)*c[cs+22]);}float cloudDistance=geometryDistance,density=0.0f;if(h>0.0f){float noise=mh_cloud_noise(point2,c,cs);cloudDistance=fabs(1.0f-noise-c[cs+3])*0.2f*c[cs+4]*c[cs+23];density=clamp(noise-1.0f+c[cs+3]*2.0f,0.0f,1.0f);if(c[cs+27]!=0.0f)density=0.5f*(1.0f+tanh((density-0.5f)*c[cs+28]));density*=c[cs+2]*h;}*opacity=density;*distanceOut=fmax(fmax(geometryDistance,cloudDistance),fmax(c[cs+4]*0.02f/c[cs+21],detail*5.0f/c[cs+21]));}        float mh_fog_shadow(float3 point,float3 lightDirection,float maxDistance,float threshold,float softRange,int penetrating,float stepScale,int maxSteps,__constant float *c,int textureStart,__global const uchar *displacementTexture){if(maxDistance<=threshold)return 1.0f;int stepLimit=maxSteps>0?min(maxSteps,(int)c[18]):(int)c[18];float maxSoft=0.0f,shadowTemp=1.0f,si=threshold,sstep=threshold;float3 sp=point+lightDirection*si;for(int sj=0;sj<stepLimit&&si<maxDistance;sj++){float sd=mh_distance(sp,c,textureStart,displacementTexture,threshold,0);if(softRange>0.0f){float angle=fmax((sd-threshold)/si,0.0f);if(sd<threshold)angle=0.0f;float soft=fmax(1.0f-angle/softRange,0.0f);if(penetrating!=0)soft*=(maxDistance-si)/maxDistance;maxSoft=fmax(maxSoft,soft);}if(sd<threshold){shadowTemp=penetrating!=0?fmax(shadowTemp-(maxDistance-si)/maxDistance,0.0f):0.0f;break;}sstep=fmax(sd*c[21]*stepScale,1e-6f);si+=sstep;sp+=lightDirection*sstep;}return softRange>0.0f?1.0f-maxSoft:shadowTemp;}

float3 mh_scatter_light(float3 light,float3 lightVector,float3 viewVector,__constant float *c,int scatteringStart){float cosine=clamp(dot(lightVector,viewVector),-1.0f,1.0f),blue=(1.0f+cosine*cosine)*c[scatteringStart],mieR=pow(cosine*0.5f+0.5f,15.0f)*c[scatteringStart+1],mieG=pow(cosine*0.5f+0.5f,10.0f)*c[scatteringStart+1];return light*(float3)(1.0f+5.0f*mieR,1.0f+0.2f*blue+mieG,1.0f+2.0f*blue);}

void mh_fog_lighting(float3 point,float threshold,float3 viewVector,__constant float *c,int textureStart,int scatteringStart,__global const uchar *auxiliaryTexture,__global const uchar *displacementTexture,__private int *randomSeed,__private float3 *totalLights,__private float3 *totalLightsWithShadows,__private float3 *totalLightsClouds,__private float3 *totalLightsCloudsWithShadows,float3 cloudNormal){*totalLights=(float3)(0);*totalLightsWithShadows=(float3)(0);*totalLightsClouds=(float3)(0);*totalLightsCloudsWithShadows=(float3)(0);if(c[90]!=0.0f&&c[97]>0.0f){float3 direction=normalize((float3)(c[91],c[92],c[93])),lightColor=mh_scatter_light((float3)(c[94],c[95],c[96])*c[97],direction,viewVector,c,scatteringStart);float maxDistance=c[122]!=0.0f?threshold*c[16]*c[20]:c[19];float shadow=1.0f;if(c[121]!=0.0f){shadow=mh_fog_shadow(point,direction,maxDistance,threshold,tan(c[123]*M_PI_F/180.0f),(int)c[122],c[scatteringStart+2],(int)c[scatteringStart+3],c,textureStart,displacementTexture);}*totalLights+=lightColor;*totalLightsWithShadows+=lightColor*shadow;float cloudShadow=shadow;if(c[scatteringStart+4]!=c[scatteringStart+2]||c[scatteringStart+5]!=c[scatteringStart+3])cloudShadow=mh_fog_shadow(point,direction,maxDistance,threshold,tan(c[123]*M_PI_F/180.0f),(int)c[122],c[scatteringStart+4],(int)c[scatteringStart+5],c,textureStart,displacementTexture);*totalLightsCloudsWithShadows+=lightColor*cloudShadow;*totalLightsClouds+=lightColor*clamp(-dot(direction,cloudNormal),0.0f,1.0f);}int count=(int)c[textureStart+53];for(int li=0;li<count;li++){int lk=textureStart+54+li*35;if(c[lk]==0.0f)continue;int type=(int)c[lk+1],samples=type==4?max((int)c[lk+34],1):1;float3 position=(float3)(c[lk+2],c[lk+3],c[lk+4]),target=(float3)(c[lk+5],c[lk+6],c[lk+7]),direction=normalize((float3)(c[lk+8],c[lk+9],c[lk+10])),right=(float3)(c[lk+11],c[lk+12],c[lk+13]),top=(float3)(c[lk+14],c[lk+15],c[lk+16]),color=(float3)(c[lk+17],c[lk+18],c[lk+19]);for(int sample=0;sample<samples;sample++){float3 source=position;if(type==4)source=mix(position,target,mh_random(10000,randomSeed)/10000.0f);float3 toLight=source-point;float distance=length(toLight);float3 lightDirection;if(type==0){lightDirection=direction;distance=c[lk+33]!=0.0f?threshold*c[16]*c[20]:c[19];}else{if(distance<1e-8f)continue;lightDirection=toLight/distance;}float intensity=0.0f;if(type==0)intensity=c[lk+20];else if(type==2){float cone=1.0f;if(dot(point-position,direction)>0.0f)cone=0.0f;else{float tip=c[lk+24]*0.5f,axis=length(cross(point-position,direction)),lengthFromLight=length(point-position),inner=lengthFromLight*c[lk+22],outer=lengthFromLight*c[lk+23];if(axis<tip+inner)cone=1.0f;else if(axis<tip+outer&&outer>inner)cone=(tip+outer-axis)/(outer-inner);else cone=0.0f;float denominator=tip+inner;cone*=denominator>1e-8f?(tip*tip)/(denominator*denominator):0.0f;}intensity=10.0f*c[lk+20]*cone;}else intensity=100.0f*c[lk+20]/pow(distance,c[lk+21]+1.0f)/6.0f;float3 textureColor=(float3)(1);if(type==3){float axiality=dot(lightDirection,direction),horizontal=c[lk+31],vertical=c[lk+32];if(axiality<=0.0f||horizontal<=0.0f||vertical<=0.0f)intensity=0.0f;else{float2 uv=(float2)(dot(right,lightDirection)/horizontal/axiality+0.5f,dot(top,lightDirection)/vertical/axiality+0.5f);if(c[lk+30]==0.0f&&(uv.x<=0.0f||uv.x>=1.0f||uv.y<=0.0f||uv.y>=1.0f))intensity=0.0f;else textureColor=mh_auxiliary_sample(auxiliaryTexture,(int)c[lk+27],uv,(int)c[lk+28],(int)c[lk+29]);}}if(intensity<=0.0f)continue;float3 light=mh_scatter_light(color*textureColor*(intensity/(float)samples),lightDirection,viewVector,c,scatteringStart);*totalLights+=light;*totalLightsClouds+=light*clamp(-dot(lightDirection,cloudNormal),0.0f,1.0f);float softRange=tan(c[lk+26]),shadow=1.0f;if(c[lk+25]!=0.0f)shadow=mh_fog_shadow(point,lightDirection,distance,threshold,softRange,(int)c[lk+33],c[scatteringStart+2],(int)c[scatteringStart+3],c,textureStart,displacementTexture);*totalLightsWithShadows+=light*shadow;float cloudShadow=shadow;if(c[lk+25]!=0.0f&&(c[scatteringStart+4]!=c[scatteringStart+2]||c[scatteringStart+5]!=c[scatteringStart+3]))cloudShadow=mh_fog_shadow(point,lightDirection,distance,threshold,softRange,(int)c[lk+33],c[scatteringStart+4],(int)c[scatteringStart+5],c,textureStart,displacementTexture);*totalLightsCloudsWithShadows+=light*cloudShadow;}}}

float3 mh_fog_ambient_occlusion(float3 point,float3 eye,float threshold,__global const float *cam,__constant float *c,int textureStart,__global const uchar *displacementTexture){if(c[127]==0.0f||c[128]!=1.0f)return (float3)(0);int count=(int)c[146];if(count<=0)return (float3)(0);float3 sum=(float3)(0);float end=length(point-eye)*((cam[14]-cam[13])/cam[12]);for(int i=0;i<count;i++){int k=147+i*6;float3 direction=(float3)(c[k],c[k+1],c[k+2]),mapColor=(float3)(c[k+3],c[k+4],c[k+5]);float visibility=1.0f,distance=threshold;for(float scan=threshold;scan<end&&distance>1e-8f;scan+=distance*2.0f){float3 samplePoint=point+direction*scan;int iterations=0;distance=mh_distance_iters(samplePoint,c,&iterations,textureStart,displacementTexture,threshold,0);if(!isfinite(distance))break;float opacity=0.0f;if(c[62]!=0.0f){opacity=(iterations-c[64])/c[3];if(iterations>c[65])opacity*=fmax(c[65]+1.0f-iterations,0.0f);opacity=fmax(opacity,0.0f);opacity=clamp(opacity*opacity*distance*2.0f*c[63],0.0f,1.0f);}visibility-=opacity*(end-scan)/end;float t=c[62]!=0.0f?mh_threshold(samplePoint,eye,cam,c):threshold;if(distance<t||visibility<0.0f){visibility=fmax(visibility-(end-scan)/end,0.0f);break;}}sum+=visibility*mapColor;}return sum/(float)count*c[129]*(float3)(c[132],c[133],c[134]);}        __kernel void render_fast(__global const float *cam,__constant float *c,__global const uchar *backgroundTexture,__global const uchar *environmentTexture,__global const uchar *colorTexture,__global const uchar *luminosityTexture,__global const uchar *diffusionTexture,__global const uchar *roughnessTexture,__global const uchar *normalMapTexture,__global const uchar *reflectanceTexture,__global const uchar *displacementTexture,__global const uchar *auxiliaryTexture,__global float *o) {

    int localIndex=(int)get_global_id(0), width=(int)c[15], height=(int)c[16];

    int x=localIndex%width,y=localIndex/width+(int)c[17];

    int randomSeed=x+y*width;
    int seedRounds=cam[36]!=0.0f?10:3;
    for(int round=0;round<seedRounds;round++)mh_random_int(&randomSeed);

    int envStart=147+(int)c[146]*6,textureStart=envStart+6,auxiliaryCountGlobal=(int)c[textureStart+53],colorStart=textureStart+54+auxiliaryCountGlobal*35,perlinStart=colorStart+786,cloudStart=textureStart+54+auxiliaryCountGlobal*35+786+2112+70;

    float3 eye=vload3(0,cam), f=vload3(1,cam), up=vload3(2,cam), right=vload3(3,cam);

    float sx=mix(cam[13],cam[14],(x+cam[37])/width);

    float sy=mix(cam[16],cam[15],(y+cam[37])/height);

    float3 start=eye, view;

    float scan;

    // Rhino's near plane defines the perspective frustum only. Starting

    // the march there makes Rhino's automatic clipping adjustment cut

    // through the fractal at particular zoom distances. Mandelbulber's

    // fast_engine.cl starts primary rays at the camera with scan=1e-10.

    if(cam[17]!=0) { view=normalize(f*cam[12]+right*sx+up*sy); scan=1e-10f; }

    else { start=eye+f*cam[12]+right*sx+up*sy; view=f; scan=1e-10f; }

    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.
    // Cap the pixel footprint for native V3/V4; Detail still scales accuracy.
    __constant float *accuracyGraph=c+mh_scene_start(c,textureStart);int josAxisAccuracy=mh_graph_count(accuracyGraph)==1&&accuracyGraph[21]==0.0f&&accuracyGraph[6]==21.0f&&mh_kleinian_surface_layout(accuracyGraph,1)==2;
    int kleinian4dAccuracy=mh_graph_count(accuracyGraph)==1&&mh_kleinian_continuation_layout(accuracyGraph,1)==4;
    float3 point=start; float step=0, dist=0, threshold=1e-6f; int found=0,iters=0;

    float3 fogAccum=(float3)(0); float fogTrans=1.0f;float lastCloudDistance=c[cloudStart]!=0.0f?c[cloudStart+4]:1.0f;

    int marchSteps=0;float3 hitInside=point,hitOutside=point;int hasHitOutside=0;

    for(int count=0;count<(int)c[18] && scan<c[19];count++) {marchSteps=count+1;

        point=start+view*scan;

        threshold=mh_threshold(point,eye,cam,c);if(josAxisAccuracy||kleinian4dAccuracy)threshold=fmin(threshold,7.8125e-5f/c[20]);if(cam[18]!=0.0f||cam[20]!=0.0f)threshold=mh_threshold(point,eye,cam,c);

        dist=mh_distance_iters(point,c,&iters,textureStart,displacementTexture,threshold,0);

        if(!isfinite(dist)) break;

        if(dist<threshold) { found=1;hitInside=point; break; }

        hitOutside=point;hasHitOutside=1;

        step=((c[cloudStart]!=0.0f?fmin(dist,lastCloudDistance):dist)-0.5f*threshold)*c[21];if(cam[36]!=0.0f||c[cloudStart]!=0.0f)step*=1.0f-mh_random(1000,&randomSeed)/10000.0f;

        step=mh_advanced_march_step(step,threshold,cam);
        float basicOpacity=0.0f,distanceOpacity=0.0f,iterationOpacity=0.0f;float3 basicColor=(float3)(c[44],c[45],c[46]),distanceColor=(float3)(0),iterationColor=(float3)(0);

        if(c[42]!=0.0f)basicOpacity=clamp(step/c[43],0.0f,1.0f);

        if(c[47]!=0.0f){float shifted=fabs(dist-c[61])+0.1f*c[61],temp=step*c[60]/(shifted*shifted+c[60]*c[60]);distanceOpacity=clamp(0.3f*c[48]*temp/(1.0f+c[48]*temp)-0.001f,0.0f,1.0f);float k=fmin(shifted/c[58],1.0f);distanceColor=(float3)(c[49],c[50],c[51])*(1.0f-k)+(float3)(c[52],c[53],c[54])*k;float k2=fmin(shifted/c[59]*k,1.0f);distanceColor=distanceColor*(1.0f-k2)+(float3)(c[55],c[56],c[57])*k2;}

        if(c[62]!=0.0f){iterationOpacity=(iters-c[64])/c[3];if(iters>c[65])iterationOpacity*=fmax(c[65]+1.0f-iters,0.0f);iterationOpacity=fmax(iterationOpacity,0.0f);iterationOpacity=clamp(iterationOpacity*iterationOpacity*step*c[63],0.0f,1.0f);__constant float *sceneMask=c+mh_scene_start(c,textureStart);if(mh_has_iteration_fog_mask(sceneMask)!=0&&mh_iteration_fog_mask_allows(point,sceneMask,threshold)==0)iterationOpacity=0.0f;float k=clamp((iters-c[64])/(c[66]-c[64]),0.0f,1.0f);iterationColor=(float3)(c[68],c[69],c[70])*(1.0f-k)+(float3)(c[71],c[72],c[73])*k;float k2=clamp((iters-c[66])/(c[67]-c[66]),0.0f,1.0f);iterationColor=iterationColor*(1.0f-k2)+(float3)(c[74],c[75],c[76])*k2;}

        int fastVolumetricFog=c[27]!=0.0f;float cloudDensity=0.0f,cloudDistance=c[cloudStart+4];if(c[cloudStart]!=0.0f)mh_cloud_opacity(point,dist,threshold,c,cloudStart,&cloudDensity,&cloudDistance);float cloudsOpacity=cloudDensity*step;float3 cloudNormal=(float3)(0);if(cloudDensity>0.0f&&!((int)c[cloudStart+16])){float delta=c[cloudStart+4]/pow(2.0f,c[cloudStart+1])*5.0f,ox,oy,oz,dummy;mh_cloud_opacity(point+(float3)(delta,0,0),dist,threshold,c,cloudStart,&ox,&dummy);mh_cloud_opacity(point+(float3)(0,delta,0),dist,threshold,c,cloudStart,&oy,&dummy);mh_cloud_opacity(point+(float3)(0,0,delta),dist,threshold,c,cloudStart,&oz,&dummy);cloudNormal=(float3)(ox-cloudDensity,oy-cloudDensity,oz-cloudDensity);if(length(cloudNormal)>0.0f)cloudNormal=normalize(cloudNormal);}if(c[cloudStart]!=0.0f)lastCloudDistance=cloudDistance;float3 volumeLights=(float3)(0),volumeLightsWithShadows=(float3)(0),volumeLightsClouds=(float3)(0),volumeLightsCloudsWithShadows=(float3)(0),volumeAO=(float3)(0);if(!fastVolumetricFog&&(iterationOpacity>0.0f||cloudsOpacity>0.0f||(basicOpacity>0.0f&&c[23]!=0.0f)||(distanceOpacity>0.0f&&c[24]!=0.0f)))mh_fog_lighting(point,threshold,normalize(eye-point),c,textureStart,cloudStart+544,auxiliaryTexture,displacementTexture,&randomSeed,&volumeLights,&volumeLightsWithShadows,&volumeLightsClouds,&volumeLightsCloudsWithShadows,cloudNormal);if(!fastVolumetricFog&&iterationOpacity>0.0f)volumeAO=mh_fog_ambient_occlusion(point,eye,threshold,cam,c,textureStart,displacementTexture);

        if(iterationOpacity>0.0f){float3 illumination=fastVolumetricFog?(float3)(1.0f):(c[26]!=0.0f?volumeLightsWithShadows:volumeLights)*c[25]+volumeAO;fogAccum+=fogTrans*iterationOpacity*iterationColor*illumination;fogTrans*=1.0f-iterationOpacity;}if(cloudsOpacity>0.0f){float3 selectedLight=fastVolumetricFog?(float3)(1.0f):(c[cloudStart+16]!=0.0f?volumeLightsCloudsWithShadows:volumeLightsClouds);float ambient=c[cloudStart+15];selectedLight=ambient*volumeLights+(1.0f-ambient)*selectedLight;float opacity=clamp(cloudsOpacity,0.0f,1.0f);fogAccum+=fogTrans*opacity*((selectedLight+volumeAO)*(float3)(c[cloudStart+12],c[cloudStart+13],c[cloudStart+14]));fogTrans*=1.0f-opacity;}if(distanceOpacity>0.0f){float3 illumination=(float3)(1.0f)+volumeAO;if(c[24]!=0.0f)illumination=volumeLightsWithShadows+volumeAO;fogAccum+=fogTrans*distanceOpacity*distanceColor*illumination;fogTrans*=1.0f-distanceOpacity;}if(basicOpacity>0.0f){float3 illumination=(float3)(1.0f)+volumeAO;if(c[23]!=0.0f)illumination=volumeLightsWithShadows+volumeAO;fogAccum+=fogTrans*basicOpacity*basicColor*illumination;fogTrans*=1.0f-basicOpacity;}                scan+=step;

    }

    if(found) {

        // Mandelbulber 2.34 ray_recursion.cl RayMarching: main-engine

        // search accuracy, 30 refinements, and positions recomputed from scan.

        float searchLimit=1.0f-0.001f*c[20];

        step*=0.5f;

        for(int j=0;j<(int)c[30];j++) {

            if(dist<threshold && dist>threshold*searchLimit) break;

            if(dist>threshold) scan+=step;

            else if(dist<threshold*searchLimit) scan-=step;

            float3 refinedPoint=start+view*scan;
            // Single precision eventually cannot represent a smaller move.
            // Re-evaluating the same orbit up to 30 times cannot refine it.
            if(all(refinedPoint==point))break;
            point=refinedPoint;

            dist=mh_distance(point,c,textureStart,displacementTexture,threshold,0);

            if(dist<threshold)hitInside=point;else if(dist>threshold){hitOutside=point;hasHitOutside=1;}

            step*=0.5f;

        }

    }

    float3 colour,aoBase;

    if(c[135]!=0){float2 uv=(float2)(0);if(c[136]==0.0f){float3 rv=mh_background_rotation(view,c);float alpha=fmod(-atan2(rv.y,rv.x)+3.5f*M_PI_F,2.0f*M_PI_F),beta=-atan2(rv.z,length(rv.xy));if(beta>.5f*M_PI_F)beta=.5f*M_PI_F-beta;if(beta<-.5f*M_PI_F)beta=-.5f*M_PI_F+beta;uv=(float2)(alpha/(2.0f*M_PI_F)/c[140]+c[142],(beta/M_PI_F+.5f)/c[141]+c[143]);}else if(c[136]==1.0f){float3 rv=mh_background_rotation(view,c);float alpha=atan2(rv.y,rv.x),beta=atan2(rv.z,length(rv.xy)),offset=0.0f;if(beta<0.0f){beta=-beta;alpha=M_PI_F-alpha;offset=.5f;}uv=(float2)(.25f+cos(alpha)*(1.0f-beta/(.5f*M_PI_F))*.25f+offset,.5f+sin(alpha)*(1.0f-beta/(.5f*M_PI_F))*.5f);}else{float3 localView=(float3)(dot(view,right),dot(view,f),dot(view,up));float3 rv=mh_background_rotation(localView,c);float vfov=(cam[16]-cam[15])/cam[12];if(fabs(rv.y)>1e-10f)uv=(float2)(rv.x/rv.y/vfov*height/width,-rv.z/rv.y/vfov);else uv=(float2)(rv.x>0.0f?1.0f:-1.0f,rv.z>0.0f?-1.0f:1.0f);uv=(float2)(uv.x/c[140]+.5f+c[142],uv.y/c[141]+.5f+c[143]);}colour=mh_background_sample(backgroundTexture,uv,c);}

    else if(c[101]!=0){float grad=view.z+1.0f;if(grad<1.0f)colour=(float3)(c[108],c[109],c[110])*(1.0f-grad)+(float3)(c[105],c[106],c[107])*grad;else{grad-=1.0f;colour=(float3)(c[105],c[106],c[107])*(1.0f-grad)+(float3)(c[102],c[103],c[104])*grad;}}

    else colour=(float3)(c[102],c[103],c[104]);

    aoBase=colour;

    colour=pow(colour*c[111],(float3)(1.0f/c[112]));

    if(c[90]!=0){float sky=-(dot(normalize(view),(float3)(c[91],c[92],c[93]))-1.0f)*360.0f/c[119];sky=1.0f/(1.0f+pow(sky,6.0f*c[120]))*c[118]*c[97];colour+=sky*(float3)(c[94],c[95],c[96]);}

    float alpha=c[113]; float depth=-1;

    if(found) {

        threshold=mh_threshold(point,eye,cam,c);if(josAxisAccuracy||kleinian4dAccuracy)threshold=fmin(threshold,7.8125e-5f/c[20]);if(cam[18]!=0.0f||cam[20]!=0.0f)threshold=mh_threshold(point,eye,cam,c);
        __constant float*pkGraph=c+mh_scene_start(c,textureStart);int pkSurface=mh_graph_count(pkGraph)==1&&mh_kleinian_surface_layout(pkGraph,1)!=0;


        int josSurface=pkSurface&&mh_kleinian_surface_layout(pkGraph,1)==2&&((int)pkGraph[(int)pkGraph[2]]==40||(int)pkGraph[(int)pkGraph[2]]==157);
        float delta=threshold*c[22];
        if(josSurface)delta=fmax(delta*4.0f,4.0f*1.192092896e-7f*fmax(1.0f,fmax(fabs(point.x),fmax(fabs(point.y),fabs(point.z)))));

        int axisNormal=josSurface&&pkGraph[6]==21.0f&&pkGraph[21]==0.0f&&pkGraph[(int)pkGraph[2]+69]==1.0f&&c[22]==1.0f&&c[28]==0.0f&&c[textureStart+36]==0.0f&&!(c[perlinStart+1056]!=0.0f&&c[perlinStart+1069]!=0.0f);
        float3 normal=axisNormal?mh_jos_axis_normal(point,pkGraph,(float3)(0)):(float3)(0);
        if(!axisNormal||dot(normal,normal)==0.0f){
        float3 dx=(float3)(delta,0,0),dy=(float3)(0,delta,0),dz=(float3)(0,0,delta);

        normal=normalize((float3)(mh_distance(point+dx,c,textureStart,displacementTexture,threshold,1)-mh_distance(point-dx,c,textureStart,displacementTexture,threshold,1),

            mh_distance(point+dy,c,textureStart,displacementTexture,threshold,1)-mh_distance(point-dy,c,textureStart,displacementTexture,threshold,1),mh_distance(point+dz,c,textureStart,displacementTexture,threshold,1)-mh_distance(point-dz,c,textureStart,displacementTexture,threshold,1)));

        if(pkSurface&&!all(isfinite(normal)))normal=-view;
        }

        // Only a substantially unresolved hit can be a fold cut; ordinary

        // converged surfaces keep the official six-distance normal.

        int displacementPerlin=perlinStart+1056;

        if(c[28]==0.0f&&c[textureStart+36]==0.0f&&!(c[displacementPerlin]!=0.0f&&c[displacementPerlin+13]!=0.0f)){

            if(hasHitOutside!=0&&fabs(dist-threshold)>0.05f*threshold)

                normal=axisNormal?mh_jos_boundary_normal(hitInside,hitOutside,pkGraph,normal):mh_mandelbox_fold_normal(hitInside,hitOutside,c+mh_scene_start(c,textureStart),normal);

        }

        float3 surfaceGradient=mh_gradient_point(point,c,cam,colorStart,textureStart,(float3)(1)),specularGradient=mh_gradient_point(point,c,cam,colorStart+131,textureStart,(float3)(1)),diffuseGradient=mh_gradient_point(point,c,cam,colorStart+262,textureStart,(float3)(1)),luminosityGradient=mh_gradient_point(point,c,cam,colorStart+393,textureStart,(float3)(0)),roughnessGradient=mh_gradient_point(point,c,cam,colorStart+524,textureStart,(float3)(1)),reflectanceGradient=mh_gradient_point(point,c,cam,colorStart+655,textureStart,(float3)(1));

        float2 roughUv=mh_material_uv(point,normal,c,textureStart,3);

        if(c[124]!=0){float rough=c[125];if(c[colorStart+524]!=0.0f)rough*=roughnessGradient.x;if(c[textureStart+22]!=0.0f){float3 rp=mh_environment_sample(roughnessTexture,roughUv,(int)c[textureStart+23],(int)c[textureStart+24]);float rv=(rp.x+rp.y+rp.z)/3.0f;rough*=rv*c[textureStart+25]+(1.0f-c[textureStart+25]);}normal.x+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal.x+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal.y+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal.y+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal.z+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal.z+=rough*(mh_random(20000,&randomSeed)/10000.0f-1.0f);normal=normalize(normal);}

        float2 normalUv=mh_material_uv(point,normal,c,textureStart,4);if(c[textureStart+26]!=0.0f)normal=mh_normal_map(point,normal,normalUv,normalMapTexture,c,textureStart);

        float3 ambientOcclusion=(float3)(0);

        // Preserve the official Fast AO sum; bound its visibility output to prevent

        // discontinuous DE (e.g. Mandelbox FV != 2*FL) from amplifying ambient light.

        if(c[127]!=0&&c[128]==0.0f){float aoTemp=0.0f,lastDist=1.0e20f;int aoQuality=(int)c[130];for(int ai=1;ai<aoQuality*aoQuality;ai++){float scanAO=ai*ai*threshold;float distAO=mh_ao_distance(point+normal*scanAO,c,textureStart,displacementTexture,threshold);if(distAO>lastDist*2.0f)distAO=lastDist*2.0f;lastDist=distAO;aoTemp+=1.0f/pow(2.0f,(float)ai)*(scanAO-c[131]*distAO)/threshold;}float ao=clamp(1.0f-0.2f*aoTemp,0.0f,1.0f);ambientOcclusion=ao*c[129]*(float3)(c[132],c[133],c[134]);}

        if(c[127]!=0&&c[128]==1.0f){int aoCount=(int)c[146];float3 aoSum=(float3)(0);float endAO=length(point-eye)*((cam[14]-cam[13])/cam[12]);for(int ai=0;ai<aoCount;ai++){int vk=147+ai*6;float3 aoDirection=(float3)(c[vk],c[vk+1],c[vk+2]),aoMapColor=(float3)(c[vk+3],c[vk+4],c[vk+5]);float shadowAO=1.0f,distAO=threshold;for(float ar=threshold;ar<endAO;ar+=distAO*2.0f){float3 pointAO=point+aoDirection*ar;int aoIters=0;distAO=mh_distance_iters(pointAO,c,&aoIters,textureStart,displacementTexture,threshold,0);if(!isfinite(distAO))break;float opacityAO=0.0f;if(c[62]!=0){opacityAO=(aoIters-c[64])/c[3];if(aoIters>c[65])opacityAO*=fmax(c[65]+1.0f-aoIters,0.0f);opacityAO=fmax(opacityAO,0.0f);opacityAO=clamp(opacityAO*opacityAO*distAO*2.0f*c[63],0.0f,1.0f);}shadowAO-=opacityAO*(endAO-ar)/endAO;float thresholdAO=c[62]!=0?mh_threshold(pointAO,eye,cam,c):threshold;if(distAO<thresholdAO||shadowAO<0.0f){shadowAO=fmax(shadowAO-(endAO-ar)/endAO,0.0f);break;}}aoSum+=shadowAO*aoMapColor;}ambientOcclusion=(aoSum/aoCount)*c[129]*(float3)(c[132],c[133],c[134]);}

        float3 light=(float3)(c[91],c[92],c[93]);

        float shade=fmax(dot(light,normal),0.0f);

        shade=1.0f-c[80]+shade*c[80];

        float baseSpec=fmax(dot(normal,normalize(light-view)),0.0f);float3 plastic=(float3)(0),metal=(float3)(0),diffuseTex=(float3)(1);float diffuse=1.0f;if(c[colorStart+262]!=0.0f)diffuse*=10.0f*(1.1f-(diffuseGradient.x+diffuseGradient.y+diffuseGradient.z)/3.0f);if(c[textureStart+18]!=0.0f){float2 diffuseUv=mh_material_uv(point,normal,c,textureStart,2);diffuseTex=mh_environment_sample(diffusionTexture,diffuseUv,(int)c[textureStart+19],(int)c[textureStart+20]);diffuse*=10.0f*(1.1f-c[textureStart+21]*(diffuseTex.x+diffuseTex.y+diffuseTex.z)/3.0f);diffuse=fmax(diffuse,1e-6f);}

        if(c[81]!=0){float s=fmin(pow(baseSpec,30.0f/c[83]/diffuse)/diffuse,15.0f)*c[82];plastic=s*(float3)(c[84],c[85],c[86])*specularGradient;}

        if(c[87]!=0){float s=fmin(pow(baseSpec,30.0f/c[89]/diffuse)/diffuse,15.0f);if(c[126]>0.0f)s*=1.0f+mh_random(1000,&randomSeed)/1000.0f*c[126];s*=c[88];metal=s*(float3)(c[77],c[78],c[79])*specularGradient;}

        float3 lightColor=(float3)(c[94],c[95],c[96]);float intensity=c[90]!=0?c[97]:0.0f;float perlin=mh_perlin_value(point,c,perlinStart);float3 surface=c[colorStart]!=0.0f?surfaceGradient:(float3)(c[77],c[78],c[79]);

        if(c[perlinStart]!=0.0f&&c[perlinStart+13]!=0.0f){float pv=c[perlinStart+15]!=0.0f?1.0f-perlin:perlin;float3 pc=mh_gradient_value(pv,c,cam,colorStart,(float3)(pv));surface=pc*c[perlinStart+14]+(float3)(1.0f-c[perlinStart+14]);}

        else if(c[textureStart]!=0.0f){float2 colorUv=mh_material_uv(point,normal,c,textureStart,0);float3 tex=mh_environment_sample(colorTexture,colorUv,(int)c[textureStart+1],(int)c[textureStart+2]);surface*=tex*c[textureStart+3]+(1.0f-c[textureStart+3]);}

        aoBase=surface;

        float shadow=1.0f;

        // A zero direct-light contribution cannot be affected by shadow visibility.
        // This leaves all material, ambient, emissive and auxiliary terms intact.
        float3 directLight=(surface*shade+plastic+metal)*intensity*lightColor;
        if(c[121]!=0&&intensity>0.0f&&any(directLight!=(float3)(0))){float maxDistance=c[122]!=0?threshold*c[16]*c[20]:c[19],softRange=tan(c[123]*M_PI_F/180.0f),maxSoft=0.0f,shadowTemp=1.0f,si=threshold,sstep=threshold;if(c[cloudStart+550]>0.0f)maxDistance=fmin(maxDistance,c[cloudStart+550]);float3 sp=point+light*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));for(int sj=0;sj<(int)c[18]&&si<maxDistance;sj++){float sd=mh_distance(sp,c,textureStart,displacementTexture,threshold,0);if(softRange>0.0f){float angle=fmax((sd-threshold)/si,0.0f);if(sd<threshold)angle=0.0f;float soft=fmax(1.0f-angle/softRange,0.0f);if(c[122]!=0)soft*=(maxDistance-si)/maxDistance;maxSoft=fmax(maxSoft,soft);}if(sd<threshold){if(c[122]!=0)shadowTemp=fmax(shadowTemp-(maxDistance-si)/maxDistance,0.0f);else shadowTemp=0.0f;break;}sstep=fmax(sd*c[21],1e-6f);si+=sstep;sp+=light*sstep;}shadow=softRange>0.0f?1.0f-maxSoft:shadowTemp;}

        int lumPerlin=perlinStart+528;float3 luminosity=c[colorStart+393]!=0.0f?c[114]*luminosityGradient:c[114]*(float3)(c[115],c[116],c[117]);if(c[textureStart+4]!=0.0f){float2 lumUv=mh_material_uv(point,normal,c,textureStart,1);luminosity+=mh_environment_sample(luminosityTexture,lumUv,(int)c[textureStart+5],(int)c[textureStart+6])*c[textureStart+7];}if(c[lumPerlin]!=0.0f&&c[lumPerlin+13]!=0.0f){float lp=mh_perlin_value(point,c,lumPerlin);float pv=c[lumPerlin+15]!=0.0f?1.0f-lp:lp;if(c[colorStart+393]!=0.0f)luminosity+=mh_gradient_value(pv,c,cam,colorStart+393,(float3)(pv))*c[lumPerlin+14];else luminosity*=pv*c[lumPerlin+14];}colour=surface*((float3)(c[98],c[99],c[100])+ambientOcclusion)+directLight*shadow+luminosity;

        // Official shader_light_shading.cl subset for directional, point,

        // conical, projection and beam lights. Each source keeps its color,

        // decay, projection/cone data and shadow march.

        int auxiliaryCount=(int)c[textureStart+53];for(int li=0;li<auxiliaryCount;li++){int lk=textureStart+54+li*35;if(c[lk]==0.0f)continue;int lightType=(int)c[lk+1],beamSamples=lightType==4?max((int)c[lk+34],1):1;float3 lightPosition=(float3)(c[lk+2],c[lk+3],c[lk+4]),lightTarget=(float3)(c[lk+5],c[lk+6],c[lk+7]),auxDirection=(float3)(c[lk+8],c[lk+9],c[lk+10]),auxRight=(float3)(c[lk+11],c[lk+12],c[lk+13]),auxTop=(float3)(c[lk+14],c[lk+15],c[lk+16]),auxColor=(float3)(c[lk+17],c[lk+18],c[lk+19]);for(int beamSample=0;beamSample<beamSamples;beamSample++){float3 lightSource=lightPosition;if(lightType==4)lightSource=mix(lightPosition,lightTarget,mh_random(10000,&randomSeed)/10000.0f);float3 toLight=lightSource-point;float lightDistance=length(toLight);float3 auxLight;if(lightType==0){auxLight=auxDirection;lightDistance=c[lk+33]!=0.0f?threshold*c[16]*c[20]:c[19];}else{if(lightDistance<1e-8f)continue;auxLight=toLight/lightDistance;}float auxIntensity=0.0f;if(lightType==0)auxIntensity=c[lk+20];else if(lightType==2){float coneIntensity=1.0f;if(dot(point-lightPosition,auxDirection)>0.0f)coneIntensity=0.0f;else{float tipSize=c[lk+24]*.5f,distanceToAxis=length(cross(point-lightPosition,auxDirection)),cone=length(point-lightPosition),cone1=cone*c[lk+22],cone2=cone*c[lk+23];if(distanceToAxis<tipSize+cone1)coneIntensity=1.0f;else if(distanceToAxis<tipSize+cone2&&cone2>cone1)coneIntensity=(tipSize+cone2-distanceToAxis)/(cone2-cone1);else coneIntensity=0.0f;float denominator=tipSize+cone1;coneIntensity*=denominator>1e-8f?(tipSize*tipSize)/(denominator*denominator):0.0f;}auxIntensity=10.0f*c[lk+20]*coneIntensity;}else auxIntensity=100.0f*c[lk+20]/pow(lightDistance,c[lk+21]+1.0f)/6.0f;float3 projectionColor=(float3)(1);if(lightType==3){float axiality=dot(auxLight,auxDirection),hr=c[lk+31],vr=c[lk+32];if(axiality<=0.0f||hr<=0.0f||vr<=0.0f)auxIntensity=0.0f;else{float2 puv=(float2)(dot(auxRight,auxLight)/hr/axiality+.5f,dot(auxTop,auxLight)/vr/axiality+.5f);if(c[lk+30]==0.0f&&(puv.x<=0.0f||puv.x>=1.0f||puv.y<=0.0f||puv.y>=1.0f))auxIntensity=0.0f;else projectionColor=mh_auxiliary_sample(auxiliaryTexture,(int)c[lk+27],puv,(int)c[lk+28],(int)c[lk+29]);}}if(auxIntensity<=0.0f)continue;float auxShade=1.0f-c[80]+fmax(dot(auxLight,normal),0.0f)*c[80],auxBaseSpec=fmax(dot(normal,normalize(auxLight-view)),0.0f);float3 auxPlastic=(float3)(0),auxMetal=(float3)(0);if(c[81]!=0){float s=fmin(pow(auxBaseSpec,30.0f/c[83]/diffuse)/diffuse,15.0f)*c[82];auxPlastic=s*(float3)(c[84],c[85],c[86])*specularGradient;}if(c[87]!=0){float s=fmin(pow(auxBaseSpec,30.0f/c[89]/diffuse)/diffuse,15.0f);if(c[126]>0.0f)s*=1.0f+mh_random(1000,&randomSeed)/1000.0f*c[126];auxMetal=s*(float3)(c[77],c[78],c[79])*c[88]*specularGradient;}float auxShadow=1.0f;if(c[lk+25]!=0.0f){float softRange=tan(c[lk+26]),maxSoft=0.0f,si=threshold,sstep=threshold;float3 sp=point+auxLight*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));for(int sj=0;sj<(int)c[18]&&si<lightDistance;sj++){float sd=mh_distance(sp,c,textureStart,displacementTexture,threshold,0);if(softRange>0.0f){float angle=fmax((sd-threshold)/si,0.0f);if(sd<threshold)angle=0.0f;float soft=fmax(1.0f-angle/softRange,0.0f);if(c[lk+33]!=0.0f)soft*=(lightDistance-si)/lightDistance;maxSoft=fmax(maxSoft,soft);}if(sd<threshold){auxShadow=c[lk+33]!=0.0f?fmax(1.0f-(lightDistance-si)/lightDistance,0.0f):0.0f;break;}sstep=fmax(sd*c[21],1e-6f);si+=sstep;sp+=auxLight*sstep;}if(softRange>0.0f)auxShadow=1.0f-maxSoft;}float cappedShade=fmin(auxShade*auxIntensity,500.0f);colour+=(surface*cappedShade+(auxPlastic+auxMetal)*auxIntensity)*auxColor*projectionColor*auxShadow/(float)beamSamples;}}

        if(c[envStart]!=0.0f&&c[envStart+3]!=0.0f){float dotp=-dot(view,normal);float3 reflected=normal*2.0f*dotp+view;float alphaTexture=-atan2(reflected.y,reflected.x)+M_PI_F,betaTexture=-atan2(reflected.z,length(reflected.xy));if(betaTexture>.5f*M_PI_F)betaTexture=.5f*M_PI_F-betaTexture;if(betaTexture<-.5f*M_PI_F)betaTexture=-.5f*M_PI_F+betaTexture;float reflectance=1.0f;if(c[envStart+4]!=0.0f)reflectance=clamp(mh_reflectance(normal,view,1.0f,c[envStart+5]),0.0f,1.0f);float2 uv=(float2)(alphaTexture/(2.0f*M_PI_F)+8.25f,betaTexture/M_PI_F+.5f+8.0f);float3 env=mh_environment_sample(environmentTexture,uv,(int)c[envStart+1],(int)c[envStart+2]);if(c[textureStart+18]!=0.0f)env*=diffuseTex*c[textureStart+21]+(1.0f-c[textureStart+21]);if(c[textureStart+32]!=0.0f){float2 reflectUv=mh_material_uv(point,normal,c,textureStart,5);float3 rt=mh_environment_sample(reflectanceTexture,reflectUv,(int)c[textureStart+33],(int)c[textureStart+34]);env*=rt*c[textureStart+35]+(1.0f-c[textureStart+35]);}int reflectPerlin=perlinStart+3*528;float3 perlinReflect=(float3)(1);if(c[reflectPerlin]!=0.0f&&c[reflectPerlin+13]!=0.0f){float rp=mh_perlin_value(point,c,reflectPerlin);float pv=c[reflectPerlin+15]!=0.0f?1.0f-rp:rp;perlinReflect=mh_gradient_value(pv,c,cam,colorStart+655,(float3)(pv));perlinReflect=perlinReflect*c[reflectPerlin+14]+(float3)(1.0f-c[reflectPerlin+14]);}colour+=env*reflectance*c[envStart+3]*reflectanceGradient*perlinReflect;}

        // Invalid normals are explicit diagnostic magenta, not silently reoriented.

        if(!all(isfinite(normal))) colour=(float3)(1,0,1);

        alpha=1.0f; depth=dot(point-start,view);

    }

    if(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f){colour=fogAccum+fogTrans*colour;alpha=1.0f-(fogTrans*(1.0f-alpha));}

    // shader_volumetric.cpp glow plus cImage::CalculatePixel adjustment order.

    if(c[textureStart+45]!=0.0f){float glow=clamp((float)marchSteps*c[textureStart+46]/512.0f*c[21],0.0f,1.0f);colour+=mix((float3)(c[textureStart+47],c[textureStart+48],c[textureStart+49]),(float3)(c[textureStart+50],c[textureStart+51],c[textureStart+52]),glow)*glow;}

    colour=fmax((colour*c[textureStart+40]-(float3)(0.5f))*c[textureStart+41]+(float3)(0.5f),(float3)(0));if(c[textureStart+43]!=0.0f)colour=tanh(colour);float v=sqrt(dot(colour*colour,(float3)(.299f,.587f,.114f)));colour=clamp((float3)(v)+(colour-(float3)(v))*c[textureStart+44],0.0f,1.0f);colour=pow(colour,(float3)(1.0f/c[textureStart+42]));

    int k=localIndex*11;

    o[k]=colour.x;o[k+1]=colour.y;o[k+2]=colour.z;o[k+3]=alpha;o[k+4]=depth;

    o[k+5]=point.x;o[k+6]=point.y;o[k+7]=point.z;

    o[k+8]=aoBase.x;o[k+9]=aoBase.y;o[k+10]=aoBase.z;

}

__kernel void mh_dof(__global const float *input,__constant float *p,__global float *out)

{

    int i=get_global_id(0),width=(int)p[0],height=(int)p[1],x=i%width,y=i/width,k=i*11;

    for(int m=0;m<11;m++)out[k+m]=input[k+m];

    float z=input[k+4];if(z<=1e-8f)return;

    float blur1=(z-p[3])/z*p[2],blur=fmin(fabs(blur1),p[4]);int size=(int)blur;

    float4 sum=(float4)(0);float total=0.0f;

    for(int yy=max(y-size,0);yy<=min(y+size,height-1);yy++)for(int xx=max(x-size,0);xx<=min(x+size,width-1);xx++){

        float r=length((float2)(x-xx,y-yy)),weight=clamp(blur-r,0.0f,1.0f);int q=(xx+yy*width)*11;float z2=input[q+4];

        if(z2>1e-8f){float blur2=(z2-p[3])/z2*p[2];if(blur1>blur2){if(blur1*blur2<0.0f)weight=0.0f;else{float w2=blur1>0.0f?1.1f-blur1/blur2:1.1f-blur2/blur1;weight*=fmax(w2,0.0f)*10.0f;}}}

        else weight=0.0f;

        if(weight>0.0f){float4 v=(float4)(input[q],input[q+1],input[q+2],input[q+3]);if(p[6]==0.0f)v=clamp(v,0.0f,1.0f);sum+=v*weight;total+=weight;}

    }

    // Upstream phase II scales disc opacity by blurOpacity. Express the

    // same control as a race-free per-pixel blend after phase-I gather.

    if(total>0.0f){sum/=total;float opacity=clamp(p[5]/4.0f,.0025f,1.0f);float4 original=(float4)(input[k],input[k+1],input[k+2],input[k+3]);sum=mix(original,sum,opacity);out[k]=sum.x;out[k+1]=sum.y;out[k+2]=sum.z;out[k+3]=sum.w;}

}

__kernel void mh_hdr_blur(__global const float *input,__constant float *p,__global float *out)

{

    int i=get_global_id(0),width=(int)p[0],height=(int)p[1],x=i%width,y=i/width,k=i*11;

    float blurSize=p[2]*(width+height)*.001f,blurSize2=blurSize*blurSize,weight=0.0f;

    int intBlurSize=(int)(blurSize+1.0f),yStart=max(0,y-intBlurSize),yEnd=min(height-1,y+intBlurSize);

    float4 pixel=(float4)(0);

    for(int yy=yStart;yy<yEnd;yy++){

        int xStart=max(0,x-intBlurSize),xEnd=min(width-1,x+intBlurSize);

        for(int xx=xStart;xx<xEnd;xx++){

            float dx=x-xx,dy=y-yy,r2=dx*dx+dy*dy;

            if(r2<blurSize2){float value=1.0f/(r2/(.2f*blurSize)+p[3]);int q=(xx+yy*width)*11;pixel+=clamp((float4)(input[q],input[q+1],input[q+2],input[q+3]),0.0f,100.0f)*value;weight+=value;}

        }

    }

    if(weight>0.0f)pixel/=weight;else pixel=(float4)(input[k],input[k+1],input[k+2],input[k+3]);

    out[k]=pixel.x;out[k+1]=pixel.y;out[k+2]=pixel.z;out[k+3]=pixel.w;

    for(int m=4;m<11;m++)out[k+m]=input[k+m];

}

__kernel void mh_ssao(__global const float *input,__constant float *p,__global float *out)

{

    int i=get_global_id(0),width=(int)p[0],height=(int)p[1],quality=(int)p[3],x=i%width,y=i/width,k=i*11;

    for(int m=0;m<11;m++)out[k+m]=input[k+m];

    float z=input[k+4];if(z<=1e-8f)return;

    float2 scr=(float2)(x,y),screen=(float2)(((float)x/width-.5f)*(float)width/height,(float)y/height-.5f)*z*p[2];

    float scaleFactor=(float)width/(quality*quality)*.5f,ambient=0.0f,angleStep=2.0f*M_PI_F/quality;int rayCount=0,seed=i;

    if(p[4]!=0.0f){seed=seed*1103515245+12345;seed=seed*1103515245+12345;seed=seed*1103515245+12345;}

    float rStep=p[4]!=0.0f?.5f+(float)(abs(seed)%65536)/65536.0f:1.0f;

    for(int ai=0;ai<quality;ai++){

        float angle;if(p[4]!=0.0f){seed=seed*1103515245+12345;angle=angleStep*ai+(float)(abs(seed)%max(1,62831/quality))/10000.0f;}else angle=angleStep*ai;

        float2 dir=(float2)(cos(angle),sin(angle));float maxDiff=-1e10f;int hadRay=0;

        for(float r=1.0f;r<quality;r+=rStep){float rr=r*r*scaleFactor;float2 v=scr+rr*dir;int xx=(int)v.x,yy=(int)v.y;if(xx==x&&yy==y)continue;if(xx<0||xx>=width||yy<0||yy>=height)continue;int q=(xx+yy*width)*11;float z2=input[q+4];if(z2<=1e-8f)z2=1e20f;float2 screen2=(float2)((v.x/width-.5f)*(float)width/height,v.y/height-.5f)*z2*p[2];float dv=distance(screen,screen2);if(dv>1e-20f){maxDiff=fmax(maxDiff,-(z2-z)/dv);hadRay=1;}}

        if(hadRay){ambient+=-atan(maxDiff)/M_PI_F+.5f;rayCount++;}

    }

    float total=rayCount>0?fmax(ambient/rayCount,0.0f):0.0f;float3 colour=(float3)(input[k],input[k+1],input[k+2]),surface=(float3)(input[k+8],input[k+9],input[k+10]);colour+=surface*total*p[5]*(float3)(p[6],p[7],p[8]);out[k]=colour.x;out[k+1]=colour.y;out[k+2]=colour.z;

}

__kernel void mh_chromatic(__global const float *input,__constant float *p,__global float *out)

{

    int i=get_global_id(0),width=(int)p[0],height=(int)p[1],x=i%width,y=i/width,k=i*11;

    float2 sf=(float2)((float)x/width-.5f,((float)y/height-.5f)*(float)height/width);float radialLength=length(sf);

    float blurSize=fmax(fmax(p[2],.707f)*width*.002f*radialLength,.1f),radialSp=fmax(p[3]*radialLength*width*.007f,.1f),radialScr=fmax(p[3]*width*.0003f,.5f);

    int intBlurSize=(int)(blurSize+radialSp),yStart=max(0,y-intBlurSize),yEnd=min(height-1,y+intBlurSize);float3 weight=(float3)(0),pixel=(float3)(0);float2 radialVector=radialLength>1e-10f?sf/radialLength:(float2)(0);

    for(int yy=yStart;yy<=yEnd;yy++){

        int xStart=max(0,x-intBlurSize),xEnd=min(width-1,x+intBlurSize);

        for(int xx=xStart;xx<=xEnd;xx++){

            float2 d=(float2)(x-xx,y-yy);float radialBlur=radialSp*clamp(blurSize-fabs(radialVector.x*d.y-d.x*radialVector.y),0.0f,1.0f),radius=length(d);

            float3 fw=(float3)(clamp(radialBlur-radius,0.0f,1.0f));float selector=.1f*(radialLength-length(sf+d/width)+.002f*p[3]*radialLength)*width,reverser=p[4]!=0.0f?-1.0f:1.0f;

            float3 colorWeight=(float3)(clamp(1.0f-fabs(selector-radialSp*.1f*reverser)/radialScr,0.0f,1.0f),clamp(1.0f-fabs(selector)/radialScr,0.0f,1.0f),clamp(1.0f-fabs(selector+radialSp*.1f*reverser)/radialScr,0.0f,1.0f));fw*=colorWeight;

            if(length(fw)>0.0f){int q=(xx+yy*width)*11;pixel+=clamp((float3)(input[q],input[q+1],input[q+2]),0.0f,100.0f)*fw;weight+=fw;}

        }

    }

    if(weight.x>0.0f)pixel.x/=weight.x;else pixel.x=input[k];if(weight.y>0.0f)pixel.y/=weight.y;else pixel.y=input[k+1];if(weight.z>0.0f)pixel.z/=weight.z;else pixel.z=input[k+2];

    out[k]=pixel.x;out[k+1]=pixel.y;out[k+2]=pixel.z;out[k+3]=input[k+3];for(int m=4;m<11;m++)out[k+m]=input[k+m];

}


