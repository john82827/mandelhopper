// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public static class InstructionPacking
{
 public const int Stride=32;
 public static float[] Pack(OrbitProgram program)
 {
  OpenClEmitter.Body(program,false);var all=new List<float>();var officialPayload=new List<float>();
  foreach(var step in program.Steps){var d=new float[Stride];d[1]=step.Window.Enabled?1:0;d[2]=step.Window.Start;d[3]=step.Window.Stop;
   void V(int k,Vec4 v){d[k]=(float)v.X;d[k+1]=(float)v.Y;d[k+2]=(float)v.Z;d[k+3]=(float)v.W;}
   int Mask(bool x,bool y,bool z,bool w)=>(x?1:0)|(y?2:0)|(z?4:0)|(w?8:0);
   switch(step){
    case OfficialKernelStep t:t.ValidateBinding();d[0]=257;d[4]=t.FormulaId;d[5]=program.Steps.Count*Stride+officialPayload.Count;d[6]=t.AnalyticFunction;d[7]=t.DeType;var words=new float[t.ParameterBlock.Length/4];Buffer.BlockCopy(t.ParameterBlock,0,words,0,t.ParameterBlock.Length);officialPayload.AddRange(words);break;
    case TranslateStep t:d[0]=0;V(4,t.Offset);break;
    case AbsoluteStep t:d[0]=1;d[4]=Mask(t.X,t.Y,t.Z,t.W);break;
    case BoxFoldStep t:d[0]=2;d[4]=(float)t.Limit;d[5]=(float)t.Value;V(6,t.EventColor??new());break;
    case TgladFoldStep t:d[0]=3;V(4,t.Limit);d[8]=Mask(t.X,t.Y,t.Z,t.W);break;
    case SphericalFoldStep t:d[0]=4;d[4]=(float)t.MinRadiusSquared;d[5]=(float)t.FixedRadiusSquared;V(6,t.Center??new());d[10]=(float)t.InnerColor;d[11]=(float)t.OuterColor;break;
    case ScaleStep t:d[0]=5;d[4]=(float)t.Factor;d[5]=(int)t.Derivative;break;
    case MatrixRotationStep t:d[0]=6;V(4,t.RowX);V(8,t.RowY);V(12,t.RowZ);break;
    case SortPairStep t:d[0]=7;d[4]=(int)t.A;d[5]=(int)t.B;d[6]=(float)t.EventColor;break;
    case TetraPairStep t:d[0]=8;d[4]=(int)t.A;d[5]=(int)t.B;break;
    case ConditionalOffsetStep t:d[0]=9;d[4]=(int)t.Axis;d[5]=(float)t.Threshold;d[6]=(float)t.Offset;break;
    case CPixelStep t:d[0]=10;V(4,t.Multiplier);break;
    case BulbPowerStep t:d[0]=11;d[4]=(float)t.Power;d[5]=(float)t.AlphaRadians;d[6]=(float)t.BetaRadians;d[7]=t.UseEntryRadius?1:0;break;
    case PolynomialStep t:d[0]=12;d[4]=(int)t.Kind;break;
    case PlaneRotationStep t:d[0]=13;d[4]=(int)t.A;d[5]=(int)t.B;d[6]=(float)t.Degrees;break;
    case DerivativeAffineStep t:d[0]=14;d[4]=(float)t.Factor;d[5]=(float)t.Offset;break;
    case RadiusDerivativeStep t:d[0]=15;d[4]=(float)t.Power;break;
    case QuadraticStep t:d[0]=16;d[4]=(int)t.Kind;V(5,t.Weights);break;
    case ComponentScaleStep t:d[0]=17;V(4,t.Multiplier);d[8]=t.CorrectDE?1:0;d[9]=(float)t.Blend;break;
    case ConstantAxisStep t:d[0]=18;d[4]=(int)t.Target;d[5]=(int)t.Source;d[6]=(float)t.Factor;break;
    case EulerRotationStep t:d[0]=19;V(4,t.Degrees);break;
    case NearestVertexStep t:d[0]=20;d[4]=(float)t.Scale;V(5,t.VertexFactors??new(1,1,1,1));d[9]=t.UseFactors?1:0;break;
    case ThresholdInversionStep t:d[0]=21;d[4]=(float)t.MinRadiusSquared;d[5]=(float)t.MaxRadiusSquared;break;
    case ReciprocalInversionStep t:d[0]=22;d[4]=(float)t.Numerator;break;
    case AxisTranslationStep t:d[0]=23;d[4]=(int)t.Axis;d[5]=(float)t.Offset;break;
    case PlaneBulbStep t:d[0]=24;d[4]=(int)t.Kind;break;
    case AxisScaleStep t:d[0]=25;d[4]=(int)t.Axis;d[5]=(float)t.Factor;break;
    case BenesiMapStep t:d[0]=26;V(4,t.Offset);d[8]=t.FixedSign?1:0;break;
    case XenodreambuiePowerStep t:d[0]=27;d[4]=(float)t.Power;d[5]=(float)t.AlphaRadians;d[6]=(float)t.BetaRadians;break;
    case MandelnestMapStep t:d[0]=28;d[4]=(float)t.Power;d[5]=(float)t.Shift;d[6]=(float)t.ExponentOffset;d[7]=t.Normalize?1:0;break;
    case AexionSeedStep t:d[0]=29;d[4]=(float)t.Addition;break;
    case AexionQuadraticStep t:d[0]=30;d[4]=(float)t.DeBlend;d[5]=(float)t.DeOffset;d[6]=t.UpdateDe?1:0;break;
    case MandelnestDerivativeStep t:d[0]=31;d[4]=(float)t.Power;break;
    case IfsPlaneFoldStep t:d[0]=32;V(4,t.Direction);d[8]=(float)t.Distance;d[9]=(float)t.Intensity;break;
    case IfsOffsetStep t:d[0]=33;V(4,t.Offset);d[8]=(float)t.Scale;d[9]=t.MengerMode?1:0;break;
    case IfsEdgeFoldStep t:d[0]=34;V(4,t.Edge);break;
    case SurfScaleStep t:d[0]=35;d[4]=(float)t.Scale;d[5]=(float)t.Vary;d[6]=(float)t.MinRadius;d[7]=(float)t.Blend;d[8]=t.Cylindrical?1:0;break;
    case VariableSphereScaleStep t:d[0]=36;d[4]=(float)t.Scale;d[5]=(float)t.MinRadiusSquared;d[6]=(float)t.DeOffset;d[7]=(float)t.Vary;d[8]=(float)t.VaryPivot;break;
    case SwappedCPixelStep t:d[0]=37;V(4,t.Multiplier);break;
    case NewtonPow3Step t:d[0]=38;d[4]=(float)t.InputScale;d[5]=(float)t.OutputScale;break;
    case VicsekOffsetStep t:d[0]=39;V(4,t.Limit);d[8]=(float)t.XScale;d[9]=(float)t.XOffset;break;
    default:if(!NineHybridCode.Pack(step,d)&&!CoreStepCode.Pack(step,d))throw new ArgumentException("Unknown orbit opcode.");break;
   }if(d.Any(x=>!float.IsFinite(x)))throw new ArgumentException("Orbit parameters cannot be represented in FP32.");all.AddRange(d);
  }if(NineHybridCode.IsNine(program)){int begin=-1;for(int i=10;i<program.Steps.Count;i++){if(program.Steps[i] is NineHybridBeginStep)begin=i;else if(program.Steps[i] is NineHybridEndStep){all[begin*Stride+5]=i;begin=-1;}}}all.AddRange(officialPayload);return all.ToArray();
 }
}
