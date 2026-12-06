// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.IO;using System.Linq;
using Grasshopper.Kernel;using Mandelhopper.Core;using Mandelhopper.Backends.OpenCl;
namespace Mandelhopper.Grasshopper;

public sealed record FractGhGraphResult(byte[]? Data,string[] Report,int Objects)
{
 public bool Success=>Data is not null;
}

/// <summary>Editable authoring export. No opaque scene/Field/Preset literals in generated documents.</summary>
public static class FractGhGraph
{
 public static string[] InspectBindings(FractDocument document,string sharedDirectory="") {using var c=new FractGraphCanvas();var scene=FractScenes.Read(document,sharedDirectory);return scene.CanRender?new FractGraphBuilder(c,scene).MappingGaps():scene.Issues.Where(i=>i.Blocking).Select(i=>i.Key+": "+i.Message).ToArray();}
 public static FractGhGraphResult Build(FractDocument document,string sharedDirectory="",bool missingImageFallback=true,bool allowRgb8=true)
 {
  using var canvas=new FractGraphCanvas{AllowRgb8=allowRgb8};
  var report=new List<string>();
  try{
   var source=document;
   // 公式 UI 以外的參數（公式不讀，NVIDIA 影像證明沒有作用）改回原版預設，讓匯出器能用公式元件表示（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 8 節）
   if(FractGraphBuilder.DropExtraFormulaParameters){var normalized=OfficialFormulaExtraParameters.Normalize(document,sharedDirectory);if(OfficialFormulaExtraParameters.Find(normalized).Count>0){document=OfficialFormulaExtraParameters.Drop(normalized,out var dropped);if(dropped.Count>0)report.Add("NOTE formula parameters outside the official formula UI reset to defaults (not read by the formula): "+string.Join(", ",dropped));}}
   var scene=FractScenes.Read(document,sharedDirectory,missingImageFallback);
   report.AddRange(scene.Issues.Where(i=>i.Blocking||i.Section=="missing-image").Select(i=>(i.Blocking?"BLOCK ":"NOTE ")+i.Key+": "+i.Message));
   if(!scene.CanRender)return new(null,report.ToArray(),0);
   var builder=new FractGraphBuilder(canvas,scene);var field=builder.Field(scene.Field!.Root);var preset=builder.Settings(scene.Preset!,"Capture Preset");var camera=builder.Camera();var nebula=scene.Nebula is null?null:builder.Settings(scene.Nebula,"Nebula Settings");
   canvas.SolveData();
   var actualField=field.VolatileData.AllData(true).OfType<FieldGoo>().Single().Value;var actualPreset=preset.VolatileData.AllData(true).OfType<CapturePresetGoo>().Single().Value;var actualCamera=camera.VolatileData.AllData(true).OfType<CaptureCameraGoo>().Single().Value;
   var comparison=OpenClMandelbulb.CompareAuthoringScene(scene.Field,scene.Preset!,scene.Camera!,actualField,actualPreset,actualCamera,allowRgb8?1d/255+1e-7:0);
   report.AddRange(canvas.Notes.Distinct());
   if(nebula is not null){var actualNebula=nebula.VolatileData.AllData(true).OfType<NebulaGoo>().Single().Value;if(System.Text.Json.JsonSerializer.Serialize(actualNebula)!=System.Text.Json.JsonSerializer.Serialize(scene.Nebula)){report.Add("BLOCK generated Nebula controls differ from canonical settings.");return new(null,report.ToArray(),canvas.Document.ObjectCount);}}
   if(!comparison.Equivalent){foreach(var c in canvas.Document.Objects.OfType<CaptureCameraSettings>())foreach(int i in new[]{1,2,3})foreach(var g in c.Params.Input[i].VolatileData.AllData(true)){string xyz=g switch{global::Grasshopper.Kernel.Types.GH_Point p=>p.Value.X.ToString("R")+" "+p.Value.Y.ToString("R")+" "+p.Value.Z.ToString("R"),global::Grasshopper.Kernel.Types.GH_Vector v=>v.Value.X.ToString("R")+" "+v.Value.Y.ToString("R")+" "+v.Value.Z.ToString("R"),_=>g?.ToString()??"null"};report.Add("Diagnostic camera input "+i+": "+xyz);}report.AddRange(comparison.Differences.Select(x=>"BLOCK generated graph mismatch: "+x));return new(null,report.ToArray(),canvas.Document.ObjectCount);}
   if(!allowRgb8&&canvas.Notes.Any(n=>n.StartsWith("RGB8 REPRESENTATION GAP:",StringComparison.Ordinal))){report.Add("BLOCK: exact RGB authoring inputs are required; no quantized file was written.");return new(null,report.ToArray(),canvas.Document.ObjectCount);}
   // Validate persisted wires and native control values, including first evaluation after reopening.
   using(var reopened=new FractGraphCanvas(canvas.Serialize())){
    reopened.SolveData();
    IGH_Param Output(IGH_Param original){var owner=original.Attributes.GetTopLevel.DocObject;var copy=reopened.Document.FindObject(owner.InstanceGuid,false);return copy is GH_Component component?component.Params.Output[((GH_Component)owner).Params.Output.IndexOf(original)]:(IGH_Param)copy;}
    var persisted=OpenClMandelbulb.CompareAuthoringScene(scene.Field,scene.Preset!,scene.Camera!,Output(field).VolatileData.AllData(true).OfType<FieldGoo>().Single().Value,Output(preset).VolatileData.AllData(true).OfType<CapturePresetGoo>().Single().Value,Output(camera).VolatileData.AllData(true).OfType<CaptureCameraGoo>().Single().Value,allowRgb8?1d/255+1e-7:0);
    if(!persisted.Equivalent){report.AddRange(persisted.Differences.Select(x=>"BLOCK reopened graph mismatch: "+x));return new(null,report.ToArray(),canvas.Document.ObjectCount);}
    if(nebula is not null&&System.Text.Json.JsonSerializer.Serialize(Output(nebula).VolatileData.AllData(true).OfType<NebulaGoo>().Single().Value)!=System.Text.Json.JsonSerializer.Serialize(scene.Nebula))throw new InvalidOperationException("Reopened Nebula settings differ.");
   }
   builder.AddDisabledPreview(field,preset,nebula);
   builder.AddViewportSync(camera);
   canvas.Text("Origin / validation", "Editable Mandelhopper graph\nSource: "+source.SourcePath+"\nMandelbulber "+source.FileVersion+" → "+FractSchema.UpstreamCommit+"\nPreview is off. Camera is explicit and does not change the viewport until Viewport Sync E is set True (Restore returns the previous view).\n"+string.Join("\n",report));
   report.Add("PASS: existing-component graph and reopened GH file match canonical Field / renderer settings / camera.");
   canvas.Layout();
   return new(canvas.Serialize(),report.ToArray(),canvas.Document.ObjectCount);
  }catch(Exception e) when(e is ArgumentException or InvalidOperationException or NotSupportedException or InvalidDataException){report.Add("BLOCK "+e.Message);return new(null,report.ToArray(),canvas.Document.ObjectCount);}
 }
 public static string Write(FractGhGraphResult result,string folder,string name)
 {
  if(!result.Success)throw new InvalidOperationException("Graph export is blocked; inspect Report.");
  if(!Path.IsPathFullyQualified(folder)||!Directory.Exists(Mandelhopper.Core.OutputFolder.Prepare(folder)))throw new ArgumentException("Existing absolute export folder required.");
  if(string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith('.')||name.EndsWith(' '))throw new ArgumentException("Plain GH filename stem required.");
  string stem=name.EndsWith(".gh",StringComparison.OrdinalIgnoreCase)?name[..^3]:name;
  for(int i=0;i<10000;i++){
   string path=Path.Combine(folder,stem+(i==0?"":"-"+i.ToString("D3"))+".gh");FileStream output;
   try{output=new(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);}catch(IOException)when(File.Exists(path)){continue;}
   try{using(output){output.Write(result.Data!);output.Flush(true);}return path;}catch{output.Dispose();File.Delete(path);throw;}
  }
  throw new IOException("No free numbered GH output filename.");
 }
}

