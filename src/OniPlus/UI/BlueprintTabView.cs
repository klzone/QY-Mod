using System;
using System.Collections.Generic;
using System.Text;
using OniPlus.Blueprints;
using OniPlus.Content;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;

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

		internal void Build(PPanel tabRoot)
		{
			List<BlueprintRow> rows = BuildRows(localBlueprints, pack);
			List<BlueprintRow> results = FilterRows(rows);
			BlueprintRow selected = FindSelected(results);
			if (selected == null)
			{
				state.SelectedBlueprintFile = results.Count > 0 ? results[0].FileName : string.Empty;
				selected = results.Count > 0 ? results[0] : null;
			}

			BuildSearchBar(tabRoot, results.Count);
			var bodyRow = new PPanel("BlueprintBodyRow")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 8,
				FlexSize = new Vector2(1f, 1f)
			};
			BuildLeft(bodyRow, results, selected);
			BuildDetail(bodyRow, selected);
			tabRoot.AddChild(bodyRow);
		}

		private void BuildSearchBar(PPanel tabRoot, int resultCount)
		{
			var row = new PPanel("BlueprintSearchRow")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 6,
				FlexSize = new Vector2(1f, 0f)
			};
			PTextField field = new PTextField("BlueprintSearch")
			{
				Text = state.Query,
				PlaceholderText = "搜索蓝图名称、标签或 prefabId…",
				ToolTip = "输入关键词后按回车或点击搜索；支持名称、标签与主要 prefabId",
				FlexSize = new Vector2(1f, 0f)
			}.SetMinWidthInCharacters(18);
			field.AddOnRealize(realized =>
			{
				host.BlueprintInput = realized;
				TMP_InputField input = realized.GetComponent<TMP_InputField>();
				if (input != null)
				{
					input.onValueChanged.AddListener(text => state.Query = text ?? string.Empty);
					input.onSubmit.AddListener(text =>
					{
						state.Query = text ?? string.Empty;
						host.SubmitBlueprintSearch();
					});
					input.onSelect.AddListener(text => host.OnSearchFocusGained());
					input.onDeselect.AddListener(text => host.OnSearchFocusLost());
				}
			});
			row.AddChild(field);
			row.AddChild(UiComponents.MakeButton("BlueprintSearchButton", "搜索", "执行蓝图搜索（回车同效）", source => host.SubmitBlueprintSearch(), false, 0f, 8));
			row.AddChild(UiComponents.MakeButton("BlueprintClearButton", "清空", "清空关键词", source => host.ClearBlueprintSearch(), false, 0f, 8));
			row.AddChild(UiComponents.MakeButton("BlueprintFavoriteFilter", state.OnlyFavorites ? "仅看收藏：开" : "仅看收藏：关", "切换仅显示收藏蓝图", source => host.ToggleBlueprintFavorites(), state.OnlyFavorites, 0f, 8));
			string categoryLabel = string.IsNullOrEmpty(state.CategoryFilter) ? "全部" : UiText.Truncate(state.CategoryFilter, 12);
			row.AddChild(UiComponents.MakeButton("BlueprintCategoryFilter", "分类：" + categoryLabel, "循环切换蓝图分类标签筛选", source => host.CycleBlueprintCategory(), !string.IsNullOrEmpty(state.CategoryFilter), 0f, 8));
			row.AddChild(new PLabel("BlueprintHitCount") { Text = "命中 " + resultCount + " 张", FlexSize = new Vector2(0f, 0f) });
			tabRoot.AddChild(row);
		}

		private void BuildLeft(PPanel bodyRow, List<BlueprintRow> results, BlueprintRow selected)
		{
			var left = new PPanel("BlueprintLeft")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(0f, 1f)
			};
			left.AddChild(new PSpacer { PreferredSize = new Vector2(UiComponents.LeftColumnWidth, 0f), FlexSize = Vector2.zero });
			left.AddChild(new PLabel("BlueprintListHeader")
			{
				Text = "蓝图列表 · 实时扫描 " + localBlueprints.Count + " 张 · 命中 " + results.Count + " 张",
				TextStyle = PUITuning.Fonts.TextLightStyle,
				FlexSize = new Vector2(1f, 0f)
			}.SetKleiBlueColor());

			var listPanel = new PPanel("BlueprintList")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 3,
				FlexSize = new Vector2(1f, 0f)
			};
			if (results.Count == 0)
			{
				string empty = localBlueprints.Count == 0 && !string.IsNullOrEmpty(scanError) ? scanError : "没有匹配的蓝图，请调整关键词、收藏或分类筛选。";
				listPanel.AddChild(new PLabel("BlueprintEmpty") { Text = empty, FlexSize = new Vector2(1f, 0f) });
			}
			else
			{
				for (int i = 0; i < results.Count; i++)
				{
					BlueprintRow row = results[i];
					string fileName = row.FileName;
					bool isSelected = selected != null && string.Equals(selected.FileName, fileName, StringComparison.OrdinalIgnoreCase);
					string favorite = favorites.IsBlueprintFavorite(fileName) ? "★ " : "  ";
					string text = (isSelected ? "▶ " : "  ") + favorite + UiText.Truncate(row.DisplayName, 26) + " · 建筑 " + row.BuildingCount;
					listPanel.AddChild(UiComponents.MakeButton("Blueprint_" + i, text, row.DisplayName + " / " + fileName, source => host.SelectBlueprint(fileName), isSelected, 1f, 4));
				}
			}
			left.AddChild(new PScrollPane("BlueprintListScroll")
			{
				Child = listPanel,
				ScrollVertical = true,
				ScrollHorizontal = false,
				AlwaysShowVertical = false,
				FlexSize = new Vector2(1f, 1f),
				BackColor = UiComponents.ScrollBackColor
			});
			bodyRow.AddChild(left);
		}

		private void BuildDetail(PPanel bodyRow, BlueprintRow selected)
		{
			var right = new PPanel("BlueprintRight")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(1f, 1f)
			};
			var detail = new PPanel("BlueprintDetail")
			{
				Direction = PanelDirection.Vertical,
				Spacing = 4,
				FlexSize = new Vector2(1f, 0f),
				Margin = new RectOffset(8, 8, 4, 8)
			};
			if (selected == null)
			{
				UiComponents.AddWrappedLines(detail, "BlueprintNoSelection", "请在左侧选择一张蓝图，或调整搜索条件。", UiComponents.ReaderUnits, 3);
			}
			else
			{
				BuildDetailContent(detail, selected);
			}
			right.AddChild(new PScrollPane("BlueprintDetailScroll")
			{
				Child = detail,
				ScrollVertical = true,
				ScrollHorizontal = false,
				AlwaysShowVertical = false,
				FlexSize = new Vector2(1f, 1f),
				BackColor = UiComponents.ScrollBackColor
			});
			bodyRow.AddChild(right);
		}

		private void BuildDetailContent(PPanel detail, BlueprintRow selected)
		{
			BlueprintFileEntry local = selected.Local;
			BlueprintRecord index = selected.Index;
			string fileName = selected.FileName;
			BlueprintModStatus status = host.ModStatus ?? BlueprintModDetector.Detect();
			UiComponents.AddSectionHeader(detail, "蓝图详情");
			UiComponents.AddWrappedLines(detail, "BlueprintName", selected.DisplayName, UiComponents.ReaderUnits, 3);
			UiComponents.AddWrappedLines(detail, "BlueprintFile", "文件名：" + fileName, UiComponents.ReaderUnits, 3);
			string versionText = selected.Version >= 0 ? "v" + selected.Version : "未知";
			UiComponents.AddWrappedLines(detail, "BlueprintCounts", "版本 " + versionText + " · 建筑 " + selected.BuildingCount + " 条 · 设置 " + selected.SettingsCount + " 项", UiComponents.ReaderUnits, 2);
			if (local == null)
				UiComponents.AddWrappedLines(detail, "BlueprintLocalState", "本机文件状态：本机未找到该 .blueprint（仅内容包索引，放置探针不可用）", UiComponents.ReaderUnits, 3);
			else if (!local.Valid)
				UiComponents.AddWrappedLines(detail, "BlueprintLocalState", "本机文件状态：无效（" + local.Error + "）", UiComponents.ReaderUnits, 3);
			else
				UiComponents.AddWrappedLines(detail, "BlueprintLocalState", "本机文件状态：有效 · " + local.FilePath, UiComponents.ReaderUnits, 3);

			if (index != null)
			{
				UiComponents.AddWrappedLines(detail, "BlueprintDistinct", "去重建筑种类：" + index.DistinctPrefabCount + " · 标签：" + (selected.TagsText.Length == 0 ? "未分类" : selected.TagsText), UiComponents.ReaderUnits, 3);
				UiComponents.AddWrappedLines(detail, "BlueprintTopPrefabs", "主要建筑 prefabId Top：" + selected.TopPrefabsSummary, UiComponents.ReaderUnits, 5);
			}
			else
			{
				UiComponents.AddWrappedLines(detail, "BlueprintNoIndex", "内容包未加载或无此蓝图索引：仅显示本机实时扫描结果（prefabId Top 与标签不可用）。", UiComponents.ReaderUnits, 3);
			}

			UiComponents.AddSectionHeader(detail, "运行环境与探针状态");
			UiComponents.AddWrappedLines(detail, "BlueprintExpandedStatus", "Blueprints Expanded：" + status.Summary, UiComponents.ReaderUnits, 3);
			UiComponents.AddWrappedLines(detail, "BlueprintConflictStatus", "冲突状态：" + status.ConflictSummary, UiComponents.ReaderUnits, 3);
			UiComponents.AddWrappedLines(detail, "BlueprintBaseline", "基线版本：" + BlueprintModDetector.ExpectedExpandedVersion + " · 探针复用 P0.5 已验证入口（探针 A 直连 / 探针 B 选择窗兜底）。", UiComponents.ReaderUnits, 3);
			UiComponents.AddWrappedLines(detail, "BlueprintLastResult", "最近结果：" + host.LastResultText, UiComponents.ReaderUnits, 5);

			detail.AddChild(UiComponents.MakeButton("BlueprintProbeA", "[一键放置（直连）]", "探针 A：关闭面板后由 Expanded 加载选中蓝图并直接交给 UseBlueprintTool，再受控关闭其选择窗。", source => host.RequestProbe(false, local, selected.DisplayName), false, 1f, 8));
			detail.AddChild(UiComponents.MakeButton("BlueprintProbeB", "[选择窗放置（兜底）]", "探针 B：复制选中蓝图到受管目录，重载预选后由你在 Expanded 选择窗点击一次进入放置。", source => host.RequestProbe(true, local, selected.DisplayName), true, 1f, 8));
			var actionRow = new PPanel("BlueprintActionRow")
			{
				Direction = PanelDirection.Horizontal,
				Spacing = 6,
				FlexSize = new Vector2(1f, 0f)
			};
			bool favorite = favorites.IsBlueprintFavorite(fileName);
			actionRow.AddChild(UiComponents.MakeButton("BlueprintFavorite", favorite ? "[取消收藏]" : "[收藏蓝图]", "收藏/取消收藏该蓝图（持久化到本地模组数据目录）", source => host.ToggleBlueprintFavorite(fileName), favorite, 1f, 8));
			actionRow.AddChild(UiComponents.MakeButton("BlueprintSnapshot", "[写入诊断日志]", "把运行环境、反射符号、本机蓝图、内容包加载统计与最近结果写入 Player.log（前缀 [OniPlus]）", source => host.WriteSnapshot(), false, 1f, 8));
			detail.AddChild(actionRow);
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
