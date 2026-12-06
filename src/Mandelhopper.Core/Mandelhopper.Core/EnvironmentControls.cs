using System;
using System.IO;

namespace Mandelhopper.Core;

public sealed record EnvironmentControls(bool Enabled = false, string EnvironmentPath = "")
{
	public void Validate()
	{
		if (!string.IsNullOrWhiteSpace(EnvironmentPath) && !Path.IsPathFullyQualified(EnvironmentPath))
		{
			throw new ArgumentException("Environment Map Path must be an absolute image path.");
		}
	}
}
