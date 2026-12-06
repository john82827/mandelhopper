// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class SceneTextureShaderSource{
 internal const string Coordinates="""
float3 mh_rotate_x(float3 v,float a);float3 mh_rotate_y(float3 v,float a);float3 mh_rotate_z(float3 v,float a);
float3 mh_primitive_texture_normal(float3 normal,__constant float*g,int k){
 float3 angle=vload3(0,g+k+12)*M_PI_F/180.0f;
 return mh_rotate_z(mh_rotate_y(mh_rotate_x(normal,angle.x),angle.y),angle.z);
}
float3 mh_object_texture_local(float3 point,float3*normal,__constant float*g,int k){
 if(g[k]==2.0f){__constant float*f=g+k+6;point-=vload3(0,f+3);float3 a=vload3(0,f+6)*M_PI_F/180.0f;point=mh_rotate_x(point,a.x);point=mh_rotate_y(point,a.y);point=mh_rotate_z(point,a.z);*normal=mh_primitive_texture_normal(*normal,g,k);float3 r=vload3(0,f+9);point=(float3)(mh_repeat_axis(point.x,r.x),mh_repeat_axis(point.y,r.y),mh_repeat_axis(point.z,r.z));int kind=(int)f[0];float3 size=(float3)(1);if(kind==3)size=(float3)(2*f[12]);else if(kind==4||kind==5||kind==11)size=vload3(0,f+12);else if(kind==6)size=(float3)(2*f[12],2*f[12],1);else if(kind==7||kind==8)size=(float3)(2*f[12],2*f[12],f[13]);else if(kind==9)size=(float3)(2*(f[12]+f[31]),2*(f[12]+f[31]),f[31]);else if(kind==10)size=(float3)(4*tan(f[34]*M_PI_F/720.0f)*f[35],f[35],f[13]);else if(kind==2)size=(float3)(f[36]*10,f[36]*10,f[36]*f[37]);point/=size;}
 return point;
}
// World-to-local affine rows; a normal uses the inverse transpose.
float3 mh_object_texture_normal(float3 normal,__constant float*frame){
 float3 x=vload3(0,frame),y=vload3(0,frame+4),z=vload3(0,frame+8);
 float3 cx=cross(y,z),cy=cross(z,x),cz=cross(x,y);
 float3 localNormal=(float3)(dot(cx,normal),dot(cy,normal),dot(cz,normal));
 float scale=fmax(fabs(localNormal.x),fmax(fabs(localNormal.y),fabs(localNormal.z)));
 return scale>0.0f?normalize(localNormal/scale)*sign(dot(x,cx)):normal;
}
float3 mh_texture_domain(float3 point,__constant float*g,int k,int affineOnly);
float4 mh_texture_fractal(float3 point,__constant float*c);
float3 mh_object_field_domain(float3 point,float3*normal,__constant float*g,int owner){
 int transform=(int)g[owner+95];
 point=mh_texture_domain(point,g,owner,0);
 if(transform>0)*normal=mh_object_texture_normal(*normal,g+transform);
 else if(transform<0){
  int chain=-transform,count=(int)g[chain+1];
  for(int i=0;i<count;i++){
   int op=chain+2+i*14;
   if(g[op]==0.0f)*normal=mh_object_texture_normal(*normal,g+op+1);
  }
 }
 if(g[owner]!=5.0f)return point;
 float3 repeat=vload3(0,g+owner+91);
 return (float3)(mh_repeat_axis(point.x,repeat.x),mh_repeat_axis(point.y,repeat.y),mh_repeat_axis(point.z,repeat.z));
}
// Official TextureMapping skips the primitive's intrinsic position, repeat and
// size for cube-orbit coordinates. Outer affine placement is the GH scene frame.
float3 mh_primitive_fractal_image_point(float3 point,float3*normal,__constant float*c,__constant float*g,int owner){
 mh_object_field_domain(point,normal,g,owner);
 *normal=mh_primitive_texture_normal(*normal,g,owner);
 return mh_texture_domain(mh_texture_fractal(point,c).xyz,g,owner,1);
}
int mh_object_texture_owner(float3 point,__constant float*c,__constant float*g){
 int count=mh_graph_count(g),root=1+(count-1)*MH_NODE_STRIDE;if(g[root]!=11.0f||g[root+41]==0.0f)return -1;
 MhSample owner=mh_eval_graph(point,c,g,1.0e-6f,0,(int)c[29]);
 return owner.sourceNode<0||owner.sourceNode>=count?-1:1+owner.sourceNode*MH_NODE_STRIDE;
}
float3 mh_object_texture_coordinates(float3 point,float3*normal,__constant float*g,int k){
 if(k<0)return point;
 point=mh_object_field_domain(point,normal,g,k);
 return mh_object_texture_local(point,normal,g,k);
}
int mh_object_texture_offset(__constant float*c,int ts,int channel){__constant float*g=c+mh_scene_start(c,ts);int root=1+(mh_graph_count(g)-1)*MH_NODE_STRIDE;return g[root]==11.0f?(int)g[root+50+channel]:0;}
""";
 internal const string Displacement="""
float mh_object_height_texel(__constant float*p,int offset,int x,int y,int w,int h){x=(x%w+w)%w;y=(y%h+h)%h;return p[offset+x+y*w]/65536.0f;}
float mh_object_image_bump(float3 point,__constant float*c,__constant float*g,int k){int ts=153+(int)c[146]*6;if(c[ts+36]==0.0f)return 0.0f;__constant float*mg=c+mh_scene_start(c,ts);int root=1+(mh_graph_count(mg)-1)*MH_NODE_STRIDE;if(mg[root]!=11.0f||mg[root+60]==0.0f)return 0.0f;__constant float*p=c-(int)mg[root+2]+(int)mg[root+60];int offset=(int)mg[root+56],w=(int)c[ts+37],h=(int)c[ts+38];float3 normal=(float3)(0,0,1);float4 cube=mh_texture_fractal(point,c);if(mh_texture_binding(mg)<0){point=mh_object_field_domain(point,&normal,g,k);point=mh_object_texture_local(point,&normal,g,k);}else{point=cube.xyz;if(g[k]==2.0f)normal=mh_primitive_texture_normal(normal,g,k);}float2 uv=mh_uv_project(point,normal,c,ts,6);uv-=floor(uv);float px=uv.x*w,py=uv.y*h;int ix=(int)floor(px),iy=(int)floor(py);float rx=px-ix,ry=py-iy;float4 rows;for(int yy=0;yy<4;yy++){float4 v;for(int xx=0;xx<4;xx++)v[xx]=mh_object_height_texel(p,offset,ix+xx-1,iy+yy-1,w,h);rows[yy]=v.y+0.5f*rx*(v.z-v.x+rx*(2*v.x-5*v.y+4*v.z-v.w+rx*(3*(v.y-v.z)+v.w-v.x)));}float value=rows.y+0.5f*ry*(rows.z-rows.x+ry*(2*rows.x-5*rows.y+4*rows.z-rows.w+ry*(3*(rows.y-rows.z)+rows.w-rows.x)));return clamp(value,0.0f,1.0f)*c[ts+39]/cube.w;}
""";
 internal static string Build(string source){
  var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");if(!scene.Success)throw new InvalidOperationException("Scene texture context boundary missing.");source=source.Insert(scene.Index+scene.Length,"\n"+Coordinates+"\n");
  const string scope="point=mh_texture_fractal(point,c).xyz;";
  var uvFunction=Regex.Match(source,@"float2 mh_material_uv\([^)]*\)\{");if(!uvFunction.Success)throw new InvalidOperationException("Object material UV function missing.");int open=uvFunction.Index+uvFunction.Length-1,close=open,depth=1;while(depth>0&&++close<source.Length){if(source[close]=='{')depth++;else if(source[close]=='}')depth--;}
  string body=source[(open+1)..close];if(!body.Contains(scope,StringComparison.Ordinal))throw new InvalidOperationException("Object material coordinate scope missing.");
  string projection=source[uvFunction.Index..(open+1)].Replace("mh_material_uv(","mh_uv_project(",StringComparison.Ordinal)+body.Replace(scope,"",StringComparison.Ordinal)+"}";
  string wrapper=source[uvFunction.Index..(open+1)]+"""
 __constant float*g=c+mh_scene_start(c,ts);int owner=mh_object_texture_owner(point,c,g);
 if(owner>=0&&g[owner]==2.0f){
  if(channel!=3&&channel!=4&&mh_texture_binding(g)>=0)point=mh_primitive_fractal_image_point(point,&normal,c,g,owner);
  else point=mh_object_texture_coordinates(point,&normal,g,owner);
 }else if(owner>=0&&g[owner]==5.0f){
  float3 objectPoint=mh_object_field_domain(point,&normal,g,owner);
  if(channel==3||channel==4||mh_texture_binding(g)<0)point=objectPoint;
  else if(channel==6)point=mh_texture_fractal(point,c).xyz;
  else point=mh_texture_image_point(point,c);
 }else if(channel==6)point=mh_texture_fractal(point,c).xyz;
 else if(channel!=3&&channel!=4)point=mh_texture_image_point(point,c);
 return mh_uv_project(point,normal,c,ts,channel);
}
""";
  source=source[..uvFunction.Index]+projection+"\n"+wrapper+source[(close+1)..];
  int wrapperEnd=source.IndexOf(wrapper,StringComparison.Ordinal)+wrapper.Length;source=source.Insert(wrapperEnd,"\n"+Displacement+"\n");
  // Keep the same bicubic interpolation and per-material width/height. Only the
  // selected image's byte-address changes inside the shared channel atlas.
  source=source.Replace("mh_environment_sample(colorTexture,","mh_environment_sample(colorTexture+3*mh_object_texture_offset(c,textureStart,0),",StringComparison.Ordinal);
  foreach(var channel in new[]{("luminosityTexture",1),("diffusionTexture",2),("roughnessTexture",3)})source=source.Replace("mh_environment_sample("+channel.Item1+",","mh_environment_sample("+channel.Item1+"+3*mh_object_texture_offset(c,textureStart,"+channel.Item2+"),",StringComparison.Ordinal);
  return SceneNormalMappingShaderSource.Build(source);
 }
}

