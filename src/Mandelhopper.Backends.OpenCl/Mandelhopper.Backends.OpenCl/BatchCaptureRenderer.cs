// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Threading;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;

/// <summary>Reuses one GPU context and the existing settled renderer for all cameras in a job.</summary>
public static class BatchCaptureRenderer
{
    public static BatchCaptureResult Run(FieldGraph field, IReadOnlyList<RayCamera> cameras, CapturePreset preset,
        int width, int height, int gpuIndex, double fallbackDistance, string parent, string name, string units,
        string settingsDescription, Func<RenderFrame, RenderFrame>? display = null, CancellationToken cancellation = default,
        Action<BatchCaptureProgress>? progress = null)
        => RunInternal(field,cameras,preset,width,height,gpuIndex,fallbackDistance,parent,name,units,settingsDescription,display,cancellation,progress,null);

    public static BatchCaptureResult RunResumable(FieldGraph field, IReadOnlyList<RayCamera> cameras, CapturePreset preset,
        int width,int height,int gpuIndex,double fallbackDistance,string parent,string name,string units,
        string settingsDescription,string resumeFolder,Func<RenderFrame,RenderFrame>? display=null,
        CancellationToken cancellation=default,Action<BatchCaptureProgress>? progress=null,OfficialParameterTable? official=null,double backgroundOpacity=1)
        => RunInternal(field,cameras,preset,width,height,gpuIndex,fallbackDistance,parent,name,units,settingsDescription,display,cancellation,progress,resumeFolder,official,backgroundOpacity);

    static BatchCaptureResult RunInternal(FieldGraph field,IReadOnlyList<RayCamera> cameras,CapturePreset preset,
        int width,int height,int gpuIndex,double fallbackDistance,string parent,string name,string units,
        string settingsDescription,Func<RenderFrame,RenderFrame>? display,CancellationToken cancellation,
        Action<BatchCaptureProgress>? progress,string? resumeFolder,OfficialParameterTable? official=null,double backgroundOpacity=1)
    {
        OfficialKernelRenderer? officialRenderer = null;
        field.Validate();
        var quality = FieldMarchProfile.Resolve(field, preset.March).Resolve(fallbackDistance);
        cancellation.ThrowIfCancellationRequested();
        // Validate cameras/output before allocating a GPU context. The context is lazy so pre-cancel/invalid jobs cost no GPU work.
        OpenClMandelbulb? engine = null;
        bool kleinian = OpenClMandelbulb.CanUseKleinian4DProgram(field);
        bool transmission = MaterialControls.NeedsOptics(preset.Material);
        try {
            string fingerprint=resumeFolder is null?"":BatchCaptureResume.Fingerprint(field,preset,fallbackDistance,settingsDescription+"; GPU index: "+gpuIndex);
            RenderFrame Render(int index, RayCamera camera, CancellationToken token) {
                    void VerifyAssets(){if(resumeFolder is not null&&BatchCaptureResume.Fingerprint(field,preset,fallbackDistance,settingsDescription+"; GPU index: "+gpuIndex)!=fingerprint)throw new ArgumentException("Batch assets/settings changed during the job; frame not committed.");}
                    VerifyAssets();
                    token.ThrowIfCancellationRequested();
                    if (official is not null)
                    {
                        // Engine=Auto：原版 2.34 kernel（與 Preset Capture 相同：原版相機、深度重建世界座標、背景透明合成）
                        if (officialRenderer is null)
                        {
                            var devices = OpenClMandelbulb.EnumerateGpuDevices(); gpuIndex = OpenClMandelbulb.ResolveDeviceIndex(gpuIndex, devices);
                            if (gpuIndex < 0 || gpuIndex >= devices.Count) throw new ArgumentException("Requested OpenCL GPU is unavailable.");
                            officialRenderer = new OfficialKernelRenderer(devices[gpuIndex]);
                        }
                        var mapped = OfficialKernelCamera.FromRayCamera(camera, official, out string? why) ?? throw new ArgumentException(Mandelhopper.Core.Bilingual.T("Official camera cannot express frame " + (index + 1), "原版相機無法表達第 " + (index + 1) + " 格") + ": " + why);
                        using var scene = OfficialKernelRenderer.Prepare(official, width, height, mapped.ForCapture());
                        var (officialFrame, _) = officialRenderer.Render(scene, new OfficialKernelRenderOptions(), token);
                        officialFrame = OfficialKernelRenderer.WithWorldFromDepth(officialFrame, camera, backgroundOpacity);
                        token.ThrowIfCancellationRequested(); VerifyAssets(); return display is null ? officialFrame : display(officialFrame);
                    }
                    if (engine is null) {
                        var devices = OpenClMandelbulb.EnumerateGpuDevices(); gpuIndex = OpenClMandelbulb.ResolveDeviceIndex(gpuIndex, devices);
                        if (gpuIndex < 0 || gpuIndex >= devices.Count) throw new ArgumentException("Requested OpenCL GPU is unavailable.");
                        engine = OpenClMandelbulb.CreateDeferred(devices[gpuIndex], null, false, transmission ? false : kleinian,
                            transmission ? OpenClMandelbulb.TransmissionLayout(field) >= 0 : OpenClMandelbulb.CanUseAboxContinuationProgram(field),
                            transmission ? OpenClMandelbulb.TransmissionLayout(field) : OpenClMandelbulb.GetAboxProgramLayout(field), transmission);
                    }
                    var frame = engine.RenderField(field, camera, width, height, quality, preset.Background, preset.Fog, preset.Material,
                        preset.Lighting, preset.AmbientOcclusion, preset.Environment, preset.Texture, preset.AuxiliaryLights,
                        preset.Effects, preset.CameraEffects, preset.Coloring, token, kleinian ? 64 : 8);
                    token.ThrowIfCancellationRequested();VerifyAssets();return display is null ? frame : display(frame);
            }
            return resumeFolder is null
                ? BatchCaptureWriter.Run(cameras,width,height,parent,name,units,settingsDescription,Render,cancellation,progress)
                : BatchCaptureResume.Run(cameras,width,height,parent,name,units,settingsDescription,fingerprint,resumeFolder,Render,cancellation,progress);
        } finally { engine?.Dispose(); officialRenderer?.Dispose(); }
    }
}
