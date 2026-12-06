using System;

namespace Mandelhopper.Core;

public sealed record PerlinLayerControls(PerlinLayerType Type = PerlinLayerType.Surface, bool Enabled = false, int Seed = 12345, int Octaves = 5, Vector4d? Period = null, Vector4d? PositionOffset = null, Vector4d? RotationDegrees = null, double ValueOffset = 0.0, bool Absolute = false, double Intensity = 1.0, bool Invert = false)
{
	public bool? ChannelEnabled {get;init;}
	public double VolumeIntensity {get;init;} = 1.0;
	public bool Active=>Enabled&&(ChannelEnabled??Enabled);
	public PerlinNoiseFieldControls Field => new PerlinNoiseFieldControls(Enabled, Seed, Octaves, Period, PositionOffset, RotationDegrees, ValueOffset, Absolute);

	public PerlinNoiseChannelControls Channel => new PerlinNoiseChannelControls(ChannelEnabled??Enabled, Intensity, Invert);

	public void Validate()
	{
		if (!Enum.IsDefined(Type))
		{
			throw new ArgumentException("Invalid Perlin layer type.");
		}
		Field.Validate();
        if (Type is PerlinLayerType.Transparency or PerlinLayerType.TransparencyAlpha)
        {
            if (!double.IsFinite(Intensity) || Intensity < 0 || Intensity > 1e15 ||
                !double.IsFinite(VolumeIntensity) || VolumeIntensity < 0 || VolumeIntensity > 1e15)
                throw new ArgumentException("Transparency Perlin intensities must be finite in 0..1e15.");
        }
        else Channel.Validate();
	}
}
