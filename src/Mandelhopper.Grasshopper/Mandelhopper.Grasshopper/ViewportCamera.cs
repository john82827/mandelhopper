using System;
using Mandelhopper.Core;
using Rhino.Display;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

internal static class ViewportCamera
{
	public static RayCamera Read(RhinoViewport viewport, int width, int height)
	{
		if (!viewport.GetFrustum(out var left, out var right, out var bottom, out var top, out var nearDistance, out var _))
		{
			throw new InvalidOperationException("Cannot read viewport frustum.");
		}
		double num = (top - bottom) * (double)width / (double)height * 0.5;
		double num2 = (left + right) * 0.5;
		Point3d cameraLocation = viewport.CameraLocation;
		RayCamera rayCamera = new RayCamera(new Vector4d(cameraLocation.X, cameraLocation.Y, cameraLocation.Z), V(-viewport.CameraZ), V(viewport.CameraY), V(viewport.CameraX), nearDistance, num2 - num, num2 + num, bottom, top, viewport.IsPerspectiveProjection);
		rayCamera.Validate();
		return NormalizePerspective(rayCamera);
		static Vector4d V(Vector3d v)
		{
			return new Vector4d(v.X, v.Y, v.Z);
		}
	}

	// Rhino can change clipping distances on redraw without changing the rays.
	// Canonicalize perspective frusta so that this does not restart motion/settling.
	internal static RayCamera NormalizePerspective(RayCamera camera)
	{
		if (!camera.Perspective) return camera;
		double Slope(double extent) => Math.Round(extent / camera.Near, 12);
		return camera with { Near = 1.0, Left = Slope(camera.Left), RightExtent = Slope(camera.RightExtent), Bottom = Slope(camera.Bottom), Top = Slope(camera.Top) };
	}
	public static double ReadMaximumDistance(RhinoViewport viewport)
	{
		if (!viewport.GetFrustum(out var _, out var _, out var _, out var _, out var _, out var farDistance) || !double.IsFinite(farDistance) || farDistance <= 0.0)
		{
			throw new InvalidOperationException("Cannot read viewport far clipping distance.");
		}
		double num = viewport.CameraLocation.DistanceTo(viewport.CameraTarget);
		double val = Math.Max(100.0, num + 100.0);
		return Math.Max(100.0, Math.Min(farDistance, val));
	}
}
