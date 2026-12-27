using System;

namespace OniPlus.CycleCountdown
{
	internal readonly struct CycleHudPoint
	{
		internal readonly float X;
		internal readonly float Y;

		internal CycleHudPoint(float x, float y)
		{
			X = x;
			Y = y;
		}
	}

	/// <summary>
	/// Engine-independent runtime guards for stale modal screens, HUD recovery
	/// and finite on-screen capsule coordinates. Shared by the Unity presentation
	/// layer and the deterministic regression tests.
	/// </summary>
	internal static class CycleCountdownRuntimeSafety
	{
		internal static bool ResolvePauseModalVisible(bool rawActiveFlag, bool screenActiveInHierarchy)
		{
			// PauseScreen is shown/hidden through KScreen.Show(bool) (GameObject active),
			// while KScreen.IsActive() only mirrors a separate flag that can go stale.
			return screenActiveInHierarchy;
		}

		internal static bool ResolveFullscreenModalVisible(bool rawFullscreenFlag, bool activeScreenVisible)
		{
			// ManagementMenu.IsFullscreenUIActive() trusts a cached activeScreen field
			// that can outlive the actual screen. Only a genuinely visible screen blocks.
			return rawFullscreenFlag && activeScreenVisible;
		}

		internal static bool ResolveNativeModalState(bool pauseVisible, bool fullscreenVisible)
		{
			// Native APIs may leave stale flags behind after a screen closes.
			// Only screens that are actually active in the hierarchy may suppress
			// the HUD Canvas or block pointer interaction.
			return pauseVisible || fullscreenVisible;
		}

		internal static bool CanvasEnabledForNativeModal(bool nativeBlocked)
		{
			return !nativeBlocked;
		}

		internal static bool IsFinite(float value)
		{
			return !float.IsNaN(value) && !float.IsInfinity(value);
		}

		internal static bool IsScreenOpen(
			bool instanceAlive,
			bool openFlag,
			bool cleanedUp,
			bool activeInHierarchy,
			bool screenActive)
		{
			return instanceAlive && openFlag && !cleanedUp && activeInHierarchy && screenActive;
		}

		internal static bool IsHudRuntimeUsable(
			bool instanceAlive,
			bool cleanedUp,
			bool initialized,
			bool hasRoot,
			bool hasCapsule,
			bool hasCanvas,
			bool hasRaycaster,
			bool hasDriver)
		{
			return instanceAlive && !cleanedUp && initialized
				&& hasRoot && hasCapsule && hasCanvas && hasRaycaster && hasDriver;
		}

		internal static float SanitizeRatio(float value, float fallback)
		{
			if (!IsFinite(fallback))
				fallback = 0f;
			fallback = ClampFinite(fallback, 0f, 1f, 0f);
			if (!IsFinite(value))
				value = fallback;
			return ClampFinite(value, 0f, 1f, fallback);
		}

		internal static float ClampFinite(float value, float min, float max, float fallback)
		{
			if (!IsFinite(min))
				min = 0f;
			if (!IsFinite(max))
				max = min;
			if (max < min)
				max = min;
			if (!IsFinite(fallback))
				fallback = min;
			if (!IsFinite(value))
				value = fallback;
			if (value < min)
				return min;
			if (value > max)
				return max;
			return value;
		}

		internal static CycleHudPoint ResolveCapsulePosition(
			float canvasWidth,
			float canvasHeight,
			float capsuleWidth,
			float capsuleHeight,
			bool hasCustomPosition,
			float xRatio,
			float yRatio,
			float edgeMargin,
			float defaultY)
		{
			float safeCanvasW = IsFinite(canvasWidth) ? Math.Max(0f, canvasWidth) : 0f;
			float safeCanvasH = IsFinite(canvasHeight) ? Math.Max(0f, canvasHeight) : 0f;
			float safeCapsuleW = IsFinite(capsuleWidth) ? Math.Max(0f, capsuleWidth) : 0f;
			float safeCapsuleH = IsFinite(capsuleHeight) ? Math.Max(0f, capsuleHeight) : 0f;
			float safeMargin = IsFinite(edgeMargin) ? Math.Max(0f, edgeMargin) : 0f;
			float spanX = Math.Max(0f, safeCanvasW - safeCapsuleW);
			float spanY = Math.Max(0f, safeCanvasH - safeCapsuleH);
			float insetX = Math.Min(safeMargin, spanX * 0.5f);
			float insetY = Math.Min(safeMargin, spanY * 0.5f);
			float minX = insetX;
			float maxX = Math.Max(minX, spanX - insetX);
			float minY = insetY;
			float maxY = Math.Max(minY, spanY - insetY);
			float desiredX = spanX * 0.5f;
			float desiredY = IsFinite(defaultY) ? defaultY : maxY;
			if (hasCustomPosition)
			{
				float nx = SanitizeRatio(xRatio, 0.5f);
				float ny = SanitizeRatio(yRatio, 0.5f);
				desiredX = nx * spanX;
				desiredY = ny * spanY;
			}
			float x = ClampFinite(desiredX, minX, maxX, spanX * 0.5f);
			float y = ClampFinite(desiredY, minY, maxY, maxY);
			return new CycleHudPoint(x, y);
		}

		internal static CycleHudPoint ClampCapsulePosition(
			float x,
			float y,
			float canvasWidth,
			float canvasHeight,
			float capsuleWidth,
			float capsuleHeight,
			float edgeMargin)
		{
			float safeCanvasW = IsFinite(canvasWidth) ? Math.Max(0f, canvasWidth) : 0f;
			float safeCanvasH = IsFinite(canvasHeight) ? Math.Max(0f, canvasHeight) : 0f;
			float safeCapsuleW = IsFinite(capsuleWidth) ? Math.Max(0f, capsuleWidth) : 0f;
			float safeCapsuleH = IsFinite(capsuleHeight) ? Math.Max(0f, capsuleHeight) : 0f;
			float safeMargin = IsFinite(edgeMargin) ? Math.Max(0f, edgeMargin) : 0f;
			float spanX = Math.Max(0f, safeCanvasW - safeCapsuleW);
			float spanY = Math.Max(0f, safeCanvasH - safeCapsuleH);
			float insetX = Math.Min(safeMargin, spanX * 0.5f);
			float insetY = Math.Min(safeMargin, spanY * 0.5f);
			float minX = insetX;
			float maxX = Math.Max(minX, spanX - insetX);
			float minY = insetY;
			float maxY = Math.Max(minY, spanY - insetY);
			float safeX = ClampFinite(x, minX, maxX, spanX * 0.5f);
			float safeY = ClampFinite(y, minY, maxY, spanY * 0.5f);
			return new CycleHudPoint(safeX, safeY);
		}

		internal static float NormalizePositionRatio(
			float position,
			float canvasSize,
			float capsuleSize,
			float fallback)
		{
			if (!IsFinite(position) || !IsFinite(canvasSize) || !IsFinite(capsuleSize))
				return SanitizeRatio(fallback, 0.5f);
			float span = canvasSize - capsuleSize;
			if (span <= 0f)
				return SanitizeRatio(fallback, 0.5f);
			return SanitizeRatio(position / span, fallback);
		}

		internal static int VisibleRowCount(int dataRowCount)
		{
			return CycleCountdownHudLayout.ClampVisibleRowCount(dataRowCount);
		}

		internal static bool IsCapsuleRowActive(int rowIndex, int dataRowCount, int viewCount)
		{
			if (rowIndex < 0 || rowIndex >= viewCount)
				return false;
			return rowIndex < VisibleRowCount(dataRowCount);
		}
	}
}
