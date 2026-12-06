// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Mandelhopper.Core;

public enum KeyframeInterpolation { Linear, Smoothstep, Hold }
public sealed record AnimationSequence(FieldGraph[] Fields, RayCamera[] Cameras, CapturePreset[] Presets, double[] Times);
public sealed record AnimationAssetStamp(string Path, long Bytes, long LastWriteTicks);
public sealed record AnimationIdentity(string Fingerprint, AnimationAssetStamp[] Assets);

/// <summary>Explicit numeric keyframes and frozen per-frame scenes; no GH graph execution or automatic playback.</summary>
public static class ParameterAnimation
{
    public const int MaximumFrames = 512;
    public static double[] Timeline(int frames, double fps, double start = 0) {
        if (frames < 1 || frames > MaximumFrames || !double.IsFinite(fps) || fps < 1 || fps > 240 || !double.IsFinite(start))
            throw new ArgumentException("Timeline requires 1..512 frames, 1..240 FPS and a finite start time.");
        var times = Enumerable.Range(0, frames).Select(i => start + i / fps).ToArray(); ValidateTimes(times); return times;
    }
    public static void ValidateTimes(IReadOnlyList<double> times) {
        if (times.Count is <1 or >MaximumFrames || times.Any(x => !double.IsFinite(x)) ||
            Enumerable.Range(1, times.Count - 1).Any(i => times[i] <= times[i - 1]))
            throw new ArgumentException("Frame times must be finite, strictly increasing and contain 1..512 entries.");
    }
    public static double[] Sample(IReadOnlyList<double> keys, IReadOnlyList<double> values, IReadOnlyList<double> queries, KeyframeInterpolation mode) {
        if (keys.Count < 2 || keys.Count > MaximumFrames || keys.Count != values.Count || !Enum.IsDefined(mode) ||
            keys.Any(x => !double.IsFinite(x)) || values.Any(x => !double.IsFinite(x)) || queries.Count > MaximumFrames || queries.Any(x => !double.IsFinite(x)) ||
            Enumerable.Range(1, keys.Count - 1).Any(i => keys[i] <= keys[i - 1] || !double.IsFinite(keys[i] - keys[i - 1])))
            throw new ArgumentException("Use 2..512 strictly increasing key times, matching finite values, at most512 query times and interpolation0..2.");
        return queries.Select(t => {
            if (t <= keys[0]) return values[0]; if (t >= keys[^1]) return values[^1];
            int i = 0; while (i + 1 < keys.Count && keys[i + 1] <= t) i++;
            if (mode == KeyframeInterpolation.Hold) return values[i];
            double u = (t - keys[i]) / (keys[i + 1] - keys[i]); if (mode == KeyframeInterpolation.Smoothstep) u = u * u * (3 - 2 * u);
            double v = values[i] * (1 - u) + values[i + 1] * u;
            if (!double.IsFinite(v)) throw new ArgumentException("Keyframe interpolation overflow."); return v;
        }).ToArray();
    }
    public static void ValidateCounts(int fields, int cameras, int presets, IReadOnlyList<double> times) {
        ValidateTimes(times);
        if ((fields != 1 && fields != times.Count) || (cameras != 1 && cameras != times.Count) || (presets != 1 && presets != times.Count))
            throw new ArgumentException($"Field, Camera and Preset must each contain 1 or exactly {times.Count} frame items. Flatten each input list; no cycling, padding or silent truncation.");
    }
    public static AnimationSequence Snapshot(IReadOnlyList<FieldGraph> fields, IReadOnlyList<RayCamera> cameras, IReadOnlyList<CapturePreset> presets, IReadOnlyList<double> times) {
        ValidateCounts(fields.Count, cameras.Count, presets.Count, times);
        var fs = fields.Select(f => { f.Validate(); return f.Snapshot(); }).ToArray();
        var ps = presets.Select(CapturePresetLibrary.Snapshot).ToArray();
        foreach (var c in cameras) c.Validate();
        return new(fs, cameras.ToArray(), ps, times.ToArray());
    }
    public static T At<T>(IReadOnlyList<T> items, int index) => items[items.Count == 1 ? 0 : index];

