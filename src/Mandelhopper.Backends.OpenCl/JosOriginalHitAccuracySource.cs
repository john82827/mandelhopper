// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // The original native seven-step Jos orbit uses the same camera-independent
 // accuracy ceiling as the later axis variants, without changing its orbit/DE.
 // Apply only to the general program (and its transmission derivative), retaining
 // every specialized program byte-for-byte. V2/V3/V4 and custom layouts keep their policy.
 private static string JosOriginalHitAccuracySource(string source) {
  const string marker="    int kleinian4dAccuracy=";
  int index=source.IndexOf(marker,System.StringComparison.Ordinal);
  if(index<0)throw new System.InvalidOperationException("Missing Jos precision initialization");
  source=source.Insert(index,"    int josOriginalAccuracy=mh_graph_count(accuracyGraph)==1&&accuracyGraph[21]==0.0f&&accuracyGraph[6]==20.0f&&(int)accuracyGraph[(int)accuracyGraph[2]+32]==41;\n");
  const string cap="if(josAxisAccuracy||kleinian4dAccuracy)threshold=fmin(threshold,7.8125e-5f/c[20]);";
  if(source.Split(cap).Length!=3)throw new System.InvalidOperationException("Expected primary/shading precision contracts");
  source=source.Replace(cap,cap+"if(josOriginalAccuracy)threshold=fmin(threshold,7.8125e-5f/c[20]);");
  source=source.Insert(source.IndexOf("float mh_base_distance("),ReadEmbeddedShader("JosOriginalNormals")+"\n");
  const string normal="float3 normal=axisNormal?mh_jos_axis_normal(point,pkGraph,(float3)(0)):(float3)(0);";
  if(!source.Contains(normal))throw new System.InvalidOperationException("Missing normal contract");
  source=source.Replace(normal,"int josOriginalNormal=josOriginalAccuracy&&c[22]==1.0f&&c[28]==0.0f&&c[textureStart+36]==0.0f&&!(c[perlinStart+1056]!=0.0f&&c[perlinStart+1069]!=0.0f);float3 normal=josOriginalNormal?mh_jos_original_normal(point,pkGraph,(float3)(0)):axisNormal?mh_jos_axis_normal(point,pkGraph,(float3)(0)):(float3)(0);");
  source=source.Replace("if(!axisNormal||dot(normal,normal)==0.0f)","if((!axisNormal&&!josOriginalNormal)||dot(normal,normal)==0.0f)");
  return source.Replace("normal=axisNormal?mh_jos_boundary_normal(","normal=josOriginalNormal?mh_jos_original_boundary_normal(hitInside,hitOutside,pkGraph,normal):axisNormal?mh_jos_boundary_normal(");
 }
}
