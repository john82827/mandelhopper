// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class OfficialBooleanShaderSource{
 internal const string Helper="""
// Pinned calculate_distance.cl booleanOperatorSUB / primitives.cl SUB.
// y=1 retains primary ownership; y=0 selects the cutter near its surface.
float2 mh_official_sub(float a,float b,float detail,int normalMode){float d=a;int primary=1;float limit=1.5f;if(a<detail){if(b<detail*limit*1.5f)primary=0;if(b<detail*limit){d=normalMode?fmax(detail*limit-b,a):detail*limit;}else{d=fmax(detail*limit-b,a);if(d<0.0f)d=0.0f;}}return (float2)(d,(float)primary);}
""";
 internal static string Build(string source){
  int begin=source.IndexOf("MhSample mh_eval_graph(",StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",begin,StringComparison.Ordinal);if(begin<0||end<0)throw new InvalidOperationException("Official Boolean evaluator boundary missing");string body=source[begin..end];
  const string finish="out=chooseA?a:b;out.distance=d;out.signedDistance=sd;stack[i]=out;";if(!body.Contains(finish,StringComparison.Ordinal))throw new InvalidOperationException("Official Boolean selection anchor drift");
  const string evaluation="if(g[k+6]>0.0f&&op>=2){int signedCutter=((int)g[k+6]&2)!=0;float first=op==2?a.distance:b.distance;float cutter=op==2?(signedCutter?b.signedDistance:b.distance):(signedCutter?a.signedDistance:a.distance);float2 result=mh_official_sub(first,cutter,detail,normalMode);d=result.x;sd=d;chooseA=op==2?(int)result.y:1-(int)result.y;}";
  body=body.Replace(finish,evaluation+finish,StringComparison.Ordinal);source=source[..begin]+body+source[end..];int at=source.IndexOf("__attribute__((noinline)) MhSample mh_eval_graph(",StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Official Boolean helper declaration missing");return source.Insert(at,Helper+"\n");
 }
}
