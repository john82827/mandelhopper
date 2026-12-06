// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>MT19937 (2002 seeding), with GSL uniform and rejection scaling.
/// Mandelbulber random.cpp explicitly selects gsl_rng_mt19937; seed0 uses4357.
/// Reference: https://www.gnu.org/software/gsl/doc/html/rng.html</summary>
public sealed class OfficialLightRandom{
 readonly uint[] state=new uint[624];int index=624;
 public OfficialLightRandom(uint seed){state[0]=seed==0?4357:seed;for(int i=1;i<624;i++)state[i]=unchecked(1812433253u*(state[i-1]^(state[i-1]>>30))+(uint)i);}
 OfficialLightRandom(OfficialLightRandom source){Array.Copy(source.state,state,624);index=source.index;}
 public OfficialLightRandom Copy()=>new(this);
 public uint NextUInt(){
  if(index>=624){for(int i=0;i<624;i++){uint y=(state[i]&0x80000000u)|(state[(i+1)%624]&0x7fffffffu);state[i]=state[(i+397)%624]^(y>>1)^((y&1u)==0?0:0x9908b0dfu);}index=0;}
  uint value=state[index++];value^=value>>11;value^=(value<<7)&0x9d2c5680u;value^=(value<<15)&0xefc60000u;return value^(value>>18);
 }
 public double Uniform()=>NextUInt()/4294967296.0;
 public double Between(double min,double max)=>min+Uniform()*(max-min);
 public uint Below(uint count){if(count==0)throw new ArgumentOutOfRangeException(nameof(count));uint scale=uint.MaxValue/count,k;do{k=NextUInt()/scale;}while(k>=count);return k;}
 public double Inclusive(double min,double max,double resolution=1){uint count=checked((uint)Math.Round((max-min)/resolution,MidpointRounding.AwayFromZero)+1);return min+resolution*Below(count);}
 public void Advance(int count){if(count<0)throw new ArgumentOutOfRangeException(nameof(count));for(int i=0;i<count;i++)NextUInt();}
}
