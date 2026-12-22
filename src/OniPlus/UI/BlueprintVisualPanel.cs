using System;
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
	/// Blueprint detail "top illustration" area: guide photos (mode A) or a generated
	/// colored schematic (mode B), with mode switching, gallery navigation, zoom and pin.
	/// </summary>
	internal sealed class BlueprintVisualPanel
	{
		private static readonly BlueprintSchematicCategory[] LegendOrder =
		{
			BlueprintSchematicCategory.Insulation, BlueprintSchematicCategory.Tile, BlueprintSchematicCategory.Permeable,
			BlueprintSchematicCategory.Core, BlueprintSchematicCategory.Door, BlueprintSchematicCategory.Liquid,
			BlueprintSchematicCategory.Gas, BlueprintSchematicCategory.Power, BlueprintSchematicCategory.Automation,
			BlueprintSchematicCategory.Other
		};

		private readonly OniPlusMainScreen host;
		private readonly ContentPack pack;
		private readonly BlueprintState state;
		private readonly BlueprintGuideResult guide;
		private readonly BlueprintLayoutData layoutData;
		private readonly Texture2D schematicTexture;

		internal BlueprintVisualPanel(OniPlusMainScreen host, ContentPack pack, BlueprintState state, BlueprintGuideResult guide,
			BlueprintLayoutData layoutData, Texture2D schematicTexture)
		{
			this.host = host;
			this.pack = pack;
			this.state = state;
			this.guide = guide ?? new BlueprintGuideResult();
			this.layoutData = layoutData;
			this.schematicTexture = schematicTexture;
		}

		internal void Build(RectTransform right)
		{
			bool hasGuide = guide.HasGuideImages;
			bool explicitSchematic = string.Equals(state.VisualMode, "schematic", StringComparison.Ordinal);
			bool showGuide = hasGuide && !explicitSchematic;
			if (state.GuideImageIndex < 0 || state.GuideImageIndex >= guide.Images.Count)
				state.GuideImageIndex = 0;
			if (state.VisualZoomIndex < 0 || state.VisualZoomIndex >= UiComponents.ImageZoomLevels.Length)
				state.VisualZoomIndex = UiComponents.DefaultImageZoomIndex;

			RectTransform panel = UiComponents.CreateRect(right, "BlueprintVisualPanel");
			UiComponents.Layout(panel.gameObject, flexibleWidth: 1f, flexibleHeight: 0f);
			UiComponents.AddVertical(panel.gameObject, new RectOffset(), 4f, UiComponents.AlignUpperCenter, true, false, true, true);

			BuildModeBar(panel, hasGuide, showGuide);
			BuildGalleryBar(panel, showGuide, hasGuide);
			BuildVisualBox(panel, showGuide, hasGuide);
			BuildLegend(panel, showGuide, hasGuide);
		}

		private void BuildModeBar(Transform panel, bool hasGuide, bool showGuide)
		{
			RectTransform row = UiComponents.CreateRect(panel, "VisualModeBar");
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			Button guideButton = UiComponents.CreateButton(row, "VisualModeGuide", "[攻略图示]", hasGuide ? "显示关联攻略文章中的实景图示" : "暂未匹配到带图攻略，可切换回结构简图",
				() => host.SetBlueprintVisualMode("guide"), false, false, TextAlignmentOptions.Midline, 14, 6f);
			UiComponents.Layout(guideButton.gameObject, minWidth: 86f, preferredWidth: 92f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			guideButton.interactable = hasGuide;
			if (showGuide)
				UiComponents.SetButtonGold(guideButton);

			Button schematicButton = UiComponents.CreateButton(row, "VisualModeSchematic", "[结构简图]", "显示由 .blueprint 解析生成的彩色像素结构简图",
				() => host.SetBlueprintVisualMode("schematic"), false, false, TextAlignmentOptions.Midline, 14, 6f);
			UiComponents.Layout(schematicButton.gameObject, minWidth: 86f, preferredWidth: 92f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			if (!showGuide)
				UiComponents.SetButtonGold(schematicButton);

			string info = showGuide && guide.BestMatch != null
				? "攻略来源：" + guide.BestMatch.Article.Title
				: "本机 .blueprint 结构解析";
			TextMeshProUGUI infoLabel = UiComponents.CreateLabel(row, "VisualInfoLabel", info, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15, UiComponents.SubTextColor);
			UiComponents.Layout(infoLabel.gameObject, minWidth: 80f, flexibleWidth: 1f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			Button pinButton = UiComponents.CreateButton(row, "VisualPinButton", "📌 钉在屏幕上", "将当前攻略图示以独立纹理副本钉在游戏画面上方", PinCurrentImage,
				false, false, TextAlignmentOptions.Midline, 14, 6f);
			UiComponents.Layout(pinButton.gameObject, minWidth: 110f, preferredWidth: 124f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			pinButton.interactable = showGuide && guide.Images.Count > 0;
			if (pinButton.interactable)
				UiComponents.SetButtonGold(pinButton);
			infoLabel.rectTransform.SetSiblingIndex(0);
		}

		private void BuildGalleryBar(Transform panel, bool showGuide, bool hasGuide)
		{
			RectTransform row = UiComponents.CreateRect(panel, "VisualGalleryBar");
			UiComponents.Layout(row.gameObject, flexibleWidth: 1f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			UiComponents.AddHorizontal(row.gameObject, new RectOffset(), 6f, UiComponents.AlignMiddleLeft, false, false, true, true);

			Button prev = UiComponents.CreateButton(row, "VisualPrev", "[上一张]", "上一张攻略图示", () => host.ShiftGuideImage(-1, guide.Images.Count), false, false, TextAlignmentOptions.Midline, 14, 6f);
			UiComponents.Layout(prev.gameObject, minWidth: 70f, preferredWidth: 78f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			prev.interactable = showGuide && guide.Images.Count > 1;

			string counterText = showGuide && guide.Images.Count > 0
				? (state.GuideImageIndex + 1) + " / " + guide.Images.Count
				: (hasGuide ? "攻略图示未选中" : "未匹配到攻略图");
			TextMeshProUGUI counter = UiComponents.CreateText(row, "VisualCounter", counterText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 15);
			UiComponents.Layout(counter.gameObject, minWidth: 84f, preferredWidth: 110f, flexibleWidth: 1f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);

			Button next = UiComponents.CreateButton(row, "VisualNext", "[下一张]", "下一张攻略图示", () => host.ShiftGuideImage(1, guide.Images.Count), false, false, TextAlignmentOptions.Midline, 14, 6f);
			UiComponents.Layout(next.gameObject, minWidth: 70f, preferredWidth: 78f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			next.interactable = showGuide && guide.Images.Count > 1;

			Button zoomOut = UiComponents.CreateButton(row, "VisualZoomOut", "[- 缩小]", "缩小图示", () => host.ZoomBlueprintVisual(-1), false, false, TextAlignmentOptions.Midline, 14, 4f);
			UiComponents.Layout(zoomOut.gameObject, minWidth: 58f, preferredWidth: 66f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			TextMeshProUGUI zoomLabel = UiComponents.CreateText(row, "VisualZoomLabel", UiComponents.ImageZoomPercentText(state.VisualZoomIndex), PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 15);
			UiComponents.Layout(zoomLabel.gameObject, minWidth: 48f, preferredWidth: 54f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
			Button zoomIn = UiComponents.CreateButton(row, "VisualZoomIn", "[+ 放大]", "放大图示", () => host.ZoomBlueprintVisual(1), false, false, TextAlignmentOptions.Midline, 14, 4f);
			UiComponents.Layout(zoomIn.gameObject, minWidth: 58f, preferredWidth: 66f, flexibleWidth: 0f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
		}

		private void BuildVisualBox(Transform panel, bool showGuide, bool hasGuide)
		{
			float zoom = UiComponents.ImageZoomFactor(state.VisualZoomIndex);
			float boxHeight = Mathf.Clamp(180f * zoom, 120f, 260f);
			RectTransform box = UiComponents.CreateRect(panel, "VisualBox");
			UiComponents.Layout(box.gameObject, flexibleWidth: 1f, minHeight: boxHeight, preferredHeight: boxHeight, flexibleHeight: 0f);
			Image background = box.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.BoxBorder;
			background.type = Image.Type.Sliced;
			background.color = new Color(0.03f, 0.05f, 0.07f, 0.88f);
			background.raycastTarget = false;

			if (showGuide && guide.Images.Count > 0)
			{
				GuideImageRef imageRef = guide.Images[Mathf.Clamp(state.GuideImageIndex, 0, guide.Images.Count - 1)];
				string title = imageRef.Article != null ? imageRef.Article.Title : "攻略图示";
				string alt = imageRef.Image != null && !string.IsNullOrEmpty(imageRef.Image.Alt) ? imageRef.Image.Alt : title;
				UiComponents.AddTooltip(box.gameObject, title + " · " + alt);
				if (pack != null && imageRef.Image != null)
				{
					Texture2D texture = ImageCache.Get(pack, imageRef.Image.Asset, out ImageLoadStatus status, out string message);
					if (texture != null && status == ImageLoadStatus.Ok)
					{
						float maxW = Mathf.Min(host.AvailablePreviewWidth, 560f * zoom);
						UiComponents.FitPreview(texture, maxW, Mathf.Max(60f, boxHeight - 8f), out float width, out float height);
						AddCenteredRawImage(box, texture, width, height);
						return;
					}
					AddPlaceholder(box, "[攻略图片无法显示] " + message);
				}
				else
				{
					AddPlaceholder(box, "攻略图片不可用。");
				}
				return;
			}

			if (schematicTexture != null)
			{
				UiComponents.FitPreview(schematicTexture, host.AvailablePreviewWidth, Mathf.Max(60f, boxHeight - 6f), out float width, out float height);
				AddCenteredRawImage(box, schematicTexture, width, height);
				return;
			}
			string error = layoutData != null && !string.IsNullOrEmpty(layoutData.Error) ? layoutData.Error : "暂无可显示的结构简图。";
			if (!hasGuide)
				error = "暂未匹配到带图攻略，且 " + error;
			AddPlaceholder(box, error);
		}

		private static void AddCenteredRawImage(Transform box, Texture2D texture, float width, float height)
		{
			RectTransform rawRect = UiComponents.CreateRect(box, "VisualRawImage");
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

		private static void AddPlaceholder(Transform box, string text)
		{
			TextMeshProUGUI placeholder = UiComponents.CreateWrappedLabel(box, "VisualPlaceholder", text, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Center, 15, UiComponents.SubTextColor);
			UiComponents.Stretch(placeholder.rectTransform, 12f, 10f, 12f, 10f);
		}

		private void BuildLegend(Transform panel, bool showGuide, bool hasGuide)
		{
			RectTransform legend = UiComponents.CreateRect(panel, "VisualLegend");
			UiComponents.Layout(legend.gameObject, flexibleWidth: 1f, minHeight: 24f, preferredHeight: 24f, flexibleHeight: 0f);
			string plain;
			if (showGuide && guide.Images.Count > 0)
			{
				GuideArticleMatch match = guide.BestMatch;
				plain = "关联攻略：" + (match != null && match.Article != null ? match.Article.Title : "攻略图示") + " · 共 " + guide.Images.Count + " 张实景图";
				TextMeshProUGUI label = UiComponents.CreateLabel(legend, "VisualLegendText", plain, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15, UiComponents.SubTextColor);
				UiComponents.Stretch(label.rectTransform, 2f, 1f, 2f, 1f);
				UiComponents.AddTooltip(legend.gameObject, plain);
				return;
			}
			if (layoutData == null || !layoutData.Valid)
			{
				plain = "结构简图不可用：" + (layoutData != null ? layoutData.Error : "本机未找到 .blueprint 文件");
				TextMeshProUGUI label = UiComponents.CreateLabel(legend, "VisualLegendText", plain, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15, UiComponents.SubTextColor);
				UiComponents.Stretch(label.rectTransform, 2f, 1f, 2f, 1f);
				return;
			}
			var rich = new StringBuilder();
			var plainBuilder = new StringBuilder("图例：");
			foreach (BlueprintSchematicCategory category in LegendOrder)
			{
				if (!layoutData.CategoriesPresent.Contains(category))
					continue;
				string name = BlueprintSchematicRenderer.CategoryName(category);
				if (rich.Length > 0)
					rich.Append("  ");
				rich.Append("<color=#").Append(BlueprintSchematicRenderer.CategoryHex(category)).Append(">■</color> ").Append(name);
				if (plainBuilder.Length > 3)
					plainBuilder.Append(" · ");
				plainBuilder.Append(name);
			}
			string legendText = rich.Length > 0 ? rich.ToString() : "结构简图";
			TextMeshProUGUI legendLabel = UiComponents.CreateText(legend, "VisualLegendText", legendText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, false, TextOverflowModes.Ellipsis, 15, UiComponents.SubTextColor);
			legendLabel.richText = true;
			UiComponents.Stretch(legendLabel.rectTransform, 2f, 1f, 2f, 1f);
			UiComponents.AddTooltip(legend.gameObject, plainBuilder.ToString());
		}

		private void PinCurrentImage()
		{
			try
			{
				if (pack == null || guide.Images.Count == 0)
					return;
				GuideImageRef imageRef = guide.Images[Mathf.Clamp(state.GuideImageIndex, 0, guide.Images.Count - 1)];
				string title = imageRef.Article != null ? imageRef.Article.Title + " · 攻略图示" : "攻略图示";
				OniPlusPinnedImageOverlay.Pin(pack, imageRef.Image.Asset, title);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 钉图攻略图示失败: " + ex.Message);
			}
		}
	}
}
