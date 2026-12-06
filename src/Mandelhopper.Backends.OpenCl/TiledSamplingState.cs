// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Runtime.InteropServices;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

/// <summary>One bounded strip's continuation between complete sample groups.</summary>
internal sealed class TiledSamplingState
{
    internal RenderFrame? First;
    internal int Samples;
    internal bool Finished;
    internal bool Advance=true;
    internal float[]? Mean,PreviousGroupMean,Noise,FilterNoise,InverseDepth,NormalMean;
    internal byte[]? Stable;
    internal bool[]? Active,Capped;

    internal void Save(string path)
    {
        var first=First??throw new InvalidOperationException("The sampling strip has no complete group.");
        using var file=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None);
        using var writer=new BinaryWriter(file);
        writer.Write(Samples);
        writer.Write(Finished);
        Write(writer,first.Pixels);
        Write(writer,first.SurfaceNormals);
        Write(writer,Mean);
        Write(writer,PreviousGroupMean);
        Write(writer,Noise);
        Write(writer,FilterNoise);
        Write(writer,InverseDepth);
        Write(writer,NormalMean);
        Write(writer,Stable);
        Write(writer,Active);
        Write(writer,Capped);
    }

    internal static TiledSamplingState Load(string path,int width,int rows)
    {
        int pixels=checked(width*rows);
        using var file=File.OpenRead(path);
        using var reader=new BinaryReader(file);
        var state=new TiledSamplingState{Samples=reader.ReadInt32(),Finished=reader.ReadBoolean()};
        var image=Read<float>(reader,pixels*8);
        if(state.Samples<1||state.Samples>65536||image?.Length!=pixels*8)throw new InvalidDataException("Invalid timed sampling strip.");
        state.First=new RenderFrame(width,rows,image){SurfaceNormals=Read<float>(reader,pixels*3)};
        state.Mean=Read<float>(reader,pixels*4);
        state.PreviousGroupMean=Read<float>(reader,pixels*3);
        state.Noise=Read<float>(reader,pixels);
        state.FilterNoise=Read<float>(reader,pixels);
        state.InverseDepth=Read<float>(reader,pixels);
        state.NormalMean=Read<float>(reader,pixels*3);
        state.Stable=Read<byte>(reader,pixels);
        state.Active=Read<bool>(reader,pixels);
        state.Capped=Read<bool>(reader,pixels);
        if(state.Mean?.Length!=pixels*4||state.Noise?.Length!=pixels||state.Stable?.Length!=pixels||
            state.Active?.Length!=pixels||state.Capped?.Length!=pixels)
            throw new InvalidDataException("Timed sampling continuation is missing channels.");
        if(file.Position!=file.Length)throw new InvalidDataException("Unexpected timed sampling data.");
        return state;
    }

    private static void Write<T>(BinaryWriter writer,T[]? values) where T:unmanaged
    {
        writer.Write(values?.Length??-1);
        if(values is not null)writer.Write(MemoryMarshal.AsBytes(values.AsSpan()));
    }

    private static T[]? Read<T>(BinaryReader reader,int maximum) where T:unmanaged
    {
        int count=reader.ReadInt32();
        if(count==-1)return null;
        if(count!=0&&count!=maximum)throw new InvalidDataException("Timed sampling channel dimensions differ.");
        var values=new T[count];
        reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));
        return values;
    }
}
