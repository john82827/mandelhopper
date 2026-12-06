// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;
namespace Mandelhopper.Core;
/// <summary>CPU-only work telemetry. Pixel/sample work is an estimate of effort,
/// not elapsed time or GPU instruction count. It never modifies rendering settings.</summary>
public sealed record RenderWorkUpdate(long Completed,long Total,string Phase);
public static class RenderWorkProgress
{
 static readonly AsyncLocal<Action<RenderWorkUpdate>?> observer=new();
 static readonly AsyncLocal<Plan?> current=new();
 public static IDisposable Observe(Action<RenderWorkUpdate> sink){var before=observer.Value;observer.Value=sink;return new Restore(()=>observer.Value=before);}
 public static IDisposable Begin(long total,string phase="Rendering pixel samples"){
  var before=current.Value;var plan=new Plan(Math.Max(1,total),phase,observer.Value);current.Value=plan;plan.Report();return new Restore(()=>current.Value=before);
 }
 public static void Advance(long amount){var p=current.Value;if(p is null||p.Sink is null)return;p.Done=Math.Min(p.Total,checked(p.Done+Math.Max(0,amount)));p.Report();}
 sealed class Plan(long total,string phase,Action<RenderWorkUpdate>? sink){internal readonly long Total=total;internal long Done;internal readonly Action<RenderWorkUpdate>? Sink=sink;internal void Report(){try{Sink?.Invoke(new(Done,Total,phase));}catch{/* Diagnostic observers must never fail a render. */}}}
 sealed class Restore(Action restore):IDisposable{Action? action=restore;public void Dispose()=>Interlocked.Exchange(ref action,null)?.Invoke();}
}
