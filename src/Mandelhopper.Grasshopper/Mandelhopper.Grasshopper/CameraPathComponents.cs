// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Grasshopper.Rhinoceros.Display;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;

public static class CameraViewInterop
{
    static Vector4d V(Vector3d v)=>new(v.X,v.Y,v.Z);
    public static RayCamera Read(ViewportInfo info)
    {
        if(info.IsTwoPointPerspectiveProjection)throw new ArgumentException("Two-point perspective is not supported by the RayCamera renderer. Use ordinary perspective or parallel projection.");
        if(!info.GetFrustum(out double left,out double right,out double bottom,out double top,out double near,out _))throw new ArgumentException("View has no valid frustum.");
        var eye=info.CameraLocation;
        var camera=new RayCamera(new(eye.X,eye.Y,eye.Z),V(-info.CameraZ),V(info.CameraY),V(info.CameraX),near,left,right,bottom,top,info.IsPerspectiveProjection);
        camera.Validate();return ViewportCamera.NormalizePerspective(camera);
    }
    public static RayCamera FromObject(object value)
    {
        for(int i=0;i<5;i++) {
            switch(value) {
                case CaptureCameraGoo camera when camera.IsValid:return camera.Value;
                case RayCamera camera:camera.Validate();return camera;
                case ModelViewport viewport:value=viewport.View;continue;
                case ModelView view:
                    using(var info=new ViewportInfo(view.ToViewportInfo()))return Read(info);
                case ViewInfo view:return Read(view.Viewport);
                case ViewportInfo info:return Read(info);
                case RhinoViewport viewport:using(var info=new ViewportInfo(viewport))return Read(info);
                case GH_ObjectWrapper wrapper:value=wrapper.Value;continue;
                case IGH_Goo goo:
                    var raw=goo.ScriptVariable();if(raw is null||ReferenceEquals(raw,value))break;value=raw;continue;
            }
            break;
        }
        throw new ArgumentException("Connect native Model View / Model Viewport data, ViewportInfo, ViewInfo or a Capture Camera; point/plane data alone is not a view.");
    }
    public static ViewportInfo Create(RayCamera camera,double targetDistance=10)
    {
        camera.Validate();var info=new ViewportInfo();
        info.IsPerspectiveProjection=camera.Perspective;
        info.SetCameraLocation(new(camera.Eye.X,camera.Eye.Y,camera.Eye.Z));
        info.SetCameraDirection(new(camera.Forward.X,camera.Forward.Y,camera.Forward.Z));
        info.SetCameraUp(new(camera.Up.X,camera.Up.Y,camera.Up.Z));
        if(!info.SetFrustum(camera.Left,camera.RightExtent,camera.Bottom,camera.Top,camera.Near,Math.Max(100000,camera.Near*100000))) { info.Dispose();throw new ArgumentException("Failed to construct Rhino camera projection."); }
        info.TargetPoint=new Point3d(camera.Eye.X+camera.Forward.X*targetDistance,camera.Eye.Y+camera.Forward.Y*targetDistance,camera.Eye.Z+camera.Forward.Z*targetDistance);
        return info;
    }
}

public sealed class CaptureViewBridge:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public CaptureViewBridge():base("Capture View Bridge","View to Camera","Use native Rhino 8 GH Model View / Model Viewport data directly as ordered Capture cameras. No view changes or GPU work.","Mandelhopper","04 Scene & Settings"){}
    public override Guid ComponentGuid=>new("eff1b3a3-2df9-4d13-8b5e-05ea92b09f4e");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("Views","V","Native Model View or Model Viewport list; ordinary perspective/parallel only.",GH_ParamAccess.list);p[0].Optional=true;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Ordered camera list for Source / Batch / Sync.",GH_ParamAccess.list);p.AddTextParameter("Info","I","Conversion status.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var values=new List<IGH_Goo>();if(!da.GetDataList(0,values)||values.Count==0){da.SetData(1,"Waiting for native View data");return;}try{if(values.Count>512)throw new ArgumentException("At most 512 views per list.");var cameras=values.Select(v=>new CaptureCameraGoo(CameraViewInterop.FromObject(v))).ToArray();da.SetDataList(0,cameras);da.SetData(1,$"{cameras.Length} cameras from native View data; no view mutation");}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}

