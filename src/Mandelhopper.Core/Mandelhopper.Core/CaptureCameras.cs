// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
namespace Mandelhopper.Core;

/// <summary>Camera construction only; never changes a Rhino view or field coordinates.</summary>
public static class CaptureCameras
{
    public static RayCamera Create(Vector4d eye, Vector4d target, Vector4d up, double aspect = 16.0 / 9,
        double verticalFovDegrees = 45, bool perspective = true, double orthographicHeight = 4, double near = .1)
    {
        if (!eye.IsFinite || !target.IsFinite || !up.IsFinite || eye.W != 0 || target.W != 0 || up.W != 0 ||
            !double.IsFinite(aspect) || aspect <= 0 || !double.IsFinite(verticalFovDegrees) || verticalFovDegrees <= 0 || verticalFovDegrees >= 179 ||
            !double.IsFinite(orthographicHeight) || orthographicHeight <= 0 || !double.IsFinite(near) || near <= 0)
            throw new ArgumentException("Finite XYZ camera, positive aspect/height/near and vertical FOV in (0,179) required.");
        var forward = (target - eye).Unit;
        if (up.Length <= 1e-12 || Vector4d.Cross(forward, up.Unit).Length <= 1e-8)
            throw new ArgumentException("Up must be nonzero and not parallel to the viewing direction.");
        var right = Vector4d.Cross(forward, up.Unit).Unit;
        var correctedUp = Vector4d.Cross(right, forward).Unit;
        double halfHeight = perspective ? near * Math.Tan(verticalFovDegrees * Math.PI / 360) : orthographicHeight / 2;
        var camera = new RayCamera(eye, forward, correctedUp, right, near, -halfHeight * aspect, halfHeight * aspect, -halfHeight, halfHeight, perspective);
        camera.Validate(); return camera;
    }

    /// <summary>Preserves vertical framing; only horizontal framing follows output aspect.</summary>
    public static RayCamera FitAspect(RayCamera camera, int width, int height)
    {
        camera.Validate();
        if (width < 1 || height < 1 || (long)width * height > 16777216) throw new ArgumentException("Capture size must be positive and at most 16777216 pixels.");
        double center = (camera.Left + camera.RightExtent) / 2, half = (camera.Top - camera.Bottom) * width / height / 2;
        return camera with { Left = center - half, RightExtent = center + half };
    }

    /// <summary>Rotates the full camera basis about a world axis through target using Rodrigues' formula.</summary>
    public static RayCamera[] Orbit(RayCamera camera, Vector4d target, Vector4d axis, int count = 8,
        double startDegrees = 0, double sweepDegrees = 360, bool includeEnd = false)
    {
        camera.Validate();
        if (!target.IsFinite || target.W != 0 || !axis.IsFinite || axis.W != 0 || axis.Length <= 1e-12 ||
            (camera.Eye - target).Length <= 1e-12 || count < 1 || count > 512 || !double.IsFinite(startDegrees) || !double.IsFinite(sweepDegrees))
            throw new ArgumentException("Orbit requires finite target/angles, a nonzero axis/radius and 1..512 frames.");
        var n = axis.Unit;
        Vector4d Rotate(Vector4d v, double a) => v * Math.Cos(a) + Vector4d.Cross(n, v) * Math.Sin(a) + n * (Vector4d.Dot(n, v) * (1 - Math.Cos(a)));
        return Enumerable.Range(0, count).Select(i => {
            double a = (startDegrees + sweepDegrees * (count == 1 ? 0 : (double)i / (includeEnd ? count - 1 : count))) * Math.PI / 180;
            var c = camera with { Eye = target + Rotate(camera.Eye - target, a), Forward = Rotate(camera.Forward, a), Up = Rotate(camera.Up, a), Right = Rotate(camera.Right, a) };
            c.Validate(); return c;
        }).ToArray();
    }
}
