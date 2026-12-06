// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal static class TextureFractalizationPacking{
 internal static float[] Wrap(float[] graph,TextureFractalizationControls controls){
  controls.Validate();int count=(int)Math.Abs(graph[0]),payload=1+count*96;if(count>=64)throw new ArgumentException("Texture Fractalization requires one free scene graph node.");
  var result=new float[graph.Length+96];Array.Copy(graph,result,payload);Array.Copy(graph,payload,result,payload+96,graph.Length-payload);result[0]=Math.Sign(graph[0])*(count+1);
  for(int i=0;i<count;i++){int k=1+i*96;if(result[k]==5)result[k+1]+=96;int tf=(int)result[k+95];if(tf>0)result[k+95]+=96;else if(tf<0)result[k+95]-=96;}
  int chosen=0,seen=0;
  if(controls.Enabled){
   int requested=controls.OrbitIndex==0?1:controls.OrbitIndex;
   for(int node=0;node<count;node++)if(graph[1+node*96]==5&&++seen==requested)chosen=node+1;
   if(chosen==0||controls.OrbitIndex==0&&seen!=1)throw new ArgumentException("Texture Fractalization needs an unambiguous Steps orbit.");
  }
  result[payload]=12;result[payload+1]=count-1;result[payload+2]=(float)controls.CubeSize;result[payload+3]=controls.StartIteration;result[payload+4]=chosen;result[payload+94]=graph[1+(count-1)*96+94];return result;
 }
}