public sealed class CapturePointCameras:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public CapturePointCameras():base("Capture Point Cameras","Point Cameras","One ordered GH point per frame. Preserve point spacing and duplicates for speed/holds at constant FPS. Optional single/per-frame targets; base camera supplies lens/projection. Reference Up controls upright direction (world Z by default); transported roll remains optional.","Mandelhopper","04 Scene & Settings"){Hidden=true;}
    public override Guid ComponentGuid=>new("2c9adbc3-0f59-410a-9f74-41aa9d29607b");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddPointParameter("Positions","P","Ordered 1..512 world points, one per output frame. Repeated points are retained; no automatic interpolation/resampling.",GH_ParamAccess.list);p[0].Optional=true;p.AddPointParameter("Targets","T","Only used by Targets aim: one fixed target or one per camera. Never silently repeats/truncates a mismatched list.",GH_ParamAccess.list);p[1].Optional=true;p.AddParameter(new CaptureCameraParameter(),"Base Camera","B","Optional Capture Camera / View Bridge camera: lens, projection and initial up. Default 45-degree perspective with world Z up.",GH_ParamAccess.item);p[2].Optional=true;p.AddIntegerParameter("Aim","A","0 preserve base direction;1 along path;2 targets. Up Mode controls roll; repeated positions hold direction.",GH_ParamAccess.item,1);p.AddIntegerParameter("Up Mode","UM","0 Reference Up (Z default): project Up onto the screen, independent of inherited base roll.1 Transport: previous rotating-up behavior (Up input unused). A view parallel to Up uses a deterministic/previous-right fallback.",GH_ParamAccess.item,0);p.AddVectorParameter("Reference Up","Up","World-space upright reference; default Z=(0,0,1). X/Y/arbitrary vectors supported; finite and nonzero. Used by Up Mode0; camera screen-up is its projection perpendicular to viewing direction.",GH_ParamAccess.item,Vector3d.ZAxis);}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Ordered exact frame cameras for Source / Batch / Sync.",GH_ParamAccess.list);p.AddTextParameter("Info","I","Frame count and speed/aim convention.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){if(da.Iteration>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"One path list per component; flatten a single trajectory or use separate components.");return;}EnumValueListBinder.Populate(Params.Input[3],new(string,int)[]{("Keep base direction",0),("Along path",1),("Look at targets",2)});var positions=new List<Point3d>();var targets=new List<Point3d>();var basis=new CaptureCameraGoo();int aim=1,upMode=0;Vector3d up=Vector3d.ZAxis;EnumValueListBinder.Populate(Params.Input[4],new(string,int)[]{("Reference Up (Z default)",0),("Transport (legacy roll)",1)});if(!da.GetDataList(0,positions)||positions.Count==0){da.SetData(1,"Waiting for camera position points");return;}da.GetDataList(1,targets);bool hasBase=da.GetData(2,ref basis);if(!da.GetData(3,ref aim)||!da.GetData(4,ref upMode)||!da.GetData(5,ref up))return;try{var b=hasBase&&basis.IsValid?basis.Value:CaptureCameras.Create(new(6,-6,4),new(),new(0,0,1));var cameras=CaptureCameraPaths.FromPoints(b,positions.Select(p=>new Vector4d(p.X,p.Y,p.Z)).ToArray(),targets.Select(p=>new Vector4d(p.X,p.Y,p.Z)).ToArray(),(CameraPathAim)aim,(CameraPathUp)upMode,new Vector4d(up.X,up.Y,up.Z));da.SetDataList(0,cameras.Select(c=>new CaptureCameraGoo(c)));da.SetData(1,$"{cameras.Length} frames; {(CameraPathAim)aim}; Up {(CameraPathUp)upMode}; exact point order/spacing/duplicates; fixed FPS determines timing");}catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}}
}

public sealed class CaptureCameraSource:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public CaptureCameraSource():base("Capture Camera Source","Camera Source","Choose an existing camera sequence, point path or native View list for both Batch and viewport Sync. No rendering or view changes.","Mandelhopper","04 Scene & Settings"){}
    public override Guid ComponentGuid=>new("372ef039-cfbc-4174-ab9b-578a4e71bb09");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddIntegerParameter("Source","S","0 Existing/Orbit;1 Point Path;2 Native Views.",GH_ParamAccess.item,0);foreach(string name in new[]{"Existing","Point Path","Native Views"}){p.AddParameter(new CaptureCameraParameter(),name,name,"Optional ordered camera list.",GH_ParamAccess.list);p[p.ParamCount-1].Optional=true;}}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Selected list; connect to both Batch Capture C and Viewport Sync C.",GH_ParamAccess.list);p.AddTextParameter("Info","I","Selection and frame count.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){EnumValueListBinder.Populate(Params.Input[0],new(string,int)[]{("Existing / Orbit",0),("Point Path",1),("Native Views",2)});int source=0;if(!da.GetData(0,ref source))return;if(source is <0 or >2){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Source must be 0,1 or2.");return;}var cameras=new List<CaptureCameraGoo>();if(da.GetDataList(source+1,cameras)&&cameras.Count>0){if(cameras.Count>512||cameras.Any(c=>!c.IsValid)){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Invalid camera list; use 1..512 valid cameras.");return;}da.SetDataList(0,cameras);da.SetData(1,$"Source {source}; {cameras.Count} frames");}else da.SetData(1,$"Source {source}: waiting for cameras");}
}

