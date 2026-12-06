// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class OfficialVolumeIntegrationSource {
 internal static string Build(string source)=>BuildForRender(source,true);
 internal static string BuildForRender(string source,bool fogGi){
  source="#define MH_VOLUME_RAY_HEADER 1\n"+source;
  // Run after optical/GI generation so the same integrator serves secondary rays.
  // Geometry still uses its original primary marcher and primary DE factor.
  string fogGiHelpers=fogGi?FogIlluminationShaderSource.Build(source):string.Empty;bool fogGiAvailable=fogGiHelpers.Length>0,transmission=source.Contains("int official=(int)c[tr+12]==2;",StringComparison.Ordinal);
  source=OrbitTrapLightingShaderSource.Build(source);
  const string first="float basicOpacity=0.0f,distanceOpacity=0.0f,iterationOpacity=0.0f;";
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal),a=source.IndexOf(first,kernel,StringComparison.Ordinal),b=source.IndexOf("scan+=step;",a,StringComparison.Ordinal);
  if(a<0||b<0)throw new InvalidOperationException("Independent volume integration anchors missing.");
  // Visible-light insertion precedes this opacity declaration.
  int visible=source.LastIndexOf("float4 visibleSample=",a,StringComparison.Ordinal);
  bool visibleProgram=visible>kernel;
  string visibleSegment=visibleProgram?source[visible..a]:string.Empty;
  if(visibleProgram)a=visible;
  string block=source[a..b];
  string integration=block[visibleSegment.Length..].Replace("normalize(eye-point)","view",StringComparison.Ordinal).Replace("mh_fog_lighting(","mh_official_fog_lighting(",StringComparison.Ordinal);
  int lightAt=source.IndexOf("void mh_fog_lighting(",StringComparison.Ordinal),brace=source.IndexOf('{',lightAt),lightEnd=brace,depthBrace=1;while(depthBrace>0&&++lightEnd<source.Length){if(source[lightEnd]=='{')depthBrace++;else if(source[lightEnd]=='}')depthBrace--;}if(lightAt<0||depthBrace!=0)throw new InvalidOperationException("Official volume illumination helper missing.");
  string volumeLights=source[lightAt..(lightEnd+1)].Replace("void mh_fog_lighting(","void mh_official_fog_lighting(",StringComparison.Ordinal).Replace("mh_scatter_light(","mh_volume_scatter(",StringComparison.Ordinal).Replace("100.0f*c[lk+20]/pow(distance,c[lk+21]+1.0f)/6.0f","4.0f*c[lk+20]/pow(distance,c[lk+21]+1.0f)",StringComparison.Ordinal);
  int replayAt=source.IndexOf("void mh_fog_lighting_rng(",StringComparison.Ordinal);
  if(replayAt>=0){
   int replayBrace=source.IndexOf('{',replayAt),replayEnd=replayBrace,replayDepth=1;
   while(replayDepth>0&&++replayEnd<source.Length){if(source[replayEnd]=='{')replayDepth++;else if(source[replayEnd]=='}')replayDepth--;}
   if(replayDepth!=0)throw new InvalidOperationException("Official fog RNG replay helper incomplete.");
   volumeLights+="\n"+source[replayAt..(replayEnd+1)].Replace("void mh_fog_lighting_rng(","void mh_official_fog_lighting_rng(",StringComparison.Ordinal).Replace("mh_scatter_light(","mh_volume_scatter(",StringComparison.Ordinal).Replace("100.0f*c[lk+20]/pow(distance,c[lk+21]+1.0f)/6.0f","4.0f*c[lk+20]/pow(distance,c[lk+21]+1.0f)",StringComparison.Ordinal);
   integration=integration.Replace("mh_fog_lighting_rng(","mh_official_fog_lighting_rng(",StringComparison.Ordinal);
  }
  foreach(var p in new[]{("iterationOpacity","iterationColor*illumination"),("opacity","((selectedLight+volumeAO)*(float3)(c[cloudStart+12],c[cloudStart+13],c[cloudStart+14]))"),("distanceOpacity","distanceColor*illumination"),("basicOpacity","basicColor*illumination")}){
   string original="fogAccum+=fogTrans*"+p.Item1+"*"+p.Item2+";";
   if(!integration.Contains(original,StringComparison.Ordinal))throw new InvalidOperationException("Volume opacity composition anchor drifted:"+p.Item1);
   integration=integration.Replace(original,"fogAccum=fogAccum*(1.0f-"+p.Item1+")+"+p.Item1+"*"+p.Item2+";fogOpacity="+p.Item1+"+(1.0f-"+p.Item1+")*fogOpacity;volumeAlpha="+p.Item1+"+(1.0f-"+p.Item1+")*volumeAlpha;",StringComparison.Ordinal);
  }
  string visibleHelper=string.Empty;
  if(visibleProgram){
   // Keep the forward preview helper intact. The reverse pass starts at the
   // far endpoint and follows the native distance and mini-step arithmetic.
   string legacyHelper=source.Contains(ExtendedVisibleLightShaderSource.Helper,StringComparison.Ordinal)?ExtendedVisibleLightShaderSource.Helper:VisiblePointLightShaderSource.Helper;
   if(!source.Contains(legacyHelper,StringComparison.Ordinal))throw new InvalidOperationException("Independent visible helper anchor drifted.");
   int signatureEnd=legacyHelper.IndexOf("){",StringComparison.Ordinal);
   if(signatureEnd<0)throw new InvalidOperationException("Independent visible helper signature drifted.");
   visibleHelper=legacyHelper.Insert(signatureEnd,",float cloudBoost,float3*emission,float*alpha")
    .Replace("float4 mh_visible_point_segment(","void mh_visible_volume_segment(",StringComparison.Ordinal)
    .Replace("float4 sum=(float4)(0);",string.Empty,StringComparison.Ordinal)
    .Replace("point+view*(segment-mini)","point-view*mini",StringComparison.Ordinal)
    .Replace("endpoint=point+view*segment","endpoint=point",StringComparison.Ordinal)
    .Replace("float distance=length(","float distance=fast_length(",StringComparison.Ordinal)
    .Replace("sqrt(c[k+20])","native_sqrt(c[k+20])",StringComparison.Ordinal)
    .Replace(".11f*surface",".1f*(surface+.1f*surface)",StringComparison.Ordinal)
    .Replace("sum+=(float4)(density*color,density);","density*=cloudBoost;*emission+=density*color;*alpha+=density;",StringComparison.Ordinal)
    .Replace("sum+=(float4)(density*color*textureColor,density);","density*=cloudBoost;*emission+=density*color*textureColor;*alpha+=density;",StringComparison.Ordinal)
    .Replace("return sum;",string.Empty,StringComparison.Ordinal);
   // Native lamp emission follows fog at this step and uses clamped cloud opacity.
   const string segmentStart="mh_visible_point_segment(point,view,fmin(step,fmax(c[19]-scan,0.0f)),";
   const string oldBlend="fogAccum+=fogTrans*visibleSample.xyz;visibleOpacity+=fogTrans*visibleSample.w;";
   if(!visibleSegment.Contains(segmentStart,StringComparison.Ordinal)||!visibleSegment.Contains(oldBlend,StringComparison.Ordinal))throw new InvalidOperationException("Independent visible segment anchors drifted.");
   int callEnd=visibleSegment.IndexOf(");",StringComparison.Ordinal);
   if(callEnd<0)throw new InvalidOperationException("Independent visible segment call drifted.");
   string visibleCall=visibleSegment["float4 visibleSample=".Length..callEnd].Replace(segmentStart,"mh_visible_volume_segment(point,view,step,",StringComparison.Ordinal);
   integration+="if(cam[27]>0){"+visibleCall+",1.0f+cam[v+1]*fmin(cloudsOpacity,1.0f),&fogAccum,&volumeAlpha);}\n";
  }
  // RGB attenuation can include Glow; native totalOpacity includes media only.
  // Alpha composes in native step order and is an input/output value.
  string header="""
void mh_official_volume(float3 endpoint,float3 view,float depth,int marchSteps,float3 eye,__global const float*cam,__constant float*c,int textureStart,int cloudStart,__global const uchar*auxiliaryTexture,__global const uchar*displacementTexture,__private int*seed,__private float3*emission,__private float*transmittance,__private float*sourceAlpha,__private float*mediaOpacity){
 int v=(int)cam[31],randomSeed=*seed,mc=(int)cam[29];int activeVolume=c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0||c[textureStart+45]!=0||(cam[v+2]!=0&&cam[v+22]>0)||cam[v+35]!=0;for(int li=0;li<(int)cam[v+37];li++)activeVolume|=cam[v+38+li*2]!=0;if(!activeVolume){*emission=(float3)(0);*transmittance=1;*mediaOpacity=0;return;}float3 fogAccum=(float3)(0);float fogTrans=1,visibleOpacity=0,lastCloudDistance=c[cloudStart+4],fogOpacity=0,volumeAlpha=*sourceAlpha;
 int fogLastSample=-1000,fogLastKind=-1;float3 fogCachedLight=(float3)(0),fogCachedShadow=(float3)(0),fogCachedCloud=(float3)(0),fogCachedCloudShadow=(float3)(0),fogCachedAO=(float3)(0);
 float scan=mh_threshold(endpoint,eye,cam,c),step=0,dist=0,threshold=scan;
 for(int count=0;count<(int)c[18];count++){
  float3 point=endpoint-view*scan;threshold=mh_threshold(point,eye,cam,c);int iters=0;dist=mh_distance_iters(point,c,&iters,textureStart,displacementTexture,threshold,0);if(!isfinite(dist))break;
  step=(fmin(dist,lastCloudDistance)-.5f*threshold)*c[21]*cam[v];step*=1.0f-mh_random(1000,&randomSeed)/(mc>0?4000.0f:10000.0f);step=fmax(mh_advanced_march_step(step,threshold,cam),threshold);int volumeEnd=step>depth-scan;if(volumeEnd)step=depth-scan;scan+=step;
  if(c[textureStart+45]!=0&&marchSteps>0){float glow=marchSteps*c[textureStart+46]/512.0f*c[21],opacity=fmin(glow/marchSteps*cam[v],1.0f);float3 glowColor=fmax(1.0f-glow,0.0f)*vload3(0,c+textureStart+47)+glow*vload3(0,c+textureStart+50);fogAccum=fogAccum*(1.0f-opacity)+glowColor*opacity;fogTrans*=1.0f-opacity;volumeAlpha+=opacity;}
""";
  if(visibleProgram)header=header.Replace("if(!activeVolume){","if(!activeVolume&&cam[27]>0){int visibility=(int)cam[27];for(int li=0;li<(int)c[textureStart+53];li++){int k=textureStart+54+li*35;if(c[k]!=0&&c[k+1]!=0&&c[k+20]>0&&cam[visibility+li]>0){activeVolume=1;break;}}}if(!activeVolume){",StringComparison.Ordinal);
  const string tail="""
  // Orbit-trap visible emission is a separate effect from its surface intensity.
  if(cam[v+2]!=0&&cam[v+22]>0){int countLights=cam[v+25]!=0?3:cam[v+24]!=0?2:1;for(int n=0;n<countLights;n++){float total=mh_trap_total(point,c,textureStart,cam,n),r=sqrt(1.0f/(total+1e-20f));float power=10.0f/cam[v+23],intensity=1.0f/(pow(r,power)*pow(10.0f,power)+.1f),em=intensity*step*cam[v+22];fogAccum+=em*(1.0f+cam[v+1]*cloudDensity)*mh_trap_color(cam,v,n);visibleOpacity+=em;volumeAlpha+=em;}}
  VOLUME_LIGHTS
  volumeAlpha=fmin(volumeAlpha,1.0f);fogOpacity=fmin(fogOpacity,1.0f);
  if(volumeEnd)break;
 }
 *seed=randomSeed;*emission=fogAccum;*transmittance=fogTrans;*sourceAlpha=volumeAlpha;*mediaOpacity=fogOpacity;
}
""";
  if(source.Contains("void mh_gi_ray(",StringComparison.Ordinal))header=header.Replace("void mh_official_volume(","__attribute__((noinline)) void mh_official_volume(",StringComparison.Ordinal);
  if(fogGiAvailable){
   const string fogCall="mh_official_fog_lighting(";int call=integration.IndexOf(fogCall,StringComparison.Ordinal);if(call<0)throw new InvalidOperationException("Fog GI volume lighting anchor drifted.");int close=call+fogCall.Length,parens=1;while(parens>0&&close<integration.Length){if(integration[close]=='(')parens++;else if(integration[close]==')')parens--;close++;}if(parens!=0||integration[close]!=';')throw new InvalidOperationException("Fog GI volume lighting call incomplete.");integration=integration.Insert(close+1,FogIlluminationShaderSource.Lighting(transmission));
   header=header.Replace(",__private int*seed,",FogIlluminationShaderSource.ExtraDeclarations(transmission)+",__private int*seed,",StringComparison.Ordinal);
  }
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  string lightShadows=VolumeLights.Replace("mh_mc_fog_shadow(","mh_volume_mc_fog_shadow(",StringComparison.Ordinal);
  string sssVolume=string.Empty;
  if(transmission){
   if(!fogGiAvailable)header=header.Replace(",__private int*seed,",",__global const uchar*reflectanceTexture,__private int*seed,",StringComparison.Ordinal);
   header=header.Replace("int fogLastSample", "int useSss=mh_volume_uses_sss(c,textureStart);MH_C_STORAGE*fogMaterial=useSss?mh_object_material_at(endpoint,c,textureStart,mh_threshold(endpoint,eye,cam,c)):c;int fogLastSample",StringComparison.Ordinal).Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);
   (volumeLights,integration)=AttachSubsurfaceFog(volumeLights,integration);
   volumeLights=volumeLights.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);
   lightShadows=lightShadows.Replace("else shadow=mh_volume_mc_fog_shadow(",
    "else if(useSss){int limited=0;shadow=mh_sss_shadow(point,light.direction,light.distance,threshold,light,1,c[cloudStart+546],(int)c[cloudStart+547],c,cam,textureStart,displacementTexture,(float3)(0),reflectanceTexture,0,(float3)(1),&randomSeed,&limited);}else shadow=mh_volume_mc_fog_shadow(",StringComparison.Ordinal);
   sssVolume=SubsurfaceShaderSource.ShadowSignature+";\n"+SubsurfaceVolume;
   sssVolume=sssVolume.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);
  }
  string helper=Scattering+SceneLightSamplingShaderSource.Helper.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal)+sssVolume+volumeLights+"\n"+visibleHelper+header+integration+tail.Replace("VOLUME_LIGHTS",lightShadows,StringComparison.Ordinal);
  source=source.Replace(block,"if(cam[31]==0.0f){"+block+"}",StringComparison.Ordinal);
  const string callAt="float alpha=c[113]; float depth=-1;";
  if(!source.Contains(callAt,StringComparison.Ordinal))throw new InvalidOperationException("Volume completion anchor missing.");
  string outsideGate=source.Contains("int official=(int)c[tr+12]==2;",StringComparison.Ordinal)?"&&(!official||!inside)":"";
  source=source.Replace(callAt,callAt+"float volumeOpacity=0,volumeAlpha=found?1.0f:alpha;if(cam[31]>0.0f"+outsideGate+"){mh_official_volume(start+view*fmin(scan,c[19]),view,fmin(scan,c[19]),marchSteps,eye,cam,c,textureStart,cloudStart,auxiliaryTexture,displacementTexture"+(fogGiAvailable?FogIlluminationShaderSource.ExtraArguments(transmission):transmission?",reflectanceTexture":"")+",&randomSeed,&fogAccum,&fogTrans,&volumeAlpha,&volumeOpacity);}",StringComparison.Ordinal);
  int giStart=source.IndexOf("void mh_gi_ray(",StringComparison.Ordinal),giEnd=giStart<0?-1:source.IndexOf("float3 mh_gi_integrate(",giStart,StringComparison.Ordinal);if(giStart>=0&&giEnd>giStart){string giBody=source[giStart..giEnd];giBody=giBody.Replace("if(cam[31]>0.0f"+outsideGate+")","if(cam[31]>0.0f"+outsideGate+"&&(!giOfficial||giVolume))",StringComparison.Ordinal).Replace("if((!giOfficial||giVolume)&&(c[42]", "if((!giOfficial||giVolume)&&(cam[31]>0.0f||c[42]",StringComparison.Ordinal);source=source[..giStart]+giBody+source[giEnd..];}
  // The optical path uses fogAccum/fogTrans in its own branch accumulation.
  source=source.Replace("alpha=1.0f-(fogTrans*(1.0f-alpha));","alpha=cam[31]>0.0f?volumeAlpha:1.0f-(fogTrans*(1.0f-alpha));",StringComparison.Ordinal);
  if(visibleProgram)source=source.Replace("alpha=clamp(1.0f-(fogTrans*(1.0f-alpha))+visibleOpacity,0.0f,1.0f);","alpha=cam[31]>0.0f?volumeAlpha:clamp(1.0f-(fogTrans*(1.0f-alpha))+visibleOpacity,0.0f,1.0f);",StringComparison.Ordinal);
  source=source.Replace("giVolume?1.0f-fogTrans:0.0f","giVolume?(cam[31]>0.0f?volumeOpacity:1.0f-fogTrans):0.0f",StringComparison.Ordinal);
  source=source.Replace("clearSum+=fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z))*(1.0f-alpha);","clearSum+=fmin(pathWeight.x,fmin(pathWeight.y,pathWeight.z))*(1.0f-(cam[31]>0.0f?volumeAlpha:alpha));",StringComparison.Ordinal);
  source=source.Replace("if(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f", "if(cam[31]>0.0f||c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f",StringComparison.Ordinal);
  source=source.Replace("if(!official&&(c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f", "if(!official&&(cam[31]>0.0f||c[42]!=0||c[47]!=0||c[62]!=0||c[cloudStart]!=0.0f",StringComparison.Ordinal);
  source=source.Replace("if(c[textureStart+45]!=0.0f){float glow=", "if(cam[31]==0.0f&&c[textureStart+45]!=0.0f){float glow=",StringComparison.Ordinal);
  kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);int gi=source.IndexOf("void mh_gi_ray(",StringComparison.Ordinal);if(gi>=0)kernel=Math.Min(kernel,gi);return ShadowMediaShaderSource.Attach(source.Insert(kernel,fogGiHelpers+helper+"\n"),transmission);
 }
 private static (string lights,string integration) AttachSubsurfaceFog(string lights,string integration){
  const string function=@"void mh_official_fog_lighting(?:_rng)?\([^{}]*\)";
  lights=Regex.Replace(lights,function,m=>m.Value.Insert(m.Value.Length-1,",int useSss,MH_C_STORAGE*fogMaterial,__global const uchar*opticalAtlas"));
  const string shadow=@"mh_(?:iter_mc_fog_shadow|mc_fog_shadow_rng)\(point,(?<direction>direction|lightDirection),(?<distance>maxDistance|distance),threshold,[^;]*?c\[scatteringStart\+(?<scale>[24])\],\(int\)c\[scatteringStart\+(?<steps>[35])\],c,textureStart,displacementTexture,(?<range>[^;]*?),cam,randomSeed\)";
  int expected=lights.Contains("void mh_official_fog_lighting_rng(",StringComparison.Ordinal)?8:4;
  if(Regex.Matches(lights,shadow).Count!=expected)throw new InvalidOperationException("Official fog subsurface shadow anchors drifted.");
  lights=Regex.Replace(lights,shadow,m=>{
   string V(string key)=>m.Groups[key].Value;
   bool main=V("direction")=="direction";
   string intensity=main?"c[97]":"intensity",penetration=main?"(int)c[122]":"(int)c[lk+33]",index=main?"-1":"li";
   return $"(useSss?mh_volume_sss_shadow(point,{V("direction")},{V("distance")},threshold,{intensity},{V("range")},{penetration},{index},c[scatteringStart+{V("scale")}],(int)c[scatteringStart+{V("steps")}],fogMaterial,cam,textureStart,displacementTexture,opticalAtlas,randomSeed):{m.Value})";
  });
  integration=Regex.Replace(integration,@"mh_official_fog_lighting(?:_rng)?\([^;]*?\);",m=>m.Value.Insert(m.Value.Length-2,",useSss,fogMaterial,reflectanceTexture"));
  return (lights,integration);
 }
 internal const string SubsurfaceVolume="""
int mh_volume_uses_sss(MH_C_STORAGE*c,int ts){
 int start=mh_scene_start(c,ts);
 MH_C_STORAGE*g=c+start;
 int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;
 if(g[root]!=11.0f)return 0;
 MH_C_STORAGE*base=c-(int)g[root+2];
 for(int i=0;i<=(int)g[root+5];i++){
  MH_C_STORAGE*entry=base+i*(int)g[root+3]+start;
  if(entry[root+49]!=0.0f)return 1;
 }
 return 0;
}
float mh_volume_sss_shadow(float3 point,float3 direction,float distance,float threshold,float intensity,float range,int penetrating,int index,float scale,int maximum,MH_C_STORAGE*c,__global const float*cam,int ts,__global const uchar*displacement,__global const uchar*opticalAtlas,__private int*seed){
 if(intensity<=1e-3f)return 0.0f;
 MhSceneLight light={0};light.range=range;light.penetrating=penetrating;
 int v=(int)cam[31],volume=index<0?(int)cam[v+35]:(int)cam[v+38+index*2],limited=0;
 return mh_sss_shadow(point,direction,distance,threshold,light,volume,scale,maximum,c,cam,ts,displacement,(float3)(0),opticalAtlas,0,(float3)(1),seed,&limited);
}
""";
 internal const string Scattering="""
float3 mh_volume_scatter(float3 light,float3 direction,float3 view,__constant float*c,int s){float cosine=dot(direction,view),blue=(1.0f+cosine*cosine)*c[s],mr=pow(cosine*.5f+.5f,15.0f)*c[s+1],mg=pow(cosine*.5f+.5f,10.0f)*c[s+1];return light*(float3)(1.0f,1.0f+.2f*blue,1.0f+2.0f*blue)*(float3)(1.0f+5.0f*mr,1.0f+mg,1.0f);}
""";
 internal const string VolumeLights="""
  int lightCount=(int)c[textureStart+53];for(int li=-1;li<lightCount;li++){
   int active=li<0?(int)cam[v+35]:(int)cam[v+38+li*2];if(!active)continue;float visibility=li<0?cam[v+36]:cam[v+39+li*2];MhSceneLight light=mh_scene_light_sample(li,point,c,textureStart,auxiliaryTexture,&randomSeed,1,threshold*c[16]*c[20]);if(!light.enabled||light.intensity<=0||visibility<=0)continue;float shadow=1;if(light.castShadow){if(light.intensity<=1e-3f)shadow=0;else shadow=mh_mc_fog_shadow(point,light.direction,light.distance,threshold,light.cone,light.penetrating,c[cloudStart+546],(int)c[cloudStart+547],c,textureStart,displacementTexture,light.range,cam,&randomSeed);}
   float3 radiance=mh_volume_scatter(light.radiance,light.direction,view,c,cloudStart+544);fogAccum+=radiance*shadow*step*visibility;visibleOpacity+=shadow*step*light.intensity*visibility;volumeAlpha+=shadow*step*light.intensity*visibility;
  }
""";
}

