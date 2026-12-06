using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Mandelhopper.Core;

public static class PngWriter
{
	public static void Save(RenderFrame frame, string path)
	{
		if (frame.Width < 1 || frame.Height < 1 || frame.Pixels.Length != checked(frame.Width * frame.Height * 8))
		{
			throw new ArgumentException("Invalid frame.");
		}
		if (!Path.IsPathFullyQualified(path))
		{
			throw new ArgumentException("PNG path must be absolute.");
		}
		using FileStream fileStream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
		try
		{
			fileStream.Write(new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 });
			byte[] array = new byte[13];
			BinaryPrimitives.WriteInt32BigEndian(array.AsSpan(0, 4), frame.Width);
			BinaryPrimitives.WriteInt32BigEndian(array.AsSpan(4, 4), frame.Height);
			array[8] = 8;
			array[9] = 6;
			Chunk(fileStream, "IHDR", array);
			using MemoryStream memoryStream = new MemoryStream();
			using (ZLibStream zLibStream = new ZLibStream(memoryStream, CompressionLevel.Fastest, leaveOpen: true))
			{
				byte[] array2 = new byte[checked(1 + frame.Width * 4)];
				for (int i = 0; i < frame.Height; i++)
				{
					for (int j = 0; j < frame.Width; j++)
					{
						for (int k = 0; k < 4; k++)
						{
							float num = frame.Pixels[(i * frame.Width + j) * 8 + k];
							if (!float.IsFinite(num))
							{
								throw new InvalidDataException("Nonfinite image channel.");
							}
							array2[1 + j * 4 + k] = (byte)Math.Clamp((int)Math.Round(num * 255f), 0, 255);
						}
					}
					zLibStream.Write(array2);
				}
			}
			Chunk(fileStream, "IDAT", memoryStream.ToArray());
			Chunk(fileStream, "IEND", Array.Empty<byte>());
		}
		catch
		{
			throw;
		}
	}

	private static void Chunk(Stream output, string kind, byte[] data)
	{
		Span<byte> span = stackalloc byte[4];
		BinaryPrimitives.WriteInt32BigEndian(span, data.Length);
		output.Write(span);
		byte[] bytes = Encoding.ASCII.GetBytes(kind);
		output.Write(bytes);
		output.Write(data);
		uint num = uint.MaxValue;
		foreach (byte item in bytes.Concat(data))
		{
			num ^= item;
			for (int i = 0; i < 8; i++)
			{
				num = (((num & 1) != 0) ? (0xEDB88320u ^ (num >> 1)) : (num >> 1));
			}
		}
		BinaryPrimitives.WriteUInt32BigEndian(span, ~num);
		output.Write(span);
	}
}
