// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;
internal static class OpticalTextureShaderSource{
 internal static string Build(string source){
  if(!source.Contains("float3 transWeight=",StringComparison.Ordinal))return source;
  bool tint=source.Contains("int primitiveSurface,float3 primitiveReflectionTint,",StringComparison.Ordinal);
  source=source.Replace("float3 pathColour=(float3)(0),pathWeight=","float3 opticalTextureNormal=(float3)(0);float3 pathColour=(float3)(0),pathWeight=",StringComparison.Ordinal).Replace("normal=geometricNormal;","normal=geometricNormal;opticalTextureNormal=normal;",StringComparison.Ordinal);
  string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)?"__global const float":"__constant float";
  var uv=Regex.Match(source,@"float2 mh_uv_project\([^)]*\)\{");if(!uv.Success)throw new InvalidOperationException("Optical image UV projection missing.");int end=uv.Index+uv.Length,d=1;while(d>0&&end<source.Length){if(source[end]=='{')d++;else if(source[end]=='}')d--;end++;}
  string projection=source[uv.Index..end].Replace("mh_uv_project(","mh_optical_uv_project(",StringComparison.Ordinal).Replace("int ms=mh_texture_transform_start(c,ts)+channel*10;","int ms=mh_optical_root(c,ts)+64+(channel-7)*10;",StringComparison.Ordinal);
  if(projection.Contains("mh_texture_transform_start(c,ts)+channel*10",StringComparison.Ordinal))throw new InvalidOperationException("Optical image transform boundary drifted.");
  // Match upstream BicubicInterpolation and TexturePixelAddressInt for the
  // optical mask, including the asymmetric negative neighbor at a wrap seam.
  string helper="""
int mh_optical_wrap(int value,int size){return value>=0?value%size:size+value%size-1;}
float3 mh_optical_texel(__global const uchar*texture,int x,int y,int width,int height){
 int index=(mh_optical_wrap(x,width)+mh_optical_wrap(y,height)*width)*3;
 return convert_float3((uchar3)(texture[index],texture[index+1],texture[index+2]))/256.0f;
}
float3 mh_optical_sample(__global const uchar*texture,float2 uv,int width,int height){
 float2 period=fmod(uv,1.0f);
 period+=select((float2)(0.0f),(float2)(1.0f),uv<=0.0f);
 float2 texel=period*(float2)(width,height);
 int2 base=convert_int2(texel);
 float2 fraction=texel-convert_float2(base);
 float3 rows[4];
 for(int y=0;y<4;y++){
  int row=base.y+y-1;
  rows[y]=mh_cubic(mh_optical_texel(texture,base.x-1,row,width,height),
   mh_optical_texel(texture,base.x,row,width,height),
   mh_optical_texel(texture,base.x+1,row,width,height),
   mh_optical_texel(texture,base.x+2,row,width,height),fraction.x);
 }
 return fmax(mh_cubic(rows[0],rows[1],rows[2],rows[3],fraction.y),(float3)(0.0f));
}
"""+ "\nint mh_optical_root("+storage+"*c,int ts){"+storage+"*g=c+mh_scene_start(c,ts);int root=-1;for(int n=0;n<mh_graph_count(g);n++)if(g[1+n*MH_NODE_STRIDE]==11)root=(int)(g-c)+1+n*MH_NODE_STRIDE;return root;}\n"+projection+"\n"+
   "float3 mh_optical_image(float3 point,float3 normal,"+storage+"*c,int ts,int channel,__global const uchar*atlas){int root=mh_optical_root(c,ts),ch=channel-7;if(root<0||c[root+90+ch]==0)return (float3)(1);"+storage+"*g=c+mh_scene_start(c,ts);int owner=mh_object_texture_owner(point,c,g);if(mh_texture_binding(g)<0)point=mh_object_texture_coordinates(point,&normal,g,owner);else if(owner>=0&&g[owner]==2.0f)point=mh_primitive_fractal_image_point(point,&normal,c,g,owner);else{if(owner>=0)mh_object_field_domain(point,&normal,g,owner);point=mh_texture_image_point(point,c);}float2 uv=mh_optical_uv_project(point,normal,c,ts,channel);return mh_optical_sample(atlas+3*(int)c[root+57+ch],uv,(int)c[root+84+ch*2],(int)c[root+85+ch*2]);}\n";
  int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);source=source.Insert(kernel,helper);var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");if(!scene.Success)throw new InvalidOperationException("Optical texture declarations boundary missing.");source=source.Insert(scene.Index+scene.Length,"\nint mh_optical_root("+storage+"*c,int ts);\nfloat3 mh_optical_image(float3 point,float3 normal,"+storage+"*c,int ts,int channel,__global const uchar*atlas);\n");
  // Both functions are called only after selecting the hit object's context.
  const string colorCall="float3 transparencyColor=mh_transparency_color(";int at=source.IndexOf(colorCall,StringComparison.Ordinal);if(at<0)throw new InvalidOperationException("Optical color composition missing.");
  const string weight="float tw=c[tr]*reflectanceN";string added="int opticalRoot=mh_optical_root(c,textureStart);float surfaceTransmission=c[tr];if(opticalRoot>=0){if(c[opticalRoot+90]!=0){float a=c[opticalRoot+88];transparencyColor*=mh_optical_image(point,opticalTextureNormal,c,textureStart,7,reflectanceTexture)*a+(1-a);}if(c[opticalRoot+91]!=0)surfaceTransmission*=1-mh_optical_image(point,opticalTextureNormal,c,textureStart,8,reflectanceTexture).x*c[opticalRoot+89];}\n        float tw=surfaceTransmission*reflectanceN";
  if(!source.Contains(weight,StringComparison.Ordinal))throw new InvalidOperationException("Optical alpha surface blend missing.");source=source.Replace(weight,added,StringComparison.Ordinal);
  const string avg="float reflectAvg=(reflectRgb.x+reflectRgb.y+reflectRgb.z)/3.0f;";
  string reflect="if(c[textureStart+18]!=0){float3 image=mh_environment_sample(diffusionTexture+3*mh_object_texture_offset(c,textureStart,2),mh_material_uv(point,opticalTextureNormal,c,textureStart,2),(int)c[textureStart+19],(int)c[textureStart+20]);reflectRgb*=image*c[textureStart+21]+(1-c[textureStart+21]);}if(c[colorStart+262]!=0)reflectRgb*=mh_gradient_point(point,c,cam,primitiveSurface,"+(tint?"primitiveReflectionTint,":"")+"colorStart+262,textureStart,(float3)(1));if(c[textureStart+32]!=0){float2 uv=mh_material_uv(point,opticalTextureNormal,c,textureStart,5);float3 image=mh_environment_sample(reflectanceTexture+3*mh_object_texture_offset(c,textureStart,5),uv,(int)c[textureStart+33],(int)c[textureStart+34]);reflectRgb*=image*c[textureStart+35]+(1-c[textureStart+35]);}\n        ";
  if(!source.Contains(avg,StringComparison.Ordinal))throw new InvalidOperationException("Optical reflectance RGB blend missing.");return source.Replace(avg,reflect+avg,StringComparison.Ordinal);
 }
}
