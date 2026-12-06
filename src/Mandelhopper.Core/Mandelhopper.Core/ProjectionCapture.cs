// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
namespace Mandelhopper.Core;

public enum CaptureProjection { Equirectangular=0, EquidistantFisheye=1 }
public sealed record ProjectionCaptureResult(string Folder,string Image,string Manifest);

/// <summary>Guarded cubemap to display-RGBA projection; not raw depth/AOV or a new optical renderer.</summary>
public static class ProjectionCapture
{
    public static void Validate(CaptureProjection mode,int width,int face,double fov) {
        if(!Enum.IsDefined(mode)||width<16||width>2048||width%2!=0||face<16||face>1024||!double.IsFinite(fov)||fov<=0||fov>360)
            throw new ArgumentException("Projection: even width 16..2048, face resolution 16..1024, fisheye FOV (0,360].");
    }
    public static RayCamera[] Faces(RayCamera basis,int resolution) {
        basis.Validate();if(resolution<16||resolution>1024)throw new ArgumentException("Face resolution 16..1024 required.");
        var directions=new[]{basis.Forward,basis.Right,basis.Forward*-1,basis.Right*-1,basis.Up,basis.Up*-1};
        // One pixel guard each side allows bilinear interpolation across canonical cube edges.
        double extent=basis.Near*(1+2.0/resolution);
        return directions.Select((d,i)=> {
            var up=i==4?basis.Forward*-1:i==5?basis.Forward:basis.Up;
            var c=CaptureCameras.Create(basis.Eye,basis.Eye+d,up,near:basis.Near);
            return c with{Left=-extent,RightExtent=extent,Bottom=-extent,Top=extent};
        }).ToArray();
    }
    public static Vector4d Direction(RayCamera basis,CaptureProjection mode,double x,double y,double fov=180) {
        if(mode==CaptureProjection.Equirectangular) {
            double longitude=(x-.5)*2*Math.PI,latitude=(.5-y)*Math.PI;
            return (basis.Forward*(Math.Cos(latitude)*Math.Cos(longitude))+basis.Right*(Math.Cos(latitude)*Math.Sin(longitude))+basis.Up*Math.Sin(latitude)).Unit;
        }
        double u=2*x-1,v=1-2*y,r=Math.Sqrt(u*u+v*v);if(r>1)return new();if(r<1e-14)return basis.Forward;
        double theta=r*fov*Math.PI/360;
        return (basis.Forward*Math.Cos(theta)+(basis.Right*(u/r)+basis.Up*(v/r))*Math.Sin(theta)).Unit;
    }
    public static RenderFrame Compose(RayCamera basis,CaptureProjection mode,int width,int face,double fov,
        RenderFrame[] images,CancellationToken token=default) {
        Validate(mode,width,face,fov);var cameras=Faces(basis,face);int n=face+2,h=mode==CaptureProjection.Equirectangular?width/2:width;
        if(images.Length!=6||images.Any(x=>x.Width!=n||x.Height!=n||x.Pixels.Length!=n*n*8))throw new ArgumentException("Six guarded cube faces required.");
        var pixels=new float[checked(width*h*8)];
        for(int y=0;y<h;y++) {token.ThrowIfCancellationRequested();for(int x=0;x<width;x++) {
            var d=Direction(basis,mode,(x+.5)/width,(y+.5)/h,fov);if(d.Length<.5)continue;
            int best=0;double dot=-1;for(int i=0;i<6;i++){double a=Vector4d.Dot(d,cameras[i].Forward);if(a>dot){dot=a;best=i;}}
            var c=cameras[best];double scale=c.Near/dot;
            double sx=(Vector4d.Dot(d,c.Right)*scale-c.Left)/(c.RightExtent-c.Left)*n-.5;
            double sy=(c.Top-Vector4d.Dot(d,c.Up)*scale)/(c.Top-c.Bottom)*n-.5;
            sx=Math.Clamp(sx,0,n-1);sy=Math.Clamp(sy,0,n-1);int ix=(int)sx,iy=(int)sy,jx=Math.Min(ix+1,n-1),jy=Math.Min(iy+1,n-1);double a0=sx-ix,b0=sy-iy;
            var p=images[best].Pixels;int dst=(y*width+x)*8;
            // Premultiplied alpha avoids colored fringes around transparent backgrounds.
            int p00=(iy*n+ix)*8,p10=(iy*n+jx)*8,p01=(jy*n+ix)*8,p11=(jy*n+jx)*8;
            double w00=(1-a0)*(1-b0)*p[p00+3],w10=a0*(1-b0)*p[p10+3],w01=(1-a0)*b0*p[p01+3],w11=a0*b0*p[p11+3];
            double alpha=w00+w10+w01+w11;pixels[dst+3]=(float)alpha;
            for(int v=0;v<3;v++)pixels[dst+v]=alpha>1e-10?(float)((p[p00+v]*w00+p[p10+v]*w10+p[p01+v]*w01+p[p11+v]*w11)/alpha):0;
        }}
        return new(width,h,pixels);
    }
    public static ProjectionCaptureResult Run(RayCamera basis,CaptureProjection mode,int width,int face,double fov,
        string parent,string name,string description,Func<int,RayCamera,int,CancellationToken,RenderFrame> render,
        CancellationToken token=default,Action<int>? progress=null)
        =>RunWithDisplay(basis,mode,width,face,fov,parent,name,description,render,null,token,progress);

