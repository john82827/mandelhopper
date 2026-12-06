float4 mh_polynomial_step(float4 z,int kind,int iteration,__constant float *f,float *de,float4 constantPoint){
    MhPolynomialFractalCl params;MhPolynomialTransform t;
    t.constantMultiplier122=t.constantMultiplier1220=(float4)(f[31],f[32],f[33],f[34]);
    t.additionConstant000=t.additionConstant0000=(float4)(f[35],f[36],f[37],f[38]);
    t.scaleA1=f[39];t.offset1111=(float4)(f[40],f[41],f[42],f[43]);t.offsetA0=f[44];t.offsetB0=f[45];t.scale2=f[34];
    t.functionEnabledFalse=(int)f[46];
    t.functionEnabledxFalse=t.functionEnabledAxFalse=(int)f[47];t.functionEnabledyFalse=t.functionEnabledAyFalse=(int)f[48];
    t.functionEnabledzFalse=t.functionEnabledAzFalse=(int)f[49];t.functionEnabledwFalse=t.functionEnabledAwFalse=(int)f[50];
    t.rotationEnabled=t.functionEnabledRFalse=(int)f[53];t.startIterationsR=(int)f[54];t.stopIterationsR=(int)f[55];
    t.rotation44a=(float4)(f[56],f[57],f[58],0);t.rotation44b=(float4)(f[59],f[60],f[61],0);
    t.rotationMatrix=(MhPolynomialMatrix){(float3)(f[62],f[63],f[64]),(float3)(f[65],f[66],f[67]),(float3)(f[68],f[69],f[70])};
    params.transformCommon=t;params.analyticDE=(MhPolynomialDE){f[51],f[52]};
    sExtendedAuxCl aux={0};aux.DE=*de;aux.r=length(z);aux.i=iteration;aux.c=constantPoint;aux.const_c=constantPoint;
    if(kind==6)z=QuaternionIteration(z,&params,&aux);
    else if(kind==7)z=Quaternion3dIteration(z,&params,&aux);
    else if(kind==8)z=Quaternion4dIteration(z,&params,&aux);
    else if(kind==9)z=QuaternionCubic4dIteration(z,&params,&aux);
    else if(kind==10)z=HypercomplexIteration(z,&params,&aux);
    else if(kind==11)z=HypercomplexV2Iteration(z,&params,&aux);
    *de=aux.DE;return z;
}
__kernel void polynomial_probe(__global const float *input,__constant float *config,__global float *output){
    int i=get_global_id(0),k=i*5;float4 z=(float4)(input[k],input[k+1],input[k+2],input[k+3]);float de=input[k+4];
    int tail=97;float4 cp=(float4)(config[tail+1],config[tail+2],config[tail+3],config[tail+4]);
    z=mh_polynomial_step(z,(int)config[2],(int)config[tail],config+7,&de,cp);
    output[k]=z.x;output[k+1]=z.y;output[k+2]=z.z;output[k+3]=z.w;output[k+4]=de;
}