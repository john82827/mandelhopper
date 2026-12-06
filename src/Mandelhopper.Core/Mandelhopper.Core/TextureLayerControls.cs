using System;

namespace Mandelhopper.Core;

public sealed record TextureLayerControls(TextureLayerType Type = TextureLayerType.Color, bool Enabled = false, double Amount = 1.0, string Path = "", MaterialTextureMapping Mapping = MaterialTextureMapping.Planar, Vector4d? Center = null, Vector4d? Scale = null, Vector4d? RotationDegrees = null, bool FromBumpmap = false, bool InvertGreen = false)
{
 public double VolumeAmount {get;init;}=1;
	public Vector4d EffectiveCenter => Center ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveScale => Scale ?? new Vector4d(1.0, 1.0, 1.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		if (!double.IsFinite(VolumeAmount)||VolumeAmount<0||VolumeAmount>1e10||!Enum.IsDefined(Type) || !Enum.IsDefined(Mapping) || !double.IsFinite(Amount) || Amount < 0.0 || Amount > 10000000000.0 || !EffectiveCenter.IsFinite || !EffectiveScale.IsFinite || !EffectiveRotationDegrees.IsFinite || EffectiveCenter.W != 0.0 || EffectiveScale.W != 0.0 || EffectiveRotationDegrees.W != 0.0 || EffectiveScale.X < 1E-20 || EffectiveScale.Y < 1E-20 || EffectiveScale.Z < 1E-20 || (Type == TextureLayerType.NormalMap && Amount < 0.0001) || (Type == TextureLayerType.Displacement && Amount < 1E-12))
		{
			throw new ArgumentException("Invalid texture layer settings.");
		}
	}
}
