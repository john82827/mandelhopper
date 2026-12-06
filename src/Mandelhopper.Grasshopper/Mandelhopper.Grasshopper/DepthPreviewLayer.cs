// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Drawing;using System.Threading;using Mandelhopper.Core;using Rhino.Display;using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
// One colored screen-sized sample at each actual first-hit world point. Native Rhino
// sprites write/test the same Z buffer as object and GH preview geometry; no depth mesh.
internal sealed record DepthPreviewData(Point3d[] Points,Color[] Colors,BoundingBox Bounds,RayCamera Camera,int Width,int Height){
 internal static DepthPreviewData Build(RenderFrame f,RayCamera camera,CancellationToken token=default){
  bool Hit(int i){int k=i*8;return float.IsFinite(f.Pixels[k+4])&&f.Pixels[k+4]>=0&&float.IsFinite(f.Pixels[k+5])&&float.IsFinite(f.Pixels[k+6])&&float.IsFinite(f.Pixels[k+7])&&float.IsFinite(f.Pixels[k+3])&&f.Pixels[k+3]>0;}
  int count=0,n=checked(f.Width*f.Height);if(f.Pixels.Length!=n*8)throw new ArgumentException("Invalid depth preview frame.");for(int i=0;i<n;i++){if((i&4095)==0)token.ThrowIfCancellationRequested();if(Hit(i))count++;}var points=new Point3d[count];var colors=new Color[count];int j=0;var bounds=BoundingBox.Empty;
  int C(float v)=>float.IsFinite(v)?(int)Math.Clamp(Math.Round((double)v*255),0,255):0;
  for(int i=0;i<n;i++){if((i&4095)==0)token.ThrowIfCancellationRequested();if(!Hit(i))continue;int k=i*8;var p=new Point3d(f.Pixels[k+5],f.Pixels[k+6],f.Pixels[k+7]);points[j]=p;colors[j++]=Color.FromArgb(C(f.Pixels[k+3]),C(f.Pixels[k]),C(f.Pixels[k+1]),C(f.Pixels[k+2]));bounds.Union(p);}return new(points,colors,bounds,camera,f.Width,f.Height);
 }
}
internal sealed class DepthPreviewLayer:IDisposable {
 readonly DisplayBitmap sprite;readonly DisplayBitmapDrawList list=new();internal DepthPreviewData Data{get;private set;}
 internal DepthPreviewLayer(DepthPreviewData data){using var b=new Bitmap(2,2);using(var g=Graphics.FromImage(b))g.Clear(Color.White);sprite=new DisplayBitmap(b);Data=data;list.SetPoints(data.Points,data.Colors);}
 internal void Draw(DrawEventArgs e,float pixelSize){if(Data.Points.Length==0)return;e.Display.PushDepthTesting(true);e.Display.PushDepthWriting(true);try{e.Display.DrawSprites(sprite,list,pixelSize,false);}finally{e.Display.PopDepthWriting();e.Display.PopDepthTesting();}}
 public void Dispose(){sprite.Dispose();list.SetPoints(Array.Empty<Point3d>());Data=Data with{Points=Array.Empty<Point3d>(),Colors=Array.Empty<Color>()};}
}
