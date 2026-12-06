// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class SceneNormalMappingShaderSource{
 internal const string BasisTransport="""
float3 mh_object_basis_world(float3 direction,__constant float*g,int offset){
 if(offset>0)return direction.x*vload3(0,g+offset)+direction.y*vload3(0,g+offset+4)+direction.z*vload3(0,g+offset+8);
 if(offset<0){
  int chain=-offset;
  for(int i=(int)g[chain+1]-1;i>=0;i--){
   int op=chain+2+i*14;
   if(g[op]==0.0f)direction=direction.x*vload3(0,g+op+1)+direction.y*vload3(0,g+op+5)+direction.z*vload3(0,g+op+9);
  }
 }
 return direction;
}
""";
 internal const string ObjectBasis="""
float3 objectRotation=(float3)(0);int orbitFrame=0;__constant float*g=c+mh_scene_start(c,ts);int count=mh_graph_count(g),root=1+(count-1)*MH_NODE_STRIDE;
if(g[root]==11.0f&&g[root+41]!=0.0f){MhSample owner=mh_eval_graph(point,c,g,1e-6f,0,(int)c[29]);if(owner.sourceNode>=0&&owner.sourceNode<count){int k=1+owner.sourceNode*MH_NODE_STRIDE;orbitFrame=(int)g[k+95];point=mh_object_field_domain(point,&normal,g,k);point=mh_object_texture_local(point,&normal,g,k);if(g[k]==2.0f)objectRotation=vload3(0,g+k+6+6)*M_PI_F/180.0f;}}
""";
 internal static string Build(string source){
  var basis=Regex.Match(source,@"void mh_material_basis\([^)]*\)\{");if(!basis.Success)throw new InvalidOperationException("Object normal-map basis missing.");int open=basis.Index+basis.Length,close=open,d=1;while(d>0&&close<source.Length){if(source[close]=='{')d++;else if(source[close]=='}')d--;close++;}string body=source[open..(close-1)];const string inverse="*texX=mh_inverse_texture_rotation(x,c,ms);";if(!body.Contains(inverse,StringComparison.Ordinal))throw new InvalidOperationException("Object normal-map inverse transform missing.");
  string rotate="x=mh_rotate_x(mh_rotate_y(mh_rotate_z(x,-objectRotation.z),-objectRotation.y),-objectRotation.x);y=mh_rotate_x(mh_rotate_y(mh_rotate_z(y,-objectRotation.z),-objectRotation.y),-objectRotation.x);";
  body=ObjectBasis+body.Replace(inverse,rotate+inverse,StringComparison.Ordinal)
   +"if(orbitFrame!=0){*texX=mh_object_basis_world(*texX,g,orbitFrame);*texY=mh_object_basis_world(*texY,g,orbitFrame);}";
  source=source[..basis.Index]+BasisTransport+"\n"+source[basis.Index..open]+body+source[(close-1)..];
  var normal=Regex.Match(source,@"float3 mh_normal_map\([^)]*\)\{");if(!normal.Success)throw new InvalidOperationException("Object normal-map sampler missing.");return source.Insert(normal.Index+normal.Length,"texture+=3*mh_object_texture_offset(c,ts,4);");
 }
}
