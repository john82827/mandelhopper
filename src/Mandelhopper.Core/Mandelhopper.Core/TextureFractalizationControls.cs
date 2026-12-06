// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
public sealed record TextureFractalizationControls(bool Enabled=false,double CubeSize=2,int StartIteration=0){
 /// <summary>One-based Steps orbit in field order. Zero resolves a unique orbit.</summary>
 public int OrbitIndex {get;init;}
 public void Validate(){if(!double.IsFinite(CubeSize)||CubeSize<1e-15||CubeSize>1e5||StartIteration<0||StartIteration>250||OrbitIndex<0||OrbitIndex>FieldGraph.MaximumNodes)throw new ArgumentException("Texture Fractalization requires Cube Size1e-15..1e5, Start Iteration0..250, and Orbit Index0..64.");}
 public static bool IsActive(MaterialControls? material,SurfaceTextureControls? texture=null){
  if(material?.EffectiveTextureFractalization.Enabled!=true)return false;
  var p=material.EffectivePerlinNoise;return material.EffectiveTextureLayers.Any(t=>t.Enabled)||material.Transmission is{} tr&&(tr.ColorTexture?.Enabled==true||tr.AlphaTexture?.Enabled==true)||material.EffectivePerlinLayers.Any(t=>t.Active)||material.Transmission?.HasPerlin==true||p.EffectiveField.Enabled&&(p.EffectiveColor.Enabled||p.EffectiveLuminosity.Enabled||p.EffectiveDisplacement.Enabled||p.EffectiveReflectance.Enabled)||texture is{} t&&(t.ColorEnabled||t.LuminosityEnabled||t.DiffusionEnabled||t.RoughnessEnabled||t.NormalMapEnabled||t.ReflectanceEnabled||t.DisplacementEnabled);
 }
 public static void Ensure(FieldGraph field,MaterialControls? material,SurfaceTextureControls? texture=null){
  if(material is null)return;
  var settings=(material.SceneMaterials?.Entries.Select(e=>e.Material)??Enumerable.Empty<MaterialControls>()).Prepend(material)
   .Where(m=>IsActive(m,ReferenceEquals(m,material)?texture:null)).Select(m=>m.EffectiveTextureFractalization).ToArray();
  if(settings.Length==0)return;
  var nodes=field.Root.PostOrder();int orbitCount=nodes.OfType<OrbitProgramFieldNode>().Count();
  foreach(var setting in settings){
   setting.Validate();
   if(orbitCount==0)throw new NotSupportedException("Texture Fractalization needs a complete Steps orbit in the field.");
   if(setting.OrbitIndex==0&&orbitCount!=1)throw new NotSupportedException("Set Texture Fractalization Orbit Index explicitly when the field contains multiple Steps orbits.");
   if(setting.OrbitIndex>orbitCount)throw new ArgumentException($"Texture Fractalization Orbit Index {setting.OrbitIndex} exceeds the field's {orbitCount} Steps orbits.");
  }
  int contexts=material.SceneMaterials?.Entries.Length>0||nodes.Any(n=>n is BooleanFieldNode or PrimitiveFieldNode)?2:1;
  if(nodes.Count+(field.IterationFogMasks?.Count??0)+contexts>FieldGraph.MaximumNodes)throw new NotSupportedException("Texture Fractalization and object materials exceed the 64-node scene budget.");
  // Official NormalMapShader/RoughnessTexture use original mapping coordinates; only TextureShader channels fractalize.
 }
}

