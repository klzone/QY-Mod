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
		private static CycleTaskStore sessionStore;
		private static CycleReminderPlanner sessionPlanner;
		private static bool sessionInitialCheckDone;
		private static bool sessionReminderDeferredForMain;
		private static FieldInfo fullscreenActiveScreenField;
		private static FieldInfo fullscreenScreenDataScreenField;

		private RectTransform canvasRect;
		private RectTransform hudRootRect;
		private Component hudCanvas;
		private GraphicRaycaster hudRaycaster;
		private RectTransform capsuleRect;
		private Image capsuleImage;
		private RectTransform clockRect;
		private Image clockImage;
		private TextMeshProUGUI clockLabel;
		private RectTransform taskStackRect;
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
		private bool initialized;
		private CycleCountdownHudUpdateDriver driver;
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

		internal static CycleCountdownHud CurrentInstance
		{
			get
			{
				CycleCountdownHud instance = Instance;
				if (ReferenceEquals(instance, null) || instance == null || instance.cleanedUp)
					return null;
				return instance;
			}
		}

		internal bool IsHudVisibleConfigured
		{
			get { return store != null && store.Config != null && store.Config.HudVisible; }
		}

		internal bool IsReloadBusy
		{
			get
			{
				return CycleHudReloadPolicy.IsReloadBusy(capsulePressing, hover.IsOpen, IsExplicitModalState());
			}
		}

		internal static CycleHudHealthSnapshot CaptureHealthSnapshot()
		{
			var snapshot = new CycleHudHealthSnapshot();
			CycleCountdownHud instance = CurrentInstance;
			if (instance == null)
				return snapshot;
			snapshot.InstanceAlive = true;
			try
			{
				snapshot.RootAlive = instance.hudRootRect != null && instance.hudRootRect.gameObject != null;
				snapshot.RootActiveInHierarchy = snapshot.RootAlive && instance.hudRootRect.gameObject.activeInHierarchy;
				snapshot.CapsuleAlive = instance.capsuleRect != null && instance.capsuleRect.gameObject != null;
				snapshot.CapsuleActiveInHierarchy = snapshot.CapsuleAlive && instance.capsuleRect.gameObject.activeInHierarchy;
				snapshot.CanvasAlive = instance.hudCanvas != null;
				snapshot.CanvasEnabled = snapshot.CanvasAlive
					&& (!(instance.hudCanvas is Behaviour canvasBehaviour) || canvasBehaviour.enabled);
				snapshot.RaycasterAlive = instance.hudRaycaster != null;
				snapshot.DriverAlive = instance.driver != null && instance.driver.gameObject != null;
				if (snapshot.RootAlive)
				{
					Vector3 rootScale = instance.hudRootRect.localScale;
					snapshot.RootScaleX = rootScale.x;
					snapshot.RootScaleY = rootScale.y;
					snapshot.RootScaleZ = rootScale.z;
				}
				if (snapshot.CapsuleAlive)
				{
					Rect capsuleRectSize = instance.capsuleRect.rect;
					snapshot.CapsuleWidth = capsuleRectSize.width;
					snapshot.CapsuleHeight = capsuleRectSize.height;
					Vector3 capsuleScale = instance.capsuleRect.localScale;
					snapshot.CapsuleScaleX = capsuleScale.x;
					snapshot.CapsuleScaleY = capsuleScale.y;
					snapshot.CapsuleScaleZ = capsuleScale.z;
				}
				if (snapshot.RootAlive && snapshot.CapsuleAlive && instance.canvasRect != null)
				{
					Rect canvasRectSize = instance.canvasRect.rect;
					Vector2 anchoredPosition = instance.capsuleRect.anchoredPosition;
					snapshot.GeometryAvailable = true;
					snapshot.CanvasWidth = canvasRectSize.width;
					snapshot.CanvasHeight = canvasRectSize.height;
					snapshot.AnchoredX = anchoredPosition.x;
					snapshot.AnchoredY = anchoredPosition.y;
				}
			}
			catch
			{
				snapshot.InstanceAlive = false;
			}
			return snapshot;
		}

		internal CycleHudDiagnosticSnapshot CaptureDiagnosticSnapshot(string stage, string reason)
		{
			var snapshot = new CycleHudDiagnosticSnapshot
			{
				Stage = stage ?? string.Empty,
				Reason = reason ?? string.Empty,
				HudVisible = store != null && store.Config != null && store.Config.HudVisible,
				RowCount = hudRowData != null ? hudRowData.Count : 0
			};
			try
			{
				snapshot.NativeModal = GetNativeModalState();
				Transform parent = hudRootRect != null ? hudRootRect.parent : null;
				snapshot.ParentName = parent != null ? parent.name : "n/a";
				snapshot.ParentActive = parent != null && parent.gameObject != null && parent.gameObject.activeInHierarchy;
				snapshot.HudCanvasEnabled = hudCanvas is Behaviour canvasBehaviour && canvasBehaviour.enabled;
				if (capsuleRect != null)
				{
					Vector2 anchored = capsuleRect.anchoredPosition;
					Rect rect = capsuleRect.rect;
					snapshot.AnchoredX = anchored.x;
					snapshot.AnchoredY = anchored.y;
					snapshot.RectWidth = rect.width;
					snapshot.RectHeight = rect.height;
				}
				if (canvasRect != null)
				{
					Rect canvasSize = canvasRect.rect;
					snapshot.CanvasWidth = canvasSize.width;
					snapshot.CanvasHeight = canvasSize.height;
				}
			}
			catch
			{
			}
			return snapshot;
		}

		internal static void LogHudDiagnostic(CycleCountdownHud hud, string stage, string reason)
		{
			if (hud == null)
				return;
			try
			{
				Debug.Log(CycleHudReloadPolicy.FormatHudDiagnostic(hud.CaptureDiagnosticSnapshot(stage, reason)));
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD diagnostic log failed: " + ex.Message);
			}
		}

		internal static void EnsureCreated()
		{
			GameObject go = null;
			GameObject driverGo = null;
			CycleCountdownHudUpdateDriver createdDriver = null;
			CycleCountdownHud created = null;
			try
			{
				if (Game.Instance == null)
					return;
				CycleCountdownHud existing = Instance;
				if (existing != null)
				{
					try { existing.EnsureRuntimeRoot(); }
					catch (Exception ex) { Debug.LogWarning("[OniPlus] CycleCountdown HUD runtime root recovery warning: " + ex.Message); }
					if (IsRuntimeUsable(existing))
						return;
					ReleaseStaleInstance(existing);
				}
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return;
				RectTransform canvas = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				if (canvas == null)
					return;
				driverGo = new GameObject("OniPlusCycleCountdownHudDriver", typeof(RectTransform));
				driverGo.transform.SetParent(manager.ssOverlayCanvas.transform, false);
				createdDriver = driverGo.AddComponent<CycleCountdownHudUpdateDriver>();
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
				created = go.AddComponent<CycleCountdownHud>();
				createdDriver.Owner = created;
				created.Initialize(canvas, hudRoot, raycaster, createdDriver);
				created.initialized = true;
				Instance = created;
			}
			catch (Exception ex)
			{
				if (ReferenceEquals(Instance, created))
					Instance = null;
				if (created != null)
				{
					created.initialized = false;
					if (!created.cleanedUp)
					{
						created.cleanedUp = true;
						try { created.CleanupInternal(); } catch { }
					}
					created.driver = null;
				}
				if (createdDriver != null)
					createdDriver.Owner = null;
				if (driverGo != null)
				{
					try { UnityEngine.Object.Destroy(driverGo); } catch { }
				}
				if (go != null)
				{
					try { UnityEngine.Object.Destroy(go); } catch { }
				}
				Debug.LogError("[OniPlus] CycleCountdown HUD creation failed: " + ex);
			}
		}

		private static bool IsRuntimeUsable(CycleCountdownHud instance)
		{
			if (ReferenceEquals(instance, null) || instance == null)
				return false;
			return CycleCountdownRuntimeSafety.IsHudRuntimeUsable(
				true,
				instance.cleanedUp,
				instance.initialized,
				instance.hudRootRect != null && instance.hudRootRect.gameObject != null,
				instance.capsuleRect != null && instance.capsuleRect.gameObject != null,
				instance.hudCanvas != null,
				instance.hudRaycaster != null,
				instance.driver != null && instance.driver.gameObject != null);
		}

		/// <summary>
		/// Destroys the current HUD hierarchy, Canvas, raycaster, rows, dropdown and
		/// update driver, then rebuilds everything from scratch under
		/// GameScreenManager.ssOverlayCanvas. The active session store and reminder
		/// planner are carried across so task progress and already-handled cycle
		/// reminders are never reset or replayed.
		/// </summary>
		internal static CycleCountdownHud ForceReloadHud()
		{
			return ForceReloadHud("manual");
		}

		internal static CycleCountdownHud ForceReloadHud(string reason)
		{
			return ForceReloadHud(reason, null);
		}

		internal static CycleCountdownHud ForceReloadHud(string reason, CycleTaskStore preferredStore)
		{
			GameObject go = null;
			GameObject driverGo = null;
			CycleCountdownHudUpdateDriver createdDriver = null;
			CycleCountdownHud created = null;
			try
			{
				if (Game.Instance == null)
					return null;
				CycleCountdownHud old = Instance;
				CycleTaskStore carriedStore = preferredStore ?? (old != null ? old.store : null) ?? sessionStore;
				CycleReminderPlanner carriedPlanner = old != null ? old.planner : sessionPlanner;
				bool carriedInitialCheckDone = old != null ? old.initialCheckDone : sessionInitialCheckDone;
				bool carriedReminderDeferredForMain = old != null ? old.reminderDeferredForMain : sessionReminderDeferredForMain;
				Instance = null;
				if (old != null)
				{
					try { old.DetachForReload(); }
					catch (Exception ex) { Debug.LogWarning("[OniPlus] CycleCountdown HUD old instance detach warning: " + ex.Message); }
				}
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
				{
					Debug.LogWarning("[OniPlus] CycleCountdown HUD rebuild skipped: overlay canvas unavailable.");
					return null;
				}
				RectTransform canvas = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				if (canvas == null)
					return null;
				driverGo = new GameObject("OniPlusCycleCountdownHudDriver", typeof(RectTransform));
				driverGo.transform.SetParent(manager.ssOverlayCanvas.transform, false);
				createdDriver = driverGo.AddComponent<CycleCountdownHudUpdateDriver>();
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
				GraphicRaycaster raycaster = go.AddComponent<GraphicRaycaster>();
				created = go.AddComponent<CycleCountdownHud>();
				createdDriver.Owner = created;
				created.Initialize(canvas, hudRoot, raycaster, createdDriver, carriedStore, carriedPlanner,
					carriedInitialCheckDone, carriedReminderDeferredForMain);
				created.initialized = true;
				Instance = created;
				try { CycleCountdownSettingsScreen.RebindHud(created); } catch { }
				try { CycleCountdownDecisionDialog.RebindHud(created); } catch { }
				try { CycleCountdownHudGuard.NotifyReloaded(); } catch { }
				Debug.Log("[OniPlus] CycleCountdown HUD rebuilt (" + reason + "). Config="
					+ (created.store != null ? created.store.FilePath : "n/a"));
				LogHudDiagnostic(created, "reload", reason);
				return created;
			}
			catch (Exception ex)
			{
				if (ReferenceEquals(Instance, created))
					Instance = null;
				if (created != null)
				{
					created.initialized = false;
					if (!created.cleanedUp)
					{
						created.cleanedUp = true;
						try { created.CleanupInternal(); } catch { }
					}
					created.driver = null;
				}
				if (createdDriver != null)
					createdDriver.Owner = null;
				if (driverGo != null)
				{
					try { UnityEngine.Object.Destroy(driverGo); } catch { }
				}
				if (go != null)
				{
					try { UnityEngine.Object.Destroy(go); } catch { }
				}
				Debug.LogError("[OniPlus] CycleCountdown HUD rebuild failed: " + ex);
				return null;
			}
		}

		private static void ReleaseStaleInstance(CycleCountdownHud instance)
		{
			if (ReferenceEquals(Instance, instance))
				Instance = null;
			if (ReferenceEquals(instance, null))
				return;
			try
			{
				instance.initialized = false;
				if (instance != null && !instance.cleanedUp)
				{
					instance.cleanedUp = true;
					instance.CleanupInternal();
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD stale cleanup warning: " + ex.Message);
			}
			try
			{
				if (instance != null && instance.gameObject != null)
					UnityEngine.Object.Destroy(instance.gameObject);
			}
			catch
			{
				// Best-effort cleanup of a stale HUD object.
			}
		}

		internal static void DestroyInstance()
		{
			try
			{
				CycleCountdownHud instance = Instance;
				Instance = null;
				sessionStore = null;
				sessionPlanner = null;
				sessionInitialCheckDone = false;
				sessionReminderDeferredForMain = false;
				if (instance != null)
				{
					instance.cleanedUp = true;
					instance.initialized = false;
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
				instance.ApplyModalCanvasSuppression();
				if (!instance.reminderDeferredForMain)
				{
					instance.RecoverVisualState(true);
					return;
				}
				instance.SetReminderDeferredForMain(false);
				instance.RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
				instance.EvaluateCycle(false);
				instance.RecoverVisualState(true);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown main screen close notification warning: " + ex.Message);
			}
		}

		internal static void NotifySettingsClosedCurrent(bool allowAutoDecision, CycleCountdownHud preferred = null)
		{
			try
			{
				CycleCountdownHud instance = preferred;
				if (instance == null || instance.cleanedUp)
					instance = Instance;
				if (instance != null && !instance.cleanedUp)
					instance.NotifySettingsClosed(allowAutoDecision);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown settings close notification warning: " + ex.Message);
			}
		}

		internal static void NotifyDecisionClosedCurrent(CycleCountdownHud preferred = null)
		{
			try
			{
				CycleCountdownHud instance = preferred;
				if (instance == null || instance.cleanedUp)
					instance = Instance;
				if (instance != null && !instance.cleanedUp)
					instance.NotifyDecisionClosed();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown decision close notification warning: " + ex.Message);
			}
		}

		private void Initialize(RectTransform canvas, RectTransform hudRoot, GraphicRaycaster raycaster,
			CycleCountdownHudUpdateDriver updateDriver, CycleTaskStore carriedStore = null,
			CycleReminderPlanner carriedPlanner = null, bool carriedInitialCheckDone = false,
			bool carriedReminderDeferredForMain = false)
		{
			canvasRect = canvas;
			hudRootRect = hudRoot;
			hudRaycaster = raycaster;
			driver = updateDriver;
			ConfigureHudCanvas();
			store = carriedStore ?? sessionStore ?? CycleCountdownUiSupport.LoadStore();
			planner = carriedPlanner ?? sessionPlanner ?? new CycleReminderPlanner();
			initialCheckDone = carriedInitialCheckDone || sessionInitialCheckDone;
			reminderDeferredForMain = carriedReminderDeferredForMain || sessionReminderDeferredForMain;
			sessionStore = store;
			sessionPlanner = planner;
			sessionInitialCheckDone = initialCheckDone;
			sessionReminderDeferredForMain = reminderDeferredForMain;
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
			ApplyModalCanvasSuppression();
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

		private void EnsureRuntimeRoot()
		{
			if (cleanedUp)
				return;
			if (hudRootRect == null || capsuleRect == null)
			{
				initialized = false;
				return;
			}
			GameObject rootObject = hudRootRect.gameObject;
			if (rootObject == null)
			{
				initialized = false;
				return;
			}
			if (!rootObject.activeSelf)
				rootObject.SetActive(true);
			if (canvasRect == null)
			{
				GameScreenManager manager = GameScreenManager.Instance;
				RectTransform parentCanvas = manager != null && manager.ssOverlayCanvas != null
					? manager.ssOverlayCanvas.GetComponent<RectTransform>() : null;
				if (parentCanvas != null)
					canvasRect = parentCanvas;
				else if (rootObject.transform.parent != null)
					canvasRect = rootObject.transform.parent as RectTransform;
			}
			if (hudRaycaster == null)
			{
				hudRaycaster = rootObject.GetComponent<GraphicRaycaster>();
				if (hudRaycaster == null)
					hudRaycaster = rootObject.AddComponent<GraphicRaycaster>();
			}
			if (hudCanvas == null || hudCanvas.gameObject != rootObject)
				ConfigureHudCanvas();
			if (hudCanvas == null || hudRaycaster == null)
				initialized = false;
		}

		private void ApplyModalCanvasSuppression()
		{
			if (cleanedUp)
				return;
			EnsureRuntimeRoot();
			bool nativeBlocked = IsNativeModalState();
			bool oniPlusBlocked = IsOniPlusModalState();
			bool canvasEnable = !nativeBlocked;
			bool raycastEnable = !nativeBlocked && !oniPlusBlocked;
			bool changed = false;
			if (hudRaycaster != null && hudRaycaster.enabled != raycastEnable)
			{
				hudRaycaster.enabled = raycastEnable;
				changed = true;
			}
			if (hudCanvas is Behaviour canvasBehaviour && canvasBehaviour.enabled != canvasEnable)
			{
				canvasBehaviour.enabled = canvasEnable;
				changed = true;
			}
			if (canvasEnable && changed)
				RecoverVisualState(true);
		}

		private void RecoverVisualState(bool forceLayout)
		{
			if (cleanedUp || store == null || store.Config == null)
				return;
			EnsureRuntimeRoot();
			if (hudRootRect == null || capsuleRect == null)
				return;
			bool visible = store.Config.HudVisible;
			ApplyHudVisibility(visible);
			if (!visible)
				return;
			LayoutHud(forceLayout);
			UpdateCapsuleVisual();
			UpdateClockLabel();
		}

		private void ApplyHudToggleRecovery(bool visible)
		{
			if (cleanedUp || store == null || store.Config == null)
				return;
			EnsureRuntimeRoot();
			if (capsuleRect == null || store.Config == null)
				return;
			ApplyHudVisibility(visible);
			ApplyModalCanvasSuppression();
			RecoverVisualState(true);
		}

		internal static void RecoverAfterHudToggle(bool visible)
		{
			try
			{
				EnsureCreated();
				CycleCountdownHud instance = Instance;
				if (instance == null || instance.cleanedUp)
				{
					Debug.LogWarning("[OniPlus] CycleCountdown HUD recovery failed: instance unavailable.");
					return;
				}
				instance.ApplyHudToggleRecovery(visible);
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] CycleCountdown HUD recovery after toggle failed: " + ex);
			}
		}

		internal static bool IsNativeModalState()
		{
			return GetNativeModalState().Blocked;
		}

		/// <summary>
		/// Resolves native modal state for both diagnostics and HUD suppression. The
		/// raw native flags are kept for logging, while blocking is based on screens
		/// that are actually active in the hierarchy. ManagementMenu may retain a
		/// stale activeScreen reference after a fullscreen UI closes or is destroyed,
		/// which would otherwise disable the nested HUD Canvas forever and skip every
		/// reload and health check.
		/// </summary>
		private static CycleNativeModalState GetNativeModalState()
		{
			var state = new CycleNativeModalState();
			PauseScreen pause = PauseScreen.Instance;
			if (pause != null)
			{
				try { state.PauseFlag = pause.IsActive(); }
				catch { state.PauseFlag = false; }
				bool pauseHierarchyActive = false;
				try { pauseHierarchyActive = pause.gameObject != null && pause.gameObject.activeInHierarchy; }
				catch { pauseHierarchyActive = false; }
				state.PauseVisible = CycleCountdownRuntimeSafety.ResolvePauseModalVisible(
					state.PauseFlag, pauseHierarchyActive);
			}
			ManagementMenu management = ManagementMenu.Instance;
			if (management != null)
			{
				try { state.FullscreenFlag = management.IsFullscreenUIActive(); }
				catch { state.FullscreenFlag = false; }
				if (state.FullscreenFlag)
				{
					bool activeScreenVisible;
					bool resolved = TryResolveActiveFullscreenScreenVisible(management, out activeScreenVisible);
					state.FullscreenVisible = resolved
						? CycleCountdownRuntimeSafety.ResolveFullscreenModalVisible(true, activeScreenVisible)
						: true;
				}
			}
			return state;
		}

		private static bool TryResolveActiveFullscreenScreenVisible(ManagementMenu management, out bool visible)
		{
			visible = false;
			if (management == null)
				return false;
			try
			{
				Type managementType = management.GetType();
				if (fullscreenActiveScreenField == null || fullscreenActiveScreenField.DeclaringType != managementType)
				{
					fullscreenActiveScreenField = managementType.GetField("activeScreen",
						BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				if (fullscreenActiveScreenField == null)
					return false;
				object screenData = fullscreenActiveScreenField.GetValue(management);
				if (screenData == null)
					return true;
				Type screenDataType = screenData.GetType();
				if (fullscreenScreenDataScreenField == null || fullscreenScreenDataScreenField.DeclaringType != screenDataType)
				{
					fullscreenScreenDataScreenField = screenDataType.GetField("screen",
						BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				}
				if (fullscreenScreenDataScreenField == null)
					return false;
				KScreen screen = fullscreenScreenDataScreenField.GetValue(screenData) as KScreen;
				visible = IsFullscreenScreenVisible(screen);
				return true;
			}
			catch
			{
				return false;
			}
		}

		private static bool IsFullscreenScreenVisible(KScreen screen)
		{
			if (screen == null)
				return false;
			GameObject screenObject = screen.gameObject;
			if (screenObject == null || !screenObject.activeInHierarchy)
				return false;
			// ResearchScreen overrides KScreen.Show(bool) to fade its CanvasGroup
			// instead of toggling its GameObject, so alpha also decides visibility.
			try
			{
				Component canvasGroup = screenObject.GetComponent("CanvasGroup");
				if (canvasGroup != null)
				{
					PropertyInfo alphaProperty = canvasGroup.GetType().GetProperty("alpha",
						BindingFlags.Instance | BindingFlags.Public);
					object alphaValue = alphaProperty != null ? alphaProperty.GetValue(canvasGroup, null) : null;
					if (alphaValue is float && (float)alphaValue <= 0.001f)
						return false;
				}
			}
			catch
			{
			}
			return true;
		}

		private static bool IsOniPlusModalState()
		{
			return OniPlusMainScreen.IsPanelOpen || CycleCountdownSettingsScreen.IsOpen
				|| CycleCountdownDecisionDialog.IsOpen;
		}

		private static bool IsExplicitModalState()
		{
			bool mainPanelOpen = OniPlusMainScreen.IsPanelOpen;
			bool settingsOpen = CycleCountdownSettingsScreen.IsOpen;
			bool decisionOpen = CycleCountdownDecisionDialog.IsOpen;
			CycleNativeModalState nativeState = GetNativeModalState();
			return CycleCountdownPointerPolicy.IsExplicitModalBlocked(
				mainPanelOpen, settingsOpen, decisionOpen, nativeState.PauseVisible, nativeState.FullscreenVisible);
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
				sessionInitialCheckDone = true;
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
			initialized = false;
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
			clockRect = null;
			clockImage = null;
			clockLabel = null;
			taskStackRect = null;
			hudCanvas = null;
			hudRaycaster = null;
			hudRootRect = null;
			lastClockMinuteKey = -1;
			hudRows.Clear();
			hudRowData.Clear();
			enabledBoards.Clear();
			canvasRect = null;
		}

		private void DetachForReload()
		{
			cleanedUp = true;
			initialized = false;
			CleanupInternal();
			CycleCountdownHudUpdateDriver ownedDriver = driver;
			driver = null;
			if (ownedDriver != null)
			{
				ownedDriver.Owner = null;
				try
				{
					if (ownedDriver.gameObject != null)
						UnityEngine.Object.Destroy(ownedDriver.gameObject);
				}
				catch
				{
					// Best-effort cleanup of the HUD update driver during rebuild.
				}
			}
			try
			{
				if (this != null && gameObject != null)
				{
					gameObject.SetActive(false);
					UnityEngine.Object.Destroy(gameObject);
				}
			}
			catch
			{
				// Best-effort cleanup of the old HUD root during rebuild.
			}
		}

		private void OnDestroy()
		{
			if (Instance == this)
				Instance = null;
			initialized = false;
				CycleCountdownHudUpdateDriver ownedDriver = driver;
			driver = null;
			if (ownedDriver != null)
			{
				ownedDriver.Owner = null;
				try
				{
					if (ownedDriver.gameObject != null)
						Destroy(ownedDriver.gameObject);
				}
				catch
				{
					// Best-effort cleanup of the HUD update driver.
				}
			}
			if (!cleanedUp)
			{
				cleanedUp = true;
				try { CycleCountdownSettingsScreen.CloseForCleanup(); } catch { }
				try { CycleCountdownDecisionDialog.CloseForCleanup(); } catch { }
				try { CleanupInternal(); } catch { }
			}
		}

		internal void UpdateFrame()
		{
			if (cleanedUp || store == null || store.Config == null)
				return;
			try
			{
				EnsureRuntimeRoot();
				if (canvasRect == null || capsuleRect == null)
					return;
				if (newDaySubscription < 0)
					SubscribeNewDay();
				ApplyModalCanvasSuppression();
				int cycle = CycleCountdownUiSupport.GetDisplayCycle();
				if (!initialCheckDone)
				{
					initialCheckDone = true;
					sessionInitialCheckDone = true;
					RefreshBoard(cycle);
					EvaluateCycle(true);
				}
				else if (cycle != lastDisplayCycle)
				{
					RefreshBoard(cycle);
					EvaluateCycle(false);
				}
				bool visible = store.Config.HudVisible;
				if (visible != lastAppliedVisibility || capsuleRootActive() != visible)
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
			if (capsuleRect == null)
				return;
			lastAppliedVisibility = visible;
			if (capsuleRootActive() != visible)
				capsuleRect.gameObject.SetActive(visible);
			if (visible)
			{
				if (hudRows.Count > 0 && hudRows[0] != null && hudRows[0].Row != null
					&& !hudRows[0].Row.gameObject.activeSelf)
					hudRows[0].Row.gameObject.SetActive(true);
			}
			else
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
			if (cleanedUp || store == null || store.Config == null)
				return board;
			if (displayCycle <= 0)
				displayCycle = CycleCountdownUiSupport.GetDisplayCycle();
			lastDisplayCycle = displayCycle;
			try
			{
				enabledBoards.Clear();
				enabledBoards.AddRange(CycleTaskCalculator.BuildEnabledTemplateBoards(store.Config, displayCycle));
			}
			catch (Exception ex)
			{
				enabledBoards.Clear();
				LogErrorOnce(ex);
			}
			try
			{
				board = CycleTaskCalculator.BuildEnabledSummaryBoard(store.Config, displayCycle);
			}
			catch (Exception ex)
			{
				LogErrorOnce(ex);
			}
			try
			{
				hudRowData.Clear();
				List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(store.Config, displayCycle);
				if (rows != null)
					hudRowData.AddRange(rows);
			}
			catch (Exception ex)
			{
				hudRowData.Clear();
				LogErrorOnce(ex);
			}
			EnsureHudRowData();
			if (dropdownRoot != null && dropdownRoot.gameObject.activeSelf)
			{
				try
				{
					RebuildDropdownContent();
					UiComponents.FinalizeLayout(dropdownRoot, dropdownContent);
					LayoutHud(true);
				}
				catch (Exception ex)
				{
					LogErrorOnce(ex);
				}
			}
			UpdateCapsuleVisual();
			return board;
		}

		private static CycleHudRow CreatePlaceholderHudRow(int rowIndex)
		{
			return new CycleHudRow
			{
				ShortName = "—",
				CategoryShortName = "未分类",
				LeftColumnText = "—",
				HasPending = false,
				IsPlaceholder = true,
				Remaining = int.MaxValue,
				RowIndex = Math.Max(0, rowIndex)
			};
		}

		private void EnsureHudRowData()
		{
			int maxRows = CycleCountdownHudLayout.CapsuleMaxVisibleRows;
			if (hudRowData.Count > maxRows)
				hudRowData.RemoveRange(maxRows, hudRowData.Count - maxRows);
			for (int i = 0; i < hudRowData.Count; i++)
			{
				if (hudRowData[i] == null)
					hudRowData[i] = CreatePlaceholderHudRow(i);
			}
			if (hudRowData.Count == 0)
				hudRowData.Add(CreatePlaceholderHudRow(0));
		}

		internal CycleTaskBoard RefreshBoardNow()
		{
			if (cleanedUp)
				return null;
			return RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
		}

		internal void RefreshFromStore()
		{
			if (cleanedUp || store == null || store.Config == null)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			if (lastAppliedVisibility != store.Config.HudVisible)
				ApplyHudVisibility(store.Config.HudVisible);
			RecoverVisualState(true);
		}

		private void UpdateCapsuleVisual()
		{
			if (hudRows.Count == 0 || store == null || store.Config == null)
				return;
			double now = Time.unscaledTime;
			int enabledCount = enabledBoards.Count;
			int dataCount = hudRowData.Count;
			int visibleRows = CycleCountdownRuntimeSafety.VisibleRowCount(dataCount);
			for (int i = 0; i < hudRows.Count; i++)
			{
				HudRowView view = hudRows[i];
				if (view == null || view.Row == null)
					continue;
				bool active = CycleCountdownRuntimeSafety.IsCapsuleRowActive(i, dataCount, hudRows.Count)
					&& i < visibleRows;
				if (view.Row.gameObject.activeSelf != active)
					view.Row.gameObject.SetActive(active);
				if (!active)
					continue;
				CycleHudRow row = i < dataCount ? hudRowData[i] : null;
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
				view.LeftColumnLabel.text = row != null && !string.IsNullOrEmpty(row.LeftColumnText)
					? row.LeftColumnText : "—";
				view.LeftColumnLabel.color = CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.CapsuleClockForeground(), 1f);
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
			if (clockImage != null)
				clockImage.color = CycleCountdownUiSupport.ToColor(
					CycleCountdownHudPalette.ClockBlockBackground(), CycleCountdownHudPalette.ClockBlockBackgroundAlpha);
			if (clockLabel != null)
				clockLabel.color = CycleCountdownUiSupport.ToColor(CycleCountdownHudPalette.ClockBlockForeground(), 1f);
		}

		private void UpdateClockLabel()
		{
			if (clockLabel == null)
				return;
			System.DateTime now = System.DateTime.Now;
			int minuteKey = now.Hour * 60 + now.Minute;
			if (minuteKey == lastClockMinuteKey)
				return;
			lastClockMinuteKey = minuteKey;
			clockLabel.text = CycleTaskCalculator.FormatCurrentTime24Hour(now);
		}

		private void EvaluateCycle(bool isInitialCheck)
		{
			if (cleanedUp || board == null || planner == null)
				return;
			if (OniPlusMainScreen.IsPanelOpen)
			{
				SetReminderDeferredForMain(board.HasOverduePending);
				UpdateCapsuleVisual();
				return;
			}
			if (!board.HasOverduePending)
				SetReminderDeferredForMain(false);
			CycleReminderDecision decision = planner.OnCycleCheck(board, lastDisplayCycle, isInitialCheck);
			ApplyReminderDecision(decision);
			UpdateCapsuleVisual();
		}

		private void SetReminderDeferredForMain(bool value)
		{
			reminderDeferredForMain = value;
			sessionReminderDeferredForMain = value;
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
				ApplyModalCanvasSuppression();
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
				planner.SetSettingsOpen(true);
				ApplyModalCanvasSuppression();
				RecoverVisualState(true);
			}
			else
			{
				planner.SetSettingsOpen(false);
				ApplyModalCanvasSuppression();
				RecoverVisualState(true);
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
			SetReminderDeferredForMain(board != null && board.HasOverduePending);
			ApplyModalCanvasSuppression();
			RecoverVisualState(true);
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
					SetReminderDeferredForMain(false);
					EvaluateCycle(false);
				}
				else if (planner.DecisionOpen || !board.HasOverduePending)
				{
					SetReminderDeferredForMain(false);
				}
			}
			else
			{
				planner.SetSettingsOpen(false);
			}
			UpdateCapsuleVisual();
			ApplyModalCanvasSuppression();
			RecoverVisualState(true);
		}

		internal void NotifyDecisionClosed()
		{
			if (cleanedUp || store == null || planner == null)
				return;
			RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
			planner.OnDecisionClosed(board);
			UpdateCapsuleVisual();
			ApplyModalCanvasSuppression();
			RecoverVisualState(true);
		}

		internal CycleTaskBoard HandleDecisionAction()
		{
			if (cleanedUp)
				return null;
			try
			{
				CycleTaskBoard refreshed = RefreshBoard(CycleCountdownUiSupport.GetDisplayCycle());
				UpdateCapsuleVisual();
				return refreshed;
			}
			catch (Exception ex)
			{
				LogErrorOnce(ex);
				RecoverVisualState(true);
				return board;
			}
		}

		private void LayoutHud(bool forceLayout)
		{
			if (canvasRect == null || capsuleRect == null || store == null || store.Config == null)
				return;
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			if (!CycleCountdownRuntimeSafety.IsFinite(canvasW) || !CycleCountdownRuntimeSafety.IsFinite(canvasH))
				return;
			if (canvasW < 2f || canvasH < 2f)
				return;
			CycleHudSize capsuleSize = CycleCountdownHudLayout.CapsuleSize(canvasW);
			float capsuleWidth = capsuleSize.Width;
			float capsuleHeight = CycleCountdownHudLayout.CapsuleStackHeight(hudRowData.Count);
			if (Mathf.Abs(capsuleRect.sizeDelta.x - capsuleWidth) > 0.5f || Mathf.Abs(capsuleRect.sizeDelta.y - capsuleHeight) > 0.5f)
				capsuleRect.sizeDelta = new Vector2(capsuleWidth, capsuleHeight);
			float taskRowWidth = CycleCountdownHudLayout.CapsuleTaskRowWidth(canvasW);
			if (clockRect != null)
			{
				clockRect.sizeDelta = new Vector2(CycleCountdownHudLayout.CapsuleClockWidth,
					CycleCountdownHudLayout.CapsuleClockHeight(hudRowData.Count));
				clockRect.anchoredPosition = Vector2.zero;
			}
			if (taskStackRect != null)
			{
				taskStackRect.sizeDelta = new Vector2(taskRowWidth, capsuleHeight);
				taskStackRect.anchoredPosition = new Vector2(CycleCountdownHudLayout.CapsuleTaskStackLeftOffset, 0f);
			}
			for (int i = 0; i < hudRows.Count; i++)
			{
				HudRowView view = hudRows[i];
				if (view == null || view.Row == null)
					continue;
				view.Row.sizeDelta = new Vector2(taskRowWidth, CycleCountdownHudLayout.CapsuleHeight);
				view.Row.anchoredPosition = new Vector2(0f, -CycleCountdownHudLayout.CapsuleRowTopOffset(i));
				bool active = CycleCountdownRuntimeSafety.IsCapsuleRowActive(i, hudRowData.Count, hudRows.Count);
				if (view.Row.gameObject.activeSelf != active)
					view.Row.gameObject.SetActive(active);
			}

			Vector2 anchored = capsuleRect.anchoredPosition;
			bool anchoredFinite = CycleCountdownRuntimeSafety.IsFinite(anchored.x)
				&& CycleCountdownRuntimeSafety.IsFinite(anchored.y);
			if (!capsulePressing)
			{
				float defaultY = canvasH - ComputeTopInset(canvasH) - capsuleHeight;
				CycleHudPoint point = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
					canvasW, canvasH, capsuleWidth, capsuleHeight,
					store.Config.HudHasCustomPosition, store.Config.HudXRatio, store.Config.HudYRatio,
					EdgeMargin, defaultY);
				Vector2 desired = new Vector2(point.X, point.Y);
				if (forceLayout || !anchoredFinite || (anchored - desired).sqrMagnitude > 0.01f)
				{
					capsuleRect.anchoredPosition = desired;
					anchored = desired;
				}
			}
			else
			{
				CycleHudPoint clamped = CycleCountdownRuntimeSafety.ClampCapsulePosition(
					anchored.x, anchored.y, canvasW, canvasH, capsuleWidth, capsuleHeight, EdgeMargin);
				Vector2 safe = new Vector2(clamped.X, clamped.Y);
				if (!anchoredFinite || (anchored - safe).sqrMagnitude > 0.0001f)
				{
					capsuleRect.anchoredPosition = safe;
					anchored = safe;
				}
			}

			capsuleHoverRect = new Rect(anchored.x, anchored.y, capsuleWidth, capsuleHeight);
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
			Vector2 start = capsuleRect.anchoredPosition;
			if (!CycleCountdownRuntimeSafety.IsFinite(start.x) || !CycleCountdownRuntimeSafety.IsFinite(start.y))
				start = Vector2.zero;
			if (canvasRect != null)
			{
				CycleHudPoint clamped = CycleCountdownRuntimeSafety.ClampCapsulePosition(
					start.x, start.y, canvasRect.rect.width, canvasRect.rect.height,
					capsuleRect.sizeDelta.x, capsuleRect.sizeDelta.y, EdgeMargin);
				start = new Vector2(clamped.X, clamped.Y);
			}
			dragStartPosition = start;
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
			CycleHudPoint clamped = CycleCountdownRuntimeSafety.ClampCapsulePosition(
				position.x, position.y, canvasW, canvasH, capsuleWidth, capsuleHeight, EdgeMargin);
			Vector2 safe = new Vector2(clamped.X, clamped.Y);
			capsuleRect.anchoredPosition = safe;
			capsuleHoverRect = new Rect(safe.x, safe.y, capsuleWidth, capsuleHeight);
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
			if (store == null || store.Config == null || canvasRect == null || capsuleRect == null)
				return;
			float canvasW = canvasRect.rect.width;
			float canvasH = canvasRect.rect.height;
			float capsuleWidth = capsuleRect.sizeDelta.x;
			float capsuleHeight = capsuleRect.sizeDelta.y;
			float fallbackX = store.Config.HudHasCustomPosition ? store.Config.HudXRatio : 0.5f;
			float fallbackY = store.Config.HudHasCustomPosition ? store.Config.HudYRatio : 0.5f;
			Vector2 current = capsuleRect.anchoredPosition;
			float nx = CycleCountdownRuntimeSafety.NormalizePositionRatio(current.x, canvasW, capsuleWidth, fallbackX);
			float ny = CycleCountdownRuntimeSafety.NormalizePositionRatio(current.y, canvasH, capsuleHeight, fallbackY);
			CycleHudPoint safe = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleWidth, capsuleHeight, true, nx, ny, EdgeMargin, canvasH - capsuleHeight);
			Vector2 safePosition = new Vector2(safe.X, safe.Y);
			capsuleRect.anchoredPosition = safePosition;
			capsuleHoverRect = new Rect(safePosition.x, safePosition.y, capsuleWidth, capsuleHeight);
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
