// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;

/// <summary>Lossless document interchange is independent of bounded native scene conversion.
/// A blocked conversion never substitutes a default Field or emits a usable render bundle.</summary>
public static class FractScenes
{
 public const string Header="# Mandelbulber settings file\n# version 2.34\n# only modified parameters\n[main_parameters]\n";
 public static FractSceneMapping Read(FractDocument document,string sharedDirectory="")=>Read(document,sharedDirectory,true);
 public static FractSceneMapping Read(FractDocument document,string sharedDirectory,bool allowMissingImages)
 {
  var model=FractCompatibility.Normalize(document);var a=new FractAccess(model.EffectiveDocument){AllowMissingImages=allowMissingImages};a.Issues.AddRange(model.Issues);FieldGraph? field=null;RayCamera? camera=null;CapturePreset? preset=null;FractSlot[] slots=Array.Empty<FractSlot>();int width=0,height=0,projection=0,materialId=1;NebulaControls? nebula=null;
  void Part(string key,Action read){try{read();}catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.IO.InvalidDataException or NotSupportedException or FormatException or OverflowException){a.Unsupported(key,e.Message);}}
  if(document.Format=="application")a.Unsupported("format","Application settings are not a complete scene; original document remains exportable.");
  Part("slots",()=>slots=a.Slots());if(slots.Length==9)Part("formula",()=>{bool primitiveOnly=!a.B("boolean_operators")&&!a.B("hybrid_fractal_enable")&&(!slots[0].Enabled||slots[0].FormulaId==0)&&FractPrimitiveAdapter.Names(a).Any(n=>a.B(n+"_enabled"));if(!primitiveOnly)field=FractFormulaAdapter.Read(a,slots);if(field is not null&&!a.B("boolean_operators"))field=FractPlacementAdapter.Read(a,field);});
  Part("global_foldings",()=>{if(field is not null)field=FieldGlobalFolds.Read(a,field);});
  Part("distance_modes",()=>{if(field is not null)field=FieldDistanceModes.Read(a,field);});
  Part("limits",()=>{if(a.B("limits_enabled")&&!a.B("nebula_mode")&&field is not null)field=FieldLimitNode.Apply(field,a.V("limit_min"),a.V("limit_max"));});
  Part("linear_DE_offset",()=>{double offset=a.D("linear_DE_offset");if(offset==0)return;if(a.B("hybrid_fractal_enable")&&!a.B("boolean_operators")&&field is not null&&field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(FieldLinearDeOffset.Supports))field=FieldLinearDeOffset.Apply(field,offset);else a.Issues.Add(new("main_parameters","linear_DE_offset","Official GPU applies this only to Hybrid analytic Linear DE; retained inactive for single/Boolean or Delta/log/custom DE.",false));});
  Part("delta_precision",()=>{if(a.B("advanced_quality")&&field is not null)field=FieldDeltaPrecision.Apply(field,a.D("deltade_relative_delta"));});
  Part("camera",()=>{width=a.I("image_width");height=a.I("image_height");if(width<5||height<5||width>65535||height>65535)throw new ArgumentException("Official scene dimensions5..65535 required; individual Capture tools have their own bounded limits.");foreach(string k in new[]{"camera_rotation","camera_distance_to_target"})a.Used.Add(("main_parameters",k));projection=a.I("perspective_type");if(projection<0||projection>3)throw new NotSupportedException("Unknown official camera lens; no perspective substitute.");double sourceFov=a.D("fov");if(projection!=0)new ProjectionLensControls(projection,sourceFov).Validate();camera=CaptureCameras.Create(a.V("camera"),a.V("target"),a.V("camera_top"),(double)width/height,projection==0?sourceFov:53.13);});
  if(slots.Length==9)Part("preset",()=>{materialId=a.B("boolean_operators")?slots[0].MaterialId:a.I("formula_material_id");preset=FractPresetAdapter.Read(a,slots[0] with{MaterialId=materialId},sharedDirectory);});
  if(preset is not null&&slots.Length==9)Part("scene_materials",()=>preset=FractSceneMaterials.Read(a,preset,slots[0],materialId,sharedDirectory));
  Part("primitives",()=>{bool noFractal=field is null;if(preset is not null)field=FractPrimitiveAdapter.Read(a,field,materialId,preset);if(noFractal&&field is not null&&a.B("limits_enabled")&&!a.B("nebula_mode"))field=FieldLimitNode.Apply(field,a.V("limit_min"),a.V("limit_max"));});
  Part("nebula_mode",()=>{if(!a.B("nebula_mode"))return;var gradients=new List<MaterialGradientControls>();foreach(string prefix in new[]{"x_axis","y_axis","z_axis","iterations"}){var g=FractPresetAdapter.Gradient(a.R("nebula_"+prefix+"_colors"));gradients.Add(new(g.Channel,a.B("nebula_"+prefix+"_colors_enabled"),g.Colors,g.Positions));}nebula=new(a.I("nebula_samples_per_pixel"),a.I("nebula_min_iteration"),a.B("nebula_inner_enabled"),a.B("nebula_outer_enabled"),a.B("limits_enabled")?a.V("limit_min"):new(-2,-2,-2),a.B("limits_enabled")?a.V("limit_max"):new(2,2,2),a.B("nebula_grid_domain_enabled"),new(a.D("nebula_x_grid_size"),a.D("nebula_y_grid_size"),a.D("nebula_z_grid_size")),(NebulaColorMix)a.I("nebula_color_mixing"),a.D("nebula_brightness"),a.D("gamma"),a.B("nebula_constant_brightness"),XGradient:gradients[0],YGradient:gradients[1],ZGradient:gradients[2],IterationGradient:gradients[3]);nebula.Validate();if(field is not null)NebulaControls.Resolve(field);});
  if(nebula is not null&&preset?.CameraEffects?.Lens is not null)a.Unsupported("perspective_type","Nebula native-lens density projection needs its own validated adapter; surface lens is not substituted.");
  if(nebula is not null&&preset?.CameraEffects?.MonteCarlo is{Enabled:true})a.Unsupported("DOF_monte_carlo","Nebula uses its own orbit-density sampler; primary Monte Carlo is not substituted.");
  if(preset is not null)Part("random_lights_placement",()=>RandomLightDistribution.EnsurePlacementCompatibility(preset.AuxiliaryLights,preset.Material,preset.Texture));
  if(field is not null&&preset is not null)Part("texture_fractalize",()=>TextureFractalizationControls.Ensure(field,preset.Material,preset.Texture));
  if(field is not null&&preset is not null)Part("distance_modes_optics",()=>FieldDistanceModes.EnsureRenderCompatibility(field,preset.Material));
  if(field is not null&&field.Root.PostOrder().OfType<FieldRepeatNode>().Any()&&preset is not null&&FractPlacementAdapter.HasCoordinateTextures(preset)&&!TextureFractalizationControls.IsActive(preset.Material,preset.Texture))a.Unsupported("repeat","Nested Field Repeat geometry is supported; coordinate texture/displacement sampling requires its matching object-coordinate adapter.");
  if(field is not null&&field.Root.PostOrder().OfType<FieldTransformNode>().Any()&&preset is not null&&FractPlacementAdapter.HasCoordinateTextures(preset)&&!TextureFractalizationControls.IsActive(preset.Material,preset.Texture))a.Unsupported("fractal_rotation","Global placement with active coordinate textures needs the matching official texture-coordinate adapter; geometry-only placement is validated.");
  if(field is not null&&preset is not null&&field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>FieldSeedRepeat.Active(n.SeedRepeat))&&FractPlacementAdapter.HasCoordinateTextures(preset)&&!TextureFractalizationControls.IsActive(preset.Material,preset.Texture))a.Unsupported("repeat","Periodic surface-texture coordinates need their matching adapter; orbit palette coloring is validated, coordinate textures are not substituted.");
  if(field is not null&&preset?.Material is{SceneMaterials.Entries.Length:>0} boundMaterial)Part("scene_material_bindings",()=>SceneMaterialControls.EnsureBindings(field,boundMaterial,preset.Texture));
  foreach(var e in model.EffectiveDocument.Entries.GroupBy(x=>(x.Section,x.Key)).Select(x=>x.Last()))
  {
   if(a.Used.Contains((e.Section,e.Key))||FractSchema.IsDefault(e))continue;
   if(e.Section=="main_parameters"&&string.IsNullOrWhiteSpace(e.Script)){
    if(Regex.IsMatch(e.Key,"^formula_(position|rotation|repeat|scale)_[1-9]$")&&!a.B("boolean_operators")){a.Issues.Add(new(e.Section,e.Key,"Official calculate_distance.cpp applies per-slot placement only in Boolean mode; retained inactive for single/Hybrid mode.",false));continue;}
    if(e.Key=="DE_thresh"&&!a.B("constant_DE_threshold")){a.Issues.Add(new(e.Section,e.Key,"Official render_worker/trace_behind uses this fixed threshold only when constant_DE_threshold is enabled; pixel-dependent marching remains selected.",false));continue;}
   }
   var inactiveNote=FractInactiveSettings.Note(a,e,model.SourceVersion);if(inactiveNote is not null){a.Issues.Add(new(e.Section,e.Key,inactiveNote,false));continue;}
   bool inactive=e.Section.StartsWith("fractal_",StringComparison.Ordinal)&&e.Section!="fractal_1"&&!a.B("hybrid_fractal_enable")&&!a.B("boolean_operators");
   var inactiveSetting=e.Section=="main_parameters"&&string.IsNullOrWhiteSpace(e.Script)?Regex.Match(e.Key,"^formula_(position|rotation|repeat|scale|maxiter|material_id)_([1-9])$"):null;
   if(inactiveSetting?.Success==true&&slots.Length==9){var s=slots[int.Parse(inactiveSetting.Groups[2].Value)-1];if(!s.Enabled||s.FormulaId==0)inactive=true;}
   var sourceSlot=Regex.Match(e.Section,"^fractal_([1-9])$");if(sourceSlot.Success&&slots.Length==9&&(!a.B("boolean_operators")||FractSchema.Spec(e.Section,e.Key) is not null&&string.IsNullOrWhiteSpace(e.Script))&&(!slots[int.Parse(sourceSlot.Groups[1].Value)-1].Enabled||slots[int.Parse(sourceSlot.Groups[1].Value)-1].FormulaId==0))inactive=true;
   var material=Regex.Match(e.Key,"^mat([1-9][0-9]*)_");if(material.Success&&slots.Length==9&&int.Parse(material.Groups[1].Value)!=materialId&&preset?.Material?.SceneMaterials?.Contains(int.Parse(material.Groups[1].Value))!=true)inactive=true;
   var note=FractCompatibility.MetadataNote(e);if(note is not null){a.Issues.Add(new(e.Section,e.Key,note,false));continue;}
   var spec=FractSchema.Spec(e.Section,e.Key);bool app=spec?.StorageClass is "paramApp" or "paramNoSave" or "paramOnlyForNet";
   a.Issues.Add(new(e.Section,e.Key,inactive?"Unused slot/material retained without executing it.":app?"Application/UI metadata retained; not a native rendering input.":"Parameter retained exactly, but has no validated native scene mapping.",!inactive&&!app));
  }
  foreach(string issue in document.Issues)a.Issues.Add(new("document","parse",issue,false));
  bool blocked=a.Issues.Any(x=>x.Blocking);var official=document.Format=="application"?null:new OfficialSceneSource(document);if(preset is not null){preset=preset with{Official=official};if(official is not null)OfficialImportedPresets.Register(preset,official);}if(field is not null&&official is not null)field=field.WithOfficialPatch(OfficialParameterPatch.FromDocument(official));return new(document,blocked?null:field,blocked?null:camera,blocked?null:preset,width,height,slots,a.Issues.ToArray(),blocked?null:nebula,projection){Model=model,Official=official};
 }
}
