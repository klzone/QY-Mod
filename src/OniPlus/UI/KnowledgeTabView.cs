using System;
using System.Collections.Generic;
using OniPlus.Content;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	internal sealed class KnowledgeTabView
	{
		private const int PageSize = UiComponents.PageSize;
		private readonly OniPlusMainScreen host;
		private readonly ContentPack pack;
		private readonly SearchService search;
		private readonly KnowledgeState state;
		private readonly FavoritesStore favorites;

		internal KnowledgeTabView(OniPlusMainScreen host, ContentPack pack, SearchService search, KnowledgeState state, FavoritesStore favorites)
		{
			this.host = host;
			this.pack = pack;
			this.search = search;
			this.state = state;
			this.favorites = favorites;
		}

		internal void Build(Transform toolbarRoot, RectTransform bodyRoot)
		{
			if (pack == null || search == null)
			{
				BuildUnavailable(toolbarRoot, bodyRoot);
				return;
			}
			List<ArticleRecord> results = search.SearchArticles(state.Query, state.OnlyFavorites, state.ChapterFilter, favorites.ArticleIds);
			int totalPages = Math.Max(1, (results.Count + PageSize - 1) / PageSize);
			if (state.Page < 0)
				state.Page = 0;
			if (state.Page >= totalPages)
				state.Page = totalPages - 1;
			ArticleRecord selected = FindSelected(results);
			if (selected == null)
			{
				state.SelectedArticleId = results.Count > 0 ? results[0].Id : string.Empty;
				state.ImageIndex = 0;
				selected = results.Count > 0 ? results[0] : null;
			}
			if (selected != null && selected.Images.Count > 0)
			{
				if (state.ImageIndex < 0 || state.ImageIndex >= selected.Images.Count)
					state.ImageIndex = 0;
			}
			else if (selected != null)
			{
				state.ImageIndex = 0;
			}

			BuildToolbar(toolbarRoot, results.Count);
			BuildBody(bodyRoot, results, selected, totalPages);
		}

		private void BuildToolbar(Transform toolbarRoot, int resultCount)
		{
			UiComponents.CreateSearchField(toolbarRoot, "KnowledgeSearch", state.Query, "搜索文章标题、章节、标签或正文…",
				"输入关键词后按回车或点击搜索；支持中文二元组、单字回退与英文小写词元",
				realized => host.KnowledgeInput = realized,
				text => state.Query = text ?? string.Empty,
				text =>
				{
					state.Query = text ?? string.Empty;
					host.SubmitKnowledgeSearch();
				},
				host.OnSearchFocusGained,
				host.OnSearchFocusLost);

			Button searchButton = UiComponents.CreateButton(toolbarRoot, "KnowledgeSearchButton", "搜索", "执行文章搜索（回车同效）", host.SubmitKnowledgeSearch, false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(searchButton.gameObject, minWidth: 60f, preferredWidth: 64f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button clearButton = UiComponents.CreateButton(toolbarRoot, "KnowledgeClearButton", "清空", "清空关键词", host.ClearKnowledgeSearch, false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(clearButton.gameObject, minWidth: 60f, preferredWidth: 64f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button favoriteButton = UiComponents.CreateButton(toolbarRoot, "KnowledgeFavoriteFilter", state.OnlyFavorites ? "仅看收藏：开" : "仅看收藏：关", "切换仅显示收藏文章",
				host.ToggleKnowledgeFavorites, state.OnlyFavorites, state.OnlyFavorites, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(favoriteButton.gameObject, minWidth: 108f, preferredWidth: 120f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			string chapterLabel = string.IsNullOrEmpty(state.ChapterFilter) ? "全部" : UiText.Truncate(state.ChapterFilter, 14);
			Button chapterButton = UiComponents.CreateButton(toolbarRoot, "KnowledgeChapterFilter", "章节：" + chapterLabel, "循环切换章节筛选（全部 → 各章节）",
				host.CycleKnowledgeChapter, !string.IsNullOrEmpty(state.ChapterFilter), !string.IsNullOrEmpty(state.ChapterFilter), TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(chapterButton.gameObject, minWidth: 140f, preferredWidth: 160f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			TextMeshProUGUI hitCount = UiComponents.CreateText(toolbarRoot, "KnowledgeHitCount", "命中 " + resultCount + " 篇", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineRight, false, TextOverflowModes.Ellipsis, 13);
			UiComponents.Layout(hitCount.gameObject, minWidth: 80f, preferredWidth: 96f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
		}

		private ArticleRecord FindSelected(List<ArticleRecord> results)
		{
			if (string.IsNullOrEmpty(state.SelectedArticleId))
				return null;
			for (int i = 0; i < results.Count; i++)
			{
				if (string.Equals(results[i].Id, state.SelectedArticleId, StringComparison.Ordinal))
					return results[i];
			}
			return null;
		}

		private void BuildBody(RectTransform bodyRoot, List<ArticleRecord> results, ArticleRecord selected, int totalPages)
		{
			RectTransform left = UiComponents.CreateLeftColumn(bodyRoot, "KnowledgeLeft");
			RectTransform leftScroll = UiComponents.CreateScrollView(left, "KnowledgeListScroll", new RectOffset(6, 6, 6, 6), 4f, out RectTransform listContent);
			UiComponents.Layout(leftScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			UiComponents.AddSectionBar(listContent, "KnowledgeListHeader", "文章列表 · 命中 " + results.Count + " 篇", 28f);

			int start = state.Page * PageSize;
			int end = Math.Min(results.Count, start + PageSize);
			RectTransform firstItem = null;
			if (results.Count == 0)
			{
				TextMeshProUGUI empty = UiComponents.CreateWrappedLabel(listContent, "KnowledgeEmpty", "没有匹配的文章，请调整关键词、收藏或章节筛选。", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.TopLeft, 13, UiComponents.SubTextColor);
				UiComponents.Layout(empty.gameObject, flexibleWidth: 1f, minHeight: 36f, flexibleHeight: 0f);
			}
			else
			{
				for (int i = start; i < end; i++)
				{
					ArticleRecord article = results[i];
					string articleId = article.Id;
					bool isSelected = selected != null && string.Equals(selected.Id, articleId, StringComparison.Ordinal);
					string favoriteMark = favorites.IsArticleFavorite(articleId) ? "★ " : "  ";
					string text = (isSelected ? "▶ " : "  ") + favoriteMark + UiText.Truncate(article.Title, 24);
					Button item = UiComponents.CreateButton(listContent, "Article_" + i, text, article.Title, () => host.SelectArticle(articleId),
						isSelected, isSelected, TextAlignmentOptions.MidlineLeft, 13, 8f);
					UiComponents.Layout(item.gameObject, flexibleWidth: 1f, minHeight: 36f, preferredHeight: 38f, flexibleHeight: 0f);
					if (firstItem == null)
						firstItem = (RectTransform)item.transform;
				}
			}

			UiComponents.CreatePaginationBar(left, "KnowledgePagination", "第 " + (state.Page + 1) + " / " + totalPages + " 页",
				() => host.ChangeKnowledgePage(-1), () => host.ChangeKnowledgePage(1), state.Page > 0, state.Page + 1 < totalPages);

			RectTransform right = UiComponents.CreateRightColumn(bodyRoot, "KnowledgeRight");
			BuildDetailHeader(right, selected);
			RectTransform rightScroll = UiComponents.CreateScrollView(right, "KnowledgeDetailScroll", new RectOffset(10, 10, 10, 10), 8f, out RectTransform readerContent);
			UiComponents.Layout(rightScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			BuildReaderContent(readerContent, selected);

			host.SetLayoutTargets(new MainLayoutTargets
			{
				LeftScroll = leftScroll,
				LeftContent = listContent,
				RightScroll = rightScroll,
				RightContent = readerContent,
				FirstItem = firstItem
			});
		}

		private void BuildDetailHeader(Transform right, ArticleRecord selected)
		{
			RectTransform header = UiComponents.CreateRect(right, "KnowledgeDetailHeader");
			UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(header.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform titleGroup = UiComponents.CreateRect(header, "KnowledgeDetailTitleGroup");
			UiComponents.Layout(titleGroup.gameObject, minWidth: 120f, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 1f);
			UiComponents.AddVertical(titleGroup.gameObject, new RectOffset(), 0f, UiComponents.AlignMiddleLeft, true, false, true, true);

			string titleText = selected != null ? selected.Title : "未选择文章";
			string subText;
			if (selected != null)
			{
				string chapter = selected.ChapterText.Length == 0 ? "未分类章节" : selected.ChapterText;
				subText = "章节：" + chapter;
				if (selected.Tags.Count > 0)
					subText += " · 标签：" + string.Join(" · ", selected.Tags.ToArray());
			}
			else
			{
				subText = "请从左侧列表选择一篇文章";
			}
			TextMeshProUGUI title = UiComponents.CreateLabel(titleGroup, "KnowledgeDetailTitle", titleText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15);
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
			TextMeshProUGUI sub = UiComponents.CreateLabel(titleGroup, "KnowledgeDetailSub", subText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 11, UiComponents.SubTextColor);
			UiComponents.Layout(sub.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			if (selected != null)
			{
				string articleId = selected.Id;
				bool favorite = favorites.IsArticleFavorite(articleId);
				Button favoriteButton = UiComponents.CreateButton(header, "ArticleFavorite", favorite ? "取消收藏" : "收藏文章",
					favorite ? "从收藏中移除本文章" : "收藏本文章（持久化到本地模组数据目录）",
					() => host.ToggleArticleFavorite(articleId), favorite, favorite, TextAlignmentOptions.Midline, 13);
				UiComponents.Layout(favoriteButton.gameObject, minWidth: 88f, preferredWidth: 96f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			}
		}

		private void BuildReaderContent(Transform readerContent, ArticleRecord selected)
		{
			if (selected == null)
			{
				UiComponents.AddParagraphBlock(readerContent, "ReaderEmpty", "请在左侧列表选择一篇文章，或调整搜索条件。", 13, UiComponents.SubTextColor);
				return;
			}
			if (selected.Tags.Count > 0)
				UiComponents.AddParagraphBlock(readerContent, "ArticleTags", "标签：" + string.Join(" · ", selected.Tags.ToArray()), 12, UiComponents.SubTextColor);
			if (selected.Summary.Length > 0)
				UiComponents.AddParagraphBlock(readerContent, "ArticleSummary", "摘要：" + selected.Summary, 13, new Color(0.90f, 0.96f, 0.98f, 1f));
			if (selected.Images.Count > 0)
				BuildImageArea(readerContent, selected);
			UiComponents.AddSectionBar(readerContent, "BodyHeader", "正文", 28f);
			ArticleBody body = ContentPackLoader.TryGetBody(selected, out string bodyError);
			if (body != null)
				UiComponents.AddParagraphBlocks(readerContent, "ArticleBody", body.PlainText, 14);
			else
				UiComponents.AddParagraphBlock(readerContent, "ArticleBodyError", "正文加载失败：" + bodyError, 13, UiComponents.SubTextColor);
		}

		private void BuildImageArea(Transform readerContent, ArticleRecord selected)
		{
			int count = selected.Images.Count;
			int index = Math.Max(0, Math.Min(state.ImageIndex, count - 1));
			state.ImageIndex = index;
			ArticleImageRef image = selected.Images[index];
			string alt = image.Alt.Length == 0 ? "（无说明）" : image.Alt;

			RectTransform section = UiComponents.CreateRect(readerContent, "ImageSection");
			UiComponents.Layout(section.gameObject, flexibleWidth: 1f, minHeight: 300f, preferredHeight: 300f, flexibleHeight: 0f);
			UiComponents.AddVertical(section.gameObject, new RectOffset(), 6f, UiComponents.AlignUpperCenter, true, false, true, true);

			RectTransform bar = UiComponents.CreateRect(section, "ImageBar");
			UiComponents.Layout(bar.gameObject, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(bar.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);
			Button prev = UiComponents.CreateButton(bar, "ImagePrev", "上一张", "上一张附图", () => host.ShiftArticleImage(-1), false, false, TextAlignmentOptions.Midline, 12);
			UiComponents.Layout(prev.gameObject, minWidth: 64f, preferredWidth: 72f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			TextMeshProUGUI counter = UiComponents.CreateText(bar, "ImageCounter", (index + 1) + " / " + count, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 12);
			UiComponents.Layout(counter.gameObject, minWidth: 72f, preferredWidth: 90f, flexibleWidth: 1f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			Button next = UiComponents.CreateButton(bar, "ImageNext", "下一张", "下一张附图", () => host.ShiftArticleImage(1), false, false, TextAlignmentOptions.Midline, 12);
			UiComponents.Layout(next.gameObject, minWidth: 64f, preferredWidth: 72f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			RectTransform preview = UiComponents.CreateRect(section, "ImagePreviewBox");
			UiComponents.Layout(preview.gameObject, flexibleWidth: 1f, minHeight: 260f, preferredHeight: 260f, flexibleHeight: 0f);
			UiComponents.AddTooltip(preview.gameObject, alt);
			Texture2D texture = ImageCache.Get(pack, image.Asset, out ImageLoadStatus status, out string message);
			if (texture != null && status == ImageLoadStatus.Ok)
			{
				UiComponents.FitPreview(texture, host.PreviewMaxWidth, 260f, out float width, out float height);
				RectTransform rawRect = UiComponents.CreateRect(preview, "PreviewImage");
				rawRect.anchorMin = new Vector2(0.5f, 0.5f);
				rawRect.anchorMax = new Vector2(0.5f, 0.5f);
				rawRect.pivot = new Vector2(0.5f, 0.5f);
				rawRect.anchoredPosition = Vector2.zero;
				rawRect.sizeDelta = new Vector2(width, height);
				RawImage raw = rawRect.gameObject.AddComponent<RawImage>();
				raw.texture = texture;
				raw.color = Color.white;
				raw.raycastTarget = false;
			}
			else
			{
				TextMeshProUGUI placeholder = UiComponents.CreateWrappedLabel(preview, "ImagePlaceholder",
					"[图片无法显示] " + message + "（当前第 " + (index + 1) + "/" + count + " 张，已跳过加载，可按需切换其他图片）",
					PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 13, UiComponents.SubTextColor);
				UiComponents.Stretch(placeholder.rectTransform, 12f, 12f, 12f, 12f);
			}
		}

		private void BuildUnavailable(Transform toolbarRoot, RectTransform bodyRoot)
		{
			BuildToolbar(toolbarRoot, 0);
			bool found = ContentPackLoader.LastLocation != null && ContentPackLoader.LastLocation.Found;

			RectTransform left = UiComponents.CreateLeftColumn(bodyRoot, "KnowledgeLeft");
			RectTransform leftScroll = UiComponents.CreateScrollView(left, "KnowledgeListScroll", new RectOffset(6, 6, 6, 6), 4f, out RectTransform listContent);
			UiComponents.Layout(leftScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			UiComponents.AddSectionBar(listContent, "KnowledgeListHeader", "知识库未就绪", 28f);
			UiComponents.AddParagraphBlock(listContent, "KnowledgeUnavailableLeft", "本地私有内容包未检测到或校验失败。请在右侧查看配置提示并重新加载。", 13, UiComponents.SubTextColor);
			UiComponents.CreatePaginationBar(left, "KnowledgePagination", "第 1 / 1 页", null, null, false, false);

			RectTransform right = UiComponents.CreateRightColumn(bodyRoot, "KnowledgeRight");
			RectTransform header = UiComponents.CreateRect(right, "KnowledgeDetailHeader");
			UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 0f);
			UiComponents.AddVertical(header.gameObject, new RectOffset(), 0f, UiComponents.AlignMiddleLeft, true, false, true, true);
			TextMeshProUGUI title = UiComponents.CreateLabel(header, "KnowledgeDetailTitle", found ? "知识库内容包校验失败" : "知识库尚未配置本地内容包", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15);
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
			TextMeshProUGUI sub = UiComponents.CreateLabel(header, "KnowledgeDetailSub", "蓝图中心页签不受影响，可继续实时扫描本机 .blueprint", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 11, UiComponents.SubTextColor);
			UiComponents.Layout(sub.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			RectTransform rightScroll = UiComponents.CreateScrollView(right, "KnowledgeDetailScroll", new RectOffset(10, 10, 10, 10), 8f, out RectTransform content);
			UiComponents.Layout(rightScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			UiComponents.AddSectionBar(content, "ConfigTitle", "配置方式（任选其一，按优先级）", 28f);
			UiComponents.AddParagraphBlock(content, "KnowledgeUnavailableIntro", "未检测到可用的本地私有内容包（schema_version 1）。知识库页签暂不可用；蓝图中心页签不受影响。", 13);
			int order = 1;
			foreach (string candidate in ContentPackLocator.DescribeCandidatePaths())
			{
				UiComponents.AddParagraphBlock(content, "KnowledgeCandidate", order + ") " + candidate, 13);
				order++;
			}
			UiComponents.AddParagraphBlock(content, "KnowledgeConfigExample", "开发态零拷贝：在模组目录创建 oniplus_local.json，内容为 { \"content_pack_dir\": \"/path/to/local-data/pack\" }；或在模组目录放置指向内容包的 content-pack 符号链接。", 13);
			if (!string.IsNullOrEmpty(host.PackError))
				UiComponents.AddParagraphBlock(content, "KnowledgePackError", "诊断信息：" + host.PackError, 13, UiComponents.SubTextColor);
			RectTransform retryRow = UiComponents.CreateRect(content, "KnowledgeRetryRow");
			UiComponents.Layout(retryRow.gameObject, flexibleWidth: 1f, minHeight: 38f, preferredHeight: 38f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(retryRow.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);
			Button retry = UiComponents.CreateButton(retryRow, "KnowledgeRetryPack", "重新加载内容包", "重新读取 oniplus_local.json 或 content-pack", () => host.RetryContentPack(), false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(retry.gameObject, minWidth: 160f, preferredWidth: 180f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			UiComponents.AddParagraphBlock(content, "KnowledgeUnavailableFooter", "内容包位于本机私有目录，永不进入 Git；所有路径在读取前都会校验并拒绝 .. 与绝对路径逃逸。", 12, UiComponents.SubTextColor);

			host.SetLayoutTargets(new MainLayoutTargets
			{
				LeftScroll = leftScroll,
				LeftContent = listContent,
				RightScroll = rightScroll,
				RightContent = content,
				FirstItem = null
			});
		}
	}
}
