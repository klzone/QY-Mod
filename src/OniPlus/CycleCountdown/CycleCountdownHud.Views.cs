using System;
using System.Collections.Generic;
using OniPlus.UI;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.CycleCountdown
{
	internal sealed partial class CycleCountdownHud
	{
		private void BuildCapsule()
		{
			capsuleRect = UiComponents.CreateRect(canvasRect, "CycleCountdownCapsule");
			capsuleRect.anchorMin = new Vector2(0f, 0f);
			capsuleRect.anchorMax = new Vector2(0f, 0f);
			capsuleRect.pivot = new Vector2(0f, 0f);
			capsuleRect.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleMaxWidth, CycleCountdownHudLayout.CapsuleHeight);
			capsuleImage = capsuleRect.gameObject.AddComponent<Image>();
			capsuleImage.sprite = PUITuning.Images.BoxBorder;
			capsuleImage.type = Image.Type.Sliced;
			capsuleImage.raycastTarget = true;
			CycleCountdownCapsulePointer pointer = capsuleRect.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			pointer.Bind(this);
			capsuleOutline = capsuleRect.gameObject.AddComponent<Outline>();
			capsuleOutline.effectColor = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleOutline(CycleTaskCalculator.NeutralColor, false, 0f),
				CycleCountdownHudPalette.CapsuleOutlineAlpha);
			capsuleOutline.effectDistance = new Vector2(1f, -1f);
			capsuleOutline.useGraphicAlpha = true;

			RectTransform clock = UiComponents.CreateRect(capsuleRect, "Clock");
			clock.anchorMin = new Vector2(0f, 0f);
			clock.anchorMax = new Vector2(0f, 1f);
			clock.pivot = new Vector2(0f, 0.5f);
			clock.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleClockLeftOffset(), 0f);
			CycleHudSize clockSize = CycleCountdownHudLayout.CapsuleClockSize();
			clock.sizeDelta = new Vector2(clockSize.Width, clockSize.Height - CycleCountdownHudLayout.CapsuleHeight);
			capsuleClockImage = clock.gameObject.AddComponent<Image>();
			capsuleClockImage.sprite = PUITuning.Images.BoxBorder;
			capsuleClockImage.type = Image.Type.Sliced;
			capsuleClockImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleClockBackground(CycleTaskCalculator.NeutralColor),
				CycleCountdownHudPalette.CapsuleClockBackgroundAlpha);
			capsuleClockImage.raycastTarget = false;
			capsuleClockLabel = UiComponents.CreateText(clock, "Label", "00:00", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.CapsuleClockFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleClockForeground(), 1f));
			capsuleClockLabel.fontStyle = FontStyles.Bold;
			capsuleClockLabel.margin = Vector4.zero;
			capsuleClockLabel.raycastTarget = false;
			UiComponents.Stretch(capsuleClockLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleClockTextInsetX, 0f,
				CycleCountdownHudLayout.CapsuleClockTextInsetX, 0f);

			RectTransform badge = UiComponents.CreateRect(capsuleRect, "CountdownBadge");
			badge.anchorMin = new Vector2(0f, 0f);
			badge.anchorMax = new Vector2(0f, 1f);
			badge.pivot = new Vector2(0f, 0.5f);
			badge.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleBadgeLeftOffset(), 0f);
			CycleHudSize badgeSize = CycleCountdownHudLayout.CapsuleBadgeSize();
			badge.sizeDelta = new Vector2(badgeSize.Width, badgeSize.Height - CycleCountdownHudLayout.CapsuleHeight);
			capsuleCountdownBadgeImage = badge.gameObject.AddComponent<Image>();
			capsuleCountdownBadgeImage.sprite = PUITuning.Images.BoxBorder;
			capsuleCountdownBadgeImage.type = Image.Type.Sliced;
			capsuleCountdownBadgeImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleBadgeBackground(CycleTaskCalculator.NeutralColor, false, 0f),
				CycleCountdownHudPalette.CapsuleBadgeBackgroundAlpha);
			capsuleCountdownBadgeImage.raycastTarget = false;
			capsuleCountdownLabel = UiComponents.CreateText(badge, "Label", "空闲", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.CapsuleCountdownFontSize, Color.white);
			capsuleCountdownLabel.fontStyle = FontStyles.Bold;
			capsuleCountdownLabel.margin = Vector4.zero;
			UiComponents.Stretch(capsuleCountdownLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleBadgeTextInsetX, 0f,
				CycleCountdownHudLayout.CapsuleBadgeTextInsetX, 0f);

			capsuleTitleLabel = UiComponents.CreateLabel(capsuleRect, "TaskTitle", "无待办", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, CycleCountdownHudLayout.CapsuleTitleFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleTitleForeground(), 1f));
			capsuleTitleLabel.fontStyle = FontStyles.Bold;
			capsuleTitleLabel.margin = Vector4.zero;
			UiComponents.Stretch(capsuleTitleLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleTitleLeftOffset(),
				CycleCountdownHudLayout.CapsuleTitleVerticalInset,
				CycleCountdownHudLayout.CapsuleInnerPadding,
				CycleCountdownHudLayout.CapsuleTitleVerticalInset);
		}

		private void EnsureDropdownRoot()
		{
			if (dropdownRoot != null)
				return;
			dropdownRoot = UiComponents.CreateRect(canvasRect, "CycleCountdownDropdown");
			dropdownRoot.anchorMin = new Vector2(0f, 0f);
			dropdownRoot.anchorMax = new Vector2(0f, 0f);
			dropdownRoot.pivot = new Vector2(0f, 0f);
			dropdownRoot.sizeDelta = new Vector2(dropdownWidth, dropdownHeight);
			Image background = dropdownRoot.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.BoxBorder;
			background.type = Image.Type.Sliced;
			background.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.PanelBackground, CycleCountdownHudPalette.PanelBackgroundAlpha);
			background.raycastTarget = true;
			int dropdownPadding = (int)CycleCountdownHudLayout.DropdownPadding;
			UiComponents.AddVertical(dropdownRoot.gameObject,
				new RectOffset(dropdownPadding, dropdownPadding, dropdownPadding, dropdownPadding),
				CycleCountdownHudLayout.DropdownSpacing,
				UiComponents.AlignUpperCenter, true, false, true, true);

			dropdownHeader = UiComponents.CreateLabel(dropdownRoot, "TemplateHeader", "", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, CycleCountdownHudLayout.DropdownHeaderFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.DropdownHeaderForeground(), 1f));
			dropdownHeader.fontStyle = FontStyles.Bold;
			dropdownHeader.margin = Vector4.zero;
			UiComponents.Layout(dropdownHeader.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownHeaderHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownHeaderHeight, flexibleHeight: 0f);

			int contentPadding = (int)CycleCountdownHudLayout.DropdownContentPadding;
			RectTransform scrollRoot = UiComponents.CreateScrollView(dropdownRoot, "TaskScroll",
				new RectOffset(contentPadding, contentPadding, contentPadding, contentPadding),
				CycleCountdownHudLayout.DropdownRowSpacing, out dropdownContent);
			UiComponents.Layout(scrollRoot.gameObject, flexibleWidth: 1f, minHeight: 40f, preferredHeight: 100f, flexibleHeight: 1f);
			dropdownScroll = scrollRoot.GetComponent<ScrollRect>();

			dropdownFooter = UiComponents.CreateLabel(dropdownRoot, "Footer", "左键点击打开设定 · 左键拖动调整位置",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center,
				CycleCountdownHudLayout.DropdownFooterFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.DropdownFooterForeground(), 1f));
			dropdownFooter.margin = Vector4.zero;
			UiComponents.Layout(dropdownFooter.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownFooterHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownFooterHeight, flexibleHeight: 0f);
			dropdownRoot.gameObject.SetActive(false);
		}

		private void ShowDropdown()
		{
			if (cleanedUp || store == null || IsHudInteractionBlocked())
				return;
			EnsureDropdownRoot();
			RebuildDropdownContent();
			dropdownRoot.gameObject.SetActive(true);
			dropdownRoot.SetAsLastSibling();
			UiComponents.FinalizeLayout(dropdownRoot, dropdownContent);
			LayoutHud(true);
			try
			{
				if (dropdownScroll != null)
					dropdownScroll.verticalNormalizedPosition = 1f;
			}
			catch
			{
				// Scroll reset is best effort.
			}
		}

		private void HideDropdown()
		{
			if (dropdownRoot != null && dropdownRoot.gameObject.activeSelf)
				dropdownRoot.gameObject.SetActive(false);
		}

		private void RebuildDropdownContent()
		{
			if (dropdownContent == null || store == null || board == null)
				return;
			CycleCountdownUiSupport.DestroyChildren(dropdownContent);
			CycleTemplate template = store.Config.ActiveTemplate;
			string templateName = template != null ? template.Name : "未命名模板";
			dropdownHeader.text = "当前模板：" + templateName + " · 待办 " + board.PendingCount
				+ (board.OverdueCount > 0 ? " · 到期 " + board.OverdueCount : string.Empty);

			int rowCount = 0;
			if (board.Tasks.Count == 0)
			{
				TextMeshProUGUI empty = UiComponents.CreateLabel(dropdownContent, "EmptyHint", "当前模板暂无任务，左键点击胶囊打开设定添加。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center,
					CycleCountdownHudLayout.DropdownEmptyHintFontSize,
					CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.DropdownFooterForeground(), 1f));
				empty.margin = Vector4.zero;
				UiComponents.Layout(empty.gameObject, flexibleWidth: 1f,
					minHeight: CycleCountdownHudLayout.DropdownEmptyHintHeight,
					preferredHeight: CycleCountdownHudLayout.DropdownEmptyHintHeight, flexibleHeight: 0f);
				rowCount = 1;
			}
			else
			{
				for (int i = 0; i < board.Tasks.Count; i++)
				{
					CycleTaskDisplay display = board.Tasks[i];
					if (display == null || display.Task == null)
						continue;
					BuildDropdownRow(display);
					rowCount++;
				}
			}

			float canvasW = canvasRect != null ? canvasRect.rect.width : 1920f;
			float canvasH = canvasRect != null ? canvasRect.rect.height : 1080f;
			dropdownWidth = CycleCountdownHudLayout.DropdownWidth(canvasW);
			dropdownHeight = CycleCountdownHudLayout.DropdownHeight(rowCount, canvasH);
			if (dropdownRoot != null)
				dropdownRoot.sizeDelta = new Vector2(dropdownWidth, dropdownHeight);
		}

		private void BuildDropdownRow(CycleTaskDisplay display)
		{
			CycleTaskItem task = display.Task;
			CycleCategory category = store.Config.FindCategory(task.CategoryId);
			float now = Time.unscaledTime;
			bool nearest = display.IsNearestPending;
			int rowPaddingLeft = (int)CycleCountdownHudLayout.DropdownRowPaddingLeft;
			int rowPaddingRight = (int)CycleCountdownHudLayout.DropdownRowPaddingRight;
			int rowPaddingTop = (int)CycleCountdownHudLayout.DropdownRowPaddingTop;
			int rowPaddingBottom = (int)CycleCountdownHudLayout.DropdownRowPaddingBottom;

			RectTransform row = UiComponents.CreateRect(dropdownContent, "TaskRow_" + task.Id);
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownRowHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownRowHeight, flexibleHeight: 0f);
			Image rowBackground = row.gameObject.AddComponent<Image>();
			rowBackground.sprite = PUITuning.Images.BoxBorder;
			rowBackground.type = Image.Type.Sliced;
			rowBackground.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.RowBackground(nearest), CycleCountdownHudPalette.RowBackgroundAlpha(nearest));
			rowBackground.raycastTarget = false;
			if (nearest)
			{
				Outline outline = row.gameObject.AddComponent<Outline>();
				outline.effectColor = new Color(1f, 0.79f, 0.33f, 0.95f);
				outline.effectDistance = new Vector2(1f, -1f);
				outline.useGraphicAlpha = true;
			}
			UiComponents.AddHorizontal(row.gameObject,
				new RectOffset(rowPaddingLeft, rowPaddingRight, rowPaddingTop, rowPaddingBottom),
				CycleCountdownHudLayout.DropdownColumnSpacing,
				UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform bar = UiComponents.CreateRect(row, "ColorBar");
			Image barImage = bar.gameObject.AddComponent<Image>();
			barImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.RowColorBar(display, now), CycleCountdownHudPalette.RowColorBarAlpha(display));
			barImage.raycastTarget = false;
			UiComponents.Layout(bar.gameObject,
				minWidth: CycleCountdownHudLayout.DropdownColorBarWidth,
				preferredWidth: CycleCountdownHudLayout.DropdownColorBarWidth, flexibleWidth: 0f,
				minHeight: CycleCountdownHudLayout.DropdownColorBarHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownColorBarHeight, flexibleHeight: 0f);

			RectTransform badge = UiComponents.CreateRect(row, "CountdownBadge");
			Image badgeBackground = badge.gameObject.AddComponent<Image>();
			badgeBackground.sprite = PUITuning.Images.BoxBorder;
			badgeBackground.type = Image.Type.Sliced;
			badgeBackground.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.RowBadgeBackground(display, now),
				CycleCountdownHudPalette.RowBadgeBackgroundAlpha);
			badgeBackground.raycastTarget = false;
			TextMeshProUGUI badgeLabel = UiComponents.CreateText(badge, "Label",
				CycleTaskCalculator.BuildDropdownCountdownText(display), PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.DropdownBadgeFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.RowBadgeForeground(), 1f));
			badgeLabel.fontStyle = FontStyles.Bold;
			badgeLabel.margin = Vector4.zero;
			UiComponents.Stretch(badgeLabel.rectTransform,
				CycleCountdownHudLayout.DropdownBadgeTextInsetX, 0f,
				CycleCountdownHudLayout.DropdownBadgeTextInsetX, 0f);
			UiComponents.Layout(badge.gameObject,
				minWidth: CycleCountdownHudLayout.DropdownBadgeWidth,
				preferredWidth: CycleCountdownHudLayout.DropdownBadgeWidth, flexibleWidth: 0f,
				minHeight: CycleCountdownHudLayout.DropdownBadgeHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownBadgeHeight, flexibleHeight: 0f);

			RectTransform textBlock = UiComponents.CreateRect(row, "TextBlock");
			UiComponents.Layout(textBlock.gameObject, flexibleWidth: 1f,
				minWidth: CycleCountdownHudLayout.DropdownTitleColumnMinWidth,
				minHeight: CycleCountdownHudLayout.DropdownTextBlockHeight(),
				preferredHeight: CycleCountdownHudLayout.DropdownTextBlockHeight(), flexibleHeight: 0f);
			UiComponents.AddVertical(textBlock.gameObject, new RectOffset(),
				CycleCountdownHudLayout.DropdownTextBlockSpacing,
				UiComponents.AlignMiddleLeft, true, false, true, true);

			TextMeshProUGUI title = UiComponents.CreateLabel(textBlock, "Title", task.Title, PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, CycleCountdownHudLayout.DropdownTitleFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.RowTitleForeground(), 1f));
			title.fontStyle = nearest ? FontStyles.Bold : FontStyles.Normal;
			title.margin = Vector4.zero;
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownTitleHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownTitleHeight, flexibleHeight: 0f);

			TextMeshProUGUI meta = UiComponents.CreateLabel(textBlock, "Meta", BuildDropdownMeta(display, category),
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft,
				CycleCountdownHudLayout.DropdownMetaFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.RowMetaForeground(display, now), 1f));
			meta.margin = Vector4.zero;
			UiComponents.Layout(meta.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownMetaHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownMetaHeight, flexibleHeight: 0f);

			string tip = string.IsNullOrEmpty(task.Note) ? task.Title : task.Title + "\n" + task.Note;
			UiComponents.AddTooltip(row.gameObject, tip);
		}

		private static string BuildRowStatus(CycleTaskDisplay display)
		{
			if (!display.IsPending)
				return display.Task.Status == CycleTaskStatus.Completed ? "完成" : "跳过";
			if (display.IsOverdue)
				return "已到期";
			return display.IsNearestPending ? "当前待办" : "待办";
		}

		private static string BuildDropdownMeta(CycleTaskDisplay display, CycleCategory category)
		{
			string categoryLabel = category != null && !string.IsNullOrEmpty(category.ShortLabel) ? category.ShortLabel : "未分类";
			return categoryLabel + " · " + BuildRowStatus(display);
		}
	}
}
