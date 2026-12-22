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
	/// <summary>
	/// Builds the scrollable lower detail area for a blueprint: engineering parameter card,
	/// construction hints, related guide snippets with a jump button, and probe status.
	/// </summary>
	internal sealed class BlueprintDetailView
	{
		private readonly OniPlusMainScreen host;
		private readonly BlueprintRow row;
		private readonly BlueprintRecord blueprintRecord;
		private readonly BlueprintGuideResult guide;
		private readonly BlueprintLayoutData layoutData;
		private readonly BlueprintGuideMatcher guideMatcher;

		internal BlueprintDetailView(OniPlusMainScreen host, BlueprintRow row, BlueprintGuideResult guide,
			BlueprintLayoutData layoutData, BlueprintGuideMatcher guideMatcher)
		{
			this.host = host;
			this.row = row;
			this.guide = guide ?? new BlueprintGuideResult();
			this.layoutData = layoutData;
			this.guideMatcher = guideMatcher;
			blueprintRecord = row != null ? row.Index : null;
			if (blueprintRecord == null && row != null)
			{
				blueprintRecord = new BlueprintRecord
				{
					Name = row.DisplayName,
					File = row.FileName,
					Tags = new List<string>(row.Tags)
				};
			}
		}

		internal void Build(Transform detail)
		{
			if (row == null)
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintNoSelection", "请在左侧选择一张蓝图，或调整搜索条件。", 16, UiComponents.SubTextColor);
				return;
			}
			BuildEngineeringCard(detail);
			BuildGuideReferences(detail);
			BuildProbeStatus(detail);
		}

		private void BuildEngineeringCard(Transform detail)
		{
			UiComponents.AddSectionBar(detail, "EngineeringSection", "工程参数卡 · 建设指南", 30f);
			string dimensionText = layoutData != null && layoutData.Valid
				? layoutData.Width + " × " + layoutData.Height + " 格"
				: "未解析到本机蓝图";
			int buildingCount = layoutData != null && layoutData.Valid ? layoutData.BuildingCount : row.BuildingCount;
			int settingsCount = layoutData != null && layoutData.Valid ? layoutData.SettingsCount : row.SettingsCount;
			UiComponents.AddParagraphBlock(detail, "BlueprintCounts", "占地尺寸：" + dimensionText + " · 建筑总数：" + buildingCount + " 条 · 设置数：" + settingsCount + " 项", 16);

			if (layoutData != null && layoutData.Valid && layoutData.CoreEquipment.Count > 0)
			{
				var builder = new StringBuilder("核心设备 Top：");
				for (int i = 0; i < layoutData.CoreEquipment.Count && i < 6; i++)
				{
					if (i > 0)
						builder.Append(" · ");
					builder.Append(layoutData.CoreEquipment[i].Name).Append('×').Append(layoutData.CoreEquipment[i].Count);
				}
				if (layoutData.CoreEquipment.Count > 6)
					builder.Append(" 等");
				UiComponents.AddParagraphBlock(detail, "BlueprintCoreEquipment", builder.ToString(), 15);
			}
			else
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintCoreEquipment", "核心设备 Top：未解析到核心设备清单。", 15, UiComponents.SubTextColor);
			}

			if (layoutData != null && layoutData.Valid && layoutData.MaterialCounts.Count > 0)
			{
				var builder = new StringBuilder("材料汇总：");
				for (int i = 0; i < layoutData.MaterialCounts.Count && i < 6; i++)
				{
					if (i > 0)
						builder.Append(" · ");
					builder.Append(layoutData.MaterialCounts[i].Name).Append('×').Append(layoutData.MaterialCounts[i].Count);
				}
				if (layoutData.MaterialCounts.Count > 6)
					builder.Append(" 等");
				UiComponents.AddParagraphBlock(detail, "BlueprintMaterials", builder.ToString(), 15);
			}
			else
			{
				UiComponents.AddParagraphBlock(detail, "BlueprintMaterials", "材料汇总：需本机 .blueprint 文件解析。", 15, UiComponents.SubTextColor);
			}

			if (layoutData != null && layoutData.Valid && layoutData.Hints.Count > 0)
			{
				foreach (string hint in layoutData.Hints)
					UiComponents.AddParagraphBlock(detail, "BlueprintConstructionHint", "施工提示：" + hint, 15, new Color(0.90f, 0.95f, 0.92f, 1f));
			}

			string versionText = row.Version >= 0 ? "v" + row.Version : "未知";
			UiComponents.AddParagraphBlock(detail, "BlueprintFile", "文件：" + row.FileName + " · 版本 " + versionText, 15);
			if (row.Local == null)
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：本机未找到该 .blueprint（仅内容包索引，结构简图与探针不可用）", 15, UiComponents.SubTextColor);
			else if (!row.Local.Valid)
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：无效（" + row.Local.Error + "）", 15, UiComponents.SubTextColor);
			else
				UiComponents.AddParagraphBlock(detail, "BlueprintLocalState", "本机文件状态：有效 · " + row.Local.FilePath, 15, UiComponents.SubTextColor);
			if (row.Index != null)
				UiComponents.AddParagraphBlock(detail, "BlueprintDistinct", "去重建筑种类：" + row.Index.DistinctPrefabCount + " · 标签：" + (row.TagsText.Length == 0 ? "未分类" : row.TagsText), 15);
		}

		private void BuildGuideReferences(Transform detail)
		{
			UiComponents.AddSectionBar(detail, "GuideSection", "关联攻略建设参考", 30f);
			if (guide.Matches.Count == 0 || guideMatcher == null)
			{
				UiComponents.AddParagraphBlock(detail, "GuideNoMatch", "暂未匹配到对应攻略文章；可查看上方结构简图，或从知识库搜索蓝图名称关键词。", 15, UiComponents.SubTextColor);
				return;
			}
			List<BlueprintGuideReference> references = guideMatcher.BuildReferences(guide, blueprintRecord, 2, 3);
			if (references.Count == 0)
			{
				UiComponents.AddParagraphBlock(detail, "GuideMatchedOnly", "匹配到关联攻略：" + guide.BestMatch.Article.Title + "（未抽取到关键建设段落，可打开完整攻略查看）。", 15);
			}
			else
			{
				foreach (BlueprintGuideReference reference in references)
				{
					UiComponents.AddParagraphBlock(detail, "GuideRefTitle", "《" + reference.ArticleTitle + "》", 16, new Color(1f, 0.90f, 0.62f, 1f));
					foreach (string paragraph in reference.Paragraphs)
						UiComponents.AddParagraphBlock(detail, "GuideRefParagraph", "· " + paragraph, 15);
				}
			}
			if (guide.BestMatch != null && guide.BestMatch.Article != null)
			{
				string articleId = guide.BestMatch.Article.Id;
				RectTransform rowRect = UiComponents.CreateRect(detail, "GuideJumpRow");
				UiComponents.Layout(rowRect.gameObject, flexibleWidth: 1f, minHeight: 36f, preferredHeight: 36f, flexibleHeight: 0f);
				UiComponents.AddHorizontal(rowRect.gameObject, new RectOffset(), 8f, UiComponents.AlignMiddleLeft, false, false, true, true);
				Button jump = UiComponents.CreateButton(rowRect, "GuideJumpButton", "[在知识库打开完整攻略 →]", "切换到知识库页并定位到这篇关联攻略",
					() => host.OpenGuideArticle(articleId), false, false, TextAlignmentOptions.Midline, 14, 8f);
				UiComponents.Layout(jump.gameObject, minWidth: 230f, preferredWidth: 260f, flexibleWidth: 0f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
				UiComponents.SetButtonGold(jump);
			}
		}

		private void BuildProbeStatus(Transform detail)
		{
			BlueprintModStatus status = host.ModStatus ?? BlueprintModDetector.Detect();
			UiComponents.AddSectionBar(detail, "ProbeStatusSection", "运行环境与探针状态", 30f);
			UiComponents.AddParagraphBlock(detail, "BlueprintExpandedStatus", "Blueprints Expanded：" + status.Summary, 15);
			UiComponents.AddParagraphBlock(detail, "BlueprintConflictStatus", "冲突状态：" + status.ConflictSummary, 15);
			UiComponents.AddParagraphBlock(detail, "BlueprintBaseline", "基线版本：" + BlueprintModDetector.ExpectedExpandedVersion + " · 探针 A 直连 / 探针 B 选择窗兜底。", 15, UiComponents.SubTextColor);
			UiComponents.AddParagraphBlock(detail, "BlueprintLastResult", "最近结果：" + host.LastResultText, 15, UiComponents.SubTextColor);
		}
	}
}
