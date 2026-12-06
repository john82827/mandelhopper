// SPDX-License-Identifier: GPL-3.0-or-later
internal static class OfficialOracle
{
    const string Types="""
#define M_PI_2x_INV_F 0.1591549430918953f
#define SQRT_2_3_F 0.816496580927726f
#define SQRT_3_4d2_F 0.4330127018922193f
#define comboCl_mode0 0
#define comboCl_mode1 1
#define comboCl_mode2 2
#define comboCl_mode3 3
#define comboCl_mode4 4
#define comboCl_mode5 5
#define comboCl_mode6 6
#define comboCl_mode7 7
#define multi_orderOf3FoldsCl_type1 0
#define multi_orderOf3FoldsCl_type2 1
#define multi_orderOf3FoldsCl_type3 2
#define multi_orderOfFoldsCl_type1 0
#define multi_orderOfFoldsCl_type2 1
#define multi_orderOfFoldsCl_type3 2
#define multi_orderOfFoldsCl_type4 3
#define multi_orderOfFoldsCl_type5 4
typedef int enumMulti_orderOf3FoldsCl;
typedef int enumMulti_orderOfFoldsCl;
#define FRAC_1_3_F 0.3333333333333333f
#define FRAC_1_3 0.3333333333333333f
#define Q_UNUSED(x) (void)(x)
#define REAL float
#define REAL4 float4
#define REAL3 float3
#define M_PI_2_F 1.5707963267948966f
#define M_PI_8_F .392699081698724154f
#define M_PI_4_F .7853981633974483f
#define multi_combo4Cl_type1 0
#define multi_combo4Cl_type2 1
#define multi_combo4Cl_type3 2
#define multi_combo4Cl_type4 3
#define M_PI_F 3.141592653589793f
#define SQRT_3_F 1.7320508075688772f
#define SQRT_3_4_F .8660254037844386f
#define SQRT_3_4 .8660254037844386f
#define multi_acosOrAsinCl_acos 0
#define multi_acosOrAsinCl_asin 1
#define multi_atanOrAtan2Cl_atan 0
#define multi_atanOrAtan2Cl_atan2 1
#define multi_asinOrAcosCl_asin 0
#define multi_asinOrAcosCl_acos 1
#define multi_atan2OrAtanCl_atan2 0
#define multi_atan2OrAtanCl_atan 1
#define multi_OrderOfZYXCl_zyx 0
#define multi_OrderOfZYXCl_zxy 1
#define multi_OrderOfZYXCl_yzx 2
#define multi_OrderOfZYXCl_yxz 3
#define multi_OrderOfZYXCl_xzy 4
#define multi_OrderOfZYXCl_xyz 5
#define multi_OrderOfXYZCl_xyz 0
#define multi_OrderOfXYZCl_xzy 1
#define multi_OrderOfXYZCl_yxz 2
#define multi_OrderOfXYZCl_yzx 3
#define multi_OrderOfXYZCl_zxy 4
#define multi_OrderOfXYZCl_zyx 5
float SmoothConditionAGreaterB(float a,float b,float s){return native_recip(1.0f+native_exp(s*(b-a)));}
float SmoothConditionALessB(float a,float b,float s){return native_recip(1.0f+native_exp(s*(a-b)));}
float3 wrap(float3 z,float3 period,float3 lower){return z-period*floor((z-lower)/period);}
#define M_PI_180_F 0.017453292519943295f
#define native_powr powr
#define SQRT_1_3 0.5773502691896258f
#define SQRT_1_3_F 0.5773502691896258f
#define native_sin sin
#define native_cos cos
#define native_sqrt sqrt
#define SQRT_1_2_F 0.7071067811865476f
#define IFS_VECTOR_COUNT 9
// Standard sin/cos chosen on BOTH sides; native precision difference is not orbit semantics.
typedef struct {float4 a,b,c;} Matrix33;
float4 Matrix33MulFloat4(Matrix33 m,float4 z){return (float4)(dot(m.a.xyz,z.xyz),dot(m.b.xyz,z.xyz),dot(m.c.xyz,z.xyz),z.w);}
typedef struct {float4 factor,factor4D;float factorSp1,factorSp2;} BoxColor;
typedef struct {int rotationsEnabled; Matrix33 rot[2][3],rotinv[2][3]; float foldingLimit,foldingValue,sharpness;BoxColor color;float4 offset;float mR2,fR2,mboxFactor1;int mainRotationEnabled;Matrix33 mainRot;float scale;float4 rotationMain;} Mandelbox;
typedef struct {float power,alphaAngleOffset,betaAngleOffset,gammaAngleOffset;} Bulb;
typedef struct {float scaleVary,fold,minR,minR2,rPower;} MandelboxVary4D;
typedef struct {int absX,absY,absZ;int enabled[9];Matrix33 rot[9];float4 direction[9];float distance[9],intensity[9];int rotationEnabled;Matrix33 mainRot;float4 offset,edge;int edgeEnabled,mengerSpongeMode;float scale;} Ifs;
typedef struct {float cosA,sinA,cosB,sinB,cosC,sinC,angle45,scale4,scale025;float4 offset101;float offset0005,scale05;float4 offset1105,constantMultiplier221,additionConstant111d5;Matrix33 rotationMatrixXYZ,rotationMatrix2XYZ;float pwr8,betaAngleOffset,scale0;float4 constantMultiplierA111;int functionEnabledCFalse,startIterationsO,stopIterationsO;float scale3,scaleA2;int functionEnabled,functionEnabledFalse,startIterationsC,stopIterationsC;float4 offset111,offset1111,rotation44a,rotation44b;int rotationEnabled,functionEnabledxFalse,functionEnabledyFalse,functionEnabledzFalse,functionEnabledwFalse,functionEnabledAxFalse,functionEnabledAyFalse,functionEnabledAzFalse,functionEnabledAwFalse;float scaleA1,scaleB1,scale2,offsetA0,offsetB0;float4 constantMultiplier122,constantMultiplier1220,additionConstant000,additionConstant0000;int functionEnabledRFalse,startIterationsR,stopIterationsR;Matrix33 rotationMatrix,rotationMatrix2;
int functionEnabledTFalse,startIterationsT,stopIterationsT1,functionEnabledPFalse,functionEnabledDFalse,functionEnabledSFalse;
int startIterationsA,stopIterationsA,startIterationsB,stopIterationsB,startIterationsD,stopIterationsD1,startIterationsP,stopIterationsP1,startIterationsS,stopIterationsS;
int stopIterationsC1,startIterationsX,stopIterationsX,startIterationsY,stopIterationsY,startIterationsZ,stopIterationsZ;
int functionEnabledAFalse,functionEnabledBFalse,functionEnabledEFalse,sphereInversionEnabledFalse,functionEnabledAx,functionEnabledAy,functionEnabledAz;
float4 offset000,offset001,offsetA000,offset100,offsetF000,scale1111;
float offset0,offset1;
float invert0,invert1,inv0,inv1,maxR2d1;
float minR05,minR2p25,scale1,scale08,scaleVary0,scaleC1,scaleG1,offsetA1,maxMinR2factor;float4 additionConstant111,additionConstant0555,additionConstantA000,constantMultiplier111,additionConstantP000;
int functionEnabledCx,functionEnabledCy,functionEnabledCzFalse,functionEnabledIFalse,addCpixelEnabledFalse,functionEnabledKFalse,functionEnabledGFalse,functionEnabledM,functionEnabledXFalse,functionEnabledOFalse,functionEnabledYFalse,functionEnabledBxFalse,functionEnabledByFalse,functionEnabledBzFalse,functionEnabledCxFalse;
int startIterations,startIterationsE,startIterationsM,stopIterations,stopIterationsE,stopIterationsM,stopIterations1;
int int6,intA,intB,startIterations250;float4 scale3D111; float4 additionConstant0777;int alternateEnabledFalse;float4 constantMultiplier000;float4 constantMultiplierC111;float foldingValue;int functionEnabledBy;int functionEnabledNFalse;int functionEnabledSwFalse;int int8X,int8Y,int8Z;float4 offset222;float minR06;float offset;float scale;float4 scale3D222,scaleP222;int functionEnabledBx,startIterationsRV,stopIterationsRV;float scale6;float scaleD1;float scaleE1;float scaleF1;float stopIterationsT; int functionEnabledCyFalse,functionEnabledFFalse,stopIterationsD,stopIterationsF,startIterationsF,startIterationsG,stopIterationsG,startIterationsH,stopIterationsH,rotation2EnabledFalse;float4 constantMultiplier222;float offset4,scaleNeg1;float4 offset0000,offsetA0000;int functionEnabledJFalse,functionEnabledMFalse,startIterationsK,stopIterationsK,startIterationsN,stopIterationsN; float scale015,minR0;int stopIterations15,functionEnabledx,functionEnabledy,functionEnabledz,juliaMode;float4 offsetA111,juliaC; int rotationEnabledFalse,functionEnabledBz;float scaleA0,scaleB0,angleDegA,maxMinR0factor,scaleA3; float4 additionConstantA111;int benesiT1EnabledFalse;int benesiT1MEnabledFalse;int functionEnabledCz;int int1;float offset01;float offset05;float offset2;float4 offset200;float offsetA05;float offsetA2;float offsetB05;float offsetC0;float offsetE0;float offsetF0;float offsetR1;float offsetT1;float offsetp1;float radius1;float4 scale3D333;float scaleB3;float scaleC0;int startIterationsTM;int stopIterationsR1;int stopIterationsTM1; float foldingLimit;float mboxFactor1;float4 offsetA222;float4 scale3D000;float sqtR;int startIterationsI;int startIterationsJ;int startIterationsZc;int stopIterationsI;int stopIterationsJ;int stopIterationsZc; int stopIterationsP; float4 offset110;int addCpixelEnabled;int functionEnabledw,int2;float4 vec111,constantMultiplierB111; float4 offsetA200; float offsetD0; int functionEnabledBwFalse; } Transform;
typedef struct {float4 difs0000;float difs1;int auxColorEnabled,auxColorEnabledA,auxColorEnabledAFalse,auxColorEnabledFalse,startIterationsA,stopIterationsA;} FoldColor;
typedef struct {int enabled,enabledFalse;float scale1,offset0,offset1,offset2,tweak005;} Analytic;
typedef struct {float cadd;} Aexion;
typedef struct {struct {int enabledParabFalse,enabledLinear,enabledCurves,iterA,iterB,iterC;float parabOffset0,parabSlope,parabScale,para00,paraA,paraB,paraC;} Cpara;Mandelbox mandelbox;Bulb bulb;MandelboxVary4D mandelboxVary4D;Ifs IFS;Transform transformCommon;FoldColor foldColor;Analytic analyticDE;Aexion aexion;struct {int orderOfXYZ,orderOfXYZ2,orderOfXYZC,acosOrAsin,acosOrAsinA,atanOrAtan2,atanOrAtan2A;} mandelbulbMulti;struct {int asinOrAcos,atan2OrAtan,orderOfZYX;} sinTan2Trig;struct {int preabsx,preabsy,preabsz,absx,absy,absz,posz;} buffalo;struct {int combo4;} combo4;struct {int modeA;} combo;struct {int orderOf3Folds1,orderOf3Folds2,orderOf3Folds3;} aSurf3Folds;struct {int orderOfFolds1,orderOfFolds2,orderOfFolds3,orderOfFolds4,orderOfFolds5;} surfFolds;} sFractalCl;
typedef struct {float pos_neg,DE,color,r,dist,actualScale,actualScaleA,DE0,pseudoKleinianDE;int i;float4 c,const_c;} sExtendedAuxCl;
""";
    public static string Kernel(string path,string function,string initializer,bool addConstant,int iterations,double bailout)
    {
        string source=File.ReadAllText(path);string types=Types;
        if(function is "AboxModKaliIteration" or "MengerPwr2PolyIteration" or "MandelboxVariableIteration"){
            string algebra=File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"../../opencl/opencl_algebra.h")));
            int begin=algebra.IndexOf("float3 RotateAroundVectorByAngle("),end=algebra.IndexOf("\n}",algebra.IndexOf("float4 RotateAroundVectorByAngle4(",begin))+2;
            types+=algebra[begin..end];
        }
        if(function=="Mandelbulb4Iteration"){
            string algebra=File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"../../opencl/opencl_algebra.h")));
            int begin=algebra.IndexOf("inline float4 Matrix33MulFloat4"),end=algebra.IndexOf("float3 RotateAroundVectorByAngle",begin);
            string helpers=algebra[begin..end].Replace("inline float4 Matrix33MulFloat4", "inline __attribute__((overloadable)) float4 Matrix33MulFloat4");
            types=types.Replace("float4 Matrix33MulFloat4(Matrix33", "__attribute__((overloadable)) float4 Matrix33MulFloat4(Matrix33")+"\ntypedef struct{float3 m1,m2,m3;} matrix33;\n"+helpers;
        }
        return types+"\n__constant sFractalCl cfg="+initializer+";\n"+source+"\n__kernel void official(__global const float4* points,__global const float4* constants,__global float8* result){int n=get_global_id(0);float4 z=points[n];sExtendedAuxCl aux={.DE=1.0f,.dist=1000.0f,.pseudoKleinianDE=1,.color=0.0f,.r=length(z),.i=0,.actualScale=cfg.mandelbox.scale,.actualScaleA=0.0f,.const_c=constants[n]};int i=0;for(;i<"+iterations+";++i){aux.i=i;aux.r=length(z);aux.c=constants[n];z="+function+"(z,&cfg,&aux);"+(addConstant?"z+=constants[n];":"")+"if(length(z)>"+bailout.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"f){++i;break;}}result[n]=(float8)(z,aux.DE,aux.color,length(z),(float)i);}";
    }
}
