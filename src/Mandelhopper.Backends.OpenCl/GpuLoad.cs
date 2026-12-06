// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Diagnostics;
using System.Threading;

namespace Mandelhopper.Backends.OpenCl;

/// <summary>
/// 1.0.0：GPU 負載上限。Auto = 內顯 Balanced、獨立顯卡 Full；Full = 不限制（與先前逐位元相同）；
/// Balanced ≈ GPU 佔用 2/3；Light ≈ 1/3。只在每個派送之間讓出時間，不改分塊、取樣或亂數，所以圖像不變，只是比較慢。
/// GPU load limit: Auto = Balanced on integrated GPUs, Full on discrete GPUs. Throttling only idles between dispatches,
/// so images are unchanged; it keeps the desktop responsive on shared (integrated) GPUs.
/// </summary>
public enum GpuLoad
{
	Auto = 0,
	Full = 1,
	Balanced = 2,
	Light = 3,
}

/// <summary>這個 Rhino 工作階段的 GPU 負載設定（GPU Load 元件設定；沒有元件時為 Auto）。</summary>
public static class GpuLoadSetting
{
	static int current;

	public static GpuLoad Current
	{
		get => (GpuLoad)Volatile.Read(ref current);
		set => Volatile.Write(ref current, (int)value);
	}

	/// <summary>實際套用的模式。測試用環境變數 MANDELHOPPER_GPU_LOAD（Full／Balanced／Light）在 Auto 時優先。</summary>
	public static GpuLoad Effective(GpuDevice device)
	{
		GpuLoad load = Current;
		if (load == GpuLoad.Auto && Enum.TryParse(Environment.GetEnvironmentVariable("MANDELHOPPER_GPU_LOAD"), true, out GpuLoad forced) && forced != GpuLoad.Auto) load = forced;
		if (load == GpuLoad.Auto) load = device.Kind == GpuDeviceKind.IntegratedGpu ? GpuLoad.Balanced : GpuLoad.Full;
		return load;
	}

	/// <summary>狀態文字用：「型號 (Integrated GPU, GPU load Balanced)」，讓使用者確認實際使用哪張卡。</summary>
	public static string Describe(GpuDevice device) => $"{device.Name} ({device.KindLabel}, GPU load {Label(Effective(device))})";

	public static string Label(GpuLoad load) => load switch
	{
		GpuLoad.Balanced => "Balanced",
		GpuLoad.Light => "Light",
		_ => "Full",
	};
}

/// <summary>
/// 每個派送之後呼叫 <see cref="Pace"/>：依上次呼叫以來的忙碌時間閒置一段比例的時間（Balanced 0.5 倍、Light 2 倍，單次最多 1 秒）。
/// Call <see cref="Pace"/> after each dispatch; it idles for a fraction of the busy time since the previous call.
/// </summary>
public sealed class GpuPacer
{
	readonly double idleRatio;
	readonly Stopwatch busy = Stopwatch.StartNew();

	public GpuPacer(GpuDevice device)
	{
		Load = GpuLoadSetting.Effective(device);
		idleRatio = Load switch { GpuLoad.Balanced => 0.5, GpuLoad.Light => 2.0, _ => 0.0 };
	}

	public GpuLoad Load { get; }

	public bool Active => idleRatio > 0;

	/// <summary>累計閒置時間（毫秒），回報用。</summary>
	public double IdleMilliseconds { get; private set; }

	// Windows 計時器精度約 15 毫秒：短的 tile 只累積閒置額度，滿 16 毫秒才一次閒置，並以實際閒置時間扣除，佔用比例才準確。
	double debt;

	public void Pace(CancellationToken token)
	{
		if (idleRatio <= 0) return;
		debt = Math.Min(debt + busy.Elapsed.TotalMilliseconds * idleRatio, 1000.0);
		if (debt >= 16.0)
		{
			long start = Stopwatch.GetTimestamp();
			token.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(debt));
			double slept = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
			IdleMilliseconds += slept;
			debt -= slept; // 多睡的部分記為額度，下次少睡
		}
		busy.Restart();
	}
}
