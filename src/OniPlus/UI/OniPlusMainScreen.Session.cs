using System;
using OniPlus.Content;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	public sealed partial class OniPlusMainScreen
	{
		internal void SetActiveDetailScroll(ScrollRect scroll)
		{
			activeDetailScroll = scroll;
		}

		private void ApplySessionStateToUi()
		{
			try
			{
				SessionStateData data = sessionStore != null ? sessionStore.Data : null;
				if (data == null)
					return;
				activeTab = data.ActiveTab == "Blueprints" ? Tab.Blueprints : Tab.Knowledge;
				knowledgeState.SelectedArticleId = data.KnowledgeSelectedArticleId ?? string.Empty;
				knowledgeState.Query = data.KnowledgeQuery ?? string.Empty;
				knowledgeState.ChapterFilter = data.KnowledgeChapterFilter ?? string.Empty;
				knowledgeState.OnlyFavorites = data.KnowledgeOnlyFavorites;
				knowledgeState.Page = Math.Max(0, data.KnowledgePage);
				knowledgeState.ImageIndex = Math.Max(0, data.KnowledgeImageIndex);
				knowledgeState.BodyScroll = Mathf.Clamp01(data.KnowledgeBodyScroll);
				knowledgeState.ImageZoomIndex = UiComponents.ImageZoomIndexForFactor(data.KnowledgeImageZoom);
				blueprintState.SelectedBlueprintFile = data.BlueprintSelectedFile ?? string.Empty;
				blueprintState.CategoryFilter = data.BlueprintCategoryFilter ?? string.Empty;
				blueprintState.Query = data.BlueprintQuery ?? string.Empty;
				blueprintState.OnlyFavorites = data.BlueprintOnlyFavorites;
				blueprintState.Page = Math.Max(0, data.BlueprintPage);
				blueprintState.DetailScroll = Mathf.Clamp01(data.BlueprintDetailScroll);
				blueprintState.VisualMode = string.Empty;
				blueprintState.GuideImageIndex = 0;
				blueprintState.VisualZoomIndex = UiComponents.ImageZoomIndexForFactor(data.BlueprintVisualZoom);
				Debug.Log("[OniPlus] 已恢复上次浏览状态：页签=" + activeTab + "，知识库选中=" + (string.IsNullOrEmpty(knowledgeState.SelectedArticleId) ? "（无）" : knowledgeState.SelectedArticleId)
					+ "，蓝图选中=" + (string.IsNullOrEmpty(blueprintState.SelectedBlueprintFile) ? "（无）" : blueprintState.SelectedBlueprintFile));
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 恢复会话状态失败: " + ex.Message);
			}
		}

		private void CaptureCurrentScroll()
		{
			try
			{
				if (activeDetailScroll == null)
					return;
				float position = Mathf.Clamp01(activeDetailScroll.verticalNormalizedPosition);
				if (activeTab == Tab.Knowledge)
					knowledgeState.BodyScroll = position;
				else
					blueprintState.DetailScroll = position;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 记录滚动位置失败: " + ex.Message);
			}
		}

		private void ApplySavedScrollToLive()
		{
			try
			{
				if (activeDetailScroll == null)
					return;
				float target = Mathf.Clamp01(activeTab == Tab.Knowledge ? knowledgeState.BodyScroll : blueprintState.DetailScroll);
				activeDetailScroll.verticalNormalizedPosition = target;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 恢复滚动位置失败: " + ex.Message);
			}
		}

		private void SaveSessionState()
		{
			try
			{
				if (sessionStore == null)
					sessionStore = SessionStateStore.Load();
				SyncKnowledgeQueryFromInput();
				SyncBlueprintQueryFromInput();
				SessionStateData data = sessionStore.Data;
				if (data == null)
				{
					data = new SessionStateData();
					sessionStore = SessionStateStore.Load();
					data = sessionStore.Data;
				}
				data.ActiveTab = activeTab == Tab.Blueprints ? "Blueprints" : "Knowledge";
				data.KnowledgeSelectedArticleId = knowledgeState.SelectedArticleId ?? string.Empty;
				data.KnowledgeQuery = knowledgeState.Query ?? string.Empty;
				data.KnowledgeChapterFilter = knowledgeState.ChapterFilter ?? string.Empty;
				data.KnowledgeOnlyFavorites = knowledgeState.OnlyFavorites;
				data.KnowledgePage = Math.Max(0, knowledgeState.Page);
				data.KnowledgeImageIndex = Math.Max(0, knowledgeState.ImageIndex);
				data.KnowledgeBodyScroll = Mathf.Clamp01(knowledgeState.BodyScroll);
				data.KnowledgeImageZoom = UiComponents.ImageZoomFactor(knowledgeState.ImageZoomIndex);
				data.BlueprintSelectedFile = blueprintState.SelectedBlueprintFile ?? string.Empty;
				data.BlueprintCategoryFilter = blueprintState.CategoryFilter ?? string.Empty;
				data.BlueprintQuery = blueprintState.Query ?? string.Empty;
				data.BlueprintOnlyFavorites = blueprintState.OnlyFavorites;
				data.BlueprintPage = Math.Max(0, blueprintState.Page);
				data.BlueprintDetailScroll = Mathf.Clamp01(blueprintState.DetailScroll);
				data.BlueprintVisualZoom = UiComponents.ImageZoomFactor(blueprintState.VisualZoomIndex);
				bool saved = sessionStore.Save();
				Debug.Log("[OniPlus] 会话状态已保存（" + data.ActiveTab + "）" + (saved ? string.Empty : "：磁盘写入失败"));
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 保存会话状态失败: " + ex.Message);
			}
		}
	}
}
