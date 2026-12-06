// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

internal static class TiledTimedSampling
{
    internal sealed record View(int Width,int Height,int StripRows,Func<int,int,TiledSamplingState,RenderFrame> Render);

    private sealed record Strip(int ViewIndex,int Row,int Rows,string Path)
    {
        internal bool Finished {get;set;}
    }

    internal static TiledSamplingSpool[] Run(string parent,double seconds,IReadOnlyList<View> views,
        CancellationToken token,Action<double>? progress)
    {
        string folder=Path.Combine(parent,".mandelhopper-timed-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var strips=new List<Strip>();
        var films=new List<TiledSamplingSpool>();
        bool complete=false;
        try
        {
            long totalPixels=0;
            for(int viewIndex=0;viewIndex<views.Count;viewIndex++)
            {
                var view=views[viewIndex];
                for(int row=0;row<view.Height;row+=view.StripRows)
                    strips.Add(new(viewIndex,row,Math.Min(view.StripRows,view.Height-row),Path.Combine(folder,$"{viewIndex}-{row}.film")));
                totalPixels+=(long)view.Width*view.Height;
            }

            // Advance a complete group across every strip and stereo eye before
            // testing the clock. Spectral pairs are kept together by each sampler.
            var timer=Stopwatch.StartNew();
            int active=strips.Count;
            do
            {
                foreach(var strip in strips)
                {
                    token.ThrowIfCancellationRequested();
                    if(strip.Finished)continue;
                    var view=views[strip.ViewIndex];
                    var state=File.Exists(strip.Path)?TiledSamplingState.Load(strip.Path,view.Width,strip.Rows):new();
                    view.Render(strip.Row,strip.Rows,state);
                    state.Save(strip.Path);
                    strip.Finished=state.Finished;
                    if(strip.Finished)active--;
                    progress?.Invoke(.9*Math.Min(timer.Elapsed.TotalSeconds/seconds,1));
                }
            }while(active>0&&timer.Elapsed.TotalSeconds<seconds);

            foreach(var view in views)films.Add(new(parent,view.Width,view.Height,true));
            long written=0;
            foreach(var strip in strips)
            {
                token.ThrowIfCancellationRequested();
                var view=views[strip.ViewIndex];
                var state=TiledSamplingState.Load(strip.Path,view.Width,strip.Rows);
                state.Advance=false;
                films[strip.ViewIndex].Append(strip.Row,view.Render(strip.Row,strip.Rows,state),token);
                written+=(long)view.Width*strip.Rows;
                progress?.Invoke(.9+.1*written/totalPixels);
            }
            complete=true;
            return films.ToArray();
        }
        finally
        {
            if(!complete)foreach(var film in films)film.Dispose();
            foreach(var strip in strips)try{File.Delete(strip.Path);}catch(IOException){}catch(UnauthorizedAccessException){}
            try{Directory.Delete(folder);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
