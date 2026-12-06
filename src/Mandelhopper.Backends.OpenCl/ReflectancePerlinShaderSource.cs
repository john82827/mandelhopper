// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
// ray_recursion.cl uses reflectionsColor before PerlinNoiseForReflectance.
// Its Perlin gradient is enabled independently of surface palette coloring.
internal static class ReflectancePerlinShaderSource
{
 internal static string Build(string source)
 {
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  bool tint=source.Contains("int primitiveSurface,float3 primitiveReflectionTint,",StringComparison.Ordinal);
  string gradientCall="mh_gradient_point(point,c,cam,primitiveSurface,"+(tint?"primitiveReflectionTint,":"")+"colorStart+655,textureStart,(float3)(1))";
  string baseCall="mh_reflectance_perlin_base(point,c,cam,textureStart,primitiveSurface,"+(tint?"primitiveReflectionTint":"(float3)(1)")+",colorStart+655)";
  if(!source.Contains(gradientCall,StringComparison.Ordinal))throw new InvalidOperationException("Reflectance Perlin base boundary missing.");
  source=source.Replace(gradientCall,baseCall,StringComparison.Ordinal);
  string signature="float3 mh_reflectance_perlin_base(float3 point,"+storage+"*c,__global const float*cam,int ts,int primitiveSurface,float3 tint,int gs)";
  string helper=signature+"{int noise=mh_perlin_start(c,ts)+3*528;if(c[noise]!=0&&c[noise+13]!=0)return tint;return mh_gradient_point(point,c,cam,primitiveSurface,"+(tint?"tint,":"")+"gs,ts,(float3)(1));}\n";
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");
  if(!scene.Success)throw new InvalidOperationException("Reflectance Perlin declarations missing.");
  source=source.Insert(scene.Index+scene.Length,"\n"+signature+";\n");
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);
  if(kernel<0)throw new InvalidOperationException("Reflectance Perlin kernel missing.");
  source=source.Insert(kernel,helper);
  const string anchor="float reflectAvg=(reflectRgb.x+reflectRgb.y+reflectRgb.z)/3.0f;";
  if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Reflectance Perlin blend missing.");
  const string modulation="""
int reflectNoise=mh_perlin_start(c,textureStart)+3*528;
if(c[reflectNoise]!=0&&c[reflectNoise+13]!=0){
 float value=mh_fractal_perlin(point,c,reflectNoise);if(c[reflectNoise+15]!=0)value=1.0f-value;
 float3 modulation=mh_gradient_value(value,c,cam,colorStart+655,(float3)(value));
 reflectRgb*=modulation*c[reflectNoise+14]+(1.0f-c[reflectNoise+14]);
}
""";
  return source.Replace(anchor,modulation+anchor,StringComparison.Ordinal);
 }
}
