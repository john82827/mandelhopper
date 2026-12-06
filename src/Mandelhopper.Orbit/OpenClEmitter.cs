// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Text;
namespace Mandelhopper.Orbit;
public static class OpenClEmitter
{
    static string OfficialBinding(OfficialKernelStep step,int index){step.ValidateBinding();return $"z=mh_official_payload_step(z,g,k,{index},i,&de,&color,const_c,state);";}
    static string F(double x){if(!double.IsFinite(x)||Math.Abs(x)>float.MaxValue||(x!=0&&(float)x==0))throw new ArgumentException("OpenCL float parameter must be finite and representable.");return x.ToString("0.0################E+0",CultureInfo.InvariantCulture)+"f";}
    static string V(Vec4 v)=>v is null?throw new ArgumentException("Missing vector parameter."):$"(float4)({F(v.X)},{F(v.Y)},{F(v.Z)},{F(v.W)})";
    static string A(Axis a)=>Enum.IsDefined(a)?a.ToString().ToLowerInvariant():throw new ArgumentException("Unknown axis.");
    public static string Body(OrbitProgram program,bool requireComplete=true)=>BodyWithOfficialBinding(program,requireComplete,null);
    public static string BodyWithOfficialBinding(OrbitProgram program,bool requireComplete,Func<OfficialKernelStep,int,string>? officialBinding)
    {
        if(NineHybridCode.IsNine(program))return NineHybridCode.EmitWithOfficialBinding(program,null,officialBinding);CoreStepCode.ValidateRepeat(program,requireComplete);bool repeat=false;var b=new StringBuilder();if(program.Steps.Any(s=>s is HybridContextStep))b.AppendLine("#pragma OPENCL FP_CONTRACT OFF");if(program.Steps.Any(s=>s.Window.Enabled && (s is RadiusDerivativeStep or PlaneBulbStep or BenesiMapStep or XenodreambuiePowerStep or MandelnestMapStep or AexionQuadraticStep or NewtonPow3Step || s is BulbPowerStep {UseEntryRadius:true})))b.AppendLine("float orbit_r=length(z);");
        
        foreach(var s in program.Steps)
        {
            s.Window.Validate();var g=s.Window;
            if(s is OfficialHybridSlotBeginStep os){b.AppendLine($"if(state->hybridSelected=={os.Slot} && {(g.Enabled?1:0)} && i>={g.Start} && i<{g.Stop}){{");continue;}if(s is OfficialHybridSlotEndStep){b.AppendLine("}");continue;}
            if(s is HybridSlotBeginStep hs){int total=hs.ARepeats+hs.BRepeats;b.AppendLine($"if({(g.Enabled?"1":"0")} && i >= {g.Start} && i < {g.Stop} && ((i % {total}) {(hs.Slot==0?"<":">=")} {hs.ARepeats})) {{");continue;}if(s is HybridSlotEndStep){b.AppendLine("}");continue;}
            if(s is StageRepeatBeginStep hb){b.AppendLine($"if({(g.Enabled?"1":"0")} && i >= {g.Start} && i < {g.Stop}) {{int repeat_active=1;for(int repeat_i=0;repeat_i<{hb.Count};repeat_i++){{");repeat=true;continue;}if(s is StageRepeatEndStep){b.AppendLine("}}");repeat=false;continue;}
            if(s is RepeatBeginStep rb){b.AppendLine("state->events=(float4)(0);"+(rb.InheritDE?"":"de=1.0f;")+"int repeat_active=1;for(int repeat_i=0;repeat_i<"+rb.Count+"&&repeat_active;repeat_i++){");repeat=true;continue;}
            if(s is RepeatEndStep){b.AppendLine("}");repeat=false;continue;}
            if(!g.Enabled)continue;
            b.AppendLine($"if({(repeat?"repeat_active && ":"")}i >= {g.Start} && i < {g.Stop}) {{");
            b.AppendLine(s switch {
                OfficialKernelStep t=>officialBinding is null?OfficialBinding(t,program.Steps.ToList().IndexOf(s)):officialBinding(t,program.Steps.ToList().IndexOf(s)),
                TranslateStep t=>$"z += {V(t.Offset)};",
                AbsoluteStep t=>Selected(t.X,t.Y,t.Z,t.W,a=>$"z.{a}=fabs(z.{a});"),
                BoxFoldStep t when t.Limit>=0=>$"float4 fc={V(t.EventColor??new())};"+string.Join("\n",new[]{"x","y","z"}.Select(a=>$"if(fabs(z.{a})>{F(t.Limit)}){{z.{a}=sign(z.{a})*{F(t.Value)}-z.{a};color+=fc.{a};}}")),
                TgladFoldStep t=>$"float4 limit={V(t.Limit)};"+Selected(t.X,t.Y,t.Z,t.W,a=>$"z.{a}=fabs(z.{a}+limit.{a})-fabs(z.{a}-limit.{a})-z.{a};"),
                SphericalFoldStep t when t.MinRadiusSquared>0 && t.FixedRadiusSquared>=t.MinRadiusSquared=>$"float r2=dot(z,z); z+={V(t.Center??new())}; if(r2<{F(t.MinRadiusSquared)}){{float k={F(t.FixedRadiusSquared)}/{F(t.MinRadiusSquared)};z*=k;de*=k;color+={F(t.InnerColor)};}}else if(r2<{F(t.FixedRadiusSquared)}){{float k={F(t.FixedRadiusSquared)}/r2;z*=k;de*=k;color+={F(t.OuterColor)};}} z-={V(t.Center??new())};",
                ScaleStep t=>$"z*={F(t.Factor)}; de="+(t.Derivative switch {DerivativePolicy.MultiplySigned=>$"de*{F(t.Factor)}",DerivativePolicy.MultiplyAbsolute=>$"de*fabs({F(t.Factor)})",DerivativePolicy.MultiplyAbsolutePlusOne=>$"de*fabs({F(t.Factor)})+1.0f",_=>throw new ArgumentException("Unknown derivative policy.")})+";",
                MatrixRotationStep t when IsRotation(t)=>$"float3 before=z.xyz; z.xyz=(float3)(dot({V(t.RowX)}.xyz,before),dot({V(t.RowY)}.xyz,before),dot({V(t.RowZ)}.xyz,before));",
                SortPairStep t when t.A!=t.B=>$"if(z.{A(t.A)}<z.{A(t.B)}){{float q=z.{A(t.A)};z.{A(t.A)}=z.{A(t.B)};z.{A(t.B)}=q;color+={F(t.EventColor)};}}",
                TetraPairStep t when t.A!=t.B=>$"if(z.{A(t.A)}+z.{A(t.B)}<0.0f){{float q=-z.{A(t.B)};z.{A(t.B)}=-z.{A(t.A)};z.{A(t.A)}=q;}}",
                ConditionalOffsetStep t=>$"if(z.{A(t.Axis)}>{F(t.Threshold)})z.{A(t.Axis)}+={F(t.Offset)};",
                CPixelStep t=>$"z+=const_c*{V(t.Multiplier)};",
                BulbPowerStep t=>$"float r={(t.UseEntryRadius?"orbit_r":"length(z)")};float th=asin(z.z/r)+{F(t.BetaRadians)};float ph=atan2(z.y,z.x)+{F(t.AlphaRadians)};float rp=pow(r,{F(t.Power)}-1.0f);de=rp*de*{F(t.Power)}+1.0f;rp*=r;th*={F(t.Power)};ph*={F(t.Power)};z.xyz=rp*(float3)(cos(th)*cos(ph),cos(th)*sin(ph),sin(th));",
                PolynomialStep t=>$"float4 q=z;de*=2.0f*length(z);"+(t.Kind switch {PolynomialKind.QuaternionSquare3D=>"z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,2.0f*q.x*q.y,2.0f*q.x*q.z);",PolynomialKind.HypercomplexSquare4D=>"z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,2.0f*q.x*q.y-2.0f*q.w*q.z,2.0f*q.x*q.z-2.0f*q.y*q.w,2.0f*q.x*q.w-2.0f*q.y*q.z);",_=>throw new ArgumentException("Unknown polynomial.")}),
                PlaneRotationStep t when t.A!=t.B=>$"float q=z.{A(t.A)},v=z.{A(t.B)},angle={F(t.Degrees)}*0.017453292519943295f;z.{A(t.A)}=q*cos(angle)+v*sin(angle);z.{A(t.B)}=-q*sin(angle)+v*cos(angle);",
                DerivativeAffineStep t=>$"de=de*{F(t.Factor)}+{F(t.Offset)};",
                RadiusDerivativeStep t=>$"de*=({F(t.Power)}==2.0f?2.0f*orbit_r:{F(t.Power)}*pow(orbit_r,{F(t.Power)}-1.0f));",
                QuadraticStep t=>Quadratic(t),
                ComponentScaleStep t=>$"float before=length(z);z*={V(t.Multiplier)};"+(t.CorrectDE?$"float avg=length(z/(float4)(1,2,2,1))/before;de=de+(de*avg-de)*{F(t.Blend)};":""),
                ConstantAxisStep t=>$"z.{A(t.Target)}+=const_c.{A(t.Source)}*{F(t.Factor)};",
                NearestVertexStep t=>$"float4 fac={V(t.UseFactors?t.VertexFactors??new(1,1,1,1):new(1,1,1,1))};float h=0.5773502691896258f;float4 a=(float4)(0,0,h,0)*fac.x,b=(float4)(0,-2*h,-1,0)*fac.y,c=(float4)(-1,h,-1,0)*fac.z,d=(float4)(1,h,-1,0)*fac.w,v=a;float best=dot(z-a,z-a),r=dot(z-b,z-b);if(r<best){{v=b;best=r;}}r=dot(z-c,z-c);if(r<best){{v=c;best=r;}}r=dot(z-d,z-d);if(r<best)v=d;z=v+{F(t.Scale)}*(z-v);de*=fabs({F(t.Scale)});",
                ThresholdInversionStep t when t.MinRadiusSquared>=0&&t.MaxRadiusSquared>0&&t.MinRadiusSquared<=t.MaxRadiusSquared=>$"float rr=dot(z,z),m=rr<{F(t.MinRadiusSquared)}?1.0f/{F(t.MinRadiusSquared)}:(rr<{F(t.MaxRadiusSquared)}?1.0f/rr:1.0f/{F(t.MaxRadiusSquared)});z*=m;de*=m;",
                ReciprocalInversionStep t=>$"float m={F(t.Numerator)}/dot(z,z);z*=m;de*=m;",
                AxisTranslationStep t=>$"z.{A(t.Axis)}+={F(t.Offset)};",
                PlaneBulbStep t=>PlaneBulb(t),
                AxisScaleStep t=>$"z.{A(t.Axis)}*={F(t.Factor)};",
                BenesiMapStep t=>$"float4 q=z;float tp=sqrt(q.y*q.y+q.z*q.z);float mul={(t.FixedSign?"0.1f":"const_c.x")};float sx=mul<0.0f||q.x<tp?1.0f:-1.0f;z.x=sx*(q.x*q.x-q.y*q.y-q.z*q.z+{F(t.Offset.X)});float k=-2.0f*fabs(q.x)/tp;z.y=k*(q.y*q.y-q.z*q.z)+{F(t.Offset.Y)};z.z=k*2.0f*q.y*q.z+{F(t.Offset.Z)};",
                XenodreambuiePowerStep t=>$"float r=orbit_r,rp=pow(r,{F(t.Power)}-1.0f);de=rp*de*{F(t.Power)}+1.0f;rp*=r;float th=(atan2(z.y,z.x)+{F(t.BetaRadians)})*{F(t.Power)};float ph=acos(z.z/r)+{F(t.AlphaRadians)};if(fabs(ph)>1.5707963267948966f)ph=sign(ph)*3.141592653589793f-ph;ph*={F(t.Power)};z.xyz=rp*(float3)(cos(th)*sin(ph),sin(th)*sin(ph),cos(ph));",
                MandelnestMapStep t=>$"float r=orbit_r,inv=1.0f/r;de*=inv;float4 q=z;z.xyz=(float3)(cos({F(t.Shift)}*3.141592653589793f+{F(t.Power)}*acos(q.x*inv)),cos({F(t.Shift)}*3.141592653589793f+{F(t.Power)}*acos(q.y*inv)),cos({F(t.Shift)}*3.141592653589793f+{F(t.Power)}*acos(q.z*inv)));"+(t.Normalize?"float inv2=1.0f/length(z);z*=inv2;de*=inv2;":"")+$"z*=pow(r,{F(t.Power)}-{F(t.ExponentOffset)});",
                MandelnestDerivativeStep t=>$"de=de*{F(t.Power)}*length(z)+1.0f;",
                AexionSeedStep t=>$"if(i==0){{float4 q=z;z=fabs((float4)(q.x+q.y+q.z,-q.x-q.y+q.z,-q.x+q.y-q.z,q.x-q.y-q.z))+{F(t.Addition)};aexion_seed=z;}}",
                AexionQuadraticStep t=>$"float4 q=z;float a=2.0f*q.w*q.z,b=q.x*q.x-q.y*q.y,c=2.0f*q.x*q.y,d=q.z*q.z-q.w*q.w;z=(float4)(b+a,a-b,d+c,c-d)+aexion_seed;"+(t.UpdateDe?$"float de1=1.1f*orbit_r;de1+=(length(z)/orbit_r-de1)*{F(t.DeBlend)};de=de1*2.0f*de+{F(t.DeOffset)};":""),
                IfsPlaneFoldStep t=>$"float4 dir={V(t.Direction)};float len=length(dir.xyz);if(len>0.0f){{dir.xyz/=len;float proj=dot(z,dir);if(proj<{F(t.Distance)})z-=dir*(2.0f*(proj-{F(t.Distance)})*{F(t.Intensity)});}}",
                IfsEdgeFoldStep t=>$"float4 e={V(t.Edge)};"+Selected(t.Edge.X>0,t.Edge.Y>0,t.Edge.Z>0,false,a=>$"z.{a}=e.{a}-fabs(e.{a}-z.{a});"),
                IfsOffsetStep t=>t.MengerMode?$"float4 o={V(t.Offset)};float s={F(t.Scale)}-1.0f;z.xy-=o.xy*s;if(z.z>0.5f*o.z*s)z.z-=o.z*s;":$"z-={V(t.Offset)}*({F(t.Scale)}-1.0f);",
                SurfScaleStep t=>$"if(i==0)actual_scale={F(t.Scale)};actual_scale={F(t.Scale)}+{F(t.Vary)}*(fabs(actual_scale)-1.0f);float rr=dot(z,z);"+(t.Cylindrical?"rr-=z.z*z.z;":"")+$"float dividend=rr<sqrt({F(t.MinRadius)})?sqrt({F(t.MinRadius)}):fmin(rr,1.0f);float m=actual_scale/dividend;z*=1.0f+(m-1.0f)*{F(t.Blend)};de=de*fabs(m)+1.0f;",
                VariableSphereScaleStep t=>$"float rr=dot(z,z),dividend=rr<{F(t.MinRadiusSquared)}?{F(t.MinRadiusSquared)}:fmin(rr,1.0f);float m=(actual_scale_a+{F(t.Scale)})/dividend;z*=m;de=de*fabs(m)+{F(t.DeOffset)};actual_scale_a-={F(t.Vary)}*(fabs(actual_scale_a)-{F(t.VaryPivot)});",
                SwappedCPixelStep t=>$"z+=(float4)(const_c.y,const_c.x,const_c.z,const_c.w)*{V(t.Multiplier)};",
                NewtonPow3Step t=>$"float sqr={F(t.InputScale)}/(orbit_r*orbit_r);z.xyz=(float3)(z.x*sqr+1.0f,-z.y*sqr,-z.z*sqr);float4 tp=z*z;sqr=1.0f/(3.0f*pown(tp.x+tp.y+tp.z,2));float rxy=tp.x+tp.y,h=1.0f-tp.z/rxy;float4 inv=(float4)(-h*(tp.x-tp.y)*sqr,2.0f*h*z.x*z.y*sqr,2.0f*z.z*sqrt(rxy)*sqr,tp.w);z=0.6666666666f*z-inv;float4 q=(float4)(z.x-1.0f,z.y,z.z,tp.w);sqr={F(t.OutputScale)}/dot(q,q);z.xyz=(float3)(q.x*sqr,-q.y*sqr,-q.z*sqr);",
                VicsekOffsetStep t=>$"float4 lim={V(t.Limit)};if(z.x>lim.x*0.5f)z.x-=lim.x*{F(t.XScale)};if(z.y>lim.y*0.5f)z.y-=lim.y;if(z.z>lim.z)z.z-=2.0f*lim.z;z.x+={F(t.XOffset)};",
                EulerRotationStep t=>$"float3 a={V(t.Degrees)}.xyz*0.017453292519943295f;float3 c=cos(a),s=sin(a),q=z.xyz;z.y=q.y*c.x-q.z*s.x;z.z=q.y*s.x+q.z*c.x;q=z.xyz;z.x=q.x*c.y+q.z*s.y;z.z=-q.x*s.y+q.z*c.y;q=z.xyz;z.x=q.x*c.z-q.y*s.z;z.y=q.x*s.z+q.y*c.z;",
                _=>CoreStepCode.Emit(s).Replace("*de","de").Replace("*color","color").Replace("cv","const_c").Replace("scaleState->y","actual_scale_a")
            });b.AppendLine("}");
        }
        if(repeat)b.AppendLine("}");return b.ToString();
    }
    static string PlaneBulb(PlaneBulbStep t)
    {
        // Preserve the official operation order and floating-point sign tests.
        // A zero-radius plane leaves its zero pair and the other coordinates unchanged.
        const string xy="float tempR=sqrt(z.x*z.x+z.y*z.y),temp;if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.y*z.y;z.y=2.0f*z.x*z.y;z.x=temp;z*=tempR;}";
        const string yz="tempR=sqrt(z.y*z.y+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.y*z.y-z.z*z.z;z.z=2.0f*z.y*z.z;z.y=temp;z*=tempR;}";
        const string xz="tempR=sqrt(z.x*z.x+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.z*z.z;z.z=2.0f*z.x*z.z;z.x=temp;z*=tempR;}";
        return t.Kind switch
        {
            PlaneBulbKind.Mandelbulb2=>"de*=2.0f*orbit_r;"+xy+yz+xz+"z*=orbit_r;",
            PlaneBulbKind.Mandelbulb3=>"de*=2.0f*orbit_r;float sign2=z.x<0?-1.0f:1.0f;"+xy+"float sign1=z.x<0?-1.0f:1.0f;tempR=sqrt(z.x*z.x+z.z*z.z);if(tempR>0){z*=1.0f/tempR;temp=z.x*z.x-z.z*z.z;z.z=2.0f*z.x*z.z*sign2;z.x=temp*sign1;z*=tempR;}z*=orbit_r;",
            _=>throw new ArgumentException("Unknown plane bulb mode.")
        };
    }
    static string Quadratic(QuadraticStep t)
    {
        string prefix=$"float4 q=z,h={V(t.Weights)};";
        return prefix+(t.Kind switch{
         QuadraticKind.Products3D=>"z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.x*q.y,q.x*q.z);",
         QuadraticKind.Products4D=>"z=(float4)(q.x*q.x-q.y*q.y-q.z*q.z-q.w*q.w,q.x*q.y,q.x*q.z,q.w);",
         QuadraticKind.WeightedProducts4D=>"float4 mul=q*h;z=(float4)(mul.x*q.x-mul.y*q.y-mul.z*q.z-mul.w*q.w,q.y*q.x,q.z*q.x,q.w*q.x);",
         QuadraticKind.HypercomplexCross4D=>"z=(float4)(q.x*q.x*h.x-q.y*q.y-q.z*q.z-q.w*q.w,2*q.x*q.y-h.y*q.w*q.z,2*q.x*q.z-h.z*q.y*q.w,2*q.x*q.w-h.w*q.z*q.y);",
         QuadraticKind.Bristorbrot3D=>"z.xyz=(float3)(q.x*q.x-q.y*q.y-q.z*q.z,q.y*(2.0f*q.x-q.z),q.z*(2.0f*q.x+q.y));",
         QuadraticKind.Mandelbar3D=>"z=(float4)(h.x*q.x*q.x-q.y*q.y-q.z*q.z,-h.y*q.x*q.y,h.z*q.x*q.z,h.w);",
         _=>throw new ArgumentException("Unknown quadratic coordinates.")});
    }
    static bool IsRotation(MatrixRotationStep t)
    {
        if(t.RowX is null||t.RowY is null||t.RowZ is null)return false;
        var rows=new[]{t.RowX,t.RowY,t.RowZ};
        foreach(var row in rows){F(row.X);F(row.Y);F(row.Z);}
        double Dot(Vec4 a,Vec4 b)=>a.X*b.X+a.Y*b.Y+a.Z*b.Z;
        for(int a=0;a<3;a++)for(int b=0;b<3;b++)if(Math.Abs(Dot(rows[a],rows[b])-(a==b?1:0))>1e-6)return false;
        var x=t.RowX;var y=t.RowY;var z=t.RowZ;
        double det=x.X*(y.Y*z.Z-y.Z*z.Y)-x.Y*(y.X*z.Z-y.Z*z.X)+x.Z*(y.X*z.Y-y.Y*z.X);
        return Math.Abs(det-1)<1e-6;
    }
    static string Selected(bool x,bool y,bool z,bool w,Func<string,string> f)=>string.Join("\n",new[]{(x,"x"),(y,"y"),(z,"z"),(w,"w")}.Where(a=>a.Item1).Select(a=>f(a.Item2)));
    // Diagnostic orbit kernel only. This is not a ray marcher or palette/DE finalizer.
    public static string Kernel(OrbitProgram program,int iterations,double bailout)
    {
        if(program.Steps.Any(s=>s is OfficialKernelStep))throw new NotSupportedException("Official parameter blocks require the bound field renderer; use EvaluateFieldGraph for diagnostics.");
        if(iterations<1||iterations>10000||bailout<=0)throw new ArgumentException("Invalid sequence bounds.");
        return (NineHybridCode.IsNine(program)?NineHybridCode.StateSource:CoreStepCode.StateSource)+"__kernel void orbit(__global const float4* points,__global const float4* constants,__global float8* result){int n=get_global_id(0);float4 z=points[n],const_c=constants[n],aexion_seed=(float4)(0);MhOrbitState storage=mh_orbit_state();MhOrbitState *state=&storage;float actual_scale=2.0f,actual_scale_a=0.0f,de=1.0f,color=0.0f;int i=0;for(;i<"+iterations+";++i){\n"+Body(program)+"\nif(length(z)>"+F(bailout)+"){++i;break;}}result[n]=(float8)(z,de,color,length(z),(float)i);}";
    }
}