public sealed class CaptureViewportSync:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    bool armed,active,restoreArmed;uint serial;Guid viewportId;ViewportInfo? original;
    /// <summary>沒接 Target 時剛套上的相機：等 Preview 發布這個視角的中心深度後，把 Rhino 目標點移到該處（只套一次；使用者轉動後不再改）。</summary>
    RayCamera? pendingPivot;
    public CaptureViewportSync():base("Capture Viewport Sync","Viewport Sync","Opt-in preview of exact camera frames in a locked Rhino model viewport. E=False on opening, then True to enable. Restore button returns the pre-sync view. No GPU capture jobs or saved Named View edits.","Mandelhopper","04 Scene & Settings"){}
    public override Guid ComponentGuid=>new("66c9c1e1-970e-4e0b-b16c-a986d215e3ca");
    public override GH_Exposure Exposure=>GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new CaptureCameraParameter(),"Cameras","C","Selected ordered camera list, same as Batch C.",GH_ParamAccess.list);p[0].Optional=true;p.AddNumberParameter("Progress","T","0..1 selects nearest exact frame; no interpolated cameras. Slider animation can drive this input.",GH_ParamAccess.item,0);p.AddBooleanParameter("Enabled","E","Persistent opt-in toggle. False arms; True locks the selected model viewport until disabled. Initial True on reopening does not change views.",GH_ParamAccess.item,false);p.AddBooleanParameter("Restore","R","Button restores the view saved on the last enable; pauses Sync until E is toggled off/on. Snapshot is session-only.",GH_ParamAccess.item,false);p.AddTextParameter("Viewport","V","Blank locks active MODEL view on enable. Otherwise exact viewport name (must be unique); changing this while enabled requires E off/on.",GH_ParamAccess.item,"");p.AddParameter(TargetInput());}
    /// <summary>Rhino 視窗旋轉的中心：原檔相機的 target（Capture Camera 的 T 輸出）。未接時等 Preview 畫出這個視角，用畫面中心看到的表面（ViewportPivot）。</summary>
    static global::Grasshopper.Kernel.Parameters.Param_Point TargetInput()=>new(){Name="Target",NickName="TG",Description="Optional look-at target per camera (one, or one per camera), e.g. Capture Camera T. Sets the Rhino view target so orbiting rotates around it. Unconnected: once the Preview renders this view, the surface seen at the view centre becomes the orbit centre.",Access=GH_ParamAccess.list,Optional=true};
    public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&!Params.Input.Any(p=>p.Name=="Target")){Params.RegisterInputParam(TargetInput());Params.OnParametersChanged();}return ok;}
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new CaptureCameraParameter(),"Camera","C","Current selected frame even when Sync is off.",GH_ParamAccess.item);p.AddIntegerParameter("Index","i","Zero-based selected exact frame.",GH_ParamAccess.item);p.AddTextParameter("Status","I","Locked view, frame and restore state.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){if(da.Iteration>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"One camera sequence per viewport controller.");return;}var cameras=new List<CaptureCameraGoo>();double t=0;bool enabled=false,restore=false;string name="";if(!da.GetData(1,ref t)||!da.GetData(2,ref enabled)||!da.GetData(3,ref restore)||!da.GetData(4,ref name))return;bool restoreNow=restore&&restoreArmed;restoreArmed=!restore;if(!enabled){armed=true;active=false;pendingPivot=null;}
        try {
            if(restoreNow){var view=LockedView()??throw new ArgumentException("No restorable viewport in this session.");if(original is null||!view.ActiveViewport.SetViewProjection(original,false))throw new ArgumentException("Could not restore original view.");if(original.TargetPoint.IsValid)view.ActiveViewport.SetCameraTarget(original.TargetPoint,false);view.Redraw();active=false;armed=false;pendingPivot=null;da.SetData(2,"Original viewport restored; toggle E off/on to resume Sync");return;}
            if(!da.GetDataList(0,cameras)||cameras.Count==0){da.SetData(2,"Waiting for camera list; Sync does not start rendering");return;}
            int i=CaptureCameraPaths.FrameIndex(t,cameras.Count);var camera=cameras[i];if(!camera.IsValid)throw new ArgumentException("Selected camera is invalid.");da.SetData(0,camera);da.SetData(1,i);
            if(!enabled){da.SetData(2,$"Sync off; selected frame {i}/{cameras.Count-1}");return;}
            if(!active){if(!armed){da.SetData(2,"Sync waiting: toggle E False then True to enable");return;}var doc=RhinoDoc.ActiveDoc??throw new ArgumentException("No active Rhino document.");RhinoView? view;
                if(string.IsNullOrWhiteSpace(name))view=doc.Views.ActiveView;
                else{var found=doc.Views.GetViewList(ViewTypeFilter.Model).Where(v=>v.ActiveViewport.Name==name).ToArray();if(found.Length!=1)throw new ArgumentException("Viewport name must match exactly one model view.");view=found[0];}
                if(view is null||view is RhinoPageView)throw new ArgumentException("Select a model viewport, not a page layout.");original?.Dispose();original=new(view.ActiveViewport);serial=doc.RuntimeSerialNumber;viewportId=view.ActiveViewport.Id;active=true;armed=false;
            }
            var locked=LockedView()??throw new ArgumentException("Locked viewport no longer exists; disable and enable Sync to choose another.");
            var frame=camera.Value;var bounds=locked.ActiveViewport.Bounds;double aspect=(double)Math.Max(1,bounds.Width)/Math.Max(1,bounds.Height),center=(frame.Left+frame.RightExtent)/2,half=(frame.Top-frame.Bottom)*aspect/2;var fitted=frame with{Left=center-half,RightExtent=center+half};
            double distance=original is not null?(original.TargetPoint-original.CameraLocation).Length:10;if(!double.IsFinite(distance)||distance<=0)distance=10;
            // 有接 Target：目標點投影到視線上的距離，Rhino 旋轉才會繞原檔的 target
            var targets=new List<Point3d>();int ti=Params.Input.FindIndex(p=>p.Name=="Target");if(ti>=0)da.GetDataList(ti,targets);
            if(targets.Count>0){if(targets.Count!=1&&targets.Count!=cameras.Count)throw new ArgumentException("Target needs one point or one per camera.");var tp=targets[targets.Count==1?0:i];double along=(tp.X-frame.Eye.X)*frame.Forward.X+(tp.Y-frame.Eye.Y)*frame.Forward.Y+(tp.Z-frame.Eye.Z)*frame.Forward.Z;if(double.IsFinite(along)&&along>0)distance=along;}
            using var info=CameraViewInterop.Create(fitted,distance);if(!locked.ActiveViewport.SetViewProjection(info,true))throw new ArgumentException("Rhino rejected camera projection.");pendingPivot=targets.Count>0?null:frame;locked.Redraw();da.SetData(2,$"Sync {locked.ActiveViewport.Name}: frame {i}/{cameras.Count-1}; "+(targets.Count>0?"orbit centre = Target":"orbit centre = surface at view centre after the Preview renders")+"; no batch render");
        } catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);da.SetData(2,e.Message);}
    }
    RhinoView? LockedView(){var doc=RhinoDoc.FromRuntimeSerialNumber(serial);return doc?.Views.GetViewList(ViewTypeFilter.Model).FirstOrDefault(v=>v.ActiveViewport.Id==viewportId);}
    public override void AddedToDocument(GH_Document d){armed=false;active=false;restoreArmed=false;pendingPivot=null;ViewportPivot.Published-=OnPivot;ViewportPivot.Published+=OnPivot;base.AddedToDocument(d);}
    public override void RemovedFromDocument(GH_Document d){ViewportPivot.Published-=OnPivot;original?.Dispose();original=null;active=false;pendingPivot=null;base.RemovedFromDocument(d);}
    /// <summary>Preview 發布的中心深度（UI 執行緒）：Rhino 視窗仍是 Sync 套上的姿勢、且這格就是這個視角時，把目標點移到眼睛沿視線該距離處。
    /// 目標點在視線上，所以畫面不變，只改變旋轉中心。</summary>
    void OnPivot(RayCamera rendered,double along)
    {
        if(pendingPivot is not{} synced||!active||!double.IsFinite(along)||along<=0)return;
        var view=LockedView();if(view is null){pendingPivot=null;return;}
        var vp=view.ActiveViewport;var eye=vp.CameraLocation;var dir=vp.CameraDirection;if(!dir.Unitize())return;
        double tol=Math.Max(along,1e-300)*1e-6;
        bool Same(Vector4d e,Vector4d f)=>Math.Abs(e.X-eye.X)<=tol&&Math.Abs(e.Y-eye.Y)<=tol&&Math.Abs(e.Z-eye.Z)<=tol&&f.X*dir.X+f.Y*dir.Y+f.Z*dir.Z>=1-1e-9;
        if(!Same(synced.Eye,synced.Forward)){pendingPivot=null;return;}// 使用者已轉動視角：不再改
        if(!Same(rendered.Eye,rendered.Forward))return;// 不是這個視角的畫格，等下一格
        // SetViewProjection 會忽略 ViewportInfo.TargetPoint（tests/RhinoTargetProbe），改用 SetCameraLocations；目標點在視線上，畫面不變（beta.28）
        vp.SetCameraLocations(eye+dir*along,eye);pendingPivot=null;view.Redraw();
    }
}
