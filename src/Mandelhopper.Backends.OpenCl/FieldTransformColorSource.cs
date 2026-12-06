// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb {
 // General / transmission-general only: preserve all specialized source/cache keys.
 private static string FieldTransformColorSource(string source){
  const string sample="float signedDistance; } MhSample;";
  if(!source.Contains(sample))throw new InvalidOperationException("Missing Field color provenance sample contract.");
  source=source.Replace(sample,"float signedDistance; int sourceNode; } MhSample;");
  const string signature="__attribute__((noinline)) MhSample mh_eval_graph(";
  int start=source.IndexOf(signature,StringComparison.Ordinal),end=source.IndexOf("MhSample mh_field(",start,StringComparison.Ordinal);
  if(start<0||end<0)throw new InvalidOperationException("Missing color provenance evaluator.");
  string eval=source[start..end];
  const string tail="    MhSample result=count>0?stack[count-1]";
  int result=eval.IndexOf(tail,StringComparison.Ordinal),close=eval.LastIndexOf("    }",result,StringComparison.Ordinal);
  if(result<0||close<0)throw new InvalidOperationException("Missing evaluator provenance tail.");
  eval=eval.Insert(close,"        if(type==1||type==2||type==4||type==5)stack[i].sourceNode=i;\n");
  eval=eval.Replace("metadata.signedDistance=result.signedDistance;return metadata;","metadata.signedDistance=result.signedDistance;metadata.sourceNode=result.sourceNode;return metadata;");
  source=source[..start]+eval+source[end..];
  const string color="float mh_color_index(float3 point,__constant float *c,int cs,int ts){";
  start=source.IndexOf(color,StringComparison.Ordinal);end=source.IndexOf("    float4 z=(float4)(point.x",start,StringComparison.Ordinal);
  if(start<0||end<0)throw new InvalidOperationException("Missing coloring coordinate/selection contract.");
  string head=source[start..end];
  const string formula="if(type==1||type==4||type==5){f=g+k+6;";
  if(!head.Contains(formula))throw new InvalidOperationException("Missing formula color selector.");
  head=head.Replace("    int formulaType=1,kind=0,programK=0;", """
    int formulaType=1,kind=0,programK=0;
    // Root slot94 marks a graph containing scene transforms and counts its leaves.
    // Old graphs retain their existing first-formula color policy and perform no extra DE query.
    int count=mh_graph_count(g),placed=count>0?(int)g[1+(count-1)*MH_NODE_STRIDE+94]:0;
    int ownerK=-1,wantedK=-1;
    if(placed>1){MhSample owner=mh_eval_graph(point,c,g,1.0e-6f,0,(int)c[29]);if(owner.sourceNode>=0&&owner.sourceNode<count)ownerK=1+owner.sourceNode*MH_NODE_STRIDE;}
    else if(placed==1){for(int node=0;node<count;node++){int k=1+node*MH_NODE_STRIDE,type=(int)g[k];if(type==1||type==2||type==4||type==5){ownerK=k;break;}}}
    if(ownerK>=1){int type=(int)g[ownerK];if(type==1||type==4||type==5)wantedK=ownerK;}
""");
  head=head.Replace(formula,"if((type==1||type==4||type==5)&&(wantedK<0||k==wantedK)){f=g+k+6;");
  head+="    if(placed!=0){int k=ownerK>=1?ownerK:programK;int tf=k>=1?(int)g[k+95]:0;if(tf>0){float4 hp=(float4)(point,1);point=(float3)(dot(vload4(0,g+tf),hp),dot(vload4(0,g+tf+4),hp),dot(vload4(0,g+tf+8),hp));}}\n";
  source=source[..start]+head+source[end..];
  // Low-level diagnostic kernel. Never invoked by Preview/Capture; lets tests compare
  // the actual coloring orbit, independently of camera-hit tolerance and scene lighting.
  return source+"""

__kernel void probe_field_color(__global const float *p,__constant float *c,__global float *o){
 int i=get_global_id(0);float3 point=vload4(i,p).xyz;__constant float*g=c+mh_scene_start(c,512);
 MhSample sample=mh_eval_graph(point,c,g,1.0e-6f,0,(int)c[29]);int k=i*8;
 o[k]=mh_color_index(point,c,32,512);o[k+1]=(float)sample.sourceNode;o[k+2]=sample.distance;
 for(int j=3;j<8;j++)o[k+j]=0.0f;
}
""";
 }
}
