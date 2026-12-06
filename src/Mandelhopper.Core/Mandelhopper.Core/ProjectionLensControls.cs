// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Official projection_3d.cl lenses; an image ray model, not a Rhino frustum.</summary>
public sealed record ProjectionLensControls(int Projection=2,double FovDegrees=360){
 public double FovRadians=>FovDegrees*Math.PI/180;
 public void Validate(){if(Projection<1||Projection>3||!double.IsFinite(FovDegrees)||FovDegrees<1e-6||FovDegrees>720)throw new ArgumentException("Native Lens requires official projection1(fisheye),2(equirectangular),3(cut fisheye), FOV1e-6..720degrees.");}
 public static void EnsureCompatibility(CameraEffectsControls? effects,MaterialControls? material=null,LightingControls? lighting=null){if(effects?.Lens is null)return;effects.Lens.Validate();if(effects.EffectiveDepthOfField.Enabled&&effects.MonteCarlo is not{Enabled:true}||effects.EffectiveStereo.Enabled&&!effects.EffectiveStereo.OfficialRays||lighting?.GlobalIllumination is{Enabled:true}&&MaterialControls.NeedsOptics(material))throw new NotSupportedException("Native Lens with post-process DOF, legacy Stereo or GI plus recursive optics needs separate validation. Opaque primary Monte Carlo aperture/GI and AA are supported.");}
 public Vector4d Direction(double x,double y){Validate();double f=FovRadians;if(Projection==2){double a=f*x*.5,b=f*y*.5;return new(Math.Sin(a)*Math.Cos(b),Math.Cos(a)*Math.Cos(b),Math.Sin(b));}double r=Math.Sqrt(x*x+y*y);if(r==0)return new(0,1,0);return new(x/r*Math.Sin(r*f),Math.Cos(r*f),y/r*Math.Sin(r*f));}
 public bool Cut(double x,double y)=>Projection==3&&Math.Sqrt(x*x+y*y)>Math.PI*.5/FovRadians;
 /// <summary>Encode normalized screen/FOV while retaining subpixel frustum shifts for AA.</summary>
 public float[] PackCamera(RayCamera camera,int width,int height){Validate();camera.Validate();double aspect=Projection==2?2:(double)width/height,fov=FovRadians;double cx=(camera.Left+camera.RightExtent)*.5/(camera.RightExtent-camera.Left)*aspect*fov,cy=(camera.Bottom+camera.Top)*.5/(camera.Top-camera.Bottom)*fov;return new[]{1f,(float)(-aspect*fov*.5+cx),(float)(aspect*fov*.5+cx),(float)(-fov*.5+cy),(float)(fov*.5+cy),(float)(Projection+1)};}
}
