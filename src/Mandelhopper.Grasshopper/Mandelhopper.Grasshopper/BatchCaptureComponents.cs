// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Backends.OpenCl;
using Rhino;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;

public sealed class CaptureCameraGoo : GH_Goo<RayCamera>
{
    public CaptureCameraGoo() { }
    public CaptureCameraGoo(RayCamera v) { Value = v; }
    public override bool IsValid { get { try { Value.Validate(); return true; } catch { return false; } } }
    public override string TypeName => "Capture Camera";
    public override string TypeDescription => "World camera and vertical framing; does not modify a Rhino viewport";
    public override IGH_Goo Duplicate() => Value is null ? new CaptureCameraGoo() : new CaptureCameraGoo(Value);
    public override string ToString() => Value is null ? "No camera" : $"{(Value.Perspective ? "Perspective" : "Orthographic")} camera at {Value.Eye}";
    public override bool Write(GH_IWriter w) { if (Value is not null) w.SetString("Camera", JsonSerializer.Serialize(Value)); return true; }
    public override bool Read(GH_IReader r) { try { Value = r.ItemExists("Camera") ? JsonSerializer.Deserialize<RayCamera>(r.GetString("Camera"))! : null!; return Value is null || IsValid; } catch { Value = null!; return false; } }
}
public sealed class CaptureCameraParameter : HiddenTextureParameter<CaptureCameraGoo>
{
    public CaptureCameraParameter() : base(new("Capture Camera", "Cam", "Camera for the batch renderer", "Mandelhopper", "05 Render"), new("676d1a98-2cef-486c-8b5a-03093878822c")) { }
}
public sealed class CapturePresetGoo : GH_Goo<CapturePreset>
{
    public CapturePresetGoo() { Value = new(); }
    public CapturePresetGoo(CapturePreset v) { Value = v; }
    public override bool IsValid => Value is not null;
    public override string TypeName => "Capture Preset";
    public override string TypeDescription => "Connected render settings; field and cameras are supplied separately";
    public override IGH_Goo Duplicate() => new CapturePresetGoo(JsonSerializer.Deserialize<CapturePreset>(JsonSerializer.Serialize(Value))!);
    public override string ToString() => "Batch capture render settings";
    public override bool Write(GH_IWriter w) { w.SetString("Preset", JsonSerializer.Serialize(Value)); return true; }
    public override bool Read(GH_IReader r) { try { Value = JsonSerializer.Deserialize<CapturePreset>(r.GetString("Preset"))!; return IsValid; } catch { return false; } }
}
public sealed class CapturePresetParameter : HiddenTextureParameter<CapturePresetGoo>
{
    public CapturePresetParameter() : base(new("Capture Preset", "S", "Batch capture render settings", "Mandelhopper", "05 Render"), new("5eb23c5a-dca4-43ed-b279-4949a3d7d050")) { }
}

