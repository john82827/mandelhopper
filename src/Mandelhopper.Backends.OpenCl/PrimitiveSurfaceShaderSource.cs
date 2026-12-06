// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class PrimitiveSurfaceShaderSource{
 static string One(string s,string a,string b){int i=s.IndexOf(a,StringComparison.Ordinal);if(i<0||s.IndexOf(a,i+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Primitive surface anchor drift:"+a);return s[..i]+b+s[(i+a.Length)..];}
 internal static string Build(string source){
 source=One(source,"float3 start=eye, view;","int primitiveSurface=0;float3 start=eye, view;");
 int begin=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal),a=source.IndexOf("mh_gradient_point(",begin,StringComparison.Ordinal);if(a<0)throw new InvalidOperationException("Primitive palette call missing");int line=source.LastIndexOf('\n',a)+1;
 source=source.Insert(line,"        primitiveSurface=0;for(int pi=0;pi<mh_graph_count(accuracyGraph);pi++){int pk=1+pi*MH_NODE_STRIDE;if(accuracyGraph[pk]==2.0f&&accuracyGraph[pk+1]!=0.0f){MhSample owner=mh_eval_graph(point,c,accuracyGraph,threshold,0,(int)c[29]);if(owner.sourceNode>=0&&owner.sourceNode<mh_graph_count(accuracyGraph)){int ownerK=1+owner.sourceNode*MH_NODE_STRIDE;primitiveSurface=accuracyGraph[ownerK]==2.0f&&accuracyGraph[ownerK+1]!=0.0f;}break;}}\n");
 string kernel=source[begin..].Replace("mh_gradient_point(point,c,cam,","mh_gradient_point(point,c,cam,primitiveSurface,",StringComparison.Ordinal);source=source[..begin]+kernel;
 const string signature="float3 mh_gradient_point(float3 point,";int sig=source.IndexOf(signature,StringComparison.Ordinal),brace=source.IndexOf('{',sig);if(sig<0)throw new InvalidOperationException("Primitive gradient signature missing");
 string header=source[sig..(brace+1)];source=One(source,header,header.Replace("int gs,int ts,","int primitiveSurface,int gs,int ts,",StringComparison.Ordinal)+"if(primitiveSurface!=0){int base=ts+54+(int)c[ts+53]*35;return gs==base?(float3)(c[77],c[78],c[79]):(float3)(1);}");
 return source;
 }
}
