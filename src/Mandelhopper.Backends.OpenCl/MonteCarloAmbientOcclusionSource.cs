// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
/// <summary>shader_ambient_occlusion.cl: MC selects one AO vector per query;
/// deterministic rendering retains the original ordered directional average.</summary>
internal static class MonteCarloAmbientOcclusionSource{
 internal const string Replay="""
void mh_mc_ao_replay(__global const float*cam,__constant float*c,__private int*seed){if(cam[29]>0&&c[127]!=0.0f&&c[128]==1.0f&&(int)c[146]>0)mh_random((int)c[146]-1,seed);}
""";
 internal static string Build(string source){
  static string One(string s,string old,string value){int at=s.IndexOf(old,StringComparison.Ordinal);if(at<0||s.IndexOf(old,at+old.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("MC AO source boundary drift: "+old);return s[..at]+value+s[(at+old.Length)..];}
  var signature=Regex.Match(source,@"float3 mh_fog_ambient_occlusion\([^)]*\)");if(!signature.Success)throw new InvalidOperationException("MC fog AO declaration missing.");
  string storage=Regex.IsMatch(signature.Value,@"__global\s+const\s+float\s*\*\s*c\b")?"__global const float":"__constant float";
  source=One(source,signature.Value,Replay.Replace("__constant float",storage,StringComparison.Ordinal)+"\n"+signature.Value[..^1]+",__private int*aoRandomSeed)");
  source=One(source,"for(int i=0;i<count;i++){int k=147+i*6;","int aoFirst=cam[29]>0?mh_random(count-1,aoRandomSeed):0,aoEnd=cam[29]>0?aoFirst+1:count;for(int i=aoFirst;i<aoEnd;i++){int k=147+i*6;");
  source=One(source,"return sum/(float)count*c[129]","return (cam[29]>0?sum:sum/(float)count)*c[129]");
  source=One(source,"mh_fog_ambient_occlusion(point,eye,threshold,cam,c,textureStart,displacementTexture);","mh_fog_ambient_occlusion(point,eye,threshold,cam,c,textureStart,displacementTexture,&randomSeed);");
  source=One(source,"for(int ai=0;ai<aoCount;ai++){int vk=147+ai*6;","int aoFirst=mc>0&&aoCount>0?mh_random(aoCount-1,&randomSeed):0,aoEnd=mc>0&&aoCount>0?aoFirst+1:aoCount;for(int ai=aoFirst;ai<aoEnd;ai++){int vk=147+ai*6;");
  return One(source,"ambientOcclusion=(aoSum/aoCount)*c[129]","ambientOcclusion=(mc>0?aoSum:aoSum/aoCount)*c[129]");
 }
}
