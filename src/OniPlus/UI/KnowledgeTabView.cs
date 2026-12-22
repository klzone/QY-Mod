using System;
using System.Collections.Generic;
using OniPlus.Content;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;

namespace OniPlus.UI
{
	internal sealed class KnowledgeTabView
	{
		private const int PageSize = 20;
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

		internal void Build(PPanel tabRoot)
		{
			if (pack == null || search == null)
			{
				BuildUnavailable(tabRoot);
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

			BuildSearchBar(tabRoot, results.Count);
			var bodyRow = new PPanel("KnowledgeBodyRow")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 8,
				FlexSize = new Vector2(1f, 1f)
			};
			BuildLeft(bodyRow, results, selected, totalPages);
			BuildRight(bodyRow, selected);
			tabRoot.AddChild(bodyRow);
		}

		private void BuildSearchBar(PPanel tabRoot, int resultCount)
		{
			var row = new PPanel("KnowledgeSearchRow")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 6,
				FlexSize = new Vector2(1f, 0f)
			};
			PTextField field = new PTextField("KnowledgeSearch")
			{
				Text = state.Query,
				PlaceholderText = "搜索文章标题、章节、标签或正文…",
				ToolTip = "输入关键词后按回车或点击搜索；支持中文二元组、单字回退与英文小写词元",
				FlexSize = new Vector2(1f, 0f)
			}.SetMinWidthInCharacters(18);
			field.AddOnRealize(realized =>
			{
				host.KnowledgeInput = realized;
				TMP_InputField input = realized.GetComponent<TMP_InputField>();
				if (input != null)
				{
					input.onValueChanged.AddListener(text => state.Query = text ?? string.Empty);
					input.onSubmit.AddListener(text =>
					{
						state.Query = text ?? string.Empty;
						host.SubmitKnowledgeSearch();
					});
					input.onSelect.AddListener(text => host.OnSearchFocusGained());
					input.onDeselect.AddListener(text => host.OnSearchFocusLost());
				}
			});
			row.AddChild(field);
			row.AddChild(UiComponents.MakeButton("KnowledgeSearchButton", "搜索", "执行文章搜索（回车同效）", source => host.SubmitKnowledgeSearch(), false, 0f, 8));
			row.AddChild(UiComponents.MakeButton("KnowledgeClearButton", "清空", "清空关键词", source => host.ClearKnowledgeSearch(), false, 0f, 8));
			row.AddChild(UiComponents.MakeButton("KnowledgeFavoriteFilter", state.OnlyFavorites ? "仅看收藏：开" : "仅看收藏：关", "切换仅显示收藏文章", source => host.ToggleKnowledgeFavorites(), state.OnlyFavorites, 0f, 8));
			string chapterLabel = string.IsNullOrEmpty(state.ChapterFilter) ? "全部" : UiText.Truncate(state.ChapterFilter, 14);
			row.AddChild(UiComponents.MakeButton("KnowledgeChapterFilter", "章节：" + chapterLabel, "循环切换章节筛选（全部 → 各章节）", source => host.CycleKnowledgeChapter(), !string.IsNullOrEmpty(state.ChapterFilter), 0f, 8));
			row.AddChild(new PLabel("KnowledgeHitCount") { Text = "命中 " + resultCount + " 篇", FlexSize = new Vector2(0f, 0f) });
			tabRoot.AddChild(row);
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

		private void BuildLeft(PPanel bodyRow, List<ArticleRecord> results, ArticleRecord selected, int totalPages)
		{
			var left = new PPanel("KnowledgeLeft")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(0f, 1f)
			};
			left.AddChild(new PSpacer { PreferredSize = new Vector2(UiComponents.LeftColumnWidth, 0f), FlexSize = Vector2.zero });
			left.AddChild(new PLabel("KnowledgeListHeader")
			{
				Text = "文章列表 · 命中 " + results.Count + " 篇",
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			}.SetKleiBlueColor());

