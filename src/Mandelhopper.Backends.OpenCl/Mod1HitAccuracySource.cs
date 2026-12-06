// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // The paired thumbnail's intended frame is a finite-tolerance rendering of
 // the Menger/rational Hybrid. Pixel-derived tolerance chooses a different DE
 // contour when the camera approaches. Use a camera-independent world contour
 // (0.01/Detail), analogous to upstream constant_DE_threshold. The normal's
 // finite-difference stencil is independent: use the pixel footprint, bounded
 // by the contour scale, so a near view does not average away smaller holes.
 // Orbit/DE/math remain unchanged; this is display precision, not exact SDF.
 // Inject only into general and layout42, preserving45 other shader keys.
 private static string Mod1HitAccuracySource(string source){
  const string helper="""
int mh_mod1_rational_hit_accuracy(__constant float*g){
 if(mh_graph_count(g)!=1||(int)g[1]!=5)return 0;
 int base=(int)g[2],count=(int)g[3];if(count<=0||(int)g[base]!=234)return 0;
 for(int n=0;n<count;n++){__constant float*p=g+base+n*32;
  if((int)p[0]==251&&p[1]!=0&&p[2]<p[3]&&(int)p[12]==2&&p[15]<p[16])return 1;
 }return 0;
}
""";
  source=source.Insert(source.IndexOf("float mh_base_distance("),helper+"\n");
  source=source.Replace("float3 point=start; float step=0", "int mod1RationalAccuracy=mh_mod1_rational_hit_accuracy(accuracyGraph);\n    float3 point=start; float step=0");
  const string existing="if(josAxisAccuracy||kleinian4dAccuracy)threshold=fmin(threshold,7.8125e-5f/c[20]);";
  int primary=source.IndexOf(existing,System.StringComparison.Ordinal);
  if(primary<0)throw new System.InvalidOperationException("Missing primary threshold contract");
  // Shadow/AO use the selected contour. Only the normal stencil is smaller;
  // do not substitute pixel tolerance for intersection and lose the frame.
  int shade=source.IndexOf(existing,primary+existing.Length,System.StringComparison.Ordinal);
  if(shade<0)throw new System.InvalidOperationException("Missing shading threshold contract");
  source=source.Insert(shade+existing.Length,"if(mod1RationalAccuracy)threshold=1.0e-2f/c[20];");
  source=source.Insert(primary+existing.Length,"if(mod1RationalAccuracy)threshold=1.0e-2f/c[20];");
  source=source.Replace("float delta=threshold*c[22];","float delta=threshold*c[22];if(mod1RationalAccuracy)delta=fmin(delta,fmax(2.0f*mh_threshold(point,eye,cam,c)*c[22],1.0e-4f));");
  return source;
 }
}
