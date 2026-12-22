using System;
using System.Collections.Generic;
using System.Reflection;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniPlus.UI
{
	/// <summary>
	/// Explicit UGUI layout and widget factory. All containers and scroll views are built
	/// with standard RectTransform + LayoutGroup + LayoutElement + ContentSizeFitter +
	/// RectMask2D components instead of PLib's implicit BoxLayoutGroup sizing.
	/// </summary>
	internal static class UiComponents
	{
		internal const int LeftColumnMinWidth = 320;
		internal const int LeftColumnPreferredWidth = 340;
		internal const int RightColumnMinWidth = 520;
		internal const int PageSize = 20;
		internal const int BodyChunkChars = 1500;
		internal const float HeaderHeight = 46f;
		internal const float ToolbarHeight = 40f;
		internal const float BodyMinHeight = 460f;
		internal const float FooterHeight = 28f;
		internal const int DefaultImageZoomIndex = 2;
		internal const float MinImageZoom = 0.6f;
		internal const float MaxImageZoom = 4f;
		internal static readonly float[] ImageZoomLevels = { 0.6f, 0.8f, 1f, 1.25f, 1.5f, 2f, 2.5f, 3f, 3.5f, 4f };
		internal const int AlignUpperLeft = 0;
		internal const int AlignUpperCenter = 1;
		internal const int AlignMiddleLeft = 3;
		internal const int AlignMiddleCenter = 4;
		internal const int AlignMiddleRight = 5;

		internal static readonly Color WindowBackColor = new Color(0.08f, 0.10f, 0.14f, 0.96f);
		internal static readonly Color ScrollBackColor = new Color(0.04f, 0.05f, 0.07f, 0.55f);
		internal static readonly Color SubTextColor = new Color(0.72f, 0.84f, 0.90f, 1f);
		internal static readonly Color ButtonTextColor = Color.white;

		private static int cachedUiLayer = -2;
		private static MethodInfo forceUpdateCanvasesMethod;
		private static bool forceUpdateResolved;

		internal static int GetUiLayer()
		{
			if (cachedUiLayer == -2)
			{
				try
				{
					cachedUiLayer = LayerMask.NameToLayer("UI");
				}
				catch
				{
					cachedUiLayer = -1;
				}
			}
			return cachedUiLayer;
		}

		internal static float ImageZoomFactor(int index)
		{
			return ImageZoomLevels[Mathf.Clamp(index, 0, ImageZoomLevels.Length - 1)];
		}

		internal static string ImageZoomPercentText(int index)
		{
			return Mathf.RoundToInt(ImageZoomFactor(index) * 100f) + "%";
		}

		internal static int ImageZoomIndexForFactor(float factor)
		{
			float target = Mathf.Clamp(factor, MinImageZoom, MaxImageZoom);
			int bestIndex = DefaultImageZoomIndex;
			float bestDelta = float.MaxValue;
			for (int i = 0; i < ImageZoomLevels.Length; i++)
			{
				float delta = Mathf.Abs(ImageZoomLevels[i] - target);
				if (delta < bestDelta)
				{
					bestDelta = delta;
					bestIndex = i;
				}
			}
			return bestIndex;
		}

		internal static RectTransform CreateRect(Transform parent, string name)
		{
			var go = new GameObject(name, typeof(RectTransform));
			int layer = GetUiLayer();
			if (layer >= 0)
				go.layer = layer;
			if (parent != null)
				go.transform.SetParent(parent, false);
			RectTransform rt = go.GetComponent<RectTransform>();
			rt.localScale = Vector3.one;
			return rt;
		}

		internal static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
		{
			if (rt == null)
				return;
			rt.anchorMin = Vector2.zero;
			rt.anchorMax = Vector2.one;
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.offsetMin = new Vector2(left, bottom);
			rt.offsetMax = new Vector2(-right, -top);
		}

		internal static VerticalLayoutGroup AddVertical(GameObject go, RectOffset padding, float spacing, int alignment = AlignUpperCenter,
			bool childForceExpandWidth = true, bool childForceExpandHeight = false, bool childControlWidth = true, bool childControlHeight = true)
		{
			VerticalLayoutGroup group = go.AddComponent<VerticalLayoutGroup>();
			group.padding = padding ?? new RectOffset();
			group.spacing = spacing;
			SetChildAlignment(group, alignment);
			group.childControlWidth = childControlWidth;
			group.childControlHeight = childControlHeight;
			group.childForceExpandWidth = childForceExpandWidth;
			group.childForceExpandHeight = childForceExpandHeight;
			return group;
		}

		internal static HorizontalLayoutGroup AddHorizontal(GameObject go, RectOffset padding, float spacing, int alignment = AlignMiddleLeft,
			bool childForceExpandWidth = false, bool childForceExpandHeight = false, bool childControlWidth = true, bool childControlHeight = true)
		{
			HorizontalLayoutGroup group = go.AddComponent<HorizontalLayoutGroup>();
			group.padding = padding ?? new RectOffset();
			group.spacing = spacing;
			SetChildAlignment(group, alignment);
			group.childControlWidth = childControlWidth;
			group.childControlHeight = childControlHeight;
			group.childForceExpandWidth = childForceExpandWidth;
			group.childForceExpandHeight = childForceExpandHeight;
			return group;
		}

		private static void SetChildAlignment(LayoutGroup group, int alignment)
		{
			if (group == null || alignment < 0)
				return;
			try
			{
				PropertyInfo property = typeof(LayoutGroup).GetProperty("childAlignment", BindingFlags.Instance | BindingFlags.Public);
				if (property != null && property.PropertyType.IsEnum)
					property.SetValue(group, Enum.ToObject(property.PropertyType, alignment), null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 设置 LayoutGroup.childAlignment 失败: " + ex.Message);
			}
		}

		internal static LayoutElement Layout(GameObject go, float minWidth = -1f, float preferredWidth = -1f, float flexibleWidth = -1f,
			float minHeight = -1f, float preferredHeight = -1f, float flexibleHeight = -1f)
		{
			if (go == null)
				return null;
			LayoutElement element = go.GetComponent<LayoutElement>();
			if (element == null)
				element = go.AddComponent<LayoutElement>();
			if (minWidth >= 0f) element.minWidth = minWidth;
			if (preferredWidth >= 0f) element.preferredWidth = preferredWidth;
			if (flexibleWidth >= 0f) element.flexibleWidth = flexibleWidth;
			if (minHeight >= 0f) element.minHeight = minHeight;
			if (preferredHeight >= 0f) element.preferredHeight = preferredHeight;
			if (flexibleHeight >= 0f) element.flexibleHeight = flexibleHeight;
			return element;
		}

		internal static TextMeshProUGUI CreateText(Transform parent, string name, string text, TextStyleSetting style, TextAlignmentOptions alignment,
			bool wrap, TextOverflowModes overflow, int fontSizeOverride = -1, Color? colorOverride = null)
		{
			RectTransform rect = CreateRect(parent, name);
			TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
			TextStyleSetting actualStyle = style ?? PUITuning.Fonts.TextLightStyle;
			if (actualStyle != null)
			{
				label.font = actualStyle.sdfFont;
				label.fontSize = fontSizeOverride > 0 ? fontSizeOverride : actualStyle.fontSize;
				label.color = colorOverride ?? actualStyle.textColor;
				label.fontStyle = actualStyle.style;
			}
			else if (fontSizeOverride > 0)
			{
				label.fontSize = fontSizeOverride;
			}
			label.text = text ?? string.Empty;
			label.alignment = alignment;
#pragma warning disable 0618
			label.enableWordWrapping = wrap;
#pragma warning restore 0618
			label.overflowMode = overflow;
			label.raycastTarget = false;
			label.richText = false;
			label.margin = Vector4.zero;
			return label;
		}

		internal static TextMeshProUGUI CreateLabel(Transform parent, string name, string text, TextStyleSetting style, TextAlignmentOptions alignment,
			int fontSizeOverride = -1, Color? colorOverride = null)
		{
			return CreateText(parent, name, text, style, alignment, false, TextOverflowModes.Ellipsis, fontSizeOverride, colorOverride);
		}

		internal static TextMeshProUGUI CreateWrappedLabel(Transform parent, string name, string text, TextStyleSetting style, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft,
			int fontSizeOverride = -1, Color? colorOverride = null)
		{
			return CreateText(parent, name, text, style, alignment, true, TextOverflowModes.Overflow, fontSizeOverride, colorOverride);
		}

		internal static TextMeshProUGUI AddParagraphBlock(Transform content, string name, string text, int fontSizeOverride = -1, Color? colorOverride = null, int maxChars = BodyChunkChars)
		{
			TextMeshProUGUI block = CreateWrappedLabel(content, name, text, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.TopLeft, fontSizeOverride, colorOverride);
			Layout(block.gameObject, flexibleWidth: 1f, flexibleHeight: 0f);
			return block;
		}

		internal static void AddParagraphBlocks(Transform content, string name, string text, int fontSizeOverride = -1, Color? colorOverride = null, int maxChars = BodyChunkChars)
		{
			foreach (string chunk in UiText.SplitParagraphChunks(text, maxChars))
				AddParagraphBlock(content, name, chunk, fontSizeOverride, colorOverride, maxChars);
		}

		internal static RectTransform AddSectionBar(Transform parent, string name, string text, float height = 28f)
		{
			RectTransform rect = CreateRect(parent, name);
			Image background = rect.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.BoxBorder;
			background.type = Image.Type.Sliced;
			background.color = PUITuning.Colors.ButtonBlueStyle.inactiveColor;
			background.raycastTarget = false;
			Layout(rect.gameObject, flexibleWidth: 1f, minHeight: height, preferredHeight: height, flexibleHeight: 0f);
			TextMeshProUGUI label = CreateLabel(rect, "Label", text, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, 15);
			Stretch(label.rectTransform, 10f, 2f, 10f, 2f);
			return rect;
		}

		internal static RectTransform CreateBadge(Transform parent, string name, string text, bool ok)
		{
			RectTransform rect = CreateRect(parent, name);
			Image background = rect.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.ButtonBorder;
			background.type = Image.Type.Sliced;
			ColorStyleSetting palette = ok ? PUITuning.Colors.ButtonBlueStyle : PUITuning.Colors.ButtonPinkStyle;
			background.color = palette.inactiveColor;
			background.raycastTarget = false;
			TextMeshProUGUI label = CreateText(rect, "Label", text, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 15);
			Stretch(label.rectTransform, 10f, 2f, 10f, 2f);
			return rect;
		}

		internal static Button CreateButton(Transform parent, string name, string label, string tooltip, System.Action onClick, bool pink = false, bool highlighted = false,
			TextAlignmentOptions alignment = TextAlignmentOptions.Midline, int fontSize = -1, float horizontalPadding = 8f)
		{
			RectTransform rect = CreateRect(parent, name);
			Image background = rect.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.ButtonBorder;
			background.type = Image.Type.Sliced;
			background.raycastTarget = true;
			Button button = rect.gameObject.AddComponent<Button>();
			button.targetGraphic = background;
			button.transition = Selectable.Transition.ColorTint;
			ColorStyleSetting palette = pink ? PUITuning.Colors.ButtonPinkStyle : PUITuning.Colors.ButtonBlueStyle;
			Color normal = highlighted ? palette.activeColor : palette.inactiveColor;
			ColorBlock colors = button.colors;
			colors.normalColor = normal;
			colors.highlightedColor = palette.hoverColor;
			colors.pressedColor = palette.activeColor;
			colors.selectedColor = normal;
			colors.disabledColor = palette.disabledColor;
			colors.colorMultiplier = 1f;
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			background.color = normal;
			if (onClick != null)
			{
				button.onClick.AddListener(() =>
				{
					try
					{
						onClick();
					}
					catch (Exception ex)
					{
						Debug.LogError("[OniPlus] 按钮回调异常（" + name + "）: " + ex);
					}
				});
			}
			TextMeshProUGUI text = CreateText(rect, "Label", label, PUITuning.Fonts.TextLightStyle, alignment, false, TextOverflowModes.Ellipsis, fontSize, ButtonTextColor);
			Stretch(text.rectTransform, horizontalPadding, 2f, horizontalPadding, 2f);
			if (!string.IsNullOrEmpty(tooltip))
				AddTooltip(rect.gameObject, tooltip);
			return button;
		}

		internal static void SetButtonGold(Button button)
		{
			if (button == null)
				return;
			Color normal = new Color(0.82f, 0.61f, 0.20f, 1f);
			Color hover = new Color(0.96f, 0.74f, 0.28f, 1f);
			Color pressed = new Color(0.70f, 0.50f, 0.14f, 1f);
			ColorBlock colors = button.colors;
			colors.normalColor = normal;
			colors.highlightedColor = hover;
			colors.pressedColor = pressed;
			colors.selectedColor = normal;
			button.colors = colors;
			Image image = button.GetComponent<Image>();
			if (image != null)
				image.color = normal;
		}

		internal static void AddTooltip(GameObject go, string tooltip)
		{
			if (go == null || string.IsNullOrEmpty(tooltip))
				return;
			try
			{
				ToolTip tip = go.AddOrGet<ToolTip>();
				tip.toolTipPosition = ToolTip.TooltipPosition.TopCenter;
				tip.tooltipPivot = new Vector2(0.5f, 0f);
				tip.tooltipPositionOffset = new Vector2(0f, 20f);
				tip.parentPositionAnchor = new Vector2(0.5f, 0.5f);
				tip.SetSimpleTooltip(tooltip);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 添加 ToolTip 失败: " + ex.Message);
			}
		}

		internal static GameObject CreateSearchField(Transform parent, string name, string initialText, string placeholder, string tooltip,
			System.Action<GameObject> onRealize, System.Action<string> onValueChanged, System.Action<string> onSubmit, System.Action onFocus, System.Action onDeselect)
		{
			PTextField field = new PTextField(name)
			{
				Text = initialText ?? string.Empty,
				PlaceholderText = placeholder ?? string.Empty,
				ToolTip = tooltip ?? string.Empty,
				FlexSize = Vector2.zero
			};
			field.AddOnRealize(realized =>
			{
				Layout(realized, minWidth: 240f, preferredWidth: 320f, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
				TMP_InputField input = realized.GetComponent<TMP_InputField>();
				if (input != null)
				{
					if (onValueChanged != null)
						input.onValueChanged.AddListener(text => onValueChanged(text ?? string.Empty));
					if (onSubmit != null)
						input.onSubmit.AddListener(text => onSubmit(text ?? string.Empty));
					if (onFocus != null)
						input.onSelect.AddListener(text => onFocus());
					if (onDeselect != null)
						input.onDeselect.AddListener(text => onDeselect());
				}
				onRealize?.Invoke(realized);
			});
			GameObject root = field.Build();
			if (parent != null)
				root.transform.SetParent(parent, false);
			Layout(root, minWidth: 240f, preferredWidth: 320f, flexibleWidth: 1f, minHeight: 34f, preferredHeight: 34f, flexibleHeight: 0f);
			try
			{
				foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
				{
					if (text != null)
						text.fontSize = 15;
				}
			}
			catch
			{
				// Font sizing is best-effort; keep default TMP sizing on failure.
			}
			return root;
		}

		internal static RectTransform CreateBodyColumns(Transform bodyRoot, string name, float spacing = 12f)
		{
			RectTransform columns = CreateRect(bodyRoot, name);
			Layout(columns.gameObject, minWidth: 0f, flexibleWidth: 1f, minHeight: 200f, flexibleHeight: 1f);
			AddHorizontal(columns.gameObject, new RectOffset(), spacing, AlignUpperLeft, false, true, true, true);
			return columns;
		}

		internal static RectTransform CreateFilterBar(Transform bodyRoot, string name, string allLabel,
			List<KeyValuePair<string, string>> options, string selected, System.Action<string> onSelect, float availableWidth)
		{
			RectTransform bar = CreateRect(bodyRoot, name);
			Layout(bar.gameObject, flexibleWidth: 1f, flexibleHeight: 0f);
			AddVertical(bar.gameObject, new RectOffset(), 4f, AlignUpperCenter, true, false, true, true);
			var items = new List<KeyValuePair<string, string>>();
			items.Add(new KeyValuePair<string, string>(string.Empty, allLabel ?? "全部"));
			if (options != null)
			{
				foreach (KeyValuePair<string, string> option in options)
				{
					if (!string.IsNullOrEmpty(option.Value))
						items.Add(option);
				}
			}
			float maxWidth = Mathf.Max(220f, availableWidth);
			int index = 0;
			while (index < items.Count)
			{
				RectTransform row = CreateRect(bar, name + "Row" + index);
				Layout(row.gameObject, flexibleWidth: 1f, minHeight: 30f, preferredHeight: 30f, flexibleHeight: 0f);
				AddHorizontal(row.gameObject, new RectOffset(), 4f, AlignMiddleLeft, false, false, true, true);
				float rowWidth = 0f;
				int added = 0;
				while (index < items.Count)
				{
					KeyValuePair<string, string> item = items[index];
					float width = Mathf.Min(maxWidth, Mathf.Max(44f, Mathf.Ceil(EstimateTextWidth(item.Value, 14f) + 18f)));
					if (added > 0 && rowWidth + 4f + width > maxWidth)
						break;
					string value = item.Key;
					bool isSelected = string.Equals(selected ?? string.Empty, value, StringComparison.Ordinal);
					Button button = CreateButton(row, name + "Button" + index, item.Value, item.Value.Length == 0 ? allLabel : item.Value,
						() => onSelect(value), isSelected, isSelected, TextAlignmentOptions.Midline, 14, 6f);
					Layout(button.gameObject, minWidth: width, preferredWidth: width, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
					if (isSelected)
						SetButtonGold(button);
					rowWidth += (added > 0 ? 4f : 0f) + width;
					added++;
					index++;
				}
			}
			return bar;
		}

		private static float EstimateTextWidth(string text, float fontSize)
		{
			float width = 0f;
			if (string.IsNullOrEmpty(text))
				return width;
			foreach (char c in text)
				width += c > 0x2E7F ? fontSize : fontSize * 0.58f;
			return width;
		}

		internal static RectTransform CreateScrollView(Transform parent, string name, RectOffset padding, float spacing, out RectTransform content)
		{
			RectTransform root = CreateRect(parent, name);
			Image background = root.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.BoxBorder;
			background.type = Image.Type.Sliced;
			background.color = ScrollBackColor;
			background.raycastTarget = true;
			ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.inertia = true;
			scroll.decelerationRate = 0.1f;
			scroll.scrollSensitivity = 24f;

			RectTransform viewport = CreateRect(root, "Viewport");
			Stretch(viewport);
			viewport.pivot = new Vector2(0.5f, 0.5f);
			viewport.anchoredPosition = Vector2.zero;
			viewport.gameObject.AddComponent<RectMask2D>();

			content = CreateRect(viewport, "Content");
			content.anchorMin = new Vector2(0f, 1f);
			content.anchorMax = new Vector2(1f, 1f);
			content.pivot = new Vector2(0.5f, 1f);
			content.anchoredPosition = Vector2.zero;
			content.sizeDelta = new Vector2(0f, 0f);
			VerticalLayoutGroup layout = AddVertical(content.gameObject, padding ?? new RectOffset(6, 6, 6, 6), spacing, AlignUpperCenter, true, false, true, true);
			layout.childForceExpandWidth = true;
			ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
			fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
			fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			scroll.viewport = viewport;
			scroll.content = content;
			return root;
		}

		internal static RectTransform CreateLeftColumn(Transform body, string name)
		{
			RectTransform left = CreateRect(body, name);
			Layout(left.gameObject, minWidth: LeftColumnMinWidth, preferredWidth: LeftColumnPreferredWidth, flexibleWidth: 0f, minHeight: 200f, flexibleHeight: 1f);
			AddVertical(left.gameObject, new RectOffset(), 8f, AlignUpperCenter, true, false, true, true);
			return left;
		}

		internal static RectTransform CreateRightColumn(Transform body, string name)
		{
			RectTransform right = CreateRect(body, name);
			Layout(right.gameObject, minWidth: RightColumnMinWidth, preferredWidth: RightColumnMinWidth, flexibleWidth: 1f, minHeight: 200f, flexibleHeight: 1f);
			AddVertical(right.gameObject, new RectOffset(), 8f, AlignUpperCenter, true, false, true, true);
			return right;
		}

		internal static RectTransform CreatePaginationBar(Transform parent, string name, string pageText, System.Action onPrev, System.Action onNext, bool canPrev, bool canNext)
		{
			RectTransform pagination = CreateRect(parent, name);
			Layout(pagination.gameObject, flexibleWidth: 1f, minHeight: 36f, preferredHeight: 36f, flexibleHeight: 0f);
			AddHorizontal(pagination.gameObject, new RectOffset(), 8f, AlignMiddleCenter, false, false, true, true);
			Button prev = CreateButton(pagination, name + "Prev", "上一页", "上一页", onPrev, false, false, TextAlignmentOptions.Midline, 14);
			Layout(prev.gameObject, minWidth: 72f, preferredWidth: 78f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			prev.interactable = canPrev;
			TextMeshProUGUI label = CreateText(pagination, name + "Label", pageText, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.Midline, false, TextOverflowModes.Ellipsis, 14);
			Layout(label.gameObject, minWidth: 80f, preferredWidth: 110f, flexibleWidth: 1f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			Button next = CreateButton(pagination, name + "Next", "下一页", "下一页", onNext, false, false, TextAlignmentOptions.Midline, 14);
			Layout(next.gameObject, minWidth: 72f, preferredWidth: 78f, flexibleWidth: 0f, minHeight: 32f, preferredHeight: 32f, flexibleHeight: 0f);
			next.interactable = canNext;
			return pagination;
		}

		internal static void FitPreview(Texture2D texture, float maxWidth, float maxHeight, out float width, out float height)
		{
			width = 0f;
			height = 0f;
			if (texture == null || texture.width <= 0 || texture.height <= 0)
				return;
			float aspect = (float)texture.width / texture.height;
			width = maxWidth;
			height = maxWidth / aspect;
			if (height > maxHeight)
			{
				height = maxHeight;
				width = maxHeight * aspect;
			}
			width = Mathf.Max(1f, width);
			height = Mathf.Max(1f, height);
		}

		/// <summary>
		/// Fixed-size clipped viewport with a dual-axis ScrollRect. The image is scaled from
		/// its 100% fitted size by zoom and centered in a content rect sized to at least the
		/// viewport; zoomed-out images stay centered, zoomed-in images can pan both axes.
		/// </summary>
		internal static ScrollRect CreateZoomableImageView(Transform parent, string name, Texture2D texture, float viewportWidth,
			float viewportHeight, float zoom, float baseMaxWidth, float baseMaxHeight, string tooltip)
		{
			float viewW = Mathf.Max(80f, viewportWidth);
			float viewH = Mathf.Max(80f, viewportHeight);
			RectTransform root = CreateRect(parent, name);
			Layout(root.gameObject, minWidth: 0f, flexibleWidth: 1f, minHeight: viewH, preferredHeight: viewH, flexibleHeight: 0f);
			Image background = root.gameObject.AddComponent<Image>();
			background.sprite = PUITuning.Images.BoxBorder;
			background.type = Image.Type.Sliced;
			background.color = new Color(0.03f, 0.05f, 0.07f, 0.88f);
			background.raycastTarget = true;

			RectTransform viewport = CreateRect(root, "Viewport");
			Stretch(viewport);
			viewport.pivot = new Vector2(0.5f, 0.5f);
			viewport.anchoredPosition = Vector2.zero;
			viewport.gameObject.AddComponent<RectMask2D>();

			FitPreview(texture, baseMaxWidth, baseMaxHeight, out float baseW, out float baseH);
			float displayW = Mathf.Max(1f, baseW * zoom);
			float displayH = Mathf.Max(1f, baseH * zoom);
			float contentW = Mathf.Max(displayW, viewW);
			float contentH = Mathf.Max(displayH, viewH);
			RectTransform content = CreateRect(viewport, "Content");
			content.anchorMin = new Vector2(0f, 1f);
			content.anchorMax = new Vector2(0f, 1f);
			content.pivot = new Vector2(0f, 1f);
			content.sizeDelta = new Vector2(contentW, contentH);
			content.anchoredPosition = new Vector2((viewW - contentW) * 0.5f, (contentH - viewH) * 0.5f);

			RectTransform rawRect = CreateRect(content, "RawImage");
			rawRect.anchorMin = rawRect.anchorMax = rawRect.pivot = new Vector2(0.5f, 0.5f);
			rawRect.anchoredPosition = Vector2.zero;
			rawRect.sizeDelta = new Vector2(displayW, displayH);
			RawImage raw = rawRect.gameObject.AddComponent<RawImage>();
			raw.texture = texture;
			raw.color = Color.white;
			raw.raycastTarget = true;

			bool overflow = displayW > viewW + 0.5f || displayH > viewH + 0.5f;
			ScrollRect scroll = null;
			if (overflow)
			{
				scroll = root.gameObject.AddComponent<ScrollRect>();
				scroll.horizontal = true;
				scroll.vertical = true;
				scroll.movementType = ScrollRect.MovementType.Clamped;
				scroll.inertia = true;
				scroll.decelerationRate = 0.1f;
				scroll.scrollSensitivity = 28f;
				scroll.viewport = viewport;
				scroll.content = content;
			}
			if (!string.IsNullOrEmpty(tooltip))
				AddTooltip(root.gameObject, tooltip);
			return scroll;
		}

		internal static void ForceCanvasUpdate()
		{
			if (!forceUpdateResolved)
			{
				forceUpdateResolved = true;
				try
				{
					Type canvasType = Type.GetType("UnityEngine.Canvas, UnityEngine.UIModule");
					if (canvasType == null)
					{
						foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
						{
							try
							{
								Type candidate = assembly.GetType("UnityEngine.Canvas", false);
								if (candidate != null)
								{
									canvasType = candidate;
									break;
								}
							}
							catch
							{
								// Ignore dynamic assemblies.
							}
						}
					}
					if (canvasType != null)
					{
						forceUpdateCanvasesMethod = canvasType.GetMethod("ForceUpdateCanvases", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
					}
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[OniPlus] 解析 Canvas.ForceUpdateCanvases 失败: " + ex.Message);
				}
			}
			if (forceUpdateCanvasesMethod == null)
				return;
			try
			{
				forceUpdateCanvasesMethod.Invoke(null, null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] Canvas.ForceUpdateCanvases 调用失败: " + ex.Message);
			}
		}

		internal static void FinalizeLayout(RectTransform root, params RectTransform[] scrollContents)
		{
			ForceCanvasUpdate();
			if (root != null)
				LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			if (scrollContents != null)
			{
				for (int i = 0; i < scrollContents.Length; i++)
				{
					if (scrollContents[i] != null)
						LayoutRebuilder.ForceRebuildLayoutImmediate(scrollContents[i]);
				}
			}
			if (root != null)
				LayoutRebuilder.ForceRebuildLayoutImmediate(root);
			ForceCanvasUpdate();
		}
	}
}
