using System;
using System.Collections.Generic;
using System.Globalization;
using OniPlus.UI;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.CycleCountdown
{
	internal sealed partial class CycleCountdownSettingsScreen
	{
		private const float TaskRowHeight = 68f;
		private static readonly Color ErrorColor = new Color(1f, 0.46f, 0.42f, 1f);
		private static readonly Color NoticeColor = new Color(1f, 0.78f, 0.32f, 1f);
		private static readonly Color RowBackColor = new Color(0.13f, 0.17f, 0.23f, 0.94f);
		private static readonly Color EditingRowBackColor = new Color(0.24f, 0.25f, 0.16f, 0.98f);
		private static readonly Color BadgeTextColor = Color.white;

		private void BuildContent()
		{
			BuildHeader();
			BuildTemplateToolbar();
			BuildTemplateSwitchRow();
			templateNameInput = UiComponents.CreateSearchField(rootRect, "TemplateNameInput", string.Empty,
				"新模板名称（另存为 / 新建空白时使用）", "输入新模板名称", null, null, null,
				OnAnyInputFocus, OnAnyInputDeselect);
				UiComponents.Layout(templateNameInput, minWidth: 220f, preferredWidth: 420f, flexibleWidth: 1f,
				minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			BuildColumns();
			BuildFooter();
			RefreshAll();
		}

		private void BuildTemplateSwitchRow()
		{
			RectTransform row = UiComponents.CreateRect(rootRect, "TemplateSwitchRow");
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(), 4f, UiComponents.AlignMiddleLeft, false, false, true, true);

			TextMeshProUGUI caption = UiComponents.CreateLabel(row, "EnabledCaption", "顶部启用：", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 12, UiComponents.SubTextColor);
			UiComponents.Layout(caption.gameObject, minWidth: 68f, preferredWidth: 68f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			templateChipsContainer = UiComponents.CreateRect(row, "TemplateChips");
			UiComponents.Layout(templateChipsContainer.gameObject, minWidth: 180f, flexibleWidth: 1f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(templateChipsContainer.gameObject, new RectOffset(), 4f, UiComponents.AlignMiddleLeft, false, false, true, true);

			Button resetCurrent = UiComponents.CreateButton(row, "ResetCurrentProgress", "重置当前",
				"只重置当前编辑模板：保留任务清单与临时任务，清除完成/跳过状态与延迟", ResetCurrentTemplateProgress,
				true, false, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(resetCurrent.gameObject, minWidth: 70f, preferredWidth: 78f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			Button resetAll = UiComponents.CreateButton(row, "ResetAllEnabledProgress", "重置全部启用",
				"重置全部已启用模板：保留各模板任务清单与临时任务，清除完成/跳过状态与延迟", ResetAllEnabledProgress,
				true, false, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(resetAll.gameObject, minWidth: 88f, preferredWidth: 96f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
		}

		private void BuildHeader()
		{
			RectTransform header = UiComponents.CreateRect(rootRect, "Header");
			UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: 38f, preferredHeight: 38f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(header.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);

			TextMeshProUGUI title = UiComponents.CreateLabel(header, "Title", "周期任务设定", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 22);
			title.fontStyle = FontStyles.Bold;
			UiComponents.Layout(title.gameObject, minWidth: 140f, flexibleWidth: 1f, minHeight: 36f, preferredHeight: 36f, flexibleHeight: 0f);

			hudToggleButton = UiComponents.CreateButton(header, "HudToggleButton", "HUD：开", "切换顶部倒计时 HUD 显隐",
				ToggleHud, false, false, TextAlignmentOptions.Midline, 14);
			UiComponents.Layout(hudToggleButton.gameObject, minWidth: 86f, preferredWidth: 96f, flexibleWidth: 0f,
				minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			hudRefreshButton = UiComponents.CreateButton(header, "HudRefreshButton", "刷新HUD",
				"强制销毁并重建顶部倒计时 HUD（保留任务进度与已处理提醒）", RefreshHudManually,
				false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(hudRefreshButton.gameObject, minWidth: 78f, preferredWidth: 86f, flexibleWidth: 0f,
				minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button close = UiComponents.CreateButton(header, "CloseSettings", "×", "关闭设定（ESC）",
				() => CloseScreen(true), false, false, TextAlignmentOptions.Midline, 20);
			UiComponents.Layout(close.gameObject, minWidth: 42f, preferredWidth: 44f, flexibleWidth: 0f,
				minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
		}

		private void BuildTemplateToolbar()
		{
			RectTransform bar = UiComponents.CreateRect(rootRect, "TemplateToolbar");
			UiComponents.Layout(bar.gameObject, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(bar.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			prevTemplateButton = UiComponents.CreateButton(bar, "PrevTemplate", "←", "上一套模板", () => CycleTemplate(-1),
				false, false, TextAlignmentOptions.Midline, 16);
			UiComponents.Layout(prevTemplateButton.gameObject, minWidth: 34f, preferredWidth: 36f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			templateLabel = UiComponents.CreateLabel(bar, "TemplateLabel", "模板", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 15, Color.white);
			templateLabel.fontStyle = FontStyles.Bold;
			UiComponents.Layout(templateLabel.gameObject, minWidth: 120f, preferredWidth: 190f, flexibleWidth: 1f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			nextTemplateButton = UiComponents.CreateButton(bar, "NextTemplate", "→", "下一套模板", () => CycleTemplate(1),
				false, false, TextAlignmentOptions.Midline, 16);
			UiComponents.Layout(nextTemplateButton.gameObject, minWidth: 34f, preferredWidth: 36f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			Button save = UiComponents.CreateButton(bar, "SaveTemplate", "保存模板", "保存当前任务清单到当前模板",
				SaveCurrentToTemplate, false, false, TextAlignmentOptions.Midline, 13, 5f);
			UiComponents.Layout(save.gameObject, minWidth: 88f, preferredWidth: 96f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			Button saveAs = UiComponents.CreateButton(bar, "SaveAsTemplate", "另存为", "以输入框名称另存并切换到新模板",
				SaveAsNewTemplate, false, false, TextAlignmentOptions.Midline, 13, 5f);
			UiComponents.Layout(saveAs.gameObject, minWidth: 72f, preferredWidth: 80f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			Button blank = UiComponents.CreateButton(bar, "BlankTemplate", "新建空白", "以输入框名称新建空白模板",
				CreateBlankTemplate, false, false, TextAlignmentOptions.Midline, 13, 5f);
			UiComponents.Layout(blank.gameObject, minWidth: 86f, preferredWidth: 94f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			Button delete = UiComponents.CreateButton(bar, "DeleteTemplate", "删除模板", "删除当前模板并切换到剩余模板",
				DeleteActiveTemplate, true, false, TextAlignmentOptions.Midline, 13, 5f);
			UiComponents.Layout(delete.gameObject, minWidth: 78f, preferredWidth: 84f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
		}

		private void BuildColumns()
		{
			RectTransform columns = UiComponents.CreateRect(rootRect, "Columns");
			UiComponents.Layout(columns.gameObject, flexibleWidth: 1f, minHeight: 250f, preferredHeight: 400f, flexibleHeight: 1f);
				UiComponents.AddHorizontal(columns.gameObject, new RectOffset(), 8f, UiComponents.AlignUpperLeft, false, true, true, true);

			RectTransform listColumn = UiComponents.CreateRect(columns, "TaskListColumn");
				UiComponents.Layout(listColumn.gameObject, minWidth: 360f, preferredWidth: 430f, flexibleWidth: 1f,
				minHeight: 240f, preferredHeight: 390f, flexibleHeight: 1f);
				UiComponents.AddVertical(listColumn.gameObject, new RectOffset(), 5f, UiComponents.AlignUpperCenter, true, false, true, true);

			listHeadingLabel = UiComponents.CreateLabel(listColumn, "ListHeading", "任务列表", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 15, UiComponents.SubTextColor);
			UiComponents.Layout(listHeadingLabel.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

			RectTransform scrollRoot = UiComponents.CreateScrollView(listColumn, "TaskListScroll", new RectOffset(5, 5, 5, 5), 5f, out listContent);
			UiComponents.Layout(scrollRoot.gameObject, flexibleWidth: 1f, minHeight: 190f, preferredHeight: 340f, flexibleHeight: 1f);
			listScroll = scrollRoot.GetComponent<ScrollRect>();
			try { listScroll.verticalNormalizedPosition = 1f; } catch { }

			RectTransform formColumn = UiComponents.CreateRect(columns, "FormColumn");
				UiComponents.Layout(formColumn.gameObject, minWidth: 300f, preferredWidth: 340f, flexibleWidth: 0.9f,
				minHeight: 240f, preferredHeight: 390f, flexibleHeight: 1f);
			Image formBackground = formColumn.gameObject.AddComponent<Image>();
			formBackground.sprite = PUITuning.Images.BoxBorder;
			formBackground.type = Image.Type.Sliced;
			formBackground.color = UiComponents.ScrollBackColor;
			formBackground.raycastTarget = false;
				UiComponents.AddVertical(formColumn.gameObject, new RectOffset(6, 6, 6, 6), 5f, UiComponents.AlignUpperCenter, true, false, true, true);

			formModeLabel = UiComponents.CreateLabel(formColumn, "FormModeLabel", "新增任务", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 16, Color.white);
			formModeLabel.fontStyle = FontStyles.Bold;
			UiComponents.Layout(formModeLabel.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

			targetInput = UiComponents.CreateSearchField(formColumn, "TargetCycleInput", string.Empty,
				"目标周期（正整数，必填）", "输入正整数目标周期，例如 30", null, null, null,
				OnAnyInputFocus, OnAnyInputDeselect);

			BuildCategoryRow(formColumn);
			BuildCustomCategoryRow(formColumn);

			titleInput = UiComponents.CreateSearchField(formColumn, "TaskTitleInput", string.Empty,
				"任务名称（必填）", "输入任务名称", null, null, _ => SubmitForm(),
				OnAnyInputFocus, OnAnyInputDeselect);
			noteInput = UiComponents.CreateSearchField(formColumn, "TaskNoteInput", string.Empty,
				"备注（可选）", "输入可选备注", null, null, _ => SubmitForm(),
				OnAnyInputFocus, OnAnyInputDeselect);

			RectTransform buttons = UiComponents.CreateRect(formColumn, "FormButtons");
			UiComponents.Layout(buttons.gameObject, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(buttons.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			submitButton = UiComponents.CreateButton(buttons, "SubmitTask", "新增任务", "提交任务表单",
				SubmitForm, false, true, TextAlignmentOptions.Midline, 14);
			UiComponents.Layout(submitButton.gameObject, minWidth: 110f, preferredWidth: 180f, flexibleWidth: 1f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			cancelEditButton = UiComponents.CreateButton(buttons, "CancelEdit", "取消编辑", "退出编辑并清空表单",
				CancelEdit, true, false, TextAlignmentOptions.Midline, 13, 4f);
			UiComponents.Layout(cancelEditButton.gameObject, minWidth: 76f, preferredWidth: 86f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
		}

		private void BuildCategoryRow(Transform parent)
		{
			RectTransform row = UiComponents.CreateRect(parent, "CategoryRow");
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			Button prev = UiComponents.CreateButton(row, "PrevCategory", "◀", "上一分类", () => CycleFormCategory(-1),
				false, false, TextAlignmentOptions.Midline, 14);
			UiComponents.Layout(prev.gameObject, minWidth: 34f, preferredWidth: 36f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			RectTransform badge = UiComponents.CreateRect(row, "CurrentCategoryBadge");
			formCategoryBadge = badge.gameObject.AddComponent<Image>();
			formCategoryBadge.sprite = PUITuning.Images.BoxBorder;
			formCategoryBadge.type = Image.Type.Sliced;
			formCategoryBadge.color = new Color(0.58f, 0.64f, 0.72f, 0.96f);
			formCategoryBadge.raycastTarget = false;
			UiComponents.Layout(badge.gameObject, minWidth: 120f, preferredWidth: 240f, flexibleWidth: 1f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			formCategoryLabel = UiComponents.CreateText(badge, "Label", "分类", PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 14, BadgeTextColor);
			formCategoryLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(formCategoryLabel.rectTransform, 8f, 1f, 8f, 1f);

			Button next = UiComponents.CreateButton(row, "NextCategory", "▶", "下一分类", () => CycleFormCategory(1),
				false, false, TextAlignmentOptions.Midline, 14);
			UiComponents.Layout(next.gameObject, minWidth: 34f, preferredWidth: 36f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
		}

		private void BuildCustomCategoryRow(Transform parent)
		{
			RectTransform row = UiComponents.CreateRect(parent, "CustomCategoryRow");
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			customCategoryInput = UiComponents.CreateSearchField(row, "CustomCategoryInput", string.Empty,
				"新自定义分类名", "输入自定义分类名后点击添加", null, null, _ => AddCustomCategoryFromForm(),
				OnAnyInputFocus, OnAnyInputDeselect);
			UiComponents.Layout(customCategoryInput, minWidth: 150f, preferredWidth: 230f, flexibleWidth: 1f,
				minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button add = UiComponents.CreateButton(row, "AddCategory", "添加", "添加自定义分类并选中",
				AddCustomCategoryFromForm, false, false, TextAlignmentOptions.Midline, 13, 4f);
			UiComponents.Layout(add.gameObject, minWidth: 58f, preferredWidth: 64f, flexibleWidth: 0f,
				minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
		}

		private void BuildFooter()
		{
			statusLabel = UiComponents.CreateLabel(rootRect, "StatusLabel", string.Empty, PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 14, UiComponents.SubTextColor);
			UiComponents.Layout(statusLabel.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			footerLabel = UiComponents.CreateLabel(rootRect, "FooterLabel",
					"左键点击打开设定/到期处理，左键拖动调整位置；悬停展开，移开 0.5 秒收起。数据保存在 OniPlus/cycle-tasks.json。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 12, UiComponents.SubTextColor);
			UiComponents.Layout(footerLabel.gameObject, flexibleWidth: 1f, minHeight: 18f, preferredHeight: 18f, flexibleHeight: 0f);
		}

		private void RefreshAll()
		{
			if (cleanedUp || store == null || store.Config == null || rootRect == null)
				return;
			float scrollPosition = 1f;
			if (listScroll != null)
			{
				try { scrollPosition = Mathf.Clamp01(listScroll.verticalNormalizedPosition); } catch { }
			}
			RefreshHeader();
			RefreshTemplateChips();
			RefreshTaskList();
			RefreshFormCategory();
			RefreshFormMode();
			RefreshStatus();
			UiComponents.FinalizeLayout(rootRect, listContent);
			if (listScroll != null)
			{
				try { listScroll.verticalNormalizedPosition = scrollPosition; } catch { }
			}
		}

		private void RefreshHeader()
		{
			if (store == null || store.Config == null)
				return;
			CycleTemplate active = store.Config.ActiveTemplate;
			int taskCount = store.Config.ActiveTasks != null ? store.Config.ActiveTasks.Count : 0;
			int enabledCount = 0;
			if (store.Config.Templates != null)
			{
				for (int i = 0; i < store.Config.Templates.Count; i++)
				{
					if (store.Config.IsTemplateEnabled(store.Config.Templates[i].Id))
						enabledCount++;
				}
			}
			if (templateLabel != null)
				templateLabel.text = (active != null ? "选中编辑：" + active.Name + "（" + taskCount + " 条）" : "未选择模板")
					+ " · 已启用 " + enabledCount + " 个模板";
			if (listHeadingLabel != null)
				listHeadingLabel.text = "任务列表（" + taskCount + " 条，按目标周期升序）";
			SetButtonLabel(hudToggleButton, store.Config.HudVisible ? "HUD：开" : "HUD：关");
			StyleHudToggleButton(store.Config.HudVisible);
			bool multipleTemplates = store.Config.Templates != null && store.Config.Templates.Count > 1;
			if (prevTemplateButton != null)
				prevTemplateButton.interactable = multipleTemplates;
			if (nextTemplateButton != null)
				nextTemplateButton.interactable = multipleTemplates;
		}

		private void RefreshTemplateChips()
		{
			if (templateChipsContainer == null || store == null || store.Config == null)
				return;
			CycleCountdownUiSupport.DestroyChildren(templateChipsContainer);
			List<CycleTemplate> templates = store.Config.Templates;
			if (templates == null)
				return;
			for (int i = 0; i < templates.Count; i++)
			{
				CycleTemplate template = templates[i];
				if (template == null || string.IsNullOrEmpty(template.Id))
					continue;
				string templateId = template.Id;
				bool enabled = store.Config.IsTemplateEnabled(templateId);
				bool editing = string.Equals(templateId, store.Config.ActiveTemplateId, StringComparison.Ordinal);
				string label = (editing ? "▶" : string.Empty) + (enabled ? "[✓] " : "[ ] ") + template.Name;
				string tip = (enabled ? "顶部已启用，点击停用（保留任务与进度）" : "顶部未启用，点击启用")
					+ "｜" + (editing ? "当前选中编辑" : "当前未选中编辑，可在 ←/→ 或下方切换");
				Button chip = UiComponents.CreateButton(templateChipsContainer, "TemplateChip_" + templateId, label, tip,
					() => ToggleTemplateEnabled(templateId), false, false, TextAlignmentOptions.Midline, 12, 4f);
				float preferredWidth = Mathf.Clamp(52f + template.Name.Length * 12f, 72f, 160f);
				UiComponents.Layout(chip.gameObject, minWidth: 64f, preferredWidth: preferredWidth, flexibleWidth: 0f,
					minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
				if (enabled)
					UiComponents.SetButtonGold(chip);
			}
		}

		private void StyleHudToggleButton(bool visible)
		{
			if (hudToggleButton == null)
				return;
			if (visible)
			{
				UiComponents.SetButtonGold(hudToggleButton);
				return;
			}
			ResetHudToggleButtonStyle();
		}

		private void ResetHudToggleButtonStyle()
		{
			if (hudToggleButton == null)
				return;
			Color normal = PUITuning.Colors.ButtonBlueStyle.inactiveColor;
			ColorBlock colors = hudToggleButton.colors;
			colors.normalColor = normal;
			colors.highlightedColor = PUITuning.Colors.ButtonBlueStyle.hoverColor;
			colors.pressedColor = PUITuning.Colors.ButtonBlueStyle.activeColor;
			colors.selectedColor = normal;
			hudToggleButton.colors = colors;
			Image image = hudToggleButton.GetComponent<Image>();
			if (image != null)
				image.color = normal;
		}

		private static void SetButtonLabel(Button button, string text)
		{
			if (button == null)
				return;
			Transform labelTransform = button.transform.Find("Label");
			TextMeshProUGUI label = labelTransform != null
				? labelTransform.GetComponent<TextMeshProUGUI>()
				: button.GetComponentInChildren<TextMeshProUGUI>(true);
			if (label != null)
				label.text = text ?? string.Empty;
		}

		private void RefreshTaskList()
		{
			if (listContent == null || store == null || store.Config == null)
				return;
			CycleCountdownUiSupport.DestroyChildren(listContent);
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(store.Config.ActiveTasks, lastDisplayCycle);
			if (board == null || board.Tasks.Count == 0)
			{
				TextMeshProUGUI empty = UiComponents.CreateWrappedLabel(listContent, "EmptyTaskList",
					"当前模板暂无任务。在右侧填写目标周期与任务名称即可新增。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 14, UiComponents.SubTextColor);
				UiComponents.Layout(empty.gameObject, flexibleWidth: 1f, minHeight: 80f, preferredHeight: 80f, flexibleHeight: 0f);
				return;
			}
			for (int i = 0; i < board.Tasks.Count; i++)
			{
				CycleTaskDisplay display = board.Tasks[i];
				if (display != null && display.Task != null)
					BuildTaskRow(display);
			}
		}

		private void BuildTaskRow(CycleTaskDisplay display)
		{
			CycleTaskItem task = display.Task;
			string taskId = task.Id;
			CycleCategory category = store.Config.FindCategory(task.CategoryId);
			bool editing = string.Equals(editingTaskId, taskId, StringComparison.Ordinal);
			bool pending = display.IsPending;

			RectTransform row = UiComponents.CreateRect(listContent, "TaskRow_" + taskId);
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: TaskRowHeight, preferredHeight: TaskRowHeight, flexibleHeight: 0f);
			Image rowBackground = row.gameObject.AddComponent<Image>();
			rowBackground.sprite = PUITuning.Images.BoxBorder;
			rowBackground.type = Image.Type.Sliced;
			rowBackground.color = editing ? EditingRowBackColor : RowBackColor;
			rowBackground.raycastTarget = false;
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(7, 7, 5, 5), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform colorBar = UiComponents.CreateRect(row, "ColorBar");
			Image barImage = colorBar.gameObject.AddComponent<Image>();
			barImage.raycastTarget = false;
			barImage.color = pending
				? CycleCountdownUiSupport.ToColor(display.IsOverdue
					? CycleTaskCalculator.OverduePulseColor(Time.unscaledTime)
					: display.Color)
				: new Color(0.48f, 0.54f, 0.62f, 0.85f);
			UiComponents.Layout(colorBar.gameObject, minWidth: 5f, preferredWidth: 5f, flexibleWidth: 0f,
				minHeight: TaskRowHeight - 12f, preferredHeight: TaskRowHeight - 12f, flexibleHeight: 0f);

			RectTransform info = UiComponents.CreateRect(row, "Info");
			UiComponents.Layout(info.gameObject, minWidth: 120f, flexibleWidth: 1f, minHeight: TaskRowHeight - 12f,
				preferredHeight: TaskRowHeight - 12f, flexibleHeight: 0f);
			UiComponents.AddVertical(info.gameObject, new RectOffset(), 2f, UiComponents.AlignMiddleLeft, true, false, true, true);

			RectTransform topLine = UiComponents.CreateRect(info, "TitleRow");
			UiComponents.Layout(topLine.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(topLine.gameObject, new RectOffset(), 5f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform badge = UiComponents.CreateRect(topLine, "CategoryBadge");
			Image badgeBackground = badge.gameObject.AddComponent<Image>();
			badgeBackground.sprite = PUITuning.Images.BoxBorder;
			badgeBackground.type = Image.Type.Sliced;
			badgeBackground.color = category != null
				? CycleCountdownUiSupport.ToColor(category.Rgb, 0.96f)
				: new Color(0.58f, 0.64f, 0.72f, 0.96f);
			badgeBackground.raycastTarget = false;
			UiComponents.Layout(badge.gameObject, minWidth: 58f, preferredWidth: 64f, flexibleWidth: 0f,
				minHeight: 22f, preferredHeight: 22f, flexibleHeight: 0f);
			TextMeshProUGUI badgeLabel = UiComponents.CreateText(badge, "Label", category != null ? category.ShortLabel : "未分类",
				PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 12, BadgeTextColor);
			badgeLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(badgeLabel.rectTransform, 4f, 0f, 4f, 0f);

			TextMeshProUGUI title = UiComponents.CreateLabel(topLine, "Title", task.Title, PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 15, editing ? new Color(1f, 0.91f, 0.58f, 1f) : Color.white);
			title.fontStyle = FontStyles.Bold;
			UiComponents.Layout(title.gameObject, minWidth: 80f, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);

			string state = task.Status == CycleTaskStatus.Completed ? "已完成"
				: task.Status == CycleTaskStatus.Skipped ? "已跳过" : "待办";
			string meta = BuildRowMeta(display, state);
			TextMeshProUGUI metaLabel = UiComponents.CreateLabel(info, "Meta", meta, PUITuning.Fonts.TextLightStyle,
				TextAlignmentOptions.MidlineLeft, 12, pending ? (display.IsOverdue ? ErrorColor : UiComponents.SubTextColor)
					: new Color(0.55f, 0.63f, 0.72f, 1f));
			UiComponents.Layout(metaLabel.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			RectTransform actions = UiComponents.CreateRect(row, "Actions");
			UiComponents.Layout(actions.gameObject, minWidth: 188f, preferredWidth: 188f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(actions.gameObject, new RectOffset(), 4f, UiComponents.AlignMiddleRight, false, false, true, true);

			Button edit = UiComponents.CreateButton(actions, "Edit", "编辑", "把任务载入右侧表单", () => BeginEdit(taskId),
				editing, editing, TextAlignmentOptions.Midline, 12, 3f);
			UiComponents.Layout(edit.gameObject, minWidth: 44f, preferredWidth: 44f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			if (pending)
			{
				Button complete = UiComponents.CreateButton(actions, "Complete", "完成", "提前标记为已完成",
					() => HandleTaskStatus(taskId, CycleTaskStatus.Completed), false, true, TextAlignmentOptions.Midline, 12, 3f);
				UiComponents.Layout(complete.gameObject, minWidth: 44f, preferredWidth: 44f, flexibleWidth: 0f,
					minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

				Button skip = UiComponents.CreateButton(actions, "Skip", "跳过", "标记为已跳过",
					() => HandleTaskStatus(taskId, CycleTaskStatus.Skipped), true, false, TextAlignmentOptions.Midline, 12, 3f);
				UiComponents.Layout(skip.gameObject, minWidth: 44f, preferredWidth: 44f, flexibleWidth: 0f,
					minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			}
			else
			{
				Button restore = UiComponents.CreateButton(actions, "Restore", "恢复", "恢复为待办",
					() => HandleTaskStatus(taskId, CycleTaskStatus.Pending), false, false, TextAlignmentOptions.Midline, 12, 3f);
				UiComponents.Layout(restore.gameObject, minWidth: 48f, preferredWidth: 48f, flexibleWidth: 0f,
					minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			}

			Button remove = UiComponents.CreateButton(actions, "Delete", "删除", "删除该任务", () => DeleteTask(taskId),
				true, false, TextAlignmentOptions.Midline, 12, 3f);
			UiComponents.Layout(remove.gameObject, minWidth: 44f, preferredWidth: 44f, flexibleWidth: 0f,
				minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			UiComponents.AddTooltip(row.gameObject, BuildRowTooltip(display, state));
		}

		private static string BuildRowMeta(CycleTaskDisplay display, string state)
		{
			CycleTaskItem task = display.Task;
			if (task != null && task.Status == CycleTaskStatus.Completed)
				return CycleTaskCalculator.BuildCompletedSummary(task);
			if (!display.IsPending)
				return "目标 " + display.TargetCycle + " 周期 · " + state;
			string remain;
			if (display.IsOverdue)
				remain = "已到期（超出 " + Math.Abs(display.Remaining) + " 周期）";
			else
				remain = "剩 " + display.Remaining + " 周期 · "
					+ Math.Round(display.Ratio * 100f).ToString(CultureInfo.InvariantCulture) + "% · 跨度 " + display.Span;
			string meta = "目标 " + display.TargetCycle + " 周期 · " + state + " · " + remain;
			if (task.SnoozeCount > 0)
				meta += " · 延迟 " + task.SnoozeCount + " 次";
			if (!string.IsNullOrEmpty(task.Note))
				meta += " · 备注：" + task.Note;
			return meta;
		}

		private static string BuildRowTooltip(CycleTaskDisplay display, string state)
		{
			CycleTaskItem task = display.Task;
			string tip = task.Title + "\n状态：" + state + "｜目标第 " + display.TargetCycle + " 周期｜跨度 "
				+ display.Span + "（起 " + display.SpanStartCycle + "）｜剩余 " + display.Remaining
				+ "｜比例 " + display.Ratio.ToString("0.00", CultureInfo.InvariantCulture);
			tip += "\n色阶：" + ZoneLabel(display.Zone);
			if (task.Status == CycleTaskStatus.Completed)
				tip += "\n复盘：" + CycleTaskCalculator.BuildCompletedSummary(task);
			if (task.SnoozeCount > 0)
				tip += "｜已延迟 " + task.SnoozeCount + " 次";
			if (!string.IsNullOrEmpty(task.Note))
				tip += "\n备注：" + task.Note;
			return tip;
		}

		private static string ZoneLabel(CycleColorZone zone)
		{
			switch (zone)
			{
				case CycleColorZone.Safe: return "安全青绿区";
				case CycleColorZone.Warning: return "警示黄橙区";
				case CycleColorZone.Urgent: return "紧急红橙区";
				case CycleColorZone.Overdue: return "已到期红闪区";
				default: return "无待办中性色";
			}
		}

		private void RefreshFormCategory()
		{
			if (store == null || store.Config == null)
				return;
			CycleCategory category = store.Config.FindCategory(formCategoryId);
			if (category == null)
			{
				formCategoryId = ResolveDefaultCategoryId();
				category = store.Config.FindCategory(formCategoryId);
			}
			if (formCategoryLabel != null)
			{
				string text = category != null ? category.Label + (category.BuiltIn ? " · 内置" : " · 自定义") : "未选择分类";
				formCategoryLabel.text = text;
			}
			if (formCategoryBadge != null)
			{
				formCategoryBadge.color = category != null
					? CycleCountdownUiSupport.ToColor(category.Rgb, 0.96f)
					: new Color(0.58f, 0.64f, 0.72f, 0.96f);
			}
		}

		private void RefreshFormMode()
		{
			bool editing = !string.IsNullOrEmpty(editingTaskId);
			if (formModeLabel != null)
				formModeLabel.text = editing ? "编辑任务" : "新增任务";
			SetButtonLabel(submitButton, editing ? "保存修改" : "新增任务");
			if (cancelEditButton != null)
				cancelEditButton.gameObject.SetActive(editing);
		}

		private void RefreshStatus()
		{
			if (statusLabel == null)
				return;
			string text = string.Empty;
			Color color = UiComponents.SubTextColor;
			if (!string.IsNullOrEmpty(loadNotice))
			{
				text = loadNotice;
				color = NoticeColor;
			}
			if (!string.IsNullOrEmpty(statusMessage))
			{
				text = string.IsNullOrEmpty(text) ? statusMessage : text + "  |  " + statusMessage;
				color = statusIsError ? ErrorColor : UiComponents.SubTextColor;
			}
			statusLabel.text = text;
			statusLabel.color = color;
		}
	}
}
