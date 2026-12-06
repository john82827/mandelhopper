// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Core;
namespace Mandelhopper.Backends.OpenCl;

public sealed partial class OpenClMandelbulb
{
    static bool HasOpticalPerlin(MaterialControls? material) =>
        material?.Transmission?.HasPerlin == true ||
        material?.SceneMaterials?.Entries.Any(entry => entry.Material.Transmission?.HasPerlin == true) == true;

    static float[] AppendOpticalPerlin(float[] constants,int graph,TransmissionMaterialControls? transmission)
    {
        int count=(int)Math.Abs(constants[graph]),root=graph+1+(count-1)*96;
        if(constants[root]!=11)throw new InvalidOperationException("Optical Perlin material context missing.");
        constants[root+63]=constants.Length;
        float[] Channel(PerlinLayerControls? layer)
        {
            // Reuse the existing 528-word field/channel representation.
            var packed=PackPerlin(new PerlinNoiseControls(layer?.Field),
                layer is null?Array.Empty<PerlinLayerControls>():new[]{layer with{Type=PerlinLayerType.Surface,Intensity=Math.Max(layer.Intensity,1e-15)}});
            var result=new float[532];
            Array.Copy(packed,result,528);
            result[14]=(float)(layer?.Intensity??1);
            result[528]=(float)(layer?.VolumeIntensity??1);
            return result;
        }
        return constants.Concat(Channel(transmission?.ColorPerlin))
            .Concat(Channel(transmission?.AlphaPerlin)).ToArray();
    }
}
