using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;
using Rhino.Render;

namespace Mandelhopper.Grasshopper;

internal sealed record ViewportDisplayProfile(string Mode, bool Enabled, bool PreProcessTexture, bool PostProcessFrameBuffer, float Gamma, bool Fade, Color FadeColor, float FadeAmount, bool Dither, float Transparency)
{
	public string Description
	{
		get
		{
			if (!Enabled)
			{
				return "Display mode matching off";
			}
			List<string> list = new List<string>();
			if (Fade)
			{
				list.Add($"fade {FadeAmount:0.###}");
			}
			if (Dither)
			{
				list.Add($"transparency {Transparency:0.###}");
			}
			if (PostProcessFrameBuffer)
			{
				list.Add($"framebuffer gamma {Gamma:0.###}");
			}
			if (list.Count != 0)
			{
				return Mode + "; " + string.Join(", ", list);
			}
			return Mode + "; no public color effects";
		}
	}

	private static readonly ConcurrentDictionary<Guid, ViewportDisplayProfile> Observed = new ConcurrentDictionary<Guid, ViewportDisplayProfile>();

	public static void Observe(DrawEventArgs e)
	{
		Observed[e.Viewport.Id] = Read(e.Viewport, e.RhinoDoc, e.Display.DisplayPipelineAttributes, enabled: true);
	}

	public static ViewportDisplayProfile Read(RhinoViewport viewport, RhinoDoc document, bool enabled)
	{
		string localName = viewport.DisplayMode.LocalName;
		if (!enabled)
		{
			return new ViewportDisplayProfile(localName, Enabled: false, PreProcessTexture: false, PostProcessFrameBuffer: false, 1f, Fade: false, Color.Empty, 0f, Dither: false, 0f);
		}
		if (Observed.TryGetValue(viewport.Id, out ViewportDisplayProfile value) && value.Mode == localName)
		{
			return value;
		}
		return Read(viewport, document, viewport.DisplayMode.DisplayAttributes, enabled: true);
	}

	private static ViewportDisplayProfile Read(RhinoViewport viewport, RhinoDoc document, DisplayPipelineAttributes attributes, bool enabled)
	{
		string localName = viewport.DisplayMode.LocalName;
		if (!enabled)
		{
			return new ViewportDisplayProfile(localName, Enabled: false, PreProcessTexture: false, PostProcessFrameBuffer: false, 1f, Fade: false, Color.Empty, 0f, Dither: false, 0f);
		}
		bool preProcessTextures;
		bool postProcessFrameBuffer;
		float num;
		if (attributes.LinearWorkflowUsage == DisplayPipelineAttributes.LinearWorkflowUsages.Custom)
		{
			preProcessTextures = attributes.PreProcessTextures;
			postProcessFrameBuffer = attributes.PostProcessFrameBuffer && attributes.PostProcessGamma;
			num = attributes.PreProcessGamma;
		}
		else
		{
			using LinearWorkflow linearWorkflow = new LinearWorkflow(document.RenderSettings.LinearWorkflow);
			preProcessTextures = linearWorkflow.PreProcessTextures;
			postProcessFrameBuffer = linearWorkflow.PostProcessFrameBuffer && linearWorkflow.PostProcessGammaOn;
			num = linearWorkflow.PreProcessGamma;
		}
		Color fadeColor = Color.Empty;
		float fadeAmount = 0f;
		bool flag = attributes.HasColorFadeEffect();
		if (flag)
		{
			attributes.GetColorFadeEffect(out fadeColor, out fadeAmount);
		}
		bool flag2 = attributes.HasDitherTransparencyEffect();
		float value = (flag2 ? attributes.GetDitherTransparencyEffect() : 0f);
		if (!float.IsFinite(num) || num <= 0f)
		{
			num = 1f;
		}
		return new ViewportDisplayProfile(localName, Enabled: true, preProcessTextures, postProcessFrameBuffer, num, flag, fadeColor, Math.Clamp(fadeAmount, 0f, 1f), flag2, Math.Clamp(value, 0f, 1f));
	}

	public RenderFrame Apply(RenderFrame source)
	{
		if (!Enabled)
		{
			return source;
		}
		float[] array = (float[])source.Pixels.Clone();
		float gamma = 1f / Gamma;
		float num = (float)(int)FadeColor.R / 255f;
		float num2 = (float)(int)FadeColor.G / 255f;
		float num3 = (float)(int)FadeColor.B / 255f;
		for (int i = 0; i < source.Width * source.Height; i++)
		{
			int num4 = i * 8;
			float num5 = Math.Clamp(array[num4], 0f, 1f);
			float num6 = Math.Clamp(array[num4 + 1], 0f, 1f);
			float num7 = Math.Clamp(array[num4 + 2], 0f, 1f);
			if (Fade)
			{
				num5 += (num - num5) * FadeAmount;
				num6 += (num2 - num6) * FadeAmount;
				num7 += (num3 - num7) * FadeAmount;
			}
			if (PostProcessFrameBuffer)
			{
				num5 = GammaValue(num5, gamma);
				num6 = GammaValue(num6, gamma);
				num7 = GammaValue(num7, gamma);
			}
			array[num4] = num5;
			array[num4 + 1] = num6;
			array[num4 + 2] = num7;
			if (Dither)
			{
				array[num4 + 3] *= 1f - Transparency;
			}
		}
		return source with{Pixels=array};
	}

	private static float GammaValue(float value, float gamma)
	{
		if (!(value <= 0f))
		{
			return MathF.Pow(value, gamma);
		}
		return value;
	}

	[CompilerGenerated]
	private ViewportDisplayProfile(ViewportDisplayProfile original)
	{
		Mode = original.Mode;
		Enabled = original.Enabled;
		PreProcessTexture = original.PreProcessTexture;
		PostProcessFrameBuffer = original.PostProcessFrameBuffer;
		Gamma = original.Gamma;
		Fade = original.Fade;
		FadeColor = original.FadeColor;
		FadeAmount = original.FadeAmount;
		Dither = original.Dither;
		Transparency = original.Transparency;
	}
}