internal sealed partial class FractGraphBuilder
{
 internal IGH_Param Camera()
 {
  var c=Node<CaptureCameraSettings>("Explicit Imported Camera");var camera=scene.Camera!;
  Put(c,0,false);Put(c,1,camera.Eye);Put(c,2,FractDocument.Vector(effective.Find("main_parameters","target")?.Value??FractSchema.Default("main_parameters","target")!));Put(c,3,FractDocument.Vector(effective.Find("main_parameters","camera_top")?.Value??FractSchema.Default("main_parameters","camera_top")!));Put(c,4,Math.Atan(camera.Top/camera.Near)*360/Math.PI);Put(c,5,camera.Perspective);Put(c,6,camera.Top-camera.Bottom);Put(c,7,camera.Near);Put(c,8,false);Put(c,9,false);Put(c,10,(double)scene.Width/scene.Height);
  return c.Params.Output[0];
 }
 /// <summary>原檔相機套到 Rhino 視窗：Capture Viewport Sync（E 預設 False，切成 True 才鎖定作用中的視窗；R 按鈕還原，0.3.77-beta.25）。</summary>
 internal void AddViewportSync(IGH_Param camera)
 {
  var c=Node<CaptureViewportSync>("Viewport Sync / original camera");canvas.Wire(c,0,camera,"Viewport Sync.Cameras");Put(c,2,false);canvas.Wire(c,3,canvas.Button("Restore"),"Viewport Sync.Restore");
  // 原檔的 target 接到 Viewport Sync：Rhino 旋轉以它為中心（否則沿用同步前視窗的目標距離，稍微一轉畫面就跑掉）
  if(camera.Attributes.GetTopLevel.DocObject is CaptureCameraSettings source){int t=c.Params.Input.FindIndex(p=>p.Name=="Target");var target=source.Params.Output.FirstOrDefault(p=>p.Name=="Target");if(t<0||target is null)throw new InvalidOperationException("Viewport Sync / Capture Camera has no Target parameter.");canvas.Wire(c,t,target,"Viewport Sync.Target");}
 }
 internal void AddDisabledPreview(IGH_Param field,IGH_Param preset,IGH_Param? nebula=null)
 {
  var c=Node<RayMarchPresetPreview>("Preview / initially off");canvas.Wire(c,0,field,"Preview.Field");Put(c,3,false);canvas.Wire(c,5,preset,"Preview.Preset");if(c.Params.Input.Count>6)canvas.Wire(c,6,canvas.Choices("Engine",new[]{("Mandelhopper","0"),("Auto","1")},"1"),"Preview.Engine");/* Engine=Auto（Value List，0.3.77-beta.21）：載入的場景能用原版 kernel 時就用原版 */
  // nebula 場景：Nebula Settings 接到 Preview 的 N（beta.19 起），Engine=Auto 時視窗直接顯示原版 2.34 nebula
  if(nebula is not null){int n=c.Params.Input.FindIndex(p=>p.Name=="Nebula");if(n<0)throw new InvalidOperationException("Preset Preview has no Nebula input.");canvas.Wire(c,n,nebula,"Preview.Nebula");}
 }
}
