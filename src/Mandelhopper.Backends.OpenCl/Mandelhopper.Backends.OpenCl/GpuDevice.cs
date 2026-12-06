// SPDX-License-Identifier: GPL-3.0-or-later
namespace Mandelhopper.Backends.OpenCl;

/// <summary>裝置種類，也是自動選擇的優先順序（數字小的優先）。Device kind, also the automatic preference order.</summary>
public enum GpuDeviceKind
{
	DiscreteGpu = 0,
	IntegratedGpu = 1,
}

public sealed record GpuDevice(nint Handle, string Name, string Vendor, string Version, GpuDeviceKind Kind = GpuDeviceKind.DiscreteGpu)
{
	public string KindLabel => Kind switch
	{
		GpuDeviceKind.IntegratedGpu => "Integrated GPU",
		_ => "Discrete GPU",
	};
}
