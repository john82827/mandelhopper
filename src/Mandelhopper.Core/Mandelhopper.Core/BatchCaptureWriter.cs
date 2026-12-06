// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
namespace Mandelhopper.Core;

public sealed record BatchCaptureFrame(int Index, string File, string Sha256, RayCamera Camera);
public sealed record BatchCaptureResult(string Folder, string State, string Error, BatchCaptureFrame[] Frames, int Requested);
public sealed record BatchCaptureProgress(string Folder, string State, int Completed, int Requested);

/// <summary>Sequential, bounded PNG queue. Keeps committed frames on cancel/failure; never overwrites a previous job.</summary>
public static class BatchCaptureWriter
{
    public static BatchCaptureResult Run(IReadOnlyList<RayCamera> cameras, int width, int height, string parent, string name,
        string units, string settingsDescription, Func<int, RayCamera, CancellationToken, RenderFrame> render,
        CancellationToken cancellation = default, Action<BatchCaptureProgress>? progress = null)
    {
        if (cameras.Count is < 1 or > 512) throw new ArgumentException("Batch requires 1..512 cameras.");
        var fitted = cameras.Select(c => CaptureCameras.FitAspect(c, width, height)).ToArray();
        if (!Path.IsPathFullyQualified(parent) || !Directory.Exists(OutputFolder.Prepare(parent))) throw new ArgumentException("Existing absolute parent folder required.");
        if (string.IsNullOrWhiteSpace(name) || name != Path.GetFileName(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name is "." or "..")
            throw new ArgumentException("Plain nonempty job name required.");
        cancellation.ThrowIfCancellationRequested();
        // Reserve through an exclusive sibling lock. A concurrent queue cannot reuse a directory.
        string folder = "", reservation = "";
        FileStream? lease = null;
        for (int i = 0; i < 10000; i++) {
            string candidate = Path.Combine(parent, name + (i == 0 ? "" : "-" + i.ToString("D3")) + ".capture-batch");
            if (Directory.Exists(candidate) || File.Exists(candidate)) continue;
            try { lease = new FileStream(candidate + ".lock", FileMode.CreateNew, FileAccess.Write, FileShare.None); }
            catch (IOException) when (File.Exists(candidate + ".lock")) { continue; }
            if (Directory.Exists(candidate) || File.Exists(candidate)) { lease.Dispose(); File.Delete(candidate + ".lock"); continue; }
            folder = candidate; reservation = candidate + ".lock"; break;
        }
        if (lease is null || folder.Length == 0) throw new IOException("Unable to reserve batch folder.");
        var frames = new List<BatchCaptureFrame>(); string state = "Rendering", error = "";
        string tempImage = Path.Combine(folder, ".frame.partial.png"), tempManifest = Path.Combine(folder, ".manifest.partial.json");
        void Manifest() {
            var manifest = new { format = "mandelhopper.capture-batch", version = 1, state, error = Bilingual.Inline(error), width, height, units,
                requested = fitted.Length, completed = frames.Count, settingsDescription,
                cameras = fitted, frames = frames.ToArray(), note = "RGBA8 display PNG sequence; camera-only animation. No automatic resume or raw HDR channels." };
            File.WriteAllText(tempManifest, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tempManifest, Path.Combine(folder, "manifest.json"), true);
        }
        try {
            Directory.CreateDirectory(folder); Manifest(); progress?.Invoke(new(folder, state, 0, fitted.Length));
            try {
                for (int i = 0; i < fitted.Length; i++) {
                    cancellation.ThrowIfCancellationRequested();
                    var frame = render(i, fitted[i], cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (frame.Width != width || frame.Height != height || frame.Pixels.Length != checked(width * height * 8))
                        throw new ArgumentException("Renderer returned a frame with incorrect dimensions/storage.");
                    PngWriter.Save(frame, tempImage);
                    cancellation.ThrowIfCancellationRequested();
                    string file = $"frame-{i:D5}.png";
                    string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(tempImage)));
                    File.Move(tempImage, Path.Combine(folder, file));
                    frames.Add(new(i, file, hash, fitted[i])); Manifest();
                    progress?.Invoke(new(folder, state, frames.Count, fitted.Length));
                }
                state = "Complete";
            } catch (OperationCanceledException) { state = "Cancelled"; }
              catch (Exception e) { state = "Failed"; error = e.Message; }
            Manifest(); progress?.Invoke(new(folder, state, frames.Count, fitted.Length));
            return new(folder, state, error, frames.ToArray(), fitted.Length);
        } finally {
            if (File.Exists(tempImage)) File.Delete(tempImage);
            if (File.Exists(tempManifest)) File.Delete(tempManifest);
            lease.Dispose(); File.Delete(reservation);
        }
    }
}
