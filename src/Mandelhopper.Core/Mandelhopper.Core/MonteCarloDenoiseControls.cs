// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
public sealed record MonteCarloDenoiseControls(bool Enabled=false,int Strength=1,bool PreserveGeometry=true){public void Validate(){if(Strength<0||Strength>3)throw new ArgumentException("Official MC denoiser strength0..3 (Light,Medium,Strong,Extreme) required.");}}
