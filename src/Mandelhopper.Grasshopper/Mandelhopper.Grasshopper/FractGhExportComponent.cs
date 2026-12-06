// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.IO;using System.Linq;using System.Threading;using System.Threading.Tasks;
using Grasshopper.Kernel;using Rhino;
namespace Mandelhopper.Grasshopper;

public sealed class FractGhExportComponent:RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 string file="";string[] report=Array.Empty<string>();
 public FractGhExportComponent():base("Fract GH Export","Fract → GH","Export an editable, verified Grasshopper definition using existing Mandelhopper components and native controls. Formula/nine-slot/field/category settings are wired explicitly. The generated Preview starts off. Never overwrites a file."){}
 public override Guid ComponentGuid=>new("a0710000-a306-4f02-b22b-a07100000001");
 protected override void RegisterInputParams(GH_InputParamManager p)
 {
  p.AddParameter(new FractParameter(),"Document","D","Original loaded or patched .fract document.",GH_ParamAccess.item);p[0].Optional=true;
  p.AddTextParameter("Folder","P","Folder for the new GH file (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves).",GH_ParamAccess.item,"");
  p.AddTextParameter("Name","N","Blank uses the source filename. Existing files receive a numbered suffix.",GH_ParamAccess.item,"");
  p.AddTextParameter("Shared Directory","SD","Optional official shared-data directory.",GH_ParamAccess.item,"");
  p.AddBooleanParameter("Missing Image Fallback","MF","Retain unavailable image layers disabled, preserving original references. Warnings appear in Report.",GH_ParamAccess.item,true);
  p.AddBooleanParameter("Write","W","Action button. First evaluation True never writes. Generates and verifies before writing.",GH_ParamAccess.item,false);
  p.AddBooleanParameter("Cancel","X","Cancel a queued export; existing files remain intact.",GH_ParamAccess.item,false);
 }
 protected override void RegisterOutputParams(GH_OutputParamManager p)
 {
  p.AddTextParameter("File","P","Last completed new GH file.",GH_ParamAccess.item);p.AddTextParameter("Report","R","Bindings, original missing-image warnings, RGB8 quantization and exact comparison results.",GH_ParamAccess.list);p.AddTextParameter("Status","S","Export progress/result; changing inputs clears the completed state.",GH_ParamAccess.item);
 }
 static FractGhGraphResult BuildOnUi(FractGoo document,string shared,bool fallback,CancellationToken token)
 {
  var completion=new TaskCompletionSource<FractGhGraphResult>(TaskCreationOptions.RunContinuationsAsynchronously);
  using var registration=token.Register(()=>completion.TrySetCanceled(token));
  RhinoApp.InvokeOnUiThread((Action)(()=>{if(token.IsCancellationRequested)return;try{completion.TrySetResult(FractGhGraph.Build(document.Value,shared,fallback,allowRgb8:true));}catch(Exception e){completion.TrySetException(e);}}));
  return completion.Task.GetAwaiter().GetResult();
 }
 protected override void SolveInstance(IGH_DataAccess da)
 {
  if(da.Iteration>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"One document per Fract GH Export.");return;}
  var document=new FractGoo();string folder="",name="",shared="";bool fallback=true,write=false,stop=false;
  if(!PathInput.Get(this, da, 1, ref folder)||!da.GetData(2,ref name)||!PathInput.Get(this, da, 3, ref shared)||!da.GetData(4,ref fallback)||!da.GetData(5,ref write)||!da.GetData(6,ref stop))return;
  if(!da.GetData(0,ref document)||!document.IsValid)WaitForInput(write,stop,"Waiting for a .fract document; then press Write.");
  else{
   InputReady("Write");string stem=string.IsNullOrWhiteSpace(name)?Path.GetFileNameWithoutExtension(document.Value.SourcePath):name;if(string.IsNullOrWhiteSpace(stem))stem="Scene";
   Trigger(write,stop,token=>{token.ThrowIfCancellationRequested();ReportWork(0,2,"Build editable GH graph");var result=BuildOnUi(document,shared,fallback,token);token.ThrowIfCancellationRequested();if(!result.Success)return(result,File:"");ReportWork(1,2,"Write verified GH file");string path=FractGhGraph.Write(result,folder,stem);ReportWork(2,2,"Complete");return(result,File:path);},value=>{var completed=((FractGhGraphResult Result,string File))value;report=completed.Result.Report;if(!completed.Result.Success)throw new InvalidOperationException("Editable GH export blocked; inspect Report. No file was written.");file=completed.File;});
  }
  da.SetData(0,file);da.SetDataList(1,report);da.SetData(2,JobStatus);
 }
}
