// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Mandelhopper.Orbit;
namespace Mandelhopper.Core;

public static class FieldMarchProfile
{
    public static bool UsesBoxFoldBulbGradient(OrbitProgram program)
    {
        int[] codes=[234,216,235,2,4,5,10,236,235,2,4,17,66,25,10,236];
        if(program.Steps.Count!=codes.Length||!InstructionPacking.Pack(program).Where((v,i)=>i%32==0).Select(v=>(int)v).SequenceEqual(codes))return false;
        var q=program.Steps.OfType<QuadraticBulbMapStep>().SingleOrDefault();
        return q is {Kind:QuadraticBulbKind.Classic,Flip:false,Alternate:false,ReversePhase:false,LatitudeMode:0,AzimuthScale:1}
            && InstructionPacking.Pack(program).Where((v,i)=>i%32==0).Select(v=>(int)v).SequenceEqual(codes);
    }
    public static bool UsesBoxFoldBulbGradient(FieldGraph field)=>field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any()
        && field.Root.PostOrder().OfType<OrbitProgramFieldNode>().All(n=>UsesBoxFoldBulbGradient(n.Program));
    // These two factors are from the official 2.34 bundled example scenes, not
    // intrinsic defaults declared by the formula definitions.
    public static RenderControls ForProgram(OrbitProgram program)
    {
        double de = 1.0;
        if(program.Steps.Any(s=>s is OfficialDistancePolicyStep))de=.25;
        if(program.Steps.Any(s=>s is BenesiOriginalSquareStep))de=.5;
        if(program.Steps.Any(s=>s is SinusoidalAxisOffsetStep))de=.6;
        if(program.Steps.Any(s=>s is HybridSlotBeginStep or OfficialHybridScheduleStep or NineHybridHeaderStep))de=.25; // Scoped mixed-formula estimator margin; explicit controls override.
        // A scalar orbit DE is not a conservative spatial bound for this
        // multi-polar Hybrid. Use the official thumbnail scene's margin;
        // this affects traversal only, preserving official orbit math.
        bool bulbQuaternion=program.Steps.Any(x=>x is HybridContextStep)&&program.Steps.Any(x=>x is MultiPolarMapStep);
        if(bulbQuaternion)de=.18197; // Official thumbnail scene DE_factor.
        // Two-phase ABox/Surf Klein needs sufficient primary traversal to reach
        // its distant repeated layers. Raising ray distance did not restore
        // exhausted rays; dynamic budgets and explicit overrides still apply.
        bool phaseKlein=program.Steps.Any(x=>x is HybridContextStep)&&program.Steps.Any(x=>x is CapturedVariableScaleStep);
        bool boxBulbMenger=program.Steps.Any(x=>x is HybridContextStep)&&program.Steps.Any(x=>x is HybridRadialBoundStep);
        if(program.Steps.Any(x=>x is TreeV2StopStep or TreeGeometryStep))de=.25;
        if(program.Steps.Any(x=>x is OctopusMapStep))de=.5;
        // Scoped march margins for quadray/conjugate maps and the official Pine scene factor.
        if(program.Steps.OfType<NormalizedTrigPowerStep>().Any(x=>x.Window.Enabled))de=.5;
        if(program.Steps.OfType<QuadrayCaptureStep>().Any(x=>x.Window.Enabled)||program.Steps.OfType<MandelbarSquareStep>().Any(x=>x.Window.Enabled))de=.25;
        if(program.Steps.OfType<PineSquareStep>().Any(x=>x.Window.Enabled&&!x.ThreeDimensionalRadius))de=Math.Min(de,.301995);
        // The 3-to-4 tetra seed matrix has operator norm 2; the upstream orbit
        // leaves seed DE untouched. Correct only this new Field marcher.
        if(program.Steps.OfType<TetraSeed4DStep>().Any(x=>x.Window.Enabled))de=.5;
        // The upstream thumbnail generator uses DE_factor 0.18197. The saved P6
        // view confirms that unit steps cross the periodic Menger V2 surfaces.
        bool latticeV2=program.Steps.OfType<LatticeSeedStep>().Any(x=>x.Window.Enabled&&!x.SphereCells);
        if(latticeV2)de=.18197;
        bool josPlane=program.Steps.OfType<PlaneDEStep>().Any(x=>x.Window.Enabled);
        if(josPlane)de=program.Steps.OfType<TwoAxisSeparationStep>().Any(x=>x.Window.Enabled&&x.Height==1.933333&&x.Offset==.1&&x.Amplitude==.1)?.641429:.5;
        bool josOriginal=program.Steps.OfType<SeparationFoldStep>().Any(x=>x.Window.Enabled);
        if(josOriginal)de=.316228;
        bool josOriginalNative=josOriginal&&program.Steps.Count==7&&program.Steps[0] is PeriodicWrapStep
            &&program.Steps[1] is SeparationFoldStep&&program.Steps[2] is QuadrayMinColorStep
            &&program.Steps[3] is ReciprocalInversionStep&&program.Steps[4] is ComponentScaleStep{CorrectDE:false}
            &&program.Steps[5] is TranslateStep&&program.Steps[6] is JosDistanceStep
            &&program.Steps.All(x=>x.Window.Enabled&&x.Window.Start==0&&x.Window.Stop==int.MaxValue);
        // Official bundled Mod1/Tetra scene march factors. Orbit math is unchanged.
        if(program.Steps.OfType<AsymmetricFoldStep>().Any(x=>x.Window.Enabled))de=.7;
        if(program.Steps.OfType<ClampedReciprocalStep>().Any(x=>x.Window.Enabled))de=.5;
        // P3 GPU sweep: DE=1 skipped near surfaces; .5 restores them,
        // .25 adds only seven pixels at 192x108. Orbit arithmetic stays official.
        if((program.Steps.OfType<MandalayFoldStep>().Any(x=>x.Window.Enabled)||program.Steps.OfType<KifsEdgeFoldStep>().Any(x=>x.Window.Enabled)))de=.5;
        // Negative scaled PK Mod 7: keep traversal below the reported DE.
        if(program.Steps.OfType<ClampBoxFoldStep>().Any()&&program.Steps.OfType<MinimumRadiusScaleStep>().Any()&&program.Steps.OfType<ScaleStep>().Any(s=>s.Window.Enabled&&s.Factor<0))de=Math.Min(de,.5);
        // The official Pyramid pre-shear leaves orbit DE unchanged. A shear
        // A=I+f*e_axis^T has ||A|| <= 1+||f||. Apply the spatial correction
        // only to the march profile, retaining the official orbit and GH inputs.
        // P4/near-view convergence adds a local 0.85 traversal margin.
        foreach(var shear in program.Steps.OfType<AxisShearStep>().Where(x=>x.Window.Enabled)){
            var f=shear.Factors??new(.5,.5,0);
            double norm=Math.Sqrt(f.X*f.X+f.Y*f.Y+f.Z*f.Z+f.W*f.W);
            if(norm>0)de=Math.Min(de,.85/(1+norm));
        }
        // P6 near-tip convergence: keep this safety margin local to the V2 map.
        bool josV2 = program.Steps.OfType<SineSeparationStep>().Any(x=>x.Window.Enabled);
        if(josV2)de=Math.Min(de,.125);
        bool scator = program.Steps.OfType<ScatorPowerStep>().Any(x=>x.Window.Enabled);
        bool stdR = program.Steps.OfType<MetricDistanceStep>().Any(x=>x.Window.Enabled && x.DistanceModel==1);
        // StdR .03125 is a local GPU-tested march safety factor; .01 is the
        // upstream Custom scene factor. These are not formula DE coefficients.
        if(scator)de=stdR?.03125:.01;
        foreach (var plane in program.Steps.OfType<PlaneBulbStep>().Where(x => x.Window.Enabled))
            de = Math.Min(de, plane.Kind == PlaneBulbKind.Mandelbulb2 ? 0.194984 : 0.158489);
        // Bristorbrot's official scalar logarithmic DE is exact as an orbit
        // derivative but is not a conservative spatial Lipschitz bound around
        // its y/z cross terms. Keep its correction local to this Field profile;
        // an explicitly connected March Settings DE still overrides it.
        if (program.Steps.OfType<QuadraticStep>().Any(x => x.Window.Enabled && x.Kind == QuadraticKind.Bristorbrot3D) || program.Steps.OfType<BristorProductStep>().Any(x=>x.Window.Enabled))
            de = Math.Min(de, 0.5);
        // These orbit maps have valid logarithmic orbit derivatives, but their
        // folded/polar maps can have steep local spatial changes that the scalar
        // DE does not bound conservatively. Shorten only their marcher step;
        // a connected March Settings DE still takes precedence.
        if (program.Steps.OfType<PolarBasisStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<PolarPowerSumStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<FeedbackPolarStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<TriplexSquareStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<PolarCoordinateStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<FoldedPolarPowerStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<AxisTrigPowerStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<AxisTrigPower4DStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<PolarSecondStageStep>().Any(x=>x.Window.Enabled) || program.Steps.OfType<XenodreambuiePowerStep>().Any(x => x.Window.Enabled)
            || program.Steps.OfType<AexionQuadraticStep>().Any(x => x.Window.Enabled))
            de = Math.Min(de, 0.5);
        // Official Kali Multi icon scene uses DE_factor 0.18197. Keep this
        // profile local to its second polar stage; orbit arithmetic is unchanged.
        if(program.Steps.OfType<PolarSecondStageStep>().Any(x=>x.Window.Enabled))de=Math.Min(de,.18197);
        // P5 convergence probes: the official quadratic scalar DE can cross
        // thin surfaces. This factor scales marcher steps, never orbit DE/color.
        // Avoid a Jacobian here: these polar maps can create false pole hits.
        foreach (var map in program.Steps.OfType<QuadraticBulbMapStep>().Where(x => x.Window.Enabled))
            if (map.Kind != QuadraticBulbKind.Polar)
                de = Math.Min(de, 0.25);
        // Scene-derived profiles are confined to these exact Hybrid presets.
        // The raw/user-edited profiles and explicit March overrides stay intact.
        if(boxBulbMenger&&program.Steps.OfType<HybridRadialBoundStep>().Any(s=>s.DEScale==.6&&s.CoordinateScale==.5&&s.ZFactor==2.9&&s.BoundOffset==1))de=.35;
        if(program.Steps.Any(s=>s is HybridContextStep)&&program.Steps.OfType<StageRepeatBeginStep>().Any(s=>s.Count==1&&s.Window.Start==0)&&program.Steps.OfType<ScaleStep>().Any(s=>s.Factor==-2.5)&&program.Steps.OfType<HybridSeedAddStep>().Any(s=>s.Scope==0&&s.Window.Enabled&&s.Window.Stop==1)&&program.Steps.OfType<CPixelStep>().All(s=>!s.Window.Enabled))de=.5;
        // Saved P4: default Donut DE=1 stepped through 5688 foreground pixels.
        // Seed mapping is nonlinear; official orbit DE is retained unchanged.
        // This is a locally validated marcher safety profile, not an upstream coefficient.
        bool donut=program.Steps.OfType<DonutSeedStep>().Any(x=>x.Window.Enabled);
        if(donut)de=Math.Min(de,.125);
        bool absPower2 = program.Steps.OfType<QuadraticBulbMapStep>().Any(x => x.Window.Enabled && x.Kind == QuadraticBulbKind.AbsPower2);
        // P6 near-view convergence needs shorter steps AND sufficient traversal budget.
        if (absPower2) de = Math.Min(de, .03125);
        var active = program.Steps.Where(x => x.Window.Enabled).ToArray();
        bool supported = active.Any(x => x is PolynomialStep or QuadraticStep { Kind: < QuadraticKind.Bristorbrot3D })
            && active.All(x => x is TranslateStep or AbsoluteStep or CPixelStep or PolynomialStep
                or PlaneRotationStep or DerivativeAffineStep or RadiusDerivativeStep or QuadraticStep
                or ComponentScaleStep or ConstantAxisStep or EulerRotationStep)
            && active.OfType<QuadraticStep>().All(x => x.Kind < QuadraticKind.Bristorbrot3D);
        bool scatorJacobian=scator&&stdR&&active.All(x=>x.Window.Start==0&&x.Window.Stop==int.MaxValue)&&active.All(x=>x is ScatorMetricStep or ScatorPowerStep or CPixelStep or TranslateStep or AbsoluteStep or MetricDistanceStep {DistanceModel:1});
        // Spatial Jacobian and escape-aware acceptance replace the old global
        // .03125 shrink. Keep a local .125 safety factor for thin basins.
        if(scatorJacobian)de=.125;
        bool delta = active.OfType<NineHybridHeaderStep>().Any(s=>s.Delta) || active.OfType<OfficialDistancePolicyStep>().Any(s=>s.Delta) || active.OfType<OfficialHybridScheduleStep>().Any(s=>s.Delta) || active.Any(x => x is NewtonPow3Step or ReciprocalBlendStep or OctopusMapStep);
        // Local marching safety factor, established by near/mid/far GPU probes.
        // The upstream six-sample distance itself is unchanged; DE=1 can step
        // across Newton's thin basins. Explicit March Settings still override.
        if (delta) de = Math.Min(de, 0.5);
        bool kleinian4d=program.Steps.Any(x=>x is RadiusLiftStep)&&program.Steps.Any(x=>x is TubePlaneDistanceStep);
        // 0.2.94: scope traversal changes to the five new official scheduled
        // examples. Saved P4/full-resolution and close probes show exhausted
        // 512-step rays for the Box combinations; IFS pole gaps instead need
        // shorter steps. Do not alter the official orbit, global renderer or
        // older Hybrid families. Explicit connected March inputs still win.
        bool officialScheduled = active.Any(s=>s is OfficialHybridScheduleStep);
        bool officialIfs = officialScheduled && active.Any(s=>s is PreparedIfsPlaneFoldStep);
        bool officialQuaternion = officialScheduled && active.Any(s=>s is PolynomialStep {Kind:PolynomialKind.QuaternionSquare3D});
        int officialSteps = !officialScheduled || officialQuaternion ? 0 : delta ? 4096 : 2048;
        if(officialIfs)de=Math.Min(de,.0625);
        // Saved P4 at 1321x725: 512 rays exhausted on the foreground plate.
        // 1024 restores 4797 pixels; 2048 adds none. Keep this budget local
        // to the standalone official Delta recipe, with explicit overrides intact.
        int[] standaloneBoxBulbCodes=[242,216,218,2,4,17,66,25,243,10];
        bool standaloneBoxBulb=active.OfType<OfficialDistancePolicyStep>().Any(s=>s.Delta)
            && InstructionPacking.Pack(program).Where((v,i)=>i%32==0).Select(v=>(int)v).SequenceEqual(standaloneBoxBulbCodes);
        if(standaloneBoxBulb)officialSteps=1024;
        // New V3 image layout: .5 is below the official thumbnail .7 and
        // removes most exhausted moving rays without changing the orbit.
        // Full1321x725 probe versus .125/8192:318 misses, not45232 at512/.25.
        if(ImageHybridPreviewPolicy.IsImage99(program)&&program.Steps.Any(s=>s is QuadraticBulbMapStep)&&program.Steps.Any(s=>s is MatrixEulerRotationStep))de=.5;
        if(ImageHybridPreviewPolicy.IsTransform100(program)){de=.5;officialSteps=1024;} // New official image-scenes only; explicit overrides remain authoritative.
        bool boxBulbGradient=UsesBoxFoldBulbGradient(program);
        if(boxBulbGradient){de=.5;officialSteps=2048;}
        return new RenderControls(Steps: officialSteps>0 ? officialSteps : phaseKlein || boxBulbMenger ? 2048 : kleinian4d ? 2048 : josPlane ? 1024 : latticeV2 ? 2048 : josV2 ? 4096 : josOriginalNative ? 8192 : scator && stdR ? 4096 : absPower2 ? 4096 : donut ? 2048 : 512, DeFactor: de,
            PolynomialDistanceMethod: boxBulbGradient ? PolynomialDistanceMethod.OrbitJacobian : delta ? PolynomialDistanceMethod.OfficialDelta : supported || scatorJacobian ? PolynomialDistanceMethod.OrbitJacobian : PolynomialDistanceMethod.OfficialAnalytic);
    }

