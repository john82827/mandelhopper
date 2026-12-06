// SPDX-License-Identifier: GPL-3.0-or-later
// Rhino/Mandelhopper camera -> upstream Mandelbulber 2.34 camera (docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md, phase 3).
// The native host applies it with cCameraTarget::SetCameraTargetTop, three-point perspective and
// legacy_coordinate_system off. Upstream three-point rays: normalized screen point
// p = ((x / width - 0.5) * width / height, 0.5 - y / height), direction = (p.x * f, 1, p.y * f) in camera
// space, f = 2 * tan(fov / 2); so the vertical half extent at unit distance is tan(fov / 2) and the
// frustum is always symmetric.
using System;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

public sealed record OfficialKernelCamera(Vector4d Eye, Vector4d Target, Vector4d Top, double VerticalFovDegrees)
{
    /// <summary>Relative tolerance for treating a Rhino frustum as symmetric.</summary>
    public const double SymmetryTolerance = 1e-6;

    /// <summary>出圖（Capture 系列）用：保留參數表的 legacy_coordinate_system（舊格式檔案在原版 2.34 是上下翻轉的影像，ABI 10）。
    /// 預設 false：關掉，讓畫面上方跟著相機的上方向（Rhino 視窗 Preview 要和 Rhino 相機對齊）。</summary>
    public bool KeepLegacyCoordinates { get; init; }

    /// <summary>出圖用的複本（保留 legacy 座標系）。</summary>
    public OfficialKernelCamera ForCapture() => this with { KeepLegacyCoordinates = true };

    internal double[] ToNative() => new[] { Eye.X, Eye.Y, Eye.Z, Target.X, Target.Y, Target.Z, Top.X, Top.Y, Top.Z, VerticalFovDegrees };

    /// <summary>Maps a viewport camera. Returns null with a reason (Traditional Chinese) when the
    /// upstream camera cannot represent it: parallel projection or an off-centre (shifted) frustum.</summary>
    /// <param name="targetDistance">Distance from the eye to the upstream target point (keeps the
    /// document's camera_distance_to_target); must be positive.</param>
    public static OfficialKernelCamera? FromRayCamera(RayCamera camera, double targetDistance, out string? reason)
    {
        ArgumentNullException.ThrowIfNull(camera);
        camera.Validate();
        if (!double.IsFinite(targetDistance) || targetDistance <= 0) throw new ArgumentOutOfRangeException(nameof(targetDistance));
        reason = null;
        if (!camera.Perspective) { reason = "⟦Official camera does not support parallel projection‖原版相機不支援平行投影⟧"; return null; }
        double halfWidth = (camera.RightExtent - camera.Left) * 0.5, halfHeight = (camera.Top - camera.Bottom) * 0.5;
        if (Math.Abs(camera.RightExtent + camera.Left) > SymmetryTolerance * halfWidth * 2 ||
            Math.Abs(camera.Top + camera.Bottom) > SymmetryTolerance * halfHeight * 2)
        {
            reason = "⟦Official camera supports only a symmetric frustum (the Rhino view has a lens shift)‖原版相機只支援對稱視錐（Rhino 視角有鏡頭偏移）⟧";
            return null;
        }
        double fov = 2.0 * Math.Atan(halfHeight / camera.Near) * 180.0 / Math.PI;
        if (!(fov > 0 && fov < 179)) { reason = "⟦Field of view is outside the official range (0–179°)‖視角超出原版支援範圍（0～179 度）⟧"; return null; }
        return new OfficialKernelCamera(camera.Eye, camera.Eye + camera.Forward * targetDistance, camera.Up, fov);
    }

    /// <summary>Maps a viewport camera for a scene document, keeping the document's
    /// camera_distance_to_target (1 when missing) as the target distance.</summary>
    public static OfficialKernelCamera? FromRayCamera(RayCamera camera, FractDocument document, out string? reason)
    {
        double distance = 1;
        if (document.Value("main_parameters", "camera_distance_to_target") is { } d && double.TryParse(d.Replace(',', '.'),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) && parsed > 0 && double.IsFinite(parsed))
            distance = parsed;
        return FromRayCamera(camera, distance, out reason);
    }

    /// <summary>Same as the document overload, reading camera_distance_to_target from the complete table
    /// (upstream's default when the file does not set it).</summary>
    public static OfficialKernelCamera? FromRayCamera(RayCamera camera, OfficialParameterTable table, out string? reason)
    {
        ArgumentNullException.ThrowIfNull(table);
        double distance = 1;
        if (table.Get("main_parameters", "camera_distance_to_target") is { } d && double.TryParse(d.Replace(',', '.'),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double parsed) && parsed > 0 && double.IsFinite(parsed))
            distance = parsed;
        return FromRayCamera(camera, distance, out reason);
    }

    /// <summary>Upstream three-point ray direction for pixel corner (x, y), from the same basis.
    /// Used by tests to check the mapping against hit points the official kernel returns.</summary>
    public static Vector4d ExpectedDirection(RayCamera camera, int width, int height, double x, double y)
    {
        double f = (camera.Top - camera.Bottom) / camera.Near;
        double px = (x / width - 0.5) * width / height, py = 0.5 - y / height;
        return (camera.Forward + camera.Right * (px * f) + camera.Up * (py * f)).Unit;
    }
}
