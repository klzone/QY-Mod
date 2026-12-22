using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using OniPlus.Blueprints;
using OniPlus.Platform;
using PeterHan.PLib.Actions;
using PeterHan.PLib.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OniPlus.UI
{
	/// <summary>
	/// Minimal plain-code PLib 4.26 KScreen panel used for P0.5 in-game verification.
	/// Opened with Alt+O in a colony; closed with ESC, the top-right X, or Alt+O again.
	/// </summary>
	public sealed class OniPlusPrototypeScreen : KScreen
	{
		private static readonly Vector2 WindowSize = new Vector2(880f, 660f);
		private static readonly Color WindowBackColor = new Color(0.08f, 0.10f, 0.14f, 0.96f);
		private const float ScreenSortKey = 310f;
		private const int WrapUnits = 96;

		private static OniPlusPrototypeScreen Instance;
		private static readonly List<BlueprintFileEntry> Files = new List<BlueprintFileEntry>();
		private static int selectedIndex;
		private static string lastResult = "就绪：尚未执行探针。";
		private static string scanError = string.Empty;
		private static bool probePending;

		private GameObject contentRoot;
		private bool previousCameraControlDisabled;
		private bool deactivated;

		internal static IReadOnlyList<BlueprintFileEntry> Candidates => Files;
		internal static string LastResultText => lastResult;
		internal static bool ProbePending => probePending;

		public override float GetSortKey()
		{
			return ScreenSortKey;
		}

		public override bool IsModal()
		{
			return true;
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
				Debug.LogError("[OniPlus] 切换原型面板失败: " + ex);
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
					ReloadFiles();
					Instance.BuildContent();
					return;
				}

				ReloadFiles();
				GameObject root = PUIElements.CreateUI(manager.ssOverlayCanvas, "OniPlusPrototypeScreen");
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

				OniPlusPrototypeScreen screen = root.AddComponent<OniPlusPrototypeScreen>();
				Instance = screen;
				screen.BuildContent();
				screen.Activate();
				Debug.Log("[OniPlus] 原型面板已打开（Alt+O / ESC / 右上角 × 关闭）。");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 打开原型面板异常: " + ex);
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

		private static BlueprintFileEntry GetSelectedFile()
		{
			if (Files.Count == 0)
				return null;
			if (selectedIndex < 0 || selectedIndex >= Files.Count)
				selectedIndex = 0;
			return Files[selectedIndex];
		}

		private static void ReloadFiles()
		{
			string previousPath = GetSelectedFile() != null ? GetSelectedFile().FilePath : string.Empty;
			Files.Clear();
			string error;
			List<BlueprintFileEntry> scanned = BlueprintFileProbe.Scan(out error);
			Files.AddRange(scanned);
			scanError = error;
			selectedIndex = 0;
			if (!string.IsNullOrEmpty(previousPath))
			{
				for (int i = 0; i < Files.Count; i++)
				{
					if (string.Equals(Files[i].FilePath, previousPath, StringComparison.OrdinalIgnoreCase))
					{
						selectedIndex = i;
						break;
					}
				}
			}
			if (Files.Count > 0 && !Files[selectedIndex].Valid)
			{
				for (int i = 0; i < Files.Count; i++)
				{
					if (Files[i].Valid)
					{
						selectedIndex = i;
						break;
					}
				}
			}
			if (Files.Count > 0)
				Debug.Log("[OniPlus] 蓝图扫描完成：共 " + Files.Count + " 张 .blueprint，当前选中《" + Files[selectedIndex].FileName + "》。");
			else
				Debug.LogWarning("[OniPlus] 蓝图扫描未找到可用文件：" + scanError);
		}

		private void BuildContent()
		{
			try
			{
				if (contentRoot != null)
				{
					contentRoot.SetActive(false);
					Destroy(contentRoot);
					contentRoot = null;
				}

				BlueprintModStatus modStatus = BlueprintModDetector.Detect();
				SymbolProbeSummary symbols = BlueprintsExpandedAdapter.ProbeSymbols();

				var panel = new PPanel("OniPlusContent")
				{
					Direction = PanelDirection.Vertical,
					Spacing = 5,
					Margin = new RectOffset(16, 16, 12, 12),
					FlexSize = Vector2.one
				};

				// Header: title + top-right close button.
				var header = new PPanel("Header")
				{
					Direction = PanelDirection.Horizontal,
					Spacing = 8,
					FlexSize = new Vector2(1f, 0f)
				};
				header.AddChild(new PLabel("Title")
				{
					Text = "OniPlus · P0.5 实机原型面板",
					TextStyle = PUITuning.Fonts.TextLightStyle,
					FlexSize = new Vector2(1f, 0f)
				});
				header.AddChild(new PButton("ClosePanel")
				{
					Text = "×",
					ToolTip = "关闭面板（ESC）",
					OnClick = OnCloseClicked,
					Margin = new RectOffset(12, 12, 2, 2)
				}.SetKleiBlueStyle());
				panel.AddChild(header);

				AddSectionHeader(panel, "一、诊断");
				AddWrappedLabel(panel, "BuildInfo", "ONI 构建：" + GetBuildTextSafe());
				AddWrappedLabel(panel, "ModStatus", modStatus.Summary);
				AddWrappedLabel(panel, "ConflictStatus", modStatus.ConflictSummary);
				AddWrappedLabel(panel, "ReflectSummary", symbols.Compact);

				AddSectionHeader(panel, "二、测试蓝图（只读扫描，默认第 1 张）");
				BuildSelector(panel);

				AddSectionHeader(panel, "三、实机探针");
				panel.AddChild(new PButton("ProbeA")
				{
					Text = "[探针 A：直接蓝图交接]",
					ToolTip = "关闭面板后用 Expanded 加载选中蓝图并直接交给 UseBlueprintTool，再受控关闭其选择窗。",
					OnClick = OnProbeAClicked,
					FlexSize = new Vector2(1f, 0f)
				}.SetKleiBlueStyle());
				panel.AddChild(new PButton("ProbeB")
				{
					Text = "[探针 B：受管目录+选择窗降级]",
					ToolTip = "复制选中蓝图到 blueprints/OniPlus-P05-Probe/，重载并预选，由你在 Expanded 选择窗确认一次进入放置。",
					OnClick = OnProbeBClicked,
					FlexSize = new Vector2(1f, 0f)
				}.SetKleiPinkStyle());
				panel.AddChild(new PButton("Snapshot")
				{
					Text = "[写入诊断快照到日志]",
					ToolTip = "把检测结果、反射符号、候选蓝图与最近结果写入 Player.log（前缀 [OniPlus]）。",
					OnClick = OnSnapshotClicked,
					FlexSize = new Vector2(1f, 0f)
				}.SetKleiBlueStyle());

				AddSectionHeader(panel, "四、最近结果");
				string resultText = string.IsNullOrEmpty(lastResult) ? "（暂无）" : lastResult;
				foreach (string line in WrapText("结果：" + resultText, WrapUnits, 3))
					panel.AddChild(new PLabel("ResultLine") { Text = line, FlexSize = new Vector2(1f, 0f) });

				AddWrappedLabel(panel, "Hint", "Alt+O 开关 · ESC/右上角 × 关闭 · 关闭后释放滚轮与相机 · 日志前缀 [OniPlus]");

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
				Debug.LogError("[OniPlus] 构建原型面板 UI 异常: " + ex);
			}
		}

		private static void BuildSelector(PPanel panel)
		{
			BlueprintFileEntry current = GetSelectedFile();
			var row = new PPanel("BlueprintSelector")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 8,
				FlexSize = new Vector2(1f, 0f)
			};
			row.AddChild(new PButton("PrevBlueprint")
			{
				Text = "< 上一张",
				ToolTip = "切换到上一张本机 .blueprint",
				OnClick = OnPrevClicked,
				Margin = new RectOffset(10, 10, 4, 4)
			}.SetKleiBlueStyle());
			string title = current == null
				? "未找到 .blueprint 文件"
				: (selectedIndex + 1) + "/" + Files.Count + " · " + current.FileName;
			row.AddChild(new PLabel("BlueprintFile")
			{
				Text = title,
				FlexSize = new Vector2(1f, 0f)
			});
			row.AddChild(new PButton("NextBlueprint")
			{
				Text = "下一张 >",
				ToolTip = "切换到下一张本机 .blueprint",
				OnClick = OnNextClicked,
				Margin = new RectOffset(10, 10, 4, 4)
			}.SetKleiBlueStyle());
			panel.AddChild(row);

			if (current == null)
			{
				AddWrappedLabel(panel, "BlueprintInfo", string.IsNullOrEmpty(scanError) ? "蓝图目录为空。" : scanError);
				return;
			}
			if (current.Valid)
				AddWrappedLabel(panel, "BlueprintMeta", "版本 v" + current.Version + " · 建筑 " + current.BuildingCount + " 条 · 建筑设置 " + current.SettingsCount + " 项");
			else
				AddWrappedLabel(panel, "BlueprintMeta", "无法解析该蓝图：" + current.Error);
		}

		private static void AddSectionHeader(PPanel panel, string text)
		{
			panel.AddChild(new PLabel("SectionHeader")
			{
				Text = text,
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			}.SetKleiBlueColor());
		}

		private static void AddWrappedLabel(PPanel panel, string name, string text, int maxLines = 3)
		{
			foreach (string line in WrapText(text, WrapUnits, maxLines))
				panel.AddChild(new PLabel(name) { Text = line, FlexSize = new Vector2(1f, 0f) });
		}

		private static List<string> WrapText(string text, int maxUnits, int maxLines)
		{
			var lines = new List<string>();
			if (string.IsNullOrEmpty(text))
			{
				lines.Add(string.Empty);
				return lines;
			}
			string[] paragraphs = text.Replace("\r", string.Empty).Split('\n');
			foreach (string paragraph in paragraphs)
			{
				var builder = new StringBuilder();
				int units = 0;
				foreach (char c in paragraph)
				{
					int width = c > 0x2E7F ? 2 : 1;
					if (units + width > maxUnits && builder.Length > 0)
					{
						lines.Add(builder.ToString());
						builder.Clear();
						units = 0;
					}
					builder.Append(c);
					units += width;
				}
				if (builder.Length > 0)
					lines.Add(builder.ToString());
			}
			if (lines.Count == 0)
				lines.Add(string.Empty);
			if (maxLines > 0 && lines.Count > maxLines)
			{
				lines.RemoveRange(maxLines, lines.Count - maxLines);
				string last = lines[maxLines - 1];
				lines[maxLines - 1] = (last.Length > 1 ? last.Substring(0, last.Length - 1) : string.Empty) + "…";
			}
			return lines;
		}

		private static string GetBuildTextSafe()
		{
			try
			{
				return BuildWatermark.GetBuildText();
			}
			catch
			{
				return "766861 (运行时未识别)";
			}
		}

		private static void SetResultAndRebuild(string text)
		{
			lastResult = text;
			Debug.Log("[OniPlus] " + text);
			if (Instance != null && Instance.IsActive())
				Instance.BuildContent();
		}

		private void TriggerProbe(bool probeB)
		{
			string label = probeB ? "探针 B" : "探针 A";
			BlueprintFileEntry current = GetSelectedFile();
			if (current == null)
			{
				SetResultAndRebuild(label + " 未执行：未找到 .blueprint 文件。");
				return;
			}
			if (!current.Valid)
			{
				SetResultAndRebuild(label + " 未执行：蓝图文件无效（" + current.Error + "）。");
				return;
			}
			BlueprintModStatus status = BlueprintModDetector.Detect();
			if (!status.ExpandedEnabled)
			{
				SetResultAndRebuild(label + " 未执行：未检测到已加载的 Blueprints Expanded（BlueprintsV2），探针已禁用。");
				return;
			}
			if (probePending)
			{
				SetResultAndRebuild("上一探针仍在执行，请稍候。");
				return;
			}
			if (Game.Instance == null)
			{
				SetResultAndRebuild(label + " 未执行：当前不在局内。");
				return;
			}

			probePending = true;
			lastResult = label + " 已触发（" + current.FileName + "），正在关闭 OniPlus 面板并执行…";
			string path = current.FilePath;
			Debug.Log("[OniPlus] " + label + " 触发：蓝图=" + path);
			CloseScreen();
			Game.Instance.StartCoroutine(RunProbeAfterClose(probeB, path));
		}

		private static IEnumerator RunProbeAfterClose(bool probeB, string path)
		{
			// Let the OniPlus panel finish Deactivate/Destroy and release input first.
			yield return null;
			yield return null;
			string label = probeB ? "探针 B" : "探针 A";
			ProbeOutcome outcome;
			try
			{
				outcome = probeB
					? BlueprintsExpandedAdapter.RunProbeB(path)
					: BlueprintsExpandedAdapter.RunProbeA(path);
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] " + label + " 未捕获异常: " + ex);
				outcome = new ProbeOutcome { Success = false, Summary = label + " 失败：" + ex.Message, Detail = ex.ToString() };
			}
			probePending = false;
			lastResult = outcome.Summary;
			Debug.Log("[OniPlus] " + label + " 完成: success=" + outcome.Success + "，" + outcome.Summary);
			if (!string.IsNullOrEmpty(outcome.Detail))
				Debug.Log("[OniPlus] " + outcome.Detail);
		}

		private void OnCloseClicked(GameObject source)
		{
			CloseScreen();
		}

		private static void OnPrevClicked(GameObject source)
		{
			if (Files.Count == 0)
				return;
			selectedIndex = (selectedIndex - 1 + Files.Count) % Files.Count;
			if (Instance != null && Instance.IsActive())
				Instance.BuildContent();
		}

		private static void OnNextClicked(GameObject source)
		{
			if (Files.Count == 0)
				return;
			selectedIndex = (selectedIndex + 1) % Files.Count;
			if (Instance != null && Instance.IsActive())
				Instance.BuildContent();
		}

		private void OnProbeAClicked(GameObject source)
		{
			TriggerProbe(false);
		}

		private void OnProbeBClicked(GameObject source)
		{
			TriggerProbe(true);
		}

		private void OnSnapshotClicked(GameObject source)
		{
			try
			{
				string snapshot = BuildDiagnosticSnapshot();
				foreach (string line in snapshot.Replace("\r", string.Empty).Split('\n'))
					Debug.Log("[OniPlus] " + line);
				lastResult = "诊断快照已写入 Player.log（前缀 [OniPlus]）。";
			}
			catch (Exception ex)
			{
				lastResult = "写入诊断快照失败：" + ex.Message;
				Debug.LogError("[OniPlus] 诊断快照失败: " + ex);
			}
			BuildContent();
		}

		private static string BuildDiagnosticSnapshot()
		{
			var builder = new StringBuilder();
			BlueprintModStatus status = BlueprintModDetector.Detect();
			SymbolProbeSummary symbols = BlueprintsExpandedAdapter.ProbeSymbols();
			builder.AppendLine("===== P0.5 诊断快照 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " =====");
			builder.AppendLine("ONI 构建: " + GetBuildTextSafe());
			builder.AppendLine("Mod 检测: " + status.Summary);
			builder.AppendLine("冲突检测: " + status.ConflictSummary);
			builder.AppendLine("反射探测: " + symbols.Compact);
			if (!string.IsNullOrEmpty(symbols.Detail))
				builder.AppendLine("反射细节:\n" + symbols.Detail);
			builder.AppendLine(BlueprintsExpandedAdapter.GetLiveStateSummary());
			builder.AppendLine("蓝图目录: " + BlueprintFileProbe.GetBlueprintDirectory());
			builder.AppendLine("候选蓝图数量: " + Files.Count + "（当前索引 " + (Files.Count > 0 ? selectedIndex + 1 : 0) + "）");
			for (int i = 0; i < Files.Count; i++)
			{
				BlueprintFileEntry entry = Files[i];
				string version = entry.Version >= 0 ? "v" + entry.Version : "未知";
				string validity = entry.Valid ? string.Empty : " | 无效: " + entry.Error;
				builder.AppendLine("  [" + (i + 1) + "] " + entry.FileName + " | 版本 " + version + " | 建筑 " + entry.BuildingCount + " | 设置 " + entry.SettingsCount + validity);
			}
			builder.AppendLine("最近结果: " + lastResult);
			builder.AppendLine("===== 快照结束 =====");
			return builder.ToString();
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
					ConsumeMouseScroll = false;
					if (CameraController.Instance != null)
						CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
					UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
					if (eventSystem != null)
						eventSystem.SetSelectedGameObject(null);
					if (Instance == this)
						Instance = null;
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
					Debug.Log("[OniPlus] 原型面板已关闭：ConsumeMouseScroll=false，相机控制已恢复，KScreen 已从栈弹出。");
				}
				else
				{
					deactivated = true;
					if (Instance == this)
						Instance = null;
					Destroy(gameObject);
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 关闭原型面板异常: " + ex);
				try
				{
					ConsumeMouseScroll = false;
					if (CameraController.Instance != null)
						CameraController.Instance.DisableUserCameraControl = previousCameraControlDisabled;
					if (KScreenManager.Instance != null)
						KScreenManager.Instance.PopScreen(this);
				}
				catch
				{
					// Best-effort cleanup after an unexpected failure.
				}
				if (Instance == this)
					Instance = null;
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
