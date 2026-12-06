// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;
namespace Mandelhopper.Core;
/// <summary>Optional first-pass image delivery; does not change sample values or completion.</summary>
public sealed record RenderTile(int Width,int Height,int FirstRow,int Rows,float[] Pixels);
public static class RenderTileProgress{
 sealed class Observer(Action<RenderTile> sink){internal readonly Action<RenderTile> Sink=sink;internal int Frames;}
 static readonly AsyncLocal<Observer?> observer=new();
 public static IDisposable Observe(Action<RenderTile> sink){var old=observer.Value;observer.Value=new(sink);return new Restore(()=>observer.Value=old);}
 public static int BeginFrame(){var o=observer.Value;return o is null?-1:o.Frames++;}
 public static bool WantsFrame(int frame)=>frame==0&&observer.Value is not null;
 public static void Publish(RenderTile tile){try{observer.Value?.Sink(tile);}catch{/* A preview consumer must not abort rendering. */}}
 sealed class Restore(Action action):IDisposable{Action? value=action;public void Dispose()=>Interlocked.Exchange(ref value,null)?.Invoke();}
}
