// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 nint opticalTextureBuffer;string? opticalTextureKey;SceneTextureMap[][]? opticalTextureMaps;
 nint OpticalTextureAtlas(MaterialControls material,SurfaceTextureControls legacy,out SceneTextureMap[][]? maps){
  var materials=(material.SceneMaterials?.Entries.Select(e=>e.Material)??Enumerable.Empty<MaterialControls>()).Prepend(material).ToArray();
  var images=new ImageAsset?[3][];images[0]=new ImageAsset?[materials.Length];images[1]=new ImageAsset?[materials.Length];images[2]=new ImageAsset?[materials.Length];var keys=new List<string>{materials.Length.ToString()};
  for(int i=0;i<materials.Length;i++){
   var resolved=ResolveTextures(legacy,materials[i]);if(resolved.ReflectanceEnabled)images[0][i]=ImageAssets.ReflectanceTexture(resolved.ReflectancePath);
   var color=materials[i].EffectiveTextureLayers.FirstOrDefault(t=>t.Type==TextureLayerType.Transparency);var alpha=materials[i].EffectiveTextureLayers.FirstOrDefault(t=>t.Type==TextureLayerType.TransparencyAlpha);
   if(color?.Enabled==true)images[1][i]=ImageAssets.TransparencyTexture(color.Path);if(alpha?.Enabled==true)images[2][i]=ImageAssets.TransparencyAlphaTexture(alpha.Path);
   for(int ch=0;ch<3;ch++)if(images[ch][i] is{} image)keys.Add(ch+":"+i+":"+image.Key);
  }
  if(keys.Count==1){maps=null;return 0;}string key=string.Join("|",keys);if(opticalTextureBuffer!=0&&key==opticalTextureKey){maps=opticalTextureMaps;return opticalTextureBuffer;}
  var bytes=new List<byte>();var unique=new Dictionary<string,SceneTextureMap>();maps=new SceneTextureMap[3][];
  for(int ch=0;ch<3;ch++){maps[ch]=new SceneTextureMap[materials.Length];for(int i=0;i<materials.Length;i++){if(images[ch][i] is not{} image){maps[ch][i]=new(0,1,1);continue;}if(!unique.TryGetValue(image.Key,out var map)){if((long)bytes.Count+image.Rgb.Length>int.MaxValue||(int)(float)(bytes.Count/3)!=bytes.Count/3)throw new ArgumentException("Optical image atlas exceeds exact FP32 addressing.");map=new(bytes.Count/3,image.Width,image.Height);unique.Add(image.Key,map);bytes.AddRange(image.Rgb);}maps[ch][i]=map;}}
  var next=Buffer(bytes.ToArray());if(opticalTextureBuffer!=0)Native.clReleaseMemObject(opticalTextureBuffer);opticalTextureBuffer=next;opticalTextureKey=key;opticalTextureMaps=maps;return next;
 }
 static void BindOpticalTextures(float[] block,int graph,MaterialControls material,SceneTextureMap[][] maps,int index){
  int count=(int)Math.Abs(block[graph]),root=-1;for(int n=0;n<count;n++)if(block[graph+1+n*96]==11)root=graph+1+n*96;if(root<0)throw new InvalidOperationException("Optical images require their shared material context.");block[root+55]=maps[0][index].Offset;
  for(int ch=0;ch<2;ch++){var layer=material.EffectiveTextureLayers.FirstOrDefault(t=>(int)t.Type==7+ch);var map=maps[ch+1][index];block[root+57+ch]=map.Offset;block[root+84+ch*2]=map.Width;block[root+85+ch*2]=map.Height;block[root+88+ch]=(float)(layer?.Amount??1);block[root+90+ch]=layer?.Enabled==true?1:0;block[root+92+ch]=(float)(layer?.VolumeAmount??1);if(layer is null)continue;
   int start=root+64+ch*10;var c=layer.EffectiveCenter;var s=layer.EffectiveScale;var r=layer.EffectiveRotationDegrees*(Math.PI/180);float[] transform=[(float)layer.Mapping,(float)c.X,(float)c.Y,(float)c.Z,(float)s.X,(float)s.Y,(float)s.Z,(float)r.X,(float)r.Y,(float)r.Z];Array.Copy(transform,0,block,start,10);
  }
 }
 void ReleaseOpticalTextures(){if(opticalTextureBuffer!=0){Native.clReleaseMemObject(opticalTextureBuffer);opticalTextureBuffer=0;opticalTextureKey=null;opticalTextureMaps=null;}}
}
