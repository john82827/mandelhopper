// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class TransparencyGradientShaderSource{
 internal static string Build(string source){
  if(!source.Contains("float3 transWeight=",StringComparison.Ordinal))return source;
  var signature=Regex.Match(source,@"float3 mh_gradient_point\([^)]*\)\{");if(!signature.Success)throw new InvalidOperationException("Transparency palette sampler missing.");
  int close=signature.Index+signature.Length,depth=1;while(depth>0&&close<source.Length){if(source[close]=='{')depth++;else if(source[close]=='}')depth--;close++;}
  bool tint=signature.Value.Contains("primitiveReflectionTint",StringComparison.Ordinal);string storage=signature.Value.Contains("__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  string helper="float3 mh_transparency_color(float3 point,"+storage+"*c,__global const float*cam,int ts,int primitiveSurface,float3 tint){"+storage+"*g=c+mh_scene_start(c,ts);int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;float3 fallback=vload3(0,c+ts+54+(int)c[ts+53]*35+786+2112+70+551+8);if(g[root]!=11.0f||g[root+62]<=0)return fallback;int gs=(int)g[root+62];if(c[gs]==0)return fallback;return mh_gradient_point(point,c,cam,primitiveSurface,"+(tint?"tint,":"")+"gs,ts,fallback);}";
  // The optical TC color is eight words into its existing 21-word block.
  // GI moves the scene boundary, but does not move that optical block.
  source=source.Insert(close,"\n"+helper+"\n");
  int position=0;const string anchor="if(official){";while((position=source.IndexOf(anchor,position,StringComparison.Ordinal))>=0){int begin=position+anchor.Length,end=begin,d=1;while(d>0&&end<source.Length){if(source[end]=='{')d++;else if(source[end]=='}')d--;end++;}string body=source[begin..(end-1)];if(body.Contains("float3 transWeight=",StringComparison.Ordinal)){
    const string color="(float3)(c[tr+8],c[tr+9],c[tr+10])";body=body.Replace(color,"transparencyColor",StringComparison.Ordinal);const string weight="float tw=c[tr]*reflectanceN";if(!body.Contains(weight,StringComparison.Ordinal))throw new InvalidOperationException("Transparency optical blend anchor missing.");body=body.Replace(weight,"float3 transparencyColor=mh_transparency_color(point,c,cam,textureStart,primitiveSurface,"+(tint?"primitiveReflectionTint":"(float3)(1)")+ ");\n        "+weight,StringComparison.Ordinal);source=source[..begin]+body+source[(end-1)..];position=begin+body.Length+1;
   }else position=end;
  }
  return source;
 }
}
