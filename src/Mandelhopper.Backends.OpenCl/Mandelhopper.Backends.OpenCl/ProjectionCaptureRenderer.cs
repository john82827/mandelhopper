// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Threading;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;

public static class ProjectionCaptureRenderer
{
    public static CapturePreset Prepare(CapturePreset preset,RayCamera basis) {
        basis.Validate();var camera=preset.CameraEffects??new();var effects=preset.Effects??new();
        if(camera.MonteCarlo is{Enabled:true})throw new ArgumentException("Dedicated Projection Capture primary Monte Carlo needs its own accumulation validation; disable it in the connected Preset.");
        if(camera.Lens is not null)throw new ArgumentException("Dedicated Projection Capture renders six perspective faces; clear Native Lens to avoid double projection. Direct native-lens Presets connect to regular Capture/Preview.");
        if(camera.LegacyVerticalFlip)throw new ArgumentException("Legacy vertical flip supports perspective Capture/Preview/Large Image; dedicated panoramic Projection orientation is not validated.");
        if(camera.EffectiveDepthOfField.Enabled||camera.EffectiveStereo.Enabled||
            preset.AmbientOcclusion is {Enabled:true,Mode:AmbientOcclusionMode.ScreenSpace}||effects.EffectiveGlow.Enabled||effects.EffectiveHdrBlur.Enabled||effects.EffectiveChromaticAberration.Enabled)
            throw new ArgumentException("Projection requires DOF/Stereo/SSAO/Glow/HDR Blur/Chromatic Aberration off. Disable those effects in the connected Capture Preset; image adjustments and AA remain supported.");
        if(preset.AuxiliaryLights?.Lights.Any(x=>x.Enabled&&x.RelativeToCamera)==true)
            throw new ArgumentException("Projection auxiliary lights must use world coordinates (Relative To Camera=False).");
        var light=preset.Lighting??new LightingControls();
        if(light.RelativeToCamera) {
            var direction=light.ResolveDirection(basis);double unit=Math.PI*5/904;
            light=light with {RelativeToCamera=false,RotationDegrees=new(Math.Atan2(direction.X,-direction.Y)/unit,Math.Asin(Math.Clamp(direction.Z,-1,1))/unit,0)};
        }
        return preset with {Lighting=light};
    }
    public static ProjectionCaptureResult Run(FieldGraph field,RayCamera basis,CapturePreset preset,CaptureProjection mode,
        int width,int face,double fov,int gpu,double distance,string parent,string name,string units,
        CancellationToken token=default,Action<int>? progress=null)
        =>RunWithDisplay(field,basis,preset,mode,width,face,fov,gpu,distance,parent,name,units,null,"off",token,progress);

