using System;

namespace Mandelhopper.Core;

public sealed record OfficialFormulaParameters(OfficialFormulaKind Kind, double Scale, double MinimumRadius = 0.5, double FixedRadius = 1.0, Vector4d Offset = default(Vector4d), bool NormalFold = true, bool ReverseFold = false, int OffsetStart = 0, int OffsetStop = 250, double FoldingLimit = 1.0, double FoldingValue = 2.0, Vector4d? BoxFoldColor = null, double InnerSphereColor = 0.2, double OuterSphereColor = 0.2, double RadiusColorFactor = 0.0, PolynomialFormulaControls? Polynomial = null)
{
	public bool IsPolynomial => Kind >= OfficialFormulaKind.Quaternion;

	public PolynomialFormulaControls EffectivePolynomial => Polynomial ?? new PolynomialFormulaControls();

	public Vector4d EffectiveBoxFoldColor => BoxFoldColor ?? new Vector4d(0.03, 0.05, 0.07);

	public double DefaultBailout
	{
		get
		{
			OfficialFormulaKind kind = Kind;
			if ((kind != OfficialFormulaKind.MandelboxFast && kind != OfficialFormulaKind.Mandelbox) || 1 == 0)
			{
				return 10.0;
			}
			return 100.0;
		}
	}

	public bool AddConstantByDefault
	{
		get
		{
			bool flag = IsPolynomial;
			if (!flag)
			{
				OfficialFormulaKind kind = Kind;
				bool flag2 = ((kind == OfficialFormulaKind.MandelboxFast || kind == OfficialFormulaKind.Mandelbox) ? true : false);
				flag = flag2;
			}
			return flag;
		}
	}

	public void Validate()
	{
		if (IsPolynomial)
		{
			EffectivePolynomial.Validate(Kind);
		}
		if (!Enum.IsDefined(Kind) || !double.IsFinite(Scale) || !double.IsFinite(MinimumRadius) || !double.IsFinite(FixedRadius) || MinimumRadius <= 0.0 || FixedRadius <= 0.0 || !Offset.IsFinite || OffsetStart < 0 || OffsetStop < OffsetStart || !double.IsFinite(FoldingLimit) || FoldingLimit <= 0.0 || !double.IsFinite(FoldingValue) || !EffectiveBoxFoldColor.IsFinite || !double.IsFinite(InnerSphereColor) || !double.IsFinite(OuterSphereColor) || !double.IsFinite(RadiusColorFactor))
		{
			throw new ArgumentException("Unsupported formula or invalid scale/radii. Radii must be positive.");
		}
	}
}
