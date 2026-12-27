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
	/// <summary>
	/// Modal UGUI settings window for the cycle countdown milestone. Reuses the P2
	/// KScreen / ConsumeMouseScroll / camera-control / TMP-input editing guard pattern
	/// while every change is written atomically by the pure CycleTaskStore.
	/// </summary>
	internal sealed partial class CycleCountdownSettingsScreen : KScreen
	{
		private const float ScreenSortKey = 330f;
		private const float WindowWidthFactor = 0.72f;
		private const float WindowMinWidth = 780f;
		private const float WindowMaxWidth = 900f;
		private const float WindowHeightFactor = 0.82f;
		private const float WindowMinHeight = 560f;
		private const float WindowMaxHeight = 680f;

		private static CycleCountdownSettingsScreen Instance;

		private CycleCountdownHud hud;
		private CycleTaskStore store;
		private CycleReminderPlanner planner;
		private string editingTaskId = string.Empty;
		private string formCategoryId = string.Empty;
		private string statusMessage = string.Empty;
		private string loadNotice = string.Empty;
		private bool statusIsError;
		private bool previousCameraControlDisabled;
		private bool cleanedUp;
		private bool isOpen;
		private bool hudNotified;
		private int lastDisplayCycle = 1;

		// View references populated by CycleCountdownSettingsScreen.Views.cs.
		private RectTransform rootRect;
		private RectTransform templateChipsContainer;
		private RectTransform listContent;
		private ScrollRect listScroll;
		private GameObject templateNameInput;
		private GameObject customCategoryInput;
		private GameObject targetInput;
		private GameObject titleInput;
		private GameObject noteInput;
		private TextMeshProUGUI templateLabel;
		private TextMeshProUGUI listHeadingLabel;
		private TextMeshProUGUI formModeLabel;
		private TextMeshProUGUI formCategoryLabel;
		private Image formCategoryBadge;
		private TextMeshProUGUI statusLabel;
		private TextMeshProUGUI footerLabel;
		private Button hudToggleButton;
		private Button hudRefreshButton;
		private Button submitButton;
		private Button cancelEditButton;
		private Button prevTemplateButton;
		private Button nextTemplateButton;

		internal static bool IsOpen => IsRuntimeOpen(Instance);

		internal static void RebindHud(CycleCountdownHud hud)
		{
			CycleCountdownSettingsScreen screen = Instance;
			if (screen == null || screen.cleanedUp)
				return;
			screen.hud = hud;
		}

		private static bool IsRuntimeOpen(CycleCountdownSettingsScreen screen)
		{
			if (ReferenceEquals(screen, null) || screen == null)
				return false;
			try
			{
				bool activeInHierarchy = screen.gameObject != null && screen.gameObject.activeInHierarchy;
				bool screenActive = screen.IsActive();
				return CycleCountdownRuntimeSafety.IsScreenOpen(
					true, screen.isOpen, screen.cleanedUp, activeInHierarchy, screenActive);
			}
			catch
			{
				return false;
			}
		}

		private static void ReleaseStaleInstance(CycleCountdownSettingsScreen screen)
		{
			if (ReferenceEquals(Instance, screen))
				Instance = null;
			if (ReferenceEquals(screen, null))
				return;
			try
			{
				screen.isOpen = false;
				if (screen != null)
					screen.CleanupInternal();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings stale cleanup warning: " + ex.Message);
			}
			try
			{
				if (screen != null)
					screen.SafeDestroyGameObject();
			}
			catch
			{
				// Best-effort cleanup of a stale settings object.
			}
			try
			{
				if (screen != null)
					screen.NotifyHudClosed(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings stale notify warning: " + ex.Message);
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

		internal static bool IsInputFocused()
		{
			try
			{
				CycleCountdownSettingsScreen screen = Instance;
				return screen != null && screen.isOpen && !screen.cleanedUp && screen.AnyOwnInputFocused();
			}
			catch
			{
				return false;
			}
		}

		internal static bool Open(CycleCountdownHud hud, CycleTaskStore store, CycleReminderPlanner planner)
		{
			GameObject root = null;
			CycleCountdownSettingsScreen screen = null;
			try
			{
				if (hud == null || store == null || Game.Instance == null)
					return false;
				CycleCountdownSettingsScreen existing = Instance;
				if (existing != null)
				{
					if (IsRuntimeOpen(existing))
						return false;
					ReleaseStaleInstance(existing);
				}
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return false;
				if (OniPlusMainScreen.IsPanelOpen)
					OniPlusMainScreen.CloseIfOpen();

				root = new GameObject("OniPlusCycleCountdownSettings", typeof(RectTransform));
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
				float height = Mathf.Clamp(canvasHeight * WindowHeightFactor, WindowMinHeight, WindowMaxHeight);
				rect.sizeDelta = new Vector2(width, height);
				root.AddComponent<GraphicRaycaster>();
				Image background = root.AddComponent<Image>();
				background.sprite = PUITuning.Images.BoxBorder;
				background.type = Image.Type.Sliced;
				background.color = UiComponents.WindowBackColor;
				background.raycastTarget = true;
				UiComponents.AddVertical(root, new RectOffset(10, 10, 10, 10), 6f,
					UiComponents.AlignUpperCenter, true, false, true, true);
				root.transform.SetAsLastSibling();

				screen = root.AddComponent<CycleCountdownSettingsScreen>();
				screen.hud = hud;
				screen.store = store;
				screen.planner = planner;
				screen.rootRect = rect;
				screen.lastDisplayCycle = CycleCountdownUiSupport.GetDisplayCycle();
				screen.formCategoryId = store.Config.Categories.Count > 0 ? store.Config.Categories[0].Id : string.Empty;
				screen.loadNotice = BuildLoadNotice(store);
				screen.BuildContent();
				Instance = screen;
				screen.Activate();
				screen.isOpen = true;
				Debug.Log("[OniPlus] CycleCountdown settings opened. Config=" + store.FilePath);
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] CycleCountdown settings open failed: " + ex);
				if (ReferenceEquals(Instance, screen))
					Instance = null;
				if (screen != null)
				{
					screen.isOpen = false;
					screen.cleanedUp = true;
				}
				if (root != null)
				{
					try { UnityEngine.Object.Destroy(root); } catch { }
				}
				Instance = null;
				return false;
			}
		}

		private static string BuildLoadNotice(CycleTaskStore store)
		{
			if (store == null || !store.LoadedFromCorruptBackup)
				return string.Empty;
			string backup = string.IsNullOrEmpty(store.BackupFilePath) ? "（备份失败）" : store.BackupFilePath;
			return "cycle-tasks.json 已损坏，已备份到 " + backup + " 并回退内置默认模板";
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
				if (planner != null)
					planner.SetSettingsOpen(true);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings activate warning: " + ex.Message);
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
				Debug.LogWarning("[OniPlus] CycleCountdown settings cleanup warning: " + ex.Message);
			}
			NotifyHudClosed(false);
		}

		private new void OnDestroy()
		{
			CleanupInternal();
			NotifyHudClosed(false);
		}

		private void CleanupInternal()
		{
			isOpen = false;
			if (cleanedUp)
				return;
			cleanedUp = true;
			try
			{
				BlurOwnInputs();
				SetEditingSafe(false);
				ConsumeMouseScroll = false;
				if (CameraController.Instance != null)
					CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
				UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
				if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
					eventSystem.SetSelectedGameObject(null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings restore warning: " + ex.Message);
			}
			if (Instance == this)
				Instance = null;
			rootRect = null;
			templateChipsContainer = null;
			listContent = null;
			listScroll = null;
			templateNameInput = null;
			customCategoryInput = null;
			targetInput = null;
			titleInput = null;
			noteInput = null;
			templateLabel = null;
			listHeadingLabel = null;
			formModeLabel = null;
			formCategoryLabel = null;
			formCategoryBadge = null;
			statusLabel = null;
			footerLabel = null;
			hudToggleButton = null;
			hudRefreshButton = null;
			submitButton = null;
			cancelEditButton = null;
			prevTemplateButton = null;
			nextTemplateButton = null;
		}

		private void SafeDestroyGameObject()
		{
			try
			{
				if (this != null && gameObject != null)
					Destroy(gameObject);
			}
			catch
			{
				// Best-effort destroy while cleaning up after an error.
			}
		}

		private void NotifyHudClosed(bool allowAutoDecision)
		{
			if (hudNotified)
				return;
			hudNotified = true;
			try
			{
					CycleCountdownHud.NotifySettingsClosedCurrent(allowAutoDecision, hud);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings close notification warning: " + ex.Message);
			}
		}

		internal static void CloseForCleanup()
		{
			try
			{
				CycleCountdownSettingsScreen screen = Instance;
				if (screen != null)
					screen.CloseInternal(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings cleanup close warning: " + ex.Message);
			}
		}

		private void CloseScreen(bool allowAutoDecision)
		{
			CloseInternal(allowAutoDecision);
		}

		private void CloseInternal(bool allowAutoDecision)
		{
			isOpen = false;
			try
			{
				if (!cleanedUp)
				{
					ConsumeMouseScroll = false;
					if (IsActive())
						Deactivate();
					else
					{
						CleanupInternal();
						SafeDestroyGameObject();
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings close warning: " + ex.Message);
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
				SafeDestroyGameObject();
			}
			NotifyHudClosed(allowAutoDecision);
		}

		public override void OnKeyDown(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				bool editing = AnyOwnInputFocused();
				if (editing)
				{
					if (e.TryConsume(global::Action.Escape))
					{
						BlurOwnInputs();
						return;
					}
					e.Consumed = true;
					return;
				}
				if (isEditing)
					SetEditingSafe(false);
				if (e.TryConsume(global::Action.Escape))
				{
					CloseScreen(true);
					return;
				}
				base.OnKeyDown(e);
				if (!e.Consumed)
					e.Consumed = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings key warning: " + ex.Message);
				try { e.Consumed = true; } catch { }
			}
		}

		public override void OnKeyUp(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				if (AnyOwnInputFocused())
				{
					e.Consumed = true;
					return;
				}
				base.OnKeyUp(e);
				e.Consumed = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings key release warning: " + ex.Message);
			}
		}

		private static bool IsFieldFocused(GameObject field)
		{
			if (field == null)
				return false;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			return input != null && input.isFocused;
		}

		private bool AnyOwnInputFocused()
		{
			return IsFieldFocused(templateNameInput) || IsFieldFocused(customCategoryInput)
				|| IsFieldFocused(targetInput) || IsFieldFocused(titleInput) || IsFieldFocused(noteInput);
		}

		private void OnAnyInputFocus()
		{
			UpdateEditingGuard();
		}

		private void OnAnyInputDeselect()
		{
			UpdateEditingGuard();
		}

		private void UpdateEditingGuard()
		{
			SetEditingSafe(!cleanedUp && AnyOwnInputFocused());
		}

		private void SetEditingSafe(bool editing)
		{
			try
			{
				if (KScreenManager.Instance == null || isEditing == editing)
					return;
				SetIsEditing(editing);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown editing guard warning: " + ex.Message);
			}
		}

		private void BlurOwnInputs()
		{
			try
			{
				DeactivateField(templateNameInput);
				DeactivateField(customCategoryInput);
				DeactivateField(targetInput);
				DeactivateField(titleInput);
				DeactivateField(noteInput);
				UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
				if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
					eventSystem.SetSelectedGameObject(null);
				SetEditingSafe(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown blur inputs warning: " + ex.Message);
			}
		}

		private static void DeactivateField(GameObject field)
		{
			if (field == null)
				return;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			if (input != null && input.isFocused)
				input.DeactivateInputField();
		}

		private static string ReadInput(GameObject field)
		{
			if (field == null)
				return null;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			return input != null ? (input.text ?? string.Empty) : null;
		}

		private static void SetInputText(GameObject field, string text)
		{
			if (field == null)
				return;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			if (input != null && input.text != text)
				input.text = text ?? string.Empty;
		}

		private void ClearFormInputs()
		{
			SetInputText(targetInput, string.Empty);
			SetInputText(titleInput, string.Empty);
			SetInputText(noteInput, string.Empty);
		}

		private CycleTaskItem FindTask(string taskId)
		{
			if (store == null || store.Config == null || string.IsNullOrEmpty(taskId))
				return null;
			List<CycleTaskItem> tasks = store.Config.ActiveTasks;
			if (tasks == null)
				return null;
			for (int i = 0; i < tasks.Count; i++)
			{
				if (string.Equals(tasks[i].Id, taskId, StringComparison.Ordinal))
					return tasks[i];
			}
			return null;
		}

		private string StoreErrorOr(string fallback)
		{
			if (store != null && !string.IsNullOrEmpty(store.LastError))
				return store.LastError;
			return fallback;
		}

		private void ApplySuccess(string message)
		{
			statusMessage = message ?? string.Empty;
			statusIsError = false;
			RefreshAll();
		}

		private void ShowError(string message)
		{
			statusMessage = !string.IsNullOrEmpty(message) ? message : StoreErrorOr("操作失败。");
			statusIsError = true;
			RefreshStatus();
		}

		// ---- Header / template actions ----

		private void ToggleHud()
		{
			if (store == null || store.Config == null)
				return;
			bool nextVisible = !store.Config.HudVisible;
			if (!store.SetHudVisible(nextVisible))
			{
				ShowError(StoreErrorOr("切换 HUD 显隐失败。"));
				return;
			}
			if (CycleHudReloadPolicy.ShouldForceReload(false, nextVisible))
			{
				CycleCountdownHud rebuilt = CycleCountdownHud.ForceReloadHud("manual-toggle", store);
				if (rebuilt != null)
					hud = rebuilt;
				else
					CycleCountdownHud.RecoverAfterHudToggle(nextVisible);
				ApplySuccess("顶部倒计时 HUD 已开启并强制重建刷新。");
				return;
			}
			CycleCountdownHud.RecoverAfterHudToggle(nextVisible);
			ApplySuccess("顶部倒计时 HUD 已隐藏；可在主面板「周期任务」重新打开设定。");
		}

		private void RefreshHudManually()
		{
			if (store == null || store.Config == null)
				return;
			if (!CycleHudReloadPolicy.ShouldForceReload(true, false))
				return;
			if (!store.Config.HudVisible && !store.SetHudVisible(true))
			{
				ShowError(StoreErrorOr("切换 HUD 显隐失败。"));
				return;
			}
			CycleCountdownHud rebuilt = CycleCountdownHud.ForceReloadHud("manual-refresh", store);
			if (rebuilt == null)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown manual refresh failed. reason=manual-refresh stage=manual-refresh hudVisible="
					+ (store.Config != null && store.Config.HudVisible));
				ShowError("顶部倒计时 HUD 强制刷新失败，请稍后重试。");
				return;
			}
			hud = rebuilt;
			CycleCountdownHud.LogHudDiagnostic(rebuilt, "manual-refresh", "manual-refresh");
			ApplySuccess("顶部倒计时 HUD 已强制重建刷新。");
		}

		private void CycleTemplate(int delta)
		{
			List<CycleTemplate> templates = store.Config.Templates;
			if (templates == null || templates.Count == 0)
				return;
			int index = templates.FindIndex(t => string.Equals(t.Id, store.Config.ActiveTemplateId, StringComparison.Ordinal));
			if (index < 0)
				index = 0;
			index = (index + delta + templates.Count) % templates.Count;
			CycleTemplate next = templates[index];
			if (!store.SwitchTemplate(next.Id))
			{
				ShowError(StoreErrorOr("切换模板失败。"));
				return;
			}
			editingTaskId = string.Empty;
			ClearFormInputs();
			formCategoryId = ResolveDefaultCategoryId();
			ApplySuccess("已切换编辑模板「" + next.Name + "」（顶部启用集合不变）。");
		}

		private void SaveCurrentToTemplate()
		{
			CycleTemplate active = store.Config.ActiveTemplate;
			string name = active != null ? active.Name : string.Empty;
			if (!store.SaveCurrentToTemplate())
			{
				ShowError(StoreErrorOr("保存当前模板失败。"));
				return;
			}
			ApplySuccess("已保存当前任务清单到模板「" + name + "」。");
		}

		private void SaveAsNewTemplate()
		{
			string name = ReadInput(templateNameInput) ?? string.Empty;
			if (!store.SaveAsNewTemplate(name))
			{
				ShowError(StoreErrorOr("另存为新模板失败。"));
				return;
			}
			SetInputText(templateNameInput, string.Empty);
			CycleTemplate active = store.Config.ActiveTemplate;
			ApplySuccess("已另存为新模板「" + (active != null ? active.Name : string.Empty) + "」，已加入顶部启用并选中编辑。");
		}

		private void CreateBlankTemplate()
		{
			string name = ReadInput(templateNameInput) ?? string.Empty;
			if (!store.CreateBlankTemplate(name))
			{
				ShowError(StoreErrorOr("新建空白模板失败。"));
				return;
			}
			SetInputText(templateNameInput, string.Empty);
			editingTaskId = string.Empty;
			ClearFormInputs();
			formCategoryId = ResolveDefaultCategoryId();
			CycleTemplate active = store.Config.ActiveTemplate;
			ApplySuccess("已新建空白模板「" + (active != null ? active.Name : string.Empty) + "」，已加入顶部启用并选中编辑。");
		}

		private void DeleteActiveTemplate()
		{
			CycleTemplate active = store.Config.ActiveTemplate;
			string name = active != null ? active.Name : string.Empty;
			if (!store.DeleteTemplate(store.Config.ActiveTemplateId))
			{
				ShowError(StoreErrorOr("删除当前模板失败。"));
				return;
			}
			editingTaskId = string.Empty;
			ClearFormInputs();
			formCategoryId = ResolveDefaultCategoryId();
			CycleTemplate fallback = store.Config.ActiveTemplate;
			ApplySuccess("已删除模板「" + name + "」并移出顶部启用，当前编辑切换到「" + (fallback != null ? fallback.Name : string.Empty) + "」。");
		}

		private void ToggleTemplateEnabled(string templateId)
		{
			CycleTemplate template = store.Config.FindTemplate(templateId);
			if (template == null)
			{
				ShowError("模板不存在或已被删除。");
				return;
			}
			bool nextEnabled = !store.IsTemplateEnabled(templateId);
			if (!store.SetTemplateEnabled(templateId, nextEnabled))
			{
				ShowError(StoreErrorOr(nextEnabled ? "启用模板失败。" : "停用模板失败。"));
				return;
			}
			ApplySuccess(nextEnabled
				? "已启用模板「" + template.Name + "」并在顶部 HUD 显示（编辑选择不变）。"
				: "已停用模板「" + template.Name + "」（编辑选择与任务进度保留）。");
		}

		private void ResetCurrentTemplateProgress()
		{
			CycleTemplate active = store.Config.ActiveTemplate;
			string name = active != null ? active.Name : string.Empty;
			if (!store.ResetCurrentTemplateProgress())
			{
				ShowError(StoreErrorOr("重置当前模板进度失败。"));
				return;
			}
			editingTaskId = string.Empty;
			ClearFormInputs();
			ApplySuccess("已重置当前编辑模板「" + name + "」进度（保留任务清单与临时任务，清除完成/跳过状态与延迟）。");
		}

		private void ResetAllEnabledProgress()
		{
			if (!store.ResetAllEnabledProgress())
			{
				ShowError(StoreErrorOr("重置全部已启用模板进度失败。"));
				return;
			}
			editingTaskId = string.Empty;
			ClearFormInputs();
			ApplySuccess("已重置全部已启用模板进度（保留任务清单与临时任务，清除完成/跳过状态与延迟）。");
		}

		// ---- Task row actions ----

		private void HandleTaskStatus(string taskId, CycleTaskStatus status)
		{
			bool ok;
			string label;
			if (status == CycleTaskStatus.Completed)
			{
				int displayCycle;
				int? completedAtCycle = CycleCountdownUiSupport.TryGetDisplayCycle(out displayCycle)
					? (int?)displayCycle : null;
				ok = store.MarkCompleted(taskId, completedAtCycle);
				label = "完成";
			}
			else if (status == CycleTaskStatus.Skipped)
			{
				ok = store.MarkSkipped(taskId);
				label = "跳过";
			}
			else
			{
				ok = store.RestorePending(taskId);
				label = "恢复为待办";
			}
			if (!ok)
			{
				ShowError(StoreErrorOr("更新任务状态失败。"));
				return;
			}
			ApplySuccess("任务已标记为" + label + "。");
		}

		private void BeginEdit(string taskId)
		{
			CycleTaskItem task = FindTask(taskId);
			if (task == null)
			{
				ShowError("任务不存在或已被删除。");
				return;
			}
			editingTaskId = task.Id;
			formCategoryId = store.Config.FindCategory(task.CategoryId) != null ? task.CategoryId : ResolveDefaultCategoryId();
			SetInputText(targetInput, task.TargetCycle.ToString(CultureInfo.InvariantCulture));
			SetInputText(titleInput, task.Title);
			SetInputText(noteInput, task.Note);
			statusMessage = "正在编辑任务：「" + task.Title + "」。";
			statusIsError = false;
			RefreshAll();
		}

		private void CancelEdit()
		{
			editingTaskId = string.Empty;
			ClearFormInputs();
			ApplySuccess("已退出编辑。");
		}

		private void DeleteTask(string taskId)
		{
			CycleTaskItem task = FindTask(taskId);
			string title = task != null ? task.Title : taskId;
			if (!store.DeleteTask(taskId))
			{
				ShowError(StoreErrorOr("删除任务失败。"));
				return;
			}
			if (string.Equals(editingTaskId, taskId, StringComparison.Ordinal))
			{
				editingTaskId = string.Empty;
				ClearFormInputs();
			}
			ApplySuccess("已删除任务「" + title + "」。");
		}

		// ---- Form actions ----

		private string ResolveDefaultCategoryId()
		{
			if (store == null || store.Config == null || store.Config.Categories.Count == 0)
				return string.Empty;
			if (!string.IsNullOrEmpty(formCategoryId) && store.Config.FindCategory(formCategoryId) != null)
				return formCategoryId;
			return store.Config.Categories[0].Id;
		}

		private void CycleFormCategory(int delta)
		{
			List<CycleCategory> categories = store.Config.Categories;
			if (categories == null || categories.Count == 0)
				return;
			int index = categories.FindIndex(c => string.Equals(c.Id, formCategoryId, StringComparison.Ordinal));
			if (index < 0)
				index = 0;
			index = (index + delta + categories.Count) % categories.Count;
			formCategoryId = categories[index].Id;
			RefreshFormCategory();
		}

		private void AddCustomCategoryFromForm()
		{
			string label = ReadInput(customCategoryInput) ?? string.Empty;
			if (!store.AddCustomCategory(label, string.Empty, out string newCategoryId))
			{
				ShowError(StoreErrorOr("添加自定义分类失败。"));
				return;
			}
			formCategoryId = newCategoryId;
			SetInputText(customCategoryInput, string.Empty);
			CycleCategory added = store.Config.FindCategory(newCategoryId);
			ApplySuccess("已添加自定义分类「" + (added != null ? added.Label : label.Trim()) + "」并选中。");
		}

		private void SubmitForm()
		{
			string targetText = ReadInput(targetInput) ?? string.Empty;
			if (!CycleTaskValidator.TryParseTargetCycle(targetText, out int targetCycle, out string targetError))
			{
				ShowError(targetError);
				return;
			}
			if (store.Config.FindCategory(formCategoryId) == null)
			{
				ShowError("请选择有效的任务分类。");
				return;
			}
			string title = ReadInput(titleInput) ?? string.Empty;
			if (!CycleTaskValidator.ValidateTitle(title, out string titleError))
			{
				ShowError(titleError);
				return;
			}
			string note = ReadInput(noteInput) ?? string.Empty;
			bool editing = !string.IsNullOrEmpty(editingTaskId);
			bool ok = editing
				? store.UpdateTask(editingTaskId, targetCycle, formCategoryId, title, note)
				: store.AddTask(targetCycle, formCategoryId, title, note);
			if (!ok)
			{
				ShowError(StoreErrorOr(editing ? "保存任务修改失败。" : "新增任务失败。"));
				return;
			}
			editingTaskId = string.Empty;
			ClearFormInputs();
			ApplySuccess(editing ? "已保存任务修改。" : "已新增任务：「" + title.Trim() + "」。");
		}
	}
}
