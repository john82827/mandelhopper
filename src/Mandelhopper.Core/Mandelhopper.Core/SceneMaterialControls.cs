// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
public sealed record SceneMaterialEntry(int Id,MaterialControls Material,ColoringControls? Coloring=null);
/// <summary>Object material IDs select shared material/color controls, never formula profiles.</summary>
public sealed record SceneMaterialControls(int BaseId,SceneMaterialEntry[] Entries){
 public void Validate(MaterialControls root){
  if(BaseId<1||BaseId>65535||Entries is null||Entries.Length>31||Entries.Any(e=>e is null||e.Id<1||e.Id>65535||e.Id==BaseId||e.Material is null)||Entries.Select(e=>e.Id).Distinct().Count()!=Entries.Length)throw new ArgumentException("Scene Materials requires a positive Base ID and up to31 distinct additional IDs1..65535.");
  foreach(var entry in Entries){if(entry.Material.SceneMaterials is not null)throw new ArgumentException("Scene material tables cannot be nested.");entry.Material.Validate();entry.Coloring?.Validate();}
  if(Entries.Length==0)return;
  var materials=Entries.Select(e=>e.Material).Prepend(root).ToArray();bool reflections=materials.Any(MaterialControls.NeedsOwnOptics);
  foreach(var material in materials){
   if(reflections){
    var t=material.Transmission;var policy=root.Transmission;
    if(policy is not{Quality:2})throw new NotSupportedException("Multi-material reflections require an explicit shared Q2 scene-ray policy.");
    if(material.Reflectance>0&&t is not{SceneReflections:true,Quality:2})throw new NotSupportedException("A reflective object must explicitly enable Q2 Scene Reflections; environment-only reflection cannot silently become a recursive scene reflection.");
    if(MaterialControls.NeedsOwnOptics(material)&&(t!.MaximumInterfaces!=policy.MaximumInterfaces||t.MaximumRays!=policy.MaximumRays||t.InteriorSteps!=policy.InteriorSteps||t.EffectiveSampling!=policy.EffectiveSampling))throw new NotSupportedException("Multi-material scene reflections share one path depth/ray budget; configure the same optical policy for reflective objects.");
   }
   if(HasUnsupportedCoordinates(material))throw new NotSupportedException("Multiple object materials with coordinate textures/Perlin need object-specific samplers.");
  }
 }
 /// <summary>Only a zero-reflectance base may inherit a secondary object's
 /// global reflection budget. Its surface remains nonreflective. Other optical
 /// properties, including each object's IOR, are never borrowed.</summary>
 public static MaterialControls Assemble(MaterialControls root,SceneMaterialControls table){
  if(root.Transmission is null&&root.Reflectance==0&&table.Entries.Select(e=>e.Material).FirstOrDefault(MaterialControls.NeedsOwnOptics)?.Transmission is{} policy)
   root=root with{Transmission=new TransmissionMaterialControls(IndexOfRefraction:root.IndexOfRefraction,MaximumInterfaces:policy.MaximumInterfaces,InteriorSteps:policy.InteriorSteps,Quality:policy.Quality,MaximumRays:policy.MaximumRays,Sampling:policy.Sampling){SceneReflections=policy.SceneReflections}};
  var result=root with{SceneMaterials=table};result.Validate();return result;
 }
 public static MaterialControls MotionReflections(MaterialControls root){
  var policy=root.Transmission??throw new ArgumentException("Scene reflection policy required.");
  TransmissionMaterialControls Light(TransmissionMaterialControls t)=>InteriorMediumControls.ForMotion(t) with{Quality=2,MaximumInterfaces=Math.Min(policy.MaximumInterfaces,2),InteriorSteps=Math.Min(t.InteriorSteps,256)};
  return root with{Transmission=Light(policy),SceneMaterials=root.SceneMaterials! with{Entries=root.SceneMaterials!.Entries.Select(e=>e with{Material=e.Material.Transmission is{} t?e.Material with{Transmission=Light(t)}:e.Material}).ToArray()}};
 }
 // Per-object Perlin displacement is evaluated before CSG. Other coordinate
 // channels remain guarded until their own surface/object sampler is validated.
 public static bool HasDisplacement(MaterialControls m)=>m.EffectiveTextureLayers.Any(t=>t.Type==TextureLayerType.Displacement&&t.Enabled)||(m.EffectivePerlinLayers.FirstOrDefault(p=>p.Type==PerlinLayerType.Displacement)?.Active??(m.EffectivePerlinNoise.EffectiveField.Enabled&&m.EffectivePerlinNoise.EffectiveDisplacement.Enabled));
 // Shader Perlin samples the world point in shader_perlin_noise_for_shaders.cl.
 // Each selected material already owns its field/channel block; it requires no
 // image UV sampler. Displacement Perlin retains its separate object DE path.
 public static bool HasUnsupportedCoordinates(MaterialControls m)=>FractPlacementAdapter.HasCoordinateTextures(new CapturePreset(Material:m with{TextureLayers=m.EffectiveTextureLayers.Where(t=>t.Type is not(TextureLayerType.Color or TextureLayerType.Displacement or TextureLayerType.Luminosity or TextureLayerType.Diffusion or TextureLayerType.Roughness or TextureLayerType.NormalMap or TextureLayerType.Reflectance or TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha)).ToArray(),PerlinNoise=new(),PerlinLayers=Array.Empty<PerlinLayerControls>(),GradientLayers=Array.Empty<GradientLayerControls>(),Transmission=m.Transmission is{} tr?tr with{ColorGradient=null,ColorTexture=null,AlphaTexture=null}:null}));
 public static bool UsesSurfaceImages(MaterialControls? m)=>m?.SceneMaterials is{Entries.Length:>0} t&&t.Entries.Select(e=>e.Material).Prepend(m).Any(x=>x.EffectiveTextureLayers.Any(l=>l.Enabled&&l.Type is TextureLayerType.Color or TextureLayerType.Luminosity or TextureLayerType.Diffusion or TextureLayerType.Roughness or TextureLayerType.NormalMap or TextureLayerType.Reflectance or TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha));
 public static bool UsesObjectDisplacement(MaterialControls? m)=>m?.SceneMaterials is{Entries.Length:>0} t&&t.Entries.Select(e=>e.Material).Prepend(m).Any(HasDisplacement);
 internal static bool UsesObjectImageCoordinates(FieldGraph field,CapturePreset preset){
  if(preset.Material is not{SceneMaterials:{Entries.Length:>0}} material)return false;
  if(FractPlacementAdapter.HasCoordinateTextures(preset with{Material=null}))return false;
  EnsureBindings(field,material,preset.Texture);
  return true;
 }
 static void EnsureCoordinateScopes(FieldNode node,MaterialControls root,SceneMaterialControls table,bool placed=false){
  switch(node){
   case FieldTransformNode t:EnsureCoordinateScopes(t.Input,root,table,true);return;
   case FieldRepeatNode r:EnsureCoordinateScopes(r.Input,root,table,true);return;
   case BooleanFieldNode b:EnsureCoordinateScopes(b.A,root,table,placed);EnsureCoordinateScopes(b.B,root,table,placed);return;
   case FieldLimitNode l:EnsureCoordinateScopes(l.Input,root,table,placed);return;
   case FieldThicknessNode t:EnsureCoordinateScopes(t.Input,root,table,placed);return;
   case CameraDistanceFieldNode c:EnsureCoordinateScopes(c.Input,root,table,placed);return;
  }
  int id=node is PrimitiveFieldNode p?p.Primitive.MaterialId:node is OrbitProgramFieldNode o&&o.SceneMaterialId>0?o.SceneMaterialId:table.BaseId;var selected=id==table.BaseId?root:table.Entries.SingleOrDefault(e=>e.Id==id)?.Material;if(selected is null)return;
  bool coordinates=HasDisplacement(selected)||selected.EffectiveTextureLayers.Any(t=>t.Enabled);bool repeated=node is OrbitProgramFieldNode orbit&&FieldSeedRepeat.Active(orbit.SeedRepeat);
  bool localCoordinates=table.Entries.Length>0 && node is OrbitProgramFieldNode or PrimitiveFieldNode;
  if(coordinates&&(placed||repeated)&&!localCoordinates)throw new NotSupportedException("Placed/repeated object material"+id+" needs its matching coordinate sampler. Transforms on other, untextured objects do not block this material.");
 }
 public bool Contains(int id)=>id==BaseId||Entries.Any(e=>e.Id==id);
 static bool SupportsSignedSmoothDisplacement(System.Collections.Generic.IReadOnlyList<FieldNode> nodes){
  if(nodes.Any(n=>n is not (PrimitiveFieldNode {Primitive:{Kind:PrimitiveKind.Sphere or PrimitiveKind.Box,Empty:false}} or BooleanFieldNode {Operation:CsgOperation.Union,OfficialEvaluation:false} or FieldTransformNode)))return false;
  var smooth=nodes.OfType<BooleanFieldNode>().Where(n=>n.Smooth).ToArray();
  return smooth.Length>0&&smooth.All(n=>n.PostOrder().OfType<PrimitiveFieldNode>().Select(p=>p.Primitive.MaterialId).Distinct().Count()==1);
 }
 public static bool UsesSignedSmoothDisplacement(FieldGraph field,MaterialControls? material){
  if(material?.SceneMaterials is not{Entries.Length:>0} table)return false;
  var nodes=field.Root.PostOrder();
  return SupportsSignedSmoothDisplacement(nodes)&&HasBoundDisplacedTransmission(nodes,material,table);
 }
 static bool HasBoundDisplacedTransmission(System.Collections.Generic.IReadOnlyList<FieldNode> nodes,MaterialControls material,SceneMaterialControls table){
  var usedIds=nodes.Select(n=>n switch{
   PrimitiveFieldNode p=>p.Primitive.MaterialId,
   OrbitProgramFieldNode {SceneMaterialId:>0} o=>o.SceneMaterialId,
   OrbitProgramFieldNode or MandelbulbFieldNode or OfficialFormulaFieldNode=>table.BaseId,
   _=>0
  }).ToHashSet();
  var materials=table.Entries.Where(e=>usedIds.Contains(e.Id)).Select(e=>e.Material);
  if(usedIds.Contains(table.BaseId))materials=materials.Prepend(material);
  var boundMaterials=materials.ToArray();
  return boundMaterials.Any(m=>m.Transmission is{Transparency:>0})&&boundMaterials.Any(HasDisplacement);
 }
 static void EnsureDisplacedOptics(FieldGraph field,MaterialControls material,SceneMaterialControls table){
  if(table.Entries.Length==0)return;
  var nodes=field.Root.PostOrder();
  if(!HasBoundDisplacedTransmission(nodes,material,table)||SupportsSignedSmoothDisplacement(nodes))return;
  if(nodes.Any(n=>n is not (OrbitProgramFieldNode or PrimitiveFieldNode {Primitive.Kind:PrimitiveKind.Sphere or PrimitiveKind.Box} or BooleanFieldNode {Smooth:false} or FieldRepeatNode or FieldTransformNode)))
   throw new NotSupportedException("Displaced multi-material transmission requires orbit, sphere or box fields with hard Boolean operations, placement or repeat.");
 }
 public static void EnsureBindings(FieldGraph field,MaterialControls? material,SurfaceTextureControls? textures=null){if(material?.SceneMaterials is not{} table){if(field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(o=>o.SceneMaterialId>1))throw new ArgumentException("Non-default orbit material IDs require a Scene Materials table.");if(field.Root.PostOrder().OfType<PrimitiveFieldNode>().Any(p=>p.Primitive.MaterialId!=1))throw new ArgumentException("Non-default primitive material IDs require a Scene Materials table.");return;}table.Validate(material);EnsureDisplacedOptics(field,material,table);EnsureCoordinateScopes(field.Root,material,table);if(field.Root.PostOrder().Count+(field.IterationFogMasks?.Count??0)>=64)throw new NotSupportedException("Scene Materials require one free material context node in the64-node scene budget.");foreach(var orbit in field.Root.PostOrder().OfType<OrbitProgramFieldNode>())if(orbit.SceneMaterialId>0&&!table.Contains(orbit.SceneMaterialId))throw new ArgumentException("Orbit material ID"+orbit.SceneMaterialId+" is absent from the scene material table.");if(table.Entries.Length>0&&textures is not null&&(textures.ColorEnabled||textures.LuminosityEnabled||textures.DiffusionEnabled||textures.RoughnessEnabled||textures.NormalMapEnabled||textures.ReflectanceEnabled||textures.DisplacementEnabled))throw new NotSupportedException("Scene Materials with legacy coordinate textures require object-specific samplers.");foreach(var node in field.Root.PostOrder().OfType<PrimitiveFieldNode>())if(!table.Contains(node.Primitive.MaterialId))throw new ArgumentException("Primitive material ID"+node.Primitive.MaterialId+" is absent from the scene material table.");}
}
