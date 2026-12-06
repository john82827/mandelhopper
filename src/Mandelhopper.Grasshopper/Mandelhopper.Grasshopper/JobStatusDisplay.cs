// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Drawing;using System.Drawing.Drawing2D;using System.Linq;using Grasshopper.GUI.Canvas;using Grasshopper.Kernel;using Grasshopper.Kernel.Attributes;using Grasshopper.Kernel.Parameters;
namespace Mandelhopper.Grasshopper;
internal enum JobIcon{Idle,Working,Complete,Failed,Cancelled}
internal sealed class JobStatusAttributes(GH_Component owner,Func<JobIcon> state):GH_ComponentAttributes(owner){
 internal JobIcon Current=>state();
 protected override void Render(GH_Canvas canvas,Graphics g,GH_CanvasChannel channel){base.Render(canvas,g,channel);if(channel!=GH_CanvasChannel.Objects)return;Draw(g,Bounds,state());}
 internal static void Draw(Graphics g,RectangleF bounds,JobIcon state){if(state==JobIcon.Idle)return;var old=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;try{var r=new RectangleF(bounds.Right-17,bounds.Bottom-17,12,12);if(state==JobIcon.Working){using var p=new Pen(Color.FromArgb(245,145,35),2.2f);g.DrawArc(p,r,-70,285);using var b=new SolidBrush(p.Color);g.FillEllipse(b,r.Right-2.5f,r.Top+1,3.5f,3.5f);return;}using var fill=new SolidBrush(state==JobIcon.Complete?Color.FromArgb(46,180,80):state==JobIcon.Failed?Color.FromArgb(205,55,55):Color.Gray);g.FillEllipse(fill,r);using var pen=new Pen(Color.White,2){StartCap=LineCap.Round,EndCap=LineCap.Round};if(state==JobIcon.Complete)g.DrawLines(pen,new[]{new PointF(r.Left+2.5f,r.Top+6.5f),new PointF(r.Left+5,r.Top+9),new PointF(r.Left+10,r.Top+3.5f)});else{g.DrawLine(pen,r.Left+3,r.Top+3,r.Right-3,r.Bottom-3);g.DrawLine(pen,r.Right-3,r.Top+3,r.Left+3,r.Bottom-3);}}finally{g.SmoothingMode=old;}}
}
/// <summary>Compare existing input values/references, never serialize large images/volumes
/// or hash their arrays. Action pulses do not invalidate their own completed result.</summary>
internal sealed class JobInputSnapshot{
 object?[]? previous;static readonly HashSet<string> actions=new(StringComparer.OrdinalIgnoreCase){"Capture","Run","Write","Load","Save","Cancel","Refresh","Restore","Export","Sample","Extract","Mesh","Browse"};
 public bool Changed(GH_Component component){var values=new List<object?>();foreach(var p in component.Params.Input){if(p is Param_Boolean&&actions.Contains(p.Name))continue;values.Add(p.InstanceGuid);foreach(var path in p.VolatileData.Paths)values.Add(path.ToString());foreach(var goo in p.VolatileData.AllData(true)){object? value;try{value=goo?.ScriptVariable();}catch{value=goo;}values.Add(value);}}var next=values.ToArray();bool changed=previous is not null&&!previous.SequenceEqual(next);previous=next;return changed;}
 public void Reset()=>previous=null;
}
