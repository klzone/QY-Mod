using System;
using System.Globalization;

namespace OniPlus.CycleCountdown
{
	internal enum CycleHudReloadAction
	{
		None = 0,
		Reload = 1,
		Defer = 2
	}

	/// <summary>
	/// Engine-independent snapshot of the HUD runtime health gathered by the
	/// Unity guard. All flags default to false so a missing or destroyed HUD is
	/// reported as unhealthy.
	/// </summary>
	internal struct CycleHudHealthSnapshot
	{
		public bool InstanceAlive;
		public bool RootAlive;
		public bool RootActiveInHierarchy;
		public bool CapsuleAlive;
		public bool CapsuleActiveInHierarchy;
		public bool CanvasAlive;
		public bool CanvasEnabled;
		public bool RaycasterAlive;
		public bool DriverAlive;
		public float CapsuleWidth;
		public float CapsuleHeight;
		public float RootScaleX;
		public float RootScaleY;
		public float RootScaleZ;
		public float CapsuleScaleX;
		public float CapsuleScaleY;
		public float CapsuleScaleZ;
		public bool GeometryAvailable;
		public float CanvasWidth;
		public float CanvasHeight;
		public float AnchoredX;
		public float AnchoredY;
	}

	internal struct CycleNativeModalState
	{
		public bool PauseFlag;
		public bool PauseVisible;
		public bool FullscreenFlag;
		public bool FullscreenVisible;

		internal bool Blocked
		{
			get { return CycleCountdownRuntimeSafety.ResolveNativeModalState(PauseVisible, FullscreenVisible); }
		}
	}

	internal struct CycleHudDiagnosticSnapshot
	{
		public string Stage;
		public string Reason;
		public bool ParentActive;
		public bool HudCanvasEnabled;
		public CycleNativeModalState NativeModal;
		public bool HudVisible;
		public int RowCount;
		public float AnchoredX;
		public float AnchoredY;
		public float RectWidth;
		public float RectHeight;
		public float CanvasWidth;
		public float CanvasHeight;
		public string ParentName;
	}

	/// <summary>
	/// Pure reload planning for the cycle countdown HUD: periodic rebuild every
	/// two display cycles, busy-state deferral with a single pending replay,
	/// low-frequency health evaluation and unconditional manual rebuilds. Kept
	/// engine-independent for deterministic unit tests.
	/// </summary>
	internal static class CycleHudReloadPolicy
	{
		internal const int ReloadIntervalCycles = 2;
		internal const float HealthCheckIntervalSeconds = 2f;
		internal const float MinHealthyCapsuleSize = 1f;
		internal const float MinHealthyScale = 0.01f;
		internal const float MaxHealthyScale = 10f;
		internal const float MinHealthyEdgeMargin = 8f;
		internal const float HealthyPositionTolerance = 1f;

		internal static bool ShouldReloadForCycle(int currentDisplayCycle, int lastReloadDisplayCycle)
		{
			if (currentDisplayCycle <= 0 || lastReloadDisplayCycle <= 0)
				return false;
			return currentDisplayCycle - lastReloadDisplayCycle >= ReloadIntervalCycles;
		}

		internal static bool IsReloadBusy(bool dragging, bool hoverOpen, bool modalOpen)
		{
			return dragging || hoverOpen || modalOpen;
		}

		/// <summary>
		/// Decides what the guard should do for the current frame. A due cycle
		/// reload or an already pending reload is deferred while busy and replayed
		/// as soon as the busy state clears. Hidden HUDs never auto-reload.
		/// </summary>
		internal static CycleHudReloadAction PlanCycleReload(
			int currentDisplayCycle,
			int lastReloadDisplayCycle,
			bool hudVisible,
			bool busy,
			bool pendingReload)
		{
			if (!hudVisible)
				return CycleHudReloadAction.None;
			bool due = pendingReload || ShouldReloadForCycle(currentDisplayCycle, lastReloadDisplayCycle);
			if (!due)
				return CycleHudReloadAction.None;
			return busy ? CycleHudReloadAction.Defer : CycleHudReloadAction.Reload;
		}

		internal static bool ShouldRunHealthCheck(float unscaledTime, float lastCheckTime)
		{
			if (!IsFinite(unscaledTime) || !IsFinite(lastCheckTime))
				return true;
			return unscaledTime - lastCheckTime >= HealthCheckIntervalSeconds;
		}

		/// <summary>
		/// Native fullscreen/pause menus hide the overlay Canvas, so health checks
		/// only run while the HUD is configured visible and no native modal is open.
		/// </summary>
		internal static bool ShouldCheckHealth(bool hudVisible, bool nativeModalActive)
		{
			return hudVisible && !nativeModalActive;
		}

		internal static bool IsHealthReloadNeeded(CycleHudHealthSnapshot snapshot)
		{
			return !string.IsNullOrEmpty(DescribeHealthIssue(snapshot));
		}

