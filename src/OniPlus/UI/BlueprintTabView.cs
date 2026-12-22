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
		private readonly BlueprintGuideMatcher guideMatcher;

		internal BlueprintTabView(OniPlusMainScreen host, ContentPack pack, SearchService search, BlueprintState state,
			FavoritesStore favorites, List<BlueprintFileEntry> localBlueprints, string scanError, BlueprintModStatus modStatus,
			BlueprintGuideMatcher guideMatcher)
		{
			this.host = host;
			this.pack = pack;
			this.search = search;
			this.state = state;
			this.favorites = favorites;
			this.localBlueprints = localBlueprints ?? new List<BlueprintFileEntry>();
			this.scanError = scanError ?? string.Empty;
			this.modStatus = modStatus;
			this.guideMatcher = guideMatcher;
		}

		internal void Build(Transform toolbarRoot, RectTransform bodyRoot)
		{
			List<BlueprintRow> rows = BuildRows(localBlueprints, pack);
			if (!string.IsNullOrEmpty(state.CategoryFilter))
			{
				bool valid = false;
				foreach (BlueprintRow row in rows)
				{
					if (row.Tags.Contains(state.CategoryFilter)) { valid = true; break; }
				}
				if (!valid)
					state.CategoryFilter = string.Empty;
			}
			List<BlueprintRow> results = FilterRows(rows);
			int totalPages = Math.Max(1, (results.Count + PageSize - 1) / PageSize);
			state.Page = Math.Max(0, Math.Min(state.Page, totalPages - 1));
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
			BuildBody(bodyRoot, rows, results, selected, totalPages, start, end);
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
				host.OnSearchFocusGained, host.OnSearchFocusLost);

			Button searchButton = UiComponents.CreateButton(toolbarRoot, "BlueprintSearchButton", "搜索", "执行蓝图搜索（回车同效）", host.SubmitBlueprintSearch, false, false, TextAlignmentOptions.Midline, 15);
			UiComponents.Layout(searchButton.gameObject, minWidth: 62f, preferredWidth: 68f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			Button clearButton = UiComponents.CreateButton(toolbarRoot, "BlueprintClearButton", "清空", "清空关键词", host.ClearBlueprintSearch, false, false, TextAlignmentOptions.Midline, 15);
			UiComponents.Layout(clearButton.gameObject, minWidth: 62f, preferredWidth: 68f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			Button favoriteButton = UiComponents.CreateButton(toolbarRoot, "BlueprintFavoriteFilter", state.OnlyFavorites ? "仅看收藏：开" : "仅看收藏：关", "切换仅显示收藏蓝图",
				host.ToggleBlueprintFavorites, state.OnlyFavorites, state.OnlyFavorites, TextAlignmentOptions.Midline, 15);
			UiComponents.Layout(favoriteButton.gameObject, minWidth: 120f, preferredWidth: 136f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			TextMeshProUGUI hitCount = UiComponents.CreateText(toolbarRoot, "BlueprintHitCount", "命中 " + resultCount + " 张", PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineRight, false, TextOverflowModes.Ellipsis, 15);
			UiComponents.Layout(hitCount.gameObject, minWidth: 90f, preferredWidth: 110f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
		}

		private List<KeyValuePair<string, string>> BuildCategoryOptions(List<BlueprintRow> allRows)
		{
			var counts = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (BlueprintRow row in allRows)
			{
				foreach (string tag in row.Tags)
				{
					if (string.IsNullOrEmpty(tag)) continue;
					counts.TryGetValue(tag, out int count);
					counts[tag] = count + 1;
				}
			}
			var sorted = new List<KeyValuePair<string, int>>(counts);
			sorted.Sort((left, right) =>
			{
				int c = right.Value.CompareTo(left.Value);
				return c != 0 ? c : string.CompareOrdinal(left.Key, right.Key);
			});
			var options = new List<KeyValuePair<string, string>>();
			bool matched = string.IsNullOrEmpty(state.CategoryFilter);
			foreach (KeyValuePair<string, int> pair in sorted)
			{
				if (string.Equals(pair.Key, state.CategoryFilter, StringComparison.Ordinal))
					matched = true;
				options.Add(new KeyValuePair<string, string>(pair.Key, pair.Key));
			}
			if (!matched)
				state.CategoryFilter = string.Empty;
			return options;
		}

		private void BuildBody(RectTransform bodyRoot, List<BlueprintRow> allRows, List<BlueprintRow> results, BlueprintRow selected, int totalPages, int start, int end)
		{
			UiComponents.CreateFilterBar(bodyRoot, "BlueprintCategoryBar", "全部", BuildCategoryOptions(allRows), state.CategoryFilter,
				category => host.SetBlueprintCategory(category), host.WindowInnerWidth);
			RectTransform columns = UiComponents.CreateBodyColumns(bodyRoot, "BlueprintColumns", 12f);
			RectTransform left = UiComponents.CreateLeftColumn(columns, "BlueprintLeft");
			RectTransform leftScroll = UiComponents.CreateScrollView(left, "BlueprintListScroll", new RectOffset(6, 6, 6, 6), 4f, out RectTransform listContent);
			UiComponents.Layout(leftScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 120f);
			UiComponents.AddSectionBar(listContent, "BlueprintListHeader", "蓝图列表 · 实时扫描 " + localBlueprints.Count + " 张 · 命中 " + results.Count + " 张", 30f);
			RectTransform firstItem = null;
			if (results.Count == 0)
			{
				string empty = localBlueprints.Count == 0 && !string.IsNullOrEmpty(scanError) ? scanError : "没有匹配的蓝图，请调整关键词、收藏或分类按钮。";
				TextMeshProUGUI emptyLabel = UiComponents.CreateWrappedLabel(listContent, "BlueprintEmpty", empty, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.TopLeft, 15, UiComponents.SubTextColor);
				UiComponents.Layout(emptyLabel.gameObject, flexibleWidth: 1f, minHeight: 38f, flexibleHeight: 0f);
			}
			else
			{
				for (int i = start; i < end; i++)
				{
					BlueprintRow row = results[i];
					string fileName = row.FileName;
					bool isSelected = selected != null && string.Equals(selected.FileName, fileName, StringComparison.OrdinalIgnoreCase);
					string favoriteMark = favorites.IsBlueprintFavorite(fileName) ? "★ " : "  ";
					string text = (isSelected ? "▶ " : "  ") + favoriteMark + UiText.Truncate(row.DisplayName, 22) + " · 建筑 " + row.BuildingCount;
					Button item = UiComponents.CreateButton(listContent, "Blueprint_" + i, text, row.DisplayName + " / " + fileName, () => host.SelectBlueprint(fileName),
						isSelected, isSelected, TextAlignmentOptions.MidlineLeft, 16, 8f);
					UiComponents.Layout(item.gameObject, flexibleWidth: 1f, minHeight: 42f, preferredHeight: 44f, flexibleHeight: 0f);
					if (firstItem == null)
						firstItem = (RectTransform)item.transform;
				}
			}
			UiComponents.CreatePaginationBar(left, "BlueprintPagination", "第 " + (state.Page + 1) + " / " + totalPages + " 页",
				() => host.ChangeBlueprintPage(-1), () => host.ChangeBlueprintPage(1), state.Page > 0, state.Page + 1 < totalPages);

			RectTransform right = UiComponents.CreateRightColumn(columns, "BlueprintRight");
			BuildDetailHeader(right, selected);
			BlueprintGuideResult guide = new BlueprintGuideResult();
			BlueprintLayoutData layoutData = null;
			Texture2D schematicTexture = null;
			if (selected != null)
			{
				BlueprintRecord record = selected.Index ?? new BlueprintRecord { Name = selected.DisplayName, File = selected.FileName, Tags = new List<string>(selected.Tags) };
				if (guideMatcher != null)
					guide = guideMatcher.Match(record);
				layoutData = BlueprintSchematicRenderer.GetOrRender(selected.Local != null ? selected.Local.FilePath : string.Empty, selected.DisplayName, out schematicTexture);
			}
			else
			{
				BlueprintSchematicRenderer.ClearCache();
			}
			new BlueprintVisualPanel(host, pack, state, guide, layoutData, schematicTexture).Build(right);
			RectTransform rightScroll = UiComponents.CreateScrollView(right, "BlueprintDetailScroll", new RectOffset(10, 10, 10, 10), 8f, out RectTransform detailContent);
			UiComponents.Layout(rightScroll.gameObject, flexibleWidth: 1f, flexibleHeight: 1f, minHeight: 100f);
			host.SetActiveDetailScroll(rightScroll.GetComponent<ScrollRect>());
			new BlueprintDetailView(host, selected, guide, layoutData, guideMatcher).Build(detailContent);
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
			UiComponents.Layout(titleGroup.gameObject, minWidth: 0f, flexibleWidth: 1f, minHeight: 48f, preferredHeight: 48f, flexibleHeight: 1f);
			UiComponents.AddVertical(titleGroup.gameObject, new RectOffset(), 0f, UiComponents.AlignMiddleLeft, true, false, true, true);
			string titleText = selected != null ? selected.DisplayName : "未选择蓝图";
			string subText = selected != null
				? "版本 " + (selected.Version >= 0 ? "v" + selected.Version : "未知") + " · 建筑 " + selected.BuildingCount + " 条 · 设置 " + selected.SettingsCount + " 项"
				: "请从左侧列表选择一张蓝图";
			TextMeshProUGUI title = UiComponents.CreateLabel(titleGroup, "BlueprintDetailTitle", titleText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 20);
			title.fontStyle = FontStyles.Bold;
			UiComponents.Layout(title.gameObject, flexibleWidth: 1f, minHeight: 26f, preferredHeight: 26f, flexibleHeight: 0f);
			TextMeshProUGUI sub = UiComponents.CreateLabel(titleGroup, "BlueprintDetailSub", subText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 14, UiComponents.SubTextColor);
			UiComponents.Layout(sub.gameObject, flexibleWidth: 1f, minHeight: 20f, preferredHeight: 20f, flexibleHeight: 0f);

			string fileName = selected != null ? selected.FileName : string.Empty;
			BlueprintFileEntry local = selected != null ? selected.Local : null;
			string displayName = selected != null ? selected.DisplayName : string.Empty;
			bool favorite = selected != null && favorites.IsBlueprintFavorite(fileName);
			Button favoriteButton = UiComponents.CreateButton(header, "BlueprintFavorite", favorite ? "[取消收藏]" : "[收藏蓝图]", "收藏/取消收藏该蓝图（持久化到本地模组数据目录）",
				() => { if (!string.IsNullOrEmpty(fileName)) host.ToggleBlueprintFavorite(fileName); }, favorite, favorite, TextAlignmentOptions.Midline, 14, 3f);
			UiComponents.Layout(favoriteButton.gameObject, minWidth: 88f, preferredWidth: 92f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			favoriteButton.interactable = selected != null;
			Button probeA = UiComponents.CreateButton(header, "BlueprintProbeA", "[一键放置（直连）]", "探针 A：关闭面板后由 Expanded 加载选中蓝图并直接交给 UseBlueprintTool，再受控关闭其选择窗。",
				() => host.RequestProbe(false, local, displayName), false, false, TextAlignmentOptions.Midline, 14, 3f);
			UiComponents.Layout(probeA.gameObject, minWidth: 136f, preferredWidth: 148f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			probeA.interactable = selected != null;
			Button probeB = UiComponents.CreateButton(header, "BlueprintProbeB", "[选择窗放置（兜底）]", "探针 B：复制选中蓝图到受管目录，重载预选后由你在 Expanded 选择窗点击一次进入放置。",
				() => host.RequestProbe(true, local, displayName), true, false, TextAlignmentOptions.Midline, 14, 3f);
			UiComponents.Layout(probeB.gameObject, minWidth: 150f, preferredWidth: 164f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			probeB.interactable = selected != null;
			Button snapshot = UiComponents.CreateButton(header, "BlueprintSnapshot", "[写入诊断日志]", "把运行环境、反射符号、本机蓝图、内容包加载统计与最近结果写入 Player.log（前缀 [OniPlus]）",
				host.WriteSnapshot, false, false, TextAlignmentOptions.Midline, 14, 3f);
			UiComponents.Layout(snapshot.gameObject, minWidth: 112f, preferredWidth: 120f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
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
					if (state.OnlyFavorites && !favorites.IsBlueprintFavorite(row.FileName)) continue;
					if (!string.IsNullOrEmpty(state.CategoryFilter)) continue;
					if (normalized.Length > 0 && !RowMatches(row, normalized)) continue;
					result.Add(row);
				}
				return result;
			}
			foreach (BlueprintRow row in rows)
			{
				if (state.OnlyFavorites && !favorites.IsBlueprintFavorite(row.FileName)) continue;
				if (!string.IsNullOrEmpty(state.CategoryFilter) && !row.Tags.Contains(state.CategoryFilter)) continue;
				if (normalized.Length > 0 && !RowMatches(row, normalized)) continue;
				result.Add(row);
			}
			return result;
		}

		private static bool RowMatches(BlueprintRow row, string normalized)
		{
			if (Contains(row.DisplayName, normalized) || Contains(row.FileName, normalized)) return true;
			foreach (string tag in row.Tags)
				if (Contains(tag, normalized)) return true;
			return Contains(row.PrefabSearchText, normalized);
		}

		private static bool Contains(string text, string normalized)
		{
			return !string.IsNullOrEmpty(text) && text.IndexOf(normalized, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private BlueprintRow FindSelected(List<BlueprintRow> results)
		{
			if (string.IsNullOrEmpty(state.SelectedBlueprintFile)) return null;
			for (int i = 0; i < results.Count; i++)
				if (string.Equals(results[i].FileName, state.SelectedBlueprintFile, StringComparison.OrdinalIgnoreCase)) return results[i];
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
					if (entry == null || string.IsNullOrEmpty(entry.FileName)) continue;
					BlueprintRecord index = null;
					if (pack != null) pack.BlueprintsByFile.TryGetValue(entry.FileName, out index);
					rows.Add(CreateRow(entry.FileName, index, entry));
					localFiles.Add(entry.FileName);
				}
			}
			if (pack != null)
				foreach (BlueprintRecord record in pack.Blueprints)
					if (!localFiles.Contains(record.File)) rows.Add(CreateRow(record.File, record, null));
			return rows;
		}

		private static BlueprintRow CreateRow(string fileName, BlueprintRecord index, BlueprintFileEntry local)
		{
			var row = new BlueprintRow { FileName = fileName, Local = local, Index = index };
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
					if (prefabAll.Length > 0) prefabAll.Append(' ');
					prefabAll.Append(prefab.PrefabId);
					if (i < limit)
					{
						if (top.Length > 0) top.Append(" · ");
						top.Append(prefab.PrefabId).Append('×').Append(prefab.Count);
					}
				}
				if (index.TopPrefabs.Count > limit) top.Append(" 等");
				row.TopPrefabsSummary = top.Length > 0 ? top.ToString() : "（无）";
				row.PrefabSearchText = prefabAll.ToString();
			}
			if (index != null && !string.IsNullOrEmpty(index.Name)) row.DisplayName = index.Name;
			else if (local != null && !string.IsNullOrEmpty(local.FriendlyName)) row.DisplayName = local.FriendlyName;
			else row.DisplayName = System.IO.Path.GetFileNameWithoutExtension(fileName);
			return row;
		}
	}
}