    public static ProjectionCaptureResult RunWithDisplay(FieldGraph field,RayCamera basis,CapturePreset preset,CaptureProjection mode,
        int width,int face,double fov,int gpu,double distance,string parent,string name,string units,
        Func<RenderFrame,RenderFrame>? display,string displayIdentity,CancellationToken token=default,Action<int>? progress=null,bool official=false,Action<string>? officialStatus=null) {
        if(preset.MatchDisplayMode&&display is null)throw new ArgumentException("DM=True requires a captured display profile; Projection Capture supplies the current Rhino profile automatically.");
        field.Validate();
        if(official){
            // Engine=Auto：原版本身的全景相機（perspective_type equirectangular／fish_eye）一次算完整張；Monte Carlo、景深、SSAO、Glow 等照原版運作，沒有面接縫
            var prepared=OfficialKernelPreset.Prepare(field,preset,distance,out var notes);
            var table=OfficialKernelRenderer.ComposeParameters(field,prepared,out string? why);
            if(table is not null){
                bool equi=mode==CaptureProjection.Equirectangular;int outW=width,outH=equi?Math.Max(2,width/2):width;
                table=table.SetOrAdd("main_parameters","perspective_type",equi?"equirectangular":"fish_eye").SetOrAdd("main_parameters","fov",(equi?360.0:fov).ToString(System.Globalization.CultureInfo.InvariantCulture));
                var square=basis with{Near=1,Left=-0.5,RightExtent=0.5,Bottom=-0.5,Top=0.5,Perspective=true};
                var mapped=OfficialKernelCamera.FromRayCamera(square,table,out why);
                if(mapped is not null){
                    officialStatus?.Invoke(Mandelhopper.Core.Bilingual.T("Official 2.34 kernel (Engine=Auto, official "+(equi?"equirectangular":"fisheye")+" camera)", "原版 2.34 kernel（Engine=Auto，原版"+(equi?"等距長方":"魚眼")+"相機）")+(notes.Count>0?"\n" + Mandelhopper.Core.Bilingual.T("Not applied", "不使用") + ":\n- " + string.Join("\n- ", notes):""));
                    var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested OpenCL GPU unavailable.");
                    using var renderer=new OfficialKernelRenderer(devices[gpu]);using var scene=OfficialKernelRenderer.Prepare(table,outW,outH,mapped.ForCapture());
                    var (frame,_)=renderer.Render(scene,new OfficialKernelRenderOptions{Work=(done,total,_)=>progress?.Invoke((int)Math.Min(6,6*done/Math.Max(1,total)))},token);
                    var px=frame.Pixels;double opacity=OfficialKernelPreset.BackgroundOpacity(preset);
                    for(int i=0;i<px.Length;i+=8){float a0=float.IsFinite(px[i+3])?Math.Clamp(px[i+3],0,1):1;px[i+3]=opacity>=1?1:(float)(a0+(1-a0)*opacity);px[i+5]=px[i+6]=px[i+7]=float.NaN;}
                    if(preset.MatchDisplayMode&&display is not null)frame=display(frame);
                    if(!System.IO.Path.IsPathFullyQualified(parent)||!System.IO.Directory.Exists(Mandelhopper.Core.OutputFolder.Prepare(parent)))throw new ArgumentException("Existing absolute output folder required.");
                    var output=CaptureOutput.Write(frame,basis,units,System.IO.Path.Combine(parent,name+".png"),false,token);
                    progress?.Invoke(6);
                    return new ProjectionCaptureResult(parent,output.PngPath,"");
                }
            }
            officialStatus?.Invoke(Mandelhopper.Core.Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）"));official=false;
        }
        preset=Prepare(preset,basis);var quality=FieldMarchProfile.Resolve(field,preset.March).Resolve(distance);
        bool kleinian=OpenClMandelbulb.CanUseKleinian4DProgram(field),transmission=MaterialControls.NeedsOptics(preset.Material);
        OpenClMandelbulb? engine=null;OfficialKernelRenderer? officialRenderer=null;
        // Engine=Auto：六個透視面都用原版 2.34 kernel（對稱視錐，原版三點透視相機可表達）；不能表達時整組用 Mandelhopper
        OfficialParameterTable? officialTable=null;
        if(official){var prepared=OfficialKernelPreset.Prepare(field,preset,distance,out var notes);officialTable=OfficialKernelRenderer.ComposeParameters(field,prepared,out string? why);
            officialStatus?.Invoke(officialTable is null?Mandelhopper.Core.Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）"):"⟦Official 2.34 kernel (Engine=Auto)‖原版 2.34 kernel（Engine=Auto）⟧"+(notes.Count>0?"\n" + Mandelhopper.Core.Bilingual.T("Not applied", "不使用") + ":\n- " + string.Join("\n- ", notes):""));}
        string fingerprint=BatchCaptureResume.Fingerprint(field,preset,distance,"Projection: "+units+"; display: "+(preset.MatchDisplayMode?displayIdentity:"off"));
        try {
            return ProjectionCapture.RunWithDisplay(basis,mode,width,face,fov,parent,name,"Frozen preset: "+System.Text.Json.JsonSerializer.Serialize(preset)+"; units: "+units+"; fingerprint: "+fingerprint+"; display: "+(preset.MatchDisplayMode?displayIdentity:"off"),
                (_,camera,size,cancel)=> {
                    if(BatchCaptureResume.Fingerprint(field,preset,distance,"Projection: "+units+"; display: "+(preset.MatchDisplayMode?displayIdentity:"off"))!=fingerprint)throw new ArgumentException("Projection assets changed during capture.");
                    cancel.ThrowIfCancellationRequested();
                    if(officialTable is not null){
                        if(officialRenderer is null){var devs=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devs);if(gpu<0||gpu>=devs.Count)throw new ArgumentException("Requested OpenCL GPU unavailable.");officialRenderer=new OfficialKernelRenderer(devs[gpu]);}
                        var mapped=OfficialKernelCamera.FromRayCamera(camera,officialTable,out string? cameraWhy)??throw new ArgumentException("⟦Official camera cannot express the projection surface‖原版相機無法表達投影面⟧: "+cameraWhy);
                        using var scene=OfficialKernelRenderer.Prepare(officialTable,size,size,mapped);
                        var (officialFrame,_)=officialRenderer.Render(scene,new OfficialKernelRenderOptions(),cancel);
                        return OfficialKernelRenderer.WithWorldFromDepth(officialFrame,camera,OfficialKernelPreset.BackgroundOpacity(preset));
                    }
                    if(engine is null){var devices=OpenClMandelbulb.EnumerateGpuDevices();gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if(gpu<0||gpu>=devices.Count)throw new ArgumentException("Requested OpenCL GPU unavailable.");engine=OpenClMandelbulb.CreateDeferred(devices[gpu],null,false,transmission?false:kleinian,transmission?OpenClMandelbulb.TransmissionLayout(field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(field),transmission?OpenClMandelbulb.TransmissionLayout(field):OpenClMandelbulb.GetAboxProgramLayout(field),transmission);}
                    var result=engine.RenderField(field,camera,size,size,quality,preset.Background,preset.Fog,preset.Material,preset.Lighting,preset.AmbientOcclusion,preset.Environment,preset.Texture,preset.AuxiliaryLights,preset.Effects,preset.CameraEffects,preset.Coloring,cancel,kleinian?64:8);
                    if(BatchCaptureResume.Fingerprint(field,preset,distance,"Projection: "+units+"; display: "+(preset.MatchDisplayMode?displayIdentity:"off"))!=fingerprint)throw new ArgumentException("Projection assets changed during capture.");return result;
                },preset.MatchDisplayMode?display:null,token,progress);
        }finally{engine?.Dispose();officialRenderer?.Dispose();}
    }
}
