using System;
using OniPlus.Content;
using PeterHan.PLib.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OniPlus.UI
{
	internal sealed class OniPlusPinnedDragHandle : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
	{
		internal OniPlusPinnedImageOverlay Owner;

		public void OnPointerDown(PointerEventData eventData)
		{
			if (Owner != null)
				Owner.BeginDrag(eventData);
		}

		public void OnDrag(PointerEventData eventData)
		{
			if (Owner != null)
				Owner.Drag(eventData);
		}

		public void OnPointerUp(PointerEventData eventData)
		{
			if (Owner != null)
				Owner.EndDrag(eventData);
		}

		private void OnDisable()
		{
			if (Owner != null)
				Owner.CancelDrag();
		}
	}

	/// <summary>
	/// Floating pinned-image window over the colony HUD. It owns an independent decoded
	/// Texture2D copy, supports title/image dragging, zoom 260-960 px, opacity cycle and
	/// explicit destroy on close/replacement/Game.OnCleanUp. Never joins the input stack.
	/// </summary>
	internal sealed class OniPlusPinnedImageOverlay : MonoBehaviour
	{
		private const float MinWidth = 260f;
		private const float MaxWidth = 1500f;
		private const float DefaultWidth = 480f;
		private const float ScreenFillFactor = 0.85f;
		private const float TitleBarHeight = 34f;
		private const float EdgeMargin = 8f;
		private const float ZoomFactor = 1.2f;

		private static readonly float[] OpacitySteps = { 1f, 0.75f, 0.45f };
		private static OniPlusPinnedImageOverlay Instance;

		private RectTransform rootRect;
		private RectTransform parentRect;
		private RawImage image;
		private Image windowBackground;
		private Image titleBackground;
		private TextMeshProUGUI titleLabel;
		private TextMeshProUGUI opacityButtonLabel;
		private Texture2D ownedTexture;
		private UiLayoutStore layoutStore;
		private string displayTitle = string.Empty;
		private float aspect = 1.5f;
		private float windowWidth = DefaultWidth;
		private int opacityIndex;
		private bool dragging;
		private Vector2 dragStartPointer;
		private Vector2 dragStartAnchored;

		internal static void Pin(ContentPack pack, string relativeAsset, string title)
		{
			Texture2D texture = null;
			try
			{
				if (Game.Instance == null)
					return;
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return;
				RectTransform parent = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				if (parent == null)
					return;
				texture = ImageDecoder.TryDecode(pack, relativeAsset, out ImageLoadStatus status, out string message);
				if (texture == null)
				{
					Debug.LogWarning("[OniPlus] 钉图失败：" + message);
					return;
				}
				DestroyInstance();
				var root = new GameObject("OniPlusPinnedImageOverlay", typeof(RectTransform));
				int uiLayer = UiComponents.GetUiLayer();
				if (uiLayer >= 0)
					root.layer = uiLayer;
				root.transform.SetParent(manager.ssOverlayCanvas.transform, false);
				OniPlusPinnedImageOverlay overlay = root.AddComponent<OniPlusPinnedImageOverlay>();
				Instance = overlay;
				overlay.Initialize(parent, texture, title);
				texture = null;
				root.transform.SetAsLastSibling();
				Debug.Log("[OniPlus] 钉图窗口已打开（独立纹理副本，可拖动/缩放/切换透明度）。");
			}
			catch (Exception ex)
			{
				if (texture != null)
					UnityEngine.Object.Destroy(texture);
				Debug.LogError("[OniPlus] 打开钉图窗口异常: " + ex);
			}
		}

		internal static void BringToFront()
		{
			try
			{
				if (Instance != null && Instance.transform != null)
					Instance.transform.SetAsLastSibling();
			}
			catch
			{
				// Ignore sibling ordering failures during teardown.
			}
		}

		internal static void DestroyInstance()
		{
			try
			{
				OniPlusPinnedImageOverlay instance = Instance;
				Instance = null;
				if (instance != null)
				{
					instance.CleanupResources();
					if (instance.gameObject != null)
						UnityEngine.Object.Destroy(instance.gameObject);
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 清理钉图窗口异常: " + ex.Message);
			}
		}

		private void Initialize(RectTransform canvasRect, Texture2D texture, string title)
		{
			parentRect = canvasRect;
			rootRect = transform as RectTransform;
			ownedTexture = texture;
			displayTitle = string.IsNullOrEmpty(title) ? "钉图预览" : title;
			aspect = texture.width > 0 && texture.height > 0 ? (float)texture.width / texture.height : 1.5f;
			layoutStore = UiLayoutStore.Load();
			rootRect.anchorMin = new Vector2(0f, 0f);
			rootRect.anchorMax = new Vector2(0f, 0f);
			rootRect.pivot = new Vector2(0f, 0f);

			windowBackground = rootRect.gameObject.AddComponent<Image>();
			windowBackground.sprite = PUITuning.Images.BoxBorder;
			windowBackground.type = Image.Type.Sliced;
			windowBackground.raycastTarget = true;

			BuildTitleBar();
			BuildImageArea();
			BuildControlBar();
			ApplyOpacity();

			float maxWidth = MaximumWidthByScreen();
			windowWidth = Mathf.Clamp(DefaultWidth, Mathf.Min(MinWidth, maxWidth), maxWidth);
			ApplyWindowSize();
			ApplyInitialPosition();
		}

		private void BuildTitleBar()
		{
			RectTransform bar = UiComponents.CreateRect(transform, "TitleBar");
			bar.anchorMin = new Vector2(0f, 1f);
			bar.anchorMax = new Vector2(1f, 1f);
			bar.pivot = new Vector2(0.5f, 1f);
			bar.anchoredPosition = Vector2.zero;
			bar.sizeDelta = new Vector2(0f, TitleBarHeight);
			titleBackground = bar.gameObject.AddComponent<Image>();
			titleBackground.sprite = PUITuning.Images.BoxBorder;
			titleBackground.type = Image.Type.Sliced;
			titleBackground.raycastTarget = true;
			OniPlusPinnedDragHandle handle = bar.gameObject.AddComponent<OniPlusPinnedDragHandle>();
			handle.Owner = this;
			titleLabel = UiComponents.CreateText(bar, "Title", displayTitle, PUITuning.Fonts.TextLightStyle, TextAlignmentOptions.MidlineLeft, false, TextOverflowModes.Ellipsis, 13);
			UiComponents.Stretch(titleLabel.rectTransform, 8f, 2f, 204f, 2f);
			UiComponents.AddTooltip(bar.gameObject, displayTitle + " · 按住拖动窗口");
		}

		private void BuildImageArea()
		{
			RectTransform area = UiComponents.CreateRect(transform, "ImageArea");
			area.anchorMin = Vector2.zero;
			area.anchorMax = Vector2.one;
			area.pivot = new Vector2(0.5f, 0.5f);
			area.offsetMin = Vector2.zero;
			area.offsetMax = new Vector2(0f, -TitleBarHeight);
			image = area.gameObject.AddComponent<RawImage>();
			image.texture = ownedTexture;
			image.raycastTarget = true;
			OniPlusPinnedDragHandle handle = area.gameObject.AddComponent<OniPlusPinnedDragHandle>();
			handle.Owner = this;
			UiComponents.AddTooltip(area.gameObject, displayTitle + " · 按住图像拖动窗口");
		}

		private void BuildControlBar()
		{
			RectTransform bar = UiComponents.CreateRect(transform, "ControlBar");
			bar.anchorMin = new Vector2(1f, 1f);
			bar.anchorMax = new Vector2(1f, 1f);
			bar.pivot = new Vector2(1f, 1f);
			bar.anchoredPosition = Vector2.zero;
			bar.sizeDelta = new Vector2(198f, TitleBarHeight);
			UiComponents.AddHorizontal(bar.gameObject, new RectOffset(3, 3, 3, 3), 3f, UiComponents.AlignMiddleLeft, false, false, true, true);

			Button zoomOut = UiComponents.CreateButton(bar, "PinnedZoomOut", "[-]", "缩小钉图窗口", () => StepZoom(-1), false, false, TextAlignmentOptions.Midline, 13, 2f);
			UiComponents.Layout(zoomOut.gameObject, minWidth: 28f, preferredWidth: 28f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
			Button zoomIn = UiComponents.CreateButton(bar, "PinnedZoomIn", "[+]", "放大钉图窗口", () => StepZoom(1), false, false, TextAlignmentOptions.Midline, 13, 2f);
			UiComponents.Layout(zoomIn.gameObject, minWidth: 28f, preferredWidth: 28f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
			Button opacity = UiComponents.CreateButton(bar, "PinnedOpacity", "透明度 100%", "循环切换透明度 100% / 75% / 45%", CycleOpacity, false, false, TextAlignmentOptions.Midline, 12, 3f);
			UiComponents.Layout(opacity.gameObject, minWidth: 96f, preferredWidth: 96f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
			opacityButtonLabel = opacity.transform.Find("Label") != null ? opacity.transform.Find("Label").GetComponent<TextMeshProUGUI>() : null;
			Button close = UiComponents.CreateButton(bar, "PinnedClose", "[×]", "取消钉图（释放独立纹理）", Close, false, false, TextAlignmentOptions.Midline, 13, 2f);
			UiComponents.Layout(close.gameObject, minWidth: 28f, preferredWidth: 28f, flexibleWidth: 0f, minHeight: 28f, preferredHeight: 28f, flexibleHeight: 0f);
		}

		private void ApplyWindowSize()
		{
			if (rootRect == null)
				return;
			float imageHeight = Mathf.Max(40f, windowWidth / Mathf.Max(0.05f, aspect));
			rootRect.sizeDelta = new Vector2(windowWidth, TitleBarHeight + imageHeight);
			rootRect.anchoredPosition = ClampPosition(rootRect.anchoredPosition, windowWidth, TitleBarHeight + imageHeight);
		}

		private void ApplyInitialPosition()
		{
			float width = windowWidth;
			float height = rootRect.sizeDelta.y;
			float rangeX = Mathf.Max(1f, parentRect.rect.width - width);
			float rangeY = Mathf.Max(1f, parentRect.rect.height - height);
			Vector2 position;
			if (layoutStore != null && layoutStore.HasCustomPinnedPosition)
				position = new Vector2(layoutStore.PinnedX * rangeX, layoutStore.PinnedY * rangeY);
			else
				position = new Vector2(rangeX * 0.5f, rangeY * 0.5f);
			rootRect.anchoredPosition = ClampPosition(position, width, height);
		}

		private float MaximumWidthByScreen()
		{
			float screenW = Mathf.Max(MinWidth, parentRect.rect.width);
			float screenH = Mathf.Max(MinWidth, parentRect.rect.height);
			float maxByWidth = screenW * ScreenFillFactor;
			float maxByHeight = Mathf.Max(80f, (screenH * ScreenFillFactor - TitleBarHeight) * Mathf.Max(0.05f, aspect));
			float maxWidth = Mathf.Min(MaxWidth, Mathf.Min(maxByWidth, maxByHeight));
			return Mathf.Clamp(maxWidth, 80f, MaxWidth);
		}

		private Vector2 ClampPosition(Vector2 position, float width, float height)
		{
			float maxX = Mathf.Max(0f, parentRect.rect.width - width);
			float maxY = Mathf.Max(0f, parentRect.rect.height - height);
			float marginX = Mathf.Min(EdgeMargin, maxX);
			float marginY = Mathf.Min(EdgeMargin, maxY);
			return new Vector2(Mathf.Clamp(position.x, marginX, Mathf.Max(marginX, maxX - marginX)),
				Mathf.Clamp(position.y, marginY, Mathf.Max(marginY, maxY - marginY)));
		}

		internal void BeginDrag(PointerEventData eventData)
		{
			if (eventData == null || eventData.button != PointerEventData.InputButton.Left || rootRect == null)
				return;
			dragging = true;
			dragStartPointer = eventData.position;
			dragStartAnchored = rootRect.anchoredPosition;
		}

		internal void Drag(PointerEventData eventData)
		{
			if (!dragging || eventData == null || rootRect == null || parentRect == null)
				return;
			Vector2 screenDelta = eventData.position - dragStartPointer;
			float scaleX = Screen.width > 0 && parentRect.rect.width > 0.5f ? parentRect.rect.width / Screen.width : 1f;
			float scaleY = Screen.height > 0 && parentRect.rect.height > 0.5f ? parentRect.rect.height / Screen.height : 1f;
			if (scaleX <= 0.001f || scaleX > 10f) scaleX = 1f;
			if (scaleY <= 0.001f || scaleY > 10f) scaleY = 1f;
			Vector2 target = dragStartAnchored + new Vector2(screenDelta.x * scaleX, screenDelta.y * scaleY);
			rootRect.anchoredPosition = ClampPosition(target, rootRect.sizeDelta.x, rootRect.sizeDelta.y);
		}

		internal void EndDrag(PointerEventData eventData)
		{
			if (!dragging)
				return;
			dragging = false;
			if (rootRect == null || parentRect == null)
				return;
			float rangeX = Mathf.Max(1f, parentRect.rect.width - rootRect.sizeDelta.x);
			float rangeY = Mathf.Max(1f, parentRect.rect.height - rootRect.sizeDelta.y);
			float nx = Mathf.Clamp01(rootRect.anchoredPosition.x / rangeX);
			float ny = Mathf.Clamp01(rootRect.anchoredPosition.y / rangeY);
			if (layoutStore == null)
				layoutStore = UiLayoutStore.Load();
			bool saved = layoutStore != null && layoutStore.SavePinnedPosition(nx, ny);
			Debug.Log("[OniPlus] 钉图位置已保存：x=" + nx.ToString("0.000") + " y=" + ny.ToString("0.000") + (saved ? string.Empty : "（写入失败）"));
		}

		internal void CancelDrag()
		{
			dragging = false;
		}

		private void StepZoom(int direction)
		{
			float maxWidth = MaximumWidthByScreen();
			float next = direction > 0 ? windowWidth * ZoomFactor : windowWidth / ZoomFactor;
			next = Mathf.Round(next);
			float lower = Mathf.Min(MinWidth, maxWidth);
			windowWidth = Mathf.Clamp(next, lower, maxWidth);
			ApplyWindowSize();
		}

		private void CycleOpacity()
		{
			opacityIndex = (opacityIndex + 1) % OpacitySteps.Length;
			ApplyOpacity();
		}

		private void ApplyOpacity()
		{
			float alpha = OpacitySteps[Mathf.Clamp(opacityIndex, 0, OpacitySteps.Length - 1)];
			if (image != null)
				image.color = new Color(1f, 1f, 1f, alpha);
			if (windowBackground != null)
				windowBackground.color = new Color(0.04f, 0.06f, 0.09f, Mathf.Clamp01(0.55f + alpha * 0.40f));
			if (titleBackground != null)
				titleBackground.color = new Color(0.04f, 0.07f, 0.11f, Mathf.Clamp01(0.70f + alpha * 0.25f));
			if (opacityButtonLabel != null)
				opacityButtonLabel.text = "透明度 " + Mathf.RoundToInt(alpha * 100f) + "%";
		}

		private void Close()
		{
			if (Instance == this)
				DestroyInstance();
		}

		private void OnDestroy()
		{
			if (Instance == this)
				Instance = null;
			CleanupResources();
		}

		private void CleanupResources()
		{
			dragging = false;
			image = null;
			windowBackground = null;
			titleBackground = null;
			titleLabel = null;
			opacityButtonLabel = null;
			if (ownedTexture != null)
			{
				try { UnityEngine.Object.Destroy(ownedTexture); } catch { }
				ownedTexture = null;
			}
		}
	}
}
