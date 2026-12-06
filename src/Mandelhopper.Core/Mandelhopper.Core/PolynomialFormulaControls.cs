using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record PolynomialFormulaControls(Vector4d? Multiplier = null, Vector4d Addition = default(Vector4d), double DerivativeBlend = 1.0, Vector4d? SquareWeights = null, double ConstantMixX = 0.0, double ConstantMixY = 0.0, bool AbsoluteEnabled = false, bool AbsoluteX = false, bool AbsoluteY = false, bool AbsoluteZ = false, bool AbsoluteW = false, double DerivativeScale = 1.0, double DerivativeOffset = 0.0, FormulaRotationControls? Rotation = null)
{
	public Vector4d EffectiveSquareWeights => SquareWeights ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public FormulaRotationControls EffectiveRotation => Rotation ?? new FormulaRotationControls();

	public Vector4d EffectiveMultiplier(OfficialFormulaKind kind)
	{
		return (Vector4d)(Multiplier ?? (kind switch
		{
			OfficialFormulaKind.HypercomplexV2 => new Vector4d(1.0, 2.0, 2.0, 2.0), 
			OfficialFormulaKind.Quaternion3D => new Vector4d(1.0, 2.0, 2.0, 1.0), 
			_ => new Vector4d(1.0, 2.0, 2.0), 
		}));
	}

	public void Validate(OfficialFormulaKind kind)
	{
		if (!EffectiveMultiplier(kind).IsFinite || !Addition.IsFinite || !EffectiveSquareWeights.IsFinite || new double[5] { DerivativeBlend, ConstantMixX, ConstantMixY, DerivativeScale, DerivativeOffset }.Any((double x) => !double.IsFinite(x)))
		{
			throw new ArgumentException("Polynomial formula parameters must be finite.");
		}
		if (kind == OfficialFormulaKind.Quaternion3D && (EffectiveMultiplier(kind).W != 1.0 || Addition.W != 0.0))
		{
			throw new ArgumentException("Official Quaternion 3D formula multiplier W is 1 and addition W is 0; use Sequence Initial W for a slice.");
		}
		EffectiveRotation.Validate();
		if (EffectiveRotation.Enabled && EffectiveRotation.FourDimensional != (kind != OfficialFormulaKind.Quaternion3D))
		{
			throw new ArgumentException("Quaternion 3D requires Formula Rotation 3D; 4D formulas require Formula Rotation 4D.");
		}
	}
}
