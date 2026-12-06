// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class InteriorMediumShaderSource{
 internal const string Helper="""
float mh_medium_transmission(float depth,float delta,float transparency,int maximum,int monteCarlo,__private int*seed,__private int*limited){
 if(depth<=0.0f)return 1.0f;float startStep=fmin(fmax(depth/10.0f,delta),delta*100.0f),endStep=transparency*delta,step=startStep,scan=0.0f,remaining=1.0f;int i;
 for(i=0;i<maximum;i++){if(scan>=depth)break;float opacity=fmin((-1.0f+1.0f/transparency)*step,1.0f);remaining*=1.0f-opacity;step=fmax((endStep-startStep)*(scan/depth)+startStep,fmax(depth/1000.0f,1.0e-6f));if(monteCarlo)step*=1.0f-mh_random(1000,seed)/4000.0f;scan+=step;}
 if(scan<depth)*limited=1;return remaining;
}
""";
 internal static string Build(string source){
  if(!source.Contains("float3 pathColour=",StringComparison.Ordinal))return source;
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);if(kernel<0)throw new InvalidOperationException("Interior Medium render boundary missing.");bool tint=source.Contains("int primitiveSurface,float3 primitiveReflectionTint,",StringComparison.Ordinal);string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";string lights=source.Contains("} MhSceneLight;",StringComparison.Ordinal)?"":SceneLightSamplingShaderSource.Helper;source=source.Insert(kernel,Helper+"\n"+(lights+SubsurfaceShaderSource.Helper(tint)+ColoredInteriorShaderSource.Helper(tint)).Replace("MH_C_STORAGE",storage,StringComparison.Ordinal)+"\n");
  const string anchor="if(inside)pathWeight*=exp(-c[tr+2]*fmax(scan,0.0f)*((float3)(1)-(float3)(c[tr+3],c[tr+4],c[tr+5])));";if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Interior Medium segment boundary drifted.");
  string apply="""
if(inside){__constant float*mediumGraph=c+mh_scene_start(c,textureStart);int mediumRoot=1+(mh_graph_count(mediumGraph)-1)*MH_NODE_STRIDE;if(mediumGraph[mediumRoot]==11.0f&&mediumGraph[mediumRoot+42]!=0.0f){int limited=0,maximum=mediumGraph[mediumRoot+47]>0.0f?(int)mediumGraph[mediumRoot+47]:(int)c[18];float depth=found?fmin(scan,c[19]):c[19],delta=mh_threshold(point,eye,cam,c);float remaining=mh_medium_transmission(depth,delta,mediumGraph[mediumRoot+43],maximum,cam[29]>0.0f,&randomSeed,&limited);pathColour+=pathWeight*vload3(0,mediumGraph+mediumRoot+44)*(1.0f-remaining);pathWeight*=remaining;if(limited)officialFlags|=512;}}
""";
  const string oldFold="float remaining=mh_medium_transmission(depth,delta,mediumGraph[mediumRoot+43],maximum,cam[29]>0.0f,&randomSeed,&limited);pathColour+=pathWeight*vload3(0,mediumGraph+mediumRoot+44)*(1.0f-remaining);";
  string newFold="float remaining;float3 mediumEmission;if(mediumGraph[mediumRoot+49]!=0.0f)remaining=mh_medium_sss(point,view,depth,delta,maximum,geometricNormal,reflectanceTexture,c,cam,textureStart,primitiveSurface,"+(tint?"primitiveReflectionTint":"(float3)(1)")+",auxiliaryTexture,displacementTexture,&randomSeed,&limited,&mediumEmission);else if(mediumGraph[mediumRoot+48]!=0.0f||mediumGraph[mediumRoot+90]!=0.0f||mediumGraph[mediumRoot+91]!=0.0f||mediumGraph[mediumRoot+63]>0.0f)remaining=mh_medium_color(point,view,depth,delta,maximum,geometricNormal,reflectanceTexture,c,cam,textureStart,primitiveSurface,"+(tint?"primitiveReflectionTint":"(float3)(1)")+",&randomSeed,&limited,&mediumEmission);else{remaining=mh_medium_transmission(depth,delta,mediumGraph[mediumRoot+43],maximum,cam[29]>0.0f,&randomSeed,&limited);mediumEmission=vload3(0,mediumGraph+mediumRoot+44)*(1.0f-remaining);}pathColour+=pathWeight*mediumEmission;";
  if(!apply.Contains(oldFold,StringComparison.Ordinal))throw new InvalidOperationException("Colored interior composition anchor missing.");apply=apply.Replace(oldFold,newFold,StringComparison.Ordinal);
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");if(!scene.Success)throw new InvalidOperationException("Interior Medium prototype boundary missing.");source=source.Insert(scene.Index+scene.Length,"\nfloat mh_medium_transmission(float depth,float delta,float transparency,int maximum,int monteCarlo,__private int*seed,__private int*limited);\n"+ColoredInteriorShaderSource.Signature.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal)+";\n"+SubsurfaceShaderSource.Signature.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal)+";\n");
  // The exit interface can belong to a different CSG object. Track the
  // material selected at entry alongside each saved optical ray.
  source=source.Replace("int rayInside[33],rayDepths[33],rayModes[33];",
   "int rayInside[33],rayDepths[33],rayModes[33],rayMedium[33];int mediumOffset=inside&&cam[30]>0?(int)(mh_object_material_at(start,sceneC,textureStart,initialThreshold)-sceneC):0;",StringComparison.Ordinal);
  source=source.Replace("inside=rayInside[pending];","inside=rayInside[pending];mediumOffset=rayMedium[pending];",StringComparison.Ordinal);
  source=source.Replace("rayDepths[pending]=rayDepth+1;++pending;","rayDepths[pending]=rayDepth+1;rayMedium[pending]=inside?mediumOffset:0;++pending;",StringComparison.Ordinal);
  source=source.Replace("pathWeight=transWeight;inside=nextInside;","pathWeight=transWeight;mediumOffset=nextInside?(int)(c-sceneC):0;inside=nextInside;",StringComparison.Ordinal);
  apply=apply.Replace("if(inside){__constant float*mediumGraph=c+mh_scene_start(c,textureStart);",
   "if(inside){__constant float*mediumGraph=mediumC+mh_scene_start(mediumC,textureStart);",StringComparison.Ordinal)
   .Replace("reflectanceTexture,c,cam,textureStart","reflectanceTexture,mediumC,cam,textureStart",StringComparison.Ordinal);
  string absorption=anchor.Replace("c[tr+","mediumC[tr+",StringComparison.Ordinal);
  const string eta="float eta=inside?materialIor:1.0f/materialIor; // Q2 interface IOR";
  const string fresnel="inside?materialIor:1.0f,inside?1.0f:materialIor";
  if(!source.Contains(eta,StringComparison.Ordinal)||!source.Contains(fresnel,StringComparison.Ordinal))throw new InvalidOperationException("Interior Medium refraction boundary drifted.");
  source=source.Replace(eta,"float incidentIor=inside?mediumC[tr+1]/spectralIorDivisor:1.0f;float transmittedIor=inside?1.0f:materialIor;float eta=incidentIor/transmittedIor;",StringComparison.Ordinal)
   .Replace(fresnel,"incidentIor,transmittedIor",StringComparison.Ordinal);
  return source.Replace(anchor,"__constant float*mediumC=cam[30]>0.0f?sceneC+mediumOffset:c;"+apply+"\n"+absorption,StringComparison.Ordinal);
 }
}
