using System;
using System.Collections.Generic;
using System.Reflection;
using OniPlus.UI;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// In-colony cycle countdown HUD: top-center capsule, hover dropdown with a
	/// seamless bridge and 0.5s unscaled close delay, left-drag repositioning and
	/// left-click handoff to the settings or overdue decision window. Mounted only
	/// for an active colony under GameScreenManager.ssOverlayCanvas and always
	/// cleaned up by Game.OnCleanUp.
	/// </summary>
	internal sealed partial class CycleCountdownHud : MonoBehaviour
	{
		private const float HoverGap = 5f;
		private const float EdgeMargin = 8f;
		private const float DragThresholdPx = 6f;
		private const float DefaultTopInset = 84f;

		private static CycleCountdownHud Instance;

		private RectTransform canvasRect;
		private RectTransform hudRootRect;
		private Component hudCanvas;
		private GraphicRaycaster hudRaycaster;
		private bool hudCanvasSuppressed;
		private RectTransform capsuleRect;
		private Image capsuleImage;
		private RectTransform dropdownRoot;
		private RectTransform dropdownContent;
		private TextMeshProUGUI dropdownHeader;
		private TextMeshProUGUI dropdownFooter;
		private ScrollRect dropdownScroll;
		private Rect capsuleHoverRect;
		private Rect dropdownHoverRect;
		private Rect bridgeHoverRect;
		private float dropdownWidth = CycleCountdownHudLayout.DropdownMaxWidth;
		private float dropdownHeight = CycleCountdownHudLayout.DropdownMaxHeight;
		private readonly Vector3[] cornerBuffer = new Vector3[4];
		private readonly List<RaycastResult> raycastResults = new List<RaycastResult>(8);
		private readonly HoverCloseStateMachine hover = new HoverCloseStateMachine();
		private CycleTaskStore store;
		private CycleReminderPlanner planner;
		private CycleTaskBoard board;
		private int lastDisplayCycle;
		private int lastClockMinuteKey = -1;
		private int newDaySubscription = -1;
		private bool initialCheckDone;
		private bool cleanedUp;
		private bool lastAppliedVisibility = true;
		private bool reminderDeferredForMain;
		private bool closedMainForSettings;
		private bool subscribedOnce;
		private bool errorLogged;
		private bool capsulePressing;
		private bool dragMoved;
		private Vector2 dragStartMouse;
		private Vector2 dragStartPosition;

		internal int CurrentDisplayCycle
		{
			get
			{
				if (lastDisplayCycle > 0)
					return lastDisplayCycle;
				return CycleCountdownUiSupport.GetDisplayCycle();
			}
		}

		internal static void EnsureCreated()
		{
			try
			{
				if (Game.Instance == null)
					return;
				if (Instance != null)
					return;
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return;
				RectTransform canvas = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				if (canvas == null)
					return;

				GameObject go = null;
				try
				{
					go = new GameObject("OniPlusCycleCountdownHud", typeof(RectTransform));
					int uiLayer = UiComponents.GetUiLayer();
					if (uiLayer >= 0)
						go.layer = uiLayer;
					go.transform.SetParent(manager.ssOverlayCanvas.transform, false);
					RectTransform hudRoot = go.GetComponent<RectTransform>();
					hudRoot.localScale = Vector3.one;
					hudRoot.anchorMin = Vector2.zero;
					hudRoot.anchorMax = Vector2.one;
					hudRoot.offsetMin = Vector2.zero;
					hudRoot.offsetMax = Vector2.zero;
					go.transform.SetAsLastSibling();
					// GraphicRaycaster declares [RequireComponent(typeof(Canvas))]; adding it also
					// adds the nested mesh Canvas without compiling against UnityEngine.UIModule.dll.
					GraphicRaycaster raycaster = go.AddComponent<GraphicRaycaster>();
					CycleCountdownHud hud = go.AddComponent<CycleCountdownHud>();
					Instance = hud;
					hud.Initialize(canvas, hudRoot, raycaster);
				}
				catch
				{
					if (go != null)
						UnityEngine.Object.Destroy(go);
					throw;
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] CycleCountdown HUD creation failed: " + ex);
			}
		}

		internal static void DestroyInstance()
		{
			try
			{
				CycleCountdownHud instance = Instance;
				Instance = null;
				if (instance != null)
				{
					instance.cleanedUp = true;
					try { CycleCountdownSettingsScreen.CloseForCleanup(); }
					catch (Exception ex) { Debug.LogWarning("[OniPlus] CycleCountdown settings cleanup warning: " + ex.Message); }
					try { CycleCountdownDecisionDialog.CloseForCleanup(); }
					catch (Exception ex) { Debug.LogWarning("[OniPlus] CycleCountdown decision cleanup warning: " + ex.Message); }
					instance.CleanupInternal();
					if (instance.gameObject != null)
						UnityEngine.Object.Destroy(instance.gameObject);
				}
				else
				{
					try { CycleCountdownSettingsScreen.CloseForCleanup(); } catch { }
					try { CycleCountdownDecisionDialog.CloseForCleanup(); } catch { }
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD cleanup warning: " + ex.Message);
			}
		}

		internal static void OpenSettingsFromMainScreen()
		{
			try
			{
				EnsureCreated();
				CycleCountdownHud instance = Instance;
				if (instance == null)
				{
					Debug.LogWarning("[OniPlus] CycleCountdown settings cannot open: HUD instance unavailable.");
					return;
				}
				instance.closedMainForSettings = true;
				try
				{
					OniPlusMainScreen.CloseIfOpen();
				}
				finally
				{
					instance.closedMainForSettings = false;
				}
				instance.OpenSettingsInternal();
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] CycleCountdown open settings from main failed: " + ex);
			}
		}

		internal static void PrepareForMainScreen()
		{
			try
			{
				try { CycleCountdownSettingsScreen.CloseForCleanup(); } catch { }
				try { CycleCountdownDecisionDialog.CloseForCleanup(); } catch { }
				CycleCountdownHud instance = Instance;
				if (instance != null && !instance.cleanedUp)
					instance.PrepareForMainScreenInternal();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown prepare main screen warning: " + ex.Message);
			}
		}

		internal static void NotifyMainScreenClosed()
		{
			try
			{
				CycleCountdownHud instance = Instance;
				if (instance == null || instance.cleanedUp || instance.closedMainForSettings)
					return;
				if (CycleCountdownSettingsScreen.IsOpen || CycleCountdownDecisionDialog.IsOpen)
					return;
				instance.ApplyModalCanvasSuppression(IsExplicitModalState());
				if (!instance.reminderDeferredForMain)
					return;
				instance.reminderDeferredForMain = false;
				instance.RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
				instance.EvaluateCycle(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown main screen close notification warning: " + ex.Message);
			}
		}

		private void Initialize(RectTransform canvas, RectTransform hudRoot, GraphicRaycaster raycaster)
		{
			canvasRect = canvas;
			hudRootRect = hudRoot;
			hudRaycaster = raycaster;
			ConfigureHudCanvas();
			store = CycleCountdownUiSupport.LoadStore();
			planner = new CycleReminderPlanner();
			if (store.LoadedFromCorruptBackup)
			{
				Debug.LogWarning("[OniPlus] cycle-tasks.json was corrupt; backed up to '" + store.BackupFilePath
					+ "' and fell back to built-in defaults. Reason: " + store.LoadWarning);
			}
			BuildCapsule();
			EnsureDropdownRoot();
			SubscribeNewDay();
			lastDisplayCycle = CycleCountdownUiSupport.GetDisplayCycle();
			RefreshBoard(lastDisplayCycle);
			ApplyHudVisibility(store.Config.HudVisible);
			UpdateCapsuleVisual();
			UpdateClockLabel();
			Debug.Log("[OniPlus] CycleCountdown HUD created. Config=" + store.FilePath);
		}

		private void ConfigureHudCanvas()
		{
			if (hudRootRect == null)
				return;
			hudCanvas = hudRootRect.GetComponent("Canvas") as Component;
			if (hudCanvas == null)
			{
				Type canvasType = Type.GetType("UnityEngine.Canvas, UnityEngine.UIModule");
				if (canvasType != null)
					hudCanvas = hudRootRect.gameObject.AddComponent(canvasType);
			}
			SetComponentProperty(hudCanvas, "overrideSorting", true);
			SetComponentProperty(hudCanvas, "sortingOrder", CycleCountdownHudLayout.HudCanvasSortingOrder);
		}

		private static void SetComponentProperty(Component component, string propertyName, object value)
		{
			if (component == null || string.IsNullOrEmpty(propertyName))
				return;
			try
			{
				Type type = component.GetType();
				PropertyInfo property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
				if (property != null && property.CanWrite)
				{
					property.SetValue(component, value, null);
					return;
				}
				FieldInfo field = type.GetField(propertyName, BindingFlags.Public | BindingFlags.Instance);
				if (field != null)
					field.SetValue(component, value);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD canvas property '" + propertyName + "' failed: " + ex.Message);
			}
		}

		private void ApplyModalCanvasSuppression(bool suppressed)
		{
			if (hudCanvasSuppressed == suppressed)
				return;
			hudCanvasSuppressed = suppressed;
			if (hudRaycaster != null)
				hudRaycaster.enabled = !suppressed;
			if (hudCanvas is Behaviour canvasBehaviour)
				canvasBehaviour.enabled = !suppressed;
		}

		private static bool IsExplicitModalState()
		{
			bool mainPanelOpen = OniPlusMainScreen.IsPanelOpen;
			bool settingsOpen = CycleCountdownSettingsScreen.IsOpen;
			bool decisionOpen = CycleCountdownDecisionDialog.IsOpen;
			PauseScreen pause = PauseScreen.Instance;
			bool pauseActive = pause != null && pause.IsActive();
			ManagementMenu management = ManagementMenu.Instance;
			bool managementFullscreen = management != null && management.IsFullscreenUIActive();
			return CycleCountdownPointerPolicy.IsExplicitModalBlocked(
				mainPanelOpen, settingsOpen, decisionOpen, pauseActive, managementFullscreen);
		}

		private void SubscribeNewDay()
		{
			if (newDaySubscription >= 0 || subscribedOnce && GameClock.Instance == null)
				return;
			try
			{
				GameClock clock = GameClock.Instance;
				if (clock == null)
					return;
				newDaySubscription = clock.Subscribe((int)GameHashes.NewDay, OnNewDay);
				subscribedOnce = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown NewDay subscription failed; cycle polling remains active: " + ex.Message);
			}
		}

		private void OnNewDay(object data)
		{
			if (cleanedUp || store == null)
				return;
			try
			{
				initialCheckDone = true;
				RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
				EvaluateCycle(false);
			}
			catch (Exception ex)
			{
				LogErrorOnce(ex);
			}
		}

		private void CleanupInternal()
		{
			if (newDaySubscription >= 0)
			{
				try
				{
					GameClock clock = GameClock.Instance;
					if (clock != null)
						clock.Unsubscribe(newDaySubscription);
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[OniPlus] CycleCountdown NewDay unsubscription warning: " + ex.Message);
				}
				newDaySubscription = -1;
			}
			hover.ForceClose();
			ClearPointerState();
			if (dropdownRoot != null)
			{
				dropdownRoot.gameObject.SetActive(false);
				UnityEngine.Object.Destroy(dropdownRoot.gameObject);
				dropdownRoot = null;
			}
			if (capsuleRect != null)
			{
				capsuleRect.gameObject.SetActive(false);
				UnityEngine.Object.Destroy(capsuleRect.gameObject);
				capsuleRect = null;
			}
			dropdownContent = null;
			dropdownScroll = null;
			dropdownHeader = null;
			dropdownFooter = null;
			capsuleImage = null;
			hudCanvas = null;
			hudRaycaster = null;
			hudCanvasSuppressed = false;
			hudRootRect = null;
			lastClockMinuteKey = -1;
			hudRows.Clear();
			hudRowData.Clear();
			enabledBoards.Clear();
			canvasRect = null;
		}

		private void OnDestroy()
		{
			if (Instance == this)
				Instance = null;
			if (!cleanedUp)
			{
				cleanedUp = true;
				try { CycleCountdownSettingsScreen.CloseForCleanup(); } catch { }
				try { CycleCountdownDecisionDialog.CloseForCleanup(); } catch { }
				try { CleanupInternal(); } catch { }
			}
		}

		private void Update()
		{
			if (cleanedUp || store == null || canvasRect == null || capsuleRect == null)
				return;
			try
			{
				if (newDaySubscription < 0)
					SubscribeNewDay();
				ApplyModalCanvasSuppression(IsExplicitModalState());
				int cycle = CycleCountdownUiSupport.GetDisplayCycle();
				if (!initialCheckDone)
				{
					initialCheckDone = true;
					RefreshBoard(cycle);
					EvaluateCycle(true);
				}
				else if (cycle != lastDisplayCycle)
				{
					RefreshBoard(cycle);
					EvaluateCycle(false);
				}
				bool visible = store.Config != null && store.Config.HudVisible;
				if (visible != lastAppliedVisibility)
					ApplyHudVisibility(visible);
				if (!visible)
				{
					if (hover.IsOpen)
					{
						hover.ForceClose();
						HideDropdown();
					}
					return;
				}
				LayoutHud(true);
				UpdateCapsuleVisual();
				UpdateClockLabel();
				UpdatePointerInteraction();
			}
			catch (Exception ex)
			{
				LogErrorOnce(ex);
			}
		}

		private void LogErrorOnce(Exception ex)
		{
			if (errorLogged)
				return;
			errorLogged = true;
			Debug.LogError("[OniPlus] CycleCountdown HUD update error: " + ex);
		}

		private void ApplyHudVisibility(bool visible)
		{
			lastAppliedVisibility = visible;
			if (capsuleRootActive() != visible)
				capsuleRect.gameObject.SetActive(visible);
			if (!visible)
			{
				hover.ForceClose();
				HideDropdown();
			}
		}

		private bool capsuleRootActive()
		{
			return capsuleRect != null && capsuleRect.gameObject.activeSelf;
		}

		private CycleTaskBoard RefreshBoard(int displayCycle)
		{
			if (displayCycle <= 0)
				displayCycle = CycleCountdownUiSupport.GetDisplayCycle();
			lastDisplayCycle = displayCycle;
			enabledBoards.Clear();
			enabledBoards.AddRange(CycleTaskCalculator.BuildEnabledTemplateBoards(store.Config, displayCycle));
			board = CycleTaskCalculator.BuildEnabledSummaryBoard(store.Config, displayCycle);
			hudRowData.Clear();
			hudRowData.AddRange(CycleTaskCalculator.BuildHudRows(store.Config, displayCycle));
			if (dropdownRoot != null && dropdownRoot.gameObject.activeSelf)
			{
				RebuildDropdownContent();
				UiComponents.FinalizeLayout(dropdownRoot, dropdownContent);
				LayoutHud(true);
			}
			UpdateCapsuleVisual();
			return board;
		}

		internal CycleTaskBoard RefreshBoardNow()
		{
			if (cleanedUp)
				return null;
			return RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
		}

		internal void RefreshFromStore()
		{
			if (cleanedUp)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			if (lastAppliedVisibility != store.Config.HudVisible)
				ApplyHudVisibility(store.Config.HudVisible);
			UpdateCapsuleVisual();
			LayoutHud(true);
		}

		private void UpdateCapsuleVisual()
		{
			if (hudRows.Count == 0 || store == null || store.Config == null)
				return;
			double now = Time.unscaledTime;
			int enabledCount = enabledBoards.Count;
			int visibleRows = CycleCountdownHudLayout.ClampVisibleRowCount(hudRowData.Count);
			for (int i = 0; i < hudRows.Count; i++)
			{
				HudRowView view = hudRows[i];
				bool active = i < visibleRows && i < hudRowData.Count;
				if (view.Row.gameObject.activeSelf != active)
					view.Row.gameObject.SetActive(active);
				if (!active)
					continue;
				CycleHudRow row = i < hudRowData.Count ? hudRowData[i] : null;
				bool overdue = row != null && row.HasPending && row.Display != null
					&& (row.IsOverdue || row.Display.IsOverdue);
				float pulse = CycleCountdownHudPalette.CapsuleRowPulse(row, now);
				CycleRgb rgb = CycleCountdownHudPalette.CapsuleRowBackground(row, now);
				view.Background.color = CycleCountdownUiSupport.ToColor(rgb, CycleCountdownHudPalette.CapsuleBackgroundAlpha);
				if (view.Outline != null)
				{
					CycleRgb highlight = CycleCountdownHudPalette.CapsuleOutline(rgb, overdue, pulse);
					view.Outline.effectColor = CycleCountdownUiSupport.ToColor(highlight, CycleCountdownHudPalette.CapsuleOutlineAlpha);
				}
				view.LeftColumnImage.color = CycleCountdownUiSupport.ToColor(
					CycleCountdownHudPalette.CapsuleClockBackground(rgb), CycleCountdownHudPalette.CapsuleClockBackgroundAlpha);
				if (i == 0)
					view.LeftColumnLabel.color = CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleClockForeground(), 1f);
				else
				{
					view.LeftColumnLabel.text = row != null && !string.IsNullOrEmpty(row.LeftColumnText)
						? row.LeftColumnText : "—";
					view.LeftColumnLabel.color = CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleClockForeground(), 1f);
				}
				CycleRgb badgeRgb = CycleCountdownHudPalette.CapsuleBadgeBackground(rgb, overdue, pulse);
				view.BadgeImage.color = CycleCountdownUiSupport.ToColor(
					badgeRgb, CycleCountdownHudPalette.CapsuleBadgeBackgroundAlpha);
				view.BadgeLabel.text = CycleTaskCalculator.BuildHudRowCountdownText(row);
				view.BadgeLabel.color = CycleCountdownUiSupport.ToColor(
					CycleCountdownHudPalette.CapsuleBadgeForeground(rgb, overdue, pulse), 1f);
				view.TitleLabel.text = CycleTaskCalculator.BuildHudRowTitle(row, enabledCount);
				view.TitleLabel.color = CycleCountdownUiSupport.ToColor(
					CycleCountdownHudPalette.CapsuleTitleForeground(), 1f);
			}
			if (capsuleImage != null)
				capsuleImage.color = new Color(0f, 0f, 0f, 0.001f);
		}

		private void UpdateClockLabel()
		{
			if (hudRows.Count == 0 || hudRows[0].LeftColumnLabel == null)
				return;
			System.DateTime now = System.DateTime.Now;
			int minuteKey = now.Hour * 60 + now.Minute;
			if (minuteKey == lastClockMinuteKey)
				return;
			lastClockMinuteKey = minuteKey;
			hudRows[0].LeftColumnLabel.text = CycleTaskCalculator.FormatCurrentTime24Hour(now);
		}

		private void EvaluateCycle(bool isInitialCheck)
		{
			if (cleanedUp || board == null || planner == null)
				return;
			if (OniPlusMainScreen.IsPanelOpen)
			{
				reminderDeferredForMain = board.HasOverduePending;
				UpdateCapsuleVisual();
				return;
			}
			if (!board.HasOverduePending)
				reminderDeferredForMain = false;
			CycleReminderDecision decision = planner.OnCycleCheck(board, lastDisplayCycle, isInitialCheck);
			ApplyReminderDecision(decision);
			UpdateCapsuleVisual();
		}

		private void ApplyReminderDecision(CycleReminderDecision decision)
		{
			if (cleanedUp)
				return;
			if (!decision.OpenDecision)
				return;
			if (CycleCountdownSettingsScreen.IsOpen || CycleCountdownDecisionDialog.IsOpen || OniPlusMainScreen.IsPanelOpen)
				return;
			OpenDecisionInternal(decision.PauseGame);
		}

		private void PauseIfNeeded()
		{
			try
			{
				SpeedControlScreen speed = SpeedControlScreen.Instance;
				if (speed != null && !speed.IsPaused)
				{
					speed.Pause(false, false);
					Debug.Log("[OniPlus] CycleCountdown auto-paused the colony for overdue tasks.");
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown auto-pause failed: " + ex.Message);
			}
		}

		private void OpenDecisionInternal(bool pauseIfNeeded)
		{
			if (cleanedUp || CycleCountdownDecisionDialog.IsOpen || OniPlusMainScreen.IsPanelOpen)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			if (board == null || !board.HasOverduePending)
				return;
			if (pauseIfNeeded)
				PauseIfNeeded();
			hover.ForceClose();
			HideDropdown();
			if (CycleCountdownDecisionDialog.Open(this, store, planner))
			{
				planner.OnDecisionOpened();
				ApplyModalCanvasSuppression(true);
			}
		}

		private void OpenSettingsInternal()
		{
			if (cleanedUp || store == null || planner == null)
				return;
			if (CycleCountdownDecisionDialog.IsOpen)
			{
				CycleCountdownDecisionDialog.CloseForCleanup();
				CycleTaskBoard refreshed = RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
				planner.OnDecisionClosed(refreshed);
			}
			hover.ForceClose();
			HideDropdown();
			closedMainForSettings = true;
			try
			{
				OniPlusMainScreen.CloseIfOpen();
			}
			finally
			{
				closedMainForSettings = false;
			}
			planner.SetSettingsOpen(true);
			if (CycleCountdownSettingsScreen.Open(this, store, planner))
			{
				ApplyModalCanvasSuppression(true);
			}
			else
			{
				planner.SetSettingsOpen(false);
				ApplyModalCanvasSuppression(IsExplicitModalState());
				Debug.LogWarning("[OniPlus] CycleCountdown settings screen could not be opened.");
			}
		}

		private void PrepareForMainScreenInternal()
		{
			hover.ForceClose();
			HideDropdown();
			CancelDrag();
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			planner.SetSettingsOpen(false);
			planner.OnDecisionClosed(board);
			reminderDeferredForMain = board != null && board.HasOverduePending;
			ApplyModalCanvasSuppression(true);
			UpdateCapsuleVisual();
		}

		internal void NotifySettingsClosed(bool allowAutoDecision)
		{
			if (cleanedUp || store == null || planner == null)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			if (allowAutoDecision)
			{
				CycleReminderDecision decision = planner.OnSettingsClosed(board, lastDisplayCycle);
				ApplyReminderDecision(decision);
				if (reminderDeferredForMain && board != null && board.HasOverduePending && !planner.DecisionOpen
					&& !CycleCountdownDecisionDialog.IsOpen && !OniPlusMainScreen.IsPanelOpen)
				{
					reminderDeferredForMain = false;
					EvaluateCycle(false);
				}
				else if (planner.DecisionOpen || !board.HasOverduePending)
				{
					reminderDeferredForMain = false;
				}
			}
			else
			{
				planner.SetSettingsOpen(false);
			}
			UpdateCapsuleVisual();
			ApplyModalCanvasSuppression(IsExplicitModalState());
		}

		internal void NotifyDecisionClosed()
		{
			if (cleanedUp || store == null || planner == null)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			planner.OnDecisionClosed(board);
			UpdateCapsuleVisual();
			ApplyModalCanvasSuppression(IsExplicitModalState());
		}

		internal CycleTaskBoard HandleDecisionAction()
		{
			if (cleanedUp)
				return null;
			CycleTaskBoard refreshed = RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			UpdateCapsuleVisual();
			return refreshed;
		}

		private void LayoutHud(bool forceLayout)
		{
			if (canvasRect == null || capsuleRect == null || store == null || store.Config == null)
				return;
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			if (canvasW < 2f || canvasH < 2f)
				return;
			CycleHudSize capsuleSize = CycleCountdownHudLayout.CapsuleSize(canvasW);
			float capsuleWidth = capsuleSize.Width;
			float capsuleHeight = CycleCountdownHudLayout.CapsuleStackHeight(hudRowData.Count);
			if (Mathf.Abs(capsuleRect.sizeDelta.x - capsuleWidth) > 0.5f || Mathf.Abs(capsuleRect.sizeDelta.y - capsuleHeight) > 0.5f)
				capsuleRect.sizeDelta = new Vector2(capsuleWidth, capsuleHeight);
			int visibleRows = CycleCountdownHudLayout.ClampVisibleRowCount(hudRowData.Count);
			for (int i = 0; i < hudRows.Count; i++)
			{
				HudRowView view = hudRows[i];
				if (view.Row == null)
					continue;
				view.Row.sizeDelta = new Vector2(capsuleWidth, CycleCountdownHudLayout.CapsuleHeight);
				view.Row.anchoredPosition = new Vector2(0f, -CycleCountdownHudLayout.CapsuleRowTopOffset(i));
				bool active = i < visibleRows;
				if (view.Row.gameObject.activeSelf != active)
					view.Row.gameObject.SetActive(active);
			}

			if (!capsulePressing)
			{
				float rangeX = Mathf.Max(1f, canvasW - capsuleWidth);
				float rangeY = Mathf.Max(1f, canvasH - capsuleHeight);
				Vector2 desired;
				if (store.Config.HudHasCustomPosition)
				{
					desired = new Vector2(CycleTaskCalculator.Clamp01(store.Config.HudXRatio) * rangeX,
						CycleTaskCalculator.Clamp01(store.Config.HudYRatio) * rangeY);
				}
				else
				{
					desired = new Vector2(rangeX * 0.5f, canvasH - ComputeTopInset(canvasH) - capsuleHeight);
				}
				desired.x = Mathf.Clamp(desired.x, EdgeMargin, Mathf.Max(EdgeMargin, canvasW - capsuleWidth - EdgeMargin));
				desired.y = Mathf.Clamp(desired.y, EdgeMargin, Mathf.Max(EdgeMargin, canvasH - capsuleHeight - EdgeMargin));
				if (forceLayout || (capsuleRect.anchoredPosition - desired).sqrMagnitude > 0.01f)
					capsuleRect.anchoredPosition = desired;
			}
			else
			{
				Vector2 current = capsuleRect.anchoredPosition;
				current.x = Mathf.Clamp(current.x, EdgeMargin, Mathf.Max(EdgeMargin, canvasW - capsuleWidth - EdgeMargin));
				current.y = Mathf.Clamp(current.y, EdgeMargin, Mathf.Max(EdgeMargin, canvasH - capsuleHeight - EdgeMargin));
				capsuleRect.anchoredPosition = current;
			}

			capsuleHoverRect = new Rect(capsuleRect.anchoredPosition.x, capsuleRect.anchoredPosition.y, capsuleWidth, capsuleHeight);
			if (dropdownRoot != null && dropdownRoot.gameObject.activeSelf)
				PlaceDropdown(canvasW, canvasH);
		}

		private float ComputeTopInset(float canvasH)
		{
			float clearance = 0f;
			TopLeftControlScreen topLeft = TopLeftControlScreen.Instance;
			if (topLeft != null)
				AccumulateTopClearance(topLeft.transform as RectTransform, canvasH, ref clearance);
			NotificationScreen notification = NotificationScreen.Instance;
			if (notification != null)
				AccumulateTopClearance(notification.transform as RectTransform, canvasH, ref clearance);
			if (clearance <= 0f)
				return Mathf.Min(DefaultTopInset, canvasH * 0.15f);
			return Mathf.Clamp(clearance + 10f, 64f, Mathf.Max(64f, canvasH * 0.28f));
		}

		private void AccumulateTopClearance(RectTransform target, float canvasH, ref float clearance)
		{
			Rect rect;
			if (!TryGetLocalRect(target, out rect))
				return;
			if (rect.height < 0.5f || rect.height > canvasH * 0.30f || rect.yMax < canvasH * 0.75f)
				return;
			float fromTop = canvasH - rect.yMin;
			if (fromTop > clearance)
				clearance = fromTop;
		}

		private bool TryGetLocalRect(RectTransform target, out Rect result)
		{
			result = new Rect();
			if (target == null || canvasRect == null || !target.gameObject.activeInHierarchy)
				return false;
			target.GetWorldCorners(cornerBuffer);
			float offsetX = canvasRect.pivot.x * canvasRect.rect.width;
			float offsetY = canvasRect.pivot.y * canvasRect.rect.height;
			float minX = float.MaxValue;
			float minY = float.MaxValue;
			float maxX = float.MinValue;
			float maxY = float.MinValue;
			for (int i = 0; i < 4; i++)
			{
				Vector3 local = canvasRect.InverseTransformPoint(cornerBuffer[i]);
				float x = local.x + offsetX;
				float y = local.y + offsetY;
				if (x < minX) minX = x;
				if (x > maxX) maxX = x;
				if (y < minY) minY = y;
				if (y > maxY) maxY = y;
			}
			if (maxX - minX < 0.5f || maxY - minY < 0.5f)
				return false;
			result = Rect.MinMaxRect(minX, minY, maxX, maxY);
			return true;
		}

		private void PlaceDropdown(float canvasW, float canvasH)
		{
			float width = Mathf.Min(dropdownWidth, CycleCountdownHudLayout.DropdownWidth(canvasW));
			float height = Mathf.Min(dropdownHeight, Mathf.Max(CycleCountdownHudLayout.DropdownMinHeight, canvasH - EdgeMargin * 2f));
			float capX = capsuleRect.anchoredPosition.x;
			float capY = capsuleRect.anchoredPosition.y;
			float capW = capsuleRect.sizeDelta.x;
			float capH = capsuleRect.sizeDelta.y;
			float x = Mathf.Clamp(capX + (capW - width) * 0.5f, EdgeMargin, Mathf.Max(EdgeMargin, canvasW - width - EdgeMargin));
			float belowY = CycleCountdownHudLayout.DropdownBelowY(capY, height, HoverGap);
			bool below = belowY >= EdgeMargin;
			float y = below ? belowY : Mathf.Clamp(CycleCountdownHudLayout.DropdownAboveY(capY + capH, height, HoverGap),
				EdgeMargin, Mathf.Max(EdgeMargin, canvasH - height - EdgeMargin));
			dropdownRoot.sizeDelta = new Vector2(width, height);
			dropdownRoot.anchoredPosition = new Vector2(x, y);
			dropdownHoverRect = new Rect(x, y, width, height);
			float capMinX = capX;
			float capMaxX = capX + capW;
			float bridgeMinX = Mathf.Max(capMinX, x) + 6f;
			float bridgeMaxX = Mathf.Min(capMaxX, x + width) - 6f;
			if (bridgeMaxX <= bridgeMinX)
			{
				float center = (capX + capW * 0.5f + x + width * 0.5f) * 0.5f;
				bridgeMinX = center - 20f;
				bridgeMaxX = center + 20f;
			}
			float bridgeMinY = below ? y + height : capY + capH;
			float bridgeMaxY = below ? capY : y;
			if (bridgeMaxY < bridgeMinY)
				bridgeMaxY = bridgeMinY;
			bridgeHoverRect = Rect.MinMaxRect(
				Mathf.Clamp(bridgeMinX, 0f, canvasW), Mathf.Clamp(bridgeMinY, 0f, canvasH),
				Mathf.Clamp(bridgeMaxX, 0f, canvasW), Mathf.Clamp(bridgeMaxY, 0f, canvasH));
		}

		private void UpdatePointerInteraction()
		{
			if (store == null || store.Config == null || !store.Config.HudVisible || capsuleRect == null)
				return;
			if (IsHudInteractionBlocked())
			{
				if (capsulePressing)
					CancelDrag();
				if (hover.IsOpen)
				{
					hover.ForceClose();
					HideDropdown();
				}
				return;
			}
			if (capsulePressing)
				return;
			Vector2 mouse = Input.mousePosition;
			Vector2 pointer = ScreenToCanvasLocal(mouse);
			bool overCapsule = InsideExpanded(capsuleHoverRect, pointer, 2f);
			bool overDropdown = hover.IsOpen && (InsideExpanded(dropdownHoverRect, pointer, 1f) || InsideExpanded(bridgeHoverRect, pointer, 1f));
			bool overHoverArea = overCapsule || overDropdown;
			bool foreignCovered = overHoverArea && IsPointerCoveredByForeignUI(mouse);
			if (CycleCountdownPointerPolicy.ShouldCloseHoverForForeignCoverage(IsExplicitModalState(), foreignCovered))
			{
				if (hover.IsOpen)
				{
					hover.ForceClose();
					HideDropdown();
				}
				return;
			}
			bool inside = overCapsule || overDropdown;
			if (inside)
			{
				if (!hover.IsOpen)
				{
					hover.Enter();
					ShowDropdown();
				}
				else
				{
					hover.Stay();
				}
			}
			else if (hover.IsOpen)
			{
				if (hover.Tick(false, Time.unscaledDeltaTime))
					HideDropdown();
			}
		}

		private bool IsHudInteractionBlocked()
		{
			if (cleanedUp || store == null || store.Config == null || !store.Config.HudVisible
				|| capsuleRect == null || !capsuleRootActive())
				return true;
			return IsExplicitModalState();
		}

		private bool IsPointerCoveredByForeignUI(Vector2 screenPoint)
		{
			UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
			if (eventSystem == null)
				return false;
			PointerEventData pointerData = new PointerEventData(eventSystem) { position = screenPoint };
			raycastResults.Clear();
			eventSystem.RaycastAll(pointerData, raycastResults);
			for (int i = 0; i < raycastResults.Count; i++)
			{
				GameObject hit = raycastResults[i].gameObject;
				if (hit == null)
					continue;
				return CycleCountdownPointerPolicy.IsPointerCoveredByForeignUi(true, IsOwnHudHierarchy(hit.transform));
			}
			return CycleCountdownPointerPolicy.IsPointerCoveredByForeignUi(false, false);
		}

		private bool IsOwnHudHierarchy(Transform target)
		{
			return IsSameOrChild(target, hudRootRect)
				|| IsSameOrChild(target, capsuleRect)
				|| IsSameOrChild(target, dropdownRoot);
		}

		private static bool IsSameOrChild(Transform target, Transform root)
		{
			return target != null && root != null && (target == root || target.IsChildOf(root));
		}

		internal void HandleCapsulePointerDown(PointerEventData eventData)
		{
			if (eventData == null || capsuleRect == null)
				return;
			if (eventData.button != PointerEventData.InputButton.Left)
				return;
			eventData.useDragThreshold = false;
			eventData.Use();
			if (!CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(IsHudInteractionBlocked()))
				return;
			BeginDrag(eventData.position);
		}

		internal void HandleCapsulePointerDrag(PointerEventData eventData)
		{
			if (eventData == null || !capsulePressing || eventData.button != PointerEventData.InputButton.Left)
				return;
			eventData.Use();
			if (!CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(IsHudInteractionBlocked()))
			{
				CancelDrag();
				return;
			}
			UpdateDragPosition(eventData.position);
		}

		internal void HandleCapsulePointerUp(PointerEventData eventData)
		{
			if (eventData == null || !capsulePressing || eventData.button != PointerEventData.InputButton.Left)
				return;
			eventData.Use();
			if (!CycleCountdownPointerPolicy.ShouldAcceptCapsulePointer(IsHudInteractionBlocked()))
			{
				CancelDrag();
				return;
			}
			EndDrag();
		}

		internal void ClearPointerState()
		{
			capsulePressing = false;
			dragMoved = false;
		}

		private static bool InsideExpanded(Rect rect, Vector2 point, float padding)
		{
			return point.x >= rect.xMin - padding && point.x <= rect.xMax + padding
				&& point.y >= rect.yMin - padding && point.y <= rect.yMax + padding;
		}

		private void BeginDrag(Vector2 mouse)
		{
			if (capsuleRect == null)
				return;
			capsulePressing = true;
			dragMoved = false;
			dragStartMouse = mouse;
			dragStartPosition = capsuleRect.anchoredPosition;
			if (hover.IsOpen)
			{
				hover.ForceClose();
				HideDropdown();
			}
		}

		private void UpdateDragPosition(Vector2 mouse)
		{
			if (!capsulePressing)
				return;
			Vector2 delta = mouse - dragStartMouse;
			if (!dragMoved && delta.sqrMagnitude >= DragThresholdPx * DragThresholdPx)
				dragMoved = true;
			if (!dragMoved)
				return;
			if (canvasRect == null || capsuleRect == null)
				return;
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			float capsuleWidth = capsuleRect.sizeDelta.x;
			float capsuleHeight = capsuleRect.sizeDelta.y;
			Vector2 localDelta = ScreenDeltaToLocal(delta);
			Vector2 position = dragStartPosition + localDelta;
			position.x = Mathf.Clamp(position.x, EdgeMargin, Mathf.Max(EdgeMargin, canvasW - capsuleWidth - EdgeMargin));
			position.y = Mathf.Clamp(position.y, EdgeMargin, Mathf.Max(EdgeMargin, canvasH - capsuleHeight - EdgeMargin));
			capsuleRect.anchoredPosition = position;
			capsuleHoverRect = new Rect(position.x, position.y, capsuleWidth, capsuleHeight);
		}

		private void EndDrag()
		{
			bool moved = dragMoved;
			capsulePressing = false;
			dragMoved = false;
			if (moved)
			{
				SaveCurrentPosition();
				return;
			}
			if (!cleanedUp)
				HandleCapsuleClick();
		}

		private void CancelDrag()
		{
			bool moved = dragMoved;
			capsulePressing = false;
			dragMoved = false;
			if (moved)
				SaveCurrentPosition();
		}

		private void SaveCurrentPosition()
		{
			if (store == null || canvasRect == null || capsuleRect == null)
				return;
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			float rangeX = Mathf.Max(1f, canvasW - capsuleRect.sizeDelta.x);
			float rangeY = Mathf.Max(1f, canvasH - capsuleRect.sizeDelta.y);
			float nx = Mathf.Clamp01(capsuleRect.anchoredPosition.x / rangeX);
			float ny = Mathf.Clamp01(capsuleRect.anchoredPosition.y / rangeY);
			bool saved = store.SetHudPosition(nx, ny);
			if (!saved)
				Debug.LogWarning("[OniPlus] CycleCountdown HUD position save warning: " + store.LastError);
			else
				Debug.Log("[OniPlus] CycleCountdown HUD position saved: x=" + nx.ToString("0.000") + " y=" + ny.ToString("0.000"));
		}

		private void HandleCapsuleClick()
		{
			if (cleanedUp || store == null || IsHudInteractionBlocked())
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			if (board != null && board.HasOverduePending)
				OpenDecisionInternal(true);
			else
				OpenSettingsInternal();
		}

		private Vector2 ScreenToCanvasLocal(Vector2 screenPoint)
		{
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			canvasRect.GetWorldCorners(cornerBuffer);
			Vector3 bottomLeft = cornerBuffer[0];
			Vector3 topRight = cornerBuffer[2];
			float screenW = topRight.x - bottomLeft.x;
			float screenH = topRight.y - bottomLeft.y;
			if (Mathf.Abs(screenW) < 0.01f || Mathf.Abs(screenH) < 0.01f)
			{
				float u = Screen.width > 0 ? screenPoint.x / Screen.width : 0f;
				float v = Screen.height > 0 ? screenPoint.y / Screen.height : 0f;
				return new Vector2(u * canvasW, v * canvasH);
			}
			return new Vector2((screenPoint.x - bottomLeft.x) / screenW * canvasW, (screenPoint.y - bottomLeft.y) / screenH * canvasH);
		}

		private Vector2 ScreenDeltaToLocal(Vector2 screenDelta)
		{
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			canvasRect.GetWorldCorners(cornerBuffer);
			Vector3 bottomLeft = cornerBuffer[0];
			Vector3 topRight = cornerBuffer[2];
			float screenW = topRight.x - bottomLeft.x;
			float screenH = topRight.y - bottomLeft.y;
			if (Mathf.Abs(screenW) < 0.01f)
				screenW = Screen.width;
			if (Mathf.Abs(screenH) < 0.01f)
				screenH = Screen.height;
			float scaleX = screenW > 0.01f ? canvasW / screenW : 1f;
			float scaleY = screenH > 0.01f ? canvasH / screenH : 1f;
			return new Vector2(screenDelta.x * scaleX, screenDelta.y * scaleY);
		}
	}
}
