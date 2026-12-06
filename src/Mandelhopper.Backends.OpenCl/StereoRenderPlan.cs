// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;
internal sealed record StereoEyePlan(RayCamera Camera,int Width,int Height,StereoEyeSample? NativeEye);
internal sealed record StereoRenderPlan(StereoMode Mode,StereoEyePlan Left,StereoEyePlan Right){
 internal int Width=>Mode==StereoMode.LeftRight?Left.Width+Right.Width:Math.Max(Left.Width,Right.Width);
 internal int Height=>Mode==StereoMode.TopBottom?Left.Height+Right.Height:Math.Max(Left.Height,Right.Height);
 internal static StereoRenderPlan Create(RayCamera camera,int width,int height,StereoControls stereo){
  stereo.Validate();if(width<1||height<1)throw new ArgumentException("Positive stereo dimensions required.");bool native=stereo.OfficialRays;int lw=width,rw=width,lh=height,rh=height;var basis=camera;
  if(stereo.UseViewportSplit&&stereo.Mode==StereoMode.LeftRight){lw=Math.Max(1,width/2);rw=Math.Max(1,width-lw);double center=(camera.Left+camera.RightExtent)*.5,half=(camera.RightExtent-camera.Left)*.25;basis=camera with{Left=center-half,RightExtent=center+half};}
  else if(stereo.UseViewportSplit&&stereo.Mode==StereoMode.TopBottom){lh=Math.Max(1,height/2);rh=Math.Max(1,height-lh);double center=(camera.Bottom+camera.Top)*.5,half=(camera.Top-camera.Bottom)*.25;basis=native?camera with{Left=camera.Left*2,RightExtent=camera.RightExtent*2}:camera with{Bottom=center-half,Top=center+half};}
  double offset=stereo.SwapEyes?-stereo.EyeDistance:stereo.EyeDistance;
  return new(stereo.Mode,new(native?basis:OpenClMandelbulb.StereoCamera(basis,offset,stereo.InfiniteCorrection,-1),lw,lh,native?new(0,stereo.EyeDistance,stereo.InfiniteCorrection,stereo.SwapEyes):null),new(native?basis:OpenClMandelbulb.StereoCamera(basis,-offset,stereo.InfiniteCorrection,1),rw,rh,native?new(1,stereo.EyeDistance,stereo.InfiniteCorrection,stereo.SwapEyes):null));
 }
 internal RenderFrame ReadRows(int row,int rows,Func<StereoEyePlan,int,int,RenderFrame> read){
  if(row<0||rows<1||row>Height-rows||(long)Width*rows>TiledCapture.MaximumStripPixels)throw new ArgumentException("Invalid stereo strip.");
  if(Mode!=StereoMode.TopBottom)return OpenClMandelbulb.ComposeStereo(read(Left,row,rows),read(Right,row,rows),Mode);
  var pixels=new float[checked(Width*rows*8)];int leftRows=Math.Max(0,Math.Min(row+rows,Left.Height)-row);if(leftRows>0)Copy(read(Left,row,leftRows),0);int firstRight=Math.Max(row,Left.Height);if(firstRight<row+rows)Copy(read(Right,firstRight-Left.Height,row+rows-firstRight),firstRight-row);return new(Width,rows,pixels);
  void Copy(RenderFrame frame,int targetRow){for(int y=0;y<frame.Height;y++)Array.Copy(frame.Pixels,y*frame.Width*8,pixels,(targetRow+y)*Width*8,frame.Width*8);}
 }
}
