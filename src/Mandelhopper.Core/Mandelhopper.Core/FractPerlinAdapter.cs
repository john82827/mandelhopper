// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;

/// <summary>Pinned material.cpp Perlin fields. Official OpenCL shares the clouds seed
/// with material noise; independent native seeds cannot silently be merged on export.</summary>
internal static class FractPerlinAdapter
{
 internal static PerlinNoiseControls Read(FractAccess a,string prefix)
 {
  bool B(string k)=>a.B(prefix+"perlin_noise_"+k);
  double D(string k)=>a.D(prefix+"perlin_noise_"+k);
  Vector4d V(string k)=>a.V(prefix+"perlin_noise_"+k);
  PerlinNoiseChannelControls Channel(string name)=>new(B(name+"_enable"),D(name+"_intensity"),B(name+"_invert"));
  var result=new PerlinNoiseControls(new(B("enable"),a.I("clouds_random_seed"),a.I(prefix+"perlin_noise_iterations"),V("period"),V("position_offset"),V("rotation"),D("value_offset"),B("abs")),Channel("color"),Channel("luminosity"),Channel("displacement"),Channel("reflectance"));
  result.Validate();return result;
 }
 internal static PerlinLayerControls? ReadOptical(FractAccess a,string prefix,PerlinLayerType type)
 {
  if(!a.B(prefix+"perlin_noise_transparency_color_enable") &&
     !a.B(prefix+"perlin_noise_transparency_alpha_enable"))return null;
  var field=Read(a,prefix).EffectiveField;
  string channel=type==PerlinLayerType.Transparency?"transparency_color":"transparency_alpha";
  string key=prefix+"perlin_noise_"+channel;
  return new PerlinLayerControls(type,field.Enabled,field.Seed,field.Octaves,field.Period,
   field.PositionOffset,field.RotationDegrees,field.ValueOffset,field.Absolute,
   a.D(key+"_intensity"),a.B(key+"_invert"))
   {ChannelEnabled=a.B(key+"_enable"),VolumeIntensity=a.D(key+"_intensity_vol")};
 }

 internal static void Write(PerlinNoiseControls controls,string prefix,int sharedSeed,Action<string,object> set,Action<string,string> reject,TransmissionMaterialControls? transmission=null)
 {
  controls.Validate();var f=controls.EffectiveField;
  var optical=new[]{transmission?.ColorPerlin,transmission?.AlphaPerlin};
  var selected=Array.Find(optical,x=>x is not null&&(x.ChannelEnabled??x.Enabled));
  bool ordinary=f.Enabled&&(controls.EffectiveColor.Enabled||controls.EffectiveLuminosity.Enabled||
    controls.EffectiveDisplacement.Enabled||controls.EffectiveReflectance.Enabled);
  if(selected is not null){
   if(ordinary&&selected.Field!=f)reject(prefix+"perlin_noise_enable","Official material channels share one Perlin field; optical and other material fields differ.");
   else if(!ordinary)f=selected.Field;
   foreach(var layer in optical)if(layer is not null&&(layer.ChannelEnabled??layer.Enabled)&&layer.Field!=f)
    reject(prefix+"perlin_noise_enable","Official transparency color and alpha share one Perlin field.");
  }
  if(f.Enabled&&f.Seed!=sharedSeed)reject(prefix+"perlin_noise_enable","Official material Perlin and clouds share clouds_random_seed; set the same seed explicitly before export.");
  void S(string k,object value)=>set(prefix+"perlin_noise_"+k,value);
  S("enable",f.Enabled);S("iterations",f.Octaves);S("period",f.EffectivePeriod);S("position_offset",f.EffectivePositionOffset);S("rotation",f.EffectiveRotationDegrees);S("value_offset",f.ValueOffset);S("abs",f.Absolute);
  void Channel(string name,PerlinNoiseChannelControls c){S(name+"_enable",c.Enabled);S(name+"_intensity",c.Intensity);S(name+"_invert",c.Invert);}
  Channel("color",controls.EffectiveColor);Channel("luminosity",controls.EffectiveLuminosity);Channel("displacement",controls.EffectiveDisplacement);Channel("reflectance",controls.EffectiveReflectance);
  void Optical(string name,PerlinLayerControls? layer){
   S(name+"_enable",layer is not null&&(layer.ChannelEnabled??layer.Enabled));
   S(name+"_intensity",layer?.Intensity??1);S(name+"_intensity_vol",layer?.VolumeIntensity??1);
   S(name+"_invert",layer?.Invert??false);
  }
  Optical("transparency_color",transmission?.ColorPerlin);
  Optical("transparency_alpha",transmission?.AlphaPerlin);
 }
}
