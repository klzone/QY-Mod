using System;
using System.Collections.Generic;
using OniPlus.UI;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Modal overdue reminder dialog. Lists every overdue pending task in one window
	/// (no stacked popups) and offers Complete, Skip and Snooze +5 per task. It never
	/// unpauses the colony automatically; resuming the simulation stays with the player.
	/// </summary>
	internal sealed class CycleCountdownDecisionDialog : KScreen
	{
		private const float ScreenSortKey = 320f;
		private const int RootPadding = 10;
		private const float RowHeight = 76f;
		private const float WindowWidthFactor = 0.50f;
		private const float WindowMinWidth = 600f;
		private const float WindowMaxWidth = 720f;
		private const float WindowMinHeight = 300f;
		private const float WindowMaxHeight = 600f;
		private const float ButtonsWidth = 210f;

		private static readonly Color RowBackColor = new Color(0.16f, 0.08f, 0.09f, 0.94f);
		private static readonly Color BorderColor = new Color(0.95f, 0.36f, 0.28f, 0.95f);
		private static readonly Color BadgeTextColor = new Color(0.04f, 0.06f, 0.09f, 1f);
		private static readonly Color ErrorColor = new Color(1f, 0.46f, 0.42f, 1f);
		private static readonly Color HintColor = new Color(0.86f, 0.90f, 0.94f, 1f);

		private enum DecisionAction
		{
			Complete,
			Skip,
			Snooze
		}

		private static CycleCountdownDecisionDialog Instance;

		private RectTransform rootRect;
		private RectTransform listContent;
		private ScrollRect listScroll;
		private TextMeshProUGUI headerLabel;
		private TextMeshProUGUI errorLabel;
		private CycleCountdownHud hud;
		private CycleTaskStore store;
		private bool previousCameraControlDisabled;
		private bool cleanedUp;
		private bool isOpen;
		private bool hudNotified;
		private string lastError = string.Empty;

		internal static bool IsOpen => IsRuntimeOpen(Instance);

		internal static void RebindHud(CycleCountdownHud hud)
		{
			CycleCountdownDecisionDialog dialog = Instance;
			if (dialog == null || dialog.cleanedUp)
				return;
			dialog.hud = hud;
		}

		private static bool IsRuntimeOpen(CycleCountdownDecisionDialog dialog)
		{
			if (ReferenceEquals(dialog, null) || dialog == null)
				return false;
			try
			{
				bool activeInHierarchy = dialog.gameObject != null && dialog.gameObject.activeInHierarchy;
				bool screenActive = dialog.IsActive();
				return CycleCountdownRuntimeSafety.IsScreenOpen(
					true, dialog.isOpen, dialog.cleanedUp, activeInHierarchy, screenActive);
			}
			catch
			{
				return false;
			}
		}

		private static void ReleaseStaleInstance(CycleCountdownDecisionDialog dialog)
		{
			if (ReferenceEquals(Instance, dialog))
				Instance = null;
			if (ReferenceEquals(dialog, null))
				return;
			try
			{
				dialog.isOpen = false;
				if (dialog != null)
					dialog.CleanupInternal();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision stale cleanup warning: " + ex.Message);
			}
			try
			{
				if (dialog != null && dialog.gameObject != null)
					UnityEngine.Object.Destroy(dialog.gameObject);
			}
			catch
			{
				// Best-effort cleanup of a stale decision dialog.
			}
			try
			{
				if (dialog != null)
					dialog.NotifyHudClosed();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision stale notify warning: " + ex.Message);
			}
		}

		public override float GetSortKey()
		{
			return ScreenSortKey;
		}

		public override bool IsModal()
		{
			return true;
		}

		internal static bool Open(CycleCountdownHud hud, CycleTaskStore store, CycleReminderPlanner planner)
		{
			GameObject root = null;
			CycleCountdownDecisionDialog dialog = null;
			try
			{
				if (hud == null || store == null || Game.Instance == null)
					return false;
				CycleCountdownDecisionDialog existing = Instance;
				if (existing != null)
				{
					if (IsRuntimeOpen(existing))
						return false;
					ReleaseStaleInstance(existing);
				}
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return false;
				hud.RefreshBoardNow();
				List<CycleTemplateTaskDisplay> overdue = CollectOverdue(store.Config, hud.CurrentDisplayCycle);
				if (overdue.Count == 0)
					return false;

				root = new GameObject("OniPlusCycleCountdownDecision", typeof(RectTransform));
				int uiLayer = UiComponents.GetUiLayer();
				if (uiLayer >= 0)
					root.layer = uiLayer;
				root.transform.SetParent(manager.ssOverlayCanvas.transform, false);
				RectTransform rect = root.GetComponent<RectTransform>();
				rect.localScale = Vector3.one;
				rect.anchorMin = new Vector2(0.5f, 0.5f);
				rect.anchorMax = new Vector2(0.5f, 0.5f);
				rect.pivot = new Vector2(0.5f, 0.5f);
				rect.anchoredPosition = Vector2.zero;
				RectTransform canvasRect = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				float canvasWidth = canvasRect != null && canvasRect.rect.width > 1f ? canvasRect.rect.width : 1920f;
				float canvasHeight = canvasRect != null && canvasRect.rect.height > 1f ? canvasRect.rect.height : 1080f;
				float width = Mathf.Clamp(canvasWidth * WindowWidthFactor, WindowMinWidth, WindowMaxWidth);
				float height = Mathf.Clamp(140f + overdue.Count * RowHeight, WindowMinHeight,
					Mathf.Min(WindowMaxHeight, Mathf.Max(WindowMinHeight, canvasHeight - 80f)));
				rect.sizeDelta = new Vector2(width, height);
				root.AddComponent<GraphicRaycaster>();
				Image background = root.AddComponent<Image>();
				background.sprite = PUITuning.Images.BoxBorder;
				background.type = Image.Type.Sliced;
				background.color = UiComponents.WindowBackColor;
				background.raycastTarget = true;
				Outline outline = root.AddComponent<Outline>();
				outline.effectColor = BorderColor;
				outline.effectDistance = new Vector2(2f, -2f);
				outline.useGraphicAlpha = true;
				UiComponents.AddVertical(root, new RectOffset(RootPadding, RootPadding, RootPadding, RootPadding), 6f,
					UiComponents.AlignUpperCenter, true, false, true, true);
				root.transform.SetAsLastSibling();

				dialog = root.AddComponent<CycleCountdownDecisionDialog>();
				dialog.rootRect = rect;
				dialog.hud = hud;
				dialog.store = store;
				dialog.BuildChrome();
				dialog.RebuildRows(overdue);
				Instance = dialog;
				dialog.Activate();
				dialog.isOpen = true;
				Debug.Log("[OniPlus] CycleCountdown overdue decision dialog opened for " + overdue.Count + " task(s).");
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] CycleCountdown decision dialog open failed: " + ex);
				if (ReferenceEquals(Instance, dialog))
					Instance = null;
				if (dialog != null)
				{
					dialog.isOpen = false;
					dialog.cleanedUp = true;
				}
				if (root != null)
				{
					try { UnityEngine.Object.Destroy(root); } catch { }
				}
				Instance = null;
				return false;
			}
		}

		private static List<CycleTemplateTaskDisplay> CollectOverdue(CycleTaskConfig config, int displayCycle)
		{
			return CycleTaskCalculator.CollectOverdueTemplateTasks(config, displayCycle);
		}

		private void BuildChrome()
		{
			RectTransform header = UiComponents.CreateRect(rootRect, "Header");
				UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
				UiComponents.AddHorizontal(header.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			headerLabel = UiComponents.CreateLabel(header, "Title", "到期任务提醒", PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 20, ErrorColor);
			headerLabel.fontStyle = FontStyles.Bold;
				UiComponents.Layout(headerLabel.gameObject, flexibleWidth: 1f, minWidth: 120f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);

			Button close = UiComponents.CreateButton(header, "CloseDecision", "×", "关闭提醒（不会自动继续游戏）", CloseScreen, false, false,
					TextAlignmentOptions.Midline, 18);
				UiComponents.Layout(close.gameObject, minWidth: 38f, preferredWidth: 40f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			TextMeshProUGUI hintLabel = UiComponents.CreateLabel(rootRect, "Hint",
					"游戏已自动暂停。逐条处理到期任务，全部处理完后窗口关闭，继续游戏由你决定。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 12, HintColor);
				UiComponents.Layout(hintLabel.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

				RectTransform scrollRoot = UiComponents.CreateScrollView(rootRect, "OverdueScroll", new RectOffset(4, 4, 4, 4), 4f, out listContent);
				UiComponents.Layout(scrollRoot.gameObject, flexibleWidth: 1f, minWidth: 280f, minHeight: 84f, preferredHeight: 200f, flexibleHeight: 1f);
			listScroll = scrollRoot.GetComponent<ScrollRect>();

			errorLabel = UiComponents.CreateLabel(rootRect, "Error", string.Empty, PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 12, ErrorColor);
				UiComponents.Layout(errorLabel.gameObject, flexibleWidth: 1f, minHeight: 18f, preferredHeight: 18f, flexibleHeight: 0f);

			TextMeshProUGUI footerLabel = UiComponents.CreateLabel(rootRect, "Footer",
				"关闭后未处理任务会保持红闪，点击顶部胶囊可重新打开本窗口。",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 12, UiComponents.SubTextColor);
				UiComponents.Layout(footerLabel.gameObject, flexibleWidth: 1f, minHeight: 16f, preferredHeight: 16f, flexibleHeight: 0f);
		}

		private void RebuildRows(List<CycleTemplateTaskDisplay> overdue)
		{
			if (listContent == null)
				return;
			if (overdue == null)
				overdue = new List<CycleTemplateTaskDisplay>();
			try
			{
				CycleCountdownUiSupport.DestroyChildren(listContent);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision row clear warning: " + ex.Message);
			}
			if (headerLabel != null)
				headerLabel.text = "到期任务提醒（" + overdue.Count + " 条）";
			UpdateErrorLabel();
			if (overdue.Count == 0)
			{
				if (errorLabel != null)
				{
					errorLabel.text = "所有到期任务都已处理。";
					errorLabel.color = HintColor;
				}
				return;
			}
			bool rowFailed = false;
			for (int i = 0; i < overdue.Count; i++)
			{
				if (overdue[i] == null)
					continue;
				try
				{
					BuildRow(overdue[i]);
				}
				catch (Exception ex)
				{
					rowFailed = true;
					Debug.LogWarning("[OniPlus] CycleCountdown decision row build warning: " + ex.Message);
				}
			}
			if (rowFailed)
			{
				lastError = "部分到期任务行渲染失败，请重试。";
				UpdateErrorLabel();
			}
			try
			{
				UiComponents.FinalizeLayout(rootRect, listContent);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision layout warning: " + ex.Message);
			}
			try
			{
				if (listScroll != null)
					listScroll.verticalNormalizedPosition = 1f;
			}
			catch
			{
				// Scroll reset is best effort.
			}
		}

		private void BuildRow(CycleTemplateTaskDisplay item)
		{
			CycleTaskDisplay display = item.Display;
			CycleTaskItem task = display.Task;
			CycleCategory category = store.Config.FindCategory(task.CategoryId);
			RectTransform row = UiComponents.CreateRect(listContent, "OverdueRow_" + item.TemplateId + "_" + task.Id);
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: RowHeight, preferredHeight: RowHeight, flexibleHeight: 0f);
			Image rowBackground = row.gameObject.AddComponent<Image>();
			rowBackground.sprite = PUITuning.Images.BoxBorder;
			rowBackground.type = Image.Type.Sliced;
			rowBackground.color = RowBackColor;
			rowBackground.raycastTarget = false;
				UiComponents.AddHorizontal(row.gameObject, new RectOffset(6, 6, 4, 4), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform bar = UiComponents.CreateRect(row, "ColorBar");
			Image barImage = bar.gameObject.AddComponent<Image>();
			barImage.color = CycleCountdownUiSupport.ToColor(CycleTaskCalculator.OverduePulseColor(Time.unscaledTime));
			barImage.raycastTarget = false;
				UiComponents.Layout(bar.gameObject, minWidth: 4f, preferredWidth: 4f, flexibleWidth: 0f, minHeight: 52f, preferredHeight: 52f, flexibleHeight: 0f);

			RectTransform body = UiComponents.CreateRect(row, "Body");
				UiComponents.Layout(body.gameObject, flexibleWidth: 1f, minWidth: 140f, minHeight: 46f, preferredHeight: 46f, flexibleHeight: 0f);
				UiComponents.AddVertical(body.gameObject, new RectOffset(), 2f, UiComponents.AlignMiddleLeft, true, false, true, true);

			RectTransform titleRow = UiComponents.CreateRect(body, "TitleRow");
				UiComponents.Layout(titleRow.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
				UiComponents.AddHorizontal(titleRow.gameObject, new RectOffset(), 5f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform badge = UiComponents.CreateRect(titleRow, "CategoryBadge");
			Image badgeBackground = badge.gameObject.AddComponent<Image>();
			badgeBackground.sprite = PUITuning.Images.BoxBorder;
			badgeBackground.type = Image.Type.Sliced;
			badgeBackground.color = category != null ? CycleCountdownUiSupport.ToColor(category.Rgb, 0.96f)
				: new Color(0.58f, 0.64f, 0.72f, 0.96f);
			badgeBackground.raycastTarget = false;
				TextMeshProUGUI badgeLabel = UiComponents.CreateText(badge, "Label", category != null ? category.ShortLabel : "未分类",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 11, BadgeTextColor);
			badgeLabel.fontStyle = FontStyles.Bold;
			UiComponents.Stretch(badgeLabel.rectTransform, 4f, 0f, 4f, 0f);
				UiComponents.Layout(badge.gameObject, minWidth: 60f, preferredWidth: 66f, flexibleWidth: 0f, minHeight: 22f, preferredHeight: 22f, flexibleHeight: 0f);

			TextMeshProUGUI title = UiComponents.CreateLabel(titleRow, "Title", "[" + item.TemplateName + "] " + task.Title, PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 14, Color.white);
			title.fontStyle = FontStyles.Bold;
				UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minWidth: 80f, minHeight: 22f, preferredHeight: 22f, flexibleHeight: 0f);

			TextMeshProUGUI targetLabel = UiComponents.CreateLabel(titleRow, "Target", "目标第 " + display.TargetCycle + " 周期",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineRight, 12, HintColor);
				UiComponents.Layout(targetLabel.gameObject, minWidth: 84f, preferredWidth: 92f, flexibleWidth: 0f, minHeight: 22f, preferredHeight: 22f, flexibleHeight: 0f);

			string detail = "已到期 · 超出 " + Math.Abs(display.Remaining) + " 周期";
			detail += " · 模板：" + item.TemplateName;
			if (task.SnoozeCount > 0)
				detail += " · 已延迟 " + task.SnoozeCount + " 次";
			if (!string.IsNullOrEmpty(task.Note))
				detail += " · 备注：" + task.Note;
			TextMeshProUGUI detailLabel = UiComponents.CreateLabel(body, "Detail", detail, PUITuning.Fonts.TextLightStyle,
					TextAlignmentOptions.MidlineLeft, 12, HintColor);
				UiComponents.Layout(detailLabel.gameObject, flexibleWidth: 1f, minHeight: 18f, preferredHeight: 18f, flexibleHeight: 0f);
			string fullTitle = "[" + item.TemplateName + "] " + task.Title;
			UiComponents.AddTooltip(row.gameObject, string.IsNullOrEmpty(task.Note) ? fullTitle : fullTitle + "\n" + task.Note);

			RectTransform buttons = UiComponents.CreateRect(row, "Buttons");
			UiComponents.Layout(buttons.gameObject, minWidth: ButtonsWidth, preferredWidth: ButtonsWidth, flexibleWidth: 0f,
					minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
				UiComponents.AddHorizontal(buttons.gameObject, new RectOffset(), 4f, UiComponents.AlignMiddleRight, false, false, true, true);

			string taskId = task.Id;
			string templateId = item.TemplateId;
			Button complete = UiComponents.CreateButton(buttons, "Complete", "完成", "标记为已完成", () => HandleDecision(templateId, taskId, DecisionAction.Complete),
					false, true, TextAlignmentOptions.Midline, 12, 4f);
				UiComponents.Layout(complete.gameObject, minWidth: 50f, preferredWidth: 54f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);

			Button skip = UiComponents.CreateButton(buttons, "Skip", "跳过", "标记为已跳过", () => HandleDecision(templateId, taskId, DecisionAction.Skip),
					true, false, TextAlignmentOptions.Midline, 12, 4f);
				UiComponents.Layout(skip.gameObject, minWidth: 50f, preferredWidth: 54f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);

			Button snooze = UiComponents.CreateButton(buttons, "Snooze", "延迟 5 周期", "按当前显示周期 + 5 重新倒计时", () => HandleDecision(templateId, taskId, DecisionAction.Snooze),
					false, false, TextAlignmentOptions.Midline, 12, 4f);
				UiComponents.Layout(snooze.gameObject, minWidth: 88f, preferredWidth: 94f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
		}

		private void HandleDecision(string templateId, string taskId, DecisionAction action)
		{
			if (cleanedUp || store == null || hud == null)
				return;
			try
			{
				bool ok;
				switch (action)
				{
					case DecisionAction.Complete:
					{
						int displayCycle;
						int? completedAtCycle = CycleCountdownUiSupport.TryGetDisplayCycle(out displayCycle)
							? (int?)displayCycle : null;
						ok = store.MarkCompleted(templateId, taskId, completedAtCycle);
						break;
					}
					case DecisionAction.Skip:
						ok = store.MarkSkipped(templateId, taskId);
						break;
					default:
						ok = store.SnoozeTask(templateId, taskId, hud.CurrentDisplayCycle);
						break;
				}
				if (!ok)
				{
					lastError = string.IsNullOrEmpty(store.LastError) ? "操作失败。" : store.LastError;
					UpdateErrorLabel();
					return;
				}
				lastError = string.Empty;
				hud.HandleDecisionAction();
				List<CycleTemplateTaskDisplay> overdue = CollectOverdue(store.Config, hud.CurrentDisplayCycle);
				if (overdue.Count == 0)
				{
					CloseScreen();
					return;
				}
				RebuildRows(overdue);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision action warning: " + ex.Message);
				lastError = "处理决定失败：" + ex.Message;
				UpdateErrorLabel();
			}
		}

		private void UpdateErrorLabel()
		{
			if (errorLabel == null)
				return;
			errorLabel.text = lastError ?? string.Empty;
			errorLabel.color = string.IsNullOrEmpty(lastError) ? HintColor : ErrorColor;
		}

		protected override void OnActivate()
		{
			base.OnActivate();
			try
			{
				ConsumeMouseScroll = true;
				if (CameraController.Instance != null)
				{
					previousCameraControlDisabled = CameraController.Instance.DisableUserCameraControl;
					CameraController.Instance.DisableUserCameraControl = true;
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision activate warning: " + ex.Message);
			}
		}

		protected override void OnDeactivate()
		{
			CleanupInternal();
			base.OnDeactivate();
		}

		protected override void OnCleanUp()
		{
			CleanupInternal();
			try
			{
				base.OnCleanUp();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision cleanup warning: " + ex.Message);
			}
			NotifyHudClosed();
		}

		private new void OnDestroy()
		{
			CleanupInternal();
			NotifyHudClosed();
		}

		private void CleanupInternal()
		{
			isOpen = false;
			if (cleanedUp)
				return;
			cleanedUp = true;
			try
			{
				ConsumeMouseScroll = false;
				if (CameraController.Instance != null)
					CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
				UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
				if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
					eventSystem.SetSelectedGameObject(null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision restore warning: " + ex.Message);
			}
			if (Instance == this)
				Instance = null;
			rootRect = null;
			listContent = null;
			listScroll = null;
			headerLabel = null;
			errorLabel = null;
		}

		private void NotifyHudClosed()
		{
			if (hudNotified)
				return;
			hudNotified = true;
			try
			{
				CycleCountdownHud.NotifyDecisionClosedCurrent(hud);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision close notification warning: " + ex.Message);
			}
		}

		internal static void CloseForCleanup()
		{
			try
			{
				CycleCountdownDecisionDialog dialog = Instance;
				if (dialog != null)
					dialog.CloseInternal();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision cleanup close warning: " + ex.Message);
			}
		}

		private void CloseScreen()
		{
			CloseInternal();
		}

		private void CloseInternal()
		{
			isOpen = false;
			try
			{
				if (!cleanedUp)
				{
					ConsumeMouseScroll = false;
					if (IsActive())
					{
						Deactivate();
					}
					else
					{
						CleanupInternal();
						if (this != null && gameObject != null)
							Destroy(gameObject);
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision close warning: " + ex.Message);
				isOpen = false;
				CleanupInternal();
				try
				{
					if (KScreenManager.Instance != null)
						KScreenManager.Instance.PopScreen(this);
				}
				catch
				{
					// Best-effort stack correction.
				}
				try
				{
					if (this != null && gameObject != null)
						Destroy(gameObject);
				}
				catch
				{
					// Ignore cleanup errors while handling the original failure.
				}
			}
			NotifyHudClosed();
		}

		public override void OnKeyDown(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				if (e.TryConsume(global::Action.Escape))
				{
					CloseScreen();
					return;
				}
				base.OnKeyDown(e);
				if (!e.Consumed)
					e.Consumed = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision key warning: " + ex.Message);
				try { e.Consumed = true; } catch { }
			}
		}

		public override void OnKeyUp(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				base.OnKeyUp(e);
				e.Consumed = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision key release warning: " + ex.Message);
			}
		}
	}
}
