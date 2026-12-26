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
		private const float CapsuleInnerPadding = 3f;
		private const float CapsuleBadgeWidth = 78f;
		private const float CapsuleBadgeVerticalInset = 3f;
		private const float CapsuleBadgeGap = 4f;
		private const float DropdownFixedHeight = 54f;
		private const float DropdownRowHeight = 32f;
		private const float DropdownRowSpacing = 2f;

		private void BuildCapsule()
		{
			capsuleRect = UiComponents.CreateRect(canvasRect, "CycleCountdownCapsule");
			capsuleRect.anchorMin = new Vector2(0f, 0f);
			capsuleRect.anchorMax = new Vector2(0f, 0f);
			capsuleRect.pivot = new Vector2(0f, 0f);
			capsuleRect.sizeDelta = new Vector2(CapsuleMaxWidth, CapsuleHeight);
			capsuleImage = capsuleRect.gameObject.AddComponent<Image>();
			capsuleImage.sprite = PUITuning.Images.BoxBorder;
			capsuleImage.type = Image.Type.Sliced;
			capsuleImage.raycastTarget = true;
			CycleCountdownCapsulePointer pointer = capsuleRect.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			pointer.Bind(this);
			capsuleOutline = capsuleRect.gameObject.AddComponent<Outline>();
			capsuleOutline.effectColor = new Color(1f, 0.79f, 0.33f, 0.90f);
			capsuleOutline.effectDistance = new Vector2(1f, -1f);
			capsuleOutline.useGraphicAlpha = true;

			RectTransform badge = UiComponents.CreateRect(capsuleRect, "CountdownBadge");
			badge.anchorMin = new Vector2(0f, 0f);
			badge.anchorMax = new Vector2(0f, 1f);
			badge.pivot = new Vector2(0f, 0.5f);
			badge.anchoredPosition = new Vector2(CapsuleInnerPadding, 0f);
			badge.sizeDelta = new Vector2(CapsuleBadgeWidth, -(CapsuleBadgeVerticalInset * 2f));
			capsuleCountdownBadgeImage = badge.gameObject.AddComponent<Image>();
			capsuleCountdownBadgeImage.sprite = PUITuning.Images.BoxBorder;
			capsuleCountdownBadgeImage.type = Image.Type.Sliced;
			capsuleCountdownBadgeImage.color = new Color(0.04f, 0.06f, 0.09f, 0.96f);
			capsuleCountdownBadgeImage.raycastTarget = false;
			capsuleCountdownLabel = UiComponents.CreateText(badge, "Label", "空闲", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 11, Color.white);
			capsuleCountdownLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(capsuleCountdownLabel.rectTransform, 2f, 0f, 2f, 0f);

			capsuleTitleLabel = UiComponents.CreateLabel(capsuleRect, "TaskTitle", "无待办", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 11, CapsuleTextColor);
			capsuleTitleLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(capsuleTitleLabel.rectTransform,
				CapsuleInnerPadding + CapsuleBadgeWidth + CapsuleBadgeGap, 1f, CapsuleInnerPadding, 1f);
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
			background.color = UiComponents.WindowBackColor;
			background.raycastTarget = true;
			UiComponents.AddVertical(dropdownRoot.gameObject, new RectOffset(5, 5, 5, 5), 2f,
				UiComponents.AlignUpperCenter, true, false, true, true);

			dropdownHeader = UiComponents.CreateLabel(dropdownRoot, "TemplateHeader", "", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 11);
			dropdownHeader.fontStyle = FontStyles.Bold;
			UiComponents.Layout(dropdownHeader.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			RectTransform scrollRoot = UiComponents.CreateScrollView(dropdownRoot, "TaskScroll", new RectOffset(2, 2, 2, 2), DropdownRowSpacing, out dropdownContent);
			UiComponents.Layout(scrollRoot.gameObject, flexibleWidth: 1f, minHeight: 40f, preferredHeight: 100f, flexibleHeight: 1f);
			dropdownScroll = scrollRoot.GetComponent<ScrollRect>();

			dropdownFooter = UiComponents.CreateLabel(dropdownRoot, "Footer", "左键点击打开设定 · 左键拖动调整位置",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 10, UiComponents.SubTextColor);
			UiComponents.Layout(dropdownFooter.gameObject, flexibleWidth: 1f, minHeight: 16f, preferredHeight: 16f, flexibleHeight: 0f);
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
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 11, UiComponents.SubTextColor);
				UiComponents.Layout(empty.gameObject, flexibleWidth: 1f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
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
				dropdownWidth = Mathf.Min(DropdownMaxWidth, Mathf.Max(220f, canvasW - EdgeMargin * 2f));
				float rowsHeight = rowCount * DropdownRowHeight + Mathf.Max(0, rowCount - 1) * DropdownRowSpacing;
				dropdownHeight = Mathf.Clamp(DropdownFixedHeight + rowsHeight,
					96f, Mathf.Min(DropdownMaxHeight, Mathf.Max(96f, canvasH - 160f)));
			if (dropdownRoot != null)
				dropdownRoot.sizeDelta = new Vector2(dropdownWidth, dropdownHeight);
		}

		private void BuildDropdownRow(CycleTaskDisplay display)
		{
			CycleTaskItem task = display.Task;
			CycleCategory category = store.Config.FindCategory(task.CategoryId);
			RectTransform row = UiComponents.CreateRect(dropdownContent, "TaskRow_" + task.Id);
				UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: DropdownRowHeight, preferredHeight: DropdownRowHeight, flexibleHeight: 0f);
			Image rowBackground = row.gameObject.AddComponent<Image>();
			rowBackground.sprite = PUITuning.Images.BoxBorder;
			rowBackground.type = Image.Type.Sliced;
			rowBackground.color = display.IsNearestPending ? RowNearestColor : RowNormalColor;
			rowBackground.raycastTarget = false;
			if (display.IsNearestPending)
			{
				Outline outline = row.gameObject.AddComponent<Outline>();
				outline.effectColor = new Color(1f, 0.79f, 0.33f, 0.95f);
					outline.effectDistance = new Vector2(1f, -1f);
				outline.useGraphicAlpha = true;
			}
				UiComponents.AddHorizontal(row.gameObject, new RectOffset(4, 5, 2, 2), 5f,
				UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform bar = UiComponents.CreateRect(row, "ColorBar");
			Image barImage = bar.gameObject.AddComponent<Image>();
			barImage.color = RowColorFor(display);
			barImage.raycastTarget = false;
				UiComponents.Layout(bar.gameObject, minWidth: 4f, preferredWidth: 4f, flexibleWidth: 0f,
					minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

				RectTransform badge = UiComponents.CreateRect(row, "CountdownBadge");
			Image badgeBackground = badge.gameObject.AddComponent<Image>();
			badgeBackground.sprite = PUITuning.Images.BoxBorder;
			badgeBackground.type = Image.Type.Sliced;
				badgeBackground.color = RowBadgeColorFor(display);
			badgeBackground.raycastTarget = false;
				TextMeshProUGUI badgeLabel = UiComponents.CreateText(badge, "Label", CycleTaskCalculator.BuildDropdownCountdownText(display),
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 10, BadgeTextColor);
			badgeLabel.fontStyle = FontStyles.Bold;
				UiComponents.Stretch(badgeLabel.rectTransform, 2f, 0f, 2f, 0f);
				UiComponents.Layout(badge.gameObject, minWidth: 68f, preferredWidth: 68f, flexibleWidth: 0f,
					minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			RectTransform textBlock = UiComponents.CreateRect(row, "TextBlock");
				UiComponents.Layout(textBlock.gameObject, flexibleWidth: 1f, minWidth: 120f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
			UiComponents.AddVertical(textBlock.gameObject, new RectOffset(), 1f, UiComponents.AlignMiddleLeft, true, false, true, true);

			TextMeshProUGUI title = UiComponents.CreateLabel(textBlock, "Title", task.Title, PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 11);
			title.fontStyle = display.IsNearestPending ? FontStyles.Bold : FontStyles.Normal;
				UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 15f, preferredHeight: 15f, flexibleHeight: 0f);

				TextMeshProUGUI meta = UiComponents.CreateLabel(textBlock, "Meta", BuildDropdownMeta(display, category), PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 10, RowStatusColor(display));
				UiComponents.Layout(meta.gameObject, flexibleWidth: 1f, minHeight: 11f, preferredHeight: 11f, flexibleHeight: 0f);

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

		private static Color RowStatusColor(CycleTaskDisplay display)
		{
			if (!display.IsPending)
				return display.Task.Status == CycleTaskStatus.Completed ? CompletedStatusColor : SkippedStatusColor;
			if (display.IsOverdue)
				return CycleCountdownUiSupport.ToColor(CycleTaskCalculator.OverduePulseColor(Time.unscaledTime));
			return PendingStatusColor;
		}

		private static Color RowColorFor(CycleTaskDisplay display)
		{
			if (!display.IsPending)
				return CycleCountdownUiSupport.ToColor(CycleTaskCalculator.NeutralColor, 0.70f);
			if (display.IsOverdue)
				return CycleCountdownUiSupport.ToColor(CycleTaskCalculator.OverduePulseColor(Time.unscaledTime));
			return CycleCountdownUiSupport.ToColor(display.Color);
		}

		private static Color RowBadgeColorFor(CycleTaskDisplay display)
		{
			if (!display.IsPending)
				return new Color(0.58f, 0.64f, 0.72f, 0.94f);
			if (display.IsOverdue)
				return CycleCountdownUiSupport.ToColor(CycleTaskCalculator.OverduePulseColor(Time.unscaledTime));
			return CycleCountdownUiSupport.ToColor(display.Color, 0.96f);
		}

	}
}
