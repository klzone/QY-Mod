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
		private sealed class HudRowView
		{
			internal RectTransform Row;
			internal Image Background;
			internal Outline Outline;
			internal Image LeftColumnImage;
			internal TextMeshProUGUI LeftColumnLabel;
			internal Image BadgeImage;
			internal TextMeshProUGUI BadgeLabel;
			internal TextMeshProUGUI TitleLabel;
		}

		private readonly List<HudRowView> hudRows = new List<HudRowView>(CycleCountdownHudLayout.CapsuleMaxVisibleRows);
		private readonly List<CycleHudRow> hudRowData = new List<CycleHudRow>();
		private readonly List<CycleTemplateBoard> enabledBoards = new List<CycleTemplateBoard>();

		private void BuildCapsule()
		{
			capsuleRect = UiComponents.CreateRect(hudRootRect != null ? hudRootRect : canvasRect, "CycleCountdownCapsule");
			capsuleRect.anchorMin = new Vector2(0f, 0f);
			capsuleRect.anchorMax = new Vector2(0f, 0f);
			capsuleRect.pivot = new Vector2(0f, 0f);
			capsuleRect.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleTotalMaxWidth, CycleCountdownHudLayout.CapsuleHeight);
			capsuleImage = capsuleRect.gameObject.AddComponent<Image>();
			capsuleImage.sprite = PUITuning.Images.BoxBorder;
			capsuleImage.type = Image.Type.Sliced;
			capsuleImage.color = new Color(0f, 0f, 0f, 0.001f);
			capsuleImage.raycastTarget = true;
			CycleCountdownCapsulePointer pointer = capsuleRect.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			pointer.Bind(this);

			clockRect = UiComponents.CreateRect(capsuleRect, "CapsuleClock");
			clockRect.anchorMin = new Vector2(0f, 0.5f);
			clockRect.anchorMax = new Vector2(0f, 0.5f);
			clockRect.pivot = new Vector2(0f, 0.5f);
			clockRect.anchoredPosition = Vector2.zero;
			clockRect.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleClockWidth, CycleCountdownHudLayout.CapsuleClockMinHeight);
			clockImage = clockRect.gameObject.AddComponent<Image>();
			clockImage.sprite = PUITuning.Images.BoxBorder;
			clockImage.type = Image.Type.Sliced;
			clockImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.ClockBlockBackground(), CycleCountdownHudPalette.ClockBlockBackgroundAlpha);
			clockImage.raycastTarget = true;
			CycleCountdownCapsulePointer clockPointer = clockRect.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			clockPointer.Bind(this);
			clockLabel = UiComponents.CreateText(clockRect, "Label", "00:00", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.CapsuleClockFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.ClockBlockForeground(), 1f));
			clockLabel.fontStyle = FontStyles.Bold;
			clockLabel.margin = Vector4.zero;
			clockLabel.raycastTarget = false;
			UiComponents.Stretch(clockLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleClockTextInsetX,
				CycleCountdownHudLayout.CapsuleClockVerticalInset,
				CycleCountdownHudLayout.CapsuleClockTextInsetX,
				CycleCountdownHudLayout.CapsuleClockVerticalInset);

			taskStackRect = UiComponents.CreateRect(capsuleRect, "CapsuleTaskStack");
			taskStackRect.anchorMin = new Vector2(0f, 1f);
			taskStackRect.anchorMax = new Vector2(0f, 1f);
			taskStackRect.pivot = new Vector2(0f, 1f);
			taskStackRect.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleTaskStackLeftOffset, 0f);
			taskStackRect.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleMaxWidth, CycleCountdownHudLayout.CapsuleStackHeight(1));

			hudRows.Clear();
			for (int i = 0; i < CycleCountdownHudLayout.CapsuleMaxVisibleRows; i++)
			{
				HudRowView view = BuildCapsuleRow(i);
				view.Row.gameObject.SetActive(i == 0);
				hudRows.Add(view);
			}
		}

		private HudRowView BuildCapsuleRow(int index)
		{
			var view = new HudRowView();
			RectTransform row = UiComponents.CreateRect(taskStackRect, "CapsuleRow" + index);
			row.anchorMin = new Vector2(0f, 1f);
			row.anchorMax = new Vector2(0f, 1f);
			row.pivot = new Vector2(0f, 1f);
			row.anchoredPosition = new Vector2(0f, -CycleCountdownHudLayout.CapsuleRowTopOffset(index));
			row.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleMaxWidth, CycleCountdownHudLayout.CapsuleHeight);
			view.Row = row;

			view.Background = row.gameObject.AddComponent<Image>();
			view.Background.sprite = PUITuning.Images.BoxBorder;
			view.Background.type = Image.Type.Sliced;
			view.Background.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleBackground(null, 0.0), CycleCountdownHudPalette.CapsuleBackgroundAlpha);
			view.Background.raycastTarget = true;
			CycleCountdownCapsulePointer rowPointer = row.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			rowPointer.Bind(this);
			view.Outline = row.gameObject.AddComponent<Outline>();
			view.Outline.effectColor = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleOutline(CycleTaskCalculator.NeutralColor, false, 0f),
				CycleCountdownHudPalette.CapsuleOutlineAlpha);
			view.Outline.effectDistance = new Vector2(1f, -1f);
			view.Outline.useGraphicAlpha = true;

			RectTransform leftColumn = UiComponents.CreateRect(row, "TemplateShortName");
			leftColumn.anchorMin = new Vector2(0f, 0f);
			leftColumn.anchorMax = new Vector2(0f, 1f);
			leftColumn.pivot = new Vector2(0f, 0.5f);
			leftColumn.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleTemplateNameLeftOffset(), 0f);
			CycleHudSize leftSize = CycleCountdownHudLayout.CapsuleTemplateNameSize();
			leftColumn.sizeDelta = new Vector2(leftSize.Width, leftSize.Height - CycleCountdownHudLayout.CapsuleHeight);
			view.LeftColumnImage = leftColumn.gameObject.AddComponent<Image>();
			view.LeftColumnImage.sprite = PUITuning.Images.BoxBorder;
			view.LeftColumnImage.type = Image.Type.Sliced;
			view.LeftColumnImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleClockBackground(CycleTaskCalculator.NeutralColor),
				CycleCountdownHudPalette.CapsuleClockBackgroundAlpha);
			view.LeftColumnImage.raycastTarget = false;
			view.LeftColumnLabel = UiComponents.CreateText(leftColumn, "Label", "模板",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.CapsuleTemplateNameFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleClockForeground(), 1f));
			view.LeftColumnLabel.fontStyle = FontStyles.Bold;
			view.LeftColumnLabel.margin = Vector4.zero;
			view.LeftColumnLabel.raycastTarget = false;
			UiComponents.Stretch(view.LeftColumnLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleClockTextInsetX, 0f,
				CycleCountdownHudLayout.CapsuleClockTextInsetX, 0f);

			RectTransform badge = UiComponents.CreateRect(row, "CountdownBadge");
			badge.anchorMin = new Vector2(0f, 0f);
			badge.anchorMax = new Vector2(0f, 1f);
			badge.pivot = new Vector2(0f, 0.5f);
			badge.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleBadgeLeftOffset(), 0f);
			CycleHudSize badgeSize = CycleCountdownHudLayout.CapsuleBadgeSize();
			badge.sizeDelta = new Vector2(badgeSize.Width, badgeSize.Height - CycleCountdownHudLayout.CapsuleHeight);
			view.BadgeImage = badge.gameObject.AddComponent<Image>();
			view.BadgeImage.sprite = PUITuning.Images.BoxBorder;
			view.BadgeImage.type = Image.Type.Sliced;
			view.BadgeImage.color = CycleCountdownUiSupport.ToColor(
				CycleCountdownHudPalette.CapsuleBadgeBackground(CycleTaskCalculator.NeutralColor, false, 0f),
				CycleCountdownHudPalette.CapsuleBadgeBackgroundAlpha);
			view.BadgeImage.raycastTarget = false;
			view.BadgeLabel = UiComponents.CreateText(badge, "Label", "空闲", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis,
				CycleCountdownHudLayout.CapsuleCountdownFontSize, Color.white);
			view.BadgeLabel.fontStyle = FontStyles.Bold;
			view.BadgeLabel.margin = Vector4.zero;
			view.BadgeLabel.raycastTarget = false;
			UiComponents.Stretch(view.BadgeLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleBadgeTextInsetX, 0f,
				CycleCountdownHudLayout.CapsuleBadgeTextInsetX, 0f);

			view.TitleLabel = UiComponents.CreateLabel(row, "TaskTitle", "无待办", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, CycleCountdownHudLayout.CapsuleTitleFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleTitleForeground(), 1f));
			view.TitleLabel.fontStyle = FontStyles.Bold;
			view.TitleLabel.margin = Vector4.zero;
			view.TitleLabel.raycastTarget = false;
			UiComponents.Stretch(view.TitleLabel.rectTransform,
				CycleCountdownHudLayout.CapsuleTitleLeftOffset(),
				CycleCountdownHudLayout.CapsuleTitleVerticalInset,
				CycleCountdownHudLayout.CapsuleInnerPadding,
				CycleCountdownHudLayout.CapsuleTitleVerticalInset);
			return view;
		}

		private void EnsureDropdownRoot()
		{
			if (dropdownRoot != null)
				return;
			dropdownRoot = UiComponents.CreateRect(hudRootRect != null ? hudRootRect : canvasRect, "CycleCountdownDropdown");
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
			int enabledCount = enabledBoards.Count;
			int pendingCount = board != null ? board.PendingCount : 0;
			string pendingSuffix = pendingCount > CycleCountdownHudLayout.CapsuleMaxVisibleRows
				? "（顶部显示前 " + CycleCountdownHudLayout.CapsuleMaxVisibleRows + " 条）" : string.Empty;
			dropdownHeader.text = (enabledCount == 0 ? "未启用模板" : "已启用 " + enabledCount + " 个模板" + pendingSuffix)
				+ " · 待办 " + board.PendingCount + (board.OverdueCount > 0 ? " · 到期 " + board.OverdueCount : string.Empty);

			int rowCount = 0;
			if (enabledCount == 0)
			{
				TextMeshProUGUI empty = UiComponents.CreateLabel(dropdownContent, "EmptyHint",
					"当前没有启用的模板，左键点击顶部区域打开设定勾选启用。",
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
				for (int i = 0; i < enabledBoards.Count; i++)
				{
					CycleTemplateBoard templateBoard = enabledBoards[i];
					if (templateBoard.Board == null)
						continue;
					for (int j = 0; j < templateBoard.Board.Tasks.Count; j++)
					{
						CycleTaskDisplay display = templateBoard.Board.Tasks[j];
						if (display == null || display.Task == null)
							continue;
						BuildDropdownRow(new CycleTemplateTaskDisplay
						{
							TemplateId = templateBoard.TemplateId,
							TemplateName = templateBoard.TemplateName,
							ShortName = templateBoard.ShortName,
							EnabledOrder = templateBoard.EnabledOrder,
							Display = display
						}, enabledCount);
						rowCount++;
					}
				}
				if (rowCount == 0)
				{
					TextMeshProUGUI empty = UiComponents.CreateLabel(dropdownContent, "EmptyHint",
						"已启用模板暂无任务，左键点击顶部区域打开设定添加。",
						PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center,
						CycleCountdownHudLayout.DropdownEmptyHintFontSize,
						CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.DropdownFooterForeground(), 1f));
					empty.margin = Vector4.zero;
					UiComponents.Layout(empty.gameObject, flexibleWidth: 1f,
						minHeight: CycleCountdownHudLayout.DropdownEmptyHintHeight,
						preferredHeight: CycleCountdownHudLayout.DropdownEmptyHintHeight, flexibleHeight: 0f);
					rowCount = 1;
				}
			}

			float canvasW = canvasRect != null ? canvasRect.rect.width : 1920f;
			float canvasH = canvasRect != null ? canvasRect.rect.height : 1080f;
			dropdownWidth = CycleCountdownHudLayout.DropdownWidth(canvasW);
			dropdownHeight = CycleCountdownHudLayout.DropdownHeight(rowCount, canvasH);
			if (dropdownRoot != null)
				dropdownRoot.sizeDelta = new Vector2(dropdownWidth, dropdownHeight);
		}

		private void BuildDropdownRow(CycleTemplateTaskDisplay item, int enabledTemplateCount)
		{
			CycleTaskDisplay display = item.Display;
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

			TextMeshProUGUI title = UiComponents.CreateLabel(textBlock, "Title",
				CycleTaskCalculator.BuildDropdownTaskTitle(item, enabledTemplateCount),
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft,
				CycleCountdownHudLayout.DropdownTitleFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.RowTitleForeground(), 1f));
			title.fontStyle = nearest ? FontStyles.Bold : FontStyles.Normal;
			title.margin = Vector4.zero;
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownTitleHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownTitleHeight, flexibleHeight: 0f);

			TextMeshProUGUI meta = UiComponents.CreateLabel(textBlock, "Meta",
				BuildDropdownMeta(item, display, category, enabledTemplateCount),
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft,
				CycleCountdownHudLayout.DropdownMetaFontSize,
				CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.RowMetaForeground(display, now), 1f));
			meta.margin = Vector4.zero;
			UiComponents.Layout(meta.gameObject, flexibleWidth: 1f,
				minHeight: CycleCountdownHudLayout.DropdownMetaHeight,
				preferredHeight: CycleCountdownHudLayout.DropdownMetaHeight, flexibleHeight: 0f);

			string taskTitle = enabledTemplateCount > 1 ? "[" + item.TemplateName + "] " + task.Title : task.Title;
			string tip = string.IsNullOrEmpty(task.Note) ? taskTitle : taskTitle + "\n" + task.Note;
			if (task.Status == CycleTaskStatus.Completed)
				tip += "\n" + CycleTaskCalculator.BuildCompletedSummary(task);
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

		private static string BuildDropdownMeta(CycleTemplateTaskDisplay item, CycleTaskDisplay display,
			CycleCategory category, int enabledTemplateCount)
		{
			string categoryLabel = category != null && !string.IsNullOrEmpty(category.ShortLabel) ? category.ShortLabel : "未分类";
			string meta = display.Task != null && display.Task.Status == CycleTaskStatus.Completed
				? categoryLabel + " · " + CycleTaskCalculator.BuildCompletedCompactSummary(display.Task)
				: categoryLabel + " · " + BuildRowStatus(display);
			if (enabledTemplateCount > 1 && !string.IsNullOrEmpty(item.ShortName))
				meta = item.ShortName + " · " + meta;
			return meta;
		}
	}
}
