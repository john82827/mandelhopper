// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

/// <summary>
/// 1.0.0：路徑型輸入接受相對路徑，讓範例 GH 檔不必寫死任何一台電腦的資料夾。
/// 解析順序：.gh 所在資料夾 → 套件 Examples → 套件 OfficialKernel（原版貼圖），先找到既有檔案或資料夾的為準。
/// 都找不到時（新的輸出資料夾或檔案）：.gh 已存檔且不在套件資料夾內 → 相對於 .gh；否則（未存檔，或直接開啟套件裡的範例）
/// → 「文件\Mandelhopper」，避免寫進安裝資料夾（升級或解除安裝時會被刪掉）。求解時不建立資料夾，真正出圖或匯出時才建立（OutputFolder）。
/// 絕對路徑原樣傳回（舊行為）；會展開 %USERPROFILE% 等環境變數。相對路徑在元件上以 Remark 顯示實際對應到的完整路徑。
/// Relative paths resolve against the .gh folder, the package Examples folder and the package OfficialKernel folder.
/// New outputs go next to a saved .gh file, or to Documents\Mandelhopper when the file is unsaved or inside the package.
/// </summary>
internal static class PathInput
{
	static string PackageFolder => Path.GetDirectoryName(typeof(PathInput).Assembly.Location) ?? AppContext.BaseDirectory;

	internal static string ExamplesFolder => Path.Combine(PackageFolder, "Examples");

	/// <summary>未存檔或套件內 GH 檔的輸出位置：文件\Mandelhopper。</summary>
	internal static string UserFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mandelhopper");

	static bool InPackage(string folder, string packageFolder)
	{
		string package = Path.GetFullPath(packageFolder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		return (Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(package, StringComparison.OrdinalIgnoreCase);
	}

	internal static string Resolve(IGH_DocumentObject owner, string? path) => Resolve(owner, path, out _);

	static string Resolve(IGH_DocumentObject owner, string? path, out bool relative)
	{
		string? documentFolder = null;
		if (!string.IsNullOrWhiteSpace(path) && owner.OnPingDocument()?.FilePath is { Length: > 0 } file) documentFolder = Path.GetDirectoryName(file);
		return Resolve(path, documentFolder, PackageFolder, UserFolder, out relative);
	}

	/// <summary>不依賴 GH 的解析本體（離線測試用）。</summary>
	internal static string Resolve(string? path, string? documentFolder, string packageFolder, string userFolder, out bool relative)
	{
		relative = false;
		if (string.IsNullOrWhiteSpace(path)) return path ?? "";
		string value = Environment.ExpandEnvironmentVariables(path.Trim());
		if (value.IndexOfAny(new[] { '\n', '\r' }) >= 0 || value.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return path;
		try
		{
			if (Path.IsPathFullyQualified(value)) return value;
			relative = true;
			foreach (string? root in new[] { documentFolder, Path.Combine(packageFolder, "Examples"), Path.Combine(packageFolder, "OfficialKernel") })
			{
				if (root is null) continue;
				string candidate = Path.GetFullPath(Path.Combine(root, value));
				if (File.Exists(candidate) || Directory.Exists(candidate)) return candidate;
			}
			string outputRoot = documentFolder is not null && !InPackage(documentFolder, packageFolder) ? documentFolder : userFolder;
			string target = Path.GetFullPath(Path.Combine(outputRoot, value));
			return target;
		}
		catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return path;
		}
	}

	internal static bool Get(IGH_DocumentObject owner, IGH_DataAccess da, int index, ref string value)
	{
		if (!da.GetData(index, ref value)) return false;
		value = Resolve(owner, value, out bool relative);
		if (owner is GH_Component component && index < component.Params.Input.Count) SavedLocation.Record(component, component.Params.Input[index].Name, value);
		if (relative && owner is GH_ActiveObject active)
			active.AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, (File.Exists(value) || Directory.Exists(value)
				? Mandelhopper.Core.Bilingual.T("Relative path resolved to", "相對路徑對應到")
				: Mandelhopper.Core.Bilingual.T("Relative path: output will be saved to (folder created when it saves)", "相對路徑：輸出會存到（存檔時才建立資料夾）")) + ": " + value);
		return true;
	}
}
