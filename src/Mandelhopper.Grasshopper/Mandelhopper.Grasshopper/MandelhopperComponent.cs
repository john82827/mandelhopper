// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

/// <summary>
/// 1.0.0：Mandelhopper 元件的共用基底。求解完成後（下游元件取資料之前）把文字輸出、執行訊息與元件下方的 Message
/// 中的雙語標記整理成「英文全文、空一行、中文全文」（<see cref="Bilingual.Format"/>）。只改繼承，GUID 與輸入輸出不變。
/// Shared base of Mandelhopper components: formats bilingual markers in text outputs, runtime messages and Message as the
/// English text, a blank line, then the Chinese text.
/// </summary>
public abstract class MandelhopperComponent : GH_Component
{
	protected MandelhopperComponent() { }

	protected MandelhopperComponent(string name, string nickname, string description, string category, string subCategory)
		: base(name, nickname, description, category, subCategory) { }

	public override void ComputeData()
	{
		SavedLocation.Clear(this);
		base.ComputeData();
		SavedLocation.Append(this);
		BilingualOutputs.Apply(this);
	}
}

/// <summary>
/// 1.0.0：出圖／匯出元件的 Status（或 Report）最後加上：
/// 「GPU：型號（種類、負載）」——有 GPU 輸入的元件，開檔求解時就顯示會用哪張顯卡；
/// 「會存到：完整路徑」——輸出路徑輸入解析後的位置，還沒出圖就顯示；
/// 「存到：完整路徑」——元件自己的 Image／File／EXR／Folder 輸出是已存在的路徑時（已存檔）。
/// Appends the GPU that will be used, the resolved output location, and the last saved path to Status.
/// </summary>
internal static class SavedLocation
{
	static readonly string[] SavedOutputs = { "Image", "File", "EXR", "Folder", "Preset Folder" };
	static readonly string[] StatusOutputs = { "Status", "Report" };
	// 輸出位置的輸入名稱（讀取用的 Resume Folder、貼圖 Path 等不算；元件也必須有上面的存檔輸出）
	static readonly string[] DestinationInputs = { "Path", "Folder", "Library Folder" };
	static readonly System.Runtime.CompilerServices.ConditionalWeakTable<GH_Component, Dictionary<string, string>> destinations = new();
	static IReadOnlyList<Mandelhopper.Backends.OpenCl.GpuDevice>? devices;
	static string? deviceError;

	internal static void Clear(GH_Component component) => destinations.Remove(component);

	internal static void Record(GH_Component component, string inputName, string path)
	{
		if (Array.IndexOf(DestinationInputs, inputName) < 0 || string.IsNullOrWhiteSpace(path)) return;
		destinations.GetOrCreateValue(component)[inputName] = path;
	}

	/// <summary>GPU 輸入值實際會用的顯卡；裝置清單在這個 Rhino 工作階段只列舉一次。</summary>
	internal static string DescribeGpu(int requested)
	{
		try
		{
			if (devices is null && deviceError is null)
			{
				try { devices = Mandelhopper.Backends.OpenCl.OpenClMandelbulb.EnumerateGpuDevices(); }
				catch (Exception e) { deviceError = e.Message; }
			}
			if (devices is null) return Bilingual.T("No OpenCL GPU: ", "找不到 OpenCL GPU：") + deviceError;
			int index = Mandelhopper.Backends.OpenCl.OpenClMandelbulb.ResolveDeviceIndex(requested, devices);
			return index >= 0 && index < devices.Count ? Mandelhopper.Backends.OpenCl.GpuLoadSetting.Describe(devices[index])
				: Bilingual.T($"GPU number {requested} is not available ({devices.Count} found)", $"沒有第 {requested} 個 GPU（共 {devices.Count} 個）");
		}
		catch (Exception e) when (e is InvalidOperationException or ArgumentException) { return e.Message; }
	}

