// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class TextureFractalizationShaderSource{
 internal const string Helper="""
// compute_fractal.cl calcModeCubeOrbitTrap, using the same Steps/Nine scheduler.
float3 mh_texture_domain(float3 point,__constant float*g,int k,int affineOnly){
 int tf=(int)g[k+95];if(tf>0){float4 p=(float4)(point,1);return (float3)(dot(vload4(0,g+tf),p),dot(vload4(0,g+tf+4),p),dot(vload4(0,g+tf+8),p));}
 if(tf<0){int at=-tf;if(!affineOnly)return mh_coordinates(point,g,at);for(int i=0;i<(int)g[at+1];i++){int op=at+2+i*14;if(g[op]==0.0f){float4 p=(float4)(point,1);point=(float3)(dot(vload4(0,g+op+1),p),dot(vload4(0,g+op+5),p),dot(vload4(0,g+op+9),p));}}}return point;
}
int mh_texture_binding(__constant float*g){
 for(int n=mh_graph_count(g)-1;n>=0;n--){int root=1+n*MH_NODE_STRIDE;if(g[root]==12.0f)return g[root+4]>0.0f?root:-1;}
 return -1;
}
float4 mh_texture_fractal(float3 point,__constant float*c){
 int ts=153+(int)c[146]*6;__constant float*g=c+mh_scene_start(c,ts);int root=mh_texture_binding(g);
 if(root<0)return (float4)(point,1);int k=1+((int)g[root+4]-1)*MH_NODE_STRIDE;
 point=mh_texture_domain(point,g,k,0);__constant float*f=g+k+6;float3 repeat=vload3(0,f+85);point=(float3)(mh_repeat_axis(point.x,repeat.x),mh_repeat_axis(point.y,repeat.y),mh_repeat_axis(point.z,repeat.z));float size=g[root+2];int begin=(int)g[root+3],maxN=(int)f[3];float4 z=(float4)(point,f[14]),cv=f[6]!=0.0f?(float4)(f[7],f[8],f[9],f[79]):z;cv*=(float4)(f[10],f[11],f[12],f[80]);float de=1,color=1;float4 aexionSeed=(float4)(0);float2 scaleState=(float2)(2,0);MhOrbitState state=mh_orbit_state();state.officialSeed=z;
 for(int it=0;it<maxN;it++){
  z=mh_orbit_step(z,g,k,it,&de,&color,cv,&aexionSeed,&scaleState,&state);int check=1;
  int base=(int)g[k+1];if(g[base]==253.0f){if(state.nineSelected<0)return (float4)(z.xyz,2);check=g[base+(1+state.nineSelected)*32+19]==0.0f;}
  if(check){float3 zz=z.xyz-point;if(it>=begin&&all(zz>(float3)(-size))&&all(zz<(float3)(size)))return (float4)(z.xyz,exp2((float)(it+1)));if(length(z)>size*100.0f)return (float4)((z/length(z)).xyz,exp2((float)(it+1)));}
 }
 return (float4)(z.xyz,exp2((float)(maxN+1)));
}
// TextureShader applies common placement after the cube orbit; repeat is only
// part of the initial orbit domain. Normal/roughness and Perlin do not call this.
float3 mh_texture_image_point(float3 point,__constant float*c){
 int ts=153+(int)c[146]*6;__constant float*g=c+mh_scene_start(c,ts);int root=mh_texture_binding(g);
 if(root<0)return point;int k=1+((int)g[root+4]-1)*MH_NODE_STRIDE;
 return mh_texture_domain(mh_texture_fractal(point,c).xyz,g,k,1);
}
float mh_perlin_value(float3 point,__constant float*c,int ps);
float mh_fractal_perlin(float3 point,__constant float*c,int ps){if(c[ps]==0.0f||c[ps+13]==0.0f)return mh_perlin_value(point,c,ps);return mh_perlin_value(mh_texture_fractal(point,c).xyz,c,ps);}
""";
 internal static string Build(string source){
  // Rewrite existing call sites before injecting the forwarding helper itself.
  source=source.Replace("mh_perlin_value(point,c,","mh_fractal_perlin(point,c,",StringComparison.Ordinal);
  int begin=source.IndexOf("MhSample mh_eval_graph(",StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",begin,StringComparison.Ordinal);if(begin<0||end<0)throw new InvalidOperationException("Texture orbit evaluator missing.");string body=source[begin..end];body=body.Replace("else if(type==11)","else if(type==12){stack[i]=stack[(int)g[k+1]];}else if(type==11)",StringComparison.Ordinal);source=source[..begin]+body+source[end..];
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");if(!scene.Success)throw new InvalidOperationException("Texture orbit scene boundary drift.");
  // Primitive/manual-step shader families have no official payload state.
  // Match the existing orbit-trap helper's capability check before seeding it.
  string helper=source.Contains("float4 officialSeed",StringComparison.Ordinal)?Helper:Helper.Replace("state.officialSeed=z;","",StringComparison.Ordinal);
  source=source.Insert(scene.Index+scene.Length,"\n"+helper+"\n");
  var uv=Regex.Match(source,@"float2 mh_material_uv\([^\r\n{]+\)\{");if(!uv.Success)throw new InvalidOperationException("Texture orbit UV boundary drift.");source=source.Insert(uv.Index+uv.Length,"point=mh_texture_fractal(point,c).xyz;");

  // The function declaration above contains pointer types, so only call sites
  // are changed. Preserve the actual Perlin evaluator and cloud coordinates.
  const string height="distance-=bump*c[ts+39];";if(!source.Contains(height,StringComparison.Ordinal))throw new InvalidOperationException("Texture orbit displacement height boundary drift.");return OfficialOpticalOriginShaderSource.Build(SignedOpticalShaderSource.Build(OpticalPerlinShaderSource.Build(OpticalTextureShaderSource.Build(TransparencyGradientShaderSource.Build(InteriorMediumShaderSource.Build(SceneTextureShaderSource.Build(source.Replace(height,"distance-=bump*c[ts+39]/mh_texture_fractal(point,c).w;",StringComparison.Ordinal))))))));
 }
}