    public static RenderControls ForField(FieldGraph field)
    {
        var profiles = field.Root.PostOrder().OfType<OrbitProgramFieldNode>()
            .Select(x => x.MarchDefaults ?? ForProgram(x.Program)).ToArray();
        if (profiles.Length == 0) return new RenderControls();
        bool fieldDetail=field.Root.PostOrder().OfType<FieldThicknessNode>().Any(x=>x.Thickness>0);
        return new RenderControls(
            Steps: Math.Max(fieldDetail?2048:0,profiles.Max(x => x.Steps)),
            Distance: profiles.Any(x => x.Distance == 0) ? 0 : profiles.Max(x => x.Distance),
            Detail: profiles.Max(x => x.Detail),
            DeFactor: fieldDetail ? Math.Min(.25,profiles.Min(x => x.DeFactor)) : profiles.Min(x => x.DeFactor),
            Smoothness: profiles.Min(x => x.Smoothness),
            NormalMethod: profiles.Any(x => x.NormalMethod == SurfaceNormalMethod.FormulaProfile) ? SurfaceNormalMethod.FormulaProfile : profiles[0].NormalMethod,
            PolynomialDistanceMethod: profiles.Any(x => x.PolynomialDistanceMethod == PolynomialDistanceMethod.OfficialDelta) ? PolynomialDistanceMethod.OfficialDelta : profiles.Any(x => x.PolynomialDistanceMethod == PolynomialDistanceMethod.OrbitJacobian) ? PolynomialDistanceMethod.OrbitJacobian : profiles[0].PolynomialDistanceMethod);
    }

    public static RenderControls Resolve(FieldGraph field, RenderControls? overrides)
    {
        var defaults = ForField(field);
        var result = overrides is null ? defaults : overrides.ApplyTo(defaults);
        result.Validate();
        return result;
    }
}
