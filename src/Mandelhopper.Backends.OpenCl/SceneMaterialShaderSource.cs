// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class SceneMaterialShaderSource{
 static string One(string s,string a,string b){int i=s.IndexOf(a,StringComparison.Ordinal);if(i<0||s.IndexOf(a,i+a.Length,StringComparison.Ordinal)>=0)throw new InvalidOperationException("Scene material anchor drift:"+a);return s[..i]+b+s[(i+a.Length)..];}
 internal static string Build(string source){
 // The final read-only global ABI conversion includes this pointer declaration.
 source=One(source,"float3 start=eye, view;","__constant float*sceneC=c;float3 start=eye, view;");
 const string anchor="        primitiveSurface=0;for(";
 string select="""
        if(cam[30]>0.0f){int mt=(int)cam[30],baseId=(int)cam[mt+1],materialId=baseId;MhSample materialOwner=mh_eval_graph(point,sceneC,accuracyGraph,threshold,0,(int)sceneC[29]);if(materialOwner.sourceNode>=0&&materialOwner.sourceNode<mh_graph_count(accuracyGraph)){int mk=1+materialOwner.sourceNode*MH_NODE_STRIDE;if(accuracyGraph[mk]==2.0f){materialId=(int)accuracyGraph[mk+2];if(materialId==0)materialId=1;}else if(accuracyGraph[mk]==5.0f&&accuracyGraph[mk+7]>0.0f)materialId=(int)accuracyGraph[mk+7];}c=sceneC;for(int mi=0;mi<(int)cam[mt];mi++)if((int)cam[mt+2+mi*2]==materialId){c=sceneC+(int)cam[mt+3+mi*2];break;}}
""";
 // The optical marcher evaluates a new material at every hit. Reflection-only
 // scenes need the selected object's IOR for its Fresnel term, not the base IOR.
 if(source.Contains("float spectralIorDivisor=",StringComparison.Ordinal))select+="\n        if(cam[30]>0.0f)materialIor=c[tr+1]/spectralIorDivisor;\n";
 source=One(source,anchor,select+"\n"+anchor);
 if(source.Contains("float3 mh_trans_shadow(",StringComparison.Ordinal)){
  int at=source.IndexOf("float3 mh_trans_shadow(",StringComparison.Ordinal);
  const string helper="""
int mh_object_material_context(__constant float*c,int ts){__constant float*g=c+mh_scene_start(c,ts);return g[1+(mh_graph_count(g)-1)*MH_NODE_STRIDE]==11.0f;}
__constant float*mh_object_material_at(float3 point,__constant float*c,int ts,float threshold){__constant float*g=c+mh_scene_start(c,ts);int count=mh_graph_count(g),root=1+(count-1)*MH_NODE_STRIDE;if(g[root]!=11.0f)return c;if(g[root+5]<=0.0f)return c-(int)g[root+2];MhSample owner=mh_eval_graph(point,c,g,threshold,0,(int)c[29]);int id=(int)g[root+4];if(owner.sourceNode>=0&&owner.sourceNode<count){int k=1+owner.sourceNode*MH_NODE_STRIDE;if(g[k]==2.0f)id=(int)g[k+2];else if(g[k]==5.0f&&g[k+7]>0.0f)id=(int)g[k+7];}__constant float*base=c-(int)g[root+2];for(int i=0;i<(int)g[root+5];i++)if((int)g[root+6+i]==id)return base+(i+1)*(int)g[root+3];return base;}
""";
  source=source.Insert(at,helper+"\n");
  source=One(source,"if(c[tr]>=1.0f&&c[tr+8]", "if(!mh_object_material_context(c,ts)&&c[tr]>=1.0f&&c[tr+8]");
  source=One(source,"weight*=c[tr];if(!inside", "c=mh_object_material_at(p,c,ts,threshold);weight*=c[tr];if(!inside");
  source=One(source,"int inside=initial.signedDistance<0.0f||initial.distance<threshold*.5f;","int inside=initial.signedDistance<0.0f||initial.distance<threshold*.5f;__constant float*medium=inside?mh_object_material_at(start,c,ts,threshold):c;");
  source=One(source,"if(nextInside)weight*=exp(-c[tr+2]*offset*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));","if(nextInside)medium=c;if(nextInside)weight*=exp(-medium[tr+2]*offset*((float3)(1)-vload3(0,medium+tr+3)));");
  source=One(source,"if(inside)weight*=exp(-c[tr+2]*step*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));","if(inside)weight*=exp(-medium[tr+2]*step*((float3)(1)-vload3(0,medium+tr+3)));");
 }
 return source;
 }
 // Primitive palettes intentionally suppress non-surface gradients. Official
 // ray_recursion.cl instead uses reflectionsColor for primitive reflectors,
 // even when a fractal reflectance gradient is authored. Keep that independent
 // RGB value outside the palette policy and select it with each object hit.
 internal static string FinishColoredReflection(string source){
  source=One(source,"__constant float*sceneC=c;float3 start=eye, view;","float3 primitiveReflectionTint=(float3)(1);__constant float*sceneC=c;float3 start=eye, view;");
  source=One(source,"c=sceneC;for(int mi=0;mi<(int)cam[mt];mi++)if((int)cam[mt+2+mi*2]==materialId){c=sceneC+(int)cam[mt+3+mi*2];break;}","c=sceneC;int tintStart=mt+2+(int)cam[mt]*2;primitiveReflectionTint=vload3(0,cam+tintStart);for(int mi=0;mi<(int)cam[mt];mi++)if((int)cam[mt+2+mi*2]==materialId){c=sceneC+(int)cam[mt+3+mi*2];primitiveReflectionTint=vload3(0,cam+tintStart+3*(mi+1));break;}");
  const string signature="int primitiveSurface,int gs,int ts,";
  source=One(source,signature,"int primitiveSurface,float3 primitiveReflectionTint,int gs,int ts,");
  source=source.Replace("mh_gradient_point(point,c,cam,primitiveSurface,","mh_gradient_point(point,c,cam,primitiveSurface,primitiveReflectionTint,",StringComparison.Ordinal);
  return One(source,"return gs==base?(float3)(c[77],c[78],c[79]):(float3)(1);","return gs==base?(float3)(c[77],c[78],c[79]):gs==base+655?primitiveReflectionTint:(float3)(1);");
 }
 internal static string FinishGi(string source)=>One(source,"surface,threshold,cam,c,","surface,threshold,cam,sceneC,");
}
