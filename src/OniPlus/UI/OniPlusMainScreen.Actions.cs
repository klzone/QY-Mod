using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using OniPlus.Blueprints;
using OniPlus.Content;
using PeterHan.PLib.Actions;
using TMPro;
using UnityEngine;

namespace OniPlus.UI
{
	public sealed partial class OniPlusMainScreen
	{
		internal void OnSearchFocusGained()
		{
			SetEditingSafe(true);
		}

		internal void OnSearchFocusLost()
		{
			SetEditingSafe(false);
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
				Debug.LogWarning("[OniPlus] 更新输入编辑状态失败: " + ex.Message);
			}
		}

		private static void BlurOneInput(GameObject field)
		{
			if (field == null)
				return;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			if (input != null && input.isFocused)
				input.DeactivateInputField();
		}

		private void BlurSearchInputs()
		{
			try
			{
				BlurOneInput(knowledgeInput);
				BlurOneInput(blueprintInput);
				UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
				if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
					eventSystem.SetSelectedGameObject(null);
				SetEditingSafe(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 退出输入焦点失败: " + ex.Message);
			}
		}

		private static string ReadInputText(GameObject field)
		{
			if (field == null)
				return null;
			TMP_InputField input = field.GetComponent<TMP_InputField>();
			return input != null ? (input.text ?? string.Empty) : null;
		}

		private void SyncKnowledgeQueryFromInput()
		{
			string text = ReadInputText(knowledgeInput);
			if (text != null)
				knowledgeState.Query = text;
		}

		private void SyncBlueprintQueryFromInput()
		{
			string text = ReadInputText(blueprintInput);
			if (text != null)
				blueprintState.Query = text;
		}

		internal void SubmitKnowledgeSearch()
		{
			SyncKnowledgeQueryFromInput();
			knowledgeState.Page = 0;
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ClearKnowledgeSearch()
		{
			knowledgeState.Query = string.Empty;
			knowledgeState.Page = 0;
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ToggleKnowledgeFavorites()
		{
			SyncKnowledgeQueryFromInput();
			knowledgeState.OnlyFavorites = !knowledgeState.OnlyFavorites;
			knowledgeState.Page = 0;
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void CycleKnowledgeChapter()
		{
			SyncKnowledgeQueryFromInput();
			List<string> options = searchService != null ? searchService.GetArticleChapters() : null;
			knowledgeState.ChapterFilter = NextFilter(knowledgeState.ChapterFilter, options);
			knowledgeState.Page = 0;
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void SetKnowledgeChapter(string chapter)
		{
			SyncKnowledgeQueryFromInput();
			string target = chapter ?? string.Empty;
			if (string.Equals(knowledgeState.ChapterFilter, target, StringComparison.Ordinal))
				return;
			knowledgeState.ChapterFilter = target;
			knowledgeState.Page = 0;
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ChangeKnowledgePage(int delta)
		{
			SyncKnowledgeQueryFromInput();
			knowledgeState.Page = Math.Max(0, knowledgeState.Page + delta);
			knowledgeState.BodyScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void SelectArticle(string articleId)
		{
			SyncKnowledgeQueryFromInput();
			if (string.IsNullOrEmpty(articleId))
				return;
			bool changed = !string.Equals(knowledgeState.SelectedArticleId, articleId, StringComparison.Ordinal);
			if (changed)
			{
				knowledgeState.SelectedArticleId = articleId;
				knowledgeState.ImageIndex = 0;
				knowledgeState.BodyScroll = 1f;
			}
			BlurSearchInputs();
			RebuildContent(false, !changed);
		}

		internal void ToggleArticleFavorite(string articleId)
		{
			SyncKnowledgeQueryFromInput();
			if (favorites != null && !string.IsNullOrEmpty(articleId))
			{
				bool favorite = favorites.ToggleArticle(articleId);
				Debug.Log("[OniPlus] 文章收藏" + (favorite ? "已添加：" : "已移除：") + articleId);
			}
			BlurSearchInputs();
			RebuildContent();
		}

		internal void ShiftArticleImage(int delta)
		{
			SyncKnowledgeQueryFromInput();
			if (pack != null && !string.IsNullOrEmpty(knowledgeState.SelectedArticleId)
				&& pack.ArticlesById.TryGetValue(knowledgeState.SelectedArticleId, out ArticleRecord article)
				&& article.Images.Count > 0)
			{
				int count = article.Images.Count;
				knowledgeState.ImageIndex = ((knowledgeState.ImageIndex + delta) % count + count) % count;
			}
			BlurSearchInputs();
			RebuildContent();
		}

		internal void ZoomArticleImage(int delta)
		{
			SyncKnowledgeQueryFromInput();
			knowledgeState.ImageZoomIndex = Mathf.Clamp(knowledgeState.ImageZoomIndex + delta, 0, UiComponents.ImageZoomLevels.Length - 1);
			BlurSearchInputs();
			RebuildContent();
		}

		internal void SubmitBlueprintSearch()
		{
			SyncBlueprintQueryFromInput();
			blueprintState.Page = 0;
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ClearBlueprintSearch()
		{
			blueprintState.Query = string.Empty;
			blueprintState.Page = 0;
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ToggleBlueprintFavorites()
		{
			SyncBlueprintQueryFromInput();
			blueprintState.OnlyFavorites = !blueprintState.OnlyFavorites;
			blueprintState.Page = 0;
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void CycleBlueprintCategory()
		{
			SyncBlueprintQueryFromInput();
			List<string> options = searchService != null ? searchService.GetBlueprintCategories() : null;
			blueprintState.CategoryFilter = NextFilter(blueprintState.CategoryFilter, options);
			blueprintState.Page = 0;
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void SetBlueprintCategory(string category)
		{
			SyncBlueprintQueryFromInput();
			string target = category ?? string.Empty;
			if (string.Equals(blueprintState.CategoryFilter, target, StringComparison.Ordinal))
				return;
			blueprintState.CategoryFilter = target;
			blueprintState.Page = 0;
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void ChangeBlueprintPage(int delta)
		{
			SyncBlueprintQueryFromInput();
			blueprintState.Page = Math.Max(0, blueprintState.Page + delta);
			blueprintState.DetailScroll = 1f;
			BlurSearchInputs();
			RebuildContent(false, false);
		}

		internal void SelectBlueprint(string fileName)
		{
			SyncBlueprintQueryFromInput();
			if (string.IsNullOrEmpty(fileName))
				return;
			bool changed = !string.Equals(blueprintState.SelectedBlueprintFile, fileName, StringComparison.OrdinalIgnoreCase);
			blueprintState.SelectedBlueprintFile = fileName;
			if (changed)
			{
				blueprintState.VisualMode = string.Empty;
				blueprintState.GuideImageIndex = 0;
				blueprintState.VisualZoomIndex = UiComponents.DefaultImageZoomIndex;
				blueprintState.DetailScroll = 1f;
			}
			BlurSearchInputs();
			RebuildContent(false, !changed);
		}

		internal void SetBlueprintVisualMode(string mode)
		{
			SyncBlueprintQueryFromInput();
			blueprintState.VisualMode = mode ?? string.Empty;
			blueprintState.GuideImageIndex = 0;
			BlurSearchInputs();
			RebuildContent();
		}

		internal void ShiftGuideImage(int delta, int imageCount)
		{
			if (imageCount <= 0)
				return;
			SyncBlueprintQueryFromInput();
			blueprintState.GuideImageIndex = ((blueprintState.GuideImageIndex + delta) % imageCount + imageCount) % imageCount;
			BlurSearchInputs();
			RebuildContent();
		}

		internal void ZoomBlueprintVisual(int delta)
		{
			SyncBlueprintQueryFromInput();
			blueprintState.VisualZoomIndex = Mathf.Clamp(blueprintState.VisualZoomIndex + delta, 0, UiComponents.ImageZoomLevels.Length - 1);
			BlurSearchInputs();
			RebuildContent();
		}

		internal void OpenGuideArticle(string articleId)
		{
			if (string.IsNullOrEmpty(articleId))
				return;
			activeTab = Tab.Knowledge;
			knowledgeState.SelectedArticleId = articleId;
			knowledgeState.Query = string.Empty;
			knowledgeState.ChapterFilter = string.Empty;
			knowledgeState.OnlyFavorites = false;
			knowledgeState.Page = 0;
			knowledgeState.ImageIndex = 0;
			knowledgeState.BodyScroll = 1f;
			knowledgeState.ImageZoomIndex = UiComponents.DefaultImageZoomIndex;
			BlurSearchInputs();
			Debug.Log("[OniPlus] 从蓝图攻略跳转到知识库文章：" + articleId);
			RebuildContent(true, false);
		}

		internal void ToggleBlueprintFavorite(string fileName)
		{
			SyncBlueprintQueryFromInput();
			if (favorites != null && !string.IsNullOrEmpty(fileName))
			{
				bool favorite = favorites.ToggleBlueprint(fileName);
				Debug.Log("[OniPlus] 蓝图收藏" + (favorite ? "已添加：" : "已移除：") + fileName);
			}
			BlurSearchInputs();
			RebuildContent();
		}

		private static string NextFilter(string current, List<string> options)
		{
			if (options == null || options.Count == 0)
				return string.Empty;
			if (string.IsNullOrEmpty(current))
				return options[0];
			for (int i = 0; i < options.Count; i++)
			{
				if (string.Equals(options[i], current, StringComparison.Ordinal))
					return i + 1 < options.Count ? options[i + 1] : string.Empty;
			}
			return options[0];
		}

		private static void SetResultAndRebuild(string text)
		{
			lastResult = text;
			Debug.Log("[OniPlus] " + text);
			if (Instance != null && Instance.IsActive())
				Instance.RebuildContent();
		}

		internal void RequestProbe(bool probeB, BlueprintFileEntry current, string displayName)
		{
			string label = probeB ? "探针 B" : "探针 A";
			if (current == null)
			{
				SetResultAndRebuild(label + " 未执行：本机未找到该 .blueprint 文件（仅内容包索引）。");
				return;
			}
			if (!current.Valid)
			{
				SetResultAndRebuild(label + " 未执行：蓝图文件无效（" + current.Error + "）。");
				return;
			}
			BlueprintModStatus status = BlueprintModDetector.Detect();
			modStatus = status;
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
			Debug.Log("[OniPlus] " + label + " 触发：蓝图=" + path + "（" + (displayName ?? current.FileName) + "）");
			BlurSearchInputs();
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

		internal void WriteSnapshot()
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
			RebuildContent();
		}

		private string BuildDiagnosticSnapshot()
		{
			var builder = new StringBuilder();
			BlueprintModStatus status = BlueprintModDetector.Detect();
			SymbolProbeSummary symbols = BlueprintsExpandedAdapter.ProbeSymbols();
			builder.AppendLine("===== OniPlus P2 诊断快照 " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " =====");
			builder.AppendLine("ONI 构建: " + GetBuildTextSafe());
			builder.AppendLine("Mod 检测: " + status.Summary);
			builder.AppendLine("冲突检测: " + status.ConflictSummary);
			builder.AppendLine("反射探测: " + symbols.Compact);
			if (!string.IsNullOrEmpty(symbols.Detail))
				builder.AppendLine("反射细节:\n" + symbols.Detail);
			builder.AppendLine(BlueprintsExpandedAdapter.GetLiveStateSummary());
			builder.AppendLine(ContentPackLoader.GetDiagnosticSummary());
			builder.AppendLine("ImageCache: 当前缓存 " + ImageCache.Count + "/" + ImageCache.MaxEntries + " 张纹理（LRU 按需加载）");
			builder.AppendLine("蓝图目录: " + BlueprintFileProbe.GetBlueprintDirectory());
			builder.AppendLine("本机候选蓝图数量: " + localBlueprints.Count + "；扫描错误: " + (string.IsNullOrEmpty(scanError) ? "（无）" : scanError));
			for (int i = 0; i < localBlueprints.Count; i++)
			{
				BlueprintFileEntry entry = localBlueprints[i];
				string version = entry.Version >= 0 ? "v" + entry.Version : "未知";
				string validity = entry.Valid ? string.Empty : " | 无效: " + entry.Error;
				builder.AppendLine("  [" + (i + 1) + "] " + entry.FileName + " | 版本 " + version + " | 建筑 " + entry.BuildingCount + " | 设置 " + entry.SettingsCount + validity);
			}
			builder.AppendLine("当前页签: " + (activeTab == Tab.Knowledge ? "知识库" : "蓝图中心"));
			builder.AppendLine("知识库选中: " + (string.IsNullOrEmpty(knowledgeState.SelectedArticleId) ? "（无）" : knowledgeState.SelectedArticleId)
				+ " | 查询: " + (string.IsNullOrEmpty(knowledgeState.Query) ? "（空）" : knowledgeState.Query)
				+ " | 仅收藏: " + (knowledgeState.OnlyFavorites ? "是" : "否")
				+ " | 章节: " + (string.IsNullOrEmpty(knowledgeState.ChapterFilter) ? "全部" : knowledgeState.ChapterFilter));
			builder.AppendLine("蓝图选中: " + (string.IsNullOrEmpty(blueprintState.SelectedBlueprintFile) ? "（无）" : blueprintState.SelectedBlueprintFile)
				+ " | 查询: " + (string.IsNullOrEmpty(blueprintState.Query) ? "（空）" : blueprintState.Query)
				+ " | 仅收藏: " + (blueprintState.OnlyFavorites ? "是" : "否")
				+ " | 分类: " + (string.IsNullOrEmpty(blueprintState.CategoryFilter) ? "全部" : blueprintState.CategoryFilter));
			builder.AppendLine("收藏数据路径: " + (favorites != null ? favorites.FilePath : FavoritesStore.ResolveFavoritesPath()));
			builder.AppendLine("最近结果: " + lastResult);
			builder.AppendLine("===== 快照结束 =====");
			return builder.ToString();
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

	}
}
