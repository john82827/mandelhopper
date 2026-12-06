// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Orbit;
public sealed record HybridContextStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary HybridContext; shared-state adapter";}
public sealed record HybridSeedAddStep(int Order=0,int Scope=0,Vec4? Multiplier=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary HybridSeedAdd; shared-state adapter";}
public sealed record HybridSnapshotStep(int Mode=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary HybridSnapshot; shared-state adapter";}
public sealed record HybridColorStep(int Mode=0,Vec4? Weights=null,Vec4? Limits=null,double Minimum=.25,double Maximum=1,double Inner=.2,double Outer=.2,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary HybridColor; shared-state adapter";}
public sealed record CapturedVariableScaleStep(double Base=1,double Minimum=.25,double DEOffset=1,bool VaryEnabled=false,double Vary=0,double Pivot=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary CapturedVariableScale; shared-state adapter";}
public sealed record HybridRadialBoundStep(bool Analytic=false,double DEScale=1,double CoordinateScale=1,double ZFactor=1,double BoundOffset=0,double DEOffset=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary HybridRadialBound; shared-state adapter";}
public sealed record MultiPolarMapStep(double Power=8,int Order=5,bool Asin=true,bool Atan2=true,double Alpha=0,double Beta=0,double LatitudeScale=1,double AzimuthScale=1,bool Cosine=false,bool FreezeLatitude=false,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary MultiPolarMap; shared-state adapter";}
public sealed record StageRepeatBeginStep(int Count=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary StageRepeatBegin; shared-state adapter";}
public sealed record StageRepeatEndStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary StageRepeatEnd; shared-state adapter";}
public sealed record AxisResetStep(int Axis=3,double Value=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary AxisReset; shared-state adapter";}
public sealed record UnguardedMetricScaleStep(Vec4? Multiplier=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary UnguardedMetricScale; shared-state adapter";}
public sealed record UnguardedRadialOffsetStep(double Offset=0,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary UnguardedRadialOffset; shared-state adapter";}
public sealed record RestoreSnapshotWStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary RestoreSnapshotW; shared-state adapter";}
public sealed record RotatedAxisFoldStep(int Axis=0,double Limit=1,double Value=2,double ColorWeight=0,Vec4? PositiveDegrees=null,Vec4? NegativeDegrees=null,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"Mandelbulber 2.34 official hybrid elementary RotatedAxisFold; shared-state adapter";}
public sealed record TriplexProductsStep(StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbulb_quat / Products3D with official noncontracted arithmetic";}
public sealed record QuaternionScaleBlendStep(Vec4? Multiplier=null,double Blend=1,StepGate? Gate=null):OrbitStep(Gate){public override string SourceKey=>"mandelbulb_quat / quaternion three-dimensional mean-scale DE correction";}
public static class HybridStepCode {
public static bool Pack(OrbitStep step,float[] d){void V(int k,Vec4 v){d[k]=(float)v.X;d[k+1]=(float)v.Y;d[k+2]=(float)v.Z;d[k+3]=(float)v.W;}void Matrix(int k,Vec4 v){var a=new float[32];CoreStepCode.Pack(new MatrixEulerRotationStep(v),a);Array.Copy(a,4,d,k,12);}switch(step){
case BenesiOriginalSquareStep t:d[0]=238;break;
case SinusoidalAxisOffsetStep t:d[0]=239;d[4]=(float)t.Axis;d[5]=(float)t.Offset;d[6]=(float)t.Divisor;d[7]=(float)t.Amplitude;break;
case CylindricalMapStep t:d[0]=240;d[4]=(float)t.AngleScale;d[5]=(float)t.ZScale;d[6]=(float)t.Scale;break;
case SurfFoldSwitchStep t:d[0]=241;d[4]=t.FoldZ?1:0;d[5]=(float)t.Start;d[6]=(float)t.Stop;d[7]=(float)t.Limit;break;
case OfficialDistancePolicyStep t:d[0]=242;d[4]=t.Delta?1:0;break;
case EntryRadialDerivativeStep t:d[0]=243;d[4]=(float)t.Factor;d[5]=(float)t.Offset;d[6]=(float)t.AddBefore;break;
case PreparedIfsPlaneFoldStep t:d[0]=237;V(4,t.Direction);d[8]=(float)t.Distance;d[9]=(float)t.Intensity;break;
case OfficialHybridScheduleStep t:d[0]=234;d[4]=t.A;d[5]=t.B;d[6]=t.C;V(7,t.Starts??new());V(11,t.Stops??new(250,250,250));d[15]=t.EnabledMask;d[16]=t.RepeatFrom;d[17]=t.Delta?1:0;break;
case OfficialHybridSlotBeginStep t:d[0]=235;d[4]=t.Slot;break;
case OfficialHybridSlotEndStep t:d[0]=236;break;
case HybridSlotBeginStep t:d[0]=232;d[4]=t.ARepeats;d[5]=t.BRepeats;d[6]=t.Slot;break;
case HybridSlotEndStep t:d[0]=233;break;
case QuaternionMeanScale4Step t:d[0]=244;V(4,t.Multiplier??new(1,2,2,1));d[8]=(float)t.Blend;break;
case AbsAddConditionalStep t:d[0]=249;V(4,t.Offset??new(1,1,1));V(8,t.Scale??new());d[12]=t.Mask;d[13]=(float)t.DEScale;break;
case AbsAddMulti4DStep t:d[0]=250;V(4,t.Positive??new());V(8,t.Negative??new());V(12,t.Scale??new(1,1,1,1));V(16,t.Offset??new());d[20]=t.PositiveMask;d[21]=t.NegativeMask;d[22]=t.Analytic?1:0;d[23]=(float)t.DEScale;d[24]=(float)t.DEOffset;break;
case AddConstantMod1Step t:d[0]=251;V(4,t.Offset??new());V(8,t.Constant??new());d[12]=t.Mode;d[13]=(float)t.SquareScale;d[14]=(float)t.Amount;d[15]=t.Start;d[16]=t.Stop;break;
case DiagonalFoldStep t:d[0]=252;d[4]=t.Mask;d[5]=t.Windowed?1:0;V(6,t.Starts??new());V(10,t.Stops??new(250,250,250));d[14]=t.Analytic?1:0;d[15]=(float)t.DEScale;d[16]=(float)t.DEOffset;break;
case ProductsPreserveWStep t:d[0]=247;break;
case SphericalPowerPreserveWStep t:d[0]=245;d[4]=(float)t.Power;d[5]=(float)t.Alpha;d[6]=(float)t.Beta;break;
case QuaternionScaleBlendStep t:d[0]=231;V(4,t.Multiplier??new(1,2,2));d[8]=(float)t.Blend;break;
case TriplexProductsStep t:d[0]=230;break;
case HybridContextStep t:d[0]=216;break;
case HybridSeedAddStep t:d[0]=217;d[4]=(float)t.Order;d[5]=(float)t.Scope;V(6,t.Multiplier??new(1,1,1,1));break;
case HybridSnapshotStep t:d[0]=218;d[4]=(float)t.Mode;break;
case HybridColorStep t:d[0]=219;d[4]=(float)t.Mode;V(5,t.Weights??new());V(9,t.Limits??new(1,1,1));d[13]=(float)t.Minimum;d[14]=(float)t.Maximum;d[15]=(float)t.Inner;d[16]=(float)t.Outer;break;
case CapturedVariableScaleStep t:d[0]=220;d[4]=(float)t.Base;d[5]=(float)t.Minimum;d[6]=(float)t.DEOffset;d[7]=t.VaryEnabled?1:0;d[8]=(float)t.Vary;d[9]=(float)t.Pivot;break;
case HybridRadialBoundStep t:d[0]=221;d[4]=t.Analytic?1:0;d[5]=(float)t.DEScale;d[6]=(float)t.CoordinateScale;d[7]=(float)t.ZFactor;d[8]=(float)t.BoundOffset;d[9]=(float)t.DEOffset;break;
case MultiPolarMapStep t:d[0]=222;d[4]=(float)t.Power;d[5]=(float)t.Order;d[6]=t.Asin?1:0;d[7]=t.Atan2?1:0;d[8]=(float)t.Alpha;d[9]=(float)t.Beta;d[10]=(float)t.LatitudeScale;d[11]=(float)t.AzimuthScale;d[12]=t.Cosine?1:0;d[13]=t.FreezeLatitude?1:0;break;
case StageRepeatBeginStep t:d[0]=223;d[4]=(float)t.Count;break;
case StageRepeatEndStep t:d[0]=224;break;
case AxisResetStep t:d[0]=225;d[4]=(float)t.Axis;d[5]=(float)t.Value;break;
case UnguardedMetricScaleStep t:d[0]=226;V(4,t.Multiplier??new(1,1,1,1));break;
case UnguardedRadialOffsetStep t:d[0]=227;d[4]=(float)t.Offset;break;
case RestoreSnapshotWStep t:d[0]=228;break;
case RotatedAxisFoldStep t:d[0]=229;d[4]=t.Axis;d[5]=(float)t.Limit;d[6]=(float)t.Value;d[7]=(float)t.ColorWeight;Matrix(8,t.PositiveDegrees??new());Matrix(20,t.NegativeDegrees??new());break;
default:return false;}return true;}
public static string Code(int op)=>op switch {
249=>"float4 off=vload4(0,p+4),sc=vload4(0,p+8);for(int a=0;a<3;a++)if(((int)p[12]>>a)&1)z[a]=sign(z[a])*(off[a]-fabs(z[a])+fabs(z[a])*sc[a]);*de*=p[13];",
250=>"float4 pa=vload4(0,p+4),nb=vload4(0,p+8),sc=vload4(0,p+12),a=(float4)(0),b=(float4)(0);for(int q=0;q<4;q++){if(((int)p[20]>>q)&1)a[q]=fabs(z[q]+pa[q]);int enabled=q==3?(((int)p[21]>>2)&1):(((int)p[21]>>q)&1);if(enabled)b[q]=fabs(z[q]-nb[q]);}z=a-b-z*sc;z+=vload4(0,p+16);if(p[22]!=0)*de=(*de)*p[23]+p[24];",
251=>"z+=vload4(0,p+4);if((int)p[12]!=0&&i>=(int)p[15]&&i<(int)p[16]){float4 c=vload4(0,p+8),cc=c*c,zz=z*z*p[13];for(int a=0;a<3;a++){float n=(int)p[12]==1?c[a]*cc[a]:cc[a];z[a]-=(n/(zz[a]+cc[a])-2.0f*c[a])*p[14];}}",
252=>"float4 starts=vload4(0,p+6),stops=vload4(0,p+10);int2 pairs[3]={(int2)(0,1),(int2)(1,2),(int2)(2,0)};for(int q=0;q<3;q++)if((((int)p[4]>>q)&1)&&(p[5]==0||(i>=(int)starts[q]&&i<(int)stops[q]))){int a=pairs[q].x,b=pairs[q].y;if(z[a]>z[b]){float t=z[a];z[a]=z[b];z[b]=t;}}if(p[14]!=0)*de=(*de)*p[15]+p[16];",
247=>"float4 q=z;z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);",
244=>"float tempL=length(z);z*=vload4(0,p+4);float4 avg=(float4)(z.x,z.y/2.0f,z.z/2.0f,z.w);float tempAux=(*de)*length(avg)/tempL;*de=*de+(tempAux-*de)*p[8];",
245=>"float r=length(z),th0=asin(z.z/r)+p[6],ph0=atan2(z.y,z.x)+p[5],rp=pow(r,p[4]-1.0f),th=th0*p[4],ph=ph0*p[4],c=cos(th);*de=(rp*(*de))*p[4];rp*=r;z.xyz=(float3)(c*cos(ph)*rp,c*sin(ph)*rp,sin(th)*rp);",
238=>"float4 q=z,zz=z*z;float yz=zz.y+zz.z,l=sqrt(yz);state->entryRadius=sqrt(zz.x+yz);*de*=2.0f*state->entryRadius;float t=zz.x-yz;z.x=-sign(state->donutSeed.x)*t;if(q.x<l)z.x=t;float m=-1.0f/l*2.0f*fabs(q.x);z.y=m*(zz.y-zz.z);z.z=m*2.0f*q.y*q.z;",
239=>"z[(int)p[4]]+=sin(((float)i+p[5])/p[6])*p[7];",
240=>"float4 q=z;z=(float4)(q.x*cos(q.y*p[4]),q.x*sin(q.y*p[4]),q.z*p[5],q.w)*p[6];*de*=fabs(p[6]);",
241=>"if(p[4]!=0&&i>=(int)p[5]&&i<(int)p[6])z.z=fabs(z.z+p[7])-fabs(z.z-p[7])-z.z;else{float t=z.y;z.y=z.z;z.z=t;}",
242=>"/* Metadata only: choose official delta estimator, no orbit change. */",
243=>"*de=(*de+p[6])*p[4]*state->entryRadius+p[5];",
237=>"float4 dir=vload4(0,p+4);float proj=dot(z,dir);if(proj<p[8])z-=dir*(2.0f*(proj-p[8])*p[9]);",
234=>"if(p[16]==0&&(int)p[15]==(p[6]>0?7:3)&&p[4]>0&&p[5]>0&&p[7]==0&&p[8]==0&&(p[6]==0||p[9]==0)&&i<=p[11]&&i<=p[12]&&(p[6]==0||i<=p[13])){int a=(int)p[4],b=(int)p[5],c=(int)p[6],pos=i%(a+b+c),slot=pos<a?0:pos<a+b?1:2,offset=slot==0?0:slot==1?a:a+b;state->hybridSelected=slot;state->hybridCounter=pos-offset+1;if(state->hybridCounter>=p[4+slot]){state->hybridCounter=0;slot++;}state->hybridSlot=slot;}else{if(i==0){state->hybridSlot=0;state->hybridCounter=0;}state->hybridCounter++;int slot=state->hybridSlot,attempt=0;while((slot>=3||(((int)p[15]>>slot)&1)==0||p[4+slot]==0||i<p[7+slot]||i>p[11+slot])&&attempt<9){slot++;if(slot>=9)slot=(int)p[16];attempt++;}state->hybridSelected=slot;if(state->hybridCounter>=(slot<3?p[4+slot]:1)){state->hybridCounter=0;slot++;if(slot>=9)slot=(int)p[16];}state->hybridSlot=slot;}",
231=>"float tempL=length(z);z*=vload4(0,p+4);float3 avg=(float3)(z.x,z.y/2.0f,z.z/2.0f);float avgScale=length(avg)/tempL;float tempAux=(*de)*avgScale;*de=*de+(tempAux-*de)*p[8];",
230=>"float4 q=z;z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);",
216=>"if(i==0){state->donutSeed=z;state->scatorC=z;}state->entryZ=state->donutSeed;state->logDistance=0;state->snapshots[0]=z;state->snapshots[1]=z;state->metric=0;",
217=>"float4 c=p[5]==1?state->scatorC:p[5]==2?state->entryZ:state->donutSeed;int order=(int)p[4];if(order==1)c=c.xzyw;else if(order==2)c=c.yxzw;else if(order==3)c=c.yzxw;else if(order==4)c=c.zxyw;else if(order==5)c=c.zyxw;if(p[5]==1)state->scatorC=c;else if(p[5]==2)state->entryZ=c;z+=c*vload4(0,p+6);",
218=>"int mode=(int)p[4];if(mode==0)state->snapshots[0]=z;else if(mode==1)state->snapshots[1]=z;else if(mode==2)state->metric=dot(z,z);else if(mode==3)state->treeZ=z.w;else state->entryRadius=length(z);",
219=>"float4 q=state->snapshots[1],old=state->snapshots[0],w=vload4(0,p+5),lim=vload4(0,p+9);float c=0;int mode=(int)p[4];if(mode==3){*color+=state->logDistance;}else{if(mode==0||mode==1||mode==4){for(int a=0;a<3;a++)if(q[a]!=old[a])c+=mode==0?w[a]:w[a]*(fabs(q[a])-lim[a]);if(mode==4)c+=w.w*state->events.w;}if(mode==2){if(state->metric<p[13])c+=p[15];else if(state->metric<p[14])c+=p[16];}if(mode==5){if(state->metric<p[13])c+=p[15]*(p[13]-state->metric)+p[16]*(p[14]-p[13]);else if(state->metric<p[14])c+=p[16]*(p[14]-state->metric);}if(mode==4)*color+=c;else state->logDistance+=c;}",
220=>"float rr=dot(z,z),dividend=rr<p[5]?p[5]:fmin(rr,1.0f),sc=(scaleState->y+p[4])/dividend;z*=sc;*de=*de*fabs(sc)+p[6];state->events.w=sc;if(p[7]!=0)scaleState->y-=p[8]*(fabs(scaleState->y)-p[9]);",
221=>"float r=length(z);*de=r*(*de)*(p[4]!=0?5.0f:8.0f)*p[5]*p[6]*native_sqrt(p[7]*p[7]+2.0f+p[8])/(p[4]!=0?1.0f:1.7320508075688772f)+p[9];",
222=>"float r=state->entryRadius;float4 v=z;int order=(int)p[5];if(order==1)v=z.xzyw;else if(order==2)v=z.yxzw;else if(order==3)v=z.yzxw;else if(order==4)v=z.zxyw;else if(order==5)v=z.zyxw;if(v.x*v.x+v.y*v.y==0){v.y=v.z*v.z;v.z=0;}float th0=p[9]+(p[6]!=0?asin(v.x/r):acos(v.x/r)),ph0=p[8]+(p[7]!=0?atan2(v.y,v.z):atan(v.y/v.z)),rp=pow(r,p[4]-1.0f),th=th0*p[4]*p[10],ph=ph0*p[4]*p[11];*de=rp*(*de)*p[4]+1.0f;rp*=r;float t=p[13]!=0?th0:th;if(p[12]!=0){float s=sin(t);z=rp*(float4)(s*sin(ph),cos(ph)*s,cos(th),0);}else{float c=cos(t);z=rp*(float4)(c*cos(ph),sin(ph)*c,sin(th),0);}",
225=>"z[(int)p[4]]=p[5];",
226=>"float r=length(z);state->treeZ=z.w;z*=vload4(0,p+4);*de*=length(z)/r;",
227=>"z*=1.0f+p[4]/(-length(z));",
228=>"z.w=state->treeZ;",
229=>"int a=(int)p[4];float3 x=vload4(0,p+8).xyz,y=vload4(0,p+12).xyz,w=vload4(0,p+16).xyz,b=z.xyz,q=(float3)(dot(x,b),dot(y,b),dot(w,b));int hit=q[a]>p[5];if(hit)q[a]=p[6]-q[a];else{x=vload4(0,p+20).xyz;y=vload4(0,p+24).xyz;w=vload4(0,p+28).xyz;q=(float3)(dot(x,b),dot(y,b),dot(w,b));hit=q[a]<-p[5];if(hit)q[a]=-p[6]-q[a];}if(hit){z.xyz=(float3)(dot((float3)(x.x,y.x,w.x),q),dot((float3)(x.y,y.y,w.y),q),dot((float3)(x.z,y.z,w.z),q));state->logDistance+=p[7];}",
_=>throw new ArgumentException("Unknown hybrid operation.")};
}