	internal static void Append(GH_Component component)
	{
		IGH_Param? status = null;
		foreach (string name in StatusOutputs)
		{
			status = component.Params.Output.Find(p => p.Name == name);
			if (status is not null) break;
		}
		if (status is null) return;
		bool exporter = component.Params.Output.Exists(p => Array.IndexOf(SavedOutputs, p.Name) >= 0);
		var lines = new List<string>();
		// 1. 會用哪張顯卡（Preview 元件在畫格完成後自己顯示，不在這裡加）
		IGH_Param? gpuInput = component.Params.Input.Find(p => p.Name == "GPU");
		if (gpuInput is not null && component is not RayMarchPreview and not OfficialKernelPreviewComponent)
		{
			int requested = 0;
			foreach (IGH_Goo goo in gpuInput.VolatileData.AllData(true))
				if (goo is GH_Integer i) { requested = i.Value; break; }
			lines.Add("GPU: " + DescribeGpu(requested));
		}
		// 2. 已存檔的位置；還沒存檔時顯示會存到哪裡
		string? saved = null;
		foreach (string name in SavedOutputs)
		{
			IGH_Param? output = component.Params.Output.Find(p => p.Name == name);
			if (output is null) continue;
			foreach (IGH_Goo goo in output.VolatileData.AllData(true))
				if (goo is GH_String s && IsSaved(s.Value)) { saved = s.Value; break; }
			if (saved is not null) break;
		}
		if (exporter && destinations.TryGetValue(component, out var targets))
			foreach (string target in targets.Values)
				if (saved is null || !saved.StartsWith(Path.GetDirectoryName(target.TrimEnd('\\')) ?? target, StringComparison.OrdinalIgnoreCase))
					lines.Add(Bilingual.T("Output location: " + target, "輸出位置：" + target));
		if (saved is not null) lines.Add(Bilingual.T("Saved to: " + saved, "存到：" + saved));
		if (lines.Count == 0) return;
		foreach (IGH_Goo goo in status.VolatileData.AllData(false))
			if (goo is GH_String text)
			{
				foreach (string line in lines)
					if (!text.Value.Contains(line, StringComparison.OrdinalIgnoreCase))
						text.Value = text.Value.TrimEnd() + "\n" + line;
				return;
			}
		// 元件沒有輸出狀態文字（沒有資料或只有空值，例如還沒有輸入就結束求解）時，直接放這幾行
		status.ClearData();
		status.AddVolatileData(new global::Grasshopper.Kernel.Data.GH_Path(0), 0, new GH_String(string.Join("\n", lines)));
	}

	static bool IsSaved(string? path)
	{
		if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(new[] { '\n', '\r' }) >= 0) return false;
		try { return System.IO.Path.IsPathFullyQualified(path) && (System.IO.File.Exists(path) || System.IO.Directory.Exists(path)); }
		catch (ArgumentException) { return false; }
	}
}

internal static class BilingualOutputs
{
	internal static void Apply(GH_Component component)
	{
		foreach (IGH_Param output in component.Params.Output)
			foreach (IGH_Goo goo in output.VolatileData.AllData(false))
				if (goo is GH_String text && Bilingual.HasMarkers(text.Value)) text.Value = Bilingual.Format(text.Value);
		if (Bilingual.HasMarkers(component.Message)) component.Message = Bilingual.English(component.Message);
		var levels = new[] { GH_RuntimeMessageLevel.Error, GH_RuntimeMessageLevel.Warning, GH_RuntimeMessageLevel.Remark };
		var messages = new List<(GH_RuntimeMessageLevel, string)>();
		bool marked = false;
		foreach (var level in levels)
			foreach (string message in component.RuntimeMessages(level))
			{
				messages.Add((level, message));
				marked |= Bilingual.HasMarkers(message);
			}
		if (!marked) return;
		component.ClearRuntimeMessages();
		foreach (var (level, message) in messages) component.AddRuntimeMessage(level, Bilingual.Format(message));
	}
}
