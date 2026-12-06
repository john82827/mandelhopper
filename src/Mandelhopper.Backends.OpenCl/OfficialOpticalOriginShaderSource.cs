// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
// ray_recursion.cl: orbit DE has no signed-solid boundary contract. Its Q2
// camera starts outside; reflection starts along the new direction and outside;
// refraction starts along the incoming direction, with the inside state toggled.
// Pure signed primitives retain the separately validated native solid policy.
internal static class OfficialOpticalOriginShaderSource{
 internal static string Build(string source){
  if(!source.Contains("int mh_trans_spawn(",StringComparison.Ordinal))return source;
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  int at=source.IndexOf("int mh_trans_spawn(",StringComparison.Ordinal);
  string helper="int mh_optical_orbit_context("+storage+"*c,int ts){"+storage+"*g=c+mh_scene_start(c,ts);for(int i=0;i<mh_graph_count(g);i++)if(g[1+i*MH_NODE_STRIDE]==5.0f)return 1;return 0;}\nint mh_official_origin(float3 point,float3 direction,float threshold,__private float3*origin){*origin=point+direction*threshold;return all(isfinite(*origin));}\n";
  source=source.Insert(at,helper);
  const string initial="int inside=initialSample.signedDistance<0.0f||initialSample.distance<initialThreshold*.5f;";if(!source.Contains(initial,StringComparison.Ordinal))throw new InvalidOperationException("Official orbit initial optical state missing.");source=source.Replace(initial,initial+"if(official&&mh_optical_orbit_context(c,textureStart))inside=0;",StringComparison.Ordinal);
  const string reflected="mh_trans_spawn(point,reflected,geometricNormal,inside,threshold,c,textureStart,displacementTexture,&origin)";
  const string refracted="mh_trans_spawn(point,refracted,tir?geometricNormal:-geometricNormal,nextInside,threshold,c,textureStart,displacementTexture,&origin)";
  if(!source.Contains(reflected,StringComparison.Ordinal)||!source.Contains(refracted,StringComparison.Ordinal))throw new InvalidOperationException("Official orbit branch origin anchor missing.");
  source=source.Replace(reflected,"(mh_optical_orbit_context(c,textureStart)?mh_official_origin(point,reflected,threshold,&origin):"+reflected+")",StringComparison.Ordinal);
  source=source.Replace(refracted,"(mh_optical_orbit_context(c,textureStart)?mh_official_origin(point,view,threshold,&origin):"+refracted+")",StringComparison.Ordinal);
  const string reflectedState="rayInside[pending]=inside;rayModes[pending]=1;";if(!source.Contains(reflectedState,StringComparison.Ordinal))throw new InvalidOperationException("Official reflected inside state missing.");return source.Replace(reflectedState,"rayInside[pending]=mh_optical_orbit_context(c,textureStart)?0:inside;rayModes[pending]=1;",StringComparison.Ordinal);
 }
}
