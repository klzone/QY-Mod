using System;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Pure palette and WCAG contrast helpers for the compact countdown HUD.
	/// CycleCountdownHud.cs and CycleCountdownHud.Views.cs pull every displayed
	/// color and alpha from here so the contrast tests cover the real renderer.
	/// </summary>
	internal static class CycleCountdownHudPalette
	{
		internal const float MinimumTextContrast = 4.5f;

		// Alpha values shared with the renderer.
		// Opaque so dark title ink keeps >= 4.5:1 over every capsule color and scene.
		internal const float CapsuleBackgroundAlpha = 1f;
		internal const float CapsuleBadgeBackgroundAlpha = 0.96f;
		internal const float CapsuleClockBackgroundAlpha = 0.94f;
		internal const float ClockBlockBackgroundAlpha = 0.96f;
		// Clock column mixes the capsule color toward white so dark ink keeps
		// >= 4.5:1 contrast on every background, including overdue pulses.
		internal const float CapsuleClockWhiteMix = 0.28f;
		internal const float CapsuleOutlineAlpha = 0.90f;
		internal const float RowNearestBackgroundAlpha = 0.98f;
		internal const float RowNormalBackgroundAlpha = 0.88f;
		internal const float RowColorBarActiveAlpha = 1f;
		internal const float RowColorBarInactiveAlpha = 0.70f;
		internal const float RowBadgeBackgroundAlpha = 1f;
		internal const float PanelBackgroundAlpha = 0.96f;

		internal static readonly CycleRgb White = new CycleRgb(1f, 1f, 1f);
		internal static readonly CycleRgb DarkInk = new CycleRgb(0.01f, 0.02f, 0.04f);
		internal static readonly CycleRgb BadgeDarkBase = new CycleRgb(0.04f, 0.06f, 0.09f);
		internal static readonly CycleRgb ClockBlockFill = new CycleRgb(0.03f, 0.05f, 0.09f);
		internal static readonly CycleRgb ClockBlockInk = new CycleRgb(0.98f, 0.99f, 1f);
		internal static readonly CycleRgb PanelBackground = new CycleRgb(0.08f, 0.10f, 0.14f);
		internal static readonly CycleRgb RowNearestBackground = new CycleRgb(0.18f, 0.23f, 0.32f);
		internal static readonly CycleRgb RowNormalBackground = new CycleRgb(0.10f, 0.13f, 0.19f);
		internal static readonly CycleRgb RowTitle = new CycleRgb(0.96f, 0.97f, 0.99f);
		internal static readonly CycleRgb PendingStatus = new CycleRgb(0.97f, 0.88f, 0.58f);
		internal static readonly CycleRgb CompletedStatus = new CycleRgb(0.50f, 0.86f, 0.62f);
		internal static readonly CycleRgb SkippedStatus = new CycleRgb(0.62f, 0.66f, 0.72f);
		internal static readonly CycleRgb InactiveBadge = new CycleRgb(0.58f, 0.64f, 0.72f);
		internal static readonly CycleRgb SubText = new CycleRgb(0.72f, 0.84f, 0.90f);

		// Overdue status text is lifted toward white so red-orange stays readable
		// on the dark row backgrounds (raw OverdueRed only reaches ~2.7:1 there).
		internal const float OverdueStatusLighten = 0.45f;

		internal static CycleRgb CapsuleBackground(CycleTaskBoard board, double unscaledTime)
		{
			if (board == null || !board.HasPending)
				return CycleTaskCalculator.NeutralColor;
			if (board.HasOverduePending)
				return CycleTaskCalculator.OverduePulseColor(unscaledTime);
			return board.NearestPending != null ? board.NearestPending.Color : CycleTaskCalculator.NeutralColor;
		}

		internal static float CapsulePulse(CycleTaskBoard board, double unscaledTime)
		{
			if (board == null || !board.HasOverduePending)
				return 0f;
			return (float)CycleTaskCalculator.OverduePulse01(unscaledTime);
		}

		internal static CycleRgb CapsuleRowBackground(CycleHudRow row, double unscaledTime)
		{
			if (row == null || !row.HasPending || row.Display == null)
				return CycleTaskCalculator.NeutralColor;
			if (row.IsOverdue || row.Display.IsOverdue)
				return CycleTaskCalculator.OverduePulseColor(unscaledTime);
			return row.Display.Color;
		}

		internal static float CapsuleRowPulse(CycleHudRow row, double unscaledTime)
		{
			if (row == null || !row.HasPending || row.Display == null || !(row.IsOverdue || row.Display.IsOverdue))
				return 0f;
			return (float)CycleTaskCalculator.OverduePulse01(unscaledTime);
		}

		internal static CycleRgb CapsuleTitleForeground()
		{
			return DarkInk;
		}

		internal static CycleRgb CapsuleOutline(CycleRgb capsuleBackground, bool overdue, float pulse)
		{
			float t = overdue ? 0.40f + 0.30f * CycleTaskCalculator.Clamp01(pulse) : 0.35f;
			return CycleRgb.Lerp(capsuleBackground, White, t);
		}

		internal static CycleRgb CapsuleBadgeBackground(CycleRgb capsuleBackground, bool overdue, float pulse)
		{
			float t = overdue ? 0.20f + 0.22f * CycleTaskCalculator.Clamp01(pulse) : 0.10f;
			return CycleRgb.Lerp(BadgeDarkBase, capsuleBackground, t);
		}

		internal static CycleRgb CapsuleBadgeForeground(CycleRgb capsuleBackground, bool overdue, float pulse)
		{
			float t = overdue ? 0.40f + 0.40f * CycleTaskCalculator.Clamp01(pulse) : 0.62f;
			return CycleRgb.Lerp(capsuleBackground, White, t);
		}

		internal static CycleRgb CapsuleClockBackground(CycleRgb capsuleBackground)
		{
			return CycleRgb.Lerp(capsuleBackground, White, CapsuleClockWhiteMix);
		}

		internal static CycleRgb CapsuleClockForeground()
		{
			return DarkInk;
		}

		internal static CycleRgb ClockBlockBackground()
		{
			return ClockBlockFill;
		}

		internal static CycleRgb ClockBlockForeground()
		{
			return ClockBlockInk;
		}

		internal static CycleRgb DropdownHeaderForeground()
		{
			return RowTitle;
		}

		internal static CycleRgb DropdownFooterForeground()
		{
			return SubText;
		}

		internal static CycleRgb RowBackground(bool nearest)
		{
			return nearest ? RowNearestBackground : RowNormalBackground;
		}

		internal static float RowBackgroundAlpha(bool nearest)
		{
			return nearest ? RowNearestBackgroundAlpha : RowNormalBackgroundAlpha;
		}

		internal static CycleRgb RowTitleForeground()
		{
			return RowTitle;
		}

		internal static CycleRgb RowBadgeForeground()
		{
			return DarkInk;
		}

		internal static CycleRgb RowColorBar(CycleTaskDisplay display, double unscaledTime)
		{
			if (display == null || !display.IsPending)
				return CycleTaskCalculator.NeutralColor;
			if (display.IsOverdue)
				return CycleTaskCalculator.OverduePulseColor(unscaledTime);
			return display.Color;
		}

		internal static float RowColorBarAlpha(CycleTaskDisplay display)
		{
			return display != null && display.IsPending ? RowColorBarActiveAlpha : RowColorBarInactiveAlpha;
		}

		internal static CycleRgb RowBadgeBackground(CycleTaskDisplay display, double unscaledTime)
		{
			if (display == null || !display.IsPending)
				return InactiveBadge;
			if (display.IsOverdue)
				return CycleTaskCalculator.OverduePulseColor(unscaledTime);
			return display.Color;
		}

		internal static CycleRgb RowMetaForeground(CycleTaskDisplay display, double unscaledTime)
		{
			if (display == null)
				return PendingStatus;
			if (!display.IsPending)
				return display.Task != null && display.Task.Status == CycleTaskStatus.Completed ? CompletedStatus : SkippedStatus;
			if (display.IsOverdue)
				return CycleRgb.Lerp(CycleTaskCalculator.OverduePulseColor(unscaledTime), White, OverdueStatusLighten);
			return PendingStatus;
		}

		internal static CycleRgb Blend(CycleRgb foreground, float alpha, CycleRgb background)
		{
			return CycleRgb.Lerp(background, foreground, CycleTaskCalculator.Clamp01(alpha));
		}

		/// <summary>Effective opaque panel color composited over a scene backdrop.</summary>
		internal static CycleRgb EffectivePanel(CycleRgb sceneBackground)
		{
			return Blend(PanelBackground, PanelBackgroundAlpha, sceneBackground);
		}

		internal static CycleRgb EffectiveRow(bool nearest, CycleRgb effectivePanel)
		{
			return Blend(RowBackground(nearest), RowBackgroundAlpha(nearest), effectivePanel);
		}

		internal static CycleRgb EffectiveRowBadge(CycleTaskDisplay display, double unscaledTime, CycleRgb effectiveRow)
		{
			return Blend(RowBadgeBackground(display, unscaledTime), RowBadgeBackgroundAlpha, effectiveRow);
		}

		internal static CycleRgb EffectiveCapsule(CycleRgb capsuleBackground, CycleRgb sceneBackground)
		{
			return Blend(capsuleBackground, CapsuleBackgroundAlpha, sceneBackground);
		}

		internal static CycleRgb EffectiveCapsuleBadge(CycleRgb capsuleBackground, bool overdue, float pulse, CycleRgb effectiveCapsule)
		{
			return Blend(CapsuleBadgeBackground(capsuleBackground, overdue, pulse), CapsuleBadgeBackgroundAlpha, effectiveCapsule);
		}

		internal static CycleRgb EffectiveCapsuleClock(CycleRgb capsuleBackground, CycleRgb effectiveCapsule)
		{
			return Blend(CapsuleClockBackground(capsuleBackground), CapsuleClockBackgroundAlpha, effectiveCapsule);
		}

		internal static CycleRgb EffectiveClockBlock(CycleRgb sceneBackground)
		{
			return Blend(ClockBlockBackground(), ClockBlockBackgroundAlpha, sceneBackground);
		}

		internal static float RelativeLuminance(CycleRgb color)
		{
			return 0.2126f * Linearize(color.R) + 0.7152f * Linearize(color.G) + 0.0722f * Linearize(color.B);
		}

		internal static float ContrastRatio(CycleRgb foreground, CycleRgb background)
		{
			float a = RelativeLuminance(foreground);
			float b = RelativeLuminance(background);
			float lighter = a > b ? a : b;
			float darker = a > b ? b : a;
			return (lighter + 0.05f) / (darker + 0.05f);
		}

		internal static bool HasReadableContrast(CycleRgb foreground, CycleRgb background)
		{
			return ContrastRatio(foreground, background) >= MinimumTextContrast;
		}

		private static float Linearize(float channel)
		{
			float c = CycleTaskCalculator.Clamp01(channel);
			if (c <= 0.04045f)
				return c / 12.92f;
			return (float)Math.Pow((c + 0.055f) / 1.055f, 2.4);
		}
	}
}
