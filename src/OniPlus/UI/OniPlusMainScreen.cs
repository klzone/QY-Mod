using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using OniPlus.Blueprints;
using OniPlus.Content;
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
	}

	internal sealed class BlueprintState
	{
		public string Query = string.Empty;
		public bool OnlyFavorites;
		public string CategoryFilter = string.Empty;
		public string SelectedBlueprintFile = string.Empty;
	}

	/// <summary>
	/// In-game two-tab panel (Knowledge + Blueprint Center) built with PLib 4.26 and KScreen.
	/// Reuses the verified P0.5 input restoration and probe A/B handoff paths.
	/// </summary>
	public sealed partial class OniPlusMainScreen : KScreen
	{
		private static readonly Vector2 WindowSize = new Vector2(1180f, 740f);
		private static readonly Color WindowBackColor = new Color(0.08f, 0.10f, 0.14f, 0.96f);
		private const float ScreenSortKey = 310f;

		private enum Tab
		{
			Knowledge,
			Blueprints
		}

		private static OniPlusMainScreen Instance;
		private static string lastResult = "就绪：尚未执行探针。";
		private static bool probePending;

		private GameObject contentRoot;
		private GameObject knowledgeInput;
		private GameObject blueprintInput;
		private bool previousCameraControlDisabled;
		private bool deactivated;
		private Tab activeTab = Tab.Knowledge;
		private ContentPack pack;
		private string packError = string.Empty;
		private SearchService searchService;
		private FavoritesStore favorites;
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

		public override float GetSortKey()
		{
			return ScreenSortKey;
		}

		public override bool IsModal()
		{
			return true;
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

		internal static bool IsPanelOpen => Instance != null && Instance.IsActive();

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
				if (Instance != null && Instance.IsActive())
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
				if (Instance != null)
				{
					Instance.ReloadAllData();
					Instance.BuildContent();
					return;
				}

				GameObject root = PUIElements.CreateUI(manager.ssOverlayCanvas, "OniPlusMainScreen");
				RectTransform rect = root.GetComponent<RectTransform>();
				rect.anchorMin = new Vector2(0.5f, 0.5f);
				rect.anchorMax = new Vector2(0.5f, 0.5f);
				rect.pivot = new Vector2(0.5f, 0.5f);
				rect.anchoredPosition = new Vector2(0f, 20f);
				rect.sizeDelta = WindowSize;
				// GraphicRaycaster declares [RequireComponent(typeof(Canvas))]; adding it also
				// adds the mesh Canvas without compiling against UnityEngine.UIModule.dll.
				root.AddComponent<GraphicRaycaster>();
				Image background = root.AddComponent<Image>();
				background.sprite = PUITuning.Images.BoxBorder;
				background.type = Image.Type.Sliced;
				background.color = WindowBackColor;
				root.transform.SetAsLastSibling();

				OniPlusMainScreen screen = root.AddComponent<OniPlusMainScreen>();
				Instance = screen;
				screen.ReloadAllData();
				screen.BuildContent();
				screen.Activate();
				OniPlusHudButton.RefreshActiveState();
				Debug.Log("[OniPlus] 主面板已打开（Alt+O / ESC / 右上角 × 关闭）。");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 打开主面板异常: " + ex);
				if (Instance != null)
				{
					try
					{
						Instance.CloseScreen();
					}
					catch
					{
						// Ignore cleanup errors while handling the original failure.
					}
				}
			}
		}

		private void ReloadAllData()
		{
			try
			{
				ImageCache.Clear();
			} catch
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
			}
			else
			{
				pack = null;
				searchService = null;
			}
			favorites = FavoritesStore.Load();
		}

		internal void RetryContentPack()
		{
			BlurSearchInputs();
			packError = string.Empty;
			if (ContentPackLoader.EnsureLoaded(out packError, true))
			{
				pack = ContentPackLoader.Current;
				searchService = new SearchService(pack);
			}
			else
			{
				pack = null;
				searchService = null;
				knowledgeState.ChapterFilter = string.Empty;
				blueprintState.CategoryFilter = string.Empty;
			}
			RebuildContent();
		}

		private void DestroyCurrentContent()
		{
			BlurSearchInputs();
			if (contentRoot != null)
			{
				contentRoot.SetActive(false);
				Destroy(contentRoot);
				contentRoot = null;
			}
			knowledgeInput = null;
			blueprintInput = null;
		}

		private void BuildContent()
		{
			try
			{
				DestroyCurrentContent();
				if (modStatus == null)
					modStatus = BlueprintModDetector.Detect();
				if (favorites == null)
					favorites = FavoritesStore.Load();

				var panel = new PPanel("OniPlusMainContent")
				{
					Direction = PanelDirection.Vertical,
					Spacing = 5,
					Margin = new RectOffset(16, 16, 12, 12),
					FlexSize = Vector2.one
				};
				BuildHeader(panel);
				BuildTabBar(panel);

				var tabRoot = new PPanel("OniPlusTabRoot")
				{
					Direction = PanelDirection.Vertical,
					Spacing = 4,
					FlexSize = new Vector2(1f, 1f)
				};
				if (activeTab == Tab.Knowledge)
					new KnowledgeTabView(this, pack, searchService, knowledgeState, favorites).Build(tabRoot);
				else
					new BlueprintTabView(this, pack, searchService, blueprintState, favorites, localBlueprints, scanError, modStatus).Build(tabRoot);
				panel.AddChild(tabRoot);

				string packSummary = pack != null
					? "内容包：已加载（" + pack.Articles.Count + " 篇文章 / " + pack.Blueprints.Count + " 张蓝图 / " + pack.Stats.Assets + " 张图片）"
					: "内容包：未配置（知识库不可用，蓝图中心正常）";
				UiComponents.AddWrappedLines(panel, "OniPlusFooter", "Alt+O 开关 · ESC 先退出输入焦点再关闭 · " + packSummary + " · 日志前缀 [OniPlus]", 124, 1);

				contentRoot = panel.BuildWithFixedSize(WindowSize);
				contentRoot.transform.SetParent(transform, false);
				RectTransform rect = contentRoot.GetComponent<RectTransform>();
				rect.anchorMin = Vector2.zero;
				rect.anchorMax = Vector2.one;
				rect.offsetMin = Vector2.zero;
				rect.offsetMax = Vector2.zero;
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 构建主面板 UI 异常: " + ex);
			}
		}

		private void BuildHeader(PPanel panel)
		{
			var header = new PPanel("Header")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 8,
				FlexSize = new Vector2(1f, 0f)
			};
			header.AddChild(new PLabel("Title")
			{
				Text = "OniPlus · 知识与蓝图中心",
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			});
			var badge = new PLabel("ExpandedBadge")
			{
				Text = BuildExpandedBadge(modStatus),
				FlexSize = new Vector2(0f, 0f),
				Margin = new RectOffset(8, 8, 3, 3)
			};
			if (modStatus != null && modStatus.ExpandedAssemblyLoaded && !modStatus.VersionMismatch)
				badge.SetKleiBlueColor();
			else
				badge.SetKleiPinkColor();
			header.AddChild(badge);
			header.AddChild(UiComponents.MakeButton("ClosePanel", "×", "关闭面板（ESC）", OnCloseClicked, false, 0f, 12));
			panel.AddChild(header);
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

		private void BuildTabBar(PPanel panel)
		{
			var tabs = new PPanel("TabBar")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 8,
				FlexSize = new Vector2(1f, 0f)
			};
			int articleCount = pack != null ? pack.Articles.Count : 0;
			int blueprintCount = Math.Max(localBlueprints.Count, pack != null ? pack.Blueprints.Count : 0);
			tabs.AddChild(UiComponents.MakeButton("KnowledgeTab", "知识库 (" + articleCount + ")", "切换到知识库页签", source => SwitchTab(Tab.Knowledge), activeTab == Tab.Knowledge, 0f, 12));
			tabs.AddChild(UiComponents.MakeButton("BlueprintTab", "蓝图中心 (" + blueprintCount + ")", "切换到蓝图中心页签", source => SwitchTab(Tab.Blueprints), activeTab == Tab.Blueprints, 0f, 12));
			tabs.AddChild(new PSpacer { FlexSize = Vector2.one, PreferredSize = Vector2.zero });
			tabs.AddChild(new PLabel("PackStatusBadge") { Text = pack != null ? "内容包：已加载" : "内容包：未配置", FlexSize = new Vector2(0f, 0f) });
			panel.AddChild(tabs);
		}

		private void SwitchTab(Tab tab)
		{
			if (activeTab == tab)
				return;
			activeTab = tab;
			BlurSearchInputs();
			Debug.Log("[OniPlus] 切换页签：" + (activeTab == Tab.Knowledge ? "知识库" : "蓝图中心"));
			RebuildContent();
		}

		private void RebuildContent()
		{
			try
			{
				if (IsActive())
					BuildContent();
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 刷新主面板异常: " + ex);
			}
		}


		private void OnCloseClicked(GameObject source)
		{
			CloseScreen();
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
					ImageCache.Clear();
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
				return;
			try
			{
				ConsumeMouseScroll = false;
				if (IsActive())
				{
					Deactivate();
					Debug.Log("[OniPlus] 主面板已关闭：ConsumeMouseScroll=false，相机控制已恢复，ImageCache 已清空，KScreen 已从栈弹出。");
				}
				else
				{
					deactivated = true;
					ImageCache.Clear();
					if (Instance == this)
						Instance = null;
					OniPlusHudButton.RefreshActiveState();
					Destroy(gameObject);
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
					ImageCache.Clear();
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
