// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Reflection;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb
{
 private static string Kleinian4DProgramSource(string source){
  int rotation=source.IndexOf(" p=g+s+128;if(p[1]!=0&&i>=p[2]&&i<p[3]){float4 angles=vload4(0,p+4)",source.IndexOf("float4 mh_kleinian4d_step_for_distance",StringComparison.Ordinal),StringComparison.Ordinal);
  int next=rotation<0?-1:source.IndexOf(" p=g+s+160;",rotation,StringComparison.Ordinal);
  if(rotation<0||next<0)throw new InvalidOperationException("Missing zero-rotation 4D block.");
  source=source[..rotation]+" // Fast-layout gate guarantees all six rotation angles equal zero.\r\n"+source[next..];
  const string signature="__attribute__((noinline)) MhSample mh_eval_graph(";
  int at=source.IndexOf(signature,StringComparison.Ordinal),start=source.IndexOf('{',at),end=start,depth=1;
  if(at<0)throw new InvalidOperationException("Missing 4D evaluator.");
  while(depth>0&&++end<source.Length){if(source[end]=='{')depth++;else if(source[end]=='}')depth--;}
  if(depth!=0)throw new InvalidOperationException("Malformed 4D evaluator.");
  source=source[..(start+1)]+"return mh_eval_kleinian4d(point,g);"+source[end..];
  return source.Replace(signature,"__attribute__((always_inline)) MhSample mh_eval_graph(",StringComparison.Ordinal)
   .Replace("__attribute__((noinline)) MhSample mh_eval_kleinian4d(","__attribute__((always_inline)) MhSample mh_eval_kleinian4d(",StringComparison.Ordinal);
 }
 private static string ReadEmbeddedShader(string name){using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Mandelhopper.Rebuild.Shaders."+name)??throw new InvalidOperationException("Missing shader resource: "+name);using var reader=new StreamReader(stream);var source=reader.ReadToEnd();if(name=="FieldAndRenderSource"){source=source.Replace("/* MH_ORBIT_INTERPRETER */",ReadEmbeddedShader("OrbitInterpreter"));source=source.Replace("/* MH_OFFICIAL_HYBRID */",Hybrid28GradientSource(op=>ExtractAboxOperation(source,op)));source=source.Replace("&&orbitState.customDistance==0)d=","&&orbitState.customDistance==0&&!(polynomialMethod<2&&mh_h28_gradient_supported(g,k)))d=");source=source.Replace("if(scatorGuard&&orbitState.logDistance!=0)","if(polynomialMethod<2&&orbitState.customDistance==0&&mh_h28_gradient_supported(g,k)){float grad=mh_h28_gradient_distance(point,r,min(it+1,(int)f[3]),f,g,k);d=grad>=0?grad:.5f*mh_newton_delta_distance(point,r,detail,min(it+1,(int)f[3]),f,g,k);}if(scatorGuard&&orbitState.logDistance!=0)");return source;}return name=="FieldAndRenderSource"?source.Replace("/* MH_ORBIT_INTERPRETER */",ReadEmbeddedShader("OrbitInterpreter")):source;}
 private static string BoxProgramSource(string source){
  // Only used for a single Orbit Field containing the supported atomic box steps.
  // Specialize the program family, never its parameter values.
  string Body(string text,string signature,string body){
   int at=text.IndexOf(signature,StringComparison.Ordinal);
   if(at<0)throw new InvalidOperationException("Missing box specialization function: "+signature);
   int start=text.IndexOf('{',at),end=start,depth=1;
   while(depth>0&&++end<text.Length){if(text[end]=='{')depth++;else if(text[end]=='}')depth--;}
   if(depth!=0)throw new InvalidOperationException("Malformed embedded shader.");
   return text[..(start+1)]+body+text[end..];
  }
  source=Body(source,"float4 mh_orbit_step(","return mh_box_orbit_step(z,g,k,i,de,color,cv,state);");
  source=Body(source,"float4 mh_orbit_tangent(","return v;");
  source=Body(source,"int mh_orbit_tree_fixed_point_safe(","return 0;");
  source=Body(source,"int mh_orbit_polynomial_tangent_supported(","return 0;");
  return source.Replace("if(type==5){","if(1){",StringComparison.Ordinal);
 }
}
