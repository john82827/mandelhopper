// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
internal sealed record ViewportWorkSnapshot(bool Running,double? Fraction,string Phase,long Completed=0,long Total=0){internal static readonly ViewportWorkSnapshot Idle=new(false,null,"");}
internal interface IViewportWorkSource{ViewportWorkSnapshot ReadWork(Guid viewport);}
internal sealed class ViewportWorkCounter{
 readonly object gate=new();long done,total;string phase="Preparing / GPU initialization";bool external;
 internal void Observe(RenderWorkUpdate value){lock(gate){if(external)return;done=value.Completed;total=value.Total;phase=Mandelhopper.Core.Bilingual.Inline(value.Phase);}}
 internal void Report(long completed,long maximum,string stage){lock(gate){external=true;total=Math.Max(1,maximum);done=Math.Clamp(completed,0,total);phase=Mandelhopper.Core.Bilingual.Inline(stage);}}
 internal ViewportWorkSnapshot Read(bool busy){if(!busy)return ViewportWorkSnapshot.Idle;lock(gate)return new(true,total>0?Math.Clamp((double)done/total*.98,0,.98):null,done>=total&&total>0?"Finishing / publishing":phase,done,total);}
}
public partial class RayMarchPreview:IViewportWorkSource{
 ViewportWorkSnapshot IViewportWorkSource.ReadWork(Guid viewport){if(!removed&&enabled&&!Hidden&&officialActive&&officialSession is not null)return officialSession.ReadWork();if(removed||!enabled||Hidden||field is null)return ViewportWorkSnapshot.Idle;return states.TryGetValue(viewport,out var state)?state.Work.Read(state.Busy&&state.Cancellation?.IsCancellationRequested!=true):ViewportWorkSnapshot.Idle;}
}
public partial class RayMarchCapture:IViewportWorkSource{
 ViewportWorkCounter workProgress=new();
 ViewportWorkSnapshot IViewportWorkSource.ReadWork(Guid viewport)=>workProgress.Read(busy&&!removed&&cancellation?.IsCancellationRequested!=true);
}
