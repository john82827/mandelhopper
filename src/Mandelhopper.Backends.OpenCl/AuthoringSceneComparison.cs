// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections;using System.Collections.Generic;using System.Linq;using System.Reflection;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;

public sealed record AuthoringSceneComparison(bool Equivalent,string[] Differences);
public sealed partial class OpenClMandelbulb
{
 /// <summary>CPU-only comparison using the renderer's actual packing functions. Never creates a device/context.</summary>
 public static AuthoringSceneComparison CompareAuthoringScene(FieldGraph expectedField,CapturePreset expected,RayCamera expectedCamera,FieldGraph actualField,CapturePreset actual,RayCamera actualCamera,double colorTolerance=0)
 {
  var differences=new List<string>();
  bool PaletteColor(float[] data,int at){for(int cursor=0;cursor<data.Length;){int count=(int)data[cursor++];if(at>=cursor&&at<cursor+count*4)return(at-cursor)%4<3;cursor+=count*4;}return false;}
  void Packed(string path,float[] a,float[] b,bool colors=false){if(a.Length!=b.Length){differences.Add(path+": length "+a.Length+" != "+b.Length);return;}for(int i=0;i<a.Length;i++)if(BitConverter.SingleToInt32Bits(a[i])!=BitConverter.SingleToInt32Bits(b[i])&&!(colors&&(path.EndsWith("PalettePayload",StringComparison.Ordinal)?PaletteColor(a,i):i%131>=12&&i%131<76&&(i%131-12)%4!=3)&&Math.Abs(a[i]-b[i])<=colorTolerance)){differences.Add(path+"["+i+"]: "+a[i]+" != "+b[i]);if(differences.Count>=32)break;}}
  Packed("Field",PackFieldGraph(expectedField),PackFieldGraph(actualField));
  void Material(string path,MaterialControls a,ColoringControls ca,SurfaceTextureControls ta,EnvironmentControls ea,MaterialControls b,ColoringControls cb,SurfaceTextureControls tb,EnvironmentControls eb){
   MaterialControls Scalars(MaterialControls m)=>m with{SurfaceColor=m.EffectiveSurfaceColor,SpecularColor=m.EffectiveSpecularColor,LuminosityColor=m.EffectiveLuminosityColor,ReflectionColor=m.EffectiveReflectionColor,PerlinNoise=null,TextureLayers=null,PerlinLayers=null,GradientLayers=null,SceneMaterials=null,Transmission=m.Transmission is{} t?t with{ColorGradient=null,ColorTexture=null,AlphaTexture=null}:null,Iridescence=m.EffectiveIridescence,TextureFractalization=m.EffectiveTextureFractalization};
   Model(path,Scalars(a),Scalars(b));if(TransparencyGradientPacking.Active(a,ca)!=TransparencyGradientPacking.Active(b,cb))differences.Add(path+".Transparency gradient activation");
   var pa=new List<float>();var pb=new List<float>();Packed(path+".Gradients",PackColoringRange(ca,a,ea,pa,0,7),PackColoringRange(cb,b,eb,pb,0,7),true);Packed(path+".PalettePayload",pa.ToArray(),pb.ToArray(),true);
   Packed(path+".Perlin",PackPerlin(a.EffectivePerlinNoise,a.EffectivePerlinLayers),PackPerlin(b.EffectivePerlinNoise,b.EffectivePerlinLayers));Packed(path+".TextureTransforms",PackTextureTransforms(ta,a.EffectiveTextureLayers.Where(t=>t.Enabled).ToArray()),PackTextureTransforms(tb,b.EffectiveTextureLayers.Where(t=>t.Enabled).ToArray()));
   var ax=a.EffectiveTextureLayers.Where(t=>t.Enabled).OrderBy(t=>t.Type).ToArray();var bx=b.EffectiveTextureLayers.Where(t=>t.Enabled).OrderBy(t=>t.Type).ToArray();Model(path+".Images",ax,bx);
   var at=a.SceneMaterials;var bt=b.SceneMaterials;if(at?.BaseId!=bt?.BaseId||at?.Entries.Length!=bt?.Entries.Length){if((at?.Entries.Length??0)!=0||(bt?.Entries.Length??0)!=0)differences.Add(path+".SceneMaterials layout");return;}
   if(at is not null&&bt is not null)foreach(var entry in at.Entries){var other=bt.Entries.SingleOrDefault(e=>e.Id==entry.Id);if(other is null){differences.Add(path+".Material ID "+entry.Id);continue;}Material(path+".ID"+entry.Id,entry.Material,entry.Coloring??ca,ta,ea,other.Material,other.Coloring??cb,tb,eb);}
  }
  void Model(string path,object? a,object? b,int depth=0){
   if(differences.Count>=64||depth>30)return;
   if(a is null||b is null){if(a is null&&b is null)return;var value=a??b!;object? fallback=null;var type=value.GetType();var ctor=type.GetConstructors().FirstOrDefault(c=>c.GetParameters().All(p=>p.HasDefaultValue));if(ctor is not null)fallback=ctor.Invoke(ctor.GetParameters().Select(p=>p.DefaultValue).ToArray());if(fallback is not null){Model(path,a??fallback,b??fallback,depth+1);return;}differences.Add(path+": null mismatch");return;}
   if(a.GetType()!=b.GetType()){differences.Add(path+": type mismatch");return;}
   if(a is double da&&b is double db){double tolerance=colorTolerance>0&&(path.EndsWith(".X",StringComparison.Ordinal)||path.EndsWith(".Y",StringComparison.Ordinal)||path.EndsWith(".Z",StringComparison.Ordinal)||path.EndsWith(".W",StringComparison.Ordinal))&&(path.Contains("Color",StringComparison.OrdinalIgnoreCase)||path.Contains(".RGB",StringComparison.Ordinal))?colorTolerance:1e-12*Math.Max(1,Math.Abs(da));if(Math.Abs(da-db)>tolerance)differences.Add(path+": "+da+" != "+db);return;}
   if(a is float fa&&b is float fb){if(Math.Abs(fa-fb)>1e-6)differences.Add(path);return;}
   if(a is Vector4d va&&b is Vector4d vb){Model(path+".X",va.X,vb.X,depth+1);Model(path+".Y",va.Y,vb.Y,depth+1);Model(path+".Z",va.Z,vb.Z,depth+1);Model(path+".W",va.W,vb.W,depth+1);return;}
   if(a is string||a.GetType().IsPrimitive||a.GetType().IsEnum){if(!a.Equals(b))differences.Add(path+": "+a+" != "+b);return;}
   if(a is IEnumerable aa&&b is IEnumerable bb){var x=aa.Cast<object?>().ToArray();var y=bb.Cast<object?>().ToArray();if(x.Length!=y.Length){differences.Add(path+": count mismatch");return;}for(int i=0;i<x.Length;i++)Model(path+"["+i+"]",x[i],y[i],depth+1);return;}
   var props=a.GetType().GetProperties().Where(p=>p.GetIndexParameters().Length==0&&(p.SetMethod is not null||a is Vector4d));foreach(var p in props){var av=p.GetValue(a);var bv=p.GetValue(b);var effective=a.GetType().GetProperty("Effective"+p.Name);if(effective is not null){av=effective.GetValue(a);bv=effective.GetValue(b);}Model(path+"."+p.Name,av,bv,depth+1);}
  }
  float[] Camera(RayCamera c)=>new[]{c.Eye.X,c.Eye.Y,c.Eye.Z,c.Forward.X,c.Forward.Y,c.Forward.Z,c.Up.X,c.Up.Y,c.Up.Z,c.Right.X,c.Right.Y,c.Right.Z,c.Near,c.Left,c.RightExtent,c.Bottom,c.Top,c.Perspective?1d:0d}.Select(x=>(float)x).ToArray();
  Packed("Camera",Camera(expectedCamera),Camera(actualCamera));Model("March",expected.March,actual.March);Model("Background",expected.Background,actual.Background);Model("Fog",expected.Fog,actual.Fog);Model("Lighting",expected.Lighting,actual.Lighting);AuxiliaryLightingControls? Lights(AuxiliaryLightingControls? a)=>a is null?null:new(a.Lights.Select(l=>l with{BeamSamples=l.Type==AuxiliaryLightType.Beam?l.BeamSamples:1,ConeAngleDegrees=l.Type==AuxiliaryLightType.Spot?l.ConeAngleDegrees:10,ConeSoftAngleDegrees=l.Type==AuxiliaryLightType.Spot?l.ConeSoftAngleDegrees:1}).ToArray()){RandomDistribution=a.RandomDistribution};Model("AuxiliaryLights",Lights(expected.AuxiliaryLights),Lights(actual.AuxiliaryLights));AmbientOcclusionControls? Ao(AmbientOcclusionControls? a)=>a is null?null:a with{FastTune=a.Mode==AmbientOcclusionMode.Fast?a.FastTune:1,ScreenSpaceRandom=a.Mode==AmbientOcclusionMode.ScreenSpace&&a.ScreenSpaceRandom};Model("AO",Ao(expected.AmbientOcclusion),Ao(actual.AmbientOcclusion));Model("Environment",expected.Environment,actual.Environment);Model("Effects",expected.Effects,actual.Effects);Model("CameraEffects",expected.CameraEffects,actual.CameraEffects);Model("MatchDisplayMode",expected.MatchDisplayMode,actual.MatchDisplayMode);
  Material("Material",expected.Material??new(),expected.Coloring??new(),expected.Texture??new(),expected.Environment??new(),actual.Material??new(),actual.Coloring??new(),actual.Texture??new(),actual.Environment??new());
  return new(differences.Count==0,differences.Distinct().ToArray());
 }
}

