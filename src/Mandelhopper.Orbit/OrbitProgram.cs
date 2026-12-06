// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
namespace Mandelhopper.Orbit;

public sealed record Vec4(double X=0, double Y=0, double Z=0, double W=0);
public sealed record StepGate(bool Enabled=true, int Start=0, int Stop=int.MaxValue)
{
    public void Validate(){if(Start<0||Stop<Start)throw new ArgumentException("Iteration window must be [Start, Stop), Start >= 0.");}
}
public enum DerivativePolicy { MultiplySigned, MultiplyAbsolute, MultiplyAbsolutePlusOne }
public enum Axis { X,Y,Z,W }
public enum QuadraticKind { Products3D, Products4D, WeightedProducts4D, HypercomplexCross4D, Bristorbrot3D, Mandelbar3D }
public enum PolynomialKind { QuaternionSquare3D, HypercomplexSquare4D }
public enum PlaneBulbKind { Mandelbulb2, Mandelbulb3 }
public enum DistanceProfile { Linear, Logarithmic, Ifs, JosKleinian, PseudoKleinian, Custom }
public enum OrbitColorProfile { Default, ABox, Ifs, ABoxEscape }

[JsonDerivedType(typeof(OctopusMapStep),"octopusMapStep")]
[JsonDerivedType(typeof(SignedSeedAddStep),"signedSeedAddStep")]
[JsonDerivedType(typeof(OrbitRatioDerivativeStep),"orbitRatioDerivativeStep")]
[JsonDerivedType(typeof(PairMagnitudeStep),"pairMagnitudeStep")]
[JsonDerivedType(typeof(TreeV2StopStep),"treeV2StopStep")]
[JsonDerivedType(typeof(TreeV2InverseStep),"treeV2InverseStep")]
[JsonDerivedType(typeof(TreeHexScaleStep),"treeHexScaleStep")]
[JsonDerivedType(typeof(TreeV2DistanceStep),"treeV2DistanceStep")]
[JsonDerivedType(typeof(TreeGeometryStep),"treeGeometryStep")]
[JsonDerivedType(typeof(TreeRecurseStep),"treeRecurseStep")]
[JsonDerivedType(typeof(SectorModuloStep),"sectorModuloStep")]
[JsonDerivedType(typeof(ChildSphereInverseStep),"childSphereInverseStep")]
[JsonDerivedType(typeof(TreeRecursionSelectStep),"treeRecursionSelectStep")]
[JsonDerivedType(typeof(TreeBendUpdateStep),"treeBendUpdateStep")]
[JsonDerivedType(typeof(TreeOrbitColorStep),"treeOrbitColorStep")]
[JsonDerivedType(typeof(TreeV4FinishStep),"treeV4FinishStep")]
[JsonDerivedType(typeof(TreeCustomDistanceStep),"treeCustomDistanceStep")]
[JsonDerivedType(typeof(AbsAddConditionalStep),"absAddConditionalStep")]
[JsonDerivedType(typeof(AbsAddMulti4DStep),"absAddMulti4DStep")]
[JsonDerivedType(typeof(AddConstantMod1Step),"addConstantMod1Step")]
[JsonDerivedType(typeof(DiagonalFoldStep),"diagonalFoldStep")]
[JsonDerivedType(typeof(ProductsPreserveWStep),"productsPreserveWStep")]
[JsonDerivedType(typeof(QuaternionMeanScale4Step),"quaternionMeanScale4Step")]
[JsonDerivedType(typeof(SphericalPowerPreserveWStep),"sphericalPowerPreserveWStep")]
[JsonDerivedType(typeof(QuaternionScaleBlendStep),"quaternionScaleBlendStep")]
[JsonDerivedType(typeof(TriplexProductsStep),"triplexProductsStep")]
[JsonDerivedType(typeof(OfficialKernelStep),"officialKernel")]
[JsonDerivedType(typeof(PreparedIfsPlaneFoldStep),"preparedIfsPlane")]
[JsonDerivedType(typeof(BenesiOriginalSquareStep),"imageHybridBenesiOriginalSquare")]
[JsonDerivedType(typeof(SinusoidalAxisOffsetStep),"imageHybridSinusoidalAxisOffset")]
[JsonDerivedType(typeof(CylindricalMapStep),"imageHybridCylindricalMap")]
[JsonDerivedType(typeof(SurfFoldSwitchStep),"imageHybridSurfFoldSwitch")]
[JsonDerivedType(typeof(OfficialDistancePolicyStep),"imageHybridOfficialDistancePolicy")]
[JsonDerivedType(typeof(EntryRadialDerivativeStep),"imageHybridEntryRadialDerivative")]
[JsonDerivedType(typeof(NineHybridHeaderStep),"nineHybridHeader")]
[JsonDerivedType(typeof(NineHybridDescriptorStep),"nineHybridDescriptor")]
[JsonDerivedType(typeof(NineHybridBeginStep),"nineHybridBegin")]
[JsonDerivedType(typeof(NineHybridEndStep),"nineHybridEnd")]
[JsonDerivedType(typeof(OfficialHybridScheduleStep),"officialHybridSchedule")]
[JsonDerivedType(typeof(OfficialHybridSlotBeginStep),"officialHybridSlotBegin")]
[JsonDerivedType(typeof(OfficialHybridSlotEndStep),"officialHybridSlotEnd")]
[JsonDerivedType(typeof(HybridSlotBeginStep),"hybridSlotBegin")]
[JsonDerivedType(typeof(HybridSlotEndStep),"hybridSlotEnd")]
[JsonDerivedType(typeof(HybridContextStep),"hybridContextStep")]
[JsonDerivedType(typeof(HybridSeedAddStep),"hybridSeedAddStep")]
[JsonDerivedType(typeof(HybridSnapshotStep),"hybridSnapshotStep")]
[JsonDerivedType(typeof(HybridColorStep),"hybridColorStep")]
[JsonDerivedType(typeof(CapturedVariableScaleStep),"capturedVariableScaleStep")]
[JsonDerivedType(typeof(HybridRadialBoundStep),"hybridRadialBoundStep")]
[JsonDerivedType(typeof(MultiPolarMapStep),"multiPolarMapStep")]
[JsonDerivedType(typeof(StageRepeatBeginStep),"stageRepeatBeginStep")]
[JsonDerivedType(typeof(StageRepeatEndStep),"stageRepeatEndStep")]
[JsonDerivedType(typeof(AxisResetStep),"axisResetStep")]
[JsonDerivedType(typeof(UnguardedMetricScaleStep),"unguardedMetricScaleStep")]
[JsonDerivedType(typeof(UnguardedRadialOffsetStep),"unguardedRadialOffsetStep")]
[JsonDerivedType(typeof(RestoreSnapshotWStep),"restoreSnapshotWStep")]
[JsonDerivedType(typeof(RotatedAxisFoldStep),"rotatedAxisFoldStep")]
[JsonDerivedType(typeof(TreeMinimumTrapStep),"treeMinimumTrapStep")]
[JsonDerivedType(typeof(NormalizedTrigPowerStep),"normalizedTrigPowerStep")]
[JsonDerivedType(typeof(ShortestSnapshotStep),"shortestSnapshotStep")]
[JsonDerivedType(typeof(QuadrayCaptureStep),"quadrayCaptureStep")]
[JsonDerivedType(typeof(CrossPairSquareStep),"crossPairSquareStep")]
[JsonDerivedType(typeof(PineSquareStep),"pineSquareStep")]
[JsonDerivedType(typeof(BenesiBasisStep),"benesiBasisStep")]
[JsonDerivedType(typeof(MagnitudeScaleStep),"magnitudeScaleStep")]
[JsonDerivedType(typeof(MandelbarSquareStep),"mandelbarSquareStep")]
[JsonDerivedType(typeof(SeedSignOffsetStep),"seedSignOffsetStep")]
[JsonDerivedType(typeof(ConditionalClampFoldStep),"conditionalClampFoldStep")]
[JsonDerivedType(typeof(NearestCellWrapStep),"nearestCellWrapStep")]
[JsonDerivedType(typeof(LpNormScaleStep),"lpNormScaleStep")]
[JsonDerivedType(typeof(TubePlaneDistanceStep),"tubePlaneDistanceStep")]
[JsonDerivedType(typeof(ProductDistanceStep),"productDistanceStep")]
[JsonDerivedType(typeof(RadiusLiftStep),"radiusLiftStep")]
[JsonDerivedType(typeof(DiamondPlaneFoldStep),"diamondPlaneFoldStep")]
[JsonDerivedType(typeof(SignedAxisOffsetStep),"signedAxisOffsetStep")]
[JsonDerivedType(typeof(FoldConditionColorStep),"foldConditionColor")]
[JsonDerivedType(typeof(StrictNearestOffsetStep),"strictNearestOffset")]
[JsonDerivedType(typeof(LatticeSeedStep),"latticeSeed")]
[JsonDerivedType(typeof(LatticeRemainderStep),"latticeRemainder")]
[JsonDerivedType(typeof(LatticeDistanceStep),"latticeDistance")]
[JsonDerivedType(typeof(LatticeRestoreStep),"latticeRestore")]
[JsonDerivedType(typeof(LatticeFinishStep),"latticeFinish")]
[JsonDerivedType(typeof(LegacyCellWrapStep),"legacyCellWrap")]
[JsonDerivedType(typeof(TwoAxisSeparationStep),"twoAxisSeparation")]
[JsonDerivedType(typeof(PlaneDEStep),"planeDE")]
[JsonDerivedType(typeof(CylinderDEStep),"cylinderDE")]
[JsonDerivedType(typeof(PrimitiveDistanceStep),"primitiveDistance")]
[JsonDerivedType(typeof(PositiveReflectStep),"positiveReflect")]
[JsonDerivedType(typeof(PositiveDiagonalStep),"positiveDiagonal")]
[JsonDerivedType(typeof(ComponentPolynomialStep),"componentPolynomial")]
[JsonDerivedType(typeof(SineSeparationStep),"sineSeparation")]
[JsonDerivedType(typeof(FoldDeltaColorStep),"foldDeltaColor")]
[JsonDerivedType(typeof(AsymmetricFoldStep),"asymmetricFold")]
[JsonDerivedType(typeof(CylinderMetricStep),"cylinderMetric")]
[JsonDerivedType(typeof(MetricSphereScaleStep),"metricSphereScale")]
[JsonDerivedType(typeof(SmoothAxisReflectStep),"smoothAxisReflect")]
[JsonDerivedType(typeof(RadiusAxisSeedStep),"radiusAxisSeed")]
[JsonDerivedType(typeof(ScaleRecurrenceStep),"scaleRecurrenceStep")]
[JsonDerivedType(typeof(TetraSeed4DStep),"tetraSeed4DStep")]
[JsonDerivedType(typeof(RationalFoldStep),"rationalFoldStep")]
[JsonDerivedType(typeof(RationalSphereScaleStep),"rationalSphereScaleStep")]
[JsonDerivedType(typeof(PolarFirstStageStep),"polarFirstStageStep")]
[JsonDerivedType(typeof(PolarSecondStageStep),"polarSecondStageStep")]
[JsonDerivedType(typeof(StoredRadialScaleStep),"storedRadialScaleStep")]
[JsonDerivedType(typeof(SurfFoldColorStep),"surfFoldColorStep")]
[JsonDerivedType(typeof(AxisTrigPower4DStep),"axisTrigPower4DStep")]
[JsonDerivedType(typeof(LinearSphereScaleStep),"linearSphereScale")]
[JsonDerivedType(typeof(MatrixEulerRotationStep),"matrixEulerRotation")]
[JsonDerivedType(typeof(QuadraticFoldSmoothStep),"quadraticFoldSmooth")]
[JsonDerivedType(typeof(InvertedCPixelStep),"invertedCPixel")]
[JsonDerivedType(typeof(AccumulatorScaleStep),"accumulatorScale")]
[JsonDerivedType(typeof(AccumulatorUpdateStep),"accumulatorUpdate")]
[JsonDerivedType(typeof(ReciprocalRangeStep),"reciprocalRange")]
[JsonDerivedType(typeof(BiasedSphereScaleStep),"biasedSphereScale")]
[JsonDerivedType(typeof(FoldScaleColorStep),"foldScaleColor")]
[JsonDerivedType(typeof(ClampedReciprocalStep),"clampedReciprocal")]
[JsonDerivedType(typeof(AbsOffsetFoldStep),"absOffsetFoldStep")]
[JsonDerivedType(typeof(RadialScaleStep),"radialScaleStep")]
[JsonDerivedType(typeof(SnapshotColorStep),"snapshotColorStep")]
[JsonDerivedType(typeof(RadiusColorStep),"radiusColorStep")]
[JsonDerivedType(typeof(RestoreFoldSignsStep),"restoreFoldSignsStep")]
[JsonDerivedType(typeof(SymmetricConstantStep),"symmetricConstantStep")]
[JsonDerivedType(typeof(IterationRotationStep),"iterationRotationStep")]
[JsonDerivedType(typeof(SplitConstantStep),"splitConstantStep")]
[JsonDerivedType(typeof(ConditionalAxisBoxStep),"conditionalAxisBoxStep")]
[JsonDerivedType(typeof(VaryScaleUpdateStep),"varyScaleUpdateStep")]
[JsonDerivedType(typeof(StoredScaleStep),"storedScaleStep")]
[JsonDerivedType(typeof(FoldSnapshotStep),"foldSnapshotStep")]
[JsonDerivedType(typeof(PoweredSphereFoldStep),"poweredSphereFoldStep")]
[JsonDerivedType(typeof(SmoothBoxFoldStep),"smoothBoxFoldStep")]
[JsonDerivedType(typeof(SmoothSphereFoldStep),"smoothSphereFoldStep")]
[JsonDerivedType(typeof(DonutSeedStep),"donutSeedStep")]
[JsonDerivedType(typeof(CapturedSeedAddStep),"capturedSeedAddStep")]
[JsonDerivedType(typeof(FoldEventColorStep),"foldEventColorStep")]
[JsonDerivedType(typeof(PlaneRotationGroupStep),"planeRotationGroupStep")]
[JsonDerivedType(typeof(SmoothAbsoluteStep),"smoothAbsoluteStep")]
[JsonDerivedType(typeof(SmoothSortPairStep),"smoothSortPairStep")]
[JsonDerivedType(typeof(OffsetAxisFoldStep),"offsetAxisFoldStep")]
[JsonDerivedType(typeof(AffineOffsetStep),"affineOffsetStep")]
[JsonDerivedType(typeof(ReverseEulerRotationStep),"reverseEulerRotationStep")]
[JsonDerivedType(typeof(EyeCoordinateStep),"eyeCoordinate")]
[JsonDerivedType(typeof(VaryBulbPowerStep),"varyBulbPower")]
[JsonDerivedType(typeof(ReciprocalBlendStep),"reciprocalBlend")]
[JsonDerivedType(typeof(WindowedLogDistanceStep),"windowedLogDistance")]
[JsonDerivedType(typeof(PowerDerivativeStep),"powerDerivative")]
[JsonDerivedType(typeof(BulbCoordinateMapStep),"bulbCoordinateMap")]
[JsonDerivedType(typeof(QuadraticBulbMapStep),"quadraticBulbMap")]
[JsonDerivedType(typeof(AxisPermutationStep),"axisPermutation")]
[JsonDerivedType(typeof(QuadraticWeightsStep),"quadraticWeights")]
[JsonDerivedType(typeof(QuadraticRadiusStep),"quadraticRadius")]
[JsonPolymorphic(TypeDiscriminatorPropertyName="$step")]
[JsonDerivedType(typeof(TranslateStep),"translate")]
[JsonDerivedType(typeof(AbsoluteStep),"absolute")]
[JsonDerivedType(typeof(BoxFoldStep),"boxFold")]
[JsonDerivedType(typeof(TgladFoldStep),"tgladFold")]
[JsonDerivedType(typeof(SphericalFoldStep),"sphericalFold")]
[JsonDerivedType(typeof(ScaleStep),"scale")]
[JsonDerivedType(typeof(MatrixRotationStep),"matrixRotation")]
[JsonDerivedType(typeof(SortPairStep),"sortPair")]
[JsonDerivedType(typeof(TetraPairStep),"tetraPair")]
[JsonDerivedType(typeof(ConditionalOffsetStep),"conditionalOffset")]
[JsonDerivedType(typeof(CPixelStep),"cPixel")]
[JsonDerivedType(typeof(BulbPowerStep),"bulbPower")]
[JsonDerivedType(typeof(PolynomialStep),"polynomial")]
[JsonDerivedType(typeof(PlaneRotationStep),"planeRotation")]
[JsonDerivedType(typeof(DerivativeAffineStep),"derivativeAffine")]
[JsonDerivedType(typeof(RadiusDerivativeStep),"radiusDerivative")]
[JsonDerivedType(typeof(QuadraticStep),"quadratic")]
[JsonDerivedType(typeof(ComponentScaleStep),"componentScale")]
[JsonDerivedType(typeof(ConstantAxisStep),"constantAxis")]
[JsonDerivedType(typeof(EulerRotationStep),"eulerRotation")]
[JsonDerivedType(typeof(NearestVertexStep),"nearestVertex")]
[JsonDerivedType(typeof(ThresholdInversionStep),"thresholdInversion")]
[JsonDerivedType(typeof(ReciprocalInversionStep),"reciprocalInversion")]
[JsonDerivedType(typeof(AxisTranslationStep),"axisTranslation")]
[JsonDerivedType(typeof(PlaneBulbStep),"planeBulb")]
[JsonDerivedType(typeof(AxisScaleStep),"axisScale")]
[JsonDerivedType(typeof(BenesiMapStep),"benesiMap")]
[JsonDerivedType(typeof(RadialDerivativeBoundStep),"radialDerivativeBoundStep")]
[JsonDerivedType(typeof(PreviousLatitudeStep),"previousLatitudeStep")]
[JsonDerivedType(typeof(FeedbackPolarStep),"feedbackPolarStep")]
[JsonDerivedType(typeof(TriplexSquareStep),"triplexSquareStep")]
[JsonDerivedType(typeof(TriplexProductStep),"triplexProductStep")]
[JsonDerivedType(typeof(SnapshotDifferenceStep),"snapshotDifferenceStep")]
[JsonDerivedType(typeof(MagnitudeSortPairStep),"magnitudeSortPairStep")]
[JsonDerivedType(typeof(AlignAxisSignStep),"alignAxisSignStep")]
[JsonDerivedType(typeof(MetricComponentScaleStep),"metricComponentScaleStep")]
[JsonDerivedType(typeof(RadialOffsetStep),"radialOffsetStep")]
[JsonDerivedType(typeof(PreviousOrbitConstantStep),"previousOrbitConstantStep")]
[JsonDerivedType(typeof(PolarPowerSumStep),"polarPowerSumStep")]
[JsonDerivedType(typeof(PowerSumDerivativeStep),"powerSumDerivativeStep")]
[JsonDerivedType(typeof(AngularRadiusStep),"angularRadiusStep")]
[JsonDerivedType(typeof(PolarBasisStep),"polarBasisStep")]
[JsonDerivedType(typeof(SnapshotBlendStep),"snapshotBlendStep")]
[JsonDerivedType(typeof(CachedTrigAxisStep),"cachedTrigAxisStep")]
[JsonDerivedType(typeof(CachedCylinderStep),"cachedCylinderStep")]
[JsonDerivedType(typeof(CachedTrigScaleStep),"cachedTrigScaleStep")]
[JsonDerivedType(typeof(CachedRadialScaleStep),"cachedRadialScaleStep")]
[JsonDerivedType(typeof(SignedAxisInsetStep),"signedAxisInsetStep")]
[JsonDerivedType(typeof(RadiusCaptureStep),"radiusCapture")]
[JsonDerivedType(typeof(AxisMinimumFoldStep),"axisMinimumFold")]
[JsonDerivedType(typeof(PolarCoordinateStep),"polarCoordinateStep")]
[JsonDerivedType(typeof(AxisRemainderStep),"axisRemainderStep")]
[JsonDerivedType(typeof(BristorProductStep),"bristorProductStep")]
[JsonDerivedType(typeof(FoldedPolarPowerStep),"foldedPolarPowerStep")]
[JsonDerivedType(typeof(AxisTrigPowerStep),"axisTrigPowerStep")]
[JsonDerivedType(typeof(SymmetricDifferenceFoldStep),"symmetricDifferenceFoldStep")]
[JsonDerivedType(typeof(XenodreambuiePowerStep),"xenodreambuiePower")]
[JsonDerivedType(typeof(MandelnestMapStep),"mandelnestMap")]
[JsonDerivedType(typeof(MandelnestDerivativeStep),"mandelnestDerivative")]
[JsonDerivedType(typeof(AexionSeedStep),"aexionSeed")]
[JsonDerivedType(typeof(AexionQuadraticStep),"aexionQuadratic")]
[JsonDerivedType(typeof(IfsPlaneFoldStep),"ifsPlaneFold")]
[JsonDerivedType(typeof(IfsOffsetStep),"ifsOffset")]
[JsonDerivedType(typeof(SurfScaleStep),"surfScale")]
[JsonDerivedType(typeof(VariableSphereScaleStep),"variableSphereScale")]
[JsonDerivedType(typeof(SwappedCPixelStep),"swappedCPixel")]
[JsonDerivedType(typeof(NewtonPow3Step),"newtonPow3")]
[JsonDerivedType(typeof(VicsekOffsetStep),"vicsekOffset")]
[JsonDerivedType(typeof(IfsEdgeFoldStep),"ifsEdgeFold")]
[JsonDerivedType(typeof(PeriodicWrapStep),"periodicWrap")]
[JsonDerivedType(typeof(SeparationFoldStep),"separationFold")]
[JsonDerivedType(typeof(JosDistanceStep),"josDistance")]
[JsonDerivedType(typeof(KifsEdgeFoldStep),"kifsEdgeFold")]
[JsonDerivedType(typeof(ScaledClampFoldStep),"scaledClampFold")]
[JsonDerivedType(typeof(MandalayFoldStep),"mandalayFold")]
[JsonDerivedType(typeof(ClampBoxFoldStep),"clampBoxFold")]
[JsonDerivedType(typeof(MinimumRadiusScaleStep),"minimumRadiusScale")]
[JsonDerivedType(typeof(ScatorMetricStep),"scatorMetric")]
[JsonDerivedType(typeof(ScatorPowerStep),"scatorPower")]
[JsonDerivedType(typeof(MetricDistanceStep),"metricDistance")]
[JsonDerivedType(typeof(RepeatBeginStep),"repeatBegin")]
[JsonDerivedType(typeof(RepeatEndStep),"repeatEnd")]
[JsonDerivedType(typeof(SphereTreeStopStep),"sphereTreeStop")]
[JsonDerivedType(typeof(SpherePlaneInverseStep),"spherePlaneInverse")]
[JsonDerivedType(typeof(HexagonalWrapStep),"hexagonalWrap")]
[JsonDerivedType(typeof(KiteFoldStep),"kiteFold")]
[JsonDerivedType(typeof(SphereDistanceStep),"sphereDistance")]
[JsonDerivedType(typeof(QuadrayMinColorStep),"quadrayMinColor")]
[JsonDerivedType(typeof(MaxAxisDistanceStep),"maxAxisDistance")]
[JsonDerivedType(typeof(PermutedCPixelStep),"permutedCPixel")]
[JsonDerivedType(typeof(VicsekColorStep),"vicsekColor")]
[JsonDerivedType(typeof(IterationWeightStep),"iterationWeight")]
[JsonDerivedType(typeof(LogRadiusDistanceStep),"logRadiusDistance")]
[JsonDerivedType(typeof(OrbitCaptureStep),"orbitCapture")]
[JsonDerivedType(typeof(IfsRotationStep),"ifsRotation")]
[JsonDerivedType(typeof(PlanarFoldStep),"planarFoldStep")]
[JsonDerivedType(typeof(MetricSphereFoldStep),"metricSphereFoldStep")]
[JsonDerivedType(typeof(PositiveAxisClampStep),"positiveAxisClampStep")]
[JsonDerivedType(typeof(CornerScaleStep),"cornerScaleStep")]
[JsonDerivedType(typeof(AxisShearStep),"axisShearStep")]
[JsonDerivedType(typeof(IterationAxisOffsetStep),"iterationAxisOffsetStep")]
[JsonDerivedType(typeof(ChebyshevRotationStep),"chebyshevRotationStep")]
[JsonDerivedType(typeof(PolygonPlaneFoldStep),"polygonPlaneFoldStep")]
[JsonDerivedType(typeof(SignedOffsetStep),"signedOffsetStep")]
[JsonDerivedType(typeof(SelectiveOffsetStep),"selectiveOffsetStep")]
[JsonDerivedType(typeof(RemainderOffsetStep),"remainderOffsetStep")]
public abstract record OrbitStep(StepGate? Gate=null)
{
    public StepGate Window => Gate??new();
    public abstract string SourceKey {get;}
}
public sealed record TranslateStep(Vec4 Offset,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_add_constant";}
public sealed record AbsoluteStep(bool X=true,bool Y=true,bool Z=true,bool W=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_sponge";}
public sealed record BoxFoldStep(double Limit=1,double Value=2,Vec4? EventColor=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbox";}
public sealed record TgladFoldStep(Vec4 Limit,bool X=true,bool Y=true,bool Z=true,bool W=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbox_fast";}
// Radius is measured BEFORE translating by Center, exactly as in general Mandelbox.
public sealed record SphericalFoldStep(double MinRadiusSquared=.25,double FixedRadiusSquared=1,Vec4? Center=null,double InnerColor=0,double OuterColor=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbox";}
public sealed record ScaleStep(double Factor,DerivativePolicy Derivative,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_scale / menger_sponge / sierpinski3d";}
// Three explicit matrix rows; W untouched. Euler conventions will be added only from official Matrix33 code.
public sealed record MatrixRotationStep(Vec4 RowX,Vec4 RowY,Vec4 RowZ,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_rotation";}
public sealed record SortPairStep(Axis A,Axis B,double EventColor=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_sponge";}
public sealed record TetraPairStep(Axis A,Axis B,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski3d";}
public sealed record ConditionalOffsetStep(Axis Axis,double Threshold,double Offset,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"menger_sponge";}
public sealed record CPixelStep(Vec4 Multiplier,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"transf_add_cpixel";}
public sealed record BulbPowerStep(double Power=8,double AlphaRadians=0,double BetaRadians=0,bool UseEntryRadius=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbulb";}
public sealed record PolynomialStep(PolynomialKind Kind,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>Kind==PolynomialKind.QuaternionSquare3D?"quaternion":"hypercomplex";}

public sealed record PlaneRotationStep(Axis A,Axis B,double Degrees=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski4d";}
public sealed record DerivativeAffineStep(double Factor=1,double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski4d / analyticDE";}

public sealed record RadiusDerivativeStep(double Power=2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"quaternion3d / quaternion4d / quaternion_cubic4d / hypercomplex_v2";}
public sealed record QuadraticStep(QuadraticKind Kind,Vec4 Weights,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"quaternion3d / quaternion4d / quaternion_cubic4d / hypercomplex_v2";}
public sealed record ComponentScaleStep(Vec4 Multiplier,bool CorrectDE=false,double Blend=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"quaternion3d / quaternion4d";}
public sealed record ConstantAxisStep(Axis Target,Axis Source,double Factor=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"quaternion_cubic4d";}
public sealed record EulerRotationStep(Vec4 Degrees,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"algebra.cpp CRotationMatrix::SetRotation2";}

public sealed record NearestVertexStep(double Scale=2,Vec4? VertexFactors=null,bool UseFactors=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski3d_v2";}
public sealed record ThresholdInversionStep(double MinRadiusSquared=0,double MaxRadiusSquared=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski3d_v2";}
public sealed record ReciprocalInversionStep(double Numerator=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski3d_v4";}

public sealed record AxisTranslationStep(Axis Axis,double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"sierpinski3d_v2 / transf_add_constant";}
public sealed record PlaneBulbStep(PlaneBulbKind Kind=PlaneBulbKind.Mandelbulb2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>Kind==PlaneBulbKind.Mandelbulb2?"mandelbulb2":"mandelbulb3";}
public sealed record AxisScaleStep(Axis Axis,double Factor=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbulb_abs / transf_scale";}
public sealed record BenesiMapStep(Vec4 Offset,bool FixedSign=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"benesi";}
public sealed record XenodreambuiePowerStep(double Power=9,double AlphaRadians=0,double BetaRadians=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"xenodreambuie";}
public sealed record MandelnestMapStep(double Power=9,double Shift=0,double ExponentOffset=1,bool Normalize=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelnest";}
public sealed record MandelnestDerivativeStep(double Power=9,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelnest";}
public sealed record AexionSeedStep(double Addition=-1.3,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"aexion";}
public sealed record AexionQuadraticStep(double DeBlend=1,double DeOffset=1,bool UpdateDe=true,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"aexion";}
public sealed record IfsPlaneFoldStep(Vec4 Direction,double Distance=0,double Intensity=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"kaleidoscopic_ifs";}
public sealed record IfsOffsetStep(Vec4 Offset,double Scale=2,bool MengerMode=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"kaleidoscopic_ifs";}
public sealed record IfsEdgeFoldStep(Vec4 Edge,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"kaleidoscopic_ifs";}
public sealed record SurfScaleStep(double Scale=2,double Vary=0,double MinRadius=.5,double Blend=1,bool Cylindrical=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"amazing_surf";}
public sealed record VariableSphereScaleStep(double Scale=2,double MinRadiusSquared=.25,double DeOffset=0,double Vary=0,double VaryPivot=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"amazing_ifs";}
public sealed record SwappedCPixelStep(Vec4 Multiplier,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"amazing_surf";}
public sealed record NewtonPow3Step(double InputScale=1,double OutputScale=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"newton_pow3";}
public sealed record VicsekOffsetStep(Vec4 Limit,double XScale=1,double XOffset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"vicsek";}

public sealed class OrbitProgram
{
    public IReadOnlyList<OrbitStep> Steps {get;}
    public OrbitProgram(IEnumerable<OrbitStep>? steps=null)=>Steps=new ReadOnlyCollection<OrbitStep>((steps??[]).ToArray());
    [JsonConstructor]
    public OrbitProgram(IReadOnlyList<OrbitStep> steps)=>Steps=new ReadOnlyCollection<OrbitStep>(steps.ToArray());
    public OrbitProgram Append(OrbitStep step)=>new((IEnumerable<OrbitStep>)Steps.Append(step));
}
public sealed record OrbitRecipe(string Name, OrbitProgram Program, DistanceProfile Distance, OrbitColorProfile Color, double Bailout, string Coverage);
public static partial class Recipes
{
    public static OrbitRecipe Mandelbox(double scale=2,double limit=1,double value=2,Vec4? center=null,Vec4? foldColor=null,double innerColor=.2,double outerColor=.2)=>new("Mandelbox",
        new OrbitProgram().Append(new BoxFoldStep(limit,value,foldColor??new(.03,.05,.07))).Append(new SphericalFoldStep(.25,1,center,innerColor,outerColor)).Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolutePlusOne)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.ABox,100,"Unrotated folds; fold rotations and official palette finalization pending.");
    public static OrbitRecipe MandelboxFast(double scale=2)=>new("Mandelbox Fast",new OrbitProgram().Append(new TgladFoldStep(new(1,1,1,1))).Append(new SphericalFoldStep()).Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolutePlusOne)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.Ifs,100,"Main rotation can be appended before Scale; IFS color finalization pending.");
    public static OrbitRecipe Menger(double scale=3,Vec4? swapColor=null)
    {
        var color=swapColor??new();
        return new("Menger",new OrbitProgram().Append(new AbsoluteStep()).Append(new SortPairStep(Axis.X,Axis.Y,color.X)).Append(new SortPairStep(Axis.X,Axis.Z,color.Y)).Append(new SortPairStep(Axis.Y,Axis.Z,color.Z)).Append(new ScaleStep(scale,DerivativePolicy.MultiplySigned)).Append(new TranslateStep(new(-2,-2))).Append(new ConditionalOffsetStep(Axis.Z,1,-2)),DistanceProfile.Ifs,OrbitColorProfile.Ifs,10,"Swap color iteration windows may be set per pair; IFS color finalization pending.");
    }
    public static OrbitRecipe Sierpinski(double scale=2,bool normal=true,bool reverse=false)
    {
        var p=new OrbitProgram();foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new TetraPairStep(pair.Item1,pair.Item2,new(normal)));
        foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new SortPairStep(pair.Item1,pair.Item2,0,new(reverse)));
        return new("Sierpinski3D",p.Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolute)).Append(new TranslateStep(new(-1,-1,-1))),DistanceProfile.Ifs,OrbitColorProfile.Default,10,"Optional rotation and analytic-DE affine override pending.");
    }
    static OrbitRecipe SierpinskiVariant(string name,OrbitProgram p)=>new(name,p,DistanceProfile.Ifs,OrbitColorProfile.Default,10,"Official Sierpinski3D variant; no implicit C Pixel. Shared transforms and DE are editable steps.");
    public static OrbitRecipe SierpinskiV2(double scale=2,Vec4? vertexFactors=null,bool useVertexFactors=false,double minR2=0,double maxR2=1,bool invert=false,bool analytic=false,double deFactor=1,double deOffset=0)
    {
        var p=new OrbitProgram();
        p=p.Append(new TranslateStep(new(),new(false,0,250))).Append(new EulerRotationStep(new(),new(false,0,250)));
        foreach(var axis in new[]{Axis.X,Axis.Y,Axis.Z}){
            p=p.Append(new AxisTranslationStep(axis,0,new(false,0,250))).Append(new AbsoluteStep(axis==Axis.X,axis==Axis.Y,axis==Axis.Z,false,new(false,0,250)));
        }
        p=p.Append(new NearestVertexStep(scale,vertexFactors??new(1,1,1,1),useVertexFactors));
        p=p.Append(new ThresholdInversionStep(minR2,maxR2,new(invert,0,250)));
        p=p.Append(new EulerRotationStep(new(),new(false,0,250)));
        p=p.Append(new DerivativeAffineStep(deFactor,deOffset,new(analytic)));
        return SierpinskiVariant("Sierpinski3D V2",p);
    }
    public static OrbitRecipe SierpinskiV3(double scale=2,Vec4? offset=null,bool reverse=false,bool analytic=false,double deFactor=1,double deOffset=0)
    {
        var p=new OrbitProgram().Append(new TranslateStep(new(),new(false,0,250))).Append(new EulerRotationStep(new(),new(false,0,250)));
        foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new SortPairStep(pair.Item1,pair.Item2));
        p=p.Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolute)).Append(new TranslateStep(offset??new(-1,0,0)));
        p=p.Append(new EulerRotationStep(new(),new(false,0,250)));
        foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new TetraPairStep(pair.Item1,pair.Item2,new(reverse,0,250)));
        return SierpinskiVariant("Sierpinski3D V3",p.Append(new DerivativeAffineStep(deFactor,deOffset,new(analytic))));
    }
    public static OrbitRecipe SierpinskiV4(double scale=2,Vec4? offset=null,bool reverse=false,bool analytic=false,double deFactor=1,double deOffset=0)
    {
        var p=new OrbitProgram().Append(new TranslateStep(new(),new(false,0,250))).Append(new ReciprocalInversionStep(1,new(false,0,250))).Append(new TranslateStep(new(),new(false,0,250))).Append(new ScaleStep(1,DerivativePolicy.MultiplySigned,new(false,0,250)));
        foreach(var axis in new[]{Axis.X,Axis.Y,Axis.Z})p=p.Append(new AbsoluteStep(axis==Axis.X,axis==Axis.Y,axis==Axis.Z,false,new(false,0,250)));
        foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new TetraPairStep(pair.Item1,pair.Item2));
        foreach(var pair in new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z)})p=p.Append(new SortPairStep(pair.Item1,pair.Item2,0,new(reverse,0,250)));
        p=p.Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolute)).Append(new TranslateStep(offset??new(-1,-1,-1),new(true,0,250))).Append(new EulerRotationStep(new(),new(false,0,250)));
        return SierpinskiVariant("Sierpinski3D V4",p.Append(new DerivativeAffineStep(deFactor,deOffset,new(analytic))));
    }
    public static OrbitRecipe Sierpinski4D(double scale=2,Vec4? translation=null,int offsetStart=0,int offsetStop=250,bool rotation=false,Vec4? anglesA=null,Vec4? anglesB=null,int rotationStart=0,int rotationStop=250,bool analytic=false,double deFactor=1,double deOffset=0)
    {
        var p=new OrbitProgram();var pairs=new[]{(Axis.X,Axis.Y),(Axis.X,Axis.Z),(Axis.Y,Axis.Z),(Axis.X,Axis.W),(Axis.Y,Axis.W),(Axis.Z,Axis.W)};
        foreach(var pair in pairs)p=p.Append(new TetraPairStep(pair.Item1,pair.Item2));
        p=p.Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolute)).Append(new TranslateStep(translation??new(-1,-1,-1,-1),new(true,offsetStart,offsetStop)));
        var a=anglesA??new();var b=anglesB??new();var rotations=new[]{(Axis.X,Axis.Y,a.X),(Axis.Y,Axis.Z,a.Y),(Axis.X,Axis.Z,a.Z),(Axis.X,Axis.W,b.X),(Axis.Y,Axis.W,b.Y),(Axis.Z,Axis.W,b.Z)};
        foreach(var plane in rotations)p=p.Append(new PlaneRotationStep(plane.Item1,plane.Item2,plane.Item3,new(rotation,rotationStart,rotationStop)));
        p=p.Append(new DerivativeAffineStep(deFactor,deOffset,new(analytic)));
        return new("Sierpinski4D",p,DistanceProfile.Ifs,OrbitColorProfile.Default,10,"Official six-pair folds, timed translation, six-plane rotation and analytic-DE affine override. Translation equals negative official offset1111.");
    }
    static OrbitProgram Rotation4(OrbitProgram p,bool enabled,Vec4? a,Vec4? b,int start,int stop)
    {
        a??=new();b??=new();foreach(var t in new[]{(Axis.X,Axis.Y,a.X),(Axis.Y,Axis.Z,a.Y),(Axis.X,Axis.Z,a.Z),(Axis.X,Axis.W,b.X),(Axis.Y,Axis.W,b.Y),(Axis.Z,Axis.W,b.Z)})p=p.Append(new PlaneRotationStep(t.Item1,t.Item2,t.Item3,new(enabled,start,stop)));return p;
    }
    static OrbitRecipe LogRecipe(string name,OrbitProgram p)=>new(name,p.Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official polynomial decomposed into independent geometry, DE, transform and constant steps; generic Jacobian remains pending.");
    public static OrbitRecipe Quaternion3D(Vec4? multiplier=null,Vec4? addition=null,double blend=1,bool rotation=false,Vec4? degrees=null)=>LogRecipe("Quaternion3D",new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.Products3D,new(1,1,1,1))).Append(new ComponentScaleStep(multiplier??new(1,2,2,1),true,blend)).Append(new EulerRotationStep(degrees??new(),new(rotation))).Append(new TranslateStep(addition??new())));
    public static OrbitRecipe Quaternion4D(Vec4? multiplier=null,Vec4? addition=null,bool rotation=false,Vec4? a=null,Vec4? b=null,int start=0,int stop=250)=>LogRecipe("Quaternion4D",Rotation4(new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.Products4D,new(1,1,1,1))).Append(new ComponentScaleStep(multiplier??new(1,2,2,0))).Append(new TranslateStep(addition??new())),rotation,a,b,start,stop));
    public static OrbitRecipe QuaternionCubic4D(Vec4? multiplier=null,Vec4? addition=null,Vec4? weights=null,double mixX=0,double mixY=0,int absoluteAxes=0,bool rotation=false,Vec4? a=null,Vec4? b=null,int start=0,int stop=250)=>LogRecipe("QuaternionCubic4D",Rotation4(new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new AbsoluteStep((absoluteAxes&1)!=0,(absoluteAxes&2)!=0,(absoluteAxes&4)!=0,(absoluteAxes&8)!=0)).Append(new QuadraticStep(QuadraticKind.WeightedProducts4D,weights??new(1,1,1,1))).Append(new ConstantAxisStep(Axis.X,Axis.Y,mixX)).Append(new ComponentScaleStep(multiplier??new(1,2,2,0))).Append(new ConstantAxisStep(Axis.Y,Axis.X,mixY)).Append(new TranslateStep(addition??new())),rotation,a,b,start,stop));
    public static OrbitRecipe HypercomplexV2(Vec4? coefficients=null,Vec4? addition=null,bool absolute=false,int absoluteAxes=0,bool rotation=false,Vec4? a=null,Vec4? b=null,int start=0,int stop=250,double deFactor=1,double deOffset=0)=>LogRecipe("HypercomplexV2",Rotation4(new OrbitProgram().Append(new AbsoluteStep((absoluteAxes&1)!=0,(absoluteAxes&2)!=0,(absoluteAxes&4)!=0,(absoluteAxes&8)!=0,new(absolute))).Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.HypercomplexCross4D,coefficients??new(1,2,2,2))).Append(new TranslateStep(addition??new())),rotation,a,b,start,stop).Append(new DerivativeAffineStep(deFactor,deOffset)));
    public static OrbitRecipe MandelbulbAbs(double power=8,double preZScale=1,double postZScale=1,bool absolute=false,int absoluteAxes=0)=>new("Mandelbulb Abs",new OrbitProgram().Append(new AbsoluteStep((absoluteAxes&1)!=0,(absoluteAxes&2)!=0,(absoluteAxes&4)!=0,false,new(absolute))).Append(new AxisScaleStep(Axis.Z,preZScale,new(true,0,250))).Append(new BulbPowerStep(power,0,0,true)).Append(new AxisScaleStep(Axis.Z,postZScale,new(true,0,250))).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Mandelbulb Abs: entry radius is retained across optional absolute and pre/post Z scaling.");
    public static OrbitRecipe MandelbulbPlane2(PlaneBulbKind kind=PlaneBulbKind.Mandelbulb2)=>new("Mandelbulb 2 and 3",new OrbitProgram().Append(new PlaneBulbStep(kind)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Buddhi plane-square modes 2 and 3 share one atomic mapping with a named mode.");
    // Doug Bristor's quadratic 3D product. The additive C pixel is deliberately a separate step,
    // matching Mandelbulber's cpixelEnabledByDefault routing rather than baking it into the formula.
    public static OrbitRecipe Bristorbrot()=>new("Bristorbrot",new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.Bristorbrot3D,new())).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Bristorbrot quadratic product with logarithmic DE and C pixel.");
    public static OrbitRecipe Mandelbar()=>new("Mandelbar",new OrbitProgram().Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.Mandelbar3D,new(1,2,2))).Append(new TranslateStep(new())).Append(new EulerRotationStep(new(),new(false))).Append(new DerivativeAffineStep(1,0,new(false))).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Tricorn coordinate map, optional pre-absolute/rotation/DE correction, and separate C pixel.");
    public static OrbitRecipe Benesi()=>new("Benesi Pwr2",new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new DerivativeAffineStep(1,1)).Append(new BenesiMapStep(new(),false)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,100,"Official Benesi square-root YZ map; the branch sign uses initial C unless Fixed Sign is enabled.");
    public static OrbitRecipe Xenodreambuie()=>new("Xenodreambuie",new OrbitProgram().Append(new XenodreambuiePowerStep()).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official folded polar-power map with explicit C pixel.");
    public static OrbitRecipe Mandelnest()=>new("Mandelnest",new OrbitProgram().Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new MandelnestMapStep()).Append(new TranslateStep(new(),new(false))).Append(new MandelnestDerivativeStep()).Append(new DerivativeAffineStep(1,0,new(false))).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official coordinate-cosine map, entry-radius normalization, optional timed translation, then power derivative and DE tweak.");
    public static OrbitRecipe Aexion()=>new("Aexion",new OrbitProgram().Append(new AexionSeedStep()).Append(new AexionQuadraticStep()),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10000,"Official quadray seed retained across iterations, then Aexion quadratic map and analytic DE.");
    public static OrbitRecipe Mandelbulb(double power=8)=>new("Mandelbulb",new OrbitProgram().Append(new BulbPowerStep(power)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Basic official polynomial; exact r=0 behavior preserved.");
    public static OrbitRecipe KaleidoscopicIfs()
    {
        // Mandelbulber interface.cpp IFSDefaultsDodecahedron: the mutually
        // tilted planes and XYZ offset are a coherent default, unlike three
        // orthogonal zero-distance folds with an X-only offset.
        double phi=(1+Math.Sqrt(5))/2, scale=phi*phi;
        static Vec4 Unit(Vec4 v){double len=Math.Sqrt(v.X*v.X+v.Y*v.Y+v.Z*v.Z);return new(v.X/len,v.Y/len,v.Z/len);}
        var directions=new Vec4[]{Unit(new(scale,1,-phi)),Unit(new(-phi,scale,1)),Unit(new(1,-phi,scale))};
        var p=new OrbitProgram().Append(new AbsoluteStep(true,true,true,false));
        for(int j=0;j<9;j++)p=p.Append(new IfsRotationStep(new(),new(j<3))).Append(new IfsPlaneFoldStep(j<3?directions[j]:new(1,0,0),0,1,new(j<3)));
        p=p.Append(new TranslateStep(new(-1,-1,-1),new(false))).Append(new IfsRotationStep(new(),new(false))).Append(new TranslateStep(new(1,1,1),new(false)))
           .Append(new IfsEdgeFoldStep(new(),new(false))).Append(new ScaleStep(scale,DerivativePolicy.MultiplyAbsolute))
           .Append(new IfsOffsetStep(new(1,1,1),scale));
        return new("Kaleidoscopic IFS",p,DistanceProfile.Ifs,OrbitColorProfile.Ifs,100,"Mandelbulber Dodecahedron defaults; nine editable plane steps, optional rotation/edge fold, and shared scale/offset.");
    }
    public static OrbitRecipe AmazingSurf()=>new("Amazing Surf",new OrbitProgram()
        .Append(new TgladFoldStep(new(1,1),true,true,false,false))
        .Append(new SurfScaleStep())
        .Append(new SwappedCPixelStep(new(1,1,1,1),new(false)))
        .Append(new EulerRotationStep(new()))
        .Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Linear,OrbitColorProfile.Ifs,100,"Official varying-scale Surf fold and default C pixel; optional XY-swapped C pixel is a separate stage.");
    public static OrbitRecipe AmazingIfs()=>new("Amazing IFS",new OrbitProgram()
        .Append(new AbsoluteStep(false,false,false,false,new(false)))
        .Append(new TranslateStep(new()))
        .Append(new TgladFoldStep(new(.5,.5,.5),true,true,false,false))
        .Append(new TranslateStep(new()))
        .Append(new VariableSphereScaleStep())
        .Append(new EulerRotationStep(new())),DistanceProfile.Linear,OrbitColorProfile.Default,100,"Official Amazing IFS core folds and varying spherical scale; optional inversion, polyfold and coloring remain to port.");
    public static OrbitRecipe NewtonPow3()=>new("Newton Pow3",new OrbitProgram()
        .Append(new AbsoluteStep(false,false,false,false,new(false)))
        .Append(new NewtonPow3Step())
        .Append(new TranslateStep(new()))
        .Append(new RadiusDerivativeStep())
        .Append(new DerivativeAffineStep(1,1,new(false))).Append(new LogRadiusDistanceStep(Gate:new(false))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Official Newton reciprocal-cubic map and entry-radius DE; optional shifted logarithmic auxiliary distance is editable inside the native Cluster.");
    public static OrbitRecipe Vicsek()=>new("Vicsek",new OrbitProgram()
        .Append(new OrbitCaptureStep(0,ResetContext:true)).Append(new OrbitCaptureStep(1))
        .Append(new TetraPairStep(Axis.X,Axis.Y,new(false))).Append(new TetraPairStep(Axis.X,Axis.Z,new(false)))
        .Append(new SortPairStep(Axis.X,Axis.Y,Gate:new(false))).Append(new SortPairStep(Axis.X,Axis.Z,Gate:new(false)))
        .Append(new AbsoluteStep(true,false,false,false,new(false)))
        .Append(new ScaleStep(2,DerivativePolicy.MultiplySigned,new(false))).Append(new IfsOffsetStep(new(1,0,0),2,Gate:new(false)))
        .Append(new OrbitCaptureStep(2,Gate:new(false)))
        .Append(new SphericalFoldStep(.25,1,new(),.2,.2,new(false)))
        .Append(new ScaleStep(.8,DerivativePolicy.MultiplyAbsolute,new(false)))
        .Append(new AbsoluteStep(true,true,true,false))
        .Append(new SortPairStep(Axis.X,Axis.Y)).Append(new SortPairStep(Axis.X,Axis.Z)).Append(new SortPairStep(Axis.Y,Axis.Z))
        .Append(new ScaleStep(3,DerivativePolicy.MultiplySigned))
        .Append(new VicsekOffsetStep(new(1,1,1))).Append(new OrbitCaptureStep(1))
        .Append(new PlaneRotationStep(Axis.X,Axis.Y,-45,new(false)))
        .Append(new IterationWeightStep(Gate:new(false))).Append(new DerivativeAffineStep(1,0,new(false)))
        .Append(new VicsekColorStep(Gate:new(false))),DistanceProfile.Ifs,OrbitColorProfile.Ifs,10,"Official Vicsek core fold/offset with optional spherical fold and 45-degree rotation; octo, iteration weighting and both fold-color branches are editable inside the native Cluster.");
}