    public static ProjectionCaptureResult RunWithDisplay(RayCamera basis,CaptureProjection mode,int width,int face,double fov,
        string parent,string name,string description,Func<int,RayCamera,int,CancellationToken,RenderFrame> render,
        Func<RenderFrame,RenderFrame>? display,CancellationToken token=default,Action<int>? progress=null) {
        Validate(mode,width,face,fov);var cameras=Faces(basis,face);
        if(!Path.IsPathFullyQualified(parent)||!Directory.Exists(OutputFolder.Prepare(parent))||string.IsNullOrWhiteSpace(name)||name!=Path.GetFileName(name)||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name is "." or "..")throw new ArgumentException("Existing absolute parent and plain output name required.");
        token.ThrowIfCancellationRequested();string folder="";FileStream? lease=null;
        for(int i=0;i<10000;i++) {
            string path=Path.Combine(parent,name+(i==0?"":"-"+i.ToString("D3"))+".projection");if(Directory.Exists(path)||File.Exists(path))continue;
            try{lease=new FileStream(path+".lock",FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);}catch(IOException)when(File.Exists(path+".lock")){continue;}
            if(Directory.Exists(path)||File.Exists(path)){lease.Dispose();lease=null;continue;}folder=path;break;
        }
        if(lease is null)throw new IOException("Unable to reserve projection output.");
        using(lease) {
            bool owned=false,complete=false;string phase="create output folder";Exception? failure=null;
            string marker=Path.Combine(folder,".incomplete"),probe=Path.Combine(folder,".write-probe"),tempImage=Path.Combine(folder,".projection.partial.png"),tempManifest=Path.Combine(folder,".manifest.partial.json"),image=Path.Combine(folder,"projection.png"),manifest=Path.Combine(folder,"manifest.json");
            void Retry(Action action) {
                for(int attempt=0;;attempt++) {
                    token.ThrowIfCancellationRequested();
                    try{action();return;}catch(Exception e)when(attempt<5&&(e is UnauthorizedAccessException||e is IOException)&&((e.HResult&0xffff) is 5 or 32 or 33)){
                        if(token.WaitHandle.WaitOne(100*(attempt+1)))token.ThrowIfCancellationRequested();
                    }
                }
            }
            try {
                // Verify create/write/delete rights before allocating GPU work. A directory can remain
                // read-open by a scanner/indexer throughout the job: no directory rename is required.
                Directory.CreateDirectory(folder);owned=true;phase="write preflight";
                File.WriteAllText(marker,"Incomplete projection. Only manifest.json marks a completed export.");
                using(var check=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None)){check.WriteByte(0);check.Flush(true);}
                Retry(()=>File.Delete(probe));
                phase="render cube faces";var images=new RenderFrame[6];for(int i=0;i<6;i++){token.ThrowIfCancellationRequested();images[i]=render(i,cameras[i],face+2,token);progress?.Invoke(i+1);}
                phase="compose projection";var result=Compose(basis,mode,width,face,fov,images,token);token.ThrowIfCancellationRequested();
                if(display is not null){phase="apply display effects";result=display(result);if(result.Width!=width||result.Height!=(mode==CaptureProjection.Equirectangular?width/2:width)||result.Pixels.Length!=checked(result.Width*result.Height*8))throw new ArgumentException("Projection display effects must preserve image dimensions/storage.");}
                phase="write PNG";PngWriter.Save(result,tempImage);token.ThrowIfCancellationRequested();
                string hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(tempImage)));
                File.WriteAllText(tempManifest,JsonSerializer.Serialize(new{format="mandelhopper.projection",version=1,mode=mode.ToString(),width=result.Width,height=result.Height,faceResolution=face,guardPixels=1,fisheyeFov=fov,basis,cameras,description,image="projection.png",sha256=hash,note="RGBA8 display pixels reprojected from six perspective faces. No HDR/depth/AOV. manifest.json committed last marks complete; absent manifest is incomplete."},new JsonSerializerOptions{WriteIndented=true}));
                phase="commit PNG";Retry(()=>File.Move(tempImage,image));phase="commit manifest";Retry(()=>File.Move(tempManifest,manifest));complete=true;
                try{File.Delete(marker);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){/* Manifest is authoritative. */}
                return new(folder,image,manifest);
            }catch(Exception e){failure=e;if(e is IOException or UnauthorizedAccessException)throw new IOException($"Projection failed during {phase} at '{folder}': {e.Message}",e);throw;}
            finally {
                if(owned&&!complete) {
                    // Only our known generated files are eligible for cleanup; never mask the cause
                    // with a secondary scanner/ACL error, nor recursively remove unknown content.
                    foreach(var file in new[]{probe,tempImage,tempManifest,image})try{if(File.Exists(file))File.Delete(file);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){if(failure is not null)failure.Data["Projection cleanup "+file]=e.Message;}
                    try{File.Delete(marker);Directory.Delete(folder);}catch(Exception e)when(e is IOException or UnauthorizedAccessException){if(failure is not null)failure.Data["Projection incomplete folder"]=folder;}
                }
            }
        }
    }
}
