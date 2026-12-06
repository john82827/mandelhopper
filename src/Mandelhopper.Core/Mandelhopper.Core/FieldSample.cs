namespace Mandelhopper.Core;

public readonly record struct FieldSample(Vector4d Z, double Derivative, double Radius, double Distance, int ReportedIterations, bool MaxIterations);
