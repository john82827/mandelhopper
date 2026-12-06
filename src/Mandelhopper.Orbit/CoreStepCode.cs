// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Text.RegularExpressions;
namespace Mandelhopper.Orbit;
public static class CoreStepCode {
public const string StateSource="""
// Scator: keep upstream arithmetic order across separately editable GH steps.
// Contracting the final multiply/add changes chaotic long orbits; scope this
// precision rule to Scator only, leaving other formula kernels unchanged.
#pragma OPENCL FP_CONTRACT OFF
float4 mh_scator_map(float4 z,int imaginary,float4 multiplier){float4 zz=z*z,q=z;if(imaginary){q.x=zz.x-zz.y-zz.z;q.y=z.x*z.y;q.z=z.x*z.z;q*=multiplier;q.x+=zz.y*zz.z/zz.x;q.y*=1.0f-zz.z/zz.x;q.z*=1.0f-zz.y/zz.x;}else{q.x=zz.x+zz.y+zz.z;q.y=z.x*z.y;q.z=z.x*z.z;q*=multiplier;q.x+=zz.y*zz.z/zz.x;q.y*=1.0f+zz.z/zz.x;q.z*=1.0f+zz.y/zz.x;}return q;}
float mh_scator_derivative(float r,float de,float scale,float offset,int standard){return standard?r*de*2.0f*scale+offset:2.0f*r*de*scale+offset;}
#pragma OPENCL FP_CONTRACT ON
typedef struct {float dist,pkRadius,josHeight,josTweak,josMinDE,josSpheres,metric,entryRadius,logDistance,treeHeight,treeZ;float customDistance,scatorCSet,metricMode,phase;int hybridSlot,hybridCounter,hybridSelected;float boxScale,colorTrapMin,latticeDistance;float4 donutSeed,events,snapshots[3],scatorC,entryZ,squareWeights,productWeights;} MhOrbitState;
MhOrbitState mh_orbit_state(){MhOrbitState s={.dist=1000.0f,.colorTrapMin=1000.0f,.pkRadius=1,.josHeight=2,.josTweak=.05f,.josMinDE=1,.josSpheres=1,.phase=1,.squareWeights=(float4)(1),.productWeights=(float4)(2,2,2,1)};return s;}
""";
public static bool Pack(OrbitStep step,float[] d){void V(int k,Vec4 v){d[k]=(float)v.X;d[k+1]=(float)v.Y;d[k+2]=(float)v.Z;d[k+3]=(float)v.W;}switch(step){
case OctopusMapStep t:d[0]=198;V(4,t.Scale??new(.609756,1.077236,1));break;
case SignedSeedAddStep t:d[0]=199;V(4,t.Multiplier??new());d[8]=t.AbsoluteMask;break;
case OrbitRatioDerivativeStep t:d[0]=200;d[4]=(float)t.Scale;d[5]=(float)t.Offset;break;
case PairMagnitudeStep t:d[0]=201;d[4]=t.Mode;V(5,t.Offset??new(1,1,1));V(9,t.Scale??new(4,4,4));V(13,t.Powers??new(8,8,8));V(17,t.Roots??new(.25,.25,.25));break;
case TreeV2StopStep t:d[0]=202;d[4]=(float)t.K;d[5]=(float)t.BufferRadius;d[6]=(float)t.HeightScale;d[7]=t.InsideTest?1:0;d[8]=t.Sqrt3Stretch?1:0;break;
case TreeV2InverseStep t:d[0]=203;d[4]=(float)t.K;d[5]=(float)t.Numerator;d[6]=t.Sqrt3Stretch?1:0;d[7]=(float)t.RotationDivisor;break;
case TreeHexScaleStep t:d[0]=204;d[4]=(float)t.Scale;d[5]=(float)t.HeightScale;d[6]=(float)t.LatticeScale;break;
case TreeV2DistanceStep t:d[0]=205;d[4]=(float)t.K;d[5]=(float)t.DEScale;d[6]=t.Minimum?1:0;V(7,t.ColorWeights??new());d[10]=(float)t.DistanceColorWeight;break;
case TreeGeometryStep t:d[0]=206;d[4]=t.Children;d[5]=(float)t.Order;d[6]=(float)t.MinimumScale;d[7]=(float)t.Bend;d[8]=t.StartRecurse?1:0;break;
case TreeRecurseStep t:d[0]=207;d[4]=t.RecomputeBend?1:0;d[5]=t.Start;d[6]=t.Stop;break;
case SectorModuloStep t:d[0]=208;d[4]=t.Children;break;
case ChildSphereInverseStep t:d[0]=209;d[4]=t.Children;break;
case TreeRecursionSelectStep t:d[0]=210;d[4]=(float)t.PlaneScale;d[5]=(float)t.RadiusOffset;d[6]=t.Start;d[7]=t.Stop;break;
case TreeBendUpdateStep t:d[0]=211;d[4]=(float)t.Scale;d[5]=(float)t.Offset;d[6]=t.Start;d[7]=t.Stop;break;
case TreeOrbitColorStep t:d[0]=212;V(4,t.Weights??new());d[7]=(float)t.RadiusWeight;d[8]=t.Start;d[9]=t.Stop;break;
case TreeV4FinishStep t:d[0]=213;d[4]=(float)t.DEOffset;d[5]=(float)t.SurfaceOffset;d[6]=t.ReplaceColor?1:0;break;
case TreeCustomDistanceStep t:d[0]=214;d[4]=(float)t.Offset;d[5]=t.BoxDistance?1:0;V(6,t.BoxCenter??new());d[10]=t.AbsoluteBox?1:0;d[11]=t.DivideDE?1:0;d[12]=t.Minimum?1:0;d[13]=t.ReplaceColor?1:0;break;
case TreeMinimumTrapStep t:d[0]=215;break;
case NormalizedTrigPowerStep t:d[0]=189;d[4]=(float)t.Power;d[5]=(float)t.Dual;break;
case ShortestSnapshotStep t:d[0]=190;d[4]=t.Slot;break;
case QuadrayCaptureStep t:d[0]=191;d[4]=(float)t.Add;V(5,t.Offset??new());V(9,t.Multiplier??new(1,1,1,1));d[13]=t.AbsoluteAgain?1:0;d[14]=t.KeepOrbit?1:0;d[15]=(float)t.DEScale;break;
case CrossPairSquareStep t:d[0]=192;break;
case PineSquareStep t:d[0]=193;d[4]=t.ThreeDimensionalRadius?1:0;break;
case BenesiBasisStep t:d[0]=194;d[4]=t.Inverse?1:0;break;
case MagnitudeScaleStep t:d[0]=195;V(4,t.Scale??new(2,2,2,1));d[8]=(float)t.DEOffset;break;
case MandelbarSquareStep t:d[0]=196;break;
case SeedSignOffsetStep t:d[0]=197;V(4,t.Offset??new());break;
case ScaleRecurrenceStep t:d[0]=188;d[4]=(float)t.Base;d[5]=(float)t.Vary;d[6]=(float)t.Initial;break;
case TetraSeed4DStep t:d[0]=180;V(4,t.Bias??new());break;
case RationalFoldStep t:d[0]=181;V(4,t.Limits??new(1,1,1));V(8,t.Times??new());V(12,t.Starts??new());V(16,t.Factors??new(1,1,1));d[20]=(float)t.Mask;d[21]=t.Variable?1:0;break;
case RationalSphereScaleStep t:d[0]=182;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=t.MinVary?1:0;d[7]=t.MaxVary?1:0;d[8]=(float)t.MinTime;d[9]=(float)t.MaxTime;d[10]=(float)t.MinStart;d[11]=(float)t.MaxStart;d[12]=(float)t.MinFactor;d[13]=(float)t.MaxFactor;V(14,t.Center??new());break;
case PolarFirstStageStep t:d[0]=183;d[4]=(float)t.Power;d[5]=(float)t.Scale;d[6]=(float)t.Alpha;d[7]=(float)t.Beta;d[8]=(float)t.Order;d[9]=t.Asin?1:0;d[10]=t.Atan2?1:0;d[11]=t.Alternate?1:0;break;
case PolarSecondStageStep t:d[0]=184;d[4]=(float)t.Power;d[5]=(float)t.Scale;d[6]=(float)t.Beta;d[7]=(float)t.Order;d[8]=t.Asin?1:0;d[9]=t.Atan2?1:0;d[10]=t.Alternate?1:0;break;
case StoredRadialScaleStep t:d[0]=185;d[4]=(float)t.Minimum;d[5]=(float)t.DEOffset;d[6]=t.Cylindrical?1:0;d[7]=(float)t.ZWeight;d[8]=(float)t.Start;d[9]=(float)t.Stop;break;
case SurfFoldColorStep t:d[0]=186;V(4,t.Limits??new(1,1,1));V(8,t.Weights??new());break;
case AxisTrigPower4DStep t:d[0]=187;d[4]=(float)t.Power;V(5,t.Shift??new());V(9,t.Dual??new(1,1,1,1));d[13]=(float)t.RadiusScale;d[14]=(float)t.ExponentOffset;d[15]=t.Normalize?1:0;d[16]=(float)t.InverseCosMask;d[17]=(float)t.OutputCosMask;break;
case LinearSphereScaleStep t:d[0]=179;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=(float)t.Slope;V(7,t.Center??new());break;
case MatrixEulerRotationStep t:{d[0]=178;double ax=t.Degrees.X*Math.PI/180,ay=t.Degrees.Y*Math.PI/180,az=t.Degrees.Z*Math.PI/180,cx=Math.Cos(ax),sx=Math.Sin(ax),cy=Math.Cos(ay),sy=Math.Sin(ay),cz=Math.Cos(az),sz=Math.Sin(az);V(4,new(cz*cy,cz*sy*sx-sz*cx,cz*sy*cx+sz*sx));V(8,new(sz*cy,sz*sy*sx+cz*cx,sz*sy*cx-cz*sx));V(12,new(-sy,cy*sx,cy*cx));break;}
case QuadraticFoldSmoothStep t:d[0]=171;V(4,t.Limits);V(8,t.Weights);break;
case InvertedCPixelStep t:d[0]=172;V(4,t.Multiplier);break;
case AccumulatorScaleStep t:d[0]=173;d[4]=(float)t.Base;d[5]=(float)t.DEOffset;d[6]=t.UseAccumulator?1:0;break;
case AccumulatorUpdateStep t:d[0]=174;d[4]=(float)t.Vary;d[5]=(float)t.Pivot;d[6]=t.Replace?1:0;break;
case ReciprocalRangeStep t:d[0]=175;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=(float)t.Inner;d[7]=(float)t.Outer;break;
case BiasedSphereScaleStep t:d[0]=176;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;V(6,t.Bias??new());d[10]=t.Squared?1:0;d[11]=t.Cap?1:0;break;
case FoldScaleColorStep t:d[0]=177;d[4]=t.Mode;V(5,t.Weights??new());d[9]=(float)t.Maximum;d[10]=(float)t.SphereWeight;break;
case LatticeSeedStep t:d[0]=152;d[4]=t.SphereCells?1:0;d[5]=(float)t.DEOffset;break;
case LatticeRemainderStep t:d[0]=153;d[4]=t.SphereCells?1:0;d[5]=(float)t.Period;break;
case LatticeDistanceStep t:d[0]=154;d[4]=t.SphereCells?1:0;d[5]=(float)t.Radius;d[6]=t.SphereCut?1:0;d[7]=(float)t.CutRadius;break;
case LatticeRestoreStep t:d[0]=155;break;
case LatticeFinishStep t:d[0]=156;d[4]=t.Crop?1:0;d[5]=(float)t.Radius;d[6]=(float)t.Scale;d[7]=t.Minimum?1:0;break;
case LegacyCellWrapStep t:d[0]=157;V(4,t.Box??new(1,1,1));d[8]=(float)t.Height;d[9]=t.SkipXY?1:0;break;
case TwoAxisSeparationStep t:d[0]=158;d[4]=(float)t.Height;d[5]=(float)t.Offset;d[6]=(float)t.Width;d[7]=(float)t.Amplitude;break;
case PlaneDEStep t:d[0]=159;d[4]=(float)t.Height;d[5]=(float)t.Offset;d[6]=(float)t.Tweak;d[7]=(float)t.MinimumDE;d[8]=t.Spheres?1:0;break;
case SignedAxisOffsetStep t:d[0]=170;d[4]=(int)t.Axis;d[5]=(float)t.Offset;break;
case ConditionalClampFoldStep t:d[0]=163;V(4,t.Size);break;
case NearestCellWrapStep t:d[0]=164;V(4,t.Period);d[8]=t.Mask;break;
case LpNormScaleStep t:d[0]=165;d[4]=(float)t.Power;d[5]=(float)t.Exponent;d[6]=(float)t.Minimum;d[7]=(float)t.Scale;break;
case TubePlaneDistanceStep t:d[0]=166;d[4]=t.Metric;d[5]=(float)t.Radius;d[6]=(float)t.Offset;d[7]=(float)t.Scale;d[8]=t.Minimum?1:0;break;
case ProductDistanceStep t:d[0]=167;d[4]=(float)t.ProductOffset;d[5]=(float)t.DenominatorOffset;d[6]=t.SquaredDenominator?1:0;d[7]=t.Plane?1:0;d[8]=(float)t.PlaneScale;d[9]=(float)t.PlaneOffset;d[10]=t.Minimum?1:0;d[11]=(float)t.Offset;d[12]=t.PlaneOnly?1:0;break;
case RadiusLiftStep t:d[0]=168;d[4]=(float)t.DEOffset;break;
case DiamondPlaneFoldStep t:d[0]=169;d[4]=(float)t.Offset;d[5]=(float)t.YOffset;d[6]=(float)t.Limit;d[7]=t.ReflectX?1:0;d[8]=t.NegativeY?1:0;break;
case KifsEdgeFoldStep t:d[0]=161;d[4]=(float)t.Size;d[5]=(float)t.Gap;d[6]=(float)t.ZOffset;d[7]=t.SortZ?1:0;d[8]=t.FoldZ?1:0;break;
case ScaledClampFoldStep t:d[0]=162;V(4,t.Size);d[8]=(float)t.Scale;break;
case CylinderDEStep t:d[0]=160;break;
case FoldConditionColorStep t:d[0]=151;d[4]=t.Mode;V(5,t.Weights??new(.7,1.1,1.7,2.3));d[9]=t.Start;d[10]=t.Stop;d[11]=(float)t.XBound;d[12]=(float)t.OtherBound;d[13]=t.Alternate?1:0;break;
case StrictNearestOffsetStep t:d[0]=145;V(4,t.A??new(1,1,1));V(8,t.B??new(1,0,1));V(12,t.C??new(1,1,0));V(16,t.D??new());d[20]=t.Fourth?1:0;break;
case PrimitiveDistanceStep t:d[0]=146;d[4]=t.Metric;d[5]=(float)t.Radius;d[6]=(float)t.Scale;d[7]=t.Minimum?1:0;break;
case PositiveReflectStep t:d[0]=147;d[4]=(int)t.Axis;d[5]=(float)t.Offset;d[6]=t.Negate?1:0;break;
case PositiveDiagonalStep t:d[0]=148;d[4]=(int)t.A;d[5]=(int)t.B;d[6]=(float)t.OffsetA;break;
case ComponentPolynomialStep t:d[0]=149;V(4,t.Constant??new(1,1,1));V(8,t.Linear??new(3,3,3,4));V(12,t.Quadratic??new(-2,-2,-2,-2));break;
case SineSeparationStep t:d[0]=150;d[4]=(float)t.Height;d[5]=(float)t.Offset;d[6]=(float)t.ZOffset;d[7]=(float)t.Width;d[8]=(float)t.Amplitude;break;
case FoldDeltaColorStep t:d[0]=144;V(4,t.Weights??new(.03,.05,.07));d[8]=(float)t.SphereWeight;d[9]=(float)t.Scale;break;
case AsymmetricFoldStep t:d[0]=138;V(4,t.Limits??new(2,2,2));V(8,t.Offset??new());d[12]=t.Mask;break;
case CylinderMetricStep t:d[0]=139;d[4]=(float)t.HalfHeight;d[5]=(float)t.ZWeight;d[6]=(float)t.Power;break;
case MetricSphereScaleStep t:d[0]=140;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=t.Metric;d[7]=(float)t.Power;V(8,t.Center??new());break;
case SmoothAxisReflectStep t:d[0]=141;V(4,t.Limits??new(1,1,1));d[8]=(float)t.Sharpness;d[9]=t.Mask;break;
case RadiusAxisSeedStep t:d[0]=142;d[4]=(int)t.Axis;d[5]=(float)t.Scale;d[6]=(float)t.Offset;break;
case ClampedReciprocalStep t:d[0]=143;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;break;
case RadialDerivativeBoundStep t:d[0]=115;d[4]=(float)t.Power;d[5]=(float)t.Bias;d[6]=t.Mode;break;
case PreviousLatitudeStep t:d[0]=116;d[4]=(float)t.Gain;d[5]=(float)t.Offset;d[6]=t.BlendMode?1:0;d[7]=(float)t.Blend;d[8]=t.Asin?1:0;break;
case FeedbackPolarStep t:d[0]=117;d[4]=(float)t.Power;d[5]=(float)t.LatitudeOffset;d[6]=(float)t.SecondPower;d[7]=t.CosineOutput?1:0;d[8]=t.Additive?1:0;break;
case TriplexSquareStep t:d[0]=118;V(4,t.Multiplier??new(1,2,2));d[8]=(float)t.RadialBase;d[9]=(float)t.RadiusShift;V(10,t.Offset??new());d[14]=t.Reverse?1:0;break;
case TriplexProductStep t:d[0]=119;V(4,t.Constant??new(0,0,1));d[8]=t.FlipZ?1:0;break;
case MagnitudeSortPairStep t:d[0]=123;d[4]=(int)t.A;d[5]=(int)t.B;break;
case AlignAxisSignStep t:d[0]=124;d[4]=(int)t.Reference;d[5]=(int)t.Target;break;
case MetricComponentScaleStep t:d[0]=125;V(4,t.Multiplier??new(1,1,1,1));break;
case RadialOffsetStep t:d[0]=126;d[4]=(float)t.Offset;break;
case PreviousOrbitConstantStep t:d[0]=127;V(4,t.Multiplier??new(1,1,1,1));d[8]=t.Reset;d[9]=t.SaveStart;break;
case PolarPowerSumStep t:d[0]=128;V(4,t.Weights??new(1,1,1,1));d[8]=t.Mask;V(9,t.Angles??new());V(13,t.Scales??new(1,1,1));d[17]=t.Alternate?1:0;break;
case PowerSumDerivativeStep t:d[0]=129;V(4,t.Weights??new(1,1,1,1));d[8]=t.Mask;break;
case AngularRadiusStep t:d[0]=130;V(4,t.Harmonics??new(1,1,1));V(8,t.Powers??new(1,1,1));d[12]=t.PowerMask;d[13]=t.Reciprocal?1:0;d[14]=(float)t.RadiusFactor;d[15]=(float)t.Amplitude;d[16]=t.Swap?1:0;break;
case PolarBasisStep t:d[0]=131;d[4]=(float)t.Power;V(5,t.Angles??new());d[9]=t.Latitude;d[10]=(float)t.Blend;d[11]=t.Output;d[12]=t.SwapAzimuth?1:0;d[13]=t.SwapYZ?1:0;d[14]=t.Stages;d[15]=t.TargetStart;d[16]=t.TargetStop;break;
case SnapshotBlendStep t:d[0]=132;d[4]=t.Slot;V(5,t.Weights??new(1,1,1,1));d[9]=t.Scaled?1:0;break;
case CachedTrigAxisStep t:d[0]=133;d[4]=(int)t.Axis;d[5]=t.Cosine?1:0;break;
case CachedCylinderStep t:d[0]=134;d[4]=t.SineZ?1:0;break;
case CachedTrigScaleStep t:d[0]=135;d[4]=t.Mask;d[5]=t.Cosine?1:0;V(6,t.Weights??new(1,1,1,1));d[10]=t.Blend?1:0;break;
case CachedRadialScaleStep t:d[0]=136;break;
case SignedAxisInsetStep t:d[0]=137;d[4]=t.Mask;V(5,t.Offset??new());break;
case RadiusCaptureStep t:d[0]=121;break;
case AxisMinimumFoldStep t:d[0]=122;d[4]=(int)t.Axis;d[5]=(float)t.Offset;break;
case SnapshotDifferenceStep t:d[0]=120;d[4]=t.Slot;break;
case PolarCoordinateStep t:d[0]=113;d[4]=(float)t.LatitudePower;d[5]=(float)t.AzimuthPower;d[6]=(float)t.RadiusPower;d[7]=(float)t.RadiusScale;V(8,t.Angles??new());d[12]=t.Latitude;d[13]=(float)t.Blend;d[14]=t.QuotientAzimuth?1:0;d[15]=t.Output;d[16]=t.FreezeLatitude?1:0;d[17]=t.PreserveW?1:0;d[18]=t.LatitudeAxis;d[19]=t.AzimuthAxis;d[20]=t.ScaleW?1:0;var mix=t.LatitudeMix??new(1,1,0);d[21]=(float)mix.X;d[22]=(float)mix.Y;d[23]=(float)mix.Z;var start=t.MixStarts??new();var stop=t.MixStops??new(250,250,250);d[24]=(float)start.X;d[25]=(float)start.Y;d[26]=(float)start.Z;d[27]=(float)stop.X;d[28]=(float)stop.Y;d[29]=(float)stop.Z;break;
case AxisRemainderStep t:d[0]=114;d[4]=(int)t.Axis;d[5]=(float)t.Period;break;
case BristorProductStep t:d[0]=109;d[4]=t.FourD?1:0;V(5,t.CrossScale??new(1,1,1,1));d[9]=t.PreAbsMask;d[10]=t.CrossAbsMask;d[11]=t.SignFlags;break;
case FoldedPolarPowerStep t:d[0]=110;d[4]=(float)t.Power;V(5,t.Angles??new());V(9,t.Scales??new(1,1,1));d[13]=t.Latitude;d[14]=t.CosineOutput?1:0;d[15]=t.PhaseMode;d[16]=t.PhaseStart;d[17]=t.PhaseStop;d[18]=(float)t.ExponentOffset;d[19]=(float)t.DEOffset;d[20]=t.RecomputeRadius?1:0;break;
case AxisTrigPowerStep t:d[0]=111;d[4]=(float)t.Power;V(5,t.Shift??new());V(9,t.Dual??new(1,1,1));d[13]=(float)t.RadiusScale;d[14]=(float)t.ExponentOffset;d[15]=t.Normalize?1:0;d[16]=t.InverseCosMask;d[17]=t.OutputCosMask;d[18]=t.AbsMask;break;
case SymmetricDifferenceFoldStep t:d[0]=112;V(4,t.Limits??new());break;
case PlanarFoldStep t:d[0]=107;d[4]=(int)t.Kind;V(5,t.Limits??new(1,1,1));V(9,t.Secondary??new(2,2,2));d[13]=t.Mask;V(14,t.ColorWeights??new());d[18]=t.ColorRule;break;
case MetricSphereFoldStep t:d[0]=108;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;V(6,t.Center??new());d[10]=(float)t.ZWeight;d[11]=(float)t.InnerColor;d[12]=(float)t.OuterColor;break;
case PositiveAxisClampStep t:d[0]=104;d[4]=(int)t.Condition;d[5]=(float)t.Threshold;d[6]=t.Mask;V(7,t.Factors??new(1,1,1,1));break;
case CornerScaleStep t:d[0]=105;d[4]=(float)t.Scale;d[5]=(float)t.Threshold;d[6]=(float)t.Corner;break;
case AxisShearStep t:d[0]=106;d[4]=(int)t.Source;V(5,t.Factors??new(.5,.5,0));break;
case IterationAxisOffsetStep t:d[0]=103;d[4]=(int)t.Axis;var co=t.Coefficients??new();d[5]=(float)co.X;d[6]=(float)co.Y;d[7]=(float)co.Z;break;
case ChebyshevRotationStep t:d[0]=98;d[4]=(float)t.Offset;d[5]=t.Swap?1:0;break;
case PolygonPlaneFoldStep t:d[0]=99;d[4]=(int)t.A;d[5]=(int)t.B;d[6]=t.Sides;d[7]=t.SignAdjust?1:0;break;
case SignedOffsetStep t:d[0]=100;V(4,t.Offset);d[8]=t.CorrectDE?1:0;break;
case SelectiveOffsetStep t:d[0]=101;V(4,t.Offset);d[8]=(float)t.Threshold;break;
case RemainderOffsetStep t:d[0]=102;d[4]=(int)t.Axis;d[5]=(float)t.Period;d[6]=(float)t.Threshold;d[7]=(float)t.Offset;break;
case PeriodicWrapStep t:d[0]=40;V(4,t.Period);V(8,t.Lower);break;
case SeparationFoldStep t:d[0]=41;d[4]=(float)t.Height;d[5]=(float)t.Offset;d[6]=(float)t.Width;break;
case JosDistanceStep t:d[0]=42;d[4]=(float)t.Height;d[5]=(float)t.Tweak;d[6]=(float)t.MinimumDE;d[7]=t.Spheres?1:0;break;
case MandalayFoldStep t:d[0]=43;V(4,t.Size);V(8,t.Gaps);d[12]=t.Sequential?1:0;break;
case ClampBoxFoldStep t:d[0]=44;V(4,t.Size);break;
case MinimumRadiusScaleStep t:d[0]=45;d[4]=(float)t.RadiusSquared;d[5]=(float)t.Tweak;d[6]=(float)t.DistanceRadius;break;
case ScatorMetricStep t:d[0]=46;d[4]=(float)t.Mode;break;
case ScatorPowerStep t:d[0]=47;d[4]=t.Imaginary?1:0;V(5,t.Multiplier??new(1,2,2));break;
case MetricDistanceStep t:d[0]=48;d[4]=(float)t.DEFactor;d[5]=(float)t.DEOffset;d[6]=(float)t.EscapeRadius;d[7]=t.DistanceModel;d[8]=t.VectorDE?1:0;d[9]=(float)t.VectorScale;break;
case RepeatBeginStep t:d[0]=49;d[4]=(float)t.Count;d[5]=t.InheritDE?1:0;break;
case RepeatEndStep t:d[0]=50;break;
case SphereTreeStopStep t:d[0]=51;d[4]=(float)t.Radius;d[5]=(float)t.HeightScale;d[6]=t.InsideTest?1:0;break;
case SpherePlaneInverseStep t:d[0]=52;d[4]=(float)t.Numerator;d[5]=(float)t.RotationDivisor;break;
case HexagonalWrapStep t:d[0]=53;d[4]=(float)t.Scale;d[5]=(float)t.HeightScale;break;
case KiteFoldStep t:d[0]=54;break;
case SphereDistanceStep t:d[0]=55;d[4]=(float)t.DEFactor;d[5]=t.Minimum?1:0;V(6,t.EventColor??new());break;
case QuadrayMinColorStep t:d[0]=56;break;
case MaxAxisDistanceStep t:d[0]=57;break;
case IfsRotationStep t:{d[0]=58;var a=t.Degrees;double x=a.X*Math.PI/180,y=a.Y*Math.PI/180,z=a.Z*Math.PI/180,cx=Math.Cos(x),sx=Math.Sin(x),cy=Math.Cos(y),sy=Math.Sin(y),cz=Math.Cos(z),sz=Math.Sin(z);V(4,new(cx*cy,cx*sy*sz-sx*cz,cx*sy*cz+sx*sz));V(8,new(sx*cy,sx*sy*sz+cx*cz,sx*sy*cz-cx*sz));V(12,new(-sy,cy*sz,cy*cz));d[16]=a.X==0&&a.Y==0&&a.Z==0?0:1;break;}
case OrbitCaptureStep t:d[0]=59;d[4]=t.Slot;d[5]=t.Restore?1:0;d[6]=t.ResetContext?1:0;break;
case LogRadiusDistanceStep t:d[0]=60;d[4]=(float)t.Offset;d[5]=t.Minimum?1:0;d[6]=t.UseForRendering?1:0;break;
case IterationWeightStep t:d[0]=61;d[4]=(float)t.Scale;d[5]=t.IterationA;d[6]=t.IterationB;d[7]=(float)t.WeightA;d[8]=(float)t.WeightB;break;
case VicsekColorStep t:d[0]=62;d[4]=t.Scaled?1:0;V(5,t.Weights??new(1,1,1));V(9,t.Bias??new(1,1,1));d[13]=(float)t.Inner;d[14]=(float)t.MinimumRadius;d[15]=(float)t.MaximumRadius;d[16]=(float)t.Outer;break;
case PermutedCPixelStep t:d[0]=63;d[4]=t.Order;d[5]=t.Alternate?1:0;V(6,t.Multiplier??new(1,1,1,1));break;
case PowerDerivativeStep t:d[0]=64;d[4]=(float)t.Power;d[5]=(float)t.ExponentOffset;d[6]=(float)t.Scale;d[7]=(float)t.Offset;d[8]=t.PolynomialRadius?1:0;d[9]=t.PreserveRadius?1:0;d[10]=t.AbsolutePower?1:0;break;
case BulbCoordinateMapStep t:{d[0]=65;d[4]=(int)t.Kind;d[5]=(float)t.Power;var a=t.Angles??new();var m=t.Scales??new(1,1,1);d[6]=(float)a.X;d[7]=(float)a.Y;d[8]=(float)a.Z;d[9]=(float)m.X;d[10]=(float)m.Y;d[11]=(float)m.Z;d[12]=t.Latitude;d[13]=(float)t.Blend;d[14]=t.Azimuth;d[15]=t.NegativeYPhase?1:0;break;}
case QuadraticBulbMapStep t:d[0]=66;d[4]=(int)t.Kind;d[5]=t.Flip?1:0;d[6]=t.Alternate?1:0;d[7]=t.ReversePhase?1:0;d[8]=t.LatitudeMode;d[9]=(float)t.AzimuthScale;break;
case AxisPermutationStep t:d[0]=67;d[4]=t.Order;break;
case QuadraticWeightsStep t:d[0]=68;d[4]=t.Products?1:0;V(5,t.Weights??(t.Products?new(2,2,2,1):new(1,1,1,1)));break;
case QuadraticRadiusStep t:d[0]=69;d[4]=t.XYZOnly?1:0;d[5]=(float)t.Offset;break;
case EyeCoordinateStep t:d[0]=70;d[4]=(float)t.ThetaForward;d[5]=(float)t.ThetaReverse;d[6]=(float)t.AzimuthScale;d[7]=t.PiAzimuth?1:0;break;
case VaryBulbPowerStep t:d[0]=71;d[4]=(float)t.Power;d[5]=(float)t.Variation;d[6]=t.Start;d[7]=t.Stop;d[8]=(float)t.Alpha;d[9]=(float)t.Beta;break;
case ReciprocalBlendStep t:d[0]=72;d[4]=t.RadiusMode;V(5,t.Multiplier??new(1,1,1,1));d[9]=(float)t.Scale;break;
case AbsOffsetFoldStep t:d[0]=89;V(4,t.Offset??new(.5,.5,.5));d[8]=t.Mask;break;
case RadialScaleStep t:d[0]=90;d[4]=(float)t.Scale;d[5]=(float)t.Minimum;d[6]=(float)t.Maximum;d[7]=t.Divide?1:0;d[8]=(float)t.Inner;d[9]=(float)t.Outer;break;
case SnapshotColorStep t:d[0]=91;V(4,t.Weights??new(.03,.05,.07));d[8]=t.DifferenceTest?1:0;d[9]=t.Radial?1:0;break;
case RadiusColorStep t:d[0]=92;d[4]=(float)t.Weight;break;
case RestoreFoldSignsStep t:d[0]=93;d[4]=t.Mask;break;
case SymmetricConstantStep t:d[0]=94;V(4,t.Multiplier??new());d[8]=t.AbsoluteMask;break;
case IterationRotationStep t:d[0]=95;V(4,t.Degrees??new());V(8,t.Variation??new());d[12]=t.Ramp?1:0;d[13]=t.Start;d[14]=t.Stop;break;
case SplitConstantStep t:d[0]=96;V(4,t.Multiplier??new(1,1,1,1));V(8,t.Offset??new());d[12]=t.Before?1:0;d[13]=t.FormulaJulia?1:0;break;
case ConditionalAxisBoxStep t:d[0]=97;d[4]=(float)t.Limit;d[5]=(float)t.Value;d[6]=(int)t.Axis;d[7]=(float)t.Color;break;
case VaryScaleUpdateStep t:d[0]=79;d[4]=(float)t.Scale;d[5]=(float)t.Vary;d[6]=(float)t.Pivot;d[7]=t.Accumulator?1:0;break;
case StoredScaleStep t:d[0]=80;d[4]=(float)t.Base;break;
case FoldSnapshotStep t:d[0]=81;V(4,t.Limit??new(1,1,1,1));d[8]=t.Mask;break;
case PoweredSphereFoldStep t:d[0]=82;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=(float)t.Power;V(7,t.Center??new());d[11]=t.CombinedScale?1:0;break;
case SmoothBoxFoldStep t:d[0]=83;d[4]=(float)t.Limit;d[5]=(float)t.Value;d[6]=(float)t.Sharpness;V(7,t.Color??new(.03,.05,.07));break;
case SmoothSphereFoldStep t:d[0]=84;d[4]=(float)t.Minimum;d[5]=(float)t.Maximum;d[6]=(float)t.Sharpness;d[7]=(float)t.Inner;d[8]=(float)t.Outer;break;
case DonutSeedStep t:d[0]=85;d[4]=(float)t.Radius;d[5]=(float)t.AngleScale;d[6]=(float)t.ZOffset;V(7,t.Offset??new());d[11]=t.BlendMask;V(12,t.Blends??new(1,1,1,1));d[16]=t.PreserveSign?1:0;d[17]=(float)t.EuclideanBlend;break;
case CapturedSeedAddStep t:d[0]=86;V(4,t.Multiplier??new(1,1,1,1));break;
case FoldEventColorStep t:d[0]=87;V(4,t.Weights??new(.03,.05,.07,0));d[8]=(float)t.Minimum;d[9]=(float)t.Maximum;d[10]=(float)t.Inner;d[11]=(float)t.Outer;d[12]=(float)t.Power;break;
case PlaneRotationGroupStep t:d[0]=88;V(4,t.Angles??new());V(8,t.WAngles??new());break;
case SmoothAbsoluteStep t:d[0]=74;d[4]=(float)t.Smoothing;break;
case SmoothSortPairStep t:d[0]=75;d[4]=(int)t.A;d[5]=(int)t.B;d[6]=(float)t.Smoothing;d[7]=(float)t.Strength;break;
case OffsetAxisFoldStep t:d[0]=76;V(4,t.Offset);d[8]=(float)t.Scale;d[9]=(float)t.Fraction;d[10]=t.Scaling;d[11]=t.Negative?1:0;d[12]=(int)t.Axis;d[13]=(float)t.Smoothing;break;
case AffineOffsetStep t:d[0]=77;V(4,t.Offset);d[8]=(float)t.Scale;d[9]=t.Relative?1:0;d[10]=t.Mask;break;
case ReverseEulerRotationStep t:d[0]=78;V(4,t.Degrees);break;
case WindowedLogDistanceStep t:d[0]=73;d[4]=(float)t.Interior;d[5]=t.MinimumStart;d[6]=t.MinimumStop;break;
default:return HybridStepCode.Pack(step,d);}return true;}
public static string Code(int op)=>op switch{
198=>"state->entryRadius=length(z);float4 q=z;z.x=q.x*q.z*p[4];z.y=(q.x*q.x-q.z*q.z)*p[5];z.z=q.y;",
199=>"float4 q=cv;for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))q[a]=fabs(q[a]);z.xyz+=sign(z.xyz)*q.xyz*vload4(0,p+4).xyz;",
200=>"*de=*de*p[4]*2.0f*length(z)/state->entryRadius+p[5];",
201=>"float4 q=z,v=q;int m=(int)p[4];if(m==2){v.xyz=(float3)(length(q.yz),length(q.xz),length(q.xy));z=fabs(v-vload4(0,p+5));float r=length(z);z=fabs(z)*vload4(0,p+9);*de*=length(z)/r;}else{if(m==3)v.xyz=(float3)(q.y+q.z,q.x+q.z,q.x+q.y);else if(m==4)v.xyz=(float3)(q.y*q.y+q.z*q.z,q.x*q.x+q.z*q.z,q.x*q.x+q.y*q.y);else{v.x=fabs(pow(pow(q.y,p[13])+pow(q.z,p[13]),p[17]));v.y=fabs(pow(pow(q.x,p[14])+pow(q.z,p[14]),p[18]));v.z=fabs(pow(pow(q.x,p[15])+pow(q.y,p[15]),p[19]));}z=fabs(v-vload4(0,p+5))*vload4(0,p+9);*de*=length(z)/length(v);}",
202=>"float k=p[4],s=p[8]!=0?1.7320508075688772f:1.0f,inner=k*s/(k*k+s);float4 b=z-(float4)(0,0,inner*.5f,0),c=z-(float4)(0,0,p[5]*k,0);state->treeHeight=repeat_i==0?-100.0f:.4f*p[6];if((p[7]!=0&&dot(b,b)<inner*inner*.25f)||(z.z>state->treeHeight&&dot(c,c)>p[5]*p[5]*k*k))repeat_active=0;",
203=>"float mid=.25f*(p[4]+1.0f),s=p[6]!=0?1.7320508075688772f:1.0f,shift=(p[4]*p[4]+s)/(p[4]*(1.0f+s));float4 q=z-(float4)(0,0,mid,0);float inv=p[5]/dot(z,z);int sphere=z.z<state->treeHeight&&dot(q,q)>mid*mid;z*=inv;*de*=inv;if(sphere)state->events.x+=1;else{state->events.y+=1;z.z=shift-z.z;z*=s;*de*=s;z.z+=shift;if(p[6]!=0){float a=3.141592653589793f/p[7],x=z.x*cos(a)+z.y*sin(a),y=-z.x*sin(a)+z.y*cos(a);z.x=x;z.y=y;}}",
204=>"state->treeZ=z.z*p[5];z*=p[4];*de*=p[4];float4 n1=(float4)(-.5f,-.8660254037844386f,0,0),n2=(float4)(-.5f,.8660254037844386f,0,0),t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0);float x=dot(z,-n2)*p[6]/1.7320508075688772f,y=dot(z,-n1)*p[6]/1.7320508075688772f;x-=floor(x);y-=floor(y);if(x+y>1){x=1-x;y=1-y;state->events.z+=1;}z=x*t1-y*t2;",
205=>"float d=length(z-(float4)(0,0,.5f*p[4],0))-.5f*p[4];state->events.w=d;d/=p[5]*2.0f*(*de);state->dist=p[6]!=0?fmin(state->dist,d):d;state->customDistance=1;*color+=state->events.x*p[7]+state->events.y*p[8]+state->colorTrapMin*p[9]+state->events.w*p[10];",
206=>"float n=p[4],o=n<=4?5.0f:n<=6?4.0f:3.0f,sec=1.0f/cos(3.141592653589793f/o),csc=1.0f/sin(3.141592653589793f/n),r=sec/sqrt(csc*csc-sec*sec),l=sqrt(1.0f+r*r),t=sin(3.141592653589793f-3.141592653589793f/p[5]),theta=asin(r*t/l),L=l*sin(3.141592653589793f/p[5]-theta)/t;state->snapshots[1]=(float4)(r,l,L,L*L*p[6]);state->snapshots[2]=(float4)(p[7],0,0,p[8]);state->events=(float4)(0);state->metric=0;",
207=>"float4 b=state->snapshots[2];if(repeat_i==0||p[4]!=0){float omega=1.5707963267948966f-b.x;b.y=1.0f/cos(omega);b.z=tan(omega);}if(b.w!=0&&repeat_i>=(int)p[5]&&repeat_i<(int)p[6]){z.z+=b.z+b.y;float sc=4.0f*b.y*b.y/dot(z,z);z*=sc;*de*=sc;z.z+=-2.0f*b.y;z.z=-z.z;float s=(b.y+b.z)/(2.0f*b.y);z*=s;*de*=s;b.w=0;}state->snapshots[2]=b;",
208=>"float a=atan2(z.y,z.x);if(a<0)a+=6.283185307179586f;a=fmod(a,6.283185307179586f/p[4]);float r=length(z.xy);z.x=r*cos(a);z.y=r*sin(a);",
209=>"float a=3.141592653589793f/p[4];float4 g=state->snapshots[1],center=g.y*(float4)(cos(a),sin(a),0,0),v=z-center;float len=length(v);if(len<g.x){state->events.x+=1;float sc=g.x*g.x/(len*len);v*=sc;*de*=sc;}z=v+center;",
210=>"float4 g=state->snapshots[1],b=state->snapshots[2],v=z;float a=b.x*.5f,R=g.w/cos(a);v.z-=g.w*tan(a)*p[4];if(length(v)<=R-p[5]&&repeat_i>=(int)p[6]&&repeat_i<(int)p[7]){state->events.z+=1;float t=1.0f/g.w;z*=t;*de*=t;b.w=1;}else if(length(z)<g.z){float sc=g.z*g.z/dot(z,z);z*=sc;*de*=sc;}state->snapshots[2]=b;",
211=>"if(repeat_i>=(int)p[6]&&repeat_i<(int)p[7])state->snapshots[2].x=state->snapshots[2].x*p[4]+p[5];",
212=>"if(repeat_i>=(int)p[8]&&repeat_i<(int)p[9]){float t=length(z);state->colorTrapMin=fmin(state->colorTrapMin,t);state->metric+=state->events.x*p[4]+state->colorTrapMin*p[5]+state->events.z*p[6]+t*p[7];}",
213=>"*de+=p[4];if(p[5]!=0){float t=length(z);*de*=t/(t-p[5]);state->dist=t/(*de);}if(p[6]!=0)*color=state->metric;else *color+=state->metric;",
214=>"float dt=length(z);if(p[5]!=0){float4 q=z-vload4(0,p+6);if(p[10]!=0)q=fabs(q);dt=fmax(q.x,fmax(q.y,q.z));}dt-=p[4];if(p[11]!=0)dt/=*de;state->dist=p[12]!=0?fmin(state->dist,dt):dt;state->customDistance=1;if(p[13]!=0)*color=state->metric;else *color+=state->metric;",
215=>"state->colorTrapMin=fmin(state->colorTrapMin,dot(z,z));",
189=>"float r=length(z);z.xyz=asin(z.xyz/r)*p[5];r=pow(r,p[4]);z*=p[4];z.xyz=sin(z.xyz);z=z*r/length(z);",
190=>"float4 q=state->snapshots[(int)p[4]];if(length(q)<length(z))z=q;",
191=>"state->entryRadius=length(z);if(i==0){float4 q=z;z=(float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z);z=fabs(z)+(float4)(p[4])+vload4(0,p+5);if(p[13]!=0)z=fabs(z);state->donutSeed=z*vload4(0,p+9);float r=length(z);if(p[14]!=0)*de*=r/state->entryRadius*p[15];else z=(float4)(0);state->entryRadius=r;}",
192=>"float4 q=z;float t=2.0f*q.w*q.z;z.x=q.x*q.x-q.y*q.y;z.y=t-z.x;z.x+=t;t=2.0f*q.x*q.y;z.z=q.z*q.z-q.w*q.w;z.w=t-z.z;z.z+=t;",
193=>"float4 q=z;float4 zz=z*z;float r=p[4]!=0?sqrt(zz.x+zz.y+zz.z):length(q);*de=r*(*de)*2.0f+1.0f;float t=zz.y+zz.z;z=zz;z.x-=t;if(t>0){q.x=2.0f*q.x/sqrt(t);z.z=q.x*(zz.y-zz.z);z.y=2.0f*q.x*q.y*q.z;}else{z.z=zz.y-zz.z;z.y=2.0f*q.y*q.z;}if(p[4]!=0)z.w=q.w;",
194=>"float4 q=z;float a=0.816496580927726f,b=0.577350269189626f,c=0.707106781186548f;if(p[4]==0){float t=q.x*a-q.z*b;z=(float4)((t-q.y)*c,(t+q.y)*c,q.x*b+q.z*a,q.w);}else{float t=(q.y+q.x)*c;z=(float4)(q.z*b+t*a,(q.y-q.x)*c,q.z*a-t*b,q.w);}",
195=>"float r=length(z);z=fabs(z)*vload4(0,p+4);float m=length(z)/r;*de=*de*m+p[8];",
196=>"float m=z.x*z.x+z.y*z.y;*de=*de*2.0f*sqrt(m+z.z*z.z)+1.0f;if(m==0){z.y=-z.z*z.z;z.z=0;}else{float t=m-z.z*z.z;z.z=2.0f*sqrt(m)*z.z;m=t/m;t=2.0f*z.x*z.y*m;z.y=(z.y*z.y-z.x*z.x)*m;z.x=-t;}",
197=>"z.xyz-=vload4(0,p+4).xyz*sign(cv.xyz);",
188=>"if(i==0)state->boxScale=p[6];state->boxScale=p[4]+p[5]*(fabs(state->boxScale)-1.0f);",
180=>"if(i==0){float4 q=z;z=(float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z);z=fabs(fabs(z)-vload4(0,p+4));state->donutSeed=z;}",
181=>"state->snapshots[0]=z;float4 lim=vload4(0,p+4),times=vload4(0,p+8),starts=vload4(0,p+12),fac=vload4(0,p+16);int mask=p[21]!=0?(int)p[20]:15;for(int a=0;a<4;a++)if(mask&(1<<a)){if(p[21]!=0&&i>starts[a])lim[a]*=(1.0f-1.0f/(1.0f+(i-starts[a])/times[a]))*fac[a];z[a]=fabs(z[a]+lim[a])-fabs(z[a]-lim[a])-z[a];}state->snapshots[1]=z;",
182=>"float lo=p[4],hi=p[5];if(p[6]!=0&&i>(int)p[10])lo*=(1.0f-1.0f/(1.0f+(i-p[10])/p[8]))*p[12];if(p[7]!=0&&i>(int)p[11])hi*=(1.0f-1.0f/(1.0f+(i-p[11])/p[9]))*p[13];float rr=dot(z,z);state->metric=rr;float4 off=vload4(0,p+14);z+=off;if(rr<lo){float m=hi/lo;z*=m;*de*=m;}else if(rr<hi){float m=hi/rr;z*=m;*de*=m;}z-=off;",
183=>"float r=state->entryRadius;float4 v=z;int order=(int)p[8];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;float th=p[7]+1e-30f+(p[9]!=0?asin(v.x/r):acos(v.x/r)),ph=p[6]+(p[10]!=0?atan2(v.y,v.z):atan(v.y/v.z));th*=p[4]*p[5];state->events.x=th;state->events.y=ph;float s=p[11]!=0?cos(th):sin(th);z=r*(p[11]!=0?(float4)(s*sin(ph),cos(ph)*s,sin(th),0):(float4)(s*cos(ph),sin(ph)*s,cos(th),0));",
184=>"float r=state->entryRadius;float4 v=z;int order=(int)p[7];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;if(v.x*v.x+v.y*v.y==0){v.y=v.z*v.z;v.z=0;}float th=p[8]!=0?state->events.x+asin(v.x/r)+p[6]:acos(v.x/r)+p[6],ph=state->events.y+(p[9]!=0?atan2(v.y,v.z):atan(v.y/v.z));ph*=p[4]*p[5]*.5f;float s=p[10]!=0?cos(th):sin(th);z=pow(r,p[4])*(p[10]!=0?(float4)(s*sin(ph),cos(ph)*s,sin(th),0):(float4)(s*cos(ph),sin(ph)*s,cos(th),0));",
185=>"float rr=dot(z,z);if(p[6]!=0&&i>=(int)p[8]&&i<(int)p[9])rr-=z.z*z.z*p[7];float m=state->boxScale;if(rr<p[4])m=m/p[4];else if(rr<1.0f)m=m/rr;state->metric=rr;state->events.w=m;z*=m;*de=*de*fabs(m)+p[5];",
186=>"float4 delta=fabs(state->snapshots[1]-state->snapshots[0]),lim=vload4(0,p+4),weights=vload4(0,p+8);float add=0;for(int a=0;a<2;a++)if(delta[a]>0)add+=weights[a]*(delta[a]/lim[a]-1.0f);add+=weights.z*fabs(z.z);add+=weights.w*state->events.w;*color+=add;",
187=>"float r=length(z),rn=p[13]/r;float4 temp=z*rn;*de*=fabs(rn);for(int a=0;a<4;a++)temp[a]=((int)p[16]&(1<<a))?acos(temp[a]):asin(temp[a]);temp=vload4(0,p+5)*3.141592653589793f+p[4]*vload4(0,p+9)*temp;for(int a=0;a<4;a++)z[a]=((int)p[17]&(1<<a))?cos(temp[a]):sin(temp[a]);if(p[15]!=0){rn=1.0f/length(z);z*=rn;*de*=rn;}z*=pow(r,p[4]-p[14]);",
179=>"float minr=p[4]+i*p[6],rr=dot(z,z);state->metric=rr;float4 off=vload4(0,p+7);z+=off;if(rr<minr){float m=p[5]/minr;z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=off;",
178=>"float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));",
171=>"float4 lim=vload4(0,p+4),weights=vload4(0,p+8);for(int a=0;a<3;a++){float q=fabs(z[a]),l=lim[a],len=2.0f*l,invlen=1.0f/len,add=0.0f;if(q<l)add=z[a]*z[a]*invlen;if(q>l&&q<len)add=(len-q)*(len-q)*invlen;add*=weights[a];z[a]-=sign(z[a])*add;}",
172=>"float4 c=cv*vload4(0,p+4);float r=1.0f/dot(c,c);z+=c*r;",
173=>"float m=p[4]+(p[6]!=0?state->boxScale:0.0f);z*=m;*de=*de*fabs(m)+p[5];",
174=>"float vary=p[4]*(fabs(state->boxScale)-p[5]);if(p[6]!=0)state->boxScale=-vary;else state->boxScale-=vary;",
175=>"float rr=dot(z,z),m=rr<p[4]?p[6]:(rr<p[5]?1.0f/rr:p[7]);state->metric=rr;state->events.w=m;z*=m;*de*=m;",
176=>"float4 c=p[10]!=0?cv*cv:fabs(cv),bias=vload4(0,p+6);float minr=p[4]+c.x*bias.x+c.y*bias.y+c.z*bias.z;if(p[11]!=0)minr=fmin(minr,p[5]);float rr=dot(z,z),m=1.0f;state->metric=rr;state->events.z=minr;if(rr<minr)m=p[5]/minr;else if(rr<p[5])m=p[5]/rr;state->events.w=m;z*=m;*de*=fabs(m);",
177=>"float add=p[4]==2?(state->metric<state->events.z?p[5]:(state->metric<p[9]?p[10]:0.0f)):p[10]*state->events.w;if(p[4]==0){float4 delta=fabs(state->snapshots[1]-state->snapshots[0]),weights=vload4(0,p+5);add+=delta.x*weights.x+delta.y*weights.y+delta.z*weights.z;if(state->metric>p[9])add+=weights.w*(state->metric-p[9])/100.0f;}*color+=add;",

152=>"state->snapshots[2]=z;state->metric=0;*de+=p[5];if(p[4]!=0){z+=(float4)(1,1,1,0);}else{z=z*.5f+(float4)(.5f,.5f,.5f,0);float4 q=fabs(z-(float4)(.5f,.5f,.5f,0))-(float4)(.5f,.5f,.5f,0);state->latticeDistance=fmax(q.x,fmax(q.y,q.z));}",
153=>"state->snapshots[1]=z;float4 q=state->snapshots[2];if(p[4]!=0)q.xyz=fmod(z.xyz*(*de),(float3)(p[5]))-(float3)(.5f*p[5]);else{q=(float4)(0);q.xyz=(float3)(.5f)-fabs(fmod(p[5]*z.xyz*(*de),(float3)(p[5]))-(float3)(1.5f));}z=q;state->metric=dot(q,q);",
154=>"float d=p[4]!=0?(p[5]-length(z))/(*de):fmin(fmax(z.x,z.z),fmin(fmax(z.x,z.y),fmax(z.y,z.z)))/(*de);state->latticeDistance=fmax(state->latticeDistance,d);if(p[6]!=0){d=fmax(d,p[7]-length(z))/(*de);state->latticeDistance=fmax(state->latticeDistance,d);}",
155=>"z=state->snapshots[1];if(state->metric>=10.0f)repeat_active=0;",
156=>"float d=state->latticeDistance;if(p[4]!=0)d=fmax(d,clamp(length(state->snapshots[2])-p[5],0.0f,100.0f));d*=p[6];state->dist=p[7]!=0?fmin(state->dist,d):d;state->customDistance=1;z=state->snapshots[2];",
157=>"float4 box=vload4(0,p+4);if(p[9]==0){z.x+=box.x;z.y+=box.y;z.x=z.x-2.0f*box.x*floor(z.x/2.0f*box.x)-box.x;z.y=z.y-2.0f*box.y*floor(z.y/2.0f*box.y)-box.y;}z.z+=box.z-1.0f;z.z=z.z-p[8]*box.z*floor(z.z/p[8]*box.z);z.z-=box.z-1.0f;",
158=>"if(z.z>=p[4]*(.5f+p[7]*sin(sign(p[5])*3.141592653589793f*(z.x+p[5]*.5f)/p[6]))){z.x=-z.x-p[5];z.z=-z.z+p[4];}",
159=>"float q=p[8]!=0?fmin(z.z,p[4]-z.z):z.z;state->dist=fmin(q+p[5],p[6])/fmax(*de,p[7]);state->customDistance=1;",
161=>"float fo=p[4],g=p[5];if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}if(p[7]!=0&&z.z>z.y){float t=z.y;z.y=z.z;z.z=t;}if(z.y>z.x){float t=z.x;z.x=z.y;z.y=t;}float4 q=z;float fx=z.x-2.0f*fo; q.x=fo-fabs(z.x-fo);q.y=fo-fabs(z.y-fo);q.z=p[8]!=0?p[6]-fabs(z.z-fo):p[6]+z.z;float gy=g+z.y;if(fx>0&&fx>z.y){if(fx>gy){q.x+=g;q.y=fo-fabs(g-fo+z.y);}else{q.x=-z.y;q.y=fo-fabs(z.x-3.0f*fo);}}z=q;",
170=>"z[(int)p[4]]+=p[5]*sign(z[(int)p[4]]);",
163=>"float4 size=vload4(0,p+4);for(int a=0;a<3;a++){if(z[a]>size[a])z[a]=2.0f*size[a]-z[a];if(z[a]<-size[a])z[a]=-2.0f*size[a]-z[a];}",
164=>"float4 period=vload4(0,p+4);for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))z[a]-=period[a]*round(z[a]/period[a]);",
165=>"float3 q=pow(fabs(z.xyz),(float3)(p[4]));float norm=pow(q.x+q.y+q.z,1.0f/p[4]);norm=fmax(pow(norm,p[5]),p[6]);float mul=p[7]/norm;z*=mul;*de*=fabs(mul);",
166=>"float4 q=z*z;float d=(int)p[4]==0?sqrt(fmin(q.x+q.y,fmin(q.y+q.z,q.z+q.x))):(int)p[4]==1?sqrt(q.x+q.y):(int)p[4]==2?sqrt(q.x+q.y+q.w):sqrt(fmin(fmin(q.x+q.y,q.y+q.z),fmin(q.z+q.w,q.w+q.x)));d=fmin(d-p[5],fabs(z.z));d=p[7]*(d-p[6])/(*de);state->dist=p[8]!=0?fmin(state->dist,d):d;state->customDistance=1;",
167=>"float rr=z.x*z.x+z.y*z.y+z.z*z.z,rxy=sqrt(z.x*z.x+z.y*z.y);float d=(fabs(rxy*z.z)-p[4])/((p[6]!=0?rr:sqrt(rr))+p[5]);if(p[7]!=0){float plane=fabs(p[8]*fabs(z.z-p[9]));d=p[12]!=0?plane:fmin(d,plane);}d=fabs(d)/(*de)-p[11];state->dist=p[10]!=0?fmin(state->dist,d):d;state->customDistance=1;",
168=>"z.w=length(z);*de+=p[4];",
169=>"z.x=fabs(z.x);z.y=fabs(z.y);float x=z.x;z.x=z.x+z.y-p[4];z.y=x-z.y-p[5];if(p[8]!=0)z.y=-fabs(z.y);x=z.x;z.x=(z.x+z.y)*.5f;z.y=(x-z.y)*.5f;if(p[7]!=0)z.x=p[6]-fabs(z.x+p[6]);",
162=>"float4 q=z;float3 size=vload4(0,p+4).xyz;q.xyz=clamp(z.xyz,-size,size);z*=p[8];*de*=fabs(p[8]);z=q*2.0f-z;",
160=>"state->dist=length(z.xy)/(*de);state->customDistance=1;",
145=>"float4 a=z-vload4(0,p+4),b=z-vload4(0,p+8),c=z-vload4(0,p+12),d=z-vload4(0,p+16);float da=dot(a,a),db=dot(b,b),dc=dot(c,c),dd=dot(d,d);if(da<db&&da<dc&&da<dd){z=a;state->events.x=1;}else if(db<da&&db<dc&&db<dd){z=b;state->events.y=1;}else if(dc<da&&dc<db&&dc<dd){z=c;state->events.z=1;}else if(p[20]!=0){z=d;state->events.w=1;}",
151=>"int mode=(int)p[4];if(repeat_i==0&&(mode==0||mode==2))*color=0;if(repeat_i>=(int)p[9]&&repeat_i<(int)p[10]){float4 w=vload4(0,p+5);if(mode==0){if(p[13]!=0?z.y<1:z.z>-1)*color+=w.y;if(z.x>-p[11]&&z.y>-p[12])*color+=w.z;if(z.x>-p[11]&&z.z>-p[12])*color+=w.w;}else if(mode==1){if(z.x+z.y<0)*color+=w.x;}else {*color+=dot(state->events,w);state->colorTrapMin=fmin(state->colorTrapMin,length(z));}}",
146=>"float4 q=fabs(z);float d;if((int)p[4]==0){q-=(float4)(p[5],p[5],p[5],0);q.xyz=fmax(q.xyz,(float3)(0));d=length(q);}else if((int)p[4]==1)d=fmax(q.x,fmax(q.y,q.z))-p[5];else d=length(z)-p[5];d*=p[6]/(*de);state->dist=p[7]!=0?fmin(state->dist,d):d;state->customDistance=1;",
147=>"int a=(int)p[4];float v=z[a]-2.0f*fmax(z[a],0.0f)+p[5];z[a]=p[6]!=0?-v:v;",
148=>"int a=(int)p[4],b=(int)p[5];float t=fmax(z[a]+z[b],0.0f);z[b]=z[b]-t;z[a]=z[a]-t+p[6];",
149=>"float4 old=z;z=vload4(0,p+4)+old*vload4(0,p+8)+old*old*vload4(0,p+12);",
150=>"float f=sign(p[5]);if(z.y>=p[4]*(.5f+p[8]*sin(f*3.141592653589793f*(z.x+p[5]*.5f)/p[7]))){z.x=-z.x-p[5];z.y=-z.y+p[4];z.z=-z.z-p[6];}",
144=>"float4 w=vload4(0,p+4),d=fabs(state->snapshots[1]-state->snapshots[0]);*color+=dot(w.xyz,d.xyz)+w.w*fabs(state->events.y-state->events.x)+p[8]*state->events.z*p[9];",
138=>"state->snapshots[0]=z;float4 lim=vload4(0,p+4),off=vload4(0,p+8);for(int a=0;a<4;a++)if((int)p[12]&(1<<a))z[a]=lim[a]-fabs(fabs(z[a]+off[a])-lim[a])-fabs(off[a]);state->snapshots[1]=z;",
139=>"float t=fabs(z.z)-p[4],rr=z.x*z.x+z.y*z.y;if(t>0)rr+=t*t*p[5];state->metric=p[6]==1?rr:pow(rr,p[6]);",
140=>"float rr=(int)p[6]==2?state->metric:(int)p[6]==1?z.x*z.x+z.y*z.y+z.z*z.z:dot(z,z);if(p[7]!=1)rr=pow(rr,p[7]);state->metric=rr;float4 off=vload4(0,p+8);z+=off;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=off;",
141=>"state->snapshots[0]=z;float4 lim=vload4(0,p+4);for(int a=0;a<4;a++)if((int)p[9]&(1<<a)){float hi=native_recip(1.0f+native_exp(p[8]*(lim[a]-z[a]))),lo=native_recip(1.0f+native_exp(p[8]*(z[a]+lim[a])));z[a]=z[a]*(1-hi)+(2*lim[a]-z[a])*hi;z[a]=z[a]*(1-lo)+(-2*lim[a]-z[a])*lo;}state->snapshots[1]=z;",
142=>"if(i==0){z[(int)p[4]]=length(cv)*p[5]+p[6];state->donutSeed=z;}",
143=>"float rr=dot(z,z),m=rr<p[4]?1.0f/p[4]:rr<p[5]?1.0f/fmax(rr,1e-30f):1.0f/p[5];state->metric=m;z*=m;*de*=m;",
115=>"""
state->entryRadius=length(z);state->entryZ=z;float d=pow(state->entryRadius,p[4]-1.0f)*(*de)*p[4];int m=(int)p[6];*de=m==0?d+p[5]:m==1?(*de)+d:fmax((*de)*p[5],d+1.0f);
""",
116=>"""
if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}float4 diff=(float4)(.001f,.001f,.001f,0)+state->scatorC-z;state->scatorC=z;float t=p[4]*.01f/(length(diff)+p[5]*.01f);t=p[6]!=0?t+(1.0f-t)*p[7]:1.0f-t;state->metric=p[8]!=0?asin(clamp(z.z/state->entryRadius*t,-1.0f,1.0f)):atan2(length(z.xy)*t,z.z);
""",
117=>"""
float th=(state->metric+p[5])*p[4]*p[6],ph=atan2(z.y,z.x)*p[4],rp=pow(state->entryRadius,p[4]);float s=p[7]!=0?cos(th):sin(th);float3 q=p[7]!=0?(float3)(s*sin(ph),s*cos(ph),sin(th)):(float3)(s*cos(ph),s*sin(ph),cos(th));z.xyz=p[8]!=0?z.xyz+q*rp:q*rp;
""",
118=>"""
float4 q=z,m=vload4(0,p+4);int a=p[14]!=0?2:0,c=p[14]!=0?0:2;float rr=q[a]*q[a]+q.y*q.y+p[9];if(rr==0)z=cv;else if(rr<0)z=(float4)(0);else{float f=p[8]-q[c]*q[c]/rr;z=(float4)(0);z[a]=m[a]*(q[a]*q[a]-q.y*q.y)*f;z.y=m.y*q[a]*q.y*f;z[c]=-m[c]*q[c]*sqrt(rr);z+=vload4(0,p+10);}
""",
119=>"""
float4 lc=vload4(0,p+4),q=z;for(int k=0;k<2;k++)if(lc[k]>-1e-6f&&lc[k]<1e-6f)lc[k]=lc[k]>0?1e-6f:-1e-6f;float r1=length(q.xy),r2=length(lc.xy);if(p[8]!=0)q.z=-q.z;float a=1.0f-q.z*lc.z/(r1*r2);z.x=a*(q.x*lc.x-q.y*lc.y);z.y=a*(lc.x*q.y+q.x*lc.y);z.z=r2*q.z+r1*lc.z;
""",
123=>"int a=(int)p[4],b=(int)p[5];if(fabs(z[a])<fabs(z[b])){float q=z[a];z[a]=z[b];z[b]=q;}",
124=>"int a=(int)p[4],b=(int)p[5];if(z[a]*z[b]<0)z[b]=-z[b];",
125=>"float before=length(z);z*=vload4(0,p+4);if(before!=0)*de*=length(z)/before;",
126=>"float r=length(z);if(r!=0)z*=1.0f-p[4]/r;",
127=>"if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}if(i==(int)p[8])state->scatorC=(float4)(0);z+=state->scatorC*vload4(0,p+4);state->scatorC=i>=(int)p[9]?state->snapshots[0]:(float4)(0);",
128=>"float r=state->entryRadius;float4 weights=vload4(0,p+4),q=z,sum[4]={(float4)(0),(float4)(0),(float4)(0),(float4)(0)};int mask=(int)p[8];if(mask&1)sum[0]=q*weights.x;if(r!=0){float ratio=clamp(q.z/r,-1.0f,1.0f),th0=p[10]+(p[17]!=0?acos(ratio):asin(ratio)),ph0=p[9]+(p[17]!=0?atan(q.y/q.x):atan2(q.y,q.x));for(int n=2;n<=4;n++){if(mask&(1<<(n-1))){float th=th0*n*p[13],ph=ph0*n*p[14],rp=n==2?r*r:n==3?r*r*r:r*r*r*r;float4 v=p[17]!=0?(float4)(sin(th)*sin(ph),cos(ph)*sin(th),cos(th),0):(float4)(cos(th)*cos(ph),sin(ph)*cos(th),sin(th),0);sum[n-1]=rp*v;sum[n-1]*=weights[n-1];}}}z=sum[0]+sum[1]+sum[2]+sum[3];",
129=>"float r=state->entryRadius,old=*de;float4 w=vload4(0,p+4),d=(float4)(0);int mask=(int)p[8];if(mask&1)d.x=w.x;if(mask&2)d.y=(r*old*2.0f+1.0f)*w.y;if(mask&4)d.z=(r*r*old*3.0f+1.0f)*w.z;if(mask&8)d.w=(r*r*r*old*4.0f+1.0f)*w.w;*de=fabs(d.x+d.y+d.z+d.w);",
130=>"float ph=p[16]!=0?atan2(z.x,z.y):atan2(z.y,z.x),a=fabs(cos(p[4]*ph)*p[5]),b=fabs(sin(p[4]*ph)*p[6]);int mask=(int)p[12];if(mask&1)a=pow(a,p[8]);if(mask&2)b=pow(b,p[9]);float r=a+b;if(mask&4)r=pow(r,p[10]);if(p[13]!=0)r=1.0f/fmax(r,1e-30f);r*=p[15];state->entryRadius=state->entryRadius*p[14]+r;*de=*de*p[14]+r;",
131=>"float r=state->entryRadius,ratio=r!=0?clamp(z.z/r,-1.0f,1.0f):0,th=(int)p[9]==0?asin(ratio):(int)p[9]==1?acos(ratio):acos(ratio)+(asin(ratio)-acos(ratio))*p[10];th=(th+p[6])*p[4];float ph=(p[12]!=0?atan2(z.x,z.y):atan2(z.y,z.x));ph=(ph+p[5])*p[4];float c=cos(th),s=sin(th),rp=pow(r,p[4]-1.0f)*r;float4 trg=p[11]!=0?(float4)(s*sin(ph),s*cos(ph),c,0):(float4)(c*cos(ph),c*sin(ph),s,0);if(p[13]!=0&&((int)p[14]&1)&&i>=p[15]&&i<p[16])trg=trg.xzyw;state->snapshots[1]=trg;state->snapshots[2]=(float4)(s,c,ph,rp);",
132=>"float4 target=state->snapshots[(int)p[4]];if(p[9]!=0)target*=state->snapshots[2].w;z+=(target-z)*vload4(0,p+5);",
133=>"z[(int)p[4]]=state->snapshots[2][p[5]!=0?1:0];",
134=>"float4 q=state->snapshots[2];z.xyz=(float3)(cos(q.z),sin(q.z),p[4]!=0?q.x:q.y);",
135=>"float v=state->snapshots[2][p[5]!=0?1:0];float4 weights=vload4(0,p+6);for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]*=p[10]!=0?1.0f+(v-1.0f)*weights[a]:v;",
136=>"z*=state->snapshots[2].w;",
137=>"float4 off=vload4(0,p+5);for(int a=0;a<4;a++)if((int)p[4]&(1<<a))z[a]=sign(z[a])*(off[a]-fabs(z[a]));",
121=>"state->entryRadius=length(z);state->entryZ=z;",
122=>"int a=(int)p[4];z[a]=fmin(z[a],p[5]-z[a]);",
120=>"""
z=state->snapshots[(int)p[4]]-z;
""",
113=>"""
float r=state->entryRadius;if(r==0){z=(float4)(0);}else{float v=clamp(z[(int)p[18]]/r,-1.0f,1.0f),base=(int)p[12]==0?asin(v):(int)p[12]==1?acos(v):acos(v)+(asin(v)-acos(v))*p[13];base+=p[9];float th=base*p[4],ph=(p[14]!=0?atan(z[(int)p[19]]/z.x):atan2(z[(int)p[19]],z.x))+p[8];ph*=p[5];if(p[23]!=0&&i>=p[26]&&i<p[29]&&cos(th)<0)ph+=3.141592653589793f;float t=p[16]!=0?base:th,st=sin(t),ct=cos(t),rp=pow(r,p[6]-1.0f)*r*p[7],w=p[17]!=0?z.w:0;int o=(int)p[15];float tx=o==0||o==3?ct:st,ty=tx;if(p[21]!=1&&i>=p[24]&&i<p[27])tx=1.0f+(tx-1.0f)*p[21];if(p[22]!=1&&i>=p[25]&&i<p[28])ty=1.0f+(ty-1.0f)*p[22];z=(float4)(o==0||o==2?tx*cos(ph):tx*sin(ph),o==0||o==2?ty*sin(ph):ty*cos(ph),o==0||o==3?sin(th):cos(th),0)*rp;z.w=w*(p[20]!=0?rp:1.0f);}
""",
114=>"int a=(int)p[4];z[a]=fmod(z[a],p[5]);",
109=>"""
float4 q=z,zz=z*z,a=z,b=z;int pre=(int)p[9],cross=(int)p[10],flags=(int)p[11];for(int k=0;k<3;k++){if(pre&(1<<k))a[k]=fabs(a[k]);if(cross&(1<<k))b[k]=fabs(b[k]);}if(p[4]!=0){z=(float4)(zz.x-zz.y-zz.z-zz.w,q.y*(2*q.x-q.z-q.w),q.z*(2*q.x+q.y-q.w),q.w*(2*q.x+q.y+q.z));}else{float sg=1;if((flags&1)&&zz.z>=zz.y)sg=-1;if(!(pre&2)&&(flags&2)&&a.x<0)sg=-sg;if(flags&4)sg=-sg;z.x=zz.x-zz.y-zz.z;z.y=a.y*(a.x*2-b.z*sg*p[5]);z.z=a.z*(a.x*2+b.y*sg*p[6]);}
""",
110=>"""
float r=p[20]!=0?length(z):length(state->snapshots[0]);if(r==0){z.xyz=(float3)(0);*de=p[19];}else{float ratio=clamp(z.z/r,-1.0f,1.0f),t=((int)p[13]==0?asin(ratio):acos(ratio))+p[6];float th=t*p[4]*p[9],ph=(atan2(z.y,z.x)+p[5])*p[4]*p[10],rp=pow(r,p[4]-p[18]);if(i>=(int)p[16]&&i<(int)p[17]){if(((int)p[15]&1)&&cos(th)<0)ph+=3.141592653589793f;if((int)p[15]&2){if(fabs(t)>1.5707963267948966f)t=sign(t)*3.141592653589793f-t;th=t*p[4]*p[9];}}*de=rp*(*de)*fabs(p[4])+p[19];rp*=r;if(p[14]==0)z.xyz=(float3)(cos(th)*cos(ph)*rp,cos(th)*sin(ph)*rp,sin(th)*rp);else z.xyz=(float3)(sin(th)*cos(ph)*rp,sin(th)*sin(ph)*rp,cos(th)*rp);}
""",
111=>"""
float r=length(z);if(r==0){z=(float4)(0);*de=0;}else{float rn=p[13]/r;*de*=fabs(rn);for(int a=0;a<3;a++)if((int)p[18]&(1<<a))z[a]=fabs(z[a]);float4 temp=z*rn,shift=vload4(0,p+5)*3.141592653589793f,dual=vload4(0,p+9);for(int a=0;a<3;a++)temp[a]=((int)p[16]&(1<<a))?acos(clamp(temp[a],-1.0f,1.0f)):asin(clamp(temp[a],-1.0f,1.0f));temp=shift+p[4]*dual*temp;for(int a=0;a<3;a++)z[a]=((int)p[17]&(1<<a))?cos(temp[a]):sin(temp[a]);if(p[15]!=0){float len=length(z);if(len>0){rn=1.0f/len;z*=rn;*de*=rn;}else *de=0;}z*=pow(r,p[4]-p[14]);}
""",
112=>"""
float4 lim=vload4(0,p+4);z=z+fabs(z-lim)-fabs(z+lim);
""",

107=>"int mode=(int)p[4],mask=(int)p[13];float4 lim=vload4(0,p+5),sec=vload4(0,p+9),weights=vload4(0,p+14);for(int a=0;a<4;a++)if(mask&(1<<a)){float q=z[a],l=lim[a],s=sec[a];if(mode==0)z[a]=fabs(q+l)-fabs(q-l)-q;else if(mode==1)z[a]=l-fabs(fabs(q)-l);else if(mode==2)z[a]=fabs(q+l);else if(mode==3){if(fabs(q)>l)z[a]=sign(q)*s-q;}else if(mode==4)z[a]=s-fabs(fabs(q+l)-s)-l;else{float t=fabs(q+l)-fabs(q-l)-q;z[a]-=sign(q)*fmin(fabs(sign(q)*(q-t)),s);}int rule=(int)p[18];float reference=rule==2?state->snapshots[0][a]:q;float tolerance=4.76837158203125e-7f*fmax(1.0f,fmax(fabs(z[a]),fabs(reference)));int changed=mode==0&&reference==q?fabs(q)>l:fabs(z[a]-reference)>tolerance;if(rule==3&&z[a]!=q)*color+=weights[a];else if(rule==4&&mode!=2&&(mode==3?fabs(q)>l:z[a]!=state->snapshots[0][a]))*color+=weights[a];else if(rule==1&&changed)*color+=weights[a];else if(rule==2&&mode!=2&&(mode==3?fabs(q)>l:changed))*color+=weights[a];}",
108=>"float rr=dot(z,z)+(p[10]-1.0f)*z.z*z.z;float4 center=vload4(0,p+6);z+=center;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;*color+=p[11];}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;*color+=p[12];}z-=center;",
104=>"int a=(int)p[4];if(z[a]>p[5]){int mask=(int)p[6];float4 f=vload4(0,p+7);for(int k=0;k<4;k++)if(mask&(1<<k))z[k]=fmax(0.0f,z[k])*f[k];}",
105=>"float dy=0,dz=0;if(z.y>p[5]&&z.z>p[5]){dy=p[6];dz=p[6];}else if(z.z<z.y)dy=p[6];else dz=p[6];z.y-=dy;z.z-=dz;z*=p[4];*de*=p[4];z.y+=dy;z.z+=dz;",
106=>"float v=z[(int)p[4]];z+=v*vload4(0,p+5);",
103=>"int a=(int)p[4];z[a]+=p[5]+(float)i*p[6]+((float)i*(float)i)*p[7];",
98=>"if(p[5]!=0){float q=z.x;z.x=z.y;z.y=q;}float F=z.y!=0?z.x/z.y:0,t=0;if(z.y==0)t=z.x>0?0:4;else if(fabs(F)<1)t=z.y>0?2-F:6-F;else{F=z.y/z.x;t=z.x>0?fmod(F,8.0f):4+F;}t+=p[4];float r=fmax(fabs(z.x),fabs(z.y)),C=t-8*floor(t/8),S=t-2;C=fabs(C-4)-2;S=S-8*floor(S/8);S=fabs(S-4)-2;z.x=clamp(C,-1.0f,1.0f)*r;z.y=clamp(S,-1.0f,1.0f)*r;*de*=1.4142135623730951f;",
99=>"int a=(int)p[4],b=(int)p[5];if(p[7]!=0&&z[b]<0)z[a]=-z[a];float psi=3.141592653589793f/p[6],angle=z[a]==0&&z[b]==0?0:atan(z[b]/z[a]);psi=fabs(fmod(angle+psi,2*psi)-psi);float r=sqrt(z[a]*z[a]+z[b]*z[b]);z[a]=cos(psi)*r;z[b]=sin(psi)*r;",
100=>"float r=length(z);z.xyz+=sign(z.xyz)*vload4(0,p+4).xyz;if(p[8]!=0)*de=*de*(length(z)/r)+1;",
101=>"float4 off=vload4(0,p+4);z.x-=off.x;z.y-=off.y;if(z.z>p[8])z.z-=off.z;",
102=>"int a=(int)p[4];if(fmod(z[a],p[5])>p[6])z[a]+=p[7];",
89=>"state->snapshots[0]=z;float4 off=vload4(0,p+4);for(int a=0;a<4;a++)if(((int)p[8])&(1<<a))z[a]=off[a]-fabs(z[a]);state->snapshots[1]=z;",
90=>"float rr=dot(z,z),dividend=rr<p[5]?p[5]:fmin(rr,p[6]),m=p[4];state->metric=dividend;state->events.w=rr<p[5]?p[8]:rr<p[6]?p[9]:0;if(p[7]!=0){if(rr<p[5])m=m/p[5];else if(rr<p[6])m=m/rr;else if(p[6]!=1)m=m/p[6];}else if(rr<p[5])m*=p[6]/p[5];else if(rr<p[6])m*=p[6]/rr;z*=m;*de=*de*fabs(m)+1.0f;",
91=>"float4 weights=vload4(0,p+4),a=state->snapshots[0],b=state->snapshots[1];float add=0;for(int k=0;k<3;k++)if(p[8]!=0?b[k]-a[k]<1.0f:b[k]!=a[k])add+=weights[k];if(p[9]!=0)add+=state->events.w;*color+=add;",
92=>"*color+=p[4]*state->metric;",
93=>"for(int a=0;a<3;a++)if(((int)p[4])&(1<<a))z[a]*=sign(state->snapshots[0][a]);",
94=>"float4 c=cv;for(int a=0;a<3;a++)if(((int)p[8])&(1<<a))c[a]=fabs(c[a]);c*=vload4(0,p+4);z.xyz+=sign(z.xyz)*c.xyz;",
95=>"float3 a=vload4(0,p+4).xyz;if(p[12]!=0){if(i>=(int)p[13]&&i<(int)p[14]&&p[14]!=p[13])a+=vload4(0,p+8).xyz*(i-p[13])/(p[14]-p[13]);if(i>=(int)p[14])a+=a+vload4(0,p+8).xyz;}a*=0.017453292519943295f;float3 c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;",
96=>"float4 c=cv*vload4(0,p+4),off=vload4(0,p+8);if(p[12]!=0)z+=p[13]!=0?c:off;else z+=p[13]!=0?off-c:c+off;",
97=>"int a=(int)p[6];if(fabs(z[a])>p[4]){z[a]=sign(z[a])*p[5]-z[a];*color+=p[7];}",
79=>"if(p[7]==0){if(i==0)state->boxScale=p[4];state->boxScale=p[4]+p[5]*(fabs(state->boxScale)-1.0f);}else state->boxScale-=p[5]*(fabs(state->boxScale)-p[6]);",
80=>"float m=state->boxScale+p[4];z*=m;*de=*de*fabs(m)+1.0f;",
81=>"state->snapshots[0]=z;float4 limit=vload4(0,p+4);for(int a=0;a<4;a++)if(((int)p[8])&(1<<a))z[a]=fabs(z[a]+limit[a])-fabs(z[a]-limit[a])-z[a];state->snapshots[1]=z;",
82=>"float rr=p[11]!=0?z.x*z.x+z.y*z.y+z.z*z.z+z.w*z.w:dot(z,z);state->metric=rr;if(p[6]!=1||p[11]!=0)rr=pow(rr,p[6]);float4 center=vload4(0,p+7);if(p[11]!=0){float m=state->boxScale;if(rr<p[4])m=state->boxScale/p[4];else if(rr<1)m=state->boxScale/rr;z*=m;*de=*de*fabs(m)+1.0f;}else{z+=center;if(rr<p[4]){float m=p[5]/p[4];z*=m;*de*=m;}else if(rr<p[5]){float m=p[5]/rr;z*=m;*de*=m;}z-=center;}",
83=>"float4 weights=vload4(0,p+7);for(int a=0;a<3;a++){float upper=native_recip(1.0f+native_exp(p[6]*(p[4]-z[a]))),lower=native_recip(1.0f+native_exp(p[6]*(z[a]+p[4])));z[a]=z[a]*(1.0f-upper)+(p[5]-z[a])*upper;z[a]=z[a]*(1.0f-lower)+(-p[5]-z[a])*lower;*color+=(upper+lower)*weights[a];}",
84=>"float rr=dot(z,z),f=p[5]/rr,k1=native_recip(1.0f+native_exp(p[6]*(rr-p[4]))),k2=native_recip(1.0f+native_exp(p[6]*(rr-p[5]))),k21=(1.0f-k1)*k2,inner=p[5]/p[4];z=z*(1.0f-k1)+z*(inner*k1);z=z*(1.0f-k21)+z*(f*k21);*de=*de*(1.0f-k1)+*de*(inner*k1);*de=*de*(1.0f-k21)+*de*(f*k21);*color+=k1*p[7];*color+=k21*p[8];state->events.xyz=(float3)(rr,dot(z,z),(inner*k1+1.0f-k1)*(1.0f-k21+f*k21));",
85=>"if(i==0){float angle=atan2(z.x,z.y)*p[5],radius=sqrt(z.x*z.x+z.y*z.y),tr=radius-p[4],t=radius*radius;float4 blend=vload4(0,p+12);int mask=(int)p[11];float4 ct=(float4)(sin(angle)*radius,cos(angle)*radius,z.z-p[6],tr*tr+z.z*z.z);if(mask&1)ct.x=sin(angle)*(t+(radius-t)*blend.x);if(mask&2)ct.y=cos(angle)*(t+(radius-t)*blend.y);if(mask&4)ct.w=tr+(tr*tr-tr)*blend.w+z.z*z.z;if(mask&8)ct.w=ct.w+(length(z)-ct.w)*p[17];float4 signs=sign(ct);z=fabs(ct)-vload4(0,p+7);if(p[16]!=0)z=signs*z;state->donutSeed=z;}",
86=>"z+=state->donutSeed*vload4(0,p+4);",
87=>"float4 weights=vload4(0,p+4);float add=0;for(int a=0;a<4;a++)if(state->snapshots[1][a]!=state->snapshots[0][a])add+=weights[a];float rr=state->metric;if(p[12]!=1)rr=pow(rr,p[12]);if(rr<p[8])add+=p[10];else if(rr<p[9])add+=p[11];*color+=add;",
88=>"float4 angles=vload4(0,p+4),wa=vload4(0,p+8);int2 axes[6]={(int2)(0,1),(int2)(1,2),(int2)(0,2),(int2)(0,3),(int2)(1,3),(int2)(2,3)};for(int j=0;j<6;j++){float deg=j<3?angles[j]:wa[j-3];if(deg!=0){int a=axes[j].x,b=axes[j].y;float alpha=deg*0.017453292519943295f,x=z[a],y=z[b];z[a]=x*cos(alpha)+y*sin(alpha);z[b]=x*-sin(alpha)+y*cos(alpha);}}",
74=>"z.xyz=sqrt(z.xyz*z.xyz+(float3)(p[4]));",
75=>"int a=(int)p[4],b=(int)p[5];float t=z[a]-z[b];t=p[7]*(t-sqrt(t*t+p[6]));z[a]=z[a]-t;z[b]=z[b]+t;",
76=>"int a=(int)p[12];float4 off=vload4(0,p+4);float t=off[a]*p[9];if((int)p[10]==1)t=off[a]*((p[8]-1.0f)/p[8])*p[9];else if((int)p[10]==2)t=off[a]*p[9]/p[8];float q=z[a]-t;z[a]=(p[11]!=0?-1.0f:1.0f)*(p[13]==0?fabs(q):sqrt(q*q+p[13]))+t;",
77=>"float4 off=vload4(0,p+4);float m=p[9]!=0?p[8]-1.0f:1.0f;for(int a=0;a<4;a++)if(((int)p[10])&(1<<a))z[a]=p[8]*z[a]-off[a]*m;*de*=p[8];",
78=>"float3 a=vload4(0,p+4).xyz*0.017453292519943295f,c=cos(a),s=sin(a),q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;",

40=>"""
float3 period=vload4(0,p+4).xyz,lower=vload4(0,p+8).xyz;z.xyz-=period*floor((z.xyz-lower)/period);
""",
41=>"""
if(z.y>=p[4]*(.5f+.2f*sin(sign(p[5])*3.141592653589793f*(z.x+p[5]*.5f)/p[6])))z=(float4)(-p[5],p[4],0,z.w)-z;
""",
42=>"""
state->josHeight=p[4];state->josTweak=p[5];state->josMinDE=p[6];state->josSpheres=p[7];
""",
43=>"""
float3 signs=sign(z.xyz);z=fabs(z);float4 fo=vload4(0,p+4),gap=vload4(0,p+8),q=z,v=z;
 if(v.z>v.y){float t=v.y;v.y=v.z;v.z=t;}float t1=v.x-2*fo.x,t2=v.y-4*fo.x;float a=fmax(fabs(t1+fo.x)-fo.x,t2),b=fmax(t1-gap.x,v.y);q.x=fmin(fmin(a,b),v.x);
 v=p[12]!=0?q:z;if(v.x>v.z){float t=v.z;v.z=v.x;v.x=t;}t1=v.y-2*fo.y;t2=v.z-4*fo.y;a=fmax(fabs(t1+fo.y)-fo.y,t2);b=fmax(t1-gap.y,v.z);q.y=fmin(fmin(a,b),v.y);
 v=p[12]!=0?q:z;if(v.y>v.x){float t=v.x;v.x=v.y;v.y=t;}t1=v.z-2*fo.z;t2=v.x-4*fo.z;a=fmax(fabs(t1+fo.z)-fo.z,t2);b=fmax(t1-gap.z,v.x);q.z=fmin(fmin(a,b),v.z);z=q;z.xyz*=signs;
""",
44=>"""
float3 size=vload4(0,p+4).xyz;z.xyz=2.0f*clamp(z.xyz,-size,size)-z.xyz;
""",
45=>"""
float mul=fmax(p[4]/dot(z,z),1.0f);z*=mul;*de*=mul+p[5];state->pkRadius=p[6];
""",
46=>"""
state->metricMode=p[4];state->entryZ=z;state->entryRadius=length(z);float4 zz=z*z;state->metric=(int)p[4]==2?length(z):sqrt(((int)p[4]==1?zz.x+zz.y+zz.z:zz.x-zz.y-zz.z)+zz.y*zz.z/zz.x);
""",
47=>"""
z=mh_scator_map(z,p[4]!=0,vload4(0,p+5));
""",
48=>"""
state->logDistance=p[7];float r=p[7]!=0?state->entryRadius:state->metric;if(p[8]!=0){float4 zz=z*z;float rd=p[7]!=0||state->metricMode==2?length(z):sqrt((state->metricMode==1?zz.x+zz.y+zz.z:zz.x-zz.y-zz.z)+zz.y*zz.z/zz.x);float vec=p[9]*rd/(p[7]!=0?length(state->entryZ):r);*de=p[7]!=0?fmax(r,vec)*(*de)*2.0f*p[4]+p[5]:fmax(r*2.0f,vec)*(*de)*p[4]+p[5];}else *de=mh_scator_derivative(r,*de,p[4],p[5],p[7]!=0);if(p[7]==0){state->dist=.5f*r*log(r)/(*de);if(r>p[6])z.z+=100000.0f;}
""",
51=>"""
float inner=1.7320508075688772f/(1.0f+1.7320508075688772f);float4 b=z-(float4)(0,0,inner*.5f,0),c=z-(float4)(0,0,p[4],0);state->treeHeight=repeat_i==0?-100.0f:.4f*p[5];if((p[6]!=0&&dot(b,b)<inner*inner*.25f)||(z.z>state->treeHeight&&dot(c,c)>p[4]*p[4]))repeat_active=0;
""",
52=>"""
float4 d=z-(float4)(0,0,.5f,0);float inv=p[4]/dot(z,z);int sphere=z.z<state->treeHeight&&dot(d,d)>.25f;z*=inv;*de*=inv;if(sphere)state->events.x+=1;else{state->events.y+=1;z.z=1.0f-z.z;z*=1.7320508075688772f;*de*=1.7320508075688772f;z.z+=1.0f;float angle=3.141592653589793f/p[5],xx=z.x*cos(angle)+z.y*sin(angle),yy=-z.x*sin(angle)+z.y*cos(angle);z.x=xx;z.y=yy;}
""",
53=>"""
state->treeZ=z.z*p[5];float4 n1=(float4)(-.5f,-.8660254037844386f,0,0),n2=(float4)(-.5f,.8660254037844386f,0,0),t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0);float x=dot(z,-n2)*p[4]/1.7320508075688772f,y=dot(z,-n1)*p[4]/1.7320508075688772f;x-=floor(x);y-=floor(y);if(x+y>1){x=1-x;y=1-y;state->events.z+=1;}z=x*t1-y*t2;
""",
54=>"""
float4 t1=(float4)(.8660254037844386f,-.5f,0,0),t2=(float4)(-.8660254037844386f,-.5f,0,0),a=z-t1,b=z+t2;float l0=dot(z,z),l1=dot(a,a),l2=dot(b,b);if(l1<l0&&l1<l2)z-=t1*(2*dot(z,t1)-1);else if(l2<l0&&l2<l1)z-=t2*(2*dot(z,t2)+1);z.z=state->treeZ;
""",
55=>"""
float d=length(z-(float4)(0,0,.5f,0))-.5f;state->events.w=d;d/=p[4]*2.22f*(*de);state->dist=p[5]!=0?fmin(state->dist,d):d;*color+=dot(state->events,vload4(0,p+6));
""",
56=>"*color=fmin(*color,length((float4)(z.xyz,dot(z,z))));",
57=>"state->dist=fmax(fabs(z.x),fmax(fabs(z.y),fabs(z.z)))/(*de);",
58=>"""
if(p[16]!=0){float3 q=z.xyz;z.xyz=(float3)(dot(vload4(0,p+4).xyz,q),dot(vload4(0,p+8).xyz,q),dot(vload4(0,p+12).xyz,q));}
""",59=>"""
int slot=(int)p[4];if(p[5]!=0)z=state->snapshots[slot];else{state->snapshots[slot]=z;if(p[6]!=0)state->snapshots[2]=(float4)(0);}
""",
60=>"""
float4 q=z;q.x-=p[4];float r=length(q)+p[4],d=.5f*log(r)*r/(*de);state->dist=p[5]!=0?fmin(state->dist,d):d;state->customDistance=p[6];
""",
61=>"""
float4 za=i==(int)p[5]?z:(float4)(0),zb=i==(int)p[6]?z:(float4)(0);z=z*p[4]+za*p[7]+zb*p[8];*de*=p[4];
""",
62=>"""
float4 old=state->snapshots[0],zc=state->snapshots[1],weights=vload4(0,p+5),bias=vload4(0,p+9);float rr=dot(state->snapshots[2],state->snapshots[2]),add=0;if(p[4]!=0){for(int a=0;a<3;a++)if(zc[a]!=old[a])add+=weights[a]*(fabs(zc[a])-bias[a]);if(rr<p[15])add+=rr<p[14]?p[13]*(p[14]-rr)+p[16]*(p[15]-p[14]):p[16]*(p[15]-rr);}else{for(int a=0;a<3;a++)if(zc[a]!=old[a])add+=weights[a];if(rr<p[14])add+=p[13];else if(rr<p[15])add+=p[16];}*color+=add;
""",
63=>"""
float4 c=cv;if(p[5]!=0){if(state->scatorCSet==0){state->scatorC=cv;state->scatorCSet=1;}c=state->scatorC;}int o=(int)p[4];c=(float4)(o==0?c.xyz:o==1?c.xzy:o==2?c.yxz:o==3?c.yzx:o==4?c.zxy:c.zyx,c.w);if(p[5]!=0)state->scatorC=c;z+=c*vload4(0,p+6);
""",
64=>"""
if(p[9]==0)state->entryRadius=length(z);state->entryZ=z;float r=state->entryRadius;
if(p[8]!=0){float t=dot(z,z);t=t*t*t*r;*de=(t*(*de)*8.0f+1.0f)*p[6];}
else *de=pow(r,p[4]-p[5])*(*de)*(p[10]!=0?fabs(p[4]):p[4])*p[6]+p[7];
""",
65=>"""
float r=state->entryRadius,power=p[5];float3 a=(float3)(p[6],p[7],p[8]),s=(float3)(p[9],p[10],p[11]);int mode=(int)p[4];
if(r==0.0f){z=(float4)(0);}
else if(mode==0){float az=(atan2(z.y,z.x)+a.x)*(power-1),ay=(atan2(z.z,z.x)+a.y)*(power-1),ax=(atan2(z.z,z.y)+a.z)*(power-1);float3 q=z.xyz;
float x=q.x*cos(az)-q.y*sin(az),y=q.x*sin(az)+q.y*cos(az);q.x=x;q.y=y;
x=q.x*cos(ay)+q.z*sin(ay);float zz=-q.x*sin(ay)+q.z*cos(ay);q.x=x;q.z=zz;
y=q.y*cos(ax)-q.z*sin(ax);zz=q.y*sin(ax)+q.z*cos(ax);q.y=y;q.z=zz;z.xyz=q;z*=pow(r,power-1);}
else if(mode==2){float4 q=z,z2=z*z,z4=z2*z2;float k3=z2.x+z2.y;
if(k3==0){z.xyz=(float3)(0,0,pow(z.z,8.0f)*s.z);}
else{float t=k3*k3;t=t*t*t*k3;float k2=s.x/sqrt(t);t=z2.x*z2.y;float k1=z4.x+z4.y+z4.z-6.0f*z2.z*k3+2.0f*t,k4=k3-z2.z,k12=k1*k2;
z.x=s.y*64.0f*q.x*q.y*q.z*k4*(z2.x-z2.y)*(z4.x-6.0f*t+z4.y)*k12;
z.y=-8.0f*q.z*k4*(z4.x*z4.x-28.0f*t*(z4.x+z4.y)+70.0f*z4.x*z4.y+z4.y*z4.y)*k12;
z.z=(-16.0f*z2.z*k3*k4*k4+k1*k1)*s.z;}}
else if(mode==4){float th=(acos(clamp(z.z/r,-1.0f,1.0f))+a.y)*power*s.x,ph=atan(z.y/z.x)+a.x;
z=r*(float4)(sin(th)*cos(ph),sin(ph)*sin(th),cos(th),0);
if(z.x*z.x+z.y*z.y==0){z.y=z.z*z.z;z.z=0;}
th=acos(clamp(z.z/r,-1.0f,1.0f))+a.z;ph=atan(z.y/z.x)*power*s.y;z=pow(r,power)*(float4)(sin(th)*cos(ph),sin(ph)*sin(th),cos(th),0);}
else{float t=clamp(z.z/r,-1.0f,1.0f);int lat=(int)p[12];float th=lat==0?asin(t):lat==1?acos(t):acos(t)*(1.0f-p[13])+asin(t)*p[13];
if(mode==1){th=(th+a.y)*power;float ph=(int)p[14]==0?atan2(z.y,z.x):(int)p[14]==1?atan2(z.y*z.y,z.x*z.x):atan2(z.x,sqrt(z.x*z.x+z.y*z.y));if(p[15]!=0&&z.y<0)ph=-ph;ph=(ph+a.x)*power;float rp=pow(r,power-1)*r;z.xyz=(float3)(cos(th)*cos(ph)*rp,cos(th)*sin(ph)*rp,sin(th)*rp);}
else{th*=power*s.y;float ph=atan2(z.x,z.y)*power*s.x;z.xyz=(float3)(sin(th)*sin(ph),sin(th)*cos(ph),cos(th));z*=pow(r,power);}}
""",
66=>"""
int mode=(int)p[4];float4 q=z,zz=z*z;
if(mode==0){float t=1.0f-zz.z/(zz.x+zz.y);z.xyz=(float3)((zz.x-zz.y)*t,2.0f*q.x*q.y*t,-2.0f*q.z*sqrt(zz.x+zz.y));}
else if(mode==1||mode==2){int a=mode==1?0:1,b=mode==1?2:0,c=mode==1?1:2;float m=zz[a]+zz[b];
if(m==0){z[a]=-zz[c];z[c]=0;}else{float t=(mode==1?-1.0f:1.0f)*(m-zz[c]);z[c]=2.0f*sqrt(m)*q[c];m=t/m;t=2.0f*q[a]*q[b]*m;if(mode==1){z[b]=(zz[b]-zz[a])*m;z[a]=p[5]!=0?-t:t;}else{z[a]=(zz[a]-zz[b])*m;z[b]=p[5]!=0?-t:t;}if(p[6]!=0){if(p[7]!=0)state->phase=-state->phase;z[c]*=state->phase;state->phase=-state->phase;}}}
else if(mode>=3&&mode<=6){zz*=state->squareWeights;float4 s=state->productWeights,v=z;
if(mode==3){float x=zz.x-zz.y-zz.z;v.x=(p[5]!=0?fabs(x):x)*-s.x*.5f;q=fabs(q);v.y=q.x*q.y*-s.y;v.z=q.x*q.z*-s.z;}
else if(mode==4){v.x=zz.x-s.x*q.y*q.z;v.y=zz.z+s.y*q.x*q.y;v.z=zz.y-s.z*q.x*q.z;}
else if(mode==5){v.x=zz.x+s.x*q.y*q.z;v.y=-zz.y-s.y*q.x*q.z;v.z=-zz.z+s.z*q.x*q.y;*de+=1.0f;}
else{q=fabs(q);v.x=(zz.x-zz.y-zz.z)*s.x*.5f-q.x;v.y=q.x*q.y*s.y-q.y;v.z=q.x*q.z*s.z-q.z;}z=v;}
else if(mode==7){float rr=zz.x+zz.y,th=atan2(q.z,sqrt(rr)),ph=atan2(q.y,q.x)*2.0f+3.141592653589793f;rr+=zz.z;int lat=(int)p[8];float tp=lat==0?th+4.71238898038469f:2.0f*th+(lat==1?.7853981633974483f:lat==2?1.5707963267948966f:3.141592653589793f);float st=rr*sin(tp);z.xyz=(float3)(st*cos(ph),st*sin(ph),rr*cos(tp));}
else if(mode==9){if(zz.x+zz.y==0){q.y=zz.z;q.z=0;zz=q*q;}float xy=zz.x+zz.y;if(xy==0){z.xyz=(float3)(0);}else{float t=1.0f-zz.z/xy;z.xyz=(float3)((zz.x-zz.y)*t,2*q.x*q.y*t,(p[5]!=0?2.0f:-2.0f)*q.z*sqrt(xy));}}
else {float xy=sqrt(zz.x+zz.y),t1=atan2(xy,q.z),t2=-atan2(xy,-q.z),ph=atan2(q.y,q.x)*p[9],rr=dot(q,q),si=sin(2.0f*t1);z.xyz=(float3)(si*cos(2.0f*ph),si*sin(2.0f*ph),-cos(t1+t2));z*=rr;}

""",
67=>"""
int o=(int)p[4];z=(float4)(o==0?z.xyz:o==1?z.xzy:o==2?z.yxz:o==3?z.yzx:o==4?z.zxy:z.zyx,z.w);
""",
68=>"""
if(p[4]!=0)state->productWeights=vload4(0,p+5);else state->squareWeights=vload4(0,p+5);
""",
69=>"""
state->entryRadius=p[4]!=0?length(z.xyz):length(z);state->entryZ=z;*de=*de*2.0f*state->entryRadius+p[5];
""",
70=>"""
float rr=dot(z.xyz,z.xyz),xy=length(z.xy),th=atan2(xy,z.z)*p[4]+atan2(xy,-z.z)*p[5],ph=atan2(z.y,z.x);ph=ph*p[6]+(p[7]!=0?3.141592653589793f-ph:atan2(-z.y,z.x));z.xyz=rr*(float3)(sin(th)*cos(ph),sin(th)*sin(ph),cos(th));
""",
71=>"""
float power=p[4];if(i>=(int)p[6]&&i<(int)p[7]&&p[7]!=p[6])power+=p[5]*(i-p[6])/(p[7]-p[6]);if(i>=(int)p[7])power+=p[5];float r=length(z),th=(asin(clamp(z.z/r,-1.0f,1.0f))+p[9])*power,ph=(atan2(z.y,z.x)+p[8])*power,rp=pow(r,power-1);*de=rp*(*de)*power+1;rp*=r;if(r==0)z=(float4)(0);else z=rp*(float4)(cos(th)*cos(ph),cos(th)*sin(ph),sin(th),0);
""",
72=>"""
float4 q=z;float den=(int)p[4]==0?dot(q,q):(int)p[4]==1?length(q):state->entryRadius;q.x=-q.x;q.z=-q.z;q*=vload4(0,p+5)/den;*de+=1.0f/(*de);z=(z+q)*p[9];*de*=p[9];
""",
73=>"""
float r=length(z),d=r>1?.5f*log(r)*r/(*de):p[4];state->dist=i>=(int)p[5]&&i<(int)p[6]?fmin(state->dist,d):d;state->customDistance=1;
""",
_=>HybridStepCode.Code(op)};
public static string Emit(OrbitStep step){
if(step is PairMagnitudeStep pair&&(pair.Mode<2||pair.Mode>5)||step is SignedSeedAddStep seed&&(seed.AbsoluteMask<0||seed.AbsoluteMask>7)||step is TreeGeometryStep geom&&(geom.Children<4||geom.Children>256||geom.Order<=2||geom.MinimumScale<=0)||step is SectorModuloStep sector&&(sector.Children<4||sector.Children>256)||step is ChildSphereInverseStep child&&(child.Children<4||child.Children>256)||step is TreeV2StopStep stop&&(stop.K<=0||stop.BufferRadius<=0)||step is TreeV2InverseStep inverse&&(inverse.K<=0||inverse.RotationDivisor==0)||step is TreeV2DistanceStep distance&&distance.DEScale==0)throw new ArgumentException("Invalid magnitude mode, tree geometry, radius or inversion parameter.");

if(step is AsymmetricFoldStep aaf&&(aaf.Mask<0||aaf.Mask>15)||step is CylinderMetricStep cym&&(cym.HalfHeight<0||cym.ZWeight<0||cym.Power<=0)||step is MetricSphereScaleStep mss&&(mss.Minimum<0||mss.Maximum<=0||mss.Maximum<mss.Minimum||mss.Metric<0||mss.Metric>2||mss.Power<=0)||step is SmoothAxisReflectStep sar&&(sar.Sharpness<=0||sar.Mask<0||sar.Mask>15)||step is RadiusAxisSeedStep ras&&!Enum.IsDefined(ras.Axis)||step is ClampedReciprocalStep cr&&(cr.Minimum<0||cr.Maximum<=0||cr.Maximum<cr.Minimum))throw new ArgumentException("Invalid axis fold or radius metric.");
if(step is PolarBasisStep pb&&(pb.Power<=0||pb.Latitude<0||pb.Latitude>2||pb.Output<0||pb.Output>1||pb.Stages<0||pb.Stages>7||pb.TargetStart<0||pb.TargetStop<pb.TargetStart)||step is SnapshotBlendStep ssb&&(ssb.Slot<0||ssb.Slot>2)||step is CachedTrigAxisStep ca&&!Enum.IsDefined(ca.Axis)||step is CachedTrigScaleStep cts&&(cts.Mask<0||cts.Mask>15)||step is SignedAxisInsetStep ins&&(ins.Mask<0||ins.Mask>15))throw new ArgumentException("Invalid cached polar basis or axes.");

if(step is MagnitudeSortPairStep ms&&(!Enum.IsDefined(ms.A)||!Enum.IsDefined(ms.B)||ms.A==ms.B)||step is AlignAxisSignStep al&&(!Enum.IsDefined(al.Reference)||!Enum.IsDefined(al.Target)||al.Reference==al.Target))throw new ArgumentException("Invalid coordinate pair.");
if(step is PreviousOrbitConstantStep pr&&(pr.Reset<0||pr.SaveStart<0)||step is PolarPowerSumStep psum&&(psum.Mask<1||psum.Mask>15)||step is PowerSumDerivativeStep dsumm&&(dsumm.Mask<1||dsumm.Mask>15)||step is AngularRadiusStep ha&&(ha.PowerMask<0||ha.PowerMask>7||ha.RadiusFactor<=0))throw new ArgumentException("Invalid memory, power mask or harmonic radius.");

if(step is RadialDerivativeBoundStep db&&(db.Power<=0||db.Mode<0||db.Mode>2)||step is FeedbackPolarStep fb&&(fb.Power<=0||fb.SecondPower<=0)||step is SnapshotDifferenceStep sd&&(sd.Slot<0||sd.Slot>2))throw new ArgumentException("Invalid feedback derivative, power or snapshot.");
if(step is PolarCoordinateStep pc2&&(pc2.Latitude<0||pc2.Latitude>2||pc2.Output<0||pc2.Output>3||pc2.LatitudeAxis<0||pc2.LatitudeAxis>2||pc2.AzimuthAxis<1||pc2.AzimuthAxis>2||pc2.RadiusPower==0)||step is AxisRemainderStep ar2&&(!Enum.IsDefined(ar2.Axis)||ar2.Period<=0))throw new ArgumentException("Invalid polar coordinate or remainder parameter.");
if(step is NormalizedTrigPowerStep nt&&nt.Power<=0)throw new ArgumentException("Power must be positive.");if(step is ShortestSnapshotStep shortest&&(shortest.Slot<0||shortest.Slot>2))throw new ArgumentException("Snapshot slot must be0-2.");if(step is AxisTrigPower4DStep a4&&(a4.Power<=0||a4.RadiusScale<=0||a4.InverseCosMask<0||a4.InverseCosMask>15||a4.OutputCosMask<0||a4.OutputCosMask>15))throw new ArgumentException("Invalid 4D power, radius scale or axis mask.");
if(step is RationalFoldStep rf&&(rf.Mask<0||rf.Mask>7))throw new ArgumentException("Invalid variable-fold mask.");
if(step is PolarFirstStageStep p1&&(p1.Power<=0||p1.Order<0||p1.Order>5)||step is PolarSecondStageStep p2&&(p2.Power<=0||p2.Order<0||p2.Order>5))throw new ArgumentException("Invalid staged polar power or axis order.");
if(step is BristorProductStep bp&&(bp.PreAbsMask<0||bp.PreAbsMask>7||bp.CrossAbsMask<0||bp.CrossAbsMask>7||bp.SignFlags<0||bp.SignFlags>7))throw new ArgumentException("Invalid Bristorbrot mask.");if(step is FoldedPolarPowerStep fp&&(fp.Power<=0||fp.Latitude<0||fp.Latitude>1||fp.PhaseMode<0||fp.PhaseMode>3||fp.PhaseStart<0||fp.PhaseStop<fp.PhaseStart))throw new ArgumentException("Invalid polar power or phase window.");if(step is AxisTrigPowerStep at&&(at.Power<=0||at.RadiusScale<=0||at.RadiusScale>1||at.InverseCosMask<0||at.InverseCosMask>7||at.OutputCosMask<0||at.OutputCosMask>7||at.AbsMask<0||at.AbsMask>7))throw new ArgumentException("Invalid axis trigonometric power: Radius Scale must be in (0,1].");

if(step is PlanarFoldStep pf2&&(!Enum.IsDefined(pf2.Kind)||pf2.ColorRule<0||pf2.ColorRule>4||pf2.Mask<0||pf2.Mask>15)||step is MetricSphereFoldStep sf2&&(sf2.Minimum<0||sf2.Maximum<=0||sf2.Minimum>sf2.Maximum||sf2.ZWeight<0))throw new ArgumentException("Invalid planar fold or radius metric.");if(step is PositiveAxisClampStep pc&&(!Enum.IsDefined(pc.Condition)||pc.Mask<0||pc.Mask>15)||step is AxisShearStep sh&&!Enum.IsDefined(sh.Source)||step is CornerScaleStep cs&&cs.Scale==0)throw new ArgumentException("Invalid conditional clamp, shear or corner scale.");if(step is IterationAxisOffsetStep it&&!Enum.IsDefined(it.Axis))throw new ArgumentException("Unknown iteration offset axis.");if(step is RadialScaleStep rad&&(rad.Minimum<0||rad.Maximum<=0||rad.Minimum>rad.Maximum||rad.Scale==0))throw new ArgumentException("Invalid reciprocal radial scale.");if(step is IterationRotationStep rot&&(rot.Start<0||rot.Stop<rot.Start))throw new ArgumentException("Invalid rotation ramp.");if(step is AbsOffsetFoldStep ab&&(ab.Mask<0||ab.Mask>15)||step is RestoreFoldSignsStep rs&&(rs.Mask<0||rs.Mask>7)||step is SymmetricConstantStep sym&&(sym.AbsoluteMask<0||sym.AbsoluteMask>7))throw new ArgumentException("Invalid Kali axes mask.");if(step is PoweredSphereFoldStep ps&&(ps.Minimum<=0||ps.Maximum<ps.Minimum||ps.Power<=0||ps.CombinedScale&&(ps.Maximum!=1||ps.Center is not null&&ps.Center!=new Vec4())))throw new ArgumentException("Invalid powered radius fold.");
if(step is SmoothSphereFoldStep ss&&(ss.Minimum<=0||ss.Maximum<ss.Minimum||ss.Sharpness<=0)||step is SmoothBoxFoldStep sb&&(sb.Limit<0||sb.Sharpness<=0))throw new ArgumentException("Invalid smooth fold.");
if(step is FoldSnapshotStep fs&&(fs.Mask<0||fs.Mask>15)||step is DonutSeedStep ds&&(ds.BlendMask<0||ds.BlendMask>15))throw new ArgumentException("Invalid axes mask.");
if(step is ReciprocalBlendStep rb&&(rb.RadiusMode<0||rb.RadiusMode>2))throw new ArgumentException("Unknown reciprocal radius mode.");if(step is VaryBulbPowerStep vp&&(vp.Power<=0||vp.Power+vp.Variation<=0||vp.Start<0))throw new ArgumentException("Invalid positive power ramp.");if(step is WindowedLogDistanceStep wd&&(wd.MinimumStart<0||wd.MinimumStop<wd.MinimumStart))throw new ArgumentException("Invalid minimum-distance window.");if(step is PowerDerivativeStep pd&&(!double.IsFinite(pd.Power)||(pd.AbsolutePower?pd.Power==0:pd.Power<=0)))throw new ArgumentException("Power must be positive.");if(step is BulbCoordinateMapStep bm&&(!Enum.IsDefined(bm.Kind)||bm.Latitude<0||bm.Latitude>2||bm.Power<=0||!double.IsFinite(bm.Power)||bm.Azimuth<0||bm.Azimuth>2))throw new ArgumentException("Invalid coordinate algebra, latitude or power.");if(step is QuadraticBulbMapStep qm&&(!Enum.IsDefined(qm.Kind)||qm.LatitudeMode<0||qm.LatitudeMode>3))throw new ArgumentException("Unknown quadratic algebra or latitude.");if(step is AxisPermutationStep ap&&(ap.Order<0||ap.Order>5))throw new ArgumentException("Unknown axis order.");if(step is SmoothAbsoluteStep sa&&sa.Smoothing<0||step is SmoothSortPairStep sp&&(sp.Smoothing<0||!Enum.IsDefined(sp.A)||!Enum.IsDefined(sp.B)))throw new ArgumentException("Invalid smooth operation.");if(step is OffsetAxisFoldStep af&&(af.Scale==0||af.Smoothing<0||af.Scaling<0||af.Scaling>2||!Enum.IsDefined(af.Axis)))throw new ArgumentException("Invalid offset fold.");if(step is AffineOffsetStep ao&&(ao.Scale==0||ao.Mask<0||ao.Mask>15))throw new ArgumentException("Invalid affine scale or axes.");if(step is PolygonPlaneFoldStep pf&&(pf.Sides<1||pf.A==pf.B||!Enum.IsDefined(pf.A)||!Enum.IsDefined(pf.B))||step is RemainderOffsetStep ro&&(ro.Period<=0||!Enum.IsDefined(ro.Axis)))throw new ArgumentException("Invalid plane or remainder fold.");if(step is PrimitiveDistanceStep prim&&(prim.Metric<0||prim.Metric>2)||step is SineSeparationStep sine&&sine.Width<=0||step is PositiveReflectStep refl&&!Enum.IsDefined(refl.Axis)||step is PositiveDiagonalStep diag&&(!Enum.IsDefined(diag.A)||!Enum.IsDefined(diag.B)||diag.A==diag.B))throw new ArgumentException("Invalid primitive metric, separation width or fold axes.");if(step is LatticeRemainderStep lr && lr.Period<=0 || step is LegacyCellWrapStep lc && (lc.Height<=0 || (lc.Box??new(1,1,1)).X<=0 || (lc.Box??new(1,1,1)).Y<=0 || (lc.Box??new(1,1,1)).Z<=0) || step is TwoAxisSeparationStep ts && ts.Width<=0 || step is PlaneDEStep pdx && pdx.MinimumDE<=0)throw new ArgumentException("Cell periods, height, sine width and minimum DE must be positive.");if(step is SignedAxisOffsetStep sax&&!Enum.IsDefined(sax.Axis))throw new ArgumentException("Invalid axis.");if(step is NearestCellWrapStep nc&&(nc.Period.X<=0||nc.Period.Y<=0||nc.Period.Z<=0||nc.Mask<0||nc.Mask>7)||step is LpNormScaleStep lp&&(lp.Power<=0||lp.Exponent<=0||lp.Minimum<=0||lp.Scale<=0)||step is TubePlaneDistanceStep td&&(td.Metric<0||td.Metric>3)||step is ProductDistanceStep prod&&prod.DenominatorOffset<=0)throw new ArgumentException("Invalid cell period, Lp exponent or distance metric.");if(step is QuadraticFoldSmoothStep qs&&(qs.Limits.X<=0||qs.Limits.Y<=0||qs.Limits.Z<=0)||step is InvertedCPixelStep ic&&ic.Multiplier==new Vec4()||step is ReciprocalRangeStep rr2&&(rr2.Minimum<0||rr2.Maximum<=rr2.Minimum||rr2.Inner<0||rr2.Outer<0)||step is BiasedSphereScaleStep bs&&(bs.Minimum<=0||bs.Maximum<bs.Minimum)||step is FoldScaleColorStep fc&&(fc.Mode<0||fc.Mode>2))throw new ArgumentException("Invalid smoothing, reciprocal or color parameters.");if(step is HybridSeedAddStep h&&(h.Order<0||h.Order>5||h.Scope<0||h.Scope>2)||step is HybridSnapshotStep hs&&(hs.Mode<0||hs.Mode>4)||step is HybridColorStep hc&&(hc.Mode<0||hc.Mode>5)||step is AxisResetStep ar&&(ar.Axis<0||ar.Axis>3)||step is MultiPolarMapStep mp&&(mp.Order<0||mp.Order>5||mp.Power<=0)||step is RotatedAxisFoldStep ra&&(ra.Axis<0||ra.Axis>2))throw new ArgumentException("Invalid hybrid helper mode or axis.");if(step is SinusoidalAxisOffsetStep so&&(so.Axis<0||so.Axis>3||so.Divisor==0)||step is SurfFoldSwitchStep sw&&(sw.Start<0||sw.Stop<sw.Start))throw new ArgumentException("Invalid image Hybrid helper parameters.");var p=new float[32];if(!Pack(step,p))throw new ArgumentException("Unknown orbit step.");if(p.Any(x=>!float.IsFinite(x)))throw new ArgumentException("Orbit parameters must be finite FP32 values.");if(step is OrbitCaptureStep cap && (cap.Slot<0||cap.Slot>2))throw new ArgumentException("Orbit snapshot slot must be 0–2.");if(step is PermutedCPixelStep cp && (cp.Order<0||cp.Order>5))throw new ArgumentException("Unknown constant axis order.");if(step is MetricDistanceStep md && (md.DistanceModel<0||md.DistanceModel>1))throw new ArgumentException("Unknown scator distance model.");if(step is ScatorMetricStep m && (m.Mode<0||m.Mode>2))throw new ArgumentException("Unknown scator metric.");if(step is PeriodicWrapStep w && (w.Period.X<=0||w.Period.Y<=0||w.Period.Z<=0))throw new ArgumentException("Wrap periods must be positive.");if(step is SeparationFoldStep f && f.Width<=0)throw new ArgumentException("Separation width must be positive.");if(step is SpherePlaneInverseStep v && v.RotationDivisor==0)throw new ArgumentException("Rotation divisor must be nonzero.");if(step is OfficialHybridScheduleStep or PreparedIfsPlaneFoldStep)return "{float p[32]={"+string.Join(",",p.Select(v=>{string t=v.ToString("R",CultureInfo.InvariantCulture);return t+(t.Contains('.')||t.Contains('E')?"":".0")+"f";}))+"};"+Code((int)p[0])+"}";string code=Regex.Replace(Code((int)p[0]),@"vload4\(0,p\+(\d+)\)",m=>{int k=int.Parse(m.Groups[1].Value);return "(float4)("+string.Join(",",p.Skip(k).Take(4).Select(x=>x.ToString("0.0################E+0",CultureInfo.InvariantCulture)+"f"))+")";});string emitted=Regex.Replace(code,@"p\[(\d+)\]",m=>"("+p[int.Parse(m.Groups[1].Value)].ToString("0.0################E+0",CultureInfo.InvariantCulture)+"f)");return (p[0]>=171&&p[0]<=231||p[0]>=79&&p[0]<=97||p[0] is 107 or 108||p[0]>=138&&p[0]<=144)?"\n#pragma OPENCL FP_CONTRACT OFF\n"+emitted+"\n":emitted;}
public static void ValidateRepeat(OrbitProgram p,bool requireComplete=true){if(NineHybridCode.IsNine(p)){NineHybridCode.Validate(p);return;}if(p.Steps.Any(s=>s is OfficialHybridScheduleStep or OfficialHybridSlotBeginStep or OfficialHybridSlotEndStep)&&(p.Steps.FirstOrDefault() is not OfficialHybridScheduleStep||p.Steps.Count(s=>s is OfficialHybridScheduleStep)!=1))throw new ArgumentException("Place exactly one Official Hybrid Schedule first, before its slot blocks.");bool inside=false,slot=false,officialSlot=false;int repeatKind=0;foreach(var s in p.Steps){
if(s is OfficialHybridScheduleStep hs){if(slot||inside||officialSlot||!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop!=int.MaxValue||hs.A<0||hs.B<0||hs.C<0||hs.A+hs.B+hs.C<1||Math.Max(hs.A,Math.Max(hs.B,hs.C))>65536||hs.RepeatFrom<0||hs.RepeatFrom>2||hs.EnabledMask<1||hs.EnabledMask>7)throw new ArgumentException("Invalid official schedule.");var starts=hs.Starts??new();var stops=hs.Stops??new(250,250,250);for(int a=0;a<3;a++){double x=a==0?starts.X:a==1?starts.Y:starts.Z,y=a==0?stops.X:a==1?stops.Y:stops.Z;if(!double.IsFinite(x)||!double.IsFinite(y)||x<0||y<x||y>65536||x!=Math.Floor(x)||y!=Math.Floor(y))throw new ArgumentException("Official slot windows must be integral inclusive bounds.");}}
if(s is OfficialHybridSlotBeginStep os){if(slot||inside||officialSlot||os.Slot<0||os.Slot>2)throw new ArgumentException("Invalid official slot block.");officialSlot=true;}else if(s is OfficialHybridSlotEndStep){if(!officialSlot||!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop!=int.MaxValue)throw new ArgumentException("Invalid official slot end.");officialSlot=false;}if(officialSlot&&s is RepeatBeginStep or StageRepeatBeginStep or HybridSlotBeginStep)throw new ArgumentException("Nested official slot repeats are unsupported.");if(s is HybridSlotBeginStep h){if(slot||inside||h.ARepeats<0||h.BRepeats<0||h.ARepeats+h.BRepeats<1||h.ARepeats>256||h.BRepeats>256||h.Slot<0||h.Slot>1)throw new ArgumentException("Invalid unnested two-slot Hybrid schedule.");slot=true;}else if(s is HybridSlotEndStep){if(!slot||inside||!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop!=int.MaxValue)throw new ArgumentException("Slot end must be enabled and untimed.");slot=false;}if(slot && s is RepeatBeginStep or StageRepeatBeginStep)throw new ArgumentException("Inner repeats in slot blocks are not supported.");if(s is TreeV2StopStep or TreeV2InverseStep or TreeHexScaleStep or TreeRecurseStep or SectorModuloStep or ChildSphereInverseStep or TreeRecursionSelectStep or TreeBendUpdateStep or TreeOrbitColorStep or TreeMinimumTrapStep && s.Window.Enabled && !inside)throw new ArgumentException("Tree inner operations require a Repeat block.");if(s is LatticeRestoreStep && s.Window.Enabled && !inside)throw new ArgumentException("Lattice restore requires a Repeat block.");if(s is FoldConditionColorStep fc && (fc.Mode<0||fc.Mode>2||fc.Start<0||fc.Stop<fc.Start||!inside))throw new ArgumentException("Fold condition color needs a Repeat block and valid event window.");if(s is SphereTreeStopStep && s.Window.Enabled && !inside)throw new ArgumentException("Sphere Tree Stop Test requires a Repeat block.");if(s is StageRepeatBeginStep sb){if(inside||sb.Count<0||sb.Count>256)throw new ArgumentException("Stage Repeat supports unnested count 0–256.");inside=true;repeatKind=1;}else if(s is StageRepeatEndStep){if(!inside||repeatKind!=1||!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop!=int.MaxValue)throw new ArgumentException("Stage End needs matching untimed Begin.");inside=false;repeatKind=0;}else if(s is RepeatBeginStep b){if(inside||!b.Window.Enabled||b.Window.Start!=0||b.Window.Stop!=int.MaxValue||b.Count<1||b.Count>256)throw new ArgumentException("Repeat must be enabled, unnested, untimed and have 1–256 passes.");inside=true;}else if(s is RepeatEndStep){if(!inside||repeatKind!=0||!s.Window.Enabled||s.Window.Start!=0||s.Window.Stop!=int.MaxValue)throw new ArgumentException("Repeat End requires an enabled, untimed matching Begin.");inside=false;}}if(officialSlot&&requireComplete)throw new ArgumentException("Missing Official Slot End.");if(slot&&requireComplete)throw new ArgumentException("Missing Hybrid Slot End.");if(inside&&requireComplete)throw new ArgumentException("Missing Repeat End.");}
}
