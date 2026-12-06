// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
// UI-thread leases; latest concurrent job in a viewport is shown. Each job owns
// its own image. Removing one lease never restores over another active job.
internal sealed class NebulaViewportPreview : IDisposable {
 static readonly List<NebulaViewportPreview> active=new();
 readonly uint document; readonly Guid viewport;
 DisplayBitmap? texture; Bitmap? bitmap; int ended,pending; long lastUpdate;
 internal string Warning {get;private set;}="";
 internal long Samples {get;private set;}
 internal static bool IsActive(Guid id)=>active.Any(x=>x.viewport==id&&Volatile.Read(ref x.ended)==0);
 internal static NebulaViewportPreview? BeginActive(){var doc=RhinoDoc.ActiveDoc;var view=doc?.Views.ActiveView;return view is null?null:Begin(doc!.RuntimeSerialNumber,view.ActiveViewportID);}
 internal static NebulaViewportPreview Begin(uint document,Guid viewport){var lease=new NebulaViewportPreview(document,viewport);lease.Install(1,1,new byte[]{0,0,0,255});active.Add(lease);DisplayPipeline.DrawForeground+=lease.Draw;RhinoDoc.CloseDocument+=lease.Closing;lease.Redraw();return lease;}
 NebulaViewportPreview(uint doc,Guid id){document=doc;viewport=id;}
 void Closing(object? sender,DocumentEventArgs e){if(e.Document.RuntimeSerialNumber==document)Dispose();}
 void Redraw(){RhinoDoc.FromRuntimeSerialNumber(document)?.Views.GetViewList(true,true).FirstOrDefault(v=>v.ActiveViewportID==viewport)?.Redraw();}
 // Engine snapshots share CPU arrays with the worker: finish conversion HERE,
 // before returning to that worker. Never queue the mutable histogram to UI.
 internal void Publish(NebulaImage image,NebulaControls settings,int iterations){
  if(Volatile.Read(ref ended)!=0||Environment.TickCount64-lastUpdate<200||Interlocked.CompareExchange(ref pending,1,0)!=0)return;
  try{lastUpdate=Environment.TickCount64;byte[] bytes=Pixels(image.Frame(settings,iterations));long samples=image.Statistics.Samples;
   RhinoApp.InvokeOnUiThread((Action)(()=>{try{if(Volatile.Read(ref ended)==0){Install(image.Width,image.Height,bytes);Samples=samples;Redraw();}}catch(Exception e){Warning="Nebula viewport upload: "+e.Message;}finally{Interlocked.Exchange(ref pending,0);}}));
  }catch(Exception e){Warning="Nebula viewport preview: "+e.Message;Interlocked.Exchange(ref pending,0);}
 }
 internal static byte[] Pixels(RenderFrame frame){var bytes=new byte[checked(frame.Width*frame.Height*4)];for(int i=0;i<frame.Width*frame.Height;i++){int f=i*8,b=i*4;bytes[b]=Channel(frame.Pixels[f+2]);bytes[b+1]=Channel(frame.Pixels[f+1]);bytes[b+2]=Channel(frame.Pixels[f]);bytes[b+3]=255;}return bytes;}
 static byte Channel(float v)=>float.IsNaN(v)||v<=0? (byte)0:v>=1?(byte)255:(byte)Math.Round(v*255);
 void Install(int width,int height,byte[] bytes){var next=new Bitmap(width,height,PixelFormat.Format32bppArgb);try{var data=next.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);try{Marshal.Copy(bytes,0,data.Scan0,bytes.Length);}finally{next.UnlockBits(data);}var display=new DisplayBitmap(next);texture?.Dispose();bitmap?.Dispose();texture=display;bitmap=next;}catch{next.Dispose();throw;}}
 void Draw(object? sender,DrawEventArgs e){if(e.Viewport.Id!=viewport||active.LastOrDefault(x=>x.viewport==viewport)!=this)return;var bounds=e.Viewport.Bounds;
  // Bitmap-only draw path.
  if(texture is not null&&bitmap is not null){var size=bounds.Size;try{e.Display.DrawSprite(texture,new Point2d(bounds.Left+bounds.Width*.5,bounds.Top+bounds.Height*.5),size.Width,size.Height);}catch(Exception ex){Warning="Nebula drawing: "+ex.ToString();}}
  
 }
 public void Dispose(){if(Interlocked.Exchange(ref ended,1)!=0)return;DisplayPipeline.DrawForeground-=Draw;active.Remove(this);RhinoDoc.CloseDocument-=Closing;texture?.Dispose();texture=null;bitmap?.Dispose();bitmap=null;Redraw();}
}
