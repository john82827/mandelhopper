// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;using System.Text.RegularExpressions;
namespace Mandelhopper.Core;
internal static class FractSceneMaterials{
 internal static CapturePreset Read(FractAccess a,CapturePreset preset,FractSlot slot,int baseId,string sharedDirectory){
  var ids=a.Document.Entries.Where(e=>e.Section=="main_parameters").Select(e=>Regex.Match(e.Key,"^(primitive_[a-zA-Z0-9]+_[1-9][0-9]*)_enabled$")).Where(m=>m.Success&&a.B(m.Groups[1].Value+"_enabled")).Select(m=>a.I(m.Groups[1].Value+"_material_id")).Concat(a.B("boolean_operators")?a.Slots().Where(s=>s.Enabled&&s.FormulaId!=0).Select(s=>s.MaterialId):Array.Empty<int>()).Where(id=>id!=baseId).Distinct().OrderBy(id=>id).ToArray();
  if(ids.Length==0&&baseId==1)return preset;
  var entries=ids.Select(id=>{var p=FractPresetAdapter.Read(a,slot with{MaterialId=id},sharedDirectory);return new SceneMaterialEntry(id,p.Material!,p.Coloring);}).ToArray();
  // reflections_max is a scene-wide depth. The native ray-node cap is derived
  // from the most demanding material, not a separate imported object property.
  var all=entries.Select(e=>e.Material).Prepend(preset.Material??new()).ToArray();int budget=all.Where(MaterialControls.NeedsOwnOptics).Select(m=>m.Transmission!.MaximumRays).DefaultIfEmpty(256).Max();
  MaterialControls SharedBudget(MaterialControls m)=>m.Transmission is{} t?m with{Transmission=t with{MaximumRays=budget}}:m;
  preset=preset with{Material=SharedBudget(preset.Material??new())};entries=entries.Select(e=>e with{Material=SharedBudget(e.Material)}).ToArray();
  var material=SceneMaterialControls.Assemble(preset.Material??new(),new(baseId,entries));return preset with{Material=material};
 }
}
