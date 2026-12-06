using System;
using System.Linq;
using Mandelhopper.Orbit;

namespace Mandelhopper.Core;

public sealed record PreviewControls(double DynamicRatio = 0.6, int TargetFps = 30, int SettleMilliseconds = 350, int DynamicSteps = 160, int DynamicIterations = 96, int TileRows = 2, int DynamicBeamSamples = 1, bool DynamicOrbitJacobian = false, bool DynamicFastDelta = false, int NewtonTileRows = 16, int DynamicTreeIterations = 1, int DynamicTreePasses = 4, int JosTileRows = 16, bool DepthComposition = false)
{
    /// <summary>Viewport-only primary MC ceiling;0 retains source. Capture never consumes PreviewControls.</summary>
    public int MaximumPrimarySamples {get;init;}=1;
    /// <summary>Depth Composition 開啟時，視角移動中的畫法（0.3.77-beta.32）：0 = Point Cloud（預設，重投影深度點，可正確遮擋）；
    /// 1 = Image（最新的低解析度影像當背景、不寫深度，Rhino 物件在前；停下後恢復深度合成）。只影響顯示，不影響渲染。</summary>
    public int MovingDisplay {get;init;}=0;
    /// <summary>Preview-only reuse policy. Source=0 is never silently rewritten;
    /// stride1 preserves official shared RNG; cached Fog GI uses its own stream.
    /// Interactive rendering bypasses primary MC and can retain lighting reuse.</summary>
    public static FogControls ResolveFogSampling(FogControls source,CameraEffectsControls? effects,bool moving,int requestedStride)
    {
        if(requestedStride<0||requestedStride>64)throw new ArgumentException("Preview fog stride0(source)..64 required.");
        if(requestedStride==0)return source;
        int stride=!moving&&MonteCarloControls.RequiresFullVolumeLighting(effects,source)?1:requestedStride;
        return source with{LightingSampleStride=stride};
    }

    public CameraEffectsControls ResolveCameraEffects(CameraEffectsControls source){
        if(MaximumPrimarySamples<0||MaximumPrimarySamples>65536)throw new ArgumentException("Preview primary MC maximum must be0(source) or1..65536.");
        if(MaximumPrimarySamples==0||source.MonteCarlo is not{Enabled:true} mc||mc.MaximumSamples<=MaximumPrimarySamples)return source;
        return source with{MonteCarlo=mc with{MaximumSamples=MaximumPrimarySamples,MinimumSamples=Math.Min(mc.MinimumSamples,MaximumPrimarySamples)}};
    }

	public int IntervalMilliseconds => Math.Max(1, (int)Math.Round(1000.0 / (double)TargetFps, MidpointRounding.AwayFromZero));

