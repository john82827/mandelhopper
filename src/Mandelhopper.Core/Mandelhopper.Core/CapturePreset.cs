// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Core;

/// <summary>Immutable setting references captured on the GH thread; no field or view mutation.</summary>
public sealed record CapturePreset(RenderControls? March = null, BackgroundControls? Background = null,
    FogControls? Fog = null, MaterialControls? Material = null, LightingControls? Lighting = null,
    AmbientOcclusionControls? AmbientOcclusion = null, bool MatchDisplayMode = true,
    EnvironmentControls? Environment = null, AuxiliaryLightingControls? AuxiliaryLights = null,
    RenderEffectsControls? Effects = null, CameraEffectsControls? CameraEffects = null,
    SurfaceTextureControls? Texture = null, ColoringControls? Coloring = null)
{
    /// <summary>The loaded official scene this preset was imported from (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase B).
    /// Not used by the Mandelhopper engine and not serialized. A preset copied with <c>with</c> keeps it, so a consumer
    /// must treat it only as the base table that later parameter patches apply to, never as the current scene.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public OfficialSceneSource? Official { get; init; }
}
