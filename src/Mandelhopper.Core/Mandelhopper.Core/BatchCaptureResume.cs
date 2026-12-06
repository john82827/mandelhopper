// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
namespace Mandelhopper.Core;

/// <summary>Explicit resume of a verified v2 checkpoint. Invalid checkpoints are never repaired silently.</summary>
public static class BatchCaptureResume
{
    sealed record Checkpoint(string format, int version, string state, string error, int width, int height,
        string units, int requested, int completed, string settingsDescription, string fingerprint,
        RayCamera[] cameras, BatchCaptureFrame[] frames);

    public static string Fingerprint(FieldGraph field, CapturePreset preset, double distance, string displayIdentity)
    {
        field.Validate();
        var assets=new SortedDictionary<string,string>(StringComparer.Ordinal);
        void Asset(bool enabled,string? path) {
            if(!enabled||string.IsNullOrWhiteSpace(path))return;
            if(!Path.IsPathFullyQualified(path))throw new ArgumentException("Batch assets require absolute paths.");
            using var stream=File.OpenRead(path);assets[Path.GetFullPath(path)]=Convert.ToHexString(SHA256.HashData(stream));
        }
        Asset(preset.Background?.Textured==true,preset.Background?.TexturePath);
        Asset(preset.Environment?.Enabled==true,preset.Environment?.EnvironmentPath);
        void Texture(SurfaceTextureControls? t) {
            if(t is null)return;
            Asset(t.ColorEnabled,t.ColorPath);Asset(t.LuminosityEnabled,t.LuminosityPath);
            Asset(t.DiffusionEnabled,t.DiffusionPath);Asset(t.RoughnessEnabled,t.RoughnessPath);
            Asset(t.NormalMapEnabled,t.NormalMapPath);Asset(t.ReflectanceEnabled,t.ReflectancePath);
            Asset(t.DisplacementEnabled,t.DisplacementPath);
        }
        Asset(preset.AmbientOcclusion?.Enabled==true,preset.AmbientOcclusion?.LightMapPath);
        foreach(var light in preset.AuxiliaryLights?.Lights??Array.Empty<AuxiliaryLightControls>())Asset(light.Enabled,light.TexturePath);
        Texture(preset.Texture);
        foreach(var t in preset.Material?.EffectiveTextureLayers??Array.Empty<TextureLayerControls>())Asset(t.Enabled,t.Path);
        string json=JsonSerializer.Serialize(new { engine=typeof(BatchCaptureResume).Assembly.GetName().Version!.ToString(),field,preset,distance,displayIdentity,assets });
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json)));
    }

    public static BatchCaptureResult Run(IReadOnlyList<RayCamera> cameras,int width,int height,string parent,string name,
        string units,string settingsDescription,string fingerprint,string resumeFolder,
        Func<int,RayCamera,CancellationToken,RenderFrame> render,CancellationToken cancellation=default,
        Action<BatchCaptureProgress>? progress=null)
    {
        if(cameras.Count is <1 or >512)throw new ArgumentException("Batch requires 1..512 cameras.");
        var fitted=cameras.Select(c=>CaptureCameras.FitAspect(c,width,height)).ToArray();
        if(fingerprint.Length!=64||!fingerprint.All(Uri.IsHexDigit))throw new ArgumentException("A verified SHA256 job fingerprint is required.");
        cancellation.ThrowIfCancellationRequested();
        bool resume=!string.IsNullOrWhiteSpace(resumeFolder);
        string folder="";FileStream? lease=null;
        if(resume) {
            if(!Path.IsPathFullyQualified(resumeFolder)||!Directory.Exists(resumeFolder))throw new ArgumentException("Resume requires an existing absolute .capture-batch folder.");
            folder=Path.TrimEndingDirectorySeparator(Path.GetFullPath(resumeFolder));
            if(!folder.EndsWith(".capture-batch",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Select the .capture-batch job folder, not its parent or manifest.");
            lease=new FileStream(folder+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
        } else {
            if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(OutputFolder.Prepare(parent)))throw new ArgumentException("Existing absolute parent folder required.");
            if(string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new ArgumentException("Plain nonempty job name required.");
            for(int n=0;n<10000;n++) {
                string candidate=Path.Combine(parent,name+(n==0?"":"-"+n.ToString("D3"))+".capture-batch");
                if(Directory.Exists(candidate)||File.Exists(candidate))continue;
                try {lease=new FileStream(candidate+".lock",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);}
                catch(IOException)when(File.Exists(candidate+".lock")){continue;}
                if(Directory.Exists(candidate)||File.Exists(candidate)){lease.Dispose();lease=null;continue;}
                folder=candidate;break;
            }
            if(lease is null)throw new IOException("Unable to reserve batch folder.");
        }
        using(lease) {
            var frames=new List<BatchCaptureFrame>();
            // Validate everything before touching the checkpoint or creating a GPU context.
            if(resume) {
                string path=Path.Combine(folder,"manifest.json");
                if(new FileInfo(path).Length>8*1024*1024)throw new ArgumentException("Batch manifest exceeds 8 MiB.");
                var m=JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(path))??throw new ArgumentException("Invalid batch manifest.");
                if(m.format!="mandelhopper.capture-batch"||m.version!=2)throw new ArgumentException("Resume requires a version 2 checkpoint created by 0.2.122 or later; older jobs cannot be verified.");
                if(m.fingerprint!=fingerprint||m.width!=width||m.height!=height||m.units!=units||m.requested!=fitted.Length||m.cameras is null||!m.cameras.SequenceEqual(fitted))throw new ArgumentException("Resume settings, Field, assets, engine version, units or cameras differ. Restore the original settings or start a new job.");
                if(m.frames is null||m.completed!=m.frames.Length||m.completed<0||m.completed>fitted.Length||m.state is not ("Rendering" or "Cancelled" or "Failed" or "Complete")||m.state=="Complete"&&m.completed!=fitted.Length)throw new ArgumentException("Invalid checkpoint state or frame count.");
                foreach(var frame in m.frames) {
                    cancellation.ThrowIfCancellationRequested();int i=frames.Count;
                    if(frame.Index!=i||frame.File!=$"frame-{i:D5}.png"||frame.Camera!=fitted[i])throw new ArgumentException("Checkpoint frames must be a contiguous ordered prefix.");
                    using var stream=File.OpenRead(Path.Combine(folder,frame.File));
                    if(Convert.ToHexString(SHA256.HashData(stream))!=frame.Sha256)throw new ArgumentException($"Completed frame {i} is modified/corrupt; resume refused.");
                    frames.Add(frame);
                }
                var committed=frames.Select(x=>x.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if(Directory.EnumerateFiles(folder,"frame-*.png").Any(x=>!committed.Contains(Path.GetFileName(x))))throw new ArgumentException("Uncommitted frame PNG exists (possibly interrupted checkpoint). Preserve/remove it manually before resuming; nothing was overwritten.");
                if(m.state=="Complete"){progress?.Invoke(new(folder,"Complete",frames.Count,fitted.Length));return new(folder,"Complete","",frames.ToArray(),fitted.Length);}
            }
            string state="Rendering",error="";
            string tempImage=Path.Combine(folder,".frame-"+Guid.NewGuid().ToString("N")+".partial.png"),tempManifest=Path.Combine(folder,".manifest.partial.json");
            void Manifest() {
                File.WriteAllText(tempManifest,JsonSerializer.Serialize(new Checkpoint("mandelhopper.capture-batch",2,state,Bilingual.Inline(error),width,height,units,fitted.Length,frames.Count,settingsDescription,fingerprint,fitted,frames.ToArray()),new JsonSerializerOptions{WriteIndented=true}));
                File.Move(tempManifest,Path.Combine(folder,"manifest.json"),true);
            }
            Directory.CreateDirectory(folder);
            try {
                Manifest();progress?.Invoke(new(folder,state,frames.Count,fitted.Length));
                try {
                    for(int i=frames.Count;i<fitted.Length;i++) {
                        cancellation.ThrowIfCancellationRequested();var frame=render(i,fitted[i],cancellation);cancellation.ThrowIfCancellationRequested();
                        if(frame.Width!=width||frame.Height!=height||frame.Pixels.Length!=checked(width*height*8))throw new ArgumentException("Renderer returned incorrect frame dimensions/storage.");
                        PngWriter.Save(frame,tempImage);cancellation.ThrowIfCancellationRequested();
                        string file=$"frame-{i:D5}.png";using var stream=File.OpenRead(tempImage);string hash=Convert.ToHexString(SHA256.HashData(stream));stream.Dispose();
                        File.Move(tempImage,Path.Combine(folder,file));frames.Add(new(i,file,hash,fitted[i]));Manifest();
                        progress?.Invoke(new(folder,state,frames.Count,fitted.Length));
                    }
                    state="Complete";
                }catch(OperationCanceledException){state="Cancelled";}catch(Exception e){state="Failed";error=e.Message;}
                Manifest();progress?.Invoke(new(folder,state,frames.Count,fitted.Length));return new(folder,state,error,frames.ToArray(),fitted.Length);
            }finally{if(File.Exists(tempImage))File.Delete(tempImage);if(File.Exists(tempManifest))File.Delete(tempManifest);}
        }
    }
}