    public static bool UsesAbsPower2(FieldGraph field) => field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n => n.Program.Steps.OfType<QuadraticBulbMapStep>().Any(s => s.Window.Enabled && s.Kind == QuadraticBulbKind.AbsPower2));

    public double ResolveDynamicDeFactor(FieldGraph field, double settled, bool explicitlyOverridden)
    {
        if(!explicitlyOverridden&&FieldMarchProfile.UsesBoxFoldBulbGradient(field))return settled;
        // This new Hybrid already includes the official 8/sqrt(3) radial bound.
        // Keep the old quadratic safety profile settled, but avoid exhausting
        // moving traversal on the same extra .25 margin. Explicit DE wins.
        bool onlyHybridBound = field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any()
            && field.Root.PostOrder().OfType<OrbitProgramFieldNode>().All(n=>
                n.Program.Steps.OfType<HybridContextStep>().Any(s=>s.Window.Enabled)
                && n.Program.Steps.OfType<HybridRadialBoundStep>().Any(s=>s.Window.Enabled&&!s.Analytic&&s.DEOffset==1&&
                    (s.DEScale==1&&s.CoordinateScale==1&&s.ZFactor==1&&s.BoundOffset==0
                    ||s.DEScale==.6&&s.CoordinateScale==.5&&s.ZFactor==2.9&&s.BoundOffset==1))
                && n.Program.Steps.OfType<QuadraticBulbMapStep>().Any(s=>s.Window.Enabled&&s.Kind==QuadraticBulbKind.Classic));
        if(!explicitlyOverridden&&onlyHybridBound)return Math.Min(settled*4,1);
        // Keep P6 precision confined to settled frames; never change a connected DE override.
        bool abs = UsesAbsPower2(field);
        bool onlyAbs = field.Root.PostOrder().OfType<OrbitProgramFieldNode>().All(n => n.Program.Steps.OfType<QuadraticBulbMapStep>().Any(s => s.Window.Enabled && s.Kind == QuadraticBulbKind.AbsPower2));
        bool onlyDonut = field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any()
            && field.Root.PostOrder().OfType<OrbitProgramFieldNode>().All(n=>n.Program.Steps.OfType<DonutSeedStep>().Any(s=>s.Window.Enabled));
        bool onlyJosV2 = field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any()
            && field.Root.PostOrder().OfType<OrbitProgramFieldNode>().All(n=>n.Program.Steps.OfType<SineSeparationStep>().Any(s=>s.Window.Enabled));
        if(!explicitlyOverridden&&onlyJosV2)return Math.Min(settled*4,.5);
        if(!explicitlyOverridden&&onlyDonut)return Math.Min(settled*2,.25);
        return !explicitlyOverridden && abs && onlyAbs ? Math.Min(settled * 8, .25) : settled;
    }

	public PolynomialDistanceMethod ResolveDynamicPolynomialDistance(PolynomialDistanceMethod settled)=>ResolveDynamicPolynomialDistance(settled,null);
	public PolynomialDistanceMethod ResolveDynamicPolynomialDistance(PolynomialDistanceMethod settled, FieldGraph? field)
	{
		if (settled == PolynomialDistanceMethod.OfficialDelta)
			return DynamicFastDelta ? PolynomialDistanceMethod.FastDelta : field is not null && field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>n.Program.Steps.OfType<Mandelhopper.Orbit.OfficialDistancePolicyStep>().Any(s=>s.Window.Enabled&&s.Delta)) ? PolynomialDistanceMethod.OfficialDelta : PolynomialDistanceMethod.OfficialAnalytic;
		return DynamicOrbitJacobian ? settled : PolynomialDistanceMethod.OfficialAnalytic;
	}

	public void Validate()
	{
		if (MovingDisplay is not (0 or 1)) throw new ArgumentException("Moving Display must be 0 (Point Cloud) or 1 (Image).");
		if (MaximumPrimarySamples<0||MaximumPrimarySamples>65536||!double.IsFinite(DynamicRatio) || DynamicRatio <= 0.0 || DynamicRatio > 1.0 || TargetFps < 1 || TargetFps > 120 || SettleMilliseconds < 0 || SettleMilliseconds > 5000 || DynamicSteps < 1 || DynamicSteps > 100000 || DynamicIterations < 1 || DynamicIterations > 99999 || TileRows < 1 || TileRows > 128 || NewtonTileRows < 1 || NewtonTileRows > 128 || DynamicTreeIterations < 1 || DynamicTreeIterations > 99999 || DynamicTreePasses < 1 || DynamicTreePasses > 256 || JosTileRows < 1 || JosTileRows > 128 || DynamicBeamSamples < 1 || DynamicBeamSamples > 256)
		{
			throw new ArgumentException("Invalid preview settings: ratio (0,1], FPS 1–120, settle 0–5000 ms, positive step/iteration limits, tile rows 1–128, Newton tile rows 1–128, beam samples 1–256, Jos tile rows 1–128, tree iterations 1–99999 and inner passes 1–256.");
		}
	}

	public FogControls ResolveDynamicFog(FogControls fog)
	{
		return fog with
		{
			Basic = fog.Basic with
			{
				CastShadows = false
			},
			Distance = fog.Distance with
			{
				CastShadows = false
			},
			Iteration = fog.EffectiveIteration with
			{
				CastShadows = false
			}
		};
	}

    public FogControls ResolveDynamicFog(FogControls fog, FieldGraph original, FieldGraph limited)
    {
        var result=ResolveDynamicFog(fog);
        // RenderSource normalizes iteration opacity by the packed first-formula N,
        // then squares it. A motion iteration limit must not increase fog density.
        static int Budget(FieldGraph f)=>(f.RepresentativeFormula()??f.LegacyMetadataSource)?.Iteration.MaximumIterations
            ?? f.Root.PostOrder().OfType<OrbitProgramFieldNode>().FirstOrDefault()?.Iteration.MaximumIterations ?? new IterationSettings().MaximumIterations;
        double ratio=(double)Budget(limited)/Budget(original);
        return result.EffectiveIteration.Enabled && ratio!=1 ? result with{Iteration=result.EffectiveIteration with{Opacity=result.EffectiveIteration.Opacity*ratio*ratio}} : result;
    }

	public AmbientOcclusionControls ResolveDynamicAmbientOcclusion(AmbientOcclusionControls ao)
		=> ResolveDynamicAmbientOcclusion(ao, false);

	public AmbientOcclusionControls ResolveDynamicAmbientOcclusion(AmbientOcclusionControls ao, bool limitFastSamples)
	{
		if (limitFastSamples && ao.Enabled && ao.Mode == AmbientOcclusionMode.Fast)
			return ao with { Quality = Math.Min(ao.Quality, 2) };
		if (ao.Mode != AmbientOcclusionMode.MultipleRays)
		{
			return ao;
		}
		return ao with
		{
			Enabled = false
		};
	}
}

