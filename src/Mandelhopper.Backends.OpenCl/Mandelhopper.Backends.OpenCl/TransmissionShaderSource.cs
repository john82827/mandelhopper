// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
// Additive general-program specialization. The existing opaque source is byte-for-byte retained.
internal static class TransmissionShaderSource {
 public static string Build(string source) {
  static string One(string s,string from,string to){int i=s.IndexOf(from,StringComparison.Ordinal);if(i<0||s.IndexOf(from,i+from.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Transmission shader anchor drift: "+from);return s[..i]+to+s[(i+from.Length)..];}
  source=One(source,"return ts+54+(int)c[ts+53]*35+786+2112+70+551;","return ts+54+(int)c[ts+53]*35+786+2112+70+551+21;");
  source=One(source,"__global const uchar *auxiliaryTexture,__global float *o) {","__global const uchar *auxiliaryTexture,__global float *o,__global const uchar *activeMask) {");
  source=One(source,"    float3 eye=vload3(0,cam), f=vload3(1,cam), up=vload3(2,cam), right=vload3(3,cam);","    int sampleMaskStart=cloudStart+551;if(c[sampleMaskStart+15]!=0.0f&&activeMask[localIndex]==0){int k=localIndex*21;for(int mi=0;mi<21;mi++)o[k+mi]=0.0f;o[k+4]=-1.0f;return;}\n    float3 eye=vload3(0,cam), f=vload3(1,cam), up=vload3(2,cam), right=vload3(3,cam);");
  int bgStart=source.IndexOf("    if(c[135]!=0){float2 uv=",StringComparison.Ordinal);
  int bgEnd=source.IndexOf("    aoBase=colour;",bgStart,StringComparison.Ordinal);
  if(bgStart<0||bgEnd<0)throw new InvalidOperationException("Transmission background source drift");
  string backgroundCode=source[bgStart..bgEnd];
  string environmentHelper="float3 mh_trans_environment(float3 view,float3 right,float3 f,float3 up,__global const float*cam,__constant float*c,int es,__global const uchar*backgroundTexture,__global const uchar*environmentTexture){float width=c[15],height=c[16];float3 colour;"+
    "if(c[es]!=0.0f){float2 uv=(float2)((-atan2(view.y,view.x)+M_PI_F)/(2.0f*M_PI_F)+8.25f,-atan2(view.z,length(view.xy))/M_PI_F+.5f+8.0f);return mh_environment_sample(environmentTexture,uv,(int)c[es+1],(int)c[es+2]);}"+
    backgroundCode+"return mix((float3)(1),pow(fmax(colour*c[111],(float3)(0)),(float3)(1.0f/c[112])),clamp(c[113],0.0f,1.0f));}\n";
  int kernel=source.IndexOf("__kernel void render_fast",StringComparison.Ordinal);
  source=source.Insert(kernel,environmentHelper);
  kernel=source.IndexOf("__kernel void render_fast",StringComparison.Ordinal);
  source=source.Insert(kernel,"""
int mh_trans_signed_graph(__constant float*g){for(int i=0;i<mh_graph_count(g);i++){int type=(int)g[1+i*MH_NODE_STRIDE];if(type==1||type==4||type==5)return 0;}return 1;}
int mh_trans_object_displacement(__constant float*g){int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;return g[root]==11.0f&&g[root+40]!=0.0f;}
float mh_trans_distance(float3 point,__constant float*c,int ts,__global const uchar*tex,float threshold,int inside) {
 if(!inside)return mh_distance(point,c,ts,tex,threshold,0);
 __constant float*g=c+mh_scene_start(c,ts);MhSample s=mh_field_profile(point,c,g,threshold,0,(int)c[29]);
 int ps=mh_perlin_start(c,ts)+2*528;
 int signedSurface=mh_trans_signed_graph(g)&&c[28]==0.0f;
 int displaced=mh_trans_object_displacement(g);
 if(s.signedDistance<0.0f && signedSurface && (displaced || (c[ts+36]==0.0f && (c[ps]==0.0f||c[ps+13]==0.0f))))return -s.signedDistance+1.99f*threshold;
 float d=s.distance;if(isinf(d))d=0.0f;d=mh_apply_displacement(clamp(d,0.0f,5.0f),point,c,ts,tex);
 return fmax(1.99f*threshold-d,0.0f);
}
// Verify a secondary origin against the same finite DE contour as the marcher.
// ID controls refinement tolerance only; it must not redefine this material boundary.
int mh_trans_spawn(float3 point,float3 direction,float3 sideNormal,int inside,float threshold,__constant float*c,int ts,__global const uchar*tex,__private float3*origin){
 float offset=fmax(threshold*.0625f,4.7683716e-7f*fmax(1.0f,length(point)));
 for(int attempt=0;attempt<4;attempt++){
  float3 candidate=point+(direction+sideNormal)*offset;
  float d=mh_distance(candidate,c,ts,tex,threshold,0);
  if(isfinite(d)&&(inside?d<threshold*.99f:d>threshold*1.001f)){*origin=candidate;return 1;}
  offset*=2.0f;
 }
 return 0;
}
// Straight light-path transmission, including RGB absorption. Caustics require GI.
float3 mh_trans_shadow(float3 start,float3 direction,float limit,__constant float*c,int ts,__global const uchar*tex,float threshold,int tr,__private int* failures) {
 // With unit transmission/neutral tint/no absorption, this straight shadow model
 // has exactly unit throughput regardless of the number of surfaces. No march is needed.
 if(c[tr]>=1.0f&&c[tr+8]>=1.0f&&c[tr+9]>=1.0f&&c[tr+10]>=1.0f&&(c[tr+2]==0.0f||(c[tr+3]>=1.0f&&c[tr+4]>=1.0f&&c[tr+5]>=1.0f)))return (float3)(1);
 float travelled=0.0f;float3 weight=(float3)(1);int interfaces=0;
 MhSample initial=mh_field_profile(start,c,c+mh_scene_start(c,ts),threshold,0,(int)c[29]);
 int inside=initial.signedDistance<0.0f||initial.distance<threshold*.5f;
 for(int k=0;k<(int)c[tr+7]&&travelled<limit;k++){
  float3 p=start+direction*travelled;
  float d=mh_trans_distance(p,c,ts,tex,threshold,inside);
  if(!isfinite(d)){*failures|=2;return (float3)(0);}
  if(d<threshold){

   float3 beforeInterfaceWeight=weight;
   weight*=c[tr];if(!inside||c[tr+12]==2.0f)weight*=(float3)(c[tr+8],c[tr+9],c[tr+10]);
   // A zero-throughput light ray is fully occluded before interface verification.
   if(all(weight==(float3)(0)))return (float3)(0);
   int nextInside=!inside,verified=0;float offset=threshold*.0625f;
   for(int attempt=0;attempt<4;attempt++){float raw=mh_distance(p+direction*offset,c,ts,tex,threshold,0);if(!isfinite(raw)){*failures|=2;return (float3)(0);}if(nextInside?raw<threshold*.99f:raw>threshold*1.001f){verified=1;break;}offset*=2.0f;}
   // Entering the DE hit band alone does not prove that the light ray crossed
   // a material boundary. Advance along the unchanged ray and test again.
   if(!verified){weight=beforeInterfaceWeight;travelled+=offset*.5f;continue;}
   if(++interfaces>(c[tr+12]==2.0f?(int)c[tr+7]:(int)c[tr+6])){*failures|=1;return c[tr+12]==1.0f?weight:(float3)(0);}
   if(nextInside)weight*=exp(-c[tr+2]*offset*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));
   inside=nextInside;travelled+=offset;continue;
  }
  float step=fmin(fmax((d-.5f*threshold)*fmin(c[21],1.0f),1e-7f),limit-travelled);
  if(inside)weight*=exp(-c[tr+2]*step*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));
  if(fmax(weight.x,fmax(weight.y,weight.z))<1e-5f)return (float3)(0);
  travelled+=step;
 }
 if(travelled<limit)*failures|=1;return travelled>=limit||c[tr+12]==1.0f?weight:(float3)(0);
}
float3 mh_trans_normal(float3 p,__constant float*c,int ts,float delta) {
 __constant float*g=c+mh_scene_start(c,ts);
 float3 n=(float3)(0);
 #pragma unroll 1
 for(int sample=0;sample<6;sample++){
  int axis=sample/2;
  float3 q=p;
  q[axis]+=(sample&1)?-delta:delta;
  float d=mh_field_profile(q,c,g,delta,1,(int)c[29]).signedDistance;
  if(sample&1)n[axis]-=d;else n[axis]=d;
 }
 return n;
}

""");
  source=One(source,"    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.","""
    int tr=cloudStart+551;
    float3 pathColour=(float3)(0),pathWeight=(float3)(1),firstPoint=start,firstAo=(float3)(0);
    float firstDepth=-1.0f,pathAlpha=1.0f,totalScan=0.0f;
    int trStop=1,trEvents=0,trSteps=0,shadowFailures=0;float3 firstNormal=(float3)(0);
    int sampled=c[tr+15]!=0.0f;
    int paired=sampled&&c[tr+18]>0.0f&&(int)c[tr+19]==1;
    if(sampled){int opticalSample=(int)c[tr+17];if(paired)opticalSample/=2;randomSeed^=(opticalSample+1)*747796405;if(c[tr+20]!=0.0f)randomSeed^=(int)c[tr+20]*1103515245;}int official=(int)c[tr+12]==2;int balanced=(int)c[tr+12]==1;int maxInterfaces=balanced&&c[tr+13]!=0.0f?min((int)c[tr+6],2):(sampled?(int)c[tr+16]:(int)c[tr+6]);
    // Mandelbulber 2.34 ray_recursion.cl hueEffect and full_engine.cl HSV weight.
    // Sampled settled Q2 only; the hue is fixed for the entire optical path.
    float spectralIorDivisor=1.0f,materialIor=c[tr+1]/spectralIorDivisor;float3 spectralWeight=(float3)(1);
    if(sampled&&c[tr+18]>0.0f){float hue=paired?mh_random(1800,&randomSeed)/10.0f+180.0f*((int)c[tr+17]%2):mh_random(3600,&randomSeed)/10.0f;
     float gain=c[tr+18]*.01f;spectralIorDivisor*=1.0f-gain+gain*hue/180.0f;materialIor=c[tr+1]/spectralIorDivisor;
     float h=fmod(360.0f+hue-60.0f,360.0f)/60.0f;
     spectralWeight=2.0f*clamp(fabs(fmod(h+(float3)(0,4,2),6.0f)-3.0f)-1.0f,0.0f,1.0f);
    }
    float3 cachedSurface=(float3)(0),cachedAo=(float3)(0);
    float3 primaryStart=start,primaryView=view;
    float initialThreshold=mh_threshold(start,eye,cam,c);
    MhSample initialSample=mh_field_profile(start,c,c+mh_scene_start(c,textureStart),initialThreshold,0,(int)c[29]);
    int inside=initialSample.signedDistance<0.0f||initialSample.distance<initialThreshold*.5f;
    float3 geometricNormal=(float3)(0);
    float3 rayStarts[33],rayDirections[33],rayWeights[33];int rayInside[33],rayDepths[33],rayModes[33];
    int pending=0,rayDepth=0,officialFlags=0,officialDone=0,rayReflection=0;float clearSum=0.0f;float3 lossDepth=(float3)(0),lossRays=(float3)(0),lossSteps=(float3)(0),lossInterface=(float3)(0);
    for(int event=0;event<(official?(int)c[tr+14]:maxInterfaces);event++) {
    // The V3 bundled SphereGrid scene uses constant DE_thresh 7.8125e-5.
""");
  source=One(source,"for(int count=0;count<(int)c[18] && scan<c[19];count++)", "for(int count=0;count<(inside?(int)c[tr+7]:(int)c[18]) && scan<c[19]-totalScan;count++)");
  source=One(source,"dist=mh_distance_iters(point,c,&iters,textureStart,displacementTexture,threshold,0);","dist=inside?mh_trans_distance(point,c,textureStart,displacementTexture,threshold,1):mh_distance_iters(point,c,&iters,textureStart,displacementTexture,threshold,0);");
  source=One(source,"dist=mh_distance(point,c,textureStart,displacementTexture,threshold,0);", "dist=mh_trans_distance(point,c,textureStart,displacementTexture,threshold,inside);");
  // Interior absorption replaces exterior participating-media integration there.
  source=One(source,"float basicOpacity=0.0f,distanceOpacity=0.0f,iterationOpacity=0.0f;", "if(inside){scan+=fmax(step,1e-7f);continue;}\n        float basicOpacity=0.0f,distanceOpacity=0.0f,iterationOpacity=0.0f;");
  source=One(source,"        float3 ambientOcclusion=(float3)(0);","if(official)geometricNormal=normal;\n        float3 ambientOcclusion=(float3)(0);");
  source=One(source,"        float3 surfaceGradient=mh_gradient_point", """
        // Use the same DE contour normal on both sides; artificial -detail interior signs are not signed distance bounds.
        __constant float*normalGraph=c+mh_scene_start(c,textureStart);
        if(official&&mh_trans_object_displacement(normalGraph)&&mh_trans_signed_graph(normalGraph)){
         float3 gradient=mh_trans_normal(point,c,textureStart,fmax(threshold*.5f,1e-6f));
         if(all(isfinite(gradient))&&dot(gradient,gradient)>0.0f)normal=normalize(gradient);
        }
        if(!all(isfinite(normal))||dot(normal,normal)==0.0f)normal=-view;
        geometricNormal=official?(inside?-normal:normal):(dot(normal,view)>0.0f?-normal:normal);
        normal=geometricNormal;
        if(official||((!balanced||event==0)&&c[tr]<.999999f)){
        float3 surfaceGradient=mh_gradient_point
""".TrimEnd());
  source=One(source,"    // shader_volumetric.cpp glow plus cImage::CalculatePixel adjustment order.","""

    if(official){
        trEvents=event+1;trSteps+=marchSteps;
        if(event>0&&found&&scan<threshold*.125f)officialFlags|=32;
        if(event==0){firstPoint=point;firstDepth=found?dot(point-primaryStart,primaryView):-1.0f;firstAo=aoBase;firstNormal=found?geometricNormal:(float3)(0);}
        if(inside)pathWeight*=exp(-c[tr+2]*fmax(scan,0.0f)*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));
        if(!found){
            int unresolved=inside||scan<c[19]-totalScan;
            if(unresolved){officialFlags|=inside?(scan<c[19]-totalScan?2:8):4;lossSteps+=pathWeight*fogTrans;}
            // Background is valid only after an exterior ray reaches its horizon.
            float3 missedRadiance=rayReflection&&c[envStart]!=0.0f?mh_trans_environment(view,right,f,up,cam,c,envStart,backgroundTexture,environmentTexture):colour*alpha+(float3)(1.0f-alpha);
            pathColour+=pathWeight*(fogAccum+(unresolved?(float3)(0):fogTrans*missedRadiance));
            if(!unresolved)clearSum+=fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z))*(1.0f-alpha);
            if(pending==0){officialDone=1;trStop=officialFlags;break;}
        --pending;start=rayStarts[pending];view=rayDirections[pending];pathWeight=rayWeights[pending];inside=rayInside[pending];rayDepth=rayDepths[pending];rayReflection=rayModes[pending];totalScan=0.0f;scan=1e-10f;continue;
        }
        float eta=inside?materialIor:1.0f/materialIor; // Q2 interface IOR
        float cosine=clamp(-dot(geometricNormal,view),0.0f,1.0f),disc=1.0f-eta*eta*(1.0f-cosine*cosine);
        int tir=disc<0.0f;float fresnel=c[envStart+4]!=0.0f?clamp(mh_reflectance(geometricNormal,view,inside?materialIor:1.0f,inside?1.0f:materialIor),0.0f,1.0f):1.0f;
        float branchFresnel=fresnel;int terminal=rayDepth+1>=maxInterfaces;
        // 2.34 ray_recursion.cl: depth-limit reflectance=0, reflectanceN=1.
        if(terminal)fresnel=0.0f;
        float3 reflected=view-2.0f*dot(view,geometricNormal)*geometricNormal;
        float3 refracted=tir?reflected:normalize(eta*view+(eta*cosine-sqrt(fmax(disc,0.0f)))*geometricNormal);
        float3 reflectRgb=clamp((float3)(c[envStart+3])*mh_gradient_point(point,c,cam,colorStart+655,textureStart,(float3)(1)),(float3)(0),(float3)(1));
        float reflectAvg=(reflectRgb.x+reflectRgb.y+reflectRgb.z)/3.0f;
        float reflectanceN=(terminal||c[envStart+4]==0.0f)?1.0f:1.0f-fresnel;
        float tw=c[tr]*reflectanceN,localWeight=(1.0f-reflectAvg*fresnel)*(1.0f-tw);
        pathColour+=pathWeight*(fogAccum+fogTrans*colour*localWeight);
        if(terminal){float branchN=c[envStart+4]==0.0f?1.0f:1.0f-branchFresnel;lossDepth+=pathWeight*fogTrans*(reflectRgb*branchFresnel+(1.0f-reflectAvg*branchFresnel)*c[tr]*branchN*(float3)(c[tr+8],c[tr+9],c[tr+10]));officialFlags|=1;if(pending==0){officialDone=1;trStop=officialFlags;break;}
        --pending;start=rayStarts[pending];view=rayDirections[pending];pathWeight=rayWeights[pending];inside=rayInside[pending];rayDepth=rayDepths[pending];rayReflection=rayModes[pending];totalScan=0.0f;scan=1e-10f;continue;}
        float3 refWeight=pathWeight*fogTrans*reflectRgb*fresnel;
        float3 transWeight=pathWeight*fogTrans*(1.0f-reflectAvg*fresnel)*tw*(float3)(c[tr+8],c[tr+9],c[tr+10]);
        // Unbiased one-branch estimate of the supported deterministic optical blend.
        // Each surviving RGB branch is divided by its selection probability.
        if(sampled){float wr=fmax(refWeight.x,fmax(refWeight.y,refWeight.z)),wt=fmax(transWeight.x,fmax(transWeight.y,transWeight.z));float sum=wr+wt;if(wr>0.0f&&wt>0.0f){float probability=wr/sum;if(mh_random(1000000,&randomSeed)/1000000.0f<probability){refWeight/=probability;transWeight=(float3)(0);}else{transWeight/=1.0f-probability;refWeight=(float3)(0);}}}
        // DFS stack is bounded by depth, not by the exponential ray count.
        if(any(refWeight>(float3)(0))){
            float3 origin;
            if(mh_trans_spawn(point,reflected,geometricNormal,inside,threshold,c,textureStart,displacementTexture,&origin)){
             rayStarts[pending]=origin;rayDirections[pending]=reflected;rayWeights[pending]=refWeight;
             rayInside[pending]=inside;rayModes[pending]=1;rayDepths[pending]=rayDepth+1;++pending;
            }else{officialFlags|=64;lossInterface+=refWeight;}
        }
        if(any(transWeight>(float3)(0))){
            int nextInside=tir?inside:!inside;float3 origin;
            if(mh_trans_spawn(point,refracted,tir?geometricNormal:-geometricNormal,nextInside,threshold,c,textureStart,displacementTexture,&origin)){
             start=origin;view=refracted;pathWeight=transWeight;inside=nextInside;rayReflection=0;++rayDepth;scan=1e-10f;totalScan=0.0f;continue;
            }else{officialFlags|=64;lossInterface+=transWeight;}
        }
        if(pending==0){officialDone=1;trStop=officialFlags;break;}
        --pending;start=rayStarts[pending];view=rayDirections[pending];pathWeight=rayWeights[pending];inside=rayInside[pending];rayDepth=rayDepths[pending];rayReflection=rayModes[pending];totalScan=0.0f;scan=1e-10f;continue;
    }
    trEvents=event+1;trSteps+=marchSteps;
    if(event==0){firstPoint=point;firstDepth=found?dot(point-primaryStart,primaryView):-1.0f;firstAo=aoBase;firstNormal=found?geometricNormal:(float3)(0);}
    if(inside){float lengthInMaterial=fmax(scan,0.0f);pathWeight*=exp(-c[tr+2]*lengthInMaterial*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));}
    if(!found){
        // Exhausted interior/step budgets cannot be treated as an exit to sky.
        if(inside||scan<c[19]-totalScan){trStop=inside?(scan<c[19]-totalScan?2:8):4;pathAlpha=1.0f;break;}
        trStop=0;
        float clearWeight=clamp(fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z)),0.0f,1.0f);
        pathColour+=pathWeight*colour*alpha+(pathWeight-(float3)(clearWeight))*(1.0f-alpha);
        pathAlpha=1.0f-clearWeight*(1.0f-alpha);
        break;
    }
    float eta=inside?materialIor:1.0f/materialIor;
    float cosine=clamp(-dot(geometricNormal,view),0.0f,1.0f);
    float discriminant=1.0f-eta*eta*(1.0f-cosine*cosine);
    int tir=discriminant<0.0f;
    float ct=sqrt(fmax(discriminant,0.0f));
    float rs=(eta*cosine-ct)/fmax(eta*cosine+ct,1e-8f),rp=(eta*ct-cosine)/fmax(eta*ct+cosine,1e-8f);
    float fresnel=tir?1.0f:clamp(.5f*(rs*rs+rp*rp),0.0f,1.0f);
    float transmission=tir?1.0f:c[tr]*(1.0f-fresnel);
    float opaqueWeight=tir?0.0f:1.0f-c[tr];
    float3 reflectionDirection=view-2.0f*dot(view,geometricNormal)*geometricNormal;
    float3 dielectricReflection=tir?(float3)(0):c[tr]*fresnel*mh_trans_environment(reflectionDirection,right,f,up,cam,c,envStart,backgroundTexture,environmentTexture);
    pathColour+=pathWeight*(colour*opaqueWeight+fogAccum*(1.0f-opaqueWeight)+fogTrans*dielectricReflection);
    pathWeight*=fogTrans*transmission;
    if(fmax(pathWeight.x,fmax(pathWeight.y,pathWeight.z))<1e-5f){trStop=0;pathAlpha=1.0f;break;}
    if(!inside&&!tir)pathWeight*=(float3)(c[tr+8],c[tr+9],c[tr+10]);
    view=tir?view-2.0f*dot(view,geometricNormal)*geometricNormal:normalize(eta*view+(eta*cosine-sqrt(fmax(discriminant,0.0f)))*geometricNormal);
    if(!tir)inside=!inside;
    totalScan+=scan;
    // Leave the current finite hit contour without repeatedly hitting it.
    float offset=fmax(threshold*.0625f,2e-6f*fmax(1.0f,length(point)));
    start=point+view*offset+(tir?geometricNormal:-geometricNormal)*offset;scan=1e-10f;totalScan+=offset;
    }
    if((shadowFailures&1)!=0)officialFlags|=128;if((shadowFailures&2)!=0)officialFlags|=256;
    if(official){if(!officialDone&&trEvents>=(int)c[tr+14]){officialFlags|=16;lossRays+=pathWeight;for(int ri=0;ri<pending;ri++)lossRays+=rayWeights[ri];}trStop=officialFlags;pathAlpha=firstDepth>=0.0f?1.0f:1.0f-clamp(clearSum,0.0f,1.0f);}
    // A bounded continuation is an explicit preview approximation, not a detected exit.
    // Keep its termination flag for UI diagnostics, and preserve the first-hit geometry.
    if(balanced&&trStop!=0&&firstDepth>=0.0f){
        float clearWeight=clamp(fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z)),0.0f,1.0f);
        float3 residual=mh_trans_environment(view,right,f,up,cam,c,envStart,backgroundTexture,environmentTexture);
        pathColour+=pathWeight*residual*c[113]+(pathWeight-(float3)(clearWeight))*(1.0f-c[113]);
        pathAlpha=1.0f-clearWeight*(1.0f-c[113]);
    }
    float3 colour=(pathAlpha>1e-6f?pathColour/pathAlpha:(float3)(0))*spectralWeight;
    float alpha=pathAlpha,depth=firstDepth;float3 point=firstPoint,aoBase=firstAo;
    int marchSteps=0;
    // shader_volumetric.cpp glow plus cImage::CalculatePixel adjustment order.
""");
  source=One(source,"        alpha=1.0f; depth=dot(point-start,view);","        alpha=1.0f; depth=dot(point-start,view);if(event==0){cachedSurface=colour;cachedAo=aoBase;} }else{colour=cachedSurface;aoBase=cachedAo;alpha=1.0f;depth=dot(point-start,view);}");
  // Only the additive transparent program replaces direct shadow rays.
  source=One(source,"        float shadow=1.0f;","        float3 shadow=(float3)(1);");
  int shadowStart=source.IndexOf("        if(c[121]!=0&&intensity",StringComparison.Ordinal);
  int shadowEnd=source.IndexOf("        int lumPerlin=",shadowStart,StringComparison.Ordinal);
  if(shadowStart<0||shadowEnd<0)throw new InvalidOperationException("Transmission direct shadow anchor drift");
  source=source[..shadowStart]+"if(c[121]!=0&&intensity>0.0f&&any(directLight!=(float3)(0))){float limit=c[122]!=0?threshold*c[16]*c[20]:c[19];if(c[cloudStart+550]>0.0f)limit=fmin(limit,c[cloudStart+550]);shadow=mh_trans_shadow(point+normal*(2.0f*threshold)+light*threshold,light,limit,c,textureStart,displacementTexture,threshold,tr,&shadowFailures); }\n"+source[shadowEnd..];
  int auxStart=source.IndexOf("float auxShadow=1.0f;",StringComparison.Ordinal);
  int auxEnd=source.IndexOf("float cappedShade=",auxStart,StringComparison.Ordinal);
  if(auxStart<0||auxEnd<0)throw new InvalidOperationException("Transmission auxiliary shadow anchor drift");
  source=source[..auxStart]+"float3 auxShadow=(float3)(1);if(c[lk+25]!=0.0f)auxShadow=mh_trans_shadow(point+normal*(2.0f*threshold)+auxLight*threshold,auxLight,lightDistance,c,textureStart,displacementTexture,threshold,tr,&shadowFailures);"+source[auxEnd..];
  int toneStart=source.IndexOf("    colour=fmax((colour*c[textureStart+40]",StringComparison.Ordinal);int toneEnd=source.IndexOf("\n",toneStart,StringComparison.Ordinal);
  if(toneStart<0||toneEnd<0)throw new InvalidOperationException("Sampling tone anchor drift");source=source[..toneStart]+"    if(!sampled){"+source[toneStart..toneEnd].Trim()+"}"+source[toneEnd..];
  source=One(source,"int k=localIndex*11;","int k=localIndex*21;");
  source=One(source,"o[k+8]=aoBase.x;o[k+9]=aoBase.y;o[k+10]=aoBase.z;","o[k+8]=aoBase.x;o[k+9]=aoBase.y;o[k+10]=aoBase.z;o[k+11]=(float)trStop;o[k+12]=(float)trEvents;o[k+13]=(float)trSteps;o[k+14]=fmax(lossDepth.x,fmax(lossDepth.y,lossDepth.z));o[k+15]=fmax(lossRays.x,fmax(lossRays.y,lossRays.z));o[k+16]=fmax(lossSteps.x,fmax(lossSteps.y,lossSteps.z));o[k+17]=fmax(lossInterface.x,fmax(lossInterface.y,lossInterface.z));o[k+18]=firstNormal.x;o[k+19]=firstNormal.y;o[k+20]=firstNormal.z;");
  source=source.Replace("if(mod1RationalAccuracy)delta=","if(mod1RationalAccuracy&&!official)delta=");
  source=One(source,"float searchLimit=1.0f-0.001f*c[20];","float searchLimit=1.0f-0.001f*c[20]/(inside?clamp(c[tr+11],.25f,16.0f):1.0f);");
  source=One(source,"for(int j=0;j<(int)c[30];j++)","for(int j=0;j<(official?30:(int)c[30]);j++)");
  source=One(source,"if(hasHitOutside!=0&&fabs(dist-threshold)>0.05f*threshold)","if(!official&&hasHitOutside!=0&&fabs(dist-threshold)>0.05f*threshold)");
  source=One(source,"if(c[envStart]!=0.0f&&c[envStart+3]!=0.0f)","if(!official&&c[envStart]!=0.0f&&c[envStart+3]!=0.0f)");
  source=One(source,"if(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f){colour=fogAccum", "if(!official&&(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f)){colour=fogAccum");
  return DistanceModesShaderSource.FinishReflectionOrigins(source);
 }
}
