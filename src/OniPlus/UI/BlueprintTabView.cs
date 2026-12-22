using System;
using System.Collections.Generic;
using System.Text;
using OniPlus.Blueprints;
using OniPlus.Content;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	internal sealed class BlueprintRow
	{
		public string FileName = string.Empty;
		public string DisplayName = string.Empty;
		public List<string> Tags = new List<string>();
		public string TagsText = string.Empty;
		public string TopPrefabsSummary = string.Empty;
		public string PrefabSearchText = string.Empty;
		public BlueprintFileEntry Local;
		public BlueprintRecord Index;

		public int Version => Local != null ? Local.Version : (Index != null ? Index.BlueprintVersion : -1);
		public int BuildingCount => Local != null ? Local.BuildingCount : (Index != null ? Index.BuildingCount : 0);
		public int SettingsCount => Local != null ? Local.SettingsCount : (Index != null ? Index.SettingsCount : 0);
	}

	internal sealed class BlueprintTabView
	{
		private const int PageSize = UiComponents.PageSize;
		private readonly OniPlusMainScreen host;
		private readonly ContentPack pack;
		private readonly SearchService search;
		private readonly BlueprintState state;
		private readonly FavoritesStore favorites;
		private readonly List<BlueprintFileEntry> localBlueprints;
		private readonly string scanError;
		private readonly BlueprintModStatus modStatus;

		internal BlueprintTabView(
			OniPlusMainScreen host,
			ContentPack pack,
			SearchService search,
			BlueprintState state,
			FavoritesStore favorites,
			List<BlueprintFileEntry> localBlueprints,
			string scanError,
			BlueprintModStatus modStatus)
		{
			this.host = host;
			this.pack = pack;
			this.search = search;
			this.state = state;
			this.favorites = favorites;
			this.localBlueprints = localBlueprints ?? new List<BlueprintFileEntry>();
			this.scanError = scanError ?? string.Empty;
			this.modStatus = modStatus;
		}

		internal void Build(Transform toolbarRoot, RectTransform bodyRoot)
		{
			List<BlueprintRow> rows = BuildRows(localBlueprints, pack);
			List<BlueprintRow> results = FilterRows(rows);
			int totalPages = Math.Max(1, (results.Count + PageSize - 1) / PageSize);
			if (state.Page < 0)
				state.Page = 0;
			if (state.Page >= totalPages)
				state.Page = totalPages - 1;
			int start = state.Page * PageSize;
			int end = Math.Min(results.Count, start + PageSize);

			BlueprintRow selected = FindSelected(results);
			if (selected == null)
			{
				BlueprintRow first = null;
				if (results.Count > 0)
					first = start < results.Count ? results[start] : results[0];
				state.SelectedBlueprintFile = first != null ? first.FileName : string.Empty;
				selected = first;
			}

			BuildToolbar(toolbarRoot, results.Count);
			BuildBody(bodyRoot, results, selected, totalPages, start, end);
		}

		private void BuildToolbar(Transform toolbarRoot, int resultCount)
		{
			UiComponents.CreateSearchField(toolbarRoot, "BlueprintSearch", state.Query, "搜索蓝图名称、标签或 prefabId…",
				"输入关键词后按回车或点击搜索；支持名称、标签与主要 prefabId",
				realized => host.BlueprintInput = realized,
				text => state.Query = text ?? string.Empty,
				text =>
				{
					state.Query = text ?? string.Empty;
					host.SubmitBlueprintSearch();
				},
				host.OnSearchFocusGained,
				host.OnSearchFocusLost);

			Button searchButton = UiComponents.CreateButton(toolbarRoot, "BlueprintSearchButton", "搜索", "执行蓝图搜索（回车同效）", host.SubmitBlueprintSearch, false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(searchButton.gameObject, minWidth: 60f, preferredWidth: 64f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button clearButton = UiComponents.CreateButton(toolbarRoot, "BlueprintClearButton", "清空", "清空关键词", host.ClearBlueprintSearch, false, false, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(clearButton.gameObject, minWidth: 60f, preferredWidth: 64f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			Button favoriteButton = UiComponents.CreateButton(toolbarRoot, "BlueprintFavoriteFilter", state.OnlyFavorites ? "仅看收藏：开" : "仅看收藏：关", "切换仅显示收藏蓝图",
				host.ToggleBlueprintFavorites, state.OnlyFavorites, state.OnlyFavorites, TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(favoriteButton.gameObject, minWidth: 108f, preferredWidth: 120f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			string categoryLabel = string.IsNullOrEmpty(state.CategoryFilter) ? "全部" : UiText.Truncate(state.CategoryFilter, 14);
			Button categoryButton = UiComponents.CreateButton(toolbarRoot, "BlueprintCategoryFilter", "分类：" + categoryLabel, "循环切换蓝图分类标签筛选",
				host.CycleBlueprintCategory, !string.IsNullOrEmpty(state.CategoryFilter), !string.IsNullOrEmpty(state.CategoryFilter), TextAlignmentOptions.Midline, 13);
			UiComponents.Layout(categoryButton.gameObject, minWidth: 140f, preferredWidth: 160f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);

			TextMeshProUGUI hitCount = UiComponents.CreateText(toolbarRoot, "BlueprintHitCount", "命中 " + resultCount + " 张", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineRight, false, TextOverflowModes.Ellipsis, 13);
			UiComponents.Layout(hitCount.gameObject, minWidth: 80f, preferredWidth: 96f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
		}

		private void BuildBody(RectTransform bodyRoot, List<BlueprintRow> results, BlueprintRow selected, int totalPages, int start, int end)
		{
			RectTransform left = UiComponents.CreateLeftColumn(bodyRoot, "BlueprintLeft");
			RectTransform leftScroll = UiComponents.CreateScrollView(left, "BlueprintListScroll", new RectOffset(6, 6, 6, 6), 4f, out RectTransform listContent);
			UiComponents.Layout(leftScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			UiComponents.AddSectionBar(listContent, "BlueprintListHeader", "蓝图列表 · 实时扫描 " + localBlueprints.Count + " 张 · 命中 " + results.Count + " 张", 28f);

			RectTransform firstItem = null;
			if (results.Count == 0)
			{
				string empty = localBlueprints.Count == 0 && !string.IsNullOrEmpty(scanError) ? scanError : "没有匹配的蓝图，请调整关键词、收藏或分类筛选。";
				TextMeshProUGUI emptyLabel = UiComponents.CreateWrappedLabel(listContent, "BlueprintEmpty", empty, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.TopLeft, 13, UiComponents.SubTextColor);
				UiComponents.Layout(emptyLabel.gameObject, flexibleWidth: 1f, minHeight: 36f, flexibleHeight: 0f);
			}
			else
			{
				for (int i = start; i < end; i++)
				{
					BlueprintRow row = results[i];
					string fileName = row.FileName;
					bool isSelected = selected != null && string.Equals(selected.FileName, fileName, StringComparison.OrdinalIgnoreCase);
					string favoriteMark = favorites.IsBlueprintFavorite(fileName) ? "★ " : "  ";
					string text = (isSelected ? "▶ " : "  ") + favoriteMark + UiText.Truncate(row.DisplayName, 20) + " · 建筑 " + row.BuildingCount;
					Button item = UiComponents.CreateButton(listContent, "Blueprint_" + i, text, row.DisplayName + " / " + fileName, () => host.SelectBlueprint(fileName),
						isSelected, isSelected, TextAlignmentOptions.MidlineLeft, 13, 8f);
					UiComponents.Layout(item.gameObject, flexibleWidth: 1f, minHeight: 36f, preferredHeight: 38f, flexibleHeight: 0f);
					if (firstItem == null)
						firstItem = (RectTransform)item.transform;
				}
			}

			UiComponents.CreatePaginationBar(left, "BlueprintPagination", "第 " + (state.Page + 1) + " / " + totalPages + " 页",
				() => host.ChangeBlueprintPage(-1), () => host.ChangeBlueprintPage(1), state.Page > 0, state.Page + 1 < totalPages);

			RectTransform right = UiComponents.CreateRightColumn(bodyRoot, "BlueprintRight");
			BuildDetailHeader(right, selected);
			RectTransform rightScroll = UiComponents.CreateScrollView(right, "BlueprintDetailScroll", new RectOffset(10, 10, 10, 10), 8f, out RectTransform detailContent);
			UiComponents.Layout(rightScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			BuildDetailContent(detailContent, selected);

			host.SetLayoutTargets(new MainLayoutTargets
			{
				LeftScroll = leftScroll,
				LeftContent = listContent,
				RightScroll = rightScroll,
				RightContent = detailContent,
				FirstItem = firstItem
			});
		}

		private void BuildDetailHeader(Transform right, BlueprintRow selected)
		{
			RectTransform header = UiComponents.CreateRect(right, "BlueprintDetailHeader");
			UiComponents.Layout(header.gameObject, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(header.gameObject, new RectOffset(), 4f, UiComponents.AlignMiddleLeft, false, false, true, true);

			RectTransform titleGroup = UiComponents.CreateRect(header, "BlueprintDetailTitleGroup");
			UiComponents.Layout(titleGroup.gameObject, minWidth: 40f, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 1f);
			UiComponents.AddVertical(titleGroup.gameObject, new RectOffset(), 0f, UiComponents.AlignMiddleLeft, true, false, true, true);

			string titleText = selected != null ? selected.DisplayName : "未选择蓝图";
			string subText = selected != null
				? "版本 " + (selected.Version >= 0 ? "v" + selected.Version : "未知") + " · 建筑 " + selected.BuildingCount + " 条 · 设置 " + selected.SettingsCount + " 项"
				: "请从左侧列表选择一张蓝图";
			TextMeshProUGUI title = UiComponents.CreateLabel(titleGroup, "BlueprintDetailTitle", titleText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15);
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
			TextMeshProUGUI sub = UiComponents.CreateLabel(titleGroup, "BlueprintDetailSub", subText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 11, UiComponents.SubTextColor);
			UiComponents.Layout(sub.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			string fileName = selected != null ? selected.FileName : string.Empty;
			BlueprintFileEntry local = selected != null ? selected.Local : null;
			string displayName = selected != null ? selected.DisplayName : string.Empty;
			bool favorite = selected != null && favorites.IsBlueprintFavorite(fileName);

			Button favoriteButton = UiComponents.CreateButton(header, "BlueprintFavorite", favorite ? "[取消收藏]" : "[收藏蓝图]", "收藏/取消收藏该蓝图（持久化到本地模组数据目录）",
				() =>
				{
					if (!string.IsNullOrEmpty(fileName))
						host.ToggleBlueprintFavorite(fileName);
				}, favorite, favorite, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(favoriteButton.gameObject, minWidth: 80f, preferredWidth: 84f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			favoriteButton.interactable = selected != null;

			Button probeA = UiComponents.CreateButton(header, "BlueprintProbeA", "[一键放置（直连）]", "探针 A：关闭面板后由 Expanded 加载选中蓝图并直接交给 UseBlueprintTool，再受控关闭其选择窗。",
				() => host.RequestProbe(false, local, displayName), false, false, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(probeA.gameObject, minWidth: 118f, preferredWidth: 132f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			probeA.interactable = selected != null;

			Button probeB = UiComponents.CreateButton(header, "BlueprintProbeB", "[选择窗放置（兜底）]", "探针 B：复制选中蓝图到受管目录，重载预选后由你在 Expanded 选择窗点击一次进入放置。",
				() => host.RequestProbe(true, local, displayName), true, false, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(probeB.gameObject, minWidth: 132f, preferredWidth: 144f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			probeB.interactable = selected != null;

			Button snapshot = UiComponents.CreateButton(header, "BlueprintSnapshot", "[写入诊断日志]", "把运行环境、反射符号、本机蓝图、内容包加载统计与最近结果写入 Player.log（前缀 [OniPlus]）",
				host.WriteSnapshot, false, false, TextAlignmentOptions.Midline, 12, 4f);
			UiComponents.Layout(snapshot.gameObject, minWidth: 102f, preferredWidth: 110f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
		}

		private void BuildDetailContent(Transform detail, BlueprintRow selected)
		{
			if (selected == null)
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintNoSelection", "请在左侧选择一张蓝图，或调整搜索条件。", 13, UiComponents.SubTextColor);
				return;
			}
			BlueprintFileEntry local = selected.Local;
			BlueprintRecord index = selected.Index;
			BlueprintModStatus status = host.ModStatus ?? BlueprintModDetector.Detect();
			UiComponents.AddSectionBar(detail, "BlueprintDetailSection", "蓝图详情", 28f);
			UiComponents.AddParagraphBlock(detail, "BlueprintName", selected.DisplayName, 15);
			UiComponents.AddParagraphBlock(detail, "BlueprintFile", "文件名：" + selected.FileName, 13);
			string versionText = selected.Version >= 0 ? "v" + selected.Version : "未知";
			UiComponents.AddParagraphBlock(detail, "BlueprintCounts", "版本 " + versionText + " · 建筑 " + selected.BuildingCount + " 条 · 设置 " + selected.SettingsCount + " 项", 13);
			if (local == null)
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：本机未找到该 .blueprint（仅内容包索引，放置探针不可用）", 13, UiComponents.SubTextColor);
			else if (!local.Valid)
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：无效（" + local.Error + "）", 13, UiComponents.SubTextColor);
			else
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：有效 · " + local.FilePath, 12, UiComponents.SubTextColor);

			if (index != null)
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintDistinct", "去重建筑种类：" + index.DistinctPrefabCount + " · 标签：" + (selected.TagsText.Length == 0 ? "未分类" : selected.TagsText), 13);
				UiComponents.AddParagraphBlock(detail, "BlueprintTopPrefabs", "主要建筑 prefabId Top：" + selected.TopPrefabsSummary, 13);
			}
			else
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintNoIndex", "内容包未加载或无此蓝图索引：仅显示本机实时扫描结果（prefabId Top 与标签不可用）。", 13, UiComponents.SubTextColor);
			}

			UiComponents.AddSectionBar(detail, "ProbeStatusSection", "运行环境与探针状态", 28f);
			UiComponents.AddParagraphBlock(detail, "BlueprintExpandedStatus", "Blueprints Expanded：" + status.Summary, 13);
			UiComponents.AddParagraphBlock(detail, "BlueprintConflictStatus", "冲突状态：" + status.ConflictSummary, 13);
			UiComponents.AddParagraphBlock(detail, "BlueprintBaseline", "基线版本：" + BlueprintModDetector.ExpectedExpandedVersion + " · 探针复用 P0.5 已验证入口（探针 A 直连 / 探针 B 选择窗兜底）。", 12, UiComponents.SubTextColor);
			UiComponents.AddParagraphBlock(detail, "BlueprintLastResult", "最近结果：" + host.LastResultText, 13, UiComponents.SubTextColor);
		}

		private List<BlueprintRow> FilterRows(List<BlueprintRow> rows)
		{
			var result = new List<BlueprintRow>();
			string normalized = SearchService.NormalizeQuery(state.Query);
			if (pack != null && search != null)
			{
				var rowByFile = new Dictionary<string, BlueprintRow>(StringComparer.OrdinalIgnoreCase);
				foreach (BlueprintRow row in rows)
					rowByFile[row.FileName] = row;
				var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				List<BlueprintRecord> matched = search.SearchBlueprints(state.Query, state.OnlyFavorites, state.CategoryFilter, favorites.BlueprintFiles);
				foreach (BlueprintRecord record in matched)
				{
					if (used.Add(record.File) && rowByFile.TryGetValue(record.File, out BlueprintRow row))
						result.Add(row);
				}
				foreach (BlueprintRow row in rows)
				{
					if (row.Index != null || !used.Add(row.FileName))
						continue;
					if (state.OnlyFavorites && !favorites.IsBlueprintFavorite(row.FileName))
						continue;
					if (!string.IsNullOrEmpty(state.CategoryFilter))
						continue;
					if (normalized.Length > 0 && !RowMatches(row, normalized))
						continue;
					result.Add(row);
				}
				return result;
			}

			foreach (BlueprintRow row in rows)
			{
				if (state.OnlyFavorites && !favorites.IsBlueprintFavorite(row.FileName))
					continue;
				if (!string.IsNullOrEmpty(state.CategoryFilter) && !row.Tags.Contains(state.CategoryFilter))
					continue;
				if (normalized.Length > 0 && !RowMatches(row, normalized))
					continue;
				result.Add(row);
			}
			return result;
		}

		private static bool RowMatches(BlueprintRow row, string normalized)
		{
			if (Contains(row.DisplayName, normalized) || Contains(row.FileName, normalized))
				return true;
			foreach (string tag in row.Tags)
			{
				if (Contains(tag, normalized))
					return true;
			}
			return Contains(row.PrefabSearchText, normalized);
		}

		private static bool Contains(string text, string normalized)
		{
			return !string.IsNullOrEmpty(text) && text.IndexOf(normalized, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private BlueprintRow FindSelected(List<BlueprintRow> results)
		{
			if (string.IsNullOrEmpty(state.SelectedBlueprintFile))
				return null;
			for (int i = 0; i < results.Count; i++)
			{
				if (string.Equals(results[i].FileName, state.SelectedBlueprintFile, StringComparison.OrdinalIgnoreCase))
					return results[i];
			}
			return null;
		}

		internal static List<BlueprintRow> BuildRows(List<BlueprintFileEntry> localEntries, ContentPack pack)
		{
			var rows = new List<BlueprintRow>();
			var localFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			if (localEntries != null)
			{
				foreach (BlueprintFileEntry entry in localEntries)
				{
					if (entry == null || string.IsNullOrEmpty(entry.FileName))
						continue;
					BlueprintRecord index = null;
					if (pack != null)
						pack.BlueprintsByFile.TryGetValue(entry.FileName, out index);
					rows.Add(CreateRow(entry.FileName, index, entry));
					localFiles.Add(entry.FileName);
				}
			}
			if (pack != null)
			{
				foreach (BlueprintRecord record in pack.Blueprints)
				{
					if (!localFiles.Contains(record.File))
						rows.Add(CreateRow(record.File, record, null));
				}
			}
			return rows;
		}

		private static BlueprintRow CreateRow(string fileName, BlueprintRecord index, BlueprintFileEntry local)
		{
			var row = new BlueprintRow
			{
				FileName = fileName,
				Local = local,
				Index = index
			};
			if (index != null)
			{
				row.Tags.AddRange(index.Tags);
				row.TagsText = string.Join(" · ", index.Tags.ToArray());
				var top = new StringBuilder();
				var prefabAll = new StringBuilder();
				int limit = Math.Min(6, index.TopPrefabs.Count);
				for (int i = 0; i < index.TopPrefabs.Count; i++)
				{
					BlueprintPrefabCount prefab = index.TopPrefabs[i];
					if (prefabAll.Length > 0)
						prefabAll.Append(' ');
					prefabAll.Append(prefab.PrefabId);
					if (i < limit)
					{
						if (top.Length > 0)
							top.Append(" · ");
						top.Append(prefab.PrefabId).Append('×').Append(prefab.Count);
					}
				}
				if (index.TopPrefabs.Count > limit)
					top.Append(" 等");
				row.TopPrefabsSummary = top.Length > 0 ? top.ToString() : "（无）";
				row.PrefabSearchText = prefabAll.ToString();
			}
			if (index != null && !string.IsNullOrEmpty(index.Name))
				row.DisplayName = index.Name;
			else if (local != null && !string.IsNullOrEmpty(local.FriendlyName))
				row.DisplayName = local.FriendlyName;
			else
				row.DisplayName = System.IO.Path.GetFileNameWithoutExtension(fileName);
			return row;
		}
	}
}
