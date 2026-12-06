// SPDX-License-Identifier: GPL-3.0-or-later
// Stable C boundary around unchanged official formula and preprocessing code.
#include "src/fractal.h"
#include "formula/definition/all_fractal_definitions.h"
#include "opencl_abi.hpp"
#define MH_API extern "C" __declspec(dllexport)
struct MhCore {std::shared_ptr<cParameterContainer> parameters;std::unique_ptr<sFractal> fractal;};
static std::unique_ptr<cAbstractFractal> mh_formula(int id){switch(id){
#include "factory.inc"
default:throw std::invalid_argument("Unknown official formula ID");}}
static void mh_error(char*message,int capacity,const char*text){if(message&&capacity>0){std::strncpy(message,text,capacity-1);message[capacity-1]=0;}}
MH_API int mh_core_abi(){return 1;}
MH_API const char* mh_core_contract(){return
#include "contract.inc"
;}
MH_API void* mh_core_create(const MhParameter*parameters,int count,char*error,int capacity){try{
 if(count<1||count>8192||!parameters)throw std::invalid_argument("Invalid parameter collection");
 auto core=std::make_unique<MhCore>();core->parameters=std::make_shared<cParameterContainer>(parameters,count);
 void*storage=::operator new(sizeof(sFractal));std::memset(storage,0,sizeof(sFractal));
 try{core->fractal.reset(new(storage)sFractal(core->parameters));}catch(...){::operator delete(storage);throw;}
 return core.release();
}catch(const std::exception&e){mh_error(error,capacity,e.what());return nullptr;}}
MH_API void mh_core_destroy(void*handle){delete static_cast<MhCore*>(handle);}
MH_API int mh_core_parameter_size(){return sizeof(sFractalCl);}
MH_API int mh_core_pack(void*handle,void*output,int capacity,char*error,int errorCapacity){try{
 if(!handle||!output||capacity<int(sizeof(sFractalCl)))throw std::invalid_argument("Insufficient official parameter buffer");
 auto packed=clCopySFractalCl(*static_cast<MhCore*>(handle)->fractal);std::memcpy(output,&packed,sizeof(packed));return sizeof(packed);
}catch(const std::exception&e){mh_error(error,errorCapacity,e.what());return 0;}}
// Out: formulaID, DE type, DE function, analytic function, coloring, C policy, bailout.
MH_API int mh_core_metadata(int id,double*out,char*error,int capacity){try{if(!out)throw std::invalid_argument("Missing output");auto f=mh_formula(id);out[0]=f->getInternalId();out[1]=f->getDeType();out[2]=f->getDeFunctionType();out[3]=f->getDeAnalyticFunction();out[4]=f->getColoringFunction();out[5]=f->getCpixelAddition();out[6]=f->getDefaultBailout();return 1;}catch(const std::exception&e){mh_error(error,capacity,e.what());return 0;}}
// Flat state: i, c[4], const_c[4], old_z[4], pos_neg,r,DE,DE0,dist,
// pseudoKleinianDE,actualScale,actualScaleA,color,colorHybrid,temp1000.
// All fields are round-tripped; no formula-specific state is discarded.
MH_API int mh_core_step(void*handle,int id,double*z,int vectorCount,double*state,int stateCount,char*error,int capacity){try{
 if(!handle||!z||!state||vectorCount!=4||stateCount!=24)throw std::invalid_argument("Expected core, vector[4] and state[24]");
 switch(id){
#include "unsupported.inc"
 }
 auto f=mh_formula(id);auto&fractal=*static_cast<MhCore*>(handle)->fractal;
 sExtendedAux aux{};int k=0;aux.i=static_cast<int>(state[k++]);
 auto get=[&](){CVector4 v(state[k],state[k+1],state[k+2],state[k+3]);k+=4;return v;};aux.c=get();aux.const_c=get();aux.old_z=get();
 double*fields[]={&aux.pos_neg,&aux.r,&aux.DE,&aux.DE0,&aux.dist,&aux.pseudoKleinianDE,&aux.actualScale,&aux.actualScaleA,&aux.color,&aux.colorHybrid,&aux.temp1000};for(auto p:fields)*p=state[k++];
 CVector4 v(z[0],z[1],z[2],z[3]);f->FormulaCode(v,&fractal,aux);z[0]=v.x;z[1]=v.y;z[2]=v.z;z[3]=v.w;
 k=0;state[k++]=aux.i;auto put=[&](const CVector4&v){state[k++]=v.x;state[k++]=v.y;state[k++]=v.z;state[k++]=v.w;};put(aux.c);put(aux.const_c);put(aux.old_z);for(auto p:fields)state[k++]=*p;
 return 1;
 }catch(const std::exception&e){mh_error(error,capacity,e.what());return 0;}}
