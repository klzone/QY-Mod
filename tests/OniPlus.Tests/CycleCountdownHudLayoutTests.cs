using System;
using System.Collections.Generic;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownHudLayoutTests
	{
		private static readonly CycleRgb SceneBlack = new CycleRgb(0f, 0f, 0f);
		private static readonly CycleRgb SceneWhite = new CycleRgb(1f, 1f, 1f);

		[Fact]
		public void Capsule_NetTextAreas_HavePositiveSizeAndRoomForOneLine()
		{
			CycleHudSize capsule = CycleCountdownHudLayout.CapsuleSize(1920f);
			Assert.Equal(322f, CycleCountdownHudLayout.CapsuleMaxWidth, 3);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxWidth, capsule.Width, 3);
			Assert.Equal(CycleCountdownHudLayout.CapsuleHeight, capsule.Height, 3);
			Assert.Equal(26f, capsule.Height, 3);
			Assert.InRange(CycleCountdownHudLayout.CapsuleClockVerticalInset, 0f, 1f);
			Assert.InRange(CycleCountdownHudLayout.CapsuleBadgeVerticalInset, 0f, 1f);

			CycleHudSize clock = CycleCountdownHudLayout.CapsuleClockTextSize();
			CycleHudSize badge = CycleCountdownHudLayout.CapsuleBadgeTextSize();
			CycleHudSize title = CycleCountdownHudLayout.CapsuleTitleSize(capsule.Width);
			Assert.Equal(44f, clock.Width, 3);
			Assert.Equal(24f, clock.Height, 3);
			Assert.Equal(74f, badge.Width, 3);
			Assert.Equal(24f, badge.Height, 3);
			Assert.Equal(182f, title.Width, 3);
			Assert.Equal(24f, title.Height, 3);
			Assert.True(clock.Width > 0f && clock.Height > 0f);
			Assert.True(badge.Width > 0f && badge.Height > 0f);
			Assert.True(title.Width > 0f && title.Height > 0f);
			Assert.True(title.Width >= 120f);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleClockFontSize, clock.Height));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleCountdownFontSize, badge.Height));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleTitleFontSize, title.Height));

			float clockLeft = CycleCountdownHudLayout.CapsuleClockLeftOffset();
			float clockRight = clockLeft + CycleCountdownHudLayout.CapsuleClockSize().Width;
			float badgeLeft = CycleCountdownHudLayout.CapsuleBadgeLeftOffset();
			float badgeRight = badgeLeft + CycleCountdownHudLayout.CapsuleBadgeSize().Width;
			float titleLeft = CycleCountdownHudLayout.CapsuleTitleLeftOffset();
			float titleRight = titleLeft + title.Width;
			Assert.True(clockLeft >= CycleCountdownHudLayout.CapsuleInnerPadding - 0.001f);
			Assert.True(clockRight <= badgeLeft + 0.001f);
			Assert.True(badgeRight <= titleLeft + 0.001f);
			Assert.True(titleRight + CycleCountdownHudLayout.CapsuleInnerPadding <= capsule.Width + 0.001f);

			CycleHudSize narrow = CycleCountdownHudLayout.CapsuleSize(200f);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMinWidth, narrow.Width, 3);
			CycleHudSize narrowTitle = CycleCountdownHudLayout.CapsuleTitleSize(narrow.Width);
			Assert.True(narrowTitle.Width > 0f);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleTitleFontSize, narrowTitle.Height));
		}

		[Fact]
		public void SingleLineInvariant_RejectsLegacyClippedHeightsAndInvalidInputs()
		{
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, 16f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, 15f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(10f, 11f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f,
				CycleCountdownHudLayout.RequiredLineHeight(11f) - 0.01f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(11f,
				CycleCountdownHudLayout.RequiredLineHeight(11f)));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(10f, 20f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(11f, 24f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, 0f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, -16f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, float.NaN));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(11f, float.PositiveInfinity));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(0f, 24f));
			Assert.False(CycleCountdownHudLayout.HasRoomForSingleLine(float.NaN, 24f));
		}

		[Fact]
		public void Dropdown_ColumnsFitWithinMaxWidth_TitleKeepsAtLeast120Px()
		{
			float[] canvasWidths = { 1920f, 1080f, 800f, 480f, 326f, 310f, 256f, 200f };
			foreach (float canvasWidth in canvasWidths)
			{
				float width = CycleCountdownHudLayout.DropdownWidth(canvasWidth);
				Assert.InRange(width, CycleCountdownHudLayout.DropdownMinWidth, CycleCountdownHudLayout.DropdownMaxWidth);
				Assert.True(CycleCountdownHudLayout.DropdownViewportWidth(width) > 0f);
				Assert.True(CycleCountdownHudLayout.DropdownRowWidth(width) > 0f);
				Assert.True(CycleCountdownHudLayout.DropdownTextBlockWidth(width)
					>= CycleCountdownHudLayout.DropdownTitleColumnMinWidth);
				Assert.True(CycleCountdownHudLayout.DropdownOccupiedWidth(width) <= width + 0.001f);
				Assert.Equal(CycleCountdownHudLayout.DropdownRowWidth(width),
					CycleCountdownHudLayout.DropdownOccupiedWidth(width), 3);
			}

			Assert.Equal(310f, CycleCountdownHudLayout.DropdownWidth(1920f), 3);
			Assert.Equal(240f, CycleCountdownHudLayout.DropdownWidth(200f), 3);
			Assert.Equal(201f, CycleCountdownHudLayout.DropdownTextBlockWidth(CycleCountdownHudLayout.DropdownMaxWidth), 3);
			Assert.Equal(131f, CycleCountdownHudLayout.DropdownTextBlockWidth(CycleCountdownHudLayout.DropdownMinWidth), 3);
			Assert.True(CycleCountdownHudLayout.DropdownOccupiedWidth(CycleCountdownHudLayout.DropdownMaxWidth)
				<= CycleCountdownHudLayout.DropdownMaxWidth + 0.001f);
			Assert.True(CycleCountdownHudLayout.DropdownTitleColumnMinWidth >= 120f);
		}

		[Fact]
		public void Dropdown_RowAndTextColumns_HaveRoomForEveryLine()
		{
			Assert.Equal(42f, CycleCountdownHudLayout.DropdownRowInnerHeight(), 3);
			Assert.Equal(41f, CycleCountdownHudLayout.DropdownTextStackHeight(), 3);
			Assert.True(CycleCountdownHudLayout.DropdownRowInnerHeight()
				>= CycleCountdownHudLayout.DropdownTextStackHeight());
			Assert.True(CycleCountdownHudLayout.DropdownTextBlockHeight()
				>= CycleCountdownHudLayout.DropdownTextStackHeight());
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.DropdownTitleFontSize, CycleCountdownHudLayout.DropdownTitleHeight));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.DropdownMetaFontSize, CycleCountdownHudLayout.DropdownMetaHeight));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.DropdownEmptyHintFontSize, CycleCountdownHudLayout.DropdownEmptyHintHeight));

			CycleHudSize badgeText = CycleCountdownHudLayout.DropdownBadgeTextSize();
			Assert.Equal(68f, badgeText.Width, 3);
			Assert.Equal(26f, badgeText.Height, 3);
			Assert.True(badgeText.Width > 0f && badgeText.Height > 0f);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.DropdownBadgeFontSize, badgeText.Height));
		}

		[Fact]
		public void Dropdown_AllDefaultTaskRowsFitWithoutScrolling()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 6);
			var displays = new List<CycleTaskDisplay>();
			foreach (CycleTaskDisplay display in board.Tasks)
			{
				if (display != null && display.Task != null)
					displays.Add(display);
			}
			Assert.Equal(5, displays.Count);

			float height = CycleCountdownHudLayout.DropdownHeight(displays.Count, 1080f);
			Assert.True(height <= CycleCountdownHudLayout.DropdownMaxHeight);
			Assert.True(height + 0.001f >= CycleCountdownHudLayout.DropdownChromeHeight()
				+ CycleCountdownHudLayout.DropdownRowsHeight(displays.Count));
			Assert.True(CycleCountdownHudLayout.DropdownViewportHeight(height) + 0.001f
				>= CycleCountdownHudLayout.DropdownContentHeight(displays.Count));
			Assert.True(CycleCountdownHudLayout.DropdownHeight(4, 1080f) + 0.001f
				>= CycleCountdownHudLayout.DropdownChromeHeight() + CycleCountdownHudLayout.DropdownRowsHeight(4));
			Assert.True(CycleCountdownHudLayout.DropdownHeight(1, 1080f) + 0.001f
				>= CycleCountdownHudLayout.DropdownChromeHeight() + CycleCountdownHudLayout.DropdownRowsHeight(1));

			float overflowHeight = CycleCountdownHudLayout.DropdownHeight(6, 1080f);
			Assert.Equal(CycleCountdownHudLayout.DropdownMaxHeight, overflowHeight, 3);
			Assert.True(CycleCountdownHudLayout.DropdownViewportHeight(overflowHeight)
				< CycleCountdownHudLayout.DropdownContentHeight(6));
		}

		[Fact]
		public void ContrastHelpers_ApplyWcagBoundariesAndRejectMismatchedInk()
		{
			CycleRgb black = SceneBlack;
			CycleRgb white = SceneWhite;
			Assert.Equal(21f, CycleCountdownHudPalette.ContrastRatio(white, black), 2);
			Assert.Equal(CycleCountdownHudPalette.ContrastRatio(white, black),
				CycleCountdownHudPalette.ContrastRatio(black, white), 3);
			Assert.True(CycleCountdownHudPalette.HasReadableContrast(white, black));
			Assert.True(CycleCountdownHudPalette.HasReadableContrast(black, white));
			Assert.False(CycleCountdownHudPalette.HasReadableContrast(white, white));
			Assert.False(CycleCountdownHudPalette.HasReadableContrast(
				new CycleRgb(0.20f, 0.20f, 0.20f), new CycleRgb(0.25f, 0.25f, 0.25f)));
			Assert.True(CycleCountdownHudPalette.ContrastRatio(
				new CycleRgb(0.20f, 0.20f, 0.20f), new CycleRgb(0.25f, 0.25f, 0.25f))
				< CycleCountdownHudPalette.MinimumTextContrast);

			CycleRgb darkRow = CycleCountdownHudPalette.EffectiveRow(false,
				CycleCountdownHudPalette.EffectivePanel(black));
			Assert.False(CycleCountdownHudPalette.HasReadableContrast(CycleTaskCalculator.OverdueRed, darkRow));
			Assert.False(CycleCountdownHudPalette.HasReadableContrast(CycleCountdownHudPalette.DarkInk, darkRow));

			CycleTaskDisplay amberPending = new CycleTaskDisplay
			{
				Task = new CycleTaskItem { Status = CycleTaskStatus.Pending },
				IsPending = true,
				Color = CycleTaskCalculator.WarningAmber
			};
			CycleRgb amberBadge = CycleCountdownHudPalette.EffectiveRowBadge(amberPending, 0.0, darkRow);
			Assert.False(CycleCountdownHudPalette.HasReadableContrast(
				CycleCountdownHudPalette.RowTitle, amberBadge));
		}

		[Fact]
		public void CapsuleTitleAndBadgeText_MeetContrast_AcrossColorsPulsesAndScenes()
		{
			CycleRgb[] scenes = { SceneBlack, SceneWhite };
			List<CycleRgb> colors = CapsuleColors();
			foreach (CycleRgb scene in scenes)
			{
				foreach (CycleRgb color in colors)
				{
					CycleRgb effectiveCapsule = CycleCountdownHudPalette.EffectiveCapsule(color, scene);
					float titleContrast = CycleCountdownHudPalette.ContrastRatio(
						CycleCountdownHudPalette.CapsuleTitleForeground(), effectiveCapsule);
					Assert.True(titleContrast >= CycleCountdownHudPalette.MinimumTextContrast,
						$"Capsule title contrast {titleContrast:0.00} below minimum for {color.ToHex()}.");
					for (int step = 0; step <= 4; step++)
					{
						float pulse = step / 4f;
						foreach (bool overdue in new[] { false, true })
						{
							CycleRgb badgeBackground = CycleCountdownHudPalette.EffectiveCapsuleBadge(
								color, overdue, pulse, effectiveCapsule);
							CycleRgb badgeForeground = CycleCountdownHudPalette.CapsuleBadgeForeground(
								color, overdue, pulse);
							float badgeContrast = CycleCountdownHudPalette.ContrastRatio(
								badgeForeground, badgeBackground);
							Assert.True(badgeContrast >= CycleCountdownHudPalette.MinimumTextContrast,
								$"Capsule badge contrast {badgeContrast:0.00} below minimum for {color.ToHex()} pulse {pulse:0.00}.");
						}
					}
				}
			}
		}

		[Fact]
		public void CapsuleClockText_MeetsContrast_AcrossColorsAndScenes()
		{
			CycleRgb[] scenes = { SceneBlack, SceneWhite };
			List<CycleRgb> colors = CapsuleColors();
			foreach (CycleRgb scene in scenes)
			{
				foreach (CycleRgb color in colors)
				{
					CycleRgb effectiveCapsule = CycleCountdownHudPalette.EffectiveCapsule(color, scene);
					CycleRgb clockBackground = CycleCountdownHudPalette.EffectiveCapsuleClock(color, effectiveCapsule);
					float clockContrast = CycleCountdownHudPalette.ContrastRatio(
						CycleCountdownHudPalette.CapsuleClockForeground(), clockBackground);
					Assert.True(clockContrast >= CycleCountdownHudPalette.MinimumTextContrast,
						$"Capsule clock contrast {clockContrast:0.00} below minimum for {color.ToHex()}.");
				}
			}
		}

		[Fact]
		public void DropdownHeaderFooterTitleMetaAndBadge_MeetContrast_AcrossStatesAndScenes()
		{
			CycleRgb[] scenes = { SceneBlack, SceneWhite };
			List<CycleRgb> colors = CapsuleColors();
			double period = CycleTaskCalculator.OverduePulsePeriodSeconds;
			double[] times = { 0.0, period * 0.25, period * 0.5, period * 0.75 };
			foreach (CycleRgb scene in scenes)
			{
				CycleRgb panel = CycleCountdownHudPalette.EffectivePanel(scene);
				Assert.True(CycleCountdownHudPalette.HasReadableContrast(
					CycleCountdownHudPalette.DropdownHeaderForeground(), panel));
				Assert.True(CycleCountdownHudPalette.HasReadableContrast(
					CycleCountdownHudPalette.DropdownFooterForeground(), panel));
				foreach (bool nearest in new[] { false, true })
				{
					CycleRgb row = CycleCountdownHudPalette.EffectiveRow(nearest, panel);
					Assert.True(CycleCountdownHudPalette.HasReadableContrast(
						CycleCountdownHudPalette.RowTitleForeground(), row));
					foreach (double time in times)
					{
						List<CycleTaskDisplay> displays = StatusDisplays(colors);
						foreach (CycleTaskDisplay display in displays)
						{
							CycleRgb meta = CycleCountdownHudPalette.RowMetaForeground(display, time);
							float metaContrast = CycleCountdownHudPalette.ContrastRatio(meta, row);
							Assert.True(metaContrast >= CycleCountdownHudPalette.MinimumTextContrast,
								$"Dropdown meta contrast {metaContrast:0.00} below minimum at time {time:0.00}.");
							CycleRgb badgeBackground = CycleCountdownHudPalette.EffectiveRowBadge(display, time, row);
							float badgeContrast = CycleCountdownHudPalette.ContrastRatio(
								CycleCountdownHudPalette.RowBadgeForeground(), badgeBackground);
							Assert.True(badgeContrast >= CycleCountdownHudPalette.MinimumTextContrast,
								$"Dropdown badge contrast {badgeContrast:0.00} below minimum at time {time:0.00}.");
						}
					}
				}
			}
		}

		[Fact]
		public void CapsuleStack_UsesFixedRowGeometry_WithTemplateColumnSharingClockGeometry()
		{
			Assert.Equal(3f, CycleCountdownHudLayout.CapsuleRowSpacing, 3);
			Assert.Equal(5, CycleCountdownHudLayout.CapsuleMaxVisibleRows);
			Assert.Equal(26f, CycleCountdownHudLayout.CapsuleStackHeight(1), 3);
			Assert.Equal(55f, CycleCountdownHudLayout.CapsuleStackHeight(2), 3);
			Assert.Equal(84f, CycleCountdownHudLayout.CapsuleStackHeight(3), 3);
			Assert.Equal(142f, CycleCountdownHudLayout.CapsuleStackHeight(5), 3);
			Assert.Equal(26f, CycleCountdownHudLayout.CapsuleStackHeight(0), 3);
			Assert.Equal(142f, CycleCountdownHudLayout.CapsuleStackHeight(9), 3);
			Assert.Equal(0f, CycleCountdownHudLayout.CapsuleRowTopOffset(0), 3);
			Assert.Equal(29f, CycleCountdownHudLayout.CapsuleRowTopOffset(1), 3);
			Assert.Equal(58f, CycleCountdownHudLayout.CapsuleRowTopOffset(2), 3);
			Assert.Equal(116f, CycleCountdownHudLayout.CapsuleRowTopOffset(4), 3);

			for (int rowCount = 0; rowCount <= 8; rowCount++)
			{
				CycleHudSize stack = CycleCountdownHudLayout.CapsuleStackSize(1920f, rowCount);
				Assert.Equal(322f, stack.Width, 3);
				Assert.Equal(CycleCountdownHudLayout.CapsuleStackHeight(rowCount), stack.Height, 3);
				Assert.True(stack.Height >= 26f);
				Assert.True(stack.Height <= 142f);
				int visible = CycleCountdownHudLayout.ClampVisibleRowCount(rowCount);
				Assert.InRange(visible, 1, 5);
				float stackedHeight = visible * 26f + (visible - 1) * 3f;
				Assert.Equal(stackedHeight, stack.Height, 3);
			}

			float clockLeft = CycleCountdownHudLayout.CapsuleClockLeftOffset();
			float clockRight = clockLeft + CycleCountdownHudLayout.CapsuleClockSize().Width;
			float badgeLeft = CycleCountdownHudLayout.CapsuleBadgeLeftOffset();
			float badgeRight = badgeLeft + CycleCountdownHudLayout.CapsuleBadgeSize().Width;
			float titleLeft = CycleCountdownHudLayout.CapsuleTitleLeftOffset();
			CycleHudSize title = CycleCountdownHudLayout.CapsuleTitleSize(322f);
			Assert.Equal(3f, clockLeft, 3);
			Assert.Equal(48f, CycleCountdownHudLayout.CapsuleClockSize().Width, 3);
			Assert.Equal(51f, clockRight, 3);
			Assert.Equal(55f, badgeLeft, 3);
			Assert.Equal(clockRight + 4f, badgeLeft, 3);
			Assert.Equal(78f, CycleCountdownHudLayout.CapsuleBadgeSize().Width, 3);
			Assert.Equal(133f, badgeRight, 3);
			Assert.Equal(137f, titleLeft, 3);
			Assert.Equal(badgeRight + 4f, titleLeft, 3);
			Assert.Equal(182f, title.Width, 3);
			Assert.Equal(319f, titleLeft + title.Width, 3);
			Assert.True(titleLeft + title.Width + CycleCountdownHudLayout.CapsuleInnerPadding <= 322f + 0.001f);
			Assert.True(clockRight < badgeLeft && badgeRight < titleLeft);

			Assert.Equal(24f, CycleCountdownHudLayout.CapsuleClockTextSize().Height, 3);
			Assert.Equal(24f, CycleCountdownHudLayout.CapsuleBadgeTextSize().Height, 3);
			Assert.Equal(24f, title.Height, 3);
			Assert.InRange(CycleCountdownHudLayout.CapsuleTemplateNameFontSize, 10, 11);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleTemplateNameFontSize, 24f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleClockFontSize, 24f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleCountdownFontSize, 24f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleTitleFontSize, 24f));
		}

		[Fact]
		public void CapsuleStack_RowsAnchorTopDownWithoutOverlap_AndFitDynamicContainerHeight()
		{
			Assert.Equal(29f, CycleCountdownHudLayout.CapsuleHeight + CycleCountdownHudLayout.CapsuleRowSpacing, 3);
			Assert.Equal(87f, CycleCountdownHudLayout.CapsuleRowTopOffset(3), 3);
			Assert.Equal(113f, CycleCountdownHudLayout.CapsuleStackHeight(4), 3);

			for (int rowCount = 1; rowCount <= CycleCountdownHudLayout.CapsuleMaxVisibleRows; rowCount++)
			{
				float stackHeight = rowCount * 26f + (rowCount - 1) * 3f;
				Assert.Equal(stackHeight, CycleCountdownHudLayout.CapsuleStackHeight(rowCount), 3);
				Assert.Equal(stackHeight, CycleCountdownHudLayout.CapsuleStackSize(1920f, rowCount).Height, 3);
				for (int rowIndex = 0; rowIndex < rowCount; rowIndex++)
				{
					float top = CycleCountdownHudLayout.CapsuleRowTopOffset(rowIndex);
					float bottom = top + CycleCountdownHudLayout.CapsuleHeight;
					Assert.Equal(rowIndex * 29f, top, 3);
					Assert.True(bottom <= stackHeight + 0.001f);
					if (rowIndex > 0)
					{
						float previousTop = CycleCountdownHudLayout.CapsuleRowTopOffset(rowIndex - 1);
						float previousBottom = previousTop + CycleCountdownHudLayout.CapsuleHeight;
						Assert.Equal(CycleCountdownHudLayout.CapsuleRowSpacing, top - previousBottom, 3);
						Assert.True(previousBottom < top);
					}
				}
				Assert.Equal(stackHeight,
					CycleCountdownHudLayout.CapsuleRowTopOffset(rowCount - 1) + CycleCountdownHudLayout.CapsuleHeight, 3);
				float stackBottom = 200f - stackHeight;
				float dropdownHeight = CycleCountdownHudLayout.DropdownHeight(9, 1080f);
				Assert.Equal(stackBottom - 5f - dropdownHeight,
					CycleCountdownHudLayout.DropdownBelowY(stackBottom, dropdownHeight, 5f), 3);
			}
		}

		[Fact]
		public void TemplateNameColumn_ReusesClockContrast_AndDropdownAnchorsBelowStack()
		{
			CycleRgb[] scenes = { SceneBlack, SceneWhite };
			foreach (CycleRgb scene in scenes)
			{
				foreach (CycleRgb color in CapsuleColors())
				{
					CycleRgb effectiveCapsule = CycleCountdownHudPalette.EffectiveCapsule(color, scene);
					CycleRgb templateNameBackground = CycleCountdownHudPalette.EffectiveCapsuleClock(color, effectiveCapsule);
					float contrast = CycleCountdownHudPalette.ContrastRatio(
						CycleCountdownHudPalette.CapsuleClockForeground(), templateNameBackground);
					Assert.True(contrast >= 4.5f,
						$"Template short-name contrast {contrast:0.00} below 4.5 for {color.ToHex()}.");
				}
			}

			float stackHeight = CycleCountdownHudLayout.CapsuleStackHeight(5);
			float stackBottom = 100f - stackHeight;
			float dropdownHeight = CycleCountdownHudLayout.DropdownHeight(9, 1080f);
			float below = CycleCountdownHudLayout.DropdownBelowY(stackBottom, dropdownHeight, 4f);
			Assert.Equal(stackBottom - 4f - dropdownHeight, below, 3);
			Assert.True(below < stackBottom);
			float above = CycleCountdownHudLayout.DropdownAboveY(100f, dropdownHeight, 4f);
			Assert.Equal(104f, above, 3);
			Assert.Equal(310f, CycleCountdownHudLayout.DropdownWidth(1920f), 3);
		}

		private static List<CycleRgb> CapsuleColors()
		{
			var colors = new List<CycleRgb>
			{
				CycleTaskCalculator.NeutralColor,
				CycleTaskCalculator.OverdueRed,
				CycleTaskCalculator.OverdueFlashBright,
				CycleTaskCalculator.UrgentDeepOrange,
				CycleTaskCalculator.WarningAmber,
				CycleTaskCalculator.SafeTeal
			};
			for (int i = 0; i <= 20; i++)
				colors.Add(CycleTaskCalculator.ColorForRatio(i / 20f, false, true));
			double period = CycleTaskCalculator.OverduePulsePeriodSeconds;
			for (int i = 0; i <= 4; i++)
				colors.Add(CycleTaskCalculator.OverduePulseColor(period * i / 4.0));
			return colors;
		}

		private static List<CycleTaskDisplay> StatusDisplays(List<CycleRgb> colors)
		{
			var displays = new List<CycleTaskDisplay>();
			foreach (CycleRgb color in colors)
			{
				displays.Add(new CycleTaskDisplay
				{
					Task = new CycleTaskItem { Status = CycleTaskStatus.Pending },
					IsPending = true,
					IsOverdue = false,
					Color = color
				});
			}
			displays.Add(new CycleTaskDisplay
			{
				Task = new CycleTaskItem { Status = CycleTaskStatus.Pending },
				IsPending = true,
				IsOverdue = true,
				Color = CycleTaskCalculator.OverdueRed
			});
			displays.Add(new CycleTaskDisplay
			{
				Task = new CycleTaskItem { Status = CycleTaskStatus.Completed },
				IsPending = false,
				Color = CycleTaskCalculator.NeutralColor
			});
			displays.Add(new CycleTaskDisplay
			{
				Task = new CycleTaskItem { Status = CycleTaskStatus.Skipped },
				IsPending = false,
				Color = CycleTaskCalculator.NeutralColor
			});
			return displays;
		}
	}
}