    static IEnumerable<string> Assets(CapturePreset p) {
        if (p.Background is {Textured:true} b) yield return b.TexturePath;
        if (p.Environment is {Enabled:true} e) yield return e.EnvironmentPath;
        if (p.AmbientOcclusion is {Enabled:true} ao) yield return ao.LightMapPath;
        foreach (var light in p.AuxiliaryLights?.Lights ?? Array.Empty<AuxiliaryLightControls>()) if (light.Enabled) yield return light.TexturePath;
        var t = p.Texture;
        if (t is not null) {
            if (t.ColorEnabled) yield return t.ColorPath; if (t.LuminosityEnabled) yield return t.LuminosityPath;
            if (t.DiffusionEnabled) yield return t.DiffusionPath; if (t.RoughnessEnabled) yield return t.RoughnessPath;
            if (t.NormalMapEnabled) yield return t.NormalMapPath; if (t.ReflectanceEnabled) yield return t.ReflectancePath;
            if (t.DisplacementEnabled) yield return t.DisplacementPath;
        }
        foreach (var layer in p.Material?.EffectiveTextureLayers ?? Array.Empty<TextureLayerControls>()) if (layer.Enabled) yield return layer.Path;
    }
    public static AnimationIdentity Identify(AnimationSequence sequence, double fallback, string displayIdentity, int gpu, CancellationToken token = default) {
        ValidateCounts(sequence.Fields.Length, sequence.Cameras.Length, sequence.Presets.Length, sequence.Times);
        var assets = new SortedDictionary<string,string>(StringComparer.Ordinal); var stamps = new List<AnimationAssetStamp>();
        foreach (string raw in sequence.Presets.SelectMany(Assets).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase)) {
            token.ThrowIfCancellationRequested(); if (!Path.IsPathFullyQualified(raw)) throw new ArgumentException("Animation image assets require absolute paths.");
            string path = Path.GetFullPath(raw); var info = new FileInfo(path); long size = info.Length, ticks = info.LastWriteTimeUtc.Ticks;
            using var input = File.OpenRead(path); using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] buffer = new byte[65536];
            for (int n; (n = input.Read(buffer)) > 0;) { token.ThrowIfCancellationRequested(); hash.AppendData(buffer, 0, n); }
            assets[path] = Convert.ToHexString(hash.GetHashAndReset()); stamps.Add(new(path, size, ticks));
        }
        string json = JsonSerializer.Serialize(new { format="mandelhopper.parameter-animation.v1", engine=typeof(ParameterAnimation).Assembly.GetName().Version!.ToString(), sequence, fallback, displayIdentity, gpu, assets });
        var identity = new AnimationIdentity(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))), stamps.ToArray()); VerifyAssets(identity); return identity;
    }
    public static void VerifyAssets(AnimationIdentity identity) {
        foreach (var stamp in identity.Assets) {
            var info = new FileInfo(stamp.Path);
            if (!info.Exists || info.Length != stamp.Bytes || info.LastWriteTimeUtc.Ticks != stamp.LastWriteTicks)
                throw new IOException("Animation image asset changed during the job; frame not committed: " + stamp.Path);
        }
    }
    /// <summary>Uses the existing verified PNG checkpoint writer; a distinct fingerprint prevents camera-only jobs from being resumed here.</summary>
    public static BatchCaptureResult Write(AnimationSequence sequence, int width, int height, string parent, string name, string units,
        double fallback, string displayIdentity, int gpu, string resume, Func<int,RayCamera,CancellationToken,RenderFrame> render,
        CancellationToken token = default, Action<BatchCaptureProgress>? progress = null) {
        ValidateCounts(sequence.Fields.Length, sequence.Cameras.Length, sequence.Presets.Length, sequence.Times);
        foreach (var f in sequence.Fields) f.Validate(); foreach (var p in sequence.Presets) CapturePresetLibrary.Validate(p);
        if (!double.IsFinite(fallback) || fallback <= 0) throw new ArgumentException("Positive fallback distance required.");
        var cameras = sequence.Times.Select((_, i) => At(sequence.Cameras, i)).ToArray();
        foreach (var c in cameras) CaptureCameras.FitAspect(c, width, height);
        token.ThrowIfCancellationRequested(); var identity = Identify(sequence, fallback, displayIdentity, gpu, token);
        double? interval = sequence.Times.Length > 1 ? sequence.Times[1] - sequence.Times[0] : null;
        if (interval is not null && sequence.Times.Skip(1).Select((t,i) => t - sequence.Times[i]).Any(dt => Math.Abs(dt - interval.Value) > 1e-9 * Math.Max(1, interval.Value))) interval = null;
        string description = JsonSerializer.Serialize(new { workflow="Parameter Animation 0.2.133", times=sequence.Times, fps=interval is null ? (double?)null : 1 / interval.Value, playbackDuration=interval * sequence.Times.Length, displayIdentity });
        return BatchCaptureResume.Run(cameras, width, height, parent, name, units, description, identity.Fingerprint, resume,
            (i,c,t) => { VerifyAssets(identity); var frame = render(i,c,t); t.ThrowIfCancellationRequested(); VerifyAssets(identity); return frame; }, token, progress);
    }
}