public sealed class CaptureCameraSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    RayCamera? frozen;Point3d frozenTarget;
    public CaptureCameraSettings() : base("Capture Camera", "Capture Camera", "Read the active view or construct an explicit world camera. Does not change Rhino views. Batch output preserves vertical framing at the chosen pixel aspect.", "Mandelhopper", "04 Scene & Settings") { Hidden = true; }
    public override Guid ComponentGuid => new("8ac45e85-9301-4312-8247-2b1ec945a143");
    public override GH_Exposure Exposure => GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddBooleanParameter("Use Viewport", "V", "True reads active view and ignores custom camera inputs; False uses Eye/Target/Up/FOV/Perspective/Height/Near.", GH_ParamAccess.item, true);
        p.AddPointParameter("Eye", "E", "Custom world eye.", GH_ParamAccess.item, new Point3d(6,-6,4));
        p.AddPointParameter("Target", "T", "Custom world look-at target.", GH_ParamAccess.item, Point3d.Origin);
        p.AddVectorParameter("Up", "U", "Custom approximate up; cannot be parallel to eye-target.", GH_ParamAccess.item, Vector3d.ZAxis);
        p.AddNumberParameter("Vertical FOV", "FOV", "Perspective vertical angle in degrees, 0..179 exclusive.", GH_ParamAccess.item, 45);
        p.AddBooleanParameter("Perspective", "P", "Custom perspective mode; False uses Orthographic Height.", GH_ParamAccess.item, true);
        p.AddNumberParameter("Orthographic Height", "H", "Full vertical world span, only in custom orthographic mode.", GH_ParamAccess.item, 4);
        p.AddNumberParameter("Near", "N", "Positive custom camera frustum reference distance; not a field clip/bounding radius.", GH_ParamAccess.item, .1);
        p.AddBooleanParameter("Refresh View", "R", "Button pulse forces this node to reread the active view. Connect the same Run button as Batch Capture to refresh the camera before each job. No GPU work.", GH_ParamAccess.item, false);
        p.AddBooleanParameter("Freeze Base", "F", "While True, retain the first solved base camera/target so viewport Sync cannot feed its preview pose back into the next Run. False clears the latch. Session-only; no viewport changes.", GH_ParamAccess.item, false);
        p.AddNumberParameter("Aspect Ratio","AR","Custom camera width/height; unconnected retains16/9. Does not change viewport.",GH_ParamAccess.item,16d/9);p[10].Optional=true;
    }
    public override bool Read(GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==10){var p=new global::Grasshopper.Kernel.Parameters.Param_Number{Name="Aspect Ratio",NickName="AR",Optional=true};Params.RegisterInputParam(p);Params.OnParametersChanged();}return ok;}
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new CaptureCameraParameter(), "Camera", "C", "Connect to Orbit Cameras or Batch Capture.", GH_ParamAccess.item);
        p.AddPointParameter("Eye", "E", "Actual camera eye.", GH_ParamAccess.item);
        p.AddPointParameter("Target", "T", "Actual view/custom target; use as orbit center.", GH_ParamAccess.item);
        p.AddTextParameter("Info", "I", "Projection and vertical-framing convention.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        bool view=true, perspective=true,freeze=false; Point3d eye=default,target=default; Vector3d up=default; double fov=45,height=4,near=.1;da.GetData(9,ref freeze);if(!freeze)frozen=null;
        if(!da.GetData(0,ref view)||!da.GetData(1,ref eye)||!da.GetData(2,ref target)||!da.GetData(3,ref up)||!da.GetData(4,ref fov)||!da.GetData(5,ref perspective)||!da.GetData(6,ref height)||!da.GetData(7,ref near)) return;
        try {
            RayCamera camera;
            if(freeze&&frozen is not null){camera=frozen;target=frozenTarget;}
            else if(view) { var vp=RhinoDoc.ActiveDoc?.Views.ActiveView?.ActiveViewport ?? throw new ArgumentException("No active view. Set V=False for an explicit custom camera."); camera=ViewportCamera.Read(vp,16,9);target=vp.CameraTarget; }
            else {double aspect=16d/9;if(Params.Input.Count>10)da.GetData(10,ref aspect);camera=CaptureCameras.Create(new(eye.X,eye.Y,eye.Z),new(target.X,target.Y,target.Z),new(up.X,up.Y,up.Z),aspect,fov,perspective,height,near);}
            if(freeze){frozen=camera;frozenTarget=target;}
            da.SetData(0,new CaptureCameraGoo(camera));da.SetData(1,new Point3d(camera.Eye.X,camera.Eye.Y,camera.Eye.Z));da.SetData(2,target);
            da.SetData(3,$"{(view?"Active viewport":"Custom camera")}; {(camera.Perspective?"perspective":"orthographic")}; vertical framing preserved; no view mutation"+(freeze?"; base frozen during Sync":""));
        } catch(Exception e) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message); }
    }
    public override void AddedToDocument(GH_Document d){frozen=null;base.AddedToDocument(d);}
}

