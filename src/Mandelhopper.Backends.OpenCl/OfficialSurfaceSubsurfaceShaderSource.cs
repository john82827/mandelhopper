// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
// Surface AuxShadow and interior illumination must consult the same SSS material
// law. Its hard-shadow branch also handles the upstream flags that disable
// deterministic soft shadows, including fogCastShadows while fog is inactive.
internal static class OfficialSurfaceSubsurfaceShaderSource
{
 internal static string Build(string source)
 {
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  const string helper="""
int mh_surface_sss_active(MH_C_STORAGE*c,int ts){int root=mh_optical_root(c,ts);int cs=ts+54+(int)c[ts+53]*35+786+2112+70;return (root>=0&&c[root+49]!=0)||c[cs]!=0||c[62]!=0||c[24]!=0||c[23]!=0;}
float3 mh_surface_sss_shadow(float3 point,float3 direction,float distance,float threshold,float range,int penetrating,int volume,MH_C_STORAGE*c,__global const float*cam,int ts,__global const uchar*displacement,__global const uchar*opticalAtlas,float3 normal,int primitiveSurface,float3 reflectionTint,__private int*seed,__private int*failures){
 MhSceneLight light={0};light.range=range;light.penetrating=penetrating;int limited=0;
 float shadow=mh_sss_shadow(point,direction,distance,threshold,light,volume,1.0f,0,c,cam,ts,displacement,normal,opticalAtlas,primitiveSurface,reflectionTint,seed,&limited);
 if(limited)*failures|=1;return (float3)(shadow);
}
""";
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);
  if(kernel<0)throw new InvalidOperationException("Surface SSS kernel boundary missing.");
  string definition=helper.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);
  source=source.Insert(kernel,definition);
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");
  if(!scene.Success)throw new InvalidOperationException("Surface SSS declarations boundary missing.");
  source=source.Insert(scene.Index+scene.Length,"\n"+"int mh_surface_sss_active("+storage+"*c,int ts);\n"+definition[definition.IndexOf("float3 mh_surface_sss_shadow(",StringComparison.Ordinal)..definition.IndexOf('{',definition.IndexOf("float3 mh_surface_sss_shadow(",StringComparison.Ordinal))]+";\n");
  source=source.Replace("if(mh_mc_soft(cam))shadowLight=mh_mc_shadow_direction(light,",
   "if(mh_mc_soft(cam)&&(!official||!mh_surface_sss_active(c,textureStart)&&tan(c[123]*M_PI_F/180.0f)>0.0f))shadowLight=mh_mc_shadow_direction(light,",StringComparison.Ordinal);
  source=source.Replace("if(mh_mc_soft(cam))shadowLight=mh_mc_shadow_direction(auxLight,",
   "if(mh_mc_soft(cam)&&(!official||!mh_surface_sss_active(c,textureStart)&&mh_mc_shadow_range(lightType,c[lk+20],c[lk+24],lightDistance,c[lk+26])>0.0f))shadowLight=mh_mc_shadow_direction(auxLight,",StringComparison.Ordinal);
  const string pattern=@"mh_trans_shadow\(point\+normal\*\(2\.0f\*threshold\)\+(?<dir>light|auxLight|shadowLight)\*threshold,\k<dir>,(?<limit>limit|lightDistance),c,textureStart,displacementTexture,threshold,tr,&shadowFailures(?:,cam)?\)";
  int matches=0;
  source=Regex.Replace(source,pattern,m=>{
   matches++;bool main=m.Groups["limit"].Value=="limit";
   string range=main?"tan(c[123]*M_PI_F/180.0f)":"(lightType==0?tan(c[lk+26]):sqrt(c[lk+20])*c[lk+24]/lightDistance)";
   string penetration=main?"(int)c[122]":"(int)c[lk+33]";
   string volume=main?"(cam[31]>0?cam[(int)cam[31]+35]!=0:0)":"(cam[31]>0?cam[(int)cam[31]+38+li*2]!=0:0)";
   string tint=source.Contains("int primitiveSurface,float3 primitiveReflectionTint,",StringComparison.Ordinal)?"primitiveReflectionTint":"(float3)(1)";
   return "((official&&(mh_surface_sss_active(c,textureStart)||("+range+")<=0.0f))?mh_surface_sss_shadow(point,"+m.Groups["dir"].Value+","+m.Groups["limit"].Value+",threshold,"+range+","+penetration+","+volume+",c,cam,textureStart,displacementTexture,reflectanceTexture,normal,primitiveSurface,"+tint+",&randomSeed,&shadowFailures):"+m.Value+")";
  });
  if(matches==0)throw new InvalidOperationException("Surface SSS shadow calls missing.");
  return source;
 }
}
