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
			capsuleRect.sizeDelta = new Vector2(CapsuleMaxWidth, CapsuleHeight);
			capsuleImage = capsuleRect.gameObject.AddComponent<Image>();
			capsuleImage.sprite = PUITuning.Images.BoxBorder;
			capsuleImage.type = Image.Type.Sliced;
			capsuleImage.raycastTarget = true;
			CycleCountdownCapsulePointer pointer = capsuleRect.gameObject.AddComponent<CycleCountdownCapsulePointer>();
			pointer.Bind(this);
			capsuleOutline = capsuleRect.gameObject.AddComponent<Outline>();
			capsuleOutline.effectColor = new Color(1f, 0.79f, 0.33f, 0.90f);
			capsuleOutline.effectDistance = new Vector2(2f, -2f);
			capsuleOutline.useGraphicAlpha = true;
			capsuleLabel = UiComponents.CreateText(capsuleRect, "Label", "无待办", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 17, CapsuleTextColor);
			capsuleLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(capsuleLabel.rectTransform, 16f, 2f, 16f, 2f);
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
			UiComponents.AddVertical(dropdownRoot.gameObject, new RectOffset(8, 8, 8, 8), 4f,
				UiComponents.AlignUpperCenter, true, false, true, true);

			dropdownHeader = UiComponents.CreateLabel(dropdownRoot, "TemplateHeader", "", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 14);
			dropdownHeader.fontStyle = FontStyles.Bold;
			UiComponents.Layout(dropdownHeader.gameObject, flexibleWidth: 1f, minHeight: 22f, preferredHeight: 22f, flexibleHeight: 0f);

			RectTransform scrollRoot = UiComponents.CreateScrollView(dropdownRoot, "TaskScroll", new RectOffset(4, 4, 4, 4), 4f, out dropdownContent);
			UiComponents.Layout(scrollRoot.gameObject, flexibleWidth: 1f, minHeight: 60f, preferredHeight: 220f, flexibleHeight: 1f);
			dropdownScroll = scrollRoot.GetComponent<ScrollRect>();

			dropdownFooter = UiComponents.CreateLabel(dropdownRoot, "Footer", "左键点击胶囊打开设定 · 右键拖动调整位置",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 12, UiComponents.SubTextColor);
			UiComponents.Layout(dropdownFooter.gameObject, flexibleWidth: 1f, minHeight: 18f, preferredHeight: 18f, flexibleHeight: 0f);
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
				TextMeshProUGUI empty = UiComponents.CreateLabel(dropdownContent, "EmptyHint", "当前模板暂无任务，点击胶囊打开设定添加。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 14, UiComponents.SubTextColor);
				UiComponents.Layout(empty.gameObject, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 0f);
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
			dropdownWidth = Mathf.Min(DropdownMaxWidth, Mathf.Max(300f, canvasW - EdgeMargin * 2f));
			dropdownHeight = Mathf.Clamp(32f + rowCount * 48f + (Mathf.Max(1, rowCount) - 1) * 4f + 40f + 30f,
				120f, Mathf.Min(DropdownMaxHeight, Mathf.Max(120f, canvasH - 160f)));
			if (dropdownRoot != null)
				dropdownRoot.sizeDelta = new Vector2(dropdownWidth, dropdownHeight);
		}

		private void BuildDropdownRow(CycleTaskDisplay display)
		{
			CycleTaskItem task = display.Task;
			CycleCategory category = store.Config.FindCategory(task.CategoryId);
			RectTransform row = UiComponents.CreateRect(dropdownContent, "TaskRow_" + task.Id);
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 0f);
			Image rowBackground = row.gameObject.AddComponent<Image>();
			rowBackground.sprite = PUITuning.Images.BoxBorder;
			rowBackground.type = Image.Type.Sliced;
			rowBackground.color = display.IsNearestPending ? RowNearestColor : RowNormalColor;
			rowBackground.raycastTarget = false;
			if (display.IsNearestPending)
			{
				Outline outline = row.gameObject.AddComponent<Outline>();
				outline.effectColor = new Color(1f, 0.79f, 0.33f, 0.95f);
				outline.effectDistance = new Vector2(1.5f, -1.5f);
				outline.useGraphicAlpha = true;
			}
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(6, 8, 4, 4), 8f,
				UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform bar = UiComponents.CreateRect(row, "ColorBar");
			Image barImage = bar.gameObject.AddComponent<Image>();
			barImage.color = RowColorFor(display);
			barImage.raycastTarget = false;
			UiComponents.Layout(bar.gameObject, minWidth: 6f, preferredWidth: 6f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			RectTransform badge = UiComponents.CreateRect(row, "CategoryBadge");
			Image badgeBackground = badge.gameObject.AddComponent<Image>();
			badgeBackground.sprite = PUITuning.Images.BoxBorder;
			badgeBackground.type = Image.Type.Sliced;
			badgeBackground.color = category != null ? CycleCountdownUiSupport.ToColor(category.Rgb, 0.94f)
				: new Color(0.58f, 0.64f, 0.72f, 0.94f);
			badgeBackground.raycastTarget = false;
			TextMeshProUGUI badgeLabel = UiComponents.CreateText(badge, "Label", category != null ? category.ShortLabel : "未分类",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 12, BadgeTextColor);
			badgeLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(badgeLabel.rectTransform, 4f, 0f, 4f, 0f);
			UiComponents.Layout(badge.gameObject, minWidth: 72f, preferredWidth: 78f, flexibleWidth: 0f,
				minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

			RectTransform textBlock = UiComponents.CreateRect(row, "TextBlock");
			UiComponents.Layout(textBlock.gameObject, flexibleWidth: 1f, minWidth: 100f, minHeight: 38f, preferredHeight: 38f, flexibleHeight: 0f);
			UiComponents.AddVertical(textBlock.gameObject, new RectOffset(), 1f, UiComponents.AlignMiddleLeft, true, false, true, true);

			TextMeshProUGUI title = UiComponents.CreateLabel(textBlock, "Title", task.Title, PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 15);
			title.fontStyle = display.IsNearestPending ? FontStyles.Bold : FontStyles.Normal;
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			TextMeshProUGUI meta = UiComponents.CreateLabel(textBlock, "Meta", BuildRowMeta(display), PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 12, UiComponents.SubTextColor);
			UiComponents.Layout(meta.gameObject, flexibleWidth: 1f, minHeight: 16f, preferredHeight: 16f, flexibleHeight: 0f);

			TextMeshProUGUI status = UiComponents.CreateLabel(row, "Status", BuildRowStatus(display), PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineRight, 13, RowStatusColor(display));
			status.fontStyle = display.IsNearestPending ? FontStyles.Bold : FontStyles.Normal;
			UiComponents.Layout(status.gameObject, minWidth: 82f, preferredWidth: 92f, flexibleWidth: 0f,
				minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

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

		private static string BuildRowMeta(CycleTaskDisplay display)
		{
			if (!display.IsPending)
				return "目标 T" + display.TargetCycle + (display.Task.IsSnoozed ? " · 已延迟 " + display.Task.SnoozeCount + " 次" : "");
			if (display.IsOverdue)
				return "目标 T" + display.TargetCycle + " · 已到期";
			int percent = Mathf.RoundToInt(Mathf.Clamp01(display.Ratio) * 100f);
			return "目标 T" + display.TargetCycle + " · 剩 " + display.Remaining + " 周期 · " + percent + "%";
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

	}
}
