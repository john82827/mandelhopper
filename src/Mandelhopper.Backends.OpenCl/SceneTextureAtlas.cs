// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal readonly record struct SceneTextureMap(int Offset,int Width,int Height);
public sealed partial class OpenClMandelbulb{
 float[] sceneDisplacementPixels=Array.Empty<float>();
 readonly nint[] sceneTextureBuffers=new nint[7];readonly string?[] sceneTextureKeys=new string?[7];
 readonly SceneTextureMap[][] sceneTextureLayouts=new SceneTextureMap[7][];
 float[] sceneDisplacementCache=Array.Empty<float>();
 nint SceneTextureAtlas(int channel,SurfaceTextureControls[] textures,out SceneTextureMap[] maps){
  var images=new ImageAsset?[textures.Length];var keys=new List<string>{textures.Length.ToString()};
  for(int i=0;i<textures.Length;i++){
   var t=textures[i];bool enabled=channel switch{0=>t.ColorEnabled,1=>t.LuminosityEnabled,2=>t.DiffusionEnabled,3=>t.RoughnessEnabled,4=>t.NormalMapEnabled,5=>t.ReflectanceEnabled,_=>t.DisplacementEnabled};
   if(!enabled)continue;
   images[i]=channel switch{0=>ImageAssets.ColorTexture(t.ColorPath),1=>ImageAssets.LuminosityTexture(t.LuminosityPath),2=>ImageAssets.DiffusionTexture(t.DiffusionPath),3=>ImageAssets.RoughnessTexture(t.RoughnessPath),4=>ImageAssets.NormalMapTexture(t.NormalMapPath),5=>ImageAssets.ReflectanceTexture(t.ReflectancePath),_=>ImageAssets.DisplacementTexture(t.DisplacementPath)};
   keys.Add(i+":"+images[i]!.Key);
  }
  if(keys.Count==1){maps=Enumerable.Repeat(new SceneTextureMap(0,1,1),textures.Length).ToArray();if(channel==6)sceneDisplacementPixels=Array.Empty<float>();return dummyTextureBuffer;}
  string key=string.Join("|",keys);
  if(sceneTextureBuffers[channel]!=0&&sceneTextureKeys[channel]==key){maps=sceneTextureLayouts[channel];if(channel==6)sceneDisplacementPixels=sceneDisplacementCache;return sceneTextureBuffers[channel];}
  var bytes=new List<byte>();var displacement=new List<float>();var unique=new Dictionary<string,SceneTextureMap>();maps=new SceneTextureMap[textures.Length];
  for(int i=0;i<textures.Length;i++){
   var image=images[i];if(image is null){maps[i]=new(0,1,1);continue;}
   if(!unique.TryGetValue(image.Key,out var map)){
    if((int)(float)(bytes.Count/3)!=bytes.Count/3)throw new ArgumentException("Scene texture offset exceeds exact FP32 atlas addressing.");
    map=new(bytes.Count/3,image.Width,image.Height);if((long)bytes.Count+image.Rgb.Length>int.MaxValue)throw new ArgumentException("Scene texture atlas exceeds addressable byte storage.");
    bytes.AddRange(image.Rgb);if(channel==6)displacement.AddRange(DisplacementImageDecoder.Decode(textures[i].DisplacementPath,image));unique.Add(image.Key,map);
   }
   maps[i]=map;
  }
  var buffer=Buffer(bytes.ToArray());if(sceneTextureBuffers[channel]!=0)Native.clReleaseMemObject(sceneTextureBuffers[channel]);
  sceneTextureBuffers[channel]=buffer;sceneTextureKeys[channel]=key;sceneTextureLayouts[channel]=maps;
  if(channel==6)sceneDisplacementPixels=sceneDisplacementCache=displacement.ToArray();return buffer;
 }
 void ReleaseSceneTextureAtlases(){ReleaseOpticalTextures();for(int i=0;i<7;i++)if(sceneTextureBuffers[i]!=0){Native.clReleaseMemObject(sceneTextureBuffers[i]);sceneTextureBuffers[i]=0;sceneTextureKeys[i]=null;}}
 static void BindSceneTextureOffsets(float[] constants,int graphStart,int[] offsets){int count=(int)Math.Abs(constants[graphStart]),root=graphStart+1+(count-1)*96;if(constants[root]!=11)throw new InvalidOperationException("Scene image context root missing.");constants[root+41]=1;for(int i=0;i<7;i++)constants[root+50+i]=offsets[i];}
}
