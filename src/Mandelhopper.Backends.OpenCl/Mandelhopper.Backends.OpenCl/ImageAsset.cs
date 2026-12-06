namespace Mandelhopper.Backends.OpenCl;

internal sealed record ImageAsset(string Key, int Width, int Height, byte[] Rgb);
