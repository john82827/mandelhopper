// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.Json.Serialization;
namespace Mandelhopper.Core;

/// <summary>Row-major affine local-to-parent map. Translation uses scene units.</summary>
public sealed record FieldAffine(double M00=1,double M01=0,double M02=0,double M03=0,
 double M10=0,double M11=1,double M12=0,double M13=0,
 double M20=0,double M21=0,double M22=1,double M23=0)
{
 public static FieldAffine Identity { get; }=new();
 [JsonIgnore] public double[] Values=>[M00,M01,M02,M03,M10,M11,M12,M13,M20,M21,M22,M23];
 public void Validate(){_ = Inverse();_ = DistanceScale;}
 public FieldAffine Inverse(){
  foreach(double v in Values)if(!double.IsFinite(v)||Math.Abs(v)>1e12)throw new ArgumentException("Field Transform requires finite affine entries with magnitude <= 1e12.");
  double a=M11*M22-M12*M21,b=M02*M21-M01*M22,c=M01*M12-M02*M11;
  double d=M12*M20-M10*M22,e=M00*M22-M02*M20,f=M02*M10-M00*M12;
  double g=M10*M21-M11*M20,h=M01*M20-M00*M21,i=M00*M11-M01*M10;
  double det=M00*a+M01*d+M02*g;
  if(!double.IsFinite(det)||Math.Abs(det)<1e-24)throw new ArgumentException("Field Transform must be invertible; zero scale and projective maps are unsupported.");
  var r=new FieldAffine(a/det,b/det,c/det,-(a*M03+b*M13+c*M23)/det,d/det,e/det,f/det,-(d*M03+e*M13+f*M23)/det,g/det,h/det,i/det,-(g*M03+h*M13+i*M23)/det);
  foreach(double v in r.Values)if(!double.IsFinite(v)||Math.Abs(v)>1e12)throw new ArgumentException("Field Transform inverse exceeds the supported coordinate range.");
  return r;
 }
 /// <summary>Conservative minimum singular value: distances remain safe under shear / unequal scale.</summary>
 [JsonIgnore] public double DistanceScale {
  get {
   // Largest singular value of the inverse avoids the cancellation in the
   // smallest eigenvalue of A^T A for heavily sheared/unequal transforms.
   double inverseNorm=LargestNorm(Inverse()),forwardNorm=LargestNorm(this);
   double scale=1/inverseNorm;
   if(!double.IsFinite(scale)||scale<1e-6*(1-1e-10)||forwardNorm>1e6*(1+1e-10)||forwardNorm*inverseNorm>1e6*(1+1e-10))throw new ArgumentException("Field Transform scales must lie within 1e-6..1e6 and condition number <= 1e6.");
   return scale;
  }
 }
 private static double LargestNorm(FieldAffine matrix){
  var v=matrix.Values;var s=new double[3,3];
  for(int i=0;i<3;i++)for(int j=0;j<3;j++)for(int k=0;k<3;k++)s[i,j]+=v[k*4+i]*v[k*4+j];
  double magnitude=Math.Max(s[0,0],Math.Max(s[1,1],s[2,2]));
  for(int step=0;step<32;step++){
   int p=0,q=1;if(Math.Abs(s[0,2])>Math.Abs(s[p,q])){p=0;q=2;}if(Math.Abs(s[1,2])>Math.Abs(s[p,q])){p=1;q=2;}
   if(Math.Abs(s[p,q])<1e-15*magnitude)break;
   double angle=.5*Math.Atan2(2*s[p,q],s[q,q]-s[p,p]),co=Math.Cos(angle),si=Math.Sin(angle);
   double pp=co*co*s[p,p]-2*si*co*s[p,q]+si*si*s[q,q],qq=si*si*s[p,p]+2*si*co*s[p,q]+co*co*s[q,q];
   for(int k=0;k<3;k++)if(k!=p&&k!=q){double x=s[k,p],y=s[k,q];s[k,p]=s[p,k]=co*x-si*y;s[k,q]=s[q,k]=si*x+co*y;}
   s[p,p]=pp;s[q,q]=qq;s[p,q]=s[q,p]=0;
  }
  double upper=0;for(int i=0;i<3;i++){double row=s[i,i];for(int j=0;j<3;j++)if(i!=j)row+=Math.Abs(s[i,j]);upper=Math.Max(upper,row);}
  return Math.Sqrt(upper)*(1+2e-12);
 }
 public (double X,double Y,double Z) Point(double x,double y,double z)=>(M00*x+M01*y+M02*z+M03,M10*x+M11*y+M12*z+M13,M20*x+M21*y+M22*z+M23);
 /// <summary>this after right (column-vector convention).</summary>
 public FieldAffine Compose(FieldAffine right){
  var a=Values;var b=right.Values;var c=new double[12];
  for(int i=0;i<3;i++){for(int j=0;j<3;j++)for(int k=0;k<3;k++)c[i*4+j]+=a[i*4+k]*b[k*4+j];c[i*4+3]=a[i*4+3];for(int k=0;k<3;k++)c[i*4+3]+=a[i*4+k]*b[k*4+3];}
  return new(c[0],c[1],c[2],c[3],c[4],c[5],c[6],c[7],c[8],c[9],c[10],c[11]);
 }
}
