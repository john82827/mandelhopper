// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Threading;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

public sealed partial class OpenClMandelbulb
{
    internal const int MaximumScreenSpaceDepthPixels=64*1024*1024;

    internal RenderFrame ScreenSpaceAoRegion(RayCamera camera, AmbientOcclusionControls ao, int width, int height,
        int firstRow, int rows, Func<int,int,RenderFrame> draw, CancellationToken token,
        Action<float[],int,int,int>? readDepthWindow=null)
    {
        if (width < 1 || width > 32768 || height < 1 || height > 32768 || firstRow < 0 ||
            rows < 1 || firstRow > height-rows || (long)width*rows > TiledCapture.MaximumStripPixels)
            throw new ArgumentException("Invalid screen-space AO strip range.");

        // The original filter samples at most width/2 in each direction.
        // Preserve full-frame coordinates and retain only depth for the halo.
        int halo=width/2+2, start=Math.Max(0,firstRow-halo), end=Math.Min(height,firstRow+rows+halo);
        long depthCount=(long)(end-start)*width;
        if (depthCount>MaximumScreenSpaceDepthPixels)
            throw new ArgumentException("Large Image SSAO needs a depth neighborhood of at most 64 million pixels. Reduce output width or use ray AO.");
        int count=width*rows, depthOffset=count*11;
        var inputs=new float[depthOffset+(int)depthCount];
        int stripRows=Math.Min(128,TiledCapture.MaximumStripPixels/width);

        void ReadDepth(RenderFrame frame,int row)
        {
            int offset=depthOffset+(row-start)*width;
            for(int i=0;i<frame.Width*frame.Height;i++)inputs[offset+i]=frame.Pixels[i*8+4];
        }
        void ReadHalo(int from,int to)
        {
            for(int row=from;row<to;row+=stripRows)
            {
                token.ThrowIfCancellationRequested();
                ReadDepth(draw(row,Math.Min(stripRows,to-row)),row);
            }
        }

        RenderFrame center=draw(firstRow,rows);
        float[] surface=center.ScreenSpaceSurface??throw new InvalidOperationException("Screen-space AO surface channel missing.");
        for(int i=0;i<count;i++)
        {
            Array.Copy(center.Pixels,i*8,inputs,i*11,8);
            Array.Copy(surface,i*3,inputs,i*11+8,3);
        }
        if(readDepthWindow is not null)readDepthWindow(inputs,depthOffset,start,end-start);
        else
        {
            ReadDepth(center,firstRow);
            ReadHalo(start,firstRow);
            ReadHalo(firstRow+rows,end);
        }

        var color=ao.EffectiveColor;
        float[] config=[width,end-start,(float)((camera.Top-camera.Bottom)/camera.Near),Math.Max(3,ao.Quality*ao.Quality),
            ao.ScreenSpaceRandom?1:0,(float)ao.Intensity,(float)color.X,(float)color.Y,(float)color.Z,start,height,firstRow,depthOffset];
        float[] result=ExecutePost("mh_window_ssao",inputs,config,count,token,outputStride:11);
        for(int i=0;i<count;i++)Array.Copy(result,i*11,center.Pixels,i*8,3);
        return center with{ScreenSpaceSurface=null};
    }
}
