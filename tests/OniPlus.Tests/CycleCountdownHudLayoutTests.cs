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
			Assert.Equal(396f, CycleCountdownHudLayout.CapsuleTotalMaxWidth, 3);
			Assert.Equal(CycleCountdownHudLayout.CapsuleTotalMaxWidth, capsule.Width, 3);
			Assert.Equal(CycleCountdownHudLayout.CapsuleHeight, capsule.Height, 3);
			Assert.Equal(26f, capsule.Height, 3);
			Assert.InRange(CycleCountdownHudLayout.CapsuleClockVerticalInset, 0f, 1f);
			Assert.InRange(CycleCountdownHudLayout.CapsuleBadgeVerticalInset, 0f, 1f);

			CycleHudSize clock = CycleCountdownHudLayout.CapsuleClockTextSize();
			CycleHudSize badge = CycleCountdownHudLayout.CapsuleBadgeTextSize();
			CycleHudSize title = CycleCountdownHudLayout.CapsuleTitleSize(
				CycleCountdownHudLayout.CapsuleTaskRowWidth(1920f));
			Assert.Equal(66f, clock.Width, 3);
			Assert.Equal(28f, clock.Height, 3);
			Assert.Equal(74f, badge.Width, 3);
			Assert.Equal(24f, badge.Height, 3);
			Assert.Equal(182f, title.Width, 3);
			Assert.Equal(24f, title.Height, 3);
			Assert.InRange(CycleCountdownHudLayout.CapsuleClockFontSize, 15, 16);
			Assert.InRange(CycleCountdownHudLayout.CapsuleClockWidth, 68f, 72f);
			Assert.True(clock.Width > 0f && clock.Height > 0f);
			Assert.True(badge.Width > 0f && badge.Height > 0f);
			Assert.True(title.Width > 0f && title.Height > 0f);
			Assert.True(title.Width >= 120f);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleClockFontSize, clock.Height));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("23:59",
				CycleCountdownHudLayout.CapsuleClockFontSize, clock.Width, clock.Height));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleCountdownFontSize, badge.Height));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(
				CycleCountdownHudLayout.CapsuleTitleFontSize, title.Height));

			float clockLeft = CycleCountdownHudLayout.CapsuleClockLeftOffset();
			float clockRight = clockLeft + CycleCountdownHudLayout.CapsuleClockSize().Width;
			float stackLeft = CycleCountdownHudLayout.CapsuleTaskStackLeftOffset;
			float templateLeft = CycleCountdownHudLayout.CapsuleTemplateNameLeftOffset();
			float templateRight = templateLeft + CycleCountdownHudLayout.CapsuleTemplateNameSize().Width;
			float badgeLeft = CycleCountdownHudLayout.CapsuleBadgeLeftOffset();
			float badgeRight = badgeLeft + CycleCountdownHudLayout.CapsuleBadgeSize().Width;
			float titleLeft = CycleCountdownHudLayout.CapsuleTitleLeftOffset();
			float titleRight = titleLeft + title.Width;
			Assert.Equal(0f, clockLeft, 3);
			Assert.True(clockRight + CycleCountdownHudLayout.CapsuleClockGap <= stackLeft + 0.001f);
			Assert.True(templateLeft >= CycleCountdownHudLayout.CapsuleInnerPadding - 0.001f);
			Assert.True(templateRight <= badgeLeft + 0.001f);
			Assert.True(badgeRight <= titleLeft + 0.001f);
			Assert.True(titleRight + CycleCountdownHudLayout.CapsuleInnerPadding <= stackLeft + CycleCountdownHudLayout.CapsuleMaxWidth + 0.001f);

			CycleHudSize narrow = CycleCountdownHudLayout.CapsuleSize(200f);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMinTotalWidth, narrow.Width, 3);
			CycleHudSize narrowTitle = CycleCountdownHudLayout.CapsuleTitleSize(
				CycleCountdownHudLayout.CapsuleTaskRowWidth(200f));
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
		public void CapsuleStack_UsesFixedRowGeometry_WithIndependentClockAndUnifiedTemplateColumn()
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
				Assert.Equal(396f, stack.Width, 3);
				Assert.Equal(CycleCountdownHudLayout.CapsuleStackHeight(rowCount), stack.Height, 3);
				Assert.True(stack.Height >= 26f);
				Assert.True(stack.Height <= 142f);
				int visible = CycleCountdownHudLayout.ClampVisibleRowCount(rowCount);
				Assert.InRange(visible, 1, 5);
				float stackedHeight = visible * 26f + (visible - 1) * 3f;
				Assert.Equal(stackedHeight, stack.Height, 3);
			}

			float clockLeft = CycleCountdownHudLayout.CapsuleClockLeftOffset();
			CycleHudSize clockSize = CycleCountdownHudLayout.CapsuleClockSize();
			float clockRight = clockLeft + clockSize.Width;
			float stackLeft = CycleCountdownHudLayout.CapsuleTaskStackLeftOffset;
			float templateLeft = CycleCountdownHudLayout.CapsuleTemplateNameLeftOffset();
			float templateRight = templateLeft + CycleCountdownHudLayout.CapsuleTemplateNameSize().Width;
			float badgeLeft = CycleCountdownHudLayout.CapsuleBadgeLeftOffset();
			float badgeRight = badgeLeft + CycleCountdownHudLayout.CapsuleBadgeSize().Width;
			float titleLeft = CycleCountdownHudLayout.CapsuleTitleLeftOffset();
			CycleHudSize title = CycleCountdownHudLayout.CapsuleTitleSize(322f);
			Assert.Equal(0f, clockLeft, 3);
			Assert.Equal(70f, clockSize.Width, 3);
			Assert.Equal(70f, clockRight, 3);
			Assert.Equal(74f, stackLeft, 3);
			Assert.Equal(clockRight + 4f, stackLeft, 3);
			Assert.True(clockRight <= stackLeft);
			Assert.Equal(30f, clockSize.Height, 3);
			Assert.Equal(30f, CycleCountdownHudLayout.CapsuleClockHeight(1), 3);
			Assert.Equal(55f, CycleCountdownHudLayout.CapsuleClockHeight(2), 3);
			Assert.Equal(142f, CycleCountdownHudLayout.CapsuleClockHeight(5), 3);
			Assert.Equal(3f, templateLeft, 3);
			Assert.Equal(48f, CycleCountdownHudLayout.CapsuleTemplateNameSize().Width, 3);
			Assert.Equal(51f, templateRight, 3);
			Assert.Equal(55f, badgeLeft, 3);
			Assert.Equal(templateRight + 4f, badgeLeft, 3);
			Assert.Equal(78f, CycleCountdownHudLayout.CapsuleBadgeSize().Width, 3);
			Assert.Equal(133f, badgeRight, 3);
			Assert.Equal(137f, titleLeft, 3);
			Assert.Equal(badgeRight + 4f, titleLeft, 3);
			Assert.Equal(182f, title.Width, 3);
			Assert.Equal(319f, titleLeft + title.Width, 3);
			Assert.True(titleLeft + title.Width + CycleCountdownHudLayout.CapsuleInnerPadding <= 322f + 0.001f);
			Assert.True(clockRight < stackLeft + badgeLeft && stackLeft + badgeRight < stackLeft + titleLeft);
			Assert.Equal(CycleCountdownHudLayout.CapsuleTotalMaxWidth, stackLeft + 322f, 3);

			Assert.Equal(28f, CycleCountdownHudLayout.CapsuleClockTextSize().Height, 3);
			Assert.Equal(140f, CycleCountdownHudLayout.CapsuleClockTextSize(5).Height, 3);
			Assert.Equal(44f, CycleCountdownHudLayout.CapsuleTemplateNameTextSize().Width, 3);
			Assert.Equal(24f, CycleCountdownHudLayout.CapsuleBadgeTextSize().Height, 3);
			Assert.Equal(24f, title.Height, 3);
			Assert.InRange(CycleCountdownHudLayout.CapsuleTemplateNameFontSize, 10, 11);
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleTemplateNameFontSize, 24f));
			Assert.True(CycleCountdownHudLayout.HasRoomForSingleLine(CycleCountdownHudLayout.CapsuleClockFontSize,
				CycleCountdownHudLayout.CapsuleClockTextSize().Height));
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

		[Fact]
		public void IndependentClockBlock_MeetsContrast_AndAllRowsShowShortNames()
		{
			CycleRgb[] scenes = { SceneBlack, SceneWhite, new CycleRgb(0.45f, 0.45f, 0.45f) };
			foreach (CycleRgb scene in scenes)
			{
				CycleRgb clockBackground = CycleCountdownHudPalette.EffectiveClockBlock(scene);
				float contrast = CycleCountdownHudPalette.ContrastRatio(
					CycleCountdownHudPalette.ClockBlockForeground(), clockBackground);
				Assert.True(contrast >= CycleCountdownHudPalette.MinimumTextContrast,
					$"Clock block contrast {contrast:0.00} below minimum for scene {scene.ToHex()}.");
			}
			CycleRgb neutralCapsule = CycleCountdownHudPalette.EffectiveCapsule(CycleTaskCalculator.NeutralColor, SceneBlack);
			Assert.NotEqual(CycleCountdownHudPalette.EffectiveCapsuleClock(CycleTaskCalculator.NeutralColor, neutralCapsule),
				CycleCountdownHudPalette.EffectiveClockBlock(SceneBlack));

			CycleTaskConfig single = CycleTaskDefaults.CreateDefaultConfig();
			List<CycleHudRow> singleRows = CycleTaskCalculator.BuildHudRows(single, 10);
			Assert.True(singleRows.Count >= 2);
			Assert.Equal("生存基建", singleRows[0].LeftColumnText);
			Assert.Equal("能源工业", singleRows[1].LeftColumnText);
			Assert.Equal(singleRows[0].Display.Task.Title, CycleTaskCalculator.BuildHudRowTitle(singleRows[0], 1));

			CycleTaskConfig multi = CycleTaskDefaults.CreateDefaultConfig();
			multi.FindTemplate(CycleTaskDefaults.StandardTemplateId).Name = "主星任务";
			CycleTemplate compact = multi.FindTemplate(CycleTaskDefaults.CompactTemplateId);
			compact.Name = "副星任务";
			multi.EnabledTemplateIds.Add(CycleTaskDefaults.CompactTemplateId);
			var compactRun = new List<CycleTaskItem>();
			foreach (CycleTaskItem task in compact.Tasks)
				compactRun.Add(task.Clone());
			multi.TemplateRuns[CycleTaskDefaults.CompactTemplateId] = compactRun;
			List<CycleHudRow> multiRows = CycleTaskCalculator.BuildHudRows(multi, 10);
			Assert.True(multiRows.Count >= 2);
			Assert.Equal("主星", multiRows[0].LeftColumnText);
			Assert.Equal("副星", multiRows[1].LeftColumnText);
			Assert.Equal(multiRows[0].Display.Task.Title, CycleTaskCalculator.BuildHudRowTitle(multiRows[0], 2));
			Assert.DoesNotContain("00:00", multiRows[0].LeftColumnText, StringComparison.Ordinal);
		}

		[Fact]
		public void CompletedDropdownMeta_FitsSingleLineIn310WidthAnd20Height()
		{
			Assert.Equal(310f, CycleCountdownHudLayout.DropdownWidth(1920f), 3);
			Assert.Equal(20f, CycleCountdownHudLayout.DropdownMetaHeight, 3);
			float textWidth = CycleCountdownHudLayout.DropdownTextBlockWidth(CycleCountdownHudLayout.DropdownMaxWidth);
			Assert.Equal(201f, textWidth, 3);
			float textHeight = CycleCountdownHudLayout.DropdownMetaHeight;
			int fontSize = CycleCountdownHudLayout.DropdownMetaFontSize;

			var snoozed = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 135,
				CompletedAtCycle = 138,
				SnoozeCount = 2
			};
			Assert.Equal("第138完 · 延2次", CycleTaskCalculator.BuildCompletedCompactSummary(snoozed));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("生存 · " + CycleTaskCalculator.BuildCompletedCompactSummary(snoozed),
				fontSize, textWidth, textHeight));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("主星 · 生存 · " + CycleTaskCalculator.BuildCompletedCompactSummary(snoozed),
				fontSize, textWidth, textHeight));

			var onTime = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 130,
				CompletedAtCycle = 128
			};
			Assert.Equal("第128周期完", CycleTaskCalculator.BuildCompletedCompactSummary(onTime));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("主星 · 探索火箭 · " + CycleTaskCalculator.BuildCompletedCompactSummary(onTime),
				fontSize, textWidth, textHeight));

			var legacySnoozed = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 135,
				SnoozeCount = 2
			};
			Assert.Equal("已完成 · 延2次", CycleTaskCalculator.BuildCompletedCompactSummary(legacySnoozed));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("主星 · 生存基建 · " + CycleTaskCalculator.BuildCompletedCompactSummary(legacySnoozed),
				fontSize, textWidth, textHeight));
			var legacy = new CycleTaskItem { Status = CycleTaskStatus.Completed, TargetCycle = 35 };
			Assert.Equal("已完成", CycleTaskCalculator.BuildCompletedCompactSummary(legacy));
			Assert.True(CycleCountdownHudLayout.FitsSingleLineText("能源工业 · 已完成", fontSize, textWidth, textHeight));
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
