// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class MandelhopperAssemblyInfo : GH_AssemblyInfo
{
	static readonly Lazy<Bitmap?> icon = new(() =>
	{
		using var stream = typeof(MandelhopperAssemblyInfo).Assembly.GetManifestResourceStream("Mandelhopper.PluginIcon24.png");
		return stream is null ? null : new Bitmap(stream);
	});

	public override string Name => "Mandelhopper";

	public override Bitmap Icon => icon.Value!;

	public override string Description => "Mandelbulber 2.34 fractals in Grasshopper: original formula components, nine-slot hybrids, and the official OpenCL kernel for viewport preview and image capture. GPL-3.0-or-later.";

	public override Guid Id => new Guid("c7b28e0d-c6b3-44f5-aacf-880a20f13c96");

	public override string AuthorName => "Mandelhopper contributors";

	public override string AuthorContact => "";

	public override string Version => "1.0.0";

	public override GH_LibraryLicense License => GH_LibraryLicense.opensource;
}
