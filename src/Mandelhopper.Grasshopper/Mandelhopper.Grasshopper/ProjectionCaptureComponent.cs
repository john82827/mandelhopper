// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.Json;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Mandelhopper.Backends.OpenCl;
using Rhino;
namespace Mandelhopper.Grasshopper;

public sealed class ProjectionCaptureComponent:RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    ProjectionCaptureResult? last;int faces;bool removed;
    public ProjectionCaptureComponent():base("Projection Capture","Projection Capture","360x180 equirectangular or equidistant fisheye PNG output from six guarded perspective faces. DM matches supported Rhino display effects after projection; SSAO/DOF/Stereo/screen effects remain unsupported. Explicit Capture/Cancel; never auto-runs."){}
    public override Guid ComponentGuid=>new("09112c0d-59d8-4a83-bc87-c70683882b1a");
    public override GH_Exposure Exposure=>GH_Exposure.quarternary;
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddParameter(new FieldParameter(),"Field","F","Field to render.",GH_ParamAccess.item);p[0].Optional=true;
        p.AddParameter(new CaptureCameraParameter(),"Camera","C","One camera: Eye is center; Forward and Up orient projection. Lens/FOV replaced by projection.",GH_ParamAccess.item);p[1].Optional=true;
        p.AddParameter(new CapturePresetParameter(),"Preset","S","DM applies supported viewport display effects once after projection; SSAO/DOF/Stereo/Glow/HDR Blur/CA off. Main camera light freezes in world; auxiliary lights must be world coordinates.",GH_ParamAccess.item);p[2].Optional=true;
        p.AddIntegerParameter("Projection","P","0 Equirectangular 360x180 (2:1); 1 Equidistant fisheye (square, transparent outside circle).",GH_ParamAccess.item,0);
        p.AddIntegerParameter("Width","W","Even output width 16..2048. Height is Width/2 for panorama, Width for fisheye.",GH_ParamAccess.item,2048);
        p.AddIntegerParameter("Face Resolution","FR","Canonical cube face 16..1024 plus 1-pixel guard on each side. Larger values retain more angular detail; six settled renders.",GH_ParamAccess.item,512);
        p.AddNumberParameter("Fisheye FOV","A","Full circular field of view in degrees (0,360]; ignored by panorama.",GH_ParamAccess.item,180);
        p.AddIntegerParameter("GPU","G","0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.",GH_ParamAccess.item,0);
        p.AddTextParameter("Folder","D","Output parent (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves); numbered .projection bundle, no overwrite.",GH_ParamAccess.item,"");
        p.AddTextParameter("Name","N","Plain output name.",GH_ParamAccess.item,"Panorama");
        p.AddBooleanParameter("Capture","R","Action button. Opening with True never starts rendering.",GH_ParamAccess.item,false);
        p.AddBooleanParameter("Cancel","X","Cancel action; no partial output published.",GH_ParamAccess.item,false);
        p.AddNumberParameter("Distance","MD","Positive ray distance fallback (used if March Distance=0).",GH_ParamAccess.item,100);
        p.AddParameter(RayMarchPreview.EngineInput(),"Engine","EN",RayMarchPreview.EngineInput().Description,GH_ParamAccess.item);
    }
    public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==13){Params.RegisterInputParam(RayMarchPreview.EngineInput());Params.OnParametersChanged();}return ok;}
    string officialNote="";
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddTextParameter("Image","I","Completed PNG path; retained after failed/cancelled recapture.",GH_ParamAccess.item);p.AddTextParameter("Manifest","M","Projection/camera/settings/checksum manifest.",GH_ParamAccess.item);p.AddTextParameter("Status","S","Job state; six-face progress.",GH_ParamAccess.item);}
    internal static ViewportDisplayProfile? CaptureDisplay(bool enabled) {
        if(!enabled)return null;
        var doc=RhinoDoc.ActiveDoc;var viewport=doc?.Views.ActiveView?.ActiveViewport;
        if(doc is null||viewport is null)throw new ArgumentException("DM=True requires an active Rhino model viewport. Set DM=False for an explicit camera without a viewport.");
        return ViewportDisplayProfile.Read(viewport,doc,true);
    }
    public override void AddedToDocument(GH_Document d){removed=false;base.AddedToDocument(d);}
    public override void RemovedFromDocument(GH_Document d){removed=true;base.RemovedFromDocument(d);}
    protected override void SolveInstance(IGH_DataAccess da) {
        if(da.Iteration>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"One Field, camera and projection job per component.");return;}
        EnumValueListBinder.Populate(Params.Input[3],new(string,int)[]{("360 Panorama",0),("Equidistant Fisheye",1)});
        int mode=0,width=2048,face=512,gpu=0;double fov=180,distance=100;string folder="",name="Panorama";bool run=false,stop=false;
        var field=new FieldGoo();var camera=new CaptureCameraGoo();var preset=new CapturePresetGoo();
        if(!da.GetData(3,ref mode)||!da.GetData(4,ref width)||!da.GetData(5,ref face)||!da.GetData(6,ref fov)||!da.GetData(7,ref gpu)||!PathInput.Get(this, da, 8, ref folder)||!da.GetData(9,ref name)||!da.GetData(10,ref run)||!da.GetData(11,ref stop)||!da.GetData(12,ref distance))return;
        if(!da.GetData(0,ref field)||!field.IsValid||!da.GetData(1,ref camera)||!camera.IsValid)WaitForInput(run,stop,"Waiting for Field and one camera; connect, then press Capture.");
        else {
            InputReady("Capture");da.GetData(2,ref preset);FieldGraph? frozen=null;CapturePreset? settings=null;Exception? failure=null;string units="";ViewportDisplayProfile? display=null;
            if(WillStart(run,stop))try{faces=0;ProjectionCapture.Validate((CaptureProjection)mode,width,face,fov);if(!double.IsFinite(distance)||distance<=0)throw new ArgumentException("Projection distance must be positive and finite.");frozen=field.Value.Snapshot();settings=JsonSerializer.Deserialize<CapturePreset>(JsonSerializer.Serialize(preset.Value))!;units=RhinoDoc.ActiveDoc?.ModelUnitSystem.ToString()??"Model units";display=CaptureDisplay(settings.MatchDisplayMode);}catch(Exception e){failure=e;}
            var basis=camera.Value;
            int engine=0;if(Params.Input.Count>13){EnumValueListBinder.Populate(Params.Input[13],new[]{("Mandelhopper",0),("Auto",1)});da.GetData(13,ref engine);}
            if(WillStart(run,stop))officialNote="";
            Trigger(run,stop,token=>{ReportWork(0,6,"Projection faces");if(failure is not null)throw failure;return ProjectionCaptureRenderer.RunWithDisplay(frozen!,basis,settings!,(CaptureProjection)mode,width,face,fov,gpu,distance,folder,name,units,display is null?null:display.Apply,JsonSerializer.Serialize(display)+"; fadeArgb: "+(display?.FadeColor.ToArgb().ToString()??"off"),token,n=>{System.Threading.Interlocked.Exchange(ref faces,n);ReportWork(n,6,"Projection faces");if(!removed)RhinoApp.InvokeOnUiThread((Action)(()=>{if(!removed)OnPingDocument()?.ScheduleSolution(1,d=>ExpireSolution(false));}));},engine==1,s=>officialNote=s);},v=>last=(ProjectionCaptureResult)v);
        }
        if(last is not null){da.SetData(0,last.Image);da.SetData(1,last.Manifest);}da.SetData(2,(officialNote.Length>0?officialNote+"；":"")+JobStatus+$"; cube faces {System.Threading.Volatile.Read(ref faces)}/6");
    }
}