public sealed class CaptureOrbitCameras : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public CaptureOrbitCameras() : base("Capture Orbit Cameras","Orbit Cameras","Rotate a source camera eye and full orientation around an arbitrary world axis through Center. Produces cameras only; no rendering or Rhino view mutation.","Mandelhopper","04 Scene & Settings") { Hidden=true; }
    public override Guid ComponentGuid=>new("32437d54-bd02-4105-b8da-756ac064c464");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddParameter(new CaptureCameraParameter(),"Camera","C","Base Capture Camera.",GH_ParamAccess.item);p[0].Optional=true;
        p.AddPointParameter("Center","O","World orbit center. Connect Capture Camera Target for a turntable around the look-at point.",GH_ParamAccess.item,Point3d.Origin);
        p.AddVectorParameter("Axis","A","World orbit axis, not necessarily Z.",GH_ParamAccess.item,Vector3d.ZAxis);
        p.AddIntegerParameter("Count","N","1..512 cameras; does not itself render.",GH_ParamAccess.item,8);
        p.AddNumberParameter("Start Degrees","S","Initial rotation relative to source camera.",GH_ParamAccess.item,0);
        p.AddNumberParameter("Sweep Degrees","D","Signed total sweep; negative reverses direction.",GH_ParamAccess.item,360);
        p.AddBooleanParameter("Include End","End","False excludes final angle to avoid duplicate 0/360 frame; True includes both ends.",GH_ParamAccess.item,false);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) {
        p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Ordered camera list for Batch Capture.",GH_ParamAccess.list);
        p.AddPointParameter("Eyes","E","Camera-eye locations for path inspection.",GH_ParamAccess.list);
        p.AddTextParameter("Info","I","Frame count and endpoint convention.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da) {
        var c=new CaptureCameraGoo();Point3d center=default;Vector3d axis=default;int n=8;double start=0,sweep=360;bool end=false;
        if(!da.GetData(0,ref c)||!c.IsValid)return;if(!da.GetData(1,ref center)||!da.GetData(2,ref axis)||!da.GetData(3,ref n)||!da.GetData(4,ref start)||!da.GetData(5,ref sweep)||!da.GetData(6,ref end))return;
        try {var cameras=CaptureCameras.Orbit(c.Value,new(center.X,center.Y,center.Z),new(axis.X,axis.Y,axis.Z),n,start,sweep,end);da.SetDataList(0,cameras.Select(x=>new CaptureCameraGoo(x)));da.SetDataList(1,cameras.Select(x=>new Point3d(x.Eye.X,x.Eye.Y,x.Eye.Z)));da.SetData(2,$"{n} cameras; sweep {sweep:G} degrees; {(end?"includes endpoint":"excludes endpoint")}; no rendering");}
        catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}
    }
}

