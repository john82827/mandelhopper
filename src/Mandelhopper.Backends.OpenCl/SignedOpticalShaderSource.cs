// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
// Preserve the upstream per-node max(result,0), including negative transmitted
// weights when HDR reflectance exceeds one. A final image clamp is insufficient.
internal static class SignedOpticalShaderSource{
 internal const string Fold="""
void mh_signed_close(__private float3*color,__private float3*baseline,__private float3*weight,__private int*valid,int depth,int minimum){for(int d=depth;d>=minimum;d--)if(valid[d]){float3 contribution=*color-baseline[d];*color=baseline[d]+select(fmax(contribution,(float3)(0)),fmin(contribution,(float3)(0)),weight[d]<(float3)(0));valid[d]=0;}}
""";
 internal static string Build(string source){
  if(!source.Contains("float3 transWeight=",StringComparison.Ordinal)||!source.Contains("float3 reflectRgb=fmax(",StringComparison.Ordinal))return source;
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  const string material="""
int mh_signed_optical_material(MH_C_STORAGE*c,int ts){
 int es=ts-6;if(c[es+3]>1||c[ts+32]!=0||c[ts+18]!=0)return 1;
 int reflectNoise=mh_perlin_start(c,ts)+3*528;if(c[reflectNoise]!=0&&c[reflectNoise+13]!=0&&c[reflectNoise+14]>1)return 1;
 int root=mh_optical_root(c,ts);if(root<0)return 0;
 if(c[root+90]!=0&&(c[root+88]>1||c[root+92]>1))return 1;
 if(c[root+91]!=0&&(c[root+89]>1||c[root+93]>1))return 1;
 int noise=(int)c[root+63];
 if(noise>0&&c[noise]!=0&&c[noise+13]!=0&&(c[noise+14]>1||c[noise+528]>1))return 1;
 return 0;
}
int mh_signed_optical_scene(MH_C_STORAGE*c,int ts){
 if(mh_signed_optical_material(c,ts))return 1;
 int root=mh_optical_root(c,ts);if(root<0)return 0;
 MH_C_STORAGE*base=c-(int)c[root+2];
 for(int i=0;i<(int)c[root+5];i++)if(mh_signed_optical_material(base+(i+1)*(int)c[root+3],ts))return 1;
 return 0;
}
""";
  string helper="int mh_optical_root("+storage+"*c,int ts);\nint mh_perlin_start("+storage+"*c,int ts);\n"+material.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal)+Fold;
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");if(!scene.Success)throw new InvalidOperationException("Signed optical declaration boundary missing.");source=source.Insert(scene.Index+scene.Length,"\n"+helper);
  const string declarations="int pending=0,rayDepth=0,officialFlags=0,officialDone=0,rayReflection=0;";
  if(!source.Contains(declarations,StringComparison.Ordinal))throw new InvalidOperationException("Signed optical traversal state missing.");source=source.Replace(declarations,declarations+"int signedOptical=official&&mh_signed_optical_scene(c,textureStart);float3 signedBaseline[33],signedWeight[33];int signedValid[33];if(signedOptical)for(int si=0;si<33;si++)signedValid[si]=0;",StringComparison.Ordinal);
  int count=0;var branches=Regex.Matches(source,@"if\(official\)\{\s*trEvents=event\+1;");
  for(int n=branches.Count-1;n>=0;n--){var branch=branches[n];int begin=branch.Index+source[branch.Index..].IndexOf('{')+1,end=begin,d=1;while(d>0&&end<source.Length){if(source[end]=='{')d++;else if(source[end]=='}')d--;end++;}if(d!=0)throw new InvalidOperationException("Signed optical branch unbalanced.");string body=source[begin..(end-1)];
   const string local="pathColour+=pathWeight*(fogAccum+fogTrans*colour*localWeight);";if(!body.Contains(local,StringComparison.Ordinal))throw new InvalidOperationException("Signed optical local radiance missing.");body=body.Replace(local,"if(signedOptical){signedBaseline[rayDepth]=pathColour+pathWeight*fogAccum;signedWeight[rayDepth]=pathWeight*fogTrans;signedValid[rayDepth]=1;}"+local,StringComparison.Ordinal);
   const string finish="if(pending==0){officialDone=1;trStop=officialFlags;break;}";body=body.Replace(finish,"if(pending==0){if(signedOptical)mh_signed_close(&pathColour,signedBaseline,signedWeight,signedValid,rayDepth,0);officialDone=1;trStop=officialFlags;break;}",StringComparison.Ordinal);
   const string pop="--pending;start=rayStarts[pending];";body=body.Replace(pop,"if(signedOptical)mh_signed_close(&pathColour,signedBaseline,signedWeight,signedValid,rayDepth,rayDepths[pending-1]);"+pop,StringComparison.Ordinal);
   body=body.Replace("if(any(transWeight>(float3)(0)))","if(signedOptical?any(transWeight!=(float3)(0)):any(transWeight>(float3)(0)))",StringComparison.Ordinal).Replace("if(any(refWeight>(float3)(0)))","if(signedOptical?any(refWeight!=(float3)(0)):any(refWeight>(float3)(0)))",StringComparison.Ordinal);
   source=source[..begin]+body+source[(end-1)..];count++;
  }
  if(count==0)throw new InvalidOperationException("Signed optical completion branch missing.");
  source=Regex.Replace(source,@"\b(lossDepth|lossRays|lossSteps|lossInterface)\+=([^;]+);",m=>m.Groups[1].Value+"+=(signedOptical?fabs("+m.Groups[2].Value+"):("+m.Groups[2].Value+"));");
  const string final="if((shadowFailures&1)!=0)officialFlags|=128;";if(!source.Contains(final,StringComparison.Ordinal))throw new InvalidOperationException("Signed optical final reduction missing.");return source.Replace(final,"if(signedOptical&&!officialDone)mh_signed_close(&pathColour,signedBaseline,signedWeight,signedValid,rayDepth,0);"+final,StringComparison.Ordinal);
 }
}
