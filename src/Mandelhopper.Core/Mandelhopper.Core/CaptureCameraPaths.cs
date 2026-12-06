// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
namespace Mandelhopper.Core;

public enum CameraPathAim { PreserveDirection=0, AlongPath=1, Targets=2 }
public enum CameraPathUp { ReferenceUp=0, Transport=1 }

/// <summary>Exact ordered frame samples: no implicit resampling, smoothing or speed change.</summary>
public static class CaptureCameraPaths
{
    // Keep the 0.2.120 binary entry point for existing compiled callers.
    public static RayCamera[] FromPoints(RayCamera basis,IReadOnlyList<Vector4d> points,
        IReadOnlyList<Vector4d>? targets,CameraPathAim aim)
        =>FromPoints(basis,points,targets,aim,CameraPathUp.ReferenceUp,null);

    public static RayCamera[] FromPoints(RayCamera basis, IReadOnlyList<Vector4d> points,
        IReadOnlyList<Vector4d>? targets=null, CameraPathAim aim=CameraPathAim.AlongPath, CameraPathUp upMode=CameraPathUp.ReferenceUp, Vector4d? referenceUp=null)
    {
        basis.Validate();targets??=Array.Empty<Vector4d>();var vertical=referenceUp??new(0,0,1);
        if(upMode==CameraPathUp.ReferenceUp&&(!vertical.IsFinite||vertical.W!=0||!double.IsFinite(vertical.Length)||vertical.Length<=1e-12))throw new ArgumentException("Reference Up must be a finite nonzero XYZ vector.");
        if(upMode==CameraPathUp.ReferenceUp)vertical=vertical.Unit;
        if(points.Count is <1 or >512 || !Enum.IsDefined(aim) || !Enum.IsDefined(upMode) || points.Any(p=>!p.IsFinite||p.W!=0) || targets.Any(p=>!p.IsFinite||p.W!=0))
            throw new ArgumentException("Path requires 1..512 finite XYZ points and a valid aim mode.");
        if(aim==CameraPathAim.Targets && targets.Count!=1 && targets.Count!=points.Count)
            throw new ArgumentException("Targets mode requires one target or exactly one target per position.");
        var result=new RayCamera[points.Count];RayCamera previous=basis;
        for(int i=0;i<points.Count;i++) {
            if(aim==CameraPathAim.PreserveDirection&&upMode==CameraPathUp.Transport) { previous=basis with{Eye=points[i]};result[i]=previous;continue; }
            if(aim==CameraPathAim.AlongPath&&i>0&&(points[i]-points[i-1]).Length<=1e-10) { previous=previous with{Eye=points[i]};result[i]=previous;continue; }
            var forward=basis.Forward;
            if(aim==CameraPathAim.Targets) {
                var delta=targets[targets.Count==1?0:i]-points[i];
                if(delta.Length<=1e-10)throw new ArgumentException($"Frame {i}: target coincides with camera position.");
                forward=delta.Unit;
            } else if(aim==CameraPathAim.AlongPath) {
                // Repeated positions hold orientation, including a repeated final frame.
                forward=previous.Forward;
                if(i==0 || (points[i]-points[i-1]).Length>1e-10) {
                    int next=i+1;while(next<points.Count&&(points[next]-points[i]).Length<=1e-10)next++;
                    if(next<points.Count)forward=(points[next]-points[i]).Unit;
                    else if(i>0) {int back=i-1;while(back>=0&&(points[i]-points[back]).Length<=1e-10)back--;if(back>=0)forward=(points[i]-points[back]).Unit;}
                }
            }
            Vector4d right,up;
            if(upMode==CameraPathUp.ReferenceUp) {
                right=Vector4d.Cross(forward,vertical);
                if(right.Length>1e-8)right=right.Unit;
                else {
                    // At a pole the reference up projects to zero. Retain the last right,
                    // or choose a deterministic perpendicular world axis for the first frame.
                    var reference=i==0?(Math.Abs(forward.X)<.9?new Vector4d(1,0,0):new Vector4d(0,1,0)):previous.Right;
                    right=(reference-forward*Vector4d.Dot(reference,forward)).Unit;
                }
                up=Vector4d.Cross(right,forward).Unit;
            } else {
                up=TransportUp(previous.Forward,forward,previous.Up);
                right=Vector4d.Cross(forward,up).Unit;up=Vector4d.Cross(right,forward).Unit;
            }
            previous=basis with {Eye=points[i],Forward=forward,Up=up,Right=right};previous.Validate();result[i]=previous;
        }
        return result;
    }

    static Vector4d TransportUp(Vector4d from,Vector4d to,Vector4d up)
    {
        var cross=Vector4d.Cross(from,to);double sine=cross.Length,cosine=Math.Clamp(Vector4d.Dot(from,to),-1,1);
        // A half-turn around the old up keeps roll defined even when reversing.
        if(sine<1e-10)return up;
        var axis=cross*(1/sine);
        return up*cosine+Vector4d.Cross(axis,up)*sine+axis*(Vector4d.Dot(axis,up)*(1-cosine));
    }

    public static int FrameIndex(double progress,int count)
    {
        if(!double.IsFinite(progress)||progress<0||progress>1||count is <1 or >512)throw new ArgumentException("Progress must be 0..1 and camera count 1..512.");
        return (int)Math.Round(progress*(count-1),MidpointRounding.AwayFromZero);
    }
}