public sealed class BatchCapture : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    BatchCaptureResult? last;volatile BatchCaptureProgress? progress;bool removed;
    public BatchCapture():base("Batch Capture","Batch Capture","Sequential OpenCL camera batch to numbered PNGs plus checksummed camera manifest. Button to Run; completed frames survive cancel/failure. Never auto-runs. Blank Resume Folder creates a new job; an explicit v2 folder verifies and resumes only missing frames. Camera-only animation."){}
    public override Guid ComponentGuid=>new("37c5d9f4-718b-40ca-bd9c-ed6bdf746833");
    public override GH_Exposure Exposure=>GH_Exposure.quarternary;
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddParameter(new FieldParameter(),"Field","F","Same Field source as Capture.",GH_ParamAccess.item);p[0].Optional=true;
        p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Ordered camera list; a single camera is also valid. 1..512 frames.",GH_ParamAccess.list);p[1].Optional=true;
        p.AddParameter(new CapturePresetParameter(),"Preset","S","Render settings from Batch Capture Preset.",GH_ParamAccess.item);p[2].Optional=true;
        p.AddIntegerParameter("Width","W","Per-frame width; total pixels <=16777216.",GH_ParamAccess.item,1920);
        p.AddIntegerParameter("Height","H","Per-frame height; vertical framing preserved.",GH_ParamAccess.item,1080);
        p.AddIntegerParameter("GPU","G","0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.",GH_ParamAccess.item,0);
        p.AddTextParameter("Folder","P","Parent folder (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves).",GH_ParamAccess.item,"");
        p.AddTextParameter("Name","N","Plain batch name; collision creates a new numbered .capture-batch folder.",GH_ParamAccess.item,"Orbit");
        p.AddBooleanParameter("Run","R","Button starts the next snapshot; opening with True never starts a job.",GH_ParamAccess.item,false);
        p.AddBooleanParameter("Cancel","X","Button cancels between strips/frames. Committed PNGs remain; no partial PNG is published.",GH_ParamAccess.item,false);
        p.AddNumberParameter("Fallback Distance","D","Used only when march Distance is zero. 0 freezes active viewport distance; positive fixes world ray distance.",GH_ParamAccess.item,0);
        p.AddTextParameter("Resume Folder","RF","Blank: new numbered job. Existing absolute .capture-batch folder: verify settings/assets/cameras/PNG hashes and resume missing frames when Run is pressed. Version 1 jobs cannot be resumed.",GH_ParamAccess.item,"");
        p.AddParameter(RayMarchPreview.EngineInput(),"Engine","EN",RayMarchPreview.EngineInput().Description,GH_ParamAccess.item);
    }
    public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==12){Params.RegisterInputParam(RayMarchPreview.EngineInput());Params.OnParametersChanged();}return ok;}
    OfficialParameterTable? officialTable;double officialOpacity=1;string officialNote="";
    protected override void RegisterOutputParams(GH_OutputParamManager p) {
        p.AddTextParameter("Folder","P","Current/last job folder; manifest records state and completed frames.",GH_ParamAccess.item);
        p.AddTextParameter("Files","F","Committed PNGs in frame order; empty until current job completes/stops.",GH_ParamAccess.list);
        p.AddTextParameter("Status","I","Frame progress, completion/cancel/failure and error.",GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da) {
        if(da.Iteration>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"One Field/preset/job per Batch Capture; provide cameras as one list.");return;}
        var field=new FieldGoo();var cameras=new List<CaptureCameraGoo>();var preset=new CapturePresetGoo();int w=1920,h=1080,gpu=0;string folder="",name="Orbit",resume="";bool run=false,stop=false;double distance=0;
        if(!da.GetData(3,ref w)||!da.GetData(4,ref h)||!da.GetData(5,ref gpu)||!PathInput.Get(this, da, 6, ref folder)||!da.GetData(7,ref name)||!da.GetData(8,ref run)||!da.GetData(9,ref stop)||!da.GetData(10,ref distance)||!PathInput.Get(this, da, 11, ref resume))return;
        bool ready=da.GetData(0,ref field)&&field.IsValid&&da.GetDataList(1,cameras)&&cameras.Count>0&&cameras.All(c=>c.IsValid);da.GetData(2,ref preset);
        if(!ready)WaitForInput(run,stop,"Waiting for Field and cameras; connect them, then press Run.");
        else {
            InputReady("Run");var capturedField=field.Value;var capturedCameras=cameras.Select(c=>c.Value).ToArray();
            Setup? job=null;Exception? setupError=null;
            if(WillStart(run,stop)) {
                progress=null;last=null;
                try {
                    capturedField=capturedField.Snapshot();
                    var snapshot=JsonSerializer.Deserialize<CapturePreset>(JsonSerializer.Serialize(preset.Value))!;
                    var doc=RhinoDoc.ActiveDoc;var vp=doc?.Views.ActiveView?.ActiveViewport;
                    if(!double.IsFinite(distance)||distance<0)throw new ArgumentException("Fallback Distance must be finite and nonnegative.");
                    double fallback=distance>0?distance:vp is not null?ViewportCamera.ReadMaximumDistance(vp):throw new ArgumentException("No active view; set a positive Fallback Distance.");
                    ViewportDisplayProfile? display=snapshot.MatchDisplayMode?ViewportDisplayProfile.Read(vp??throw new ArgumentException("No active view; set Preset DM=False."),doc!,true):null;
                    // Engine=Auto：與 Preview 相同的前處理與合成；可表達時整批用原版 2.34 kernel
                    int engine=0;if(Params.Input.Count>12){EnumValueListBinder.Populate(Params.Input[12],new[]{("Mandelhopper",0),("Auto",1)});da.GetData(12,ref engine);}
                    officialTable=null;officialOpacity=1;officialNote="";
                    if(engine==1){officialOpacity=OfficialKernelPreset.BackgroundOpacity(snapshot);var prepared=OfficialKernelPreset.Prepare(capturedField,snapshot,fallback,out var notes);officialTable=OfficialKernelRenderer.ComposeParameters(capturedField,prepared,out string? why);officialNote=officialTable is null?Mandelhopper.Core.Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）"):"⟦Official 2.34 kernel (Engine=Auto)‖原版 2.34 kernel（Engine=Auto）⟧"+(notes.Count>0?"\n" + Mandelhopper.Core.Bilingual.T("Not applied", "不使用") + ":\n- " + string.Join("\n- ", notes):"");}
                    job=new(snapshot,fallback,doc?.ModelUnitSystem.ToString()??"Model units",display,JsonSerializer.Serialize(snapshot)+"; display: "+JsonSerializer.Serialize(display)+"; fadeArgb: "+(display?.FadeColor.ToArgb().ToString()??"off"));
                } catch(Exception e) { setupError=e; }
            }
            // Capture UI-only display/units/distance on the GH thread only when starting work.
            Trigger(run,stop,token=>{
                if(setupError is not null)throw setupError;
                var setup=job ?? throw new ArgumentException("Batch setup was not captured.");
                var officialJob=officialTable;double opacity=officialOpacity;
                return BatchCaptureRenderer.RunResumable(capturedField,capturedCameras,setup.Preset,w,h,gpu,setup.Distance,folder,name,setup.Units,setup.Description+(officialJob is null?"":"; official kernel"),resume,setup.Display is null?null:setup.Display.Apply,token,p=>{
                    progress=p;if(!removed)RhinoApp.InvokeOnUiThread((Action)(()=>{if(!removed)OnPingDocument()?.ScheduleSolution(1,d=>ExpireSolution(false));}));
                },officialJob,opacity);
            },result=>{last=(BatchCaptureResult)result;progress=new(last.Folder,last.State,last.Frames.Length,last.Requested);if(last.Error.Length>0)throw new ArgumentException(last.Error);});
        }
        var p=progress;da.SetData(0,p?.Folder??last?.Folder??"");
        if(last is not null&&p?.Folder==last.Folder)da.SetDataList(1,last.Frames.Select(x=>Path.Combine(last.Folder,x.File)));
        da.SetData(2,(officialNote.Length>0?officialNote+"；":"")+(p is null?JobStatus:$"{p.State}: {p.Completed}/{p.Requested} frames"+(last?.Folder==p.Folder&&last.Error.Length>0?"; "+last.Error:"")));
    }
    sealed record Setup(CapturePreset Preset,double Distance,string Units,ViewportDisplayProfile? Display,string Description);
    public override void AddedToDocument(GH_Document d){removed=false;base.AddedToDocument(d);}
    public override void RemovedFromDocument(GH_Document d){removed=true;base.RemovedFromDocument(d);}
}
