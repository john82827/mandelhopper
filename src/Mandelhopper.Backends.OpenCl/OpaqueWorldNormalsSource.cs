// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class OpaqueWorldNormalsSource{
 internal static string Build(string source){static string One(string s,string a,string b){int i=s.IndexOf(a,StringComparison.Ordinal);if(i<0||s.IndexOf(a,i+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Opaque normal anchor drift:"+a);return s[..i]+b+s[(i+a.Length)..];}source=One(source,"float3 start=eye, view;","float3 exportedWorldNormal=(float3)(0);float3 start=eye, view;");source=One(source,"        float3 ambientOcclusion=(float3)(0);","        exportedWorldNormal=all(isfinite(normal))?normal:(float3)(0);\n        float3 ambientOcclusion=(float3)(0);");source=One(source,"int k=localIndex*11;","int k=localIndex*14;");return One(source,"o[k+8]=aoBase.x;o[k+9]=aoBase.y;o[k+10]=aoBase.z;","o[k+8]=aoBase.x;o[k+9]=aoBase.y;o[k+10]=aoBase.z;o[k+11]=exportedWorldNormal.x;o[k+12]=exportedWorldNormal.y;o[k+13]=exportedWorldNormal.z;");}
}
