using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

public sealed class AuxiliaryLightingControls : IEquatable<AuxiliaryLightingControls>
{
	public AuxiliaryLightControls[] Lights { get; init; }
 public RandomLightDistribution? RandomDistribution {get;init;}

	[JsonConstructor]
	public AuxiliaryLightingControls(AuxiliaryLightControls[]? lights = null)
	{
		Lights = lights ?? Array.Empty<AuxiliaryLightControls>();
	}

	public void Validate()
	{
		RandomDistribution?.Validate();
		if (Lights.Length > 99999 || Lights.Length+(RandomDistribution is{Enabled:true} r?r.Count:0)>99999)
		{
			throw new ArgumentException("At most99999 combined auxiliary lights are supported; active lights retain their settings.");
		}
		AuxiliaryLightControls[] lights = Lights;
		for (int i = 0; i < lights.Length; i++)
		{
			lights[i].Validate();
		}
	}

	public bool Equals(AuxiliaryLightingControls? other)
	{
		if (other != null)
		{
			return RandomDistribution==other.RandomDistribution&&Lights.SequenceEqual(other.Lights);
		}
		return false;
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as AuxiliaryLightingControls);
	}

	public override int GetHashCode()
	{
		HashCode hashCode = default(HashCode);
  hashCode.Add(RandomDistribution);
		AuxiliaryLightControls[] lights = Lights;
		foreach (AuxiliaryLightControls value in lights)
		{
			hashCode.Add(value);
		}
		return hashCode.ToHashCode();
	}
}
