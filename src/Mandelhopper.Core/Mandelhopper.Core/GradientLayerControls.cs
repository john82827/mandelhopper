using System;

namespace Mandelhopper.Core;

public sealed record GradientLayerControls(MaterialGradientChannel Type = MaterialGradientChannel.Surface, bool Enabled = true, MaterialGradientControls? Gradient = null, double Speed = 1.0, double PaletteOffset = 0.0, FractalColoringSourceControls? Source = null, ExtraColoringControls? Extra = null)
{
 public bool? ChannelEnabled {get;init;}
	public MaterialGradientControls EffectiveGradient
	{
		get
		{
			if (Gradient != null)
			{
				return new MaterialGradientControls(Type, ChannelEnabled??Enabled, Gradient.Colors, Gradient.Positions);
			}
			return new MaterialGradientControls(Type, ChannelEnabled??Enabled);
		}
	}

	public FractalColoringSourceControls EffectiveSource => Source ?? new FractalColoringSourceControls();

	public ExtraColoringControls EffectiveExtra => Extra ?? new ExtraColoringControls();

	public void Validate()
	{
		if (!Enum.IsDefined(Type) || !double.IsFinite(Speed) || Speed < 0.0 || Speed > 1000000000000000.0 || !double.IsFinite(PaletteOffset) || PaletteOffset < 0.0 || PaletteOffset > 256.0)
		{
			throw new ArgumentException("Invalid gradient layer settings.");
		}
		EffectiveGradient.Validate();
		EffectiveSource.Validate();
		EffectiveExtra.Validate();
	}
}
