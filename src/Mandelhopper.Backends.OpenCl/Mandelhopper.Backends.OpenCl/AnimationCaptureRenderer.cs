// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Threading;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;

/// <summary>One active context, reconfigured only when a frame changes shader family. No new shader source.</summary>
public static class AnimationCaptureRenderer
{
    public static BatchCaptureResult Run(AnimationSequence sequence, int width, int height, int gpu, double fallback,
        string parent, string name, string units, string displayIdentity, string resume,
        Func<RenderFrame,RenderFrame>? display = null, CancellationToken token = default, Action<BatchCaptureProgress>? progress = null, bool official = false, Action<int,string>? officialFallback = null) {
        OfficialKernelRenderer? officialRenderer = null;
        // Preflight every frame before any output or GPU allocation; preserve each Field's ordinary profile.
        ParameterAnimation.ValidateCounts(sequence.Fields.Length, sequence.Cameras.Length, sequence.Presets.Length, sequence.Times);
        for (int i = 0; i < sequence.Times.Length; i++) FieldMarchProfile.Resolve(ParameterAnimation.At(sequence.Fields,i),ParameterAnimation.At(sequence.Presets,i).March).Resolve(fallback).Validate();
        OpenClMandelbulb? engine = null; (bool trans,bool klein,bool abox,int layout)? active = null;
        try {
            return ParameterAnimation.Write(sequence,width,height,parent,name,units,fallback,displayIdentity,gpu,resume,(index,camera,t) => {
                var field = ParameterAnimation.At(sequence.Fields,index); var preset = ParameterAnimation.At(sequence.Presets,index);
                if (official) {
                    // Engine=Auto：每一格各自合成原版參數表；可表達就用原版 2.34 kernel，否則這一格用 Mandelhopper 並回報
                    var prepared = OfficialKernelPreset.Prepare(field, preset, fallback, out _);
                    var table = OfficialKernelRenderer.ComposeParameters(field, prepared, out string? why);
                    if (table is not null) {
                        if (officialRenderer is null) { var devs = OpenClMandelbulb.EnumerateGpuDevices(); gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devs);if (gpu < 0 || gpu >= devs.Count) throw new ArgumentException("Requested OpenCL GPU is unavailable."); officialRenderer = new OfficialKernelRenderer(devs[gpu]); }
                        var mapped = OfficialKernelCamera.FromRayCamera(camera, table, out string? cameraWhy);
                        if (mapped is not null) {
                            using var scene = OfficialKernelRenderer.Prepare(table, width, height, mapped.ForCapture());
                            var (officialFrame, _) = officialRenderer.Render(scene, new OfficialKernelRenderOptions(), t);
                            officialFrame = OfficialKernelRenderer.WithWorldFromDepth(officialFrame, camera, OfficialKernelPreset.BackgroundOpacity(preset));
                            return preset.MatchDisplayMode && display is not null ? display(officialFrame) : officialFrame;
                        }
                        why = "⟦Official camera cannot express this view‖原版相機無法表達⟧: " + cameraWhy;
                    }
                    officialFallback?.Invoke(index, why ?? "");
                }
                bool trans = MaterialControls.NeedsOptics(preset.Material); bool klein = !trans && OpenClMandelbulb.CanUseKleinian4DProgram(field);
                int layout = trans ? OpenClMandelbulb.TransmissionLayout(field) : OpenClMandelbulb.GetAboxProgramLayout(field);
                bool abox = trans ? layout >= 0 : OpenClMandelbulb.CanUseAboxContinuationProgram(field);
                var key = (trans,klein,abox,layout);
                if (engine is null || active != key) {
                    engine?.Dispose(); engine = null; t.ThrowIfCancellationRequested(); var devices = OpenClMandelbulb.EnumerateGpuDevices();
                    gpu=OpenClMandelbulb.ResolveDeviceIndex(gpu,devices);if (gpu < 0 || gpu >= devices.Count) throw new ArgumentException("Requested OpenCL GPU is unavailable.");
                    engine = OpenClMandelbulb.CreateDeferred(devices[gpu],null,false,klein,abox,layout,trans); active = key;
                }
                var quality = FieldMarchProfile.Resolve(field,preset.March).Resolve(fallback);
                var frame = engine.RenderField(field,camera,width,height,quality,preset.Background,preset.Fog,preset.Material,preset.Lighting,
                    preset.AmbientOcclusion,preset.Environment,preset.Texture,preset.AuxiliaryLights,preset.Effects,preset.CameraEffects,preset.Coloring,t,klein?64:8);
                return preset.MatchDisplayMode && display is not null ? display(frame) : frame;
            },token,progress);
        } finally { engine?.Dispose(); officialRenderer?.Dispose(); }
    }
}
