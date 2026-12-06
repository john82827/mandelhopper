using System;

namespace Mandelhopper.Core;

public sealed record RayCamera(Vector4d Eye, Vector4d Forward, Vector4d Up, Vector4d Right, double Near, double Left, double RightExtent, double Bottom, double Top, bool Perspective)
{
	public static RayCamera LookAt(Vector4d eye, Vector4d target, int width, int height, bool perspective = true)
	{
		Vector4d unit = (target - eye).Unit;
		Vector4d unit2 = Vector4d.Cross(unit, new Vector4d(0.0, 0.0, 1.0)).Unit;
		Vector4d unit3 = Vector4d.Cross(unit2, unit).Unit;
		double num = 0.1;
		double num2 = (perspective ? (num * Math.Tan(Math.PI / 8.0)) : 1.8);
		double num3 = num2 * (double)width / (double)height;
		return new RayCamera(eye, unit, unit3, unit2, num, 0.0 - num3, num3, 0.0 - num2, num2, perspective);
	}

	public void Validate()
	{
		if (!Eye.IsFinite || !Forward.IsFinite || !Up.IsFinite || !Right.IsFinite || Eye.W != 0.0 || Forward.W != 0.0 || Up.W != 0.0 || Right.W != 0.0 || !double.IsFinite(Near) || Near <= 0.0 || !double.IsFinite(Left) || !double.IsFinite(RightExtent) || !double.IsFinite(Bottom) || !double.IsFinite(Top) || RightExtent <= Left || Top <= Bottom)
		{
			throw new ArgumentException("Invalid camera frustum.");
		}
		if (Math.Abs(Forward.Length - 1.0) > 1E-06 || Math.Abs(Up.Length - 1.0) > 1E-06 || Math.Abs(Right.Length - 1.0) > 1E-06 || Math.Abs(Vector4d.Dot(Forward, Up)) > 1E-06 || Math.Abs(Vector4d.Dot(Forward, Right)) > 1E-06 || Math.Abs(Vector4d.Dot(Up, Right)) > 1E-06)
		{
			throw new ArgumentException("Camera basis must be orthonormal.");
		}
	}
}
