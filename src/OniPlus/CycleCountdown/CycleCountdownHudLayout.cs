using System;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Engine-independent size pair shared by the compact HUD renderer and the
	/// layout invariant tests.
	/// </summary>
	internal readonly struct CycleHudSize
	{
		internal readonly float Width;
		internal readonly float Height;

		internal CycleHudSize(float width, float height)
		{
			Width = width;
			Height = height;
		}
	}

	/// <summary>
	/// Pure geometry for the compact cycle countdown capsule and hover dropdown.
	/// CycleCountdownHud.Views.cs and CycleCountdownHud.cs consume these constants
	/// and size helpers directly so the invariant tests guard the rendered layout.
	/// </summary>
	internal static class CycleCountdownHudLayout
	{
		// Compact Chinese SDF glyphs at 10-11 px need at least 1.6x their font size
		// in rect height to keep one visible line. Real-machine feedback: a 16 px
		// box at 11 px, a 15 px box at 11 px and an 11 px box at 10 px rendered
		// blank, while 20 px boxes at 10-11 px rendered normally.
		internal const float MinimumLineHeightRatio = 1.6f;

		// Capsule.
		internal const float CapsuleHeight = 26f;
		internal const float CapsuleRowSpacing = 3f;
		internal const int CapsuleMaxVisibleRows = 5;
		internal const int CapsuleTemplateNameFontSize = 11;
		// Left-to-right: clock column, countdown badge, task title. The extra
		// 52 px reserves 48 px for the clock plus its 4 px gap without
		// compressing the existing 74 px badge text or ~182 px title column.
		internal const float CapsuleMaxWidth = 322f;
		internal const float CapsuleMinWidth = 200f;
		internal const float CapsuleEdgeClearance = 48f;
		internal const float CapsuleInnerPadding = 3f;
		internal const float CapsuleClockWidth = 48f;
		internal const float CapsuleClockVerticalInset = 1f;
		internal const float CapsuleClockGap = 4f;
		internal const float CapsuleClockTextInsetX = 2f;
		internal const float CapsuleBadgeWidth = 78f;
		internal const float CapsuleBadgeVerticalInset = 1f;
		internal const float CapsuleBadgeGap = 4f;
		// Dedicated HUD Canvas keeps the top capsule above transient overlay siblings
		// while modal screens suppress its Canvas/raycaster explicitly.
		internal const int HudCanvasSortingOrder = 100;
		internal const float CapsuleBadgeTextInsetX = 2f;
		internal const float CapsuleTitleVerticalInset = 1f;
		internal const int CapsuleClockFontSize = 11;
		internal const int CapsuleCountdownFontSize = 11;
		internal const int CapsuleTitleFontSize = 11;

		// Hover dropdown.
		internal const float DropdownMaxWidth = 310f;
		internal const float DropdownMinWidth = 240f;
		internal const float DropdownMaxHeight = 300f;
		internal const float DropdownMinHeight = 96f;
		internal const float DropdownEdgeMarginBudget = 16f;
		internal const float DropdownScreenReserve = 160f;
		internal const float DropdownPadding = 5f;
		internal const float DropdownSpacing = 2f;
		internal const float DropdownHeaderHeight = 24f;
		internal const float DropdownFooterHeight = 20f;
		internal const int DropdownHeaderFontSize = 11;
		internal const int DropdownFooterFontSize = 10;
		internal const float DropdownContentPadding = 2f;
		internal const float DropdownRowHeight = 46f;
		internal const float DropdownRowSpacing = 2f;
		internal const float DropdownRowPaddingLeft = 4f;
		internal const float DropdownRowPaddingRight = 5f;
		internal const float DropdownRowPaddingTop = 2f;
		internal const float DropdownRowPaddingBottom = 2f;
		internal const float DropdownColumnSpacing = 5f;
		internal const float DropdownColorBarWidth = 4f;
		internal const float DropdownColorBarHeight = 32f;
		internal const float DropdownBadgeWidth = 72f;
		internal const float DropdownBadgeHeight = 26f;
		internal const float DropdownBadgeTextInsetX = 2f;
		internal const int DropdownBadgeFontSize = 10;
		internal const float DropdownTitleColumnMinWidth = 120f;
		internal const float DropdownTitleHeight = 20f;
		internal const int DropdownTitleFontSize = 11;
		internal const float DropdownMetaHeight = 20f;
		internal const int DropdownMetaFontSize = 10;
		internal const float DropdownTextBlockSpacing = 1f;
		internal const int DropdownEmptyHintFontSize = 11;
		internal const float DropdownEmptyHintHeight = 46f;

		internal static float RequiredLineHeight(float fontSize)
		{
			return fontSize * MinimumLineHeightRatio;
		}

		internal static bool HasRoomForSingleLine(float fontSize, float rectHeight)
		{
			if (fontSize <= 0f || rectHeight <= 0f)
				return false;
			if (float.IsNaN(fontSize) || float.IsNaN(rectHeight) || float.IsInfinity(fontSize) || float.IsInfinity(rectHeight))
				return false;
			return rectHeight >= RequiredLineHeight(fontSize);
		}

		internal static CycleHudSize CapsuleSize(float canvasWidth)
		{
			float width = canvasWidth - CapsuleEdgeClearance;
			if (float.IsNaN(width) || width < CapsuleMinWidth)
				width = CapsuleMinWidth;
			if (width > CapsuleMaxWidth)
				width = CapsuleMaxWidth;
			return new CycleHudSize(width, CapsuleHeight);
		}

		internal static CycleHudSize CapsuleBadgeSize()
		{
			return new CycleHudSize(CapsuleBadgeWidth, CapsuleHeight - CapsuleBadgeVerticalInset * 2f);
		}

		internal static int ClampVisibleRowCount(int rowCount)
		{
			if (rowCount < 1)
				return 1;
			if (rowCount > CapsuleMaxVisibleRows)
				return CapsuleMaxVisibleRows;
			return rowCount;
		}

		internal static float CapsuleStackHeight(int rowCount)
		{
			int rows = ClampVisibleRowCount(rowCount);
			return rows * CapsuleHeight + (rows - 1) * CapsuleRowSpacing;
		}

		internal static float CapsuleRowTopOffset(int rowIndex)
		{
			if (rowIndex < 0)
				rowIndex = 0;
			if (rowIndex >= CapsuleMaxVisibleRows)
				rowIndex = CapsuleMaxVisibleRows - 1;
			return rowIndex * (CapsuleHeight + CapsuleRowSpacing);
		}

		internal static CycleHudSize CapsuleStackSize(float canvasWidth, int rowCount)
		{
			CycleHudSize single = CapsuleSize(canvasWidth);
			return new CycleHudSize(single.Width, CapsuleStackHeight(rowCount));
		}

		internal static float DropdownBelowY(float stackBottomY, float dropdownHeight, float gap)
		{
			return stackBottomY - gap - dropdownHeight;
		}

		internal static float DropdownAboveY(float stackTopY, float dropdownHeight, float gap)
		{
			return stackTopY + gap;
		}

		internal static float CapsuleClockLeftOffset()
		{
			return CapsuleInnerPadding;
		}

		internal static CycleHudSize CapsuleClockSize()
		{
			return new CycleHudSize(CapsuleClockWidth, CapsuleHeight - CapsuleClockVerticalInset * 2f);
		}

		internal static CycleHudSize CapsuleClockTextSize()
		{
			CycleHudSize clock = CapsuleClockSize();
			return new CycleHudSize(clock.Width - CapsuleClockTextInsetX * 2f, clock.Height);
		}

		internal static float CapsuleBadgeLeftOffset()
		{
			return CapsuleClockLeftOffset() + CapsuleClockWidth + CapsuleClockGap;
		}

		internal static CycleHudSize CapsuleBadgeTextSize()
		{
			CycleHudSize badge = CapsuleBadgeSize();
			return new CycleHudSize(badge.Width - CapsuleBadgeTextInsetX * 2f, badge.Height);
		}

		internal static float CapsuleTitleLeftOffset()
		{
			return CapsuleBadgeLeftOffset() + CapsuleBadgeWidth + CapsuleBadgeGap;
		}

		internal static CycleHudSize CapsuleTitleSize(float capsuleWidth)
		{
			float width = capsuleWidth - CapsuleTitleLeftOffset() - CapsuleInnerPadding;
			float height = CapsuleHeight - CapsuleTitleVerticalInset * 2f;
			return new CycleHudSize(width, height);
		}

		internal static float DropdownWidth(float canvasWidth)
		{
			float width = canvasWidth - DropdownEdgeMarginBudget;
			if (float.IsNaN(width) || width < DropdownMinWidth)
				width = DropdownMinWidth;
			if (width > DropdownMaxWidth)
				width = DropdownMaxWidth;
			return width;
		}

		internal static float DropdownChromeHeight()
		{
			return DropdownPadding * 2f + DropdownHeaderHeight + DropdownFooterHeight
				+ DropdownSpacing * 2f + DropdownContentPadding * 2f;
		}

		internal static float DropdownRowsHeight(int rowCount)
		{
			if (rowCount <= 0)
				return 0f;
			return rowCount * DropdownRowHeight + (rowCount - 1) * DropdownRowSpacing;
		}

		internal static float DropdownHeight(int rowCount, float canvasHeight)
		{
			int rows = rowCount < 1 ? 1 : rowCount;
			float desired = DropdownChromeHeight() + DropdownRowsHeight(rows);
			float screenCap = canvasHeight - DropdownScreenReserve;
			if (float.IsNaN(screenCap) || screenCap < DropdownMinHeight)
				screenCap = DropdownMinHeight;
			float max = screenCap < DropdownMaxHeight ? screenCap : DropdownMaxHeight;
			if (max < DropdownMinHeight)
				max = DropdownMinHeight;
			if (desired < DropdownMinHeight)
				desired = DropdownMinHeight;
			if (desired > max)
				desired = max;
			return desired;
		}

		internal static float DropdownViewportWidth(float dropdownWidth)
		{
			return dropdownWidth - DropdownPadding * 2f;
		}

		internal static float DropdownViewportHeight(float dropdownHeight)
		{
			// Root vertical padding + header + footer + two root spacings, excluding
			// the scroll content's own vertical padding.
			return dropdownHeight - DropdownChromeHeight() + DropdownContentPadding * 2f;
		}

		internal static float DropdownContentHeight(int rowCount)
		{
			return DropdownRowsHeight(rowCount) + DropdownContentPadding * 2f;
		}

		internal static float DropdownRowWidth(float dropdownWidth)
		{
			return DropdownViewportWidth(dropdownWidth) - DropdownContentPadding * 2f;
		}

		internal static float DropdownTextBlockWidth(float dropdownWidth)
		{
			float rowWidth = DropdownRowWidth(dropdownWidth);
			return rowWidth - DropdownRowPaddingLeft - DropdownRowPaddingRight
				- DropdownColumnSpacing * 2f - DropdownColorBarWidth - DropdownBadgeWidth;
		}

		internal static float DropdownRowInnerHeight()
		{
			return DropdownRowHeight - DropdownRowPaddingTop - DropdownRowPaddingBottom;
		}

		internal static float DropdownTextBlockHeight()
		{
			return DropdownRowInnerHeight();
		}

		internal static float DropdownTextStackHeight()
		{
			return DropdownTitleHeight + DropdownTextBlockSpacing + DropdownMetaHeight;
		}

		internal static float DropdownOccupiedWidth(float dropdownWidth)
		{
			float textWidth = DropdownTextBlockWidth(dropdownWidth);
			if (textWidth < DropdownTitleColumnMinWidth)
				textWidth = DropdownTitleColumnMinWidth;
			return DropdownRowPaddingLeft + DropdownColorBarWidth + DropdownColumnSpacing
				+ DropdownBadgeWidth + DropdownColumnSpacing + textWidth + DropdownRowPaddingRight;
		}

		internal static CycleHudSize DropdownBadgeTextSize()
		{
			return new CycleHudSize(DropdownBadgeWidth - DropdownBadgeTextInsetX * 2f, DropdownBadgeHeight);
		}
	}
}
