using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Mandelhopper.Backends.OpenCl;

internal static class ImageAssets
{
	private const long MaximumPixels = 67108864L;

	private static readonly object Sync = new object();

	private static readonly Dictionary<string, ImageAsset> Cache = new Dictionary<string, ImageAsset>(StringComparer.OrdinalIgnoreCase);

	private static readonly Lazy<ImageAsset> OfficialBackground = new Lazy<ImageAsset>(() => Embedded("Mandelhopper.Upstream.background.rgb", 1500, 750, "official:background.jpg"));

	private static readonly Lazy<ImageAsset> OfficialLightMap = new Lazy<ImageAsset>(() => Embedded("Mandelhopper.Upstream.lightmap.rgb", 512, 512, "official:lightmap.jpg"));

	private static readonly Lazy<ImageAsset> OfficialEnvironment = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.envmap.jpg", "official:envmap.jpg"));

	private static readonly Lazy<ImageAsset> OfficialColorTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.color_texture.jpg", "official:color_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialLuminosityTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.luminosity_texture.jpg", "official:luminosity_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialDiffusionTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.diffusion_texture.jpg", "official:diffusion_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialRoughnessTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.roughness_texture.jpg", "official:roughness_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialNormalMapTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.normal_map_texture.jpg", "official:normal_map_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialReflectanceTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.reflectance_texture.jpg", "official:reflectance_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialDisplacementTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.displacement_texture.jpg", "official:displacement_texture.jpg"));

	private static readonly Lazy<ImageAsset> OfficialProjectionTexture = new Lazy<ImageAsset>(() => EmbeddedImage("Mandelhopper.Upstream.water_caustics.jpg", "official:water_caustics.jpg"));

	public static ImageAsset Background(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Background Texture Path");
		}
		return OfficialBackground.Value;
	}

	public static ImageAsset LightMap(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "AO Light Map Path");
		}
		return OfficialLightMap.Value;
	}

	public static ImageAsset Environment(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Environment Map Path");
		}
		return OfficialEnvironment.Value;
	}

	public static ImageAsset ColorTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Color Texture Path");
		}
		return OfficialColorTexture.Value;
	}

	public static ImageAsset LuminosityTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Luminosity Texture Path");
		}
		return OfficialLuminosityTexture.Value;
	}

	public static ImageAsset DiffusionTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Diffusion Texture Path");
		}
		return OfficialDiffusionTexture.Value;
	}

	public static ImageAsset RoughnessTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Roughness Texture Path");
		}
		return OfficialRoughnessTexture.Value;
	}

	public static ImageAsset NormalMapTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Normal Map Texture Path");
		}
		return OfficialNormalMapTexture.Value;
	}

	public static ImageAsset ReflectanceTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Reflectance Texture Path");
		}
		return OfficialReflectanceTexture.Value;
	}

 public static ImageAsset TransparencyTexture(string path)=>string.IsNullOrWhiteSpace(path)?EmbeddedImage("Mandelhopper.Upstream.transparency_texture.jpg","official:transparency_texture.jpg"):File(path,"Transparency texture");
 public static ImageAsset TransparencyAlphaTexture(string path)=>string.IsNullOrWhiteSpace(path)?EmbeddedImage("Mandelhopper.Upstream.transparency_alpha_texture.jpg","official:transparency_alpha_texture.jpg"):File(path,"Transparency alpha texture");
	public static ImageAsset DisplacementTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Displacement Texture Path");
		}
		return OfficialDisplacementTexture.Value;
	}

	public static ImageAsset ProjectionTexture(string path)
	{
		if (!string.IsNullOrWhiteSpace(path))
		{
			return File(path, "Projection Light Texture Path");
		}
		return OfficialProjectionTexture.Value;
	}

	private static ImageAsset Embedded(string resource, int width, int height, string key)
	{
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Embedded Mandelbulber asset '" + resource + "' is missing.");
		byte[] array = new byte[checked(width * height * 3)];
		stream.ReadExactly(array);
		return new ImageAsset(key, width, height, array);
	}

	private static ImageAsset EmbeddedImage(string resource, string key)
	{
		using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Embedded Mandelbulber asset '" + resource + "' is missing.");
		using Bitmap source = new Bitmap(stream);
		return Decode(source, key);
	}

	private static ImageAsset File(string path, string inputName)
	{
		if (!Path.IsPathFullyQualified(path))
		{
			throw new ArgumentException(inputName + " must be an absolute image path.");
		}
		string fullPath = Path.GetFullPath(path);
		FileInfo fileInfo = new FileInfo(fullPath);
		if (!fileInfo.Exists)
		{
			throw new FileNotFoundException(inputName + " does not exist: " + fullPath, fullPath);
		}
		string text = $"{fullPath}|{fileInfo.Length}|{fileInfo.LastWriteTimeUtc.Ticks}";
		lock (Sync)
		{
			if (Cache.TryGetValue(fullPath, out ImageAsset value) && value.Key == text)
			{
				return value;
			}
		}
		ImageAsset imageAsset;
		try
		{
			using Bitmap source = new Bitmap(fullPath);
			imageAsset = Decode(source, text);
		}
		catch (Exception ex) when (((ex is ArgumentException || ex is ExternalException || ex is OutOfMemoryException) ? 1 : 0) != 0)
		{
			throw new InvalidDataException(inputName + " could not decode '" + fullPath + "'. Use a Windows-supported PNG, JPG, BMP, GIF, or TIFF image.", ex);
		}
		lock (Sync)
		{
			Cache[fullPath] = imageAsset;
			return imageAsset;
		}
	}

	private static ImageAsset Decode(Bitmap source, string key)
	{
		if (source.Width < 1 || source.Height < 1 || (long)source.Width * (long)source.Height > 67108864)
		{
			throw new InvalidDataException("Image dimensions are empty or exceed 67,108,864 pixels.");
		}
		using Bitmap bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.CompositingMode = CompositingMode.SourceCopy;
			graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
		}
		Rectangle rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
		BitmapData bitmapData = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
		try
		{
			byte[] array = new byte[checked(bitmap.Width * bitmap.Height * 3)];
			byte[] array2 = new byte[Math.Abs(bitmapData.Stride)];
			for (int i = 0; i < bitmap.Height; i++)
			{
				Marshal.Copy(IntPtr.Add(bitmapData.Scan0, i * bitmapData.Stride), array2, 0, array2.Length);
				int num = i * bitmap.Width * 3;
				for (int j = 0; j < bitmap.Width; j++)
				{
					array[num + 3 * j] = array2[3 * j + 2];
					array[num + 3 * j + 1] = array2[3 * j + 1];
					array[num + 3 * j + 2] = array2[3 * j];
				}
			}
			return new ImageAsset(key, bitmap.Width, bitmap.Height, array);
		}
		finally
		{
			bitmap.UnlockBits(bitmapData);
		}
	}
}