			var listPanel = new PPanel("KnowledgeList")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 3,
				FlexSize = new Vector2(1f, 0f)
			};
			int start = state.Page * PageSize;
			int end = Math.Min(results.Count, start + PageSize);
			if (results.Count == 0)
			{
				listPanel.AddChild(new PLabel("KnowledgeEmpty") { Text = "没有匹配的文章，请调整关键词、收藏或章节筛选。", FlexSize = new Vector2(1f, 0f) });
			}
			else
			{
				for (int i = start; i < end; i++)
				{
					ArticleRecord article = results[i];
					string articleId = article.Id;
					bool isSelected = selected != null && string.Equals(selected.Id, articleId, StringComparison.Ordinal);
					string favoriteMark = favorites.IsArticleFavorite(articleId) ? "★ " : "  ";
					string text = (isSelected ? "▶ " : "  ") + favoriteMark + UiText.Truncate(article.Title, UiComponents.ListUnits);
					listPanel.AddChild(UiComponents.MakeButton("Article_" + i, text, article.Title, source => host.SelectArticle(articleId), isSelected, 1f, 4));
				}
			}
			left.AddChild(new PScrollPane("KnowledgeListScroll")
			{
				Child = listPanel,
				ScrollVertical = true,
				ScrollHorizontal = false,
				AlwaysShowVertical = false,
				FlexSize = new Vector2(1f, 1f),
				BackColor = UiComponents.ScrollBackColor
			});

