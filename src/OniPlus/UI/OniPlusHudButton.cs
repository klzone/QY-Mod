using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OniPlus.UI
{
	/// <summary>
	/// Draggable in-colony HUD entry button for OniPlus. Lives under
	/// GameScreenManager.ssOverlayCanvas for the current game only, intercepts pointer
	/// events only inside its own 52x52 rect, and never joins the keyboard input stack.
	/// </summary>
	internal sealed class OniPlusHudButton : MonoBehaviour,
		IPointerDownHandler, IDragHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
	{
		internal const float ButtonSize = 52f;
		private const float DefaultLeftMargin = 14f;
		private const float DefaultBottomSafe = 190f;
		private const float EdgeMargin = 8f;
		private const float ObstacleGap = 12f;
		private const float ObstaclePad = 4f;
		private const float DragThresholdPx = 6f;
		private const float LayoutRefreshInterval = 0.12f;

		private static readonly Color ActiveOutlineColor = new Color(1f, 0.79f, 0.33f, 0.98f);
		private static readonly Color HoverOutlineColor = new Color(0.50f, 0.95f, 0.94f, 0.90f);
		private static readonly Color IdleTint = new Color(0.90f, 0.94f, 0.97f, 0.96f);
		private static readonly Color HoverTint = new Color(1f, 1f, 1f, 1f);

		private static OniPlusHudButton Instance;

		private RectTransform rect;
		private RectTransform parentRect;
		private Image image;
		private Outline outline;
		private HudIconAsset iconAsset;
		private UiLayoutStore layout;
		private bool pressing;
		private bool dragging;
		private bool hovered;
		private bool lastVisualActive;
		private bool lastVisualHovered;
		private bool visualInitialized;
		private bool layoutErrorLogged;
		private PointerEventData.InputButton pressButton;
		private Vector2 pressStartPointer;
		private Vector2 pressStartPosition;
		private float lastParentWidth = -1f;
		private float lastParentHeight = -1f;
		private float nextLayoutTime;
		private readonly Vector3[] cornerBuffer = new Vector3[4];
		private readonly List<Rect> obstacles = new List<Rect>();
		private readonly List<Vector2> candidates = new List<Vector2>();

		internal static void EnsureCreated()
		{
			try
			{
				if (Game.Instance == null)
					return;
				if (Instance != null)
					return;
				GameScreenManager manager = GameScreenManager.Instance;
				if (manager == null || manager.ssOverlayCanvas == null)
					return;
				RectTransform parent = manager.ssOverlayCanvas.GetComponent<RectTransform>();
				if (parent == null)
					return;

				HudIconAsset createdIcon = null;
				GameObject go = null;
				try
				{
					createdIcon = OniPlusHudIcon.Create();
					go = new GameObject("OniPlusHudButton", typeof(RectTransform));
					int uiLayer = LayerMask.NameToLayer("UI");
					if (uiLayer >= 0)
						go.layer = uiLayer;
					go.transform.SetParent(manager.ssOverlayCanvas.transform, false);
					RectTransform rectTransform = go.GetComponent<RectTransform>();
					rectTransform.anchorMin = new Vector2(0f, 0f);
					rectTransform.anchorMax = new Vector2(0f, 0f);
					rectTransform.pivot = new Vector2(0f, 0f);
					rectTransform.sizeDelta = new Vector2(ButtonSize, ButtonSize);
					rectTransform.anchoredPosition = new Vector2(DefaultLeftMargin, DefaultBottomSafe);

					Image buttonImage = go.AddComponent<Image>();
					buttonImage.sprite = createdIcon.Sprite;
					buttonImage.type = Image.Type.Simple;
					buttonImage.preserveAspect = true;
					buttonImage.raycastTarget = true;
					buttonImage.color = IdleTint;

					Outline glow = go.AddComponent<Outline>();
					glow.effectColor = ActiveOutlineColor;
					glow.effectDistance = new Vector2(2f, -2f);
					glow.useGraphicAlpha = true;
					glow.enabled = false;

					ToolTip tooltip = go.AddOrGet<ToolTip>();
					tooltip.toolTipPosition = ToolTip.TooltipPosition.TopCenter;
					tooltip.tooltipPivot = new Vector2(0.5f, 0f);
					tooltip.tooltipPositionOffset = new Vector2(0f, 20f);
					tooltip.parentPositionAnchor = new Vector2(0.5f, 0.5f);
					tooltip.SetSimpleTooltip("OniPlus 知识与蓝图中心 (Alt+O)\n左键打开/关闭 · 右键或按住拖动可调整位置");

					OniPlusHudButton button = go.AddComponent<OniPlusHudButton>();
					Instance = button;
					button.Initialize(rectTransform, parent, buttonImage, glow, createdIcon, UiLayoutStore.Load());
					Debug.Log("[OniPlus] HUD 入口图标已创建（左下角安全区，可拖动）。");
				}
				catch
				{
					if (createdIcon != null)
						createdIcon.Destroy();
					if (go != null)
						UnityEngine.Object.Destroy(go);
					throw;
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 创建 HUD 入口图标异常: " + ex);
			}
		}

		internal static void DestroyInstance()
		{
			try
			{
				OniPlusHudButton instance = Instance;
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
				Debug.LogWarning("[OniPlus] 清理 HUD 入口图标异常: " + ex.Message);
			}
		}

		internal static void RefreshActiveState()
		{
			try
			{
				if (Instance != null)
					Instance.RefreshVisual(true);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 刷新 HUD 图标状态异常: " + ex.Message);
			}
		}

		private void Initialize(RectTransform rectTransform, RectTransform canvasRect, Image buttonImage, Outline glow, HudIconAsset asset, UiLayoutStore store)
		{
			rect = rectTransform;
			parentRect = canvasRect;
			image = buttonImage;
			outline = glow;
			iconAsset = asset;
			layout = store;
			RefreshVisual(true);
		}

		private void Update()
		{
			try
			{
				if (rect == null || parentRect == null)
					return;
				RefreshVisual(false);
				if (pressing)
					return;
				float width = parentRect.rect.width;
				float height = parentRect.rect.height;
				if (width <= 0.5f || height <= 0.5f)
					return;
				bool sizeChanged = Mathf.Abs(width - lastParentWidth) > 0.5f || Mathf.Abs(height - lastParentHeight) > 0.5f;
				if (!sizeChanged && Time.unscaledTime < nextLayoutTime)
					return;
				lastParentWidth = width;
				lastParentHeight = height;
				nextLayoutTime = Time.unscaledTime + LayoutRefreshInterval;
				ApplyLayout(width, height);
			}
			catch (Exception ex)
			{
				if (!layoutErrorLogged)
				{
					layoutErrorLogged = true;
					Debug.LogWarning("[OniPlus] HUD 图标布局更新失败: " + ex.Message);
				}
			}
		}

		private void ApplyLayout(float width, float height)
		{
			CollectObstacles(out float barTop);
			Vector2 desired = GetDesiredPosition(width, height, barTop);
			Vector2 resolved = AvoidObstacles(desired, width, height);
			if ((rect.anchoredPosition - resolved).sqrMagnitude > 0.25f)
				rect.anchoredPosition = resolved;
		}

		private Vector2 GetDesiredPosition(float width, float height, float barTop)
		{
			float rangeX = Mathf.Max(1f, width - ButtonSize);
			float rangeY = Mathf.Max(1f, height - ButtonSize);
			if (layout != null && layout.HasCustomHudPosition)
				return new Vector2(layout.HudX * rangeX, layout.HudY * rangeY);
			float bottom = Mathf.Max(DefaultBottomSafe, barTop + ObstacleGap);
			return new Vector2(DefaultLeftMargin, bottom);
		}

		private void CollectObstacles(out float bottomBarTop)
		{
			obstacles.Clear();
			bottomBarTop = 0f;
			PlanScreen plan = PlanScreen.Instance;
			if (plan != null && plan.gameObject != null && plan.gameObject.activeInHierarchy)
			{
				RectTransform planRect = plan.transform as RectTransform;
				if (TryGetLocalRect(planRect, out Rect barRect))
				{
					obstacles.Add(barRect);
					bottomBarTop = Mathf.Max(bottomBarTop, barRect.yMax);
				}
				if (TryGetLocalRect(plan.BuildButtonBGPanel, out Rect backgroundRect))
				{
					obstacles.Add(backgroundRect);
					bottomBarTop = Mathf.Max(bottomBarTop, backgroundRect.yMax);
				}
				if (TryGetLocalRect(plan.buildingGroupsRoot, out Rect groupsRect))
					obstacles.Add(groupsRect);
				ProductInfoScreen productInfo = plan.ProductInfoScreen;
				if (productInfo != null && TryGetLocalRect(productInfo.transform as RectTransform, out Rect infoRect))
					obstacles.Add(infoRect);
			}
			ToolMenu toolMenu = ToolMenu.Instance;
			if (toolMenu != null && TryGetLocalRect(toolMenu.transform as RectTransform, out Rect toolRect))
				obstacles.Add(toolRect);
			SpeedControlScreen speed = SpeedControlScreen.Instance;
			if (speed != null && TryGetLocalRect(speed.transform as RectTransform, out Rect speedRect))
				obstacles.Add(speedRect);
			TopLeftControlScreen topLeft = TopLeftControlScreen.Instance;
			if (topLeft != null && TryGetLocalRect(topLeft.transform as RectTransform, out Rect topLeftRect))
				obstacles.Add(topLeftRect);
		}

		private bool TryGetLocalRect(RectTransform target, out Rect result)
		{
			result = new Rect();
			if (target == null || parentRect == null || !target.gameObject.activeInHierarchy)
				return false;
			target.GetWorldCorners(cornerBuffer);
			float offsetX = parentRect.pivot.x * parentRect.rect.width;
			float offsetY = parentRect.pivot.y * parentRect.rect.height;
			float minX = float.MaxValue;
			float minY = float.MaxValue;
			float maxX = float.MinValue;
			float maxY = float.MinValue;
			for (int i = 0; i < 4; i++)
			{
				Vector3 local = parentRect.InverseTransformPoint(cornerBuffer[i]);
				float x = local.x + offsetX;
				float y = local.y + offsetY;
				if (x < minX) minX = x;
				if (x > maxX) maxX = x;
				if (y < minY) minY = y;
				if (y > maxY) maxY = y;
			}
			if (maxX - minX < 0.5f || maxY - minY < 0.5f)
				return false;
			result = Rect.MinMaxRect(minX, minY, maxX, maxY);
			return true;
		}

		private Vector2 AvoidObstacles(Vector2 desired, float width, float height)
		{
			Vector2 fallback = ClampPosition(desired, width, height);
			if (IsFree(fallback))
				return fallback;
			candidates.Clear();
			candidates.Add(fallback);
			float minX = EdgeMin(width);
			float maxX = EdgeMax(width);
			float minY = EdgeMin(height);
			float maxY = EdgeMax(height);
			foreach (Rect obstacle in obstacles)
			{
				float right = obstacle.xMax + ObstacleGap;
				float left = obstacle.xMin - ObstacleGap - ButtonSize;
				float above = obstacle.yMax + ObstacleGap;
				float below = obstacle.yMin - ObstacleGap - ButtonSize;
				candidates.Add(new Vector2(right, fallback.y));
				candidates.Add(new Vector2(left, fallback.y));
				candidates.Add(new Vector2(fallback.x, above));
				candidates.Add(new Vector2(fallback.x, below));
				candidates.Add(new Vector2(right, above));
				candidates.Add(new Vector2(left, above));
				candidates.Add(new Vector2(right, below));
				candidates.Add(new Vector2(left, below));
				candidates.Add(new Vector2(minX, above));
				candidates.Add(new Vector2(maxX, above));
				candidates.Add(new Vector2(right, minY));
				candidates.Add(new Vector2(right, maxY));
			}
			candidates.Add(new Vector2(minX, maxY));
			candidates.Add(new Vector2(maxX, maxY));
			candidates.Add(new Vector2(minX, minY));
			candidates.Add(new Vector2(maxX, minY));
			candidates.Sort((leftPoint, rightPoint) =>
				(leftPoint - fallback).sqrMagnitude.CompareTo((rightPoint - fallback).sqrMagnitude));
			for (int i = 0; i < candidates.Count; i++)
			{
				Vector2 candidate = ClampPosition(candidates[i], width, height);
				if (IsFree(candidate))
					return candidate;
			}
			return fallback;
		}

		private bool IsFree(Vector2 position)
		{
			float width = parentRect.rect.width;
			float height = parentRect.rect.height;
			if (position.x < EdgeMin(width) - 0.01f || position.x > EdgeMax(width) + 0.01f
				|| position.y < EdgeMin(height) - 0.01f || position.y > EdgeMax(height) + 0.01f)
				return false;
			var buttonRect = new Rect(position.x, position.y, ButtonSize, ButtonSize);
			foreach (Rect obstacle in obstacles)
			{
				var padded = Rect.MinMaxRect(obstacle.xMin - ObstaclePad, obstacle.yMin - ObstaclePad, obstacle.xMax + ObstaclePad, obstacle.yMax + ObstaclePad);
				if (buttonRect.Overlaps(padded))
					return false;
			}
			return true;
		}

		private static Vector2 ClampPosition(Vector2 position, float width, float height)
		{
			return new Vector2(
				Mathf.Clamp(position.x, EdgeMin(width), EdgeMax(width)),
				Mathf.Clamp(position.y, EdgeMin(height), EdgeMax(height)));
		}

		private static float EdgeMin(float size)
		{
			float max = Mathf.Max(0f, size - ButtonSize);
			return Mathf.Min(EdgeMargin, max);
		}

		private static float EdgeMax(float size)
		{
			float max = Mathf.Max(0f, size - ButtonSize);
			float min = EdgeMin(size);
			return Mathf.Max(min, max - EdgeMargin);
		}

		private Vector2 ScreenDeltaToLocal(Vector2 screenDelta)
		{
			float width = parentRect != null ? parentRect.rect.width : 0f;
			float height = parentRect != null ? parentRect.rect.height : 0f;
			float scaleX = Screen.width > 0 && width > 0.5f ? width / Screen.width : 1f;
			float scaleY = Screen.height > 0 && height > 0.5f ? height / Screen.height : 1f;
			if (scaleX <= 0.001f || scaleX > 10f)
				scaleX = 1f;
			if (scaleY <= 0.001f || scaleY > 10f)
				scaleY = 1f;
			return new Vector2(screenDelta.x * scaleX, screenDelta.y * scaleY);
		}

		private void FinalizeDrag()
		{
			float width = parentRect.rect.width;
			float height = parentRect.rect.height;
			if (width <= 0.5f || height <= 0.5f)
				return;
			CollectObstacles(out float _);
			Vector2 position = ClampPosition(rect.anchoredPosition, width, height);
			position = AvoidObstacles(position, width, height);
			rect.anchoredPosition = position;
			float rangeX = Mathf.Max(1f, width - ButtonSize);
			float rangeY = Mathf.Max(1f, height - ButtonSize);
			float normalizedX = Mathf.Clamp01(position.x / rangeX);
			float normalizedY = Mathf.Clamp01(position.y / rangeY);
			if (layout == null)
				layout = UiLayoutStore.Load();
			bool saved = layout != null && layout.SaveHudPosition(normalizedX, normalizedY);
			Debug.Log("[OniPlus] HUD 图标位置已保存：x=" + normalizedX.ToString("0.000") + " y=" + normalizedY.ToString("0.000")
				+ (saved ? "" : "（磁盘写入失败，本次会话仍有效）"));
			lastParentWidth = width;
			lastParentHeight = height;
			nextLayoutTime = Time.unscaledTime + LayoutRefreshInterval;
		}

		private void RefreshVisual(bool force)
		{
			if (image == null)
				return;
			bool active = OniPlusMainScreen.IsPanelOpen;
			if (!force && visualInitialized && active == lastVisualActive && hovered == lastVisualHovered)
				return;
			visualInitialized = true;
			lastVisualActive = active;
			lastVisualHovered = hovered;
			if (outline != null)
			{
				outline.enabled = active || hovered;
				outline.effectColor = active ? ActiveOutlineColor : HoverOutlineColor;
				outline.effectDistance = active ? new Vector2(2f, -2f) : new Vector2(1.5f, -1.5f);
			}
			image.color = active || hovered ? HoverTint : IdleTint;
		}

		public void OnPointerDown(PointerEventData eventData)
		{
			if (eventData == null || rect == null)
				return;
			if (eventData.button != PointerEventData.InputButton.Left && eventData.button != PointerEventData.InputButton.Right)
				return;
			pressing = true;
			dragging = false;
			pressButton = eventData.button;
			pressStartPointer = eventData.position;
			pressStartPosition = rect.anchoredPosition;
		}

		public void OnDrag(PointerEventData eventData)
		{
			if (!pressing || eventData == null || rect == null || parentRect == null)
				return;
			Vector2 delta = eventData.position - pressStartPointer;
			if (!dragging && delta.sqrMagnitude < DragThresholdPx * DragThresholdPx)
				return;
			if (!dragging)
			{
				dragging = true;
				Debug.Log("[OniPlus] 开始拖动 HUD 图标。");
			}
			Vector2 localDelta = ScreenDeltaToLocal(delta);
			Vector2 target = pressStartPosition + localDelta;
			rect.anchoredPosition = ClampPosition(target, parentRect.rect.width, parentRect.rect.height);
		}

		public void OnPointerUp(PointerEventData eventData)
		{
			if (!pressing)
				return;
			bool wasDragging = dragging;
			PointerEventData.InputButton button = pressButton;
			pressing = false;
			dragging = false;
			if (wasDragging)
			{
				FinalizeDrag();
				return;
			}
			if (button == PointerEventData.InputButton.Left)
			{
				try
				{
					OniPlusMainScreen.Toggle();
				}
				catch (Exception ex)
				{
					Debug.LogError("[OniPlus] HUD 图标点击切换面板异常: " + ex);
				}
				RefreshVisual(true);
			}
		}

		public void OnPointerEnter(PointerEventData eventData)
		{
			hovered = true;
			RefreshVisual(false);
		}

		public void OnPointerExit(PointerEventData eventData)
		{
			hovered = false;
			RefreshVisual(false);
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			if (!hasFocus)
			{
				pressing = false;
				dragging = false;
				hovered = false;
			}
		}

		private void OnDisable()
		{
			pressing = false;
			dragging = false;
			hovered = false;
		}

		private void OnDestroy()
		{
			if (Instance == this)
				Instance = null;
			CleanupResources();
		}

		private void CleanupResources()
		{
			pressing = false;
			dragging = false;
			if (iconAsset != null)
			{
				iconAsset.Destroy();
				iconAsset = null;
			}
			image = null;
			outline = null;
		}
	}
}
