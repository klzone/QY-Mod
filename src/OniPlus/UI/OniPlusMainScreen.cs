using System;
using System.Collections.Generic;
using OniPlus.Blueprints;
using OniPlus.Content;
using OniPlus.CycleCountdown;
using OniPlus.Platform;
using PeterHan.PLib.Actions;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	internal sealed class KnowledgeState
	{
		public string Query = string.Empty;
		public bool OnlyFavorites;
		public string ChapterFilter = string.Empty;
		public int Page;
		public string SelectedArticleId = string.Empty;
		public int ImageIndex;
		public int ImageZoomIndex = UiComponents.DefaultImageZoomIndex;
		public float BodyScroll = 1f;
	}

	internal sealed class BlueprintState
	{
		public string Query = string.Empty;
		public bool OnlyFavorites;
		public string CategoryFilter = string.Empty;
		public int Page;
		public string SelectedBlueprintFile = string.Empty;
		public string VisualMode = string.Empty;
		public int GuideImageIndex;
		public int VisualZoomIndex = UiComponents.DefaultImageZoomIndex;
		public float DetailScroll = 1f;
	}

	internal struct MainLayoutTargets
	{
		public RectTransform LeftScroll;
		public RectTransform LeftContent;
		public RectTransform RightScroll;
		public RectTransform RightContent;
		public RectTransform FirstItem;
	}

	/// <summary>
	/// In-game two-tab panel (Knowledge + Blueprint Center) with explicit UGUI layout:
	/// standard VerticalLayoutGroup / HorizontalLayoutGroup / LayoutElement /
	/// ContentSizeFitter / RectMask2D. Reuses the verified P0.5 input restoration,
	/// probe A/B handoff paths and current input focus guards.
	/// </summary>
	public sealed partial class OniPlusMainScreen : KScreen
	{
		private const float ScreenSortKey = 310f;
		private const float WindowWidthFactor = 0.84f;
		private const float WindowHeightFactor = 0.82f;
		private const float WindowMinWidth = 920f;
		private const float WindowMaxWidth = 1180f;
		private const float WindowMinHeight = 620f;
		private const float WindowMaxHeight = 760f;
		private const float RootPadding = 14f;
		private const float RootSpacing = 10f;
		private const float BodySpacing = 12f;

		private enum Tab
		{
			Knowledge,
			Blueprints
		}

		private static OniPlusMainScreen Instance;
		private static string lastResult = "就绪：尚未执行探针。";
		private static bool probePending;

		private RectTransform rootRect;
		private RectTransform layoutLeftScroll;
		private RectTransform layoutLeftContent;
		private RectTransform layoutRightScroll;
		private RectTransform layoutRightContent;
		private RectTransform layoutFirstItem;
		private ScrollRect activeDetailScroll;
		private GameObject knowledgeInput;
		private GameObject blueprintInput;
		private bool previousCameraControlDisabled;
		private bool deactivated;
		private Tab activeTab = Tab.Knowledge;
		private ContentPack pack;
		private string packError = string.Empty;
		private SearchService searchService;
		private FavoritesStore favorites;
		private BlueprintGuideMatcher guideMatcher;
		private SessionStateStore sessionStore;
		private BlueprintModStatus modStatus;
		private readonly List<BlueprintFileEntry> localBlueprints = new List<BlueprintFileEntry>();
		private string scanError = string.Empty;
		private readonly KnowledgeState knowledgeState = new KnowledgeState();
		private readonly BlueprintState blueprintState = new BlueprintState();

		internal GameObject KnowledgeInput
		{
			get => knowledgeInput;
			set => knowledgeInput = value;
		}

		internal GameObject BlueprintInput
		{
			get => blueprintInput;
			set => blueprintInput = value;
		}

		internal string PackError => packError;
		internal string LastResultText => lastResult;
		internal BlueprintModStatus ModStatus => modStatus;
		internal BlueprintGuideMatcher GuideMatcher => guideMatcher;
		internal float RightContentWidth { get; private set; } = 760f;
		internal float AvailablePreviewWidth => Mathf.Clamp(RightContentWidth, 260f, 900f);
		internal float BlueprintVisualWidth => Mathf.Clamp(RightContentWidth + 20f, 300f, 940f);
		internal float WindowInnerWidth => Mathf.Max(300f, (rootRect != null ? rootRect.sizeDelta.x : WindowMaxWidth) - RootPadding * 2f);
		internal float PreviewMaxWidth => Mathf.Clamp(RightContentWidth, 240f, 560f);

		public override float GetSortKey()
		{
			return ScreenSortKey;
		}

		public override bool IsModal()
		{
			return true;
		}

		internal static bool IsPanelOpen => IsRuntimeOpen(Instance);

		private bool IsRuntimeOpen()
		{
			if (deactivated || this == null || gameObject == null || !gameObject.activeInHierarchy)
				return false;
			return IsActive();
		}

		private static bool IsRuntimeOpen(OniPlusMainScreen screen)
		{
			return screen != null && screen.IsRuntimeOpen();
		}

		private static void ReleaseStaleInstance(OniPlusMainScreen screen)
		{
			if (ReferenceEquals(Instance, screen))
				Instance = null;
			if (ReferenceEquals(screen, null))
				return;
			try
			{
				if (screen != null && screen.gameObject != null)
					Destroy(screen.gameObject);
			}
			catch
			{
				// Best-effort cleanup of a stale main panel object.
			}
			try { OniPlusHudButton.RefreshActiveState(); } catch { }
		}

		internal static void CloseIfOpen()
		{
			try
			{
				OniPlusMainScreen instance = Instance;
				if (instance == null)
					return;
				if (!instance.IsRuntimeOpen())
				{
					ReleaseStaleInstance(instance);
					CycleCountdownHud.NotifyMainScreenClosed();
					return;
				}
				instance.CloseScreen();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 关闭主面板（供周期设定切换）异常: " + ex.Message);
			}
		}

		internal static bool IsSearchInputFocused()
		{
			try
			{
				OniPlusMainScreen instance = Instance;
				if (instance == null)
					return false;
				return IsInputFocused(instance.knowledgeInput) || IsInputFocused(instance.blueprintInput);
			}
			catch
			{
				return false;
			}
		}

		private static bool IsInputFocused(GameObject field)
		{
			if (field == null)
				return false;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			return input != null && input.isFocused;
		}

		internal static void Toggle()
		{
			try
			{
				if (Game.Instance == null)
					return;
				if (IsRuntimeOpen(Instance))
				{
					Instance.CloseScreen();
					return;
				}
				ShowScreen();
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 切换主面板失败: " + ex);
			}
		}

		private static void ShowScreen()
		{
			try
			{
				if (Game.Instance == null)
					return;
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
				{
					lastResult = "无法打开面板：GameScreenManager.ssOverlayCanvas 不可用。";
					Debug.LogError("[OniPlus] " + lastResult);
					return;
				}
				CycleCountdownHud.PrepareForMainScreen();
				OniPlusMainScreen existing = Instance;
				if (existing != null)
				{
					if (existing.IsRuntimeOpen())
					{
						existing.ReloadAllData();
						existing.BuildContent(true);
						OniPlusPinnedImageOverlay.BringToFront();
						return;
					}
					ReleaseStaleInstance(existing);
				}

				var root = new GameObject("OniPlusMainScreen", typeof(RectTransform));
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
				rect.sizeDelta = new Vector2(WindowMaxWidth, WindowMaxHeight);
				// GraphicRaycaster declares [RequireComponent(typeof(Canvas))]; adding it also
				// adds the mesh Canvas without compiling against UnityEngine.UIModule.dll.
				root.AddComponent<GraphicRaycaster>();
				Image background = root.AddComponent<Image>();
				background.sprite = PUITuning.Images.BoxBorder;
				background.type = Image.Type.Sliced;
				background.color = UiComponents.WindowBackColor;
				background.raycastTarget = true;
				UiComponents.AddVertical(root, new RectOffset((int)RootPadding, (int)RootPadding, (int)RootPadding, (int)RootPadding), RootSpacing,
					UiComponents.AlignUpperCenter, true, false, true, true);
				root.transform.SetAsLastSibling();
				OniPlusPinnedImageOverlay.BringToFront();

				OniPlusMainScreen screen = root.AddComponent<OniPlusMainScreen>();
				Instance = screen;
				screen.rootRect = rect;
				screen.ReloadAllData();
				screen.ApplyAdaptiveWindowSize();
				screen.BuildContent(true);
				screen.Activate();
				OniPlusHudButton.RefreshActiveState();
				Debug.Log("[OniPlus] 主面板已打开（Alt+O / ESC / 右上角 × 关闭）。");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 打开主面板异常: " + ex);
				if (Instance != null)
				{
					OniPlusMainScreen failed = Instance;
					try { failed.CloseScreen(); } catch { }
					ReleaseStaleInstance(failed);
				}
			}
		}

		private void ReloadAllData()
		{
			try
			{
				ImageCache.Clear();
			}
			catch
			{
				// Best-effort cleanup of any stale cached textures.
			}
			BlurSearchInputs();
			scanError = string.Empty;
			List<BlueprintFileEntry> scanned = BlueprintFileProbe.Scan(out scanError);
			localBlueprints.Clear();
			localBlueprints.AddRange(scanned);
			if (localBlueprints.Count > 0)
				Debug.Log("[OniPlus] 蓝图扫描完成：共 " + localBlueprints.Count + " 张 .blueprint。");
			else
				Debug.LogWarning("[OniPlus] 蓝图扫描未找到可用文件：" + scanError);
			modStatus = BlueprintModDetector.Detect();
			packError = string.Empty;
			if (ContentPackLoader.EnsureLoaded(out packError))
			{
				pack = ContentPackLoader.Current;
				searchService = new SearchService(pack);
				guideMatcher = new BlueprintGuideMatcher(pack);
			}
			else
			{
				pack = null;
				searchService = null;
				guideMatcher = null;
			}
			favorites = FavoritesStore.Load();
			sessionStore = SessionStateStore.Load();
			ApplySessionStateToUi();
		}

		internal void RetryContentPack()
		{
			BlurSearchInputs();
			packError = string.Empty;
			if (ContentPackLoader.EnsureLoaded(out packError, true))
			{
				pack = ContentPackLoader.Current;
				searchService = new SearchService(pack);
				guideMatcher = new BlueprintGuideMatcher(pack);
			}
			else
			{
				pack = null;
				searchService = null;
				guideMatcher = null;
				knowledgeState.ChapterFilter = string.Empty;
				blueprintState.CategoryFilter = string.Empty;
			}
			RebuildContent();
		}

		private void ApplyAdaptiveWindowSize()
		{
			if (rootRect == null)
				rootRect = transform as RectTransform;
			RectTransform parent = transform.parent as RectTransform;
			float canvasWidth = parent != null && parent.rect.width > 1f ? parent.rect.width : 1920f;
			float canvasHeight = parent != null && parent.rect.height > 1f ? parent.rect.height : 1080f;
			float width = Mathf.Clamp(canvasWidth * WindowWidthFactor, WindowMinWidth, WindowMaxWidth);
			float height = Mathf.Clamp(canvasHeight * WindowHeightFactor, WindowMinHeight, WindowMaxHeight);
			if (rootRect != null)
			{
				rootRect.anchorMin = new Vector2(0.5f, 0.5f);
				rootRect.anchorMax = new Vector2(0.5f, 0.5f);
				rootRect.pivot = new Vector2(0.5f, 0.5f);
				rootRect.anchoredPosition = Vector2.zero;
				rootRect.sizeDelta = new Vector2(width, height);
			}
			// Root padding (28) + left column (340) + body spacing (12) + right scroll content padding (20).
			RightContentWidth = Mathf.Max(260f, width - 28f - UiComponents.LeftColumnPreferredWidth - BodySpacing - 20f);
		}

		private void DestroyCurrentContent()
		{
			BlurSearchInputs();
			knowledgeInput = null;
			blueprintInput = null;
			layoutLeftScroll = null;
			layoutLeftContent = null;
			layoutRightScroll = null;
			layoutRightContent = null;
			layoutFirstItem = null;
			activeDetailScroll = null;
			if (transform == null)
				return;
			for (int i = transform.childCount - 1; i >= 0; i--)
			{
				Transform child = transform.GetChild(i);
				if (child == null)
					continue;
				GameObject childObject = child.gameObject;
				childObject.SetActive(false);
				Destroy(childObject);
			}
		}

		private void BuildContent(bool logLayoutCheck)
		{
			try
			{
				DestroyCurrentContent();
				ApplyAdaptiveWindowSize();
				if (modStatus == null)
					modStatus = BlueprintModDetector.Detect();
				if (favorites == null)
					favorites = FavoritesStore.Load();
				if (activeTab == Tab.Knowledge)
					BlueprintSchematicRenderer.ClearCache();

				BuildHeader(transform);
				RectTransform toolbar = BuildToolbarShell(transform);
				RectTransform knowledgeBody = BuildBodyShell(transform, "KnowledgeBody", activeTab == Tab.Knowledge);
				RectTransform blueprintBody = BuildBodyShell(transform, "BlueprintBody", activeTab == Tab.Blueprints);
				BuildFooter(transform);

				if (activeTab == Tab.Knowledge)
					new KnowledgeTabView(this, pack, searchService, knowledgeState, favorites).Build(toolbar, knowledgeBody);
				else
					new BlueprintTabView(this, pack, searchService, blueprintState, favorites, localBlueprints, scanError, modStatus, guideMatcher).Build(toolbar, blueprintBody);

				knowledgeBody.gameObject.SetActive(activeTab == Tab.Knowledge);
				blueprintBody.gameObject.SetActive(activeTab == Tab.Blueprints);
				UiComponents.FinalizeLayout(rootRect, layoutLeftContent, layoutRightContent);
				ApplySavedScrollToLive();
				if (logLayoutCheck)
					LogLayoutCheck();
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 构建主面板 UI 异常: " + ex);
			}
		}

		private RectTransform BuildHeader(Transform parent)
		{
			RectTransform header = UiComponents.CreateRect(parent, "Header");
			UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: UiComponents.HeaderHeight, preferredHeight: UiComponents.HeaderHeight, flexibleHeight: 0f);
			UiComponents.AddHorizontal(header.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);

			TextMeshProUGUI title = UiComponents.CreateLabel(header, "Title", "OniPlus · 知识与蓝图中心", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 22);
			title.fontStyle = FontStyles.Bold;
			UiComponents.Layout(title.gameObject, minWidth: 120f, flexibleWidth: 1f, minHeight: 40f, preferredHeight: 40f, flexibleHeight: 0f);

			int articleCount = pack != null ? pack.Articles.Count : 0;
			int blueprintCount = Math.Max(localBlueprints.Count, pack != null ? pack.Blueprints.Count : 0);
			bool knowledgeActive = activeTab == Tab.Knowledge;
			Button knowledgeTab = UiComponents.CreateButton(header, "KnowledgeTabButton", "知识库 (" + articleCount + ")", "切换到知识库页签",
				() => SwitchTab(Tab.Knowledge), knowledgeActive, knowledgeActive, TextAlignmentOptions.Midline, 16);
			UiComponents.Layout(knowledgeTab.gameObject, minWidth: 110f, preferredWidth: 124f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			bool blueprintActive = activeTab == Tab.Blueprints;
			Button blueprintTab = UiComponents.CreateButton(header, "BlueprintTabButton", "蓝图中心 (" + blueprintCount + ")", "切换到蓝图中心页签",
				() => SwitchTab(Tab.Blueprints), blueprintActive, blueprintActive, TextAlignmentOptions.Midline, 16);
			UiComponents.Layout(blueprintTab.gameObject, minWidth: 120f, preferredWidth: 136f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			bool expandedOk = modStatus != null && modStatus.ExpandedAssemblyLoaded && !modStatus.VersionMismatch;
			RectTransform badge = UiComponents.CreateBadge(header, "ExpandedBadge", BuildExpandedBadge(modStatus), expandedOk);
			UiComponents.Layout(badge.gameObject, minWidth: 142f, preferredWidth: 154f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			Button cycleButton = UiComponents.CreateButton(header, "CycleCountdownButton", "周期任务", "打开周期倒计时设定",
				CycleCountdownHud.OpenSettingsFromMainScreen, false, false, TextAlignmentOptions.Midline, 14);
			UiComponents.Layout(cycleButton.gameObject, minWidth: 76f, preferredWidth: 88f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button close = UiComponents.CreateButton(header, "ClosePanel", "×", "关闭面板（ESC）", CloseScreen, false, false, TextAlignmentOptions.Midline, 20);
			UiComponents.Layout(close.gameObject, minWidth: 42f, preferredWidth: 44f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			return header;
		}

		private static string BuildExpandedBadge(BlueprintModStatus status)
		{
			if (status == null)
				return "Expanded 检测中";
			if (!status.ExpandedAssemblyLoaded)
				return "Expanded 未加载";
			if (status.VersionMismatch)
				return "Expanded " + status.ExpandedVersion + "（基线 " + BlueprintModDetector.ExpectedExpandedVersion + "）";
			return "Expanded " + status.ExpandedVersion + " ✓";
		}

		private static RectTransform BuildToolbarShell(Transform parent)
		{
			RectTransform toolbar = UiComponents.CreateRect(parent, "Toolbar");
			UiComponents.Layout(toolbar.gameObject, minWidth: 0f, flexibleWidth: 1f, minHeight: UiComponents.ToolbarHeight, preferredHeight: UiComponents.ToolbarHeight, flexibleHeight: 0f);
			UiComponents.AddHorizontal(toolbar.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);
			return toolbar;
		}

		private static RectTransform BuildBodyShell(Transform parent, string name, bool active)
		{
			RectTransform body = UiComponents.CreateRect(parent, name);
			UiComponents.Layout(body.gameObject, flexibleWidth: 1f, minHeight: UiComponents.BodyMinHeight, preferredHeight: UiComponents.BodyMinHeight, flexibleHeight: 1f);
			UiComponents.AddVertical(body.gameObject, new RectOffset(), 6f, UiComponents.AlignUpperCenter, true, false, true, true);
			body.gameObject.SetActive(active);
			return body;
		}

		private void BuildFooter(Transform parent)
		{
			RectTransform footer = UiComponents.CreateRect(parent, "Footer");
			UiComponents.Layout(footer.gameObject, flexibleWidth: 1f, minHeight: UiComponents.FooterHeight, preferredHeight: UiComponents.FooterHeight, flexibleHeight: 0f);
			string packStatus = pack != null
				? "内容包：已加载（" + pack.Articles.Count + " 篇 / " + pack.Blueprints.Count + " 蓝图 / " + pack.Stats.Assets + " 图片）"
				: "内容包：未配置（知识库不可用，蓝图中心正常）";
			string recent = string.IsNullOrEmpty(lastResult) ? "就绪" : lastResult;
			string footerText = packStatus + " · 最近操作：" + recent;
			TextMeshProUGUI label = UiComponents.CreateLabel(footer, "FooterText", footerText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 14, new Color(0.82f, 0.90f, 0.94f, 1f));
			UiComponents.Stretch(label.rectTransform, 2f, 1f, 2f, 1f);
			UiComponents.AddTooltip(footer.gameObject, footerText);
		}

		internal void SetLayoutTargets(MainLayoutTargets targets)
		{
			layoutLeftScroll = targets.LeftScroll;
			layoutLeftContent = targets.LeftContent;
			layoutRightScroll = targets.RightScroll;
			layoutRightContent = targets.RightContent;
			layoutFirstItem = targets.FirstItem;
		}

		private void LogLayoutCheck()
		{
			Debug.Log("[OniPlus] LayoutCheck: root=" + FormatRect(rootRect) + ", leftList=" + FormatRect(layoutLeftScroll)
				+ ", rightDetail=" + FormatRect(layoutRightScroll) + ", listItem0=" + FormatRect(layoutFirstItem)
				+ ", activeTab=" + (activeTab == Tab.Knowledge ? "Knowledge" : "Blueprints"));
		}

		private static string FormatRect(RectTransform rect)
		{
			if (rect == null)
				return "none";
			Rect r = rect.rect;
			return Mathf.RoundToInt(r.width) + "x" + Mathf.RoundToInt(r.height);
		}

		private void SwitchTab(Tab tab)
		{
			if (activeTab == tab)
				return;
			CaptureCurrentScroll();
			activeTab = tab;
			BlurSearchInputs();
			Debug.Log("[OniPlus] 切换页签：" + (activeTab == Tab.Knowledge ? "知识库" : "蓝图中心"));
			RebuildContent(true, false);
		}

		private void RebuildContent(bool logLayoutCheck = false, bool preserveScroll = true)
		{
			try
			{
				if (IsActive())
				{
					if (preserveScroll)
						CaptureCurrentScroll();
					BuildContent(logLayoutCheck);
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 刷新主面板异常: " + ex);
			}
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
				Debug.LogWarning("[OniPlus] 面板激活状态初始化异常: " + ex.Message);
			}
		}

		protected override void OnDeactivate()
		{
			if (!deactivated)
			{
				deactivated = true;
				try
				{
					BlurSearchInputs();
					SetEditingSafe(false);
					ConsumeMouseScroll = false;
					if (CameraController.Instance != null)
						CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
					if (UnityEngine.EventSystems.EventSystem.current != null)
						UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
					CaptureCurrentScroll();
					SaveSessionState();
					ImageCache.Clear();
					BlueprintSchematicRenderer.ClearCache();
					if (Instance == this)
						Instance = null;
					OniPlusHudButton.RefreshActiveState();
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[OniPlus] 面板关闭清理异常: " + ex.Message);
				}
			}
			base.OnDeactivate();
		}

		private void CloseScreen()
		{
			if (deactivated)
			{
				CycleCountdownHud.NotifyMainScreenClosed();
				return;
			}
			try
			{
				ConsumeMouseScroll = false;
				if (IsActive())
				{
					Deactivate();
					CycleCountdownHud.NotifyMainScreenClosed();
					Debug.Log("[OniPlus] 主面板已关闭：ConsumeMouseScroll=false，相机控制已恢复，ImageCache 已清空，KScreen 已从栈弹出。");
				}
				else
				{
					deactivated = true;
					CaptureCurrentScroll();
					SaveSessionState();
					ImageCache.Clear();
					BlueprintSchematicRenderer.ClearCache();
					if (Instance == this)
						Instance = null;
					OniPlusHudButton.RefreshActiveState();
					Destroy(gameObject);
					CycleCountdownHud.NotifyMainScreenClosed();
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 关闭主面板异常: " + ex);
				try
				{
					ConsumeMouseScroll = false;
					if (CameraController.Instance != null)
						CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
					if (KScreenManager.Instance != null)
						KScreenManager.Instance.PopScreen(this);
					CaptureCurrentScroll();
					SaveSessionState();
					ImageCache.Clear();
					BlueprintSchematicRenderer.ClearCache();
				}
				catch
				{
					// Best-effort cleanup after an unexpected failure.
				}
				if (Instance == this)
					Instance = null;
				OniPlusHudButton.RefreshActiveState();
				deactivated = true;
				Destroy(gameObject);
				CycleCountdownHud.NotifyMainScreenClosed();
			}
		}

		public override void OnKeyDown(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				bool editing = IsSearchInputFocused();
				if (editing)
				{
					if (e.TryConsume(global::Action.Escape))
					{
						BlurSearchInputs();
						return;
					}
					PAction toggleWhileEditing = OniPlusMod.TogglePanelAction;
					if (toggleWhileEditing != null)
						e.TryConsume(toggleWhileEditing.GetKAction());
					e.Consumed = true;
					return;
				}
				if (e.TryConsume(global::Action.Escape))
				{
					CloseScreen();
					return;
				}
				PAction toggle = OniPlusMod.TogglePanelAction;
				if (toggle != null && e.TryConsume(toggle.GetKAction()))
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
				Debug.LogError("[OniPlus] 面板按键处理异常: " + ex);
			}
		}

		public override void OnKeyUp(KButtonEvent e)
		{
			if (e == null)
				return;
			try
			{
				if (IsSearchInputFocused())
				{
					e.Consumed = true;
					return;
				}
				base.OnKeyUp(e);
				e.Consumed = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 面板按键释放处理异常: " + ex.Message);
			}
		}
	}
}
