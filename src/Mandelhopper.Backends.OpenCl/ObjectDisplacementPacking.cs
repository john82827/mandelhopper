// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class ObjectDisplacementPacking{
 // Transport-only root, not a new authored geometry operation. Node payload
 // addresses move together; instruction-relative native ABI offsets stay exact.
 internal static float[] Wrap(float[] graph,SceneMaterialControls table)=>WrapContext(graph,table,true);
 internal static float[] WrapContext(float[] graph,SceneMaterialControls table,bool displacement,bool signedSmooth=false){
  int count=(int)Math.Abs(graph[0]),payload=1+count*96;if(count>=64)throw new ArgumentException("Per-object displacement requires one free scene graph node.");
  var result=new float[graph.Length+96];Array.Copy(graph,result,payload);Array.Copy(graph,payload,result,payload+96,graph.Length-payload);result[0]=Math.Sign(graph[0])*(count+1);
  for(int i=0;i<count;i++){int k=1+i*96;if(result[k]==5)result[k+1]+=96;int tf=(int)result[k+95];if(tf>0)result[k+95]+=96;else if(tf<0)result[k+95]-=96;}
  // The signed smooth variant uses the same boundary for exterior and interior rays.
  result[payload+40]=displacement?(signedSmooth?2:1):0;result[payload]=11;result[payload+1]=count-1;result[payload+4]=table.BaseId;result[payload+5]=table.Entries.Length;
  for(int i=0;i<table.Entries.Length;i++)result[payload+6+i]=table.Entries[i].Id;
  result[payload+94]=Enumerable.Range(0,count).Count(i=>graph[1+i*96] is 1 or 2 or 4 or 5);return result;
 }
 internal static void BindBlocks(float[] constants,int stride,int blocks,int graphStart){
  for(int block=0;block<blocks;block++){
   int offset=block*stride,at=offset+graphStart,count=(int)Math.Abs(constants[at]),root=at+1+(count-1)*96;
   if(count<2||count>64||root+95>=offset+stride||constants[root]!=11||constants[root+1]!=count-2)throw new InvalidOperationException("Object displacement graph root missing.");
   constants[root+2]=offset;constants[root+3]=stride;
  }
 }
}
