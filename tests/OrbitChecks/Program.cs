// SPDX-License-Identifier: GPL-3.0-or-later
using Mandelhopper.Orbit;
using System.Text.Json;
string upstream=Path.GetFullPath("../mandelhopper/vendor/mandelbulber2/mandelbulber2/formula/opencl");
var basicBox="{.mandelbox={.foldingLimit=1.0f,.foldingValue=2.0f,.mR2=.25f,.fR2=1.0f,.mboxFactor1=4.0f,.scale=2.0f,.color={.factor=(float4)(.03f,.05f,.07f,0),.factorSp1=.2f,.factorSp2=.2f}}}";
var v2Abs=Recipes.SierpinskiV2();v2Abs=v2Abs with{Program=new OrbitProgram(v2Abs.Program.Steps.Select((step,index)=>index switch{2=>new AxisTranslationStep(Axis.X,.13,new(true,0,250)),3=>new AbsoluteStep(true,false,false,false,new(true,0,250)),_=>step}))};
var v4Invert=Recipes.SierpinskiV4();v4Invert=v4Invert with{Program=new OrbitProgram(v4Invert.Program.Steps.Select((step,index)=>index switch{0=>new TranslateStep(new(),new(true,0,250)),1=>new ReciprocalInversionStep(1,new(true,0,250)),2=>new TranslateStep(new(),new(true,0,250)),3=>new ScaleStep(1,DerivativePolicy.MultiplySigned,new(true,0,250)),_=>step}))};
var cases=new List<(string Key,string Function,OrbitRecipe Recipe,string Config,bool Add)>{
("quaternion3d","Quaternion3dIteration",Recipes.Quaternion3D(),"{.transformCommon={.constantMultiplier122=(float4)(1,2,2,1),.scaleA1=1}}",true),
("quaternion3d","Quaternion3dIteration",Recipes.Quaternion3D(new(.7,1.3,-.8,1),new(.1,-.2,.05,0),.6,true,new(90,0,0)),"{.transformCommon={.constantMultiplier122=(float4)(.7f,1.3f,-.8f,1),.additionConstant000=(float4)(.1f,-.2f,.05f,0),.scaleA1=.6f,.rotationEnabled=1,.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,0,-1,0),.c=(float4)(0,1,0,0)}}}",true),
("quaternion3d","Quaternion3dIteration",Recipes.Quaternion3D(new(.7,1.3,-.8,1),new(.1,-.2,.05,0),.6,true,new(23,-31,47)),"{.transformCommon={.constantMultiplier122=(float4)(.7f,1.3f,-.8f,1),.additionConstant000=(float4)(.1f,-.2f,.05f,0),.scaleA1=.6f,.rotationEnabled=1,.rotationMatrix={.a=(float4)(0.5845866934f,-0.8104609423f,-0.0375693879f,0),.b=(float4)(0.6268924783f,0.4806041517f,-0.6132091569f,0),.c=(float4)(0.5150380749f,0.3349219467f,0.7890266605f,0)}}}",true),
("quaternion4d","Quaternion4dIteration",Recipes.Quaternion4D(),"{.transformCommon={.constantMultiplier1220=(float4)(1,2,2,0)}}",true),
("quaternion4d","Quaternion4dIteration",Recipes.Quaternion4D(new(.8,1.4,-1.1,.6),new(.1,.2,-.1,.07),true,new(23,-31,47),new(-17,39,11),1,6),"{.transformCommon={.constantMultiplier1220=(float4)(.8f,1.4f,-1.1f,.6f),.additionConstant0000=(float4)(.1f,.2f,-.1f,.07f),.functionEnabledRFalse=1,.rotation44a=(float4)(23,-31,47,0),.rotation44b=(float4)(-17,39,11,0),.startIterationsR=1,.stopIterationsR=6}}",true),
("quaternion_cubic4d","QuaternionCubic4dIteration",Recipes.QuaternionCubic4D(),"{.transformCommon={.constantMultiplier1220=(float4)(1,2,2,0),.offset1111=(float4)(1,1,1,1)}}",true),
("quaternion_cubic4d","QuaternionCubic4dIteration",Recipes.QuaternionCubic4D(new(.8,1.2,-.9,.7),new(.1,-.2,.03,.04),new(.9,1.1,.8,1.3),.4,-.3,5,true,new(23,-31,47),new(-17,39,11),1,6),"{.transformCommon={.constantMultiplier1220=(float4)(.8f,1.2f,-.9f,.7f),.offset1111=(float4)(.9f,1.1f,.8f,1.3f),.additionConstant0000=(float4)(.1f,-.2f,.03f,.04f),.offsetA0=.4f,.offsetB0=-.3f,.functionEnabledxFalse=1,.functionEnabledzFalse=1,.functionEnabledRFalse=1,.rotation44a=(float4)(23,-31,47,0),.rotation44b=(float4)(-17,39,11,0),.startIterationsR=1,.stopIterationsR=6}}",true),
("hypercomplex_v2","HypercomplexV2Iteration",Recipes.HypercomplexV2(),"{.transformCommon={.constantMultiplier1220=(float4)(1,2,2,0),.scale2=2},.analyticDE={.scale1=1}}",true),
("hypercomplex_v2","HypercomplexV2Iteration",Recipes.HypercomplexV2(new(.8,1.2,-.9,.7),new(.1,-.2,.03,.04),true,9,true,new(23,-31,47),new(-17,39,11),1,6,.8,.1),"{.transformCommon={.constantMultiplier1220=(float4)(.8f,1.2f,-.9f,0),.scale2=.7f,.additionConstant0000=(float4)(.1f,-.2f,.03f,.04f),.functionEnabledFalse=1,.functionEnabledAxFalse=1,.functionEnabledAwFalse=1,.functionEnabledRFalse=1,.rotation44a=(float4)(23,-31,47,0),.rotation44b=(float4)(-17,39,11,0),.startIterationsR=1,.stopIterationsR=6},.analyticDE={.scale1=.8f,.offset0=.1f}}",true),
("sierpinski3d_v2","Sierpinski3dV2Iteration",Recipes.SierpinskiV2(),"{.transformCommon={.scale2=2.0f,.scale1111=(float4)(1,1,1,1)}}",false),
("sierpinski3d_v2","Sierpinski3dV2Iteration",Recipes.SierpinskiV2(1.7,new(.9,1.2,.8,1.3),true,.25,1,true,true,.8,.1),"{.transformCommon={.scale2=1.7f,.scale1111=(float4)(.9f,1.2f,.8f,1.3f),.functionEnabledDFalse=1,.functionEnabledSFalse=1,.invert0=.25f,.invert1=1.0f,.inv0=4.0f,.inv1=1.0f,.stopIterationsS=250},.analyticDE={.enabledFalse=1,.scale1=.8f,.offset0=.1f}}",false),
("sierpinski3d_v2","Sierpinski3dV2Iteration",v2Abs,"{.transformCommon={.scale2=2.0f,.scale1111=(float4)(1,1,1,1),.functionEnabledPFalse=1,.functionEnabledAx=1,.offsetA000=(float4)(.13f,0,0,0),.stopIterationsC1=250}}",false),
("sierpinski3d_v3","Sierpinski3dV3Iteration",Recipes.SierpinskiV3(),"{.transformCommon={.scaleA2=2.0f,.offset100=(float4)(1,0,0,0),.stopIterationsC=250}}",false),
("sierpinski3d_v3","Sierpinski3dV3Iteration",Recipes.SierpinskiV3(-1.7,new(-.3,.2,-.1),true,true,.8,.15),"{.transformCommon={.scaleA2=-1.7f,.offset100=(float4)(.3f,-.2f,.1f,0),.stopIterationsC=250,.functionEnabledFalse=1},.analyticDE={.enabledFalse=1,.scale1=.8f,.offset0=.15f}}",false),
("sierpinski3d_v4","Sierpinski3dV4Iteration",Recipes.SierpinskiV4(),"{.transformCommon={.scaleA2=2.0f,.offset111=(float4)(1,1,1,0),.stopIterationsC=250,.functionEnabled=1}}",false),
("sierpinski3d_v4","Sierpinski3dV4Iteration",Recipes.SierpinskiV4(-1.7,new(-.2,.3,-.4),true,true,.8,.15),"{.transformCommon={.scaleA2=-1.7f,.offset111=(float4)(.2f,-.3f,.4f,0),.stopIterationsC=250,.functionEnabled=1,.functionEnabledFalse=1},.analyticDE={.enabledFalse=1,.scale1=.8f,.offset0=.15f}}",false),
("sierpinski3d_v4","Sierpinski3dV4Iteration",v4Invert,"{.transformCommon={.scaleA2=2.0f,.offset111=(float4)(1,1,1,0),.stopIterationsC=250,.functionEnabled=1,.sphereInversionEnabledFalse=1,.maxR2d1=1.0f,.scaleA1=1.0f,.stopIterationsD1=250}}",false),
("sierpinski4d","Sierpinski4dIteration",Recipes.Sierpinski4D(),"{.transformCommon={.scaleA2=2,.offset1111=(float4)(1,1,1,1),.stopIterationsC=250}}",false),
("sierpinski4d","Sierpinski4dIteration",Recipes.Sierpinski4D(-1.7,new(-.2,.3,-.4,-.5),1,5,true,new(23,-31,47),new(-17,39,11),2,6,true,.8,.15),"{.transformCommon={.scaleA2=-1.7f,.offset1111=(float4)(.2f,-.3f,.4f,.5f),.startIterationsC=1,.stopIterationsC=5,.functionEnabledRFalse=1,.rotation44a=(float4)(23,-31,47,0),.rotation44b=(float4)(-17,39,11,0),.startIterationsR=2,.stopIterationsR=6},.analyticDE={.enabledFalse=1,.scale1=.8f,.offset0=.15f}}",false),
("mandelbox","MandelboxIteration",Recipes.Mandelbox(),basicBox,true),
("mandelbox_fast","MandelboxFastIteration",Recipes.MandelboxFast(),basicBox,true),
("menger_sponge","MengerSpongeIteration",Recipes.Menger(swapColor:new(.3,.5,.7)),"{.transformCommon={.scale3=3.0f},.foldColor={.difs0000=(float4)(.3f,.5f,.7f,0.0f),.auxColorEnabledFalse=1,.stopIterationsA=1000}}",false),
("sierpinski3d","Sierpinski3dIteration",Recipes.Sierpinski(),"{.transformCommon={.scaleA2=2.0f,.functionEnabled=1,.stopIterationsC=1000,.offset111=(float4)(1,1,1,0)}}",false),
("sierpinski3d","Sierpinski3dIteration",Recipes.Sierpinski(normal:true,reverse:true),"{.transformCommon={.scaleA2=2.0f,.functionEnabled=1,.functionEnabledFalse=1,.stopIterationsC=1000,.offset111=(float4)(1,1,1,0)}}",false),
("mandelbox","MandelboxIteration",Recipes.Mandelbox(-1.7,.92,1.3,new(.2,-.1,.07),new(.1,.2,.3),.4,.6),"{.mandelbox={.foldingLimit=.92f,.foldingValue=1.3f,.mR2=.25f,.fR2=1.0f,.mboxFactor1=4.0f,.scale=-1.7f,.offset=(float4)(.2f,-.1f,.07f,0),.color={.factor=(float4)(.1f,.2f,.3f,0),.factorSp1=.4f,.factorSp2=.6f}}}",true),
("mandelbulb2","Mandelbulb2Iteration",Recipes.MandelbulbPlane2(),"{}",true),
("mandelbulb3","Mandelbulb3Iteration",Recipes.MandelbulbPlane2(PlaneBulbKind.Mandelbulb3),"{}",true),
("mandelbulb_abs","MandelbulbAbsIteration",Recipes.MandelbulbAbs(),"{.bulb={.power=8.0f},.transformCommon={.scaleA1=1,.scaleB1=1,.stopIterationsA=250,.stopIterationsB=250}}",true),
("mandelbulb_abs","MandelbulbAbsIteration",Recipes.MandelbulbAbs(5,1.2,.8,true,5),"{.bulb={.power=5.0f},.transformCommon={.functionEnabledFalse=1,.functionEnabledAxFalse=1,.functionEnabledAzFalse=1,.scaleA1=1.2f,.scaleB1=.8f,.stopIterationsA=250,.stopIterationsB=250}}",true),
("mandelbulb","MandelbulbIteration",Recipes.Mandelbulb(),"{.bulb={.power=8.0f}}",true),
("bristorbrot","BristorbrotIteration",Recipes.Bristorbrot(),"{}",true),
("mandelbar","MandelbarIteration",Recipes.Mandelbar(),"{.transformCommon={.constantMultiplier122=(float4)(1,2,2,0),.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}}}",true),
("benesi","BenesiIteration",Recipes.Benesi(),"{}",true),
("xenodreambuie","XenodreambuieIteration",Recipes.Xenodreambuie(),"{.bulb={.power=9}}",true),
("mandelnest","MandelnestIteration",Recipes.Mandelnest(),"{.bulb={.power=9},.transformCommon={.offset1=1}}",true),
("aexion","AexionIteration",Recipes.Aexion(),"{.analyticDE={.enabled=1,.scale1=1,.offset1=1},.aexion={.cadd=-1.3f}}",false),
("mandelbar","MandelbarIteration",Recipes.Mandelbar() with{Program=new OrbitProgram().Append(new AbsoluteStep(true,false,true,false)).Append(new RadiusDerivativeStep()).Append(new QuadraticStep(QuadraticKind.Mandelbar3D,new(.8,1.7,2.3))).Append(new TranslateStep(new(.1,-.2,.05))).Append(new EulerRotationStep(new(),new(false))).Append(new DerivativeAffineStep(.9,.1)).Append(new CPixelStep(new(1,1,1,1)))},"{.transformCommon={.functionEnabledFalse=1,.functionEnabledAxFalse=1,.functionEnabledAzFalse=1,.constantMultiplier122=(float4)(.8f,1.7f,2.3f,0),.additionConstant000=(float4)(.1f,-.2f,.05f,0),.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}},.analyticDE={.enabledFalse=1,.scale1=.9f,.offset0=.1f}}",true),
("benesi","BenesiIteration",Recipes.Benesi() with{Program=new OrbitProgram().Append(new RadiusDerivativeStep()).Append(new DerivativeAffineStep(1,1)).Append(new BenesiMapStep(new(.1,-.2,.05),true)).Append(new CPixelStep(new(1,1,1,1)))},"{.transformCommon={.functionEnabledEFalse=1,.offset000=(float4)(.1f,-.2f,.05f,0)}}",true),
("xenodreambuie","XenodreambuieIteration",Recipes.Xenodreambuie() with{Program=new OrbitProgram().Append(new XenodreambuiePowerStep(5,.2,-.15)).Append(new CPixelStep(new(1,1,1,1)))},"{.bulb={.power=5,.alphaAngleOffset=.2f,.betaAngleOffset=-.15f}}",true),
("mandelnest","MandelnestIteration",Recipes.Mandelnest() with{Program=new OrbitProgram().Append(new AbsoluteStep(false,false,false,false,new(false))).Append(new MandelnestMapStep(5,.2,.8,false)).Append(new TranslateStep(new(.1,-.2,.05),new(true,0,250))).Append(new MandelnestDerivativeStep(5)).Append(new DerivativeAffineStep(.9,.1)).Append(new CPixelStep(new(1,1,1,1)))},"{.bulb={.power=5},.transformCommon={.offset0=.2f,.offset1=.8f,.functionEnabledAFalse=1,.stopIterationsS=250,.offsetF000=(float4)(.1f,-.2f,.05f,0)},.analyticDE={.enabledFalse=1,.scale1=.9f,.offset0=.1f}}",true),
("aexion","AexionIteration",Recipes.Aexion() with{Program=new OrbitProgram().Append(new AexionSeedStep(-.7)).Append(new AexionQuadraticStep(.4,.2))},"{.analyticDE={.enabled=1,.scale1=.4f,.offset1=.2f},.aexion={.cadd=-.7f}}",false),
("quaternion","QuaternionIteration",new("Quaternion polynomial",new OrbitProgram().Append(new PolynomialStep(PolynomialKind.QuaternionSquare3D)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Step test only"),"{}",true),
("hypercomplex","HypercomplexIteration",new("Hypercomplex polynomial",new OrbitProgram().Append(new PolynomialStep(PolynomialKind.HypercomplexSquare4D)).Append(new CPixelStep(new(1,1,1,1))),DistanceProfile.Logarithmic,OrbitColorProfile.Default,10,"Step test only"),"{}",true),
("amazing_surf","AmazingSurfIteration",Recipes.AmazingSurf(),"{.mandelbox={.scale=2},.mandelboxVary4D={.scaleVary=0},.transformCommon={.additionConstant111=(float4)(1,1,1,0),.minR05=.5f,.scale1=1,.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}}}",true),
("amazing_ifs","AmazingIfsIteration",Recipes.AmazingIfs(),"{.transformCommon={.additionConstant0555=(float4)(.5f,.5f,.5f,0),.functionEnabledCx=1,.functionEnabledCy=1,.minR2p25=.25f,.scale2=2,.stopIterationsB=250,.rotationMatrix2={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}}}",false),
("newton_pow3","NewtonPow3Iteration",Recipes.NewtonPow3(),"{.transformCommon={.scaleA1=1,.scaleB1=1}}",false),
("vicsek","VicsekIteration",Recipes.Vicsek(),"{.transformCommon={.functionEnabledM=1,.stopIterationsM=250,.scale3=3,.offset111=(float4)(1,1,1,0),.scaleA1=1}}",false),
("kaleidoscopic_ifs","KaleidoscopicIfsIteration",Recipes.KaleidoscopicIfs(),"{.IFS={.absX=1,.absY=1,.absZ=1,.enabled={1,1,1},.rot={{.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)},{.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)},{.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}},.direction={[0]=(float4)(.80901699f,.30901699f,-.5f,0),[1]=(float4)(-.5f,.80901699f,.30901699f,0),[2]=(float4)(.30901699f,-.5f,.80901699f,0)},.intensity={1,1,1},.scale=2.61803399f,.offset=(float4)(1,1,1,0)}}",false)
};

if(args.Contains("--core-family-only")){
 cases=[
 ("jos_kleinian","JosKleinianIteration",Recipes.JosKleinian(),"{.transformCommon={.foldingValue=2,.offset111=(float4)(1,1,1,0),.stopIterationsC=250},.foldColor={.auxColorEnabled=1}}",false),
 ("mandalay_box_v1","MandalayBoxV1Iteration",Recipes.MandalayBox(),"{.transformCommon={.additionConstant0555=(float4)(.5f,.5f,.5f,0),.minR2p25=.25f,.scale2=2,.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}}}",true),
 ("pseudo_kleinian","PseudoKleinianIteration",Recipes.PseudoKleinian(),"{.transformCommon={.additionConstant0777=(float4)(.7f,.7f,.7f,0),.minR05=.5f,.stopIterationsC=250},.analyticDE={.scale1=1,.tweak005=.05f}}",false),
 ("scator_power2","ScatorPower2Iteration",Recipes.ScatorPower2(false),"{.transformCommon={.constantMultiplier122=(float4)(1,2,2,0),.scale2=2},.analyticDE={.enabled=1,.scale1=1,.offset1=1}}",true),
 ("spheretree","SpheretreeIteration",Recipes.SphereTree(),"{.transformCommon={.int8X=8,.minR06=.6f,.scaleG1=1,.scaleF1=1,.scale6=6,.scaleE1=1,.scaleA2=2,.scaleD1=1},.analyticDE={.scale1=1},.foldColor={.auxColorEnabled=1}}",false)
 ];
}


 if(args.Contains("--core-family-only")){
  OrbitRecipe Edit(OrbitRecipe r,params (int Index,OrbitStep Step)[] edits)=>r with{Program=new OrbitProgram(r.Program.Steps.Select((s,i)=>edits.FirstOrDefault(e=>e.Index==i).Step??s))};
  cases.Add(("jos_kleinian","JosKleinianIteration",Edit(Recipes.JosKleinian(),(1,new SeparationFoldStep(2,.2,1)),(5,new TranslateStep(new(-.2,2)))),"{.transformCommon={.foldingValue=2,.offset=.2f,.offset111=(float4)(1,1,1,0),.stopIterationsC=250},.foldColor={.auxColorEnabled=1}}",false));
  cases.Add(("mandalay_box_v1","MandalayBoxV1Iteration",Edit(Recipes.MandalayBox(),(1,new MandalayFoldStep(new(.4,.6,.3),new(.1,.2,.05),true)),(3,new ScaleStep(1.7,DerivativePolicy.MultiplyAbsolutePlusOne))),"{.transformCommon={.additionConstant0555=(float4)(.4f,.6f,.3f,0),.offsetA000=(float4)(.1f,.2f,.05f,0),.functionEnabledSwFalse=1,.minR2p25=.25f,.scale2=1.7f,.rotationMatrix={.a=(float4)(1,0,0,0),.b=(float4)(0,1,0,0),.c=(float4)(0,0,1,0)}}}",true));
  cases.Add(("pseudo_kleinian","PseudoKleinianIteration",Edit(Recipes.PseudoKleinian(),(1,new ClampBoxFoldStep(new(.6,.8,.5))),(2,new MinimumRadiusScaleStep(.4,.07,.9)),(3,new AxisScaleStep(Axis.Z,-1))),"{.transformCommon={.additionConstant0777=(float4)(.6f,.8f,.5f,0),.minR05=.4f,.stopIterationsC=250,.functionEnabledNFalse=1},.analyticDE={.scale1=.9f,.tweak005=.07f}}",false));
  cases.Add(("scator_power2","ScatorPower2Iteration",Edit(Recipes.ScatorPower2(false),(0,new ScatorMetricStep(1)),(1,new ScatorPowerStep(true,new(.9,1.7,2.3))),(3,new MetricDistanceStep(.8,.7,2))),"{.transformCommon={.constantMultiplier122=(float4)(.9f,1.7f,2.3f,0),.functionEnabledFalse=1,.functionEnabledYFalse=1,.scale2=2},.analyticDE={.enabled=1,.scale1=.8f,.offset1=.7f}}",true));
  cases.Add(("spheretree","SpheretreeIteration",Edit(Recipes.SphereTree(),(1,new RepeatBeginStep(4,true)),(3,new SpherePlaneInverseStep(.9,5)),(4,new HexagonalWrapStep(1.8,.9)),(6,new ScaleStep(1.1,DerivativePolicy.MultiplySigned)),(7,new TranslateStep(new(.01,-.02,.03))),(9,new SphereDistanceStep(.8,false,new(.1,.2,.3)))), "{.transformCommon={.int8X=4,.functionEnabledByFalse=1,.minR06=.6f,.scaleG1=1,.scaleF1=.9f,.scale6=5,.scaleE1=.9f,.scaleA2=1.8f,.scaleD1=1.1f,.offset000=(float4)(.01f,-.02f,.03f,0),.functionEnabledXFalse=1},.analyticDE={.scale1=.8f},.foldColor={.auxColorEnabled=1,.difs0000=(float4)(.1f,.2f,.3f,0)}}",false));
 }

float[] points=[.1f,.2f,.3f,0, -.5f,.4f,.1f,.07f, 1.0f,-1.0f,.5f,0, 1.0001f,-1.0001f,.2f,0, -.2f,-.3f,.4f,.1f, .5f,0,0,0, .49999f,0,0,0, 1.01f,.2f,-.7f,0];
if(args.Contains("--bulb-only"))cases=cases.Where(x=>x.Key=="mandelbulb").ToList();
if(args.Contains("--kaleido-only"))cases=cases.Where(x=>x.Key=="kaleidoscopic_ifs").ToList();
float[] constants=Enumerable.Range(0,points.Length).Select(i=>i%4==3?.07f:points[i]*.2f).ToArray();
var devices=GpuProbe.Devices();if(devices.Length==0)throw new Exception("No OpenCL GPU; no CPU fallback.");
int comparisons=0;
foreach(var device in devices){using var gpu=new GpuProbe(device);foreach(var test in cases)foreach(int iterations in new[]{1,2,8}){
    string Distance(bool oracle)=>test.Recipe.Distance switch{
      DistanceProfile.JosKleinian=>oracle?"fmin(fmin(z.y,2.0f-z.y),.05f)/fmax(aux.DE,1.0f)":"fmin(storage.josSpheres!=0?fmin(z.y,storage.josHeight-z.y):z.y,storage.josTweak)/fmax(de,storage.josMinDE)",
      DistanceProfile.PseudoKleinian=>oracle?"fmax(length(z.xy)-aux.pseudoKleinianDE,fabs(length(z.xy)*z.z)/length(z))/aux.DE":"fmax(length(z.xy)-storage.pkRadius,fabs(length(z.xy)*z.z)/length(z))/de",
      DistanceProfile.Custom or DistanceProfile.Linear=>oracle?"aux.dist":"storage.dist",
      _=>"length(z)"
    };
    string generated=OpenClEmitter.Kernel(test.Recipe.Program,iterations,test.Recipe.Bailout);
    if(args.Contains("--core-family-only"))generated=generated.Replace("length(z),(float)i",Distance(false)+",(float)i");
    var a=gpu.Run(generated,"orbit",points,constants);
    string official=OfficialOracle.Kernel(Path.Combine(upstream,test.Key+".cl"),test.Function,test.Config,test.Add,iterations,test.Recipe.Bailout);
    if(args.Contains("--core-family-only"))official=official.Replace("length(z),(float)i",Distance(true)+",(float)i");
    var b=gpu.Run(official,"official",points,constants);
    var packed=new List<float>{0,0,4,test.Recipe.Program.Steps.Count};packed.AddRange(InstructionPacking.Pack(test.Recipe.Program));
    string interpreter="#define MH_NODE_STRIDE 96\nint mh_graph_count(__constant float *g){return 0;}\n"+File.ReadAllText("src/Mandelhopper.Backends.OpenCl/Shaders/OrbitInterpreter.cl");
    string kernel="__kernel void packed_orbit(__global const float4* points,__constant float* g,__global float8* result){int n=get_global_id(0);float4 z=points[n],cv=(float4)(points[n].xyz*.2f,.07f),aexionSeed=(float4)(0);float2 scaleState=(float2)(2.0f,0.0f);MhOrbitState state=mh_orbit_state();float de=1,color=0;int i=0;for(;i<"+iterations+";++i){z=mh_orbit_step(z,g,1,i,&de,&color,cv,&aexionSeed,&scaleState,&state);if(length(z)>"+test.Recipe.Bailout.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"f){++i;break;}}result[n]=(float8)(z,de,color,length(z),(float)i);}";
    if(args.Contains("--core-family-only"))kernel=kernel.Replace("length(z),(float)i",Distance(false).Replace("storage.","state.")+",(float)i");
    var interpreted=gpu.Run(interpreter+kernel,"packed_orbit",points,packed.ToArray(),true);
    if(test.Key is "mandelbulb2" or "mandelbulb3")
    {
      // On the X axis the official yz/xz normalization has a zero denominator.
      // A continuous plane-square limit must keep the orbit finite on both paths.
      for(int slot=40;slot<48;slot++)if(!float.IsFinite(a[slot])||!float.IsFinite(interpreted[slot]))throw new Exception($"Axis singularity: {test.Key}, iterations={iterations}, slot={slot}");
    }
    for(int k=0;k<a.Length;k++){if(test.Key is "mandelbulb2" or "mandelbulb3" && k/8 is 5 or 6 && !float.IsFinite(b[k]))continue;if(interpreted[k]==b[k]&&float.IsInfinity(b[k])||float.IsNaN(interpreted[k])&&float.IsNaN(b[k]))continue;if(!float.IsFinite(interpreted[k])||!float.IsFinite(b[k])||Math.Abs(interpreted[k]-b[k])>0.003f*Math.Max(1,Math.Abs(b[k])))throw new Exception($"Packed {test.Key}, iterations={iterations}, slot={k}, packed={interpreted[k]}, generated={a[k]}, official={b[k]}, source={test.Config}, generatedSample={string.Join(',',a.Skip(k/8*8).Take(8))}, officialSample={string.Join(',',b.Skip(k/8*8).Take(8))}");}
    for(int k=0;k<a.Length;k++){if(test.Key is "mandelbulb2" or "mandelbulb3" && k/8 is 5 or 6 && !float.IsFinite(b[k]))continue;if(a[k]==b[k]&&float.IsInfinity(b[k])||float.IsNaN(a[k])&&float.IsNaN(b[k]))continue;if(!float.IsFinite(a[k])||!float.IsFinite(b[k])||Math.Abs(a[k]-b[k])>0.003f*Math.Max(1,Math.Abs(b[k])))throw new Exception($"{test.Key} n={iterations} sample/slot={k} generated={a[k]} official={b[k]}");comparisons++;}
    Console.WriteLine($"PASS {test.Key}, iterations {iterations}");
}}
// Typed serialization, immutable branching, ordering, disabled windows, and unsupported inputs.
var p=Recipes.Menger().Program;var branch=p.Append(new TranslateStep(new(1)));if(p.Steps.Count!=7||branch.Steps.Count!=8)throw new Exception("Branch mutated input.");
var json=JsonSerializer.Serialize<OrbitStep[]>(branch.Steps.ToArray());var restored=JsonSerializer.Deserialize<OrbitStep[]>(json)!;if(!restored.SequenceEqual(branch.Steps))throw new Exception("Step serialization changed values.");
try{OpenClEmitter.Body(new OrbitProgram().Append(new ScaleStep(double.NaN,DerivativePolicy.MultiplyAbsolute)));throw new Exception("Accepted NaN");}catch(ArgumentException){}
var inactive=new OrbitProgram().Append(new TranslateStep(new(99),new(false)));if(OpenClEmitter.Body(inactive)!="")throw new Exception("Disabled step changed body.");
foreach(var recipe in cases.Select(x=>x.Recipe)){var encoded=JsonSerializer.Serialize(recipe.Program.Steps.ToArray());var decoded=JsonSerializer.Deserialize<OrbitStep[]>(encoded)!;if(!InstructionPacking.Pack(new OrbitProgram(decoded)).SequenceEqual(InstructionPacking.Pack(recipe.Program)))throw new Exception("Core step JSON roundtrip mismatch.");}
Directory.CreateDirectory("artifacts");File.WriteAllText(args.Contains("--core-family-only")?"artifacts/core-orbit-validation.json":"artifacts/orbit-validation.json",JsonSerializer.Serialize(new{gpuDevices=devices.Length,officialCases=cases.Count,iterations=new[]{1,2,8},scalarComparisons=comparisons,packedInterpreterComparisons=comparisons,oracle="unchanged official .cl function bodies, standard trig on both sides",viewportAccepted=false,rendererConnected=false},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"PASS {comparisons} scalar comparisons on {devices.Length} GPUs");