			var pagination = new PPanel("KnowledgePagination")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 4,
				FlexSize = new Vector2(1f, 0f)
			};
			pagination.AddChild(UiComponents.MakeButton("KnowledgePrevPage", "上一页", "上一页文章", source => host.ChangeKnowledgePage(-1), false, 0f, 6));
			pagination.AddChild(new PLabel("KnowledgePageLabel")
			{
				Text = "第 " + (state.Page + 1) + " / " + totalPages + " 页",
				FlexSize = new Vector2(1f, 0f)
			});
			pagination.AddChild(UiComponents.MakeButton("KnowledgeNextPage", "下一页", "下一页文章", source => host.ChangeKnowledgePage(1), false, 0f, 6));
			left.AddChild(pagination);
			bodyRow.AddChild(left);
		}

		private void BuildRight(PPanel bodyRow, ArticleRecord selected)
		{
			var right = new PPanel("KnowledgeRight")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(1f, 1f)
			};
			var reader = new PPanel("KnowledgeReader")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(1f, 0f),
				Margin = new RectOffset(8, 8, 4, 8)
			};
			if (selected == null)
			{
				UiComponents.AddWrappedLines(reader, "ReaderEmpty", "请在左侧列表选择一篇文章，或调整搜索条件。", UiComponents.ReaderUnits, 3);
			}
			else
			{
				string articleId = selected.Id;
				UiComponents.AddSectionHeader(reader, "文章阅读器");
				UiComponents.AddWrappedLines(reader, "ArticleTitle", selected.Title, UiComponents.ReaderUnits, 4);
				string chapter = selected.ChapterText.Length == 0 ? "未分类章节" : selected.ChapterText;
				UiComponents.AddWrappedLines(reader, "ArticleChapter", "章节：" + chapter, UiComponents.ReaderUnits, 2);
				if (selected.Tags.Count > 0)
					UiComponents.AddWrappedLines(reader, "ArticleTags", "标签：" + string.Join(" · ", selected.Tags.ToArray()), UiComponents.ReaderUnits, 2);
				if (selected.Summary.Length > 0)
					UiComponents.AddWrappedLines(reader, "ArticleSummary", "摘要：" + selected.Summary, UiComponents.ReaderUnits, 4);
				bool favorite = favorites.IsArticleFavorite(articleId);
				reader.AddChild(UiComponents.MakeButton("ArticleFavorite", favorite ? "取消收藏" : "收藏文章", favorite ? "从收藏中移除本文章" : "收藏本文章（持久化到本地模组数据目录）", source => host.ToggleArticleFavorite(articleId), favorite, 0f, 10));
				if (selected.Images.Count > 0)
					BuildImageArea(reader, selected);
				ArticleBody body = ContentPackLoader.TryGetBody(selected, out string bodyError);
				if (body != null)
				{
					UiComponents.AddSectionHeader(reader, "正文");
					UiComponents.AddBodyChunks(reader, "ArticleBody", body.PlainText, UiComponents.ReaderUnits, UiComponents.BodyChunkChars);
				}
				else
				{
					UiComponents.AddWrappedLines(reader, "ArticleBodyError", "正文加载失败：" + bodyError, UiComponents.ReaderUnits, 4);
				}
			}
			right.AddChild(new PScrollPane("KnowledgeReaderScroll")
			{
				Child = reader,
				ScrollVertical = true,
				ScrollHorizontal = false,
				AlwaysShowVertical = false,
				FlexSize = new Vector2(1f, 1f),
				BackColor = UiComponents.ScrollBackColor
			});
			bodyRow.AddChild(right);
		}

		private void BuildImageArea(PPanel reader, ArticleRecord selected)
		{
			int count = selected.Images.Count;
			int index = Math.Max(0, Math.Min(state.ImageIndex, count - 1));
			state.ImageIndex = index;
			ArticleImageRef image = selected.Images[index];
			reader.AddChild(new PLabel("ImageHeader")
			{
				Text = "附图 (第 " + (index + 1) + " / " + count + " 张)",
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			}.SetKleiBlueColor());
			var imageBar = new PPanel("ImageBar")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 6,
				FlexSize = new Vector2(1f, 0f)
			};
			imageBar.AddChild(UiComponents.MakeButton("ImagePrev", "上一张", "上一张附图", source => host.ShiftArticleImage(-1), false, 0f, 8));
			imageBar.AddChild(UiComponents.MakeButton("ImageNext", "下一张", "下一张附图", source => host.ShiftArticleImage(1), false, 0f, 8));
			string alt = image.Alt.Length == 0 ? "（无说明）" : image.Alt;
			imageBar.AddChild(new PLabel("ImageAlt") { Text = UiText.Truncate(alt, 62), ToolTip = alt, FlexSize = new Vector2(1f, 0f) });
			reader.AddChild(imageBar);
			Texture2D texture = ImageCache.Get(pack, image.Asset, out ImageLoadStatus status, out string message);
			if (texture != null && status == ImageLoadStatus.Ok)
			{
				UiComponents.FitPreview(texture, 620f, 280f, out float width, out float height);
				reader.AddChild(new TexturePreviewComponent(texture, width, height, alt));
			}
			else
			{
				string placeholder = "[图片无法显示] " + message + "（当前第 " + (index + 1) + "/" + count + " 张，已跳过加载，可按需切换其他图片）";
				UiComponents.AddWrappedLines(reader, "ImagePlaceholder", placeholder, UiComponents.ReaderUnits, 4);
			}
		}

		private void BuildUnavailable(PPanel tabRoot)
		{
			bool found = ContentPackLoader.LastLocation != null && ContentPackLoader.LastLocation.Found;
			var content = new PPanel("KnowledgeUnavailable")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 6,
				FlexSize = new Vector2(1f, 0f),
				Margin = new RectOffset(10, 10, 8, 10)
			};
			UiComponents.AddSectionHeader(content, found ? "知识库内容包校验失败" : "知识库尚未配置本地内容包");
			UiComponents.AddWrappedLines(content, "KnowledgeUnavailableIntro", "未检测到可用的本地私有内容包（schema_version 1）。知识库页签暂不可用；蓝图中心页签不受影响，可继续实时扫描本机 .blueprint 并使用放置探针。", 116, 5);
			UiComponents.AddSectionHeader(content, "配置方式（任选其一，按优先级）");
			int order = 1;
			foreach (string candidate in ContentPackLocator.DescribeCandidatePaths())
			{
				UiComponents.AddWrappedLines(content, "KnowledgeCandidate", order + ") " + candidate, 116, 3);
				order++;
			}
			UiComponents.AddWrappedLines(content, "KnowledgeConfigExample", "开发态零拷贝：在模组目录创建 oniplus_local.json，内容为 { \"content_pack_dir\": \"/Users/<user>/.../local-data/pack\" }；或在模组目录放置指向内容包的 content-pack 符号链接。", 116, 5);
			if (!string.IsNullOrEmpty(host.PackError))
				UiComponents.AddWrappedLines(content, "KnowledgePackError", "诊断信息：" + host.PackError, 116, 8);
			content.AddChild(UiComponents.MakeButton("KnowledgeRetryPack", "重新加载内容包", "重新读取 oniplus_local.json 或 content-pack", source => host.RetryContentPack(), false, 0f, 12));
			UiComponents.AddWrappedLines(content, "KnowledgeUnavailableFooter", "内容包位于本机私有目录，永不进入 Git；所有路径在读取前都会校验并拒绝 .. 与绝对路径逃逸。", 116, 4);
			tabRoot.AddChild(new PScrollPane("KnowledgeUnavailableScroll")
			{
				Child = content,
				ScrollVertical = true,
				ScrollHorizontal = false,
				AlwaysShowVertical = false,
				FlexSize = new Vector2(1f, 1f),
				BackColor = UiComponents.ScrollBackColor
			});
		}
	}
}