		internal static string DescribeHealthIssue(CycleHudHealthSnapshot snapshot)
		{
			if (!snapshot.InstanceAlive)
				return "instance-missing";
			if (!snapshot.RootAlive)
				return "root-missing";
			if (!snapshot.RootActiveInHierarchy)
				return "root-inactive";
			if (!snapshot.CapsuleAlive)
				return "capsule-missing";
			if (!snapshot.CapsuleActiveInHierarchy)
				return "capsule-inactive";
			if (!snapshot.CanvasAlive)
				return "canvas-missing";
			if (!snapshot.CanvasEnabled)
				return "canvas-disabled";
			if (!snapshot.RaycasterAlive)
				return "raycaster-missing";
			if (!snapshot.DriverAlive)
				return "driver-missing";
			if (!IsFinite(snapshot.CapsuleWidth) || !IsFinite(snapshot.CapsuleHeight)
				|| snapshot.CapsuleWidth <= MinHealthyCapsuleSize || snapshot.CapsuleHeight <= MinHealthyCapsuleSize)
				return "capsule-size-invalid";
			if (!IsHealthyScale(snapshot.RootScaleX, snapshot.RootScaleY, snapshot.RootScaleZ))
				return "root-scale-invalid";
			if (!IsHealthyScale(snapshot.CapsuleScaleX, snapshot.CapsuleScaleY, snapshot.CapsuleScaleZ))
				return "capsule-scale-invalid";
			if (snapshot.GeometryAvailable && !IsHealthyCapsulePosition(snapshot))
				return "capsule-position-invalid";
			return string.Empty;
		}

		internal static bool IsHealthyCapsulePosition(CycleHudHealthSnapshot snapshot)
		{
			if (!IsFinite(snapshot.AnchoredX) || !IsFinite(snapshot.AnchoredY))
				return false;
			if (!IsFinite(snapshot.CanvasWidth) || !IsFinite(snapshot.CanvasHeight))
				return false;
			if (snapshot.CanvasWidth < 2f || snapshot.CanvasHeight < 2f)
				return true;
			if (!IsFinite(snapshot.CapsuleWidth) || !IsFinite(snapshot.CapsuleHeight)
				|| snapshot.CapsuleWidth <= MinHealthyCapsuleSize || snapshot.CapsuleHeight <= MinHealthyCapsuleSize)
				return false;
			float spanX = Math.Max(0f, snapshot.CanvasWidth - snapshot.CapsuleWidth);
			float spanY = Math.Max(0f, snapshot.CanvasHeight - snapshot.CapsuleHeight);
			float insetX = Math.Min(MinHealthyEdgeMargin, spanX * 0.5f);
			float insetY = Math.Min(MinHealthyEdgeMargin, spanY * 0.5f);
			float minX = insetX;
			float maxX = Math.Max(minX, spanX - insetX);
			float minY = insetY;
			float maxY = Math.Max(minY, spanY - insetY);
			return snapshot.AnchoredX >= minX - HealthyPositionTolerance
				&& snapshot.AnchoredX <= maxX + HealthyPositionTolerance
				&& snapshot.AnchoredY >= minY - HealthyPositionTolerance
				&& snapshot.AnchoredY <= maxY + HealthyPositionTolerance;
		}

		internal static string FormatHudDiagnostic(CycleHudDiagnosticSnapshot snapshot)
		{
			return "[OniPlus] CycleCountdown HUD diagnostic stage=" + (snapshot.Stage ?? string.Empty)
				+ " reason=" + (snapshot.Reason ?? string.Empty)
				+ " parentActive=" + snapshot.ParentActive
				+ " parent=" + (string.IsNullOrEmpty(snapshot.ParentName) ? "n/a" : snapshot.ParentName)
				+ " hudCanvasEnabled=" + snapshot.HudCanvasEnabled
				+ " nativeModal(pauseRaw=" + snapshot.NativeModal.PauseFlag
				+ ",pauseVisible=" + snapshot.NativeModal.PauseVisible
				+ ",fullscreenRaw=" + snapshot.NativeModal.FullscreenFlag
				+ ",fullscreenVisible=" + snapshot.NativeModal.FullscreenVisible
				+ ",blocked=" + snapshot.NativeModal.Blocked + ")"
				+ " hudVisible=" + snapshot.HudVisible
				+ " rowCount=" + snapshot.RowCount.ToString(CultureInfo.InvariantCulture)
				+ " anchoredPos=(" + FormatNumber(snapshot.AnchoredX) + "," + FormatNumber(snapshot.AnchoredY) + ")"
				+ " rectSize=(" + FormatNumber(snapshot.RectWidth) + "," + FormatNumber(snapshot.RectHeight) + ")"
				+ " canvasSize=(" + FormatNumber(snapshot.CanvasWidth) + "," + FormatNumber(snapshot.CanvasHeight) + ")";
		}

		private static string FormatNumber(float value)
		{
			return value.ToString("0.##", CultureInfo.InvariantCulture);
		}

		internal static bool IsHealthyScale(float x, float y, float z)
		{
			return IsFinite(x) && IsFinite(y) && IsFinite(z)
				&& x >= MinHealthyScale && x <= MaxHealthyScale
				&& y >= MinHealthyScale && y <= MaxHealthyScale
				&& z >= MinHealthyScale && z <= MaxHealthyScale;
		}

		/// <summary>
		/// Turning the HUD switch on or clicking the manual refresh button always
		/// rebuilds the HUD regardless of current visibility, busy or health state.
		/// </summary>
		internal static bool ShouldForceReload(bool manualRequested, bool toggleTurnedOn)
		{
			return manualRequested || toggleTurnedOn;
		}

		private static bool IsFinite(float value)
		{
			return !float.IsNaN(value) && !float.IsInfinity(value);
		}
	}
}
