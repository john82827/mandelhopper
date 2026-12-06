// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
/// <summary>Only selected for source-backed nine-slot programs requesting a disabled
/// bailout slot. Old shader text/cache keys stay unchanged.</summary>
internal static class OfficialExitShaderSource {
 internal static string Apply(string source){
  string One(string from,string to){int at=source.IndexOf(from,StringComparison.Ordinal);if(at<0||source.IndexOf(from,at+from.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Official exit-policy anchor drift: "+from);source=source[..at]+to+source[(at+from.Length)..];return source;}
  const string helper="""
int mh_official_exit_enabled(__global const float*g,int k,MhOrbitState*state){int base=(int)g[k+1];if((int)g[base]!=253)return 1;int slot=state->nineSelected;return slot>=0&&slot<9&&g[base+(slot+1)*32+19]==0;}
int mh_official_exit_additional(__global const float*g,int k,MhOrbitState*state){int base=(int)g[k+1],slot=state->nineSelected;return (int)g[base]==253&&slot>=0&&slot<9&&g[base+(slot+1)*32+20]!=0;}
int mh_official_exit_box(__global const float*g,int k,MhOrbitState*state){int base=(int)g[k+1],slot=state->nineSelected;return (int)g[base]==253&&slot>=0&&slot<9&&g[base+(slot+1)*32+21]!=0;}
""";
  const string anchor="__attribute__((noinline)) float4 mh_orbit_step(";int at=source.IndexOf(anchor,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Exit-policy helper anchor missing");source=source.Insert(at,helper+"\n");
  One("if(radius>f[4]||(scatorGuard&&!all(isfinite(z))))","if(mh_official_exit_enabled(g,k,&orbitState)&&(radius>f[4]||(scatorGuard&&!all(isfinite(z)))))");
  One("if(profile==3||profile==4){maxiter=0;if(length(z-lastZ)/radius<.1f/f[4]||length(z-lastLastZ)/radius<.1f/f[4])break;}","if(mh_official_exit_enabled(g,k,&orbitState)&&mh_official_exit_additional(g,k,&orbitState)){maxiter=0;if(length(z-lastZ)/radius<.1f/f[4]||length(z-lastLastZ)/radius<.1f/f[4])break;}");
  One("if(mandelboxColorBailout&&algorithm==0){","if(!mh_official_exit_enabled(g,programK,&orbitState))continue;if(mh_official_exit_box(g,programK,&orbitState)&&algorithm==0){");
  One("colorMin=fmin(colorMin,len);if(aux.r>f[4])break;","colorMin=fmin(colorMin,len);if(aux.r>f[4]||((mh_official_exit_box(g,programK,&orbitState)||mh_official_exit_additional(g,programK,&orbitState))&&length(z-previousZ)/aux.r<1e-15f))break;");
  return source;
 }
}
