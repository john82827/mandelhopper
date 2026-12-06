// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
// OpenCL host ABI only; the upstream generated copy functions do field mapping.
using cl_int=int;
using cl_float=float;
union alignas(16) cl_float4 {float s[4];};
using cl_float3=cl_float4;
struct matrix33 {cl_float3 m1,m2,m3;};
inline cl_float3 toClFloat3(const CVector3&v){return {{float(v.x),float(v.y),float(v.z),0}};}
inline cl_float4 toClFloat4(const CVector4&v){return {{float(v.x),float(v.y),float(v.z),float(v.w)}};}
inline matrix33 toClMatrix33(const CRotationMatrix&v){auto m=v.GetMatrix();return {{{float(m.m11),float(m.m12),float(m.m13),0}},{{float(m.m21),float(m.m22),float(m.m23),0}},{{float(m.m31),float(m.m32),float(m.m33),0}}};}
#include "fractal_host_cl.h"
