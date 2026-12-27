using System.Collections.Generic;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleHudReloadPolicyTests
	{
		private delegate void SnapshotMutator(ref CycleHudHealthSnapshot snapshot);

		private static CycleTaskBoard OverdueBoard(int displayCycle)
		{
			var tasks = new List<CycleTaskItem>
			{
				new CycleTaskItem { Id = "a", TargetCycle = 10, CategoryId = "survival", Title = "A", CreatedOrder = 1 },
				new CycleTaskItem { Id = "b", TargetCycle = 30, CategoryId = "energy", Title = "B", CreatedOrder = 2 }
			};
			return CycleTaskCalculator.BuildBoard(tasks, displayCycle);
		}

		private static CycleHudHealthSnapshot HealthySnapshot()
		{
			return new CycleHudHealthSnapshot
			{
				InstanceAlive = true,
				RootAlive = true,
				RootActiveInHierarchy = true,
				CapsuleAlive = true,
				CapsuleActiveInHierarchy = true,
				CanvasAlive = true,
				CanvasEnabled = true,
				RaycasterAlive = true,
				DriverAlive = true,
				CapsuleWidth = 322f,
				CapsuleHeight = 26f,
				RootScaleX = 1f,
				RootScaleY = 1f,
				RootScaleZ = 1f,
				CapsuleScaleX = 1f,
				CapsuleScaleY = 1f,
				CapsuleScaleZ = 1f
			};
		}

		[Fact]
		public void CycleInterval_ReloadsEveryTwoCycles_FromBaselineTen()
		{
			int lastReload = 10;
			var actions = new Dictionary<int, CycleHudReloadAction>();
			for (int cycle = 11; cycle <= 14; cycle++)
			{
				CycleHudReloadAction action = CycleHudReloadPolicy.PlanCycleReload(
					cycle, lastReload, true, false, false);
				actions[cycle] = action;
				if (action == CycleHudReloadAction.Reload)
					lastReload = cycle;
			}
			Assert.Equal(CycleHudReloadAction.None, actions[11]);
			Assert.Equal(CycleHudReloadAction.Reload, actions[12]);
			Assert.Equal(CycleHudReloadAction.None, actions[13]);
			Assert.Equal(CycleHudReloadAction.Reload, actions[14]);
			Assert.False(CycleHudReloadPolicy.ShouldReloadForCycle(11, 10));
			Assert.True(CycleHudReloadPolicy.ShouldReloadForCycle(12, 10));
			Assert.False(CycleHudReloadPolicy.ShouldReloadForCycle(0, 10));
			Assert.False(CycleHudReloadPolicy.ShouldReloadForCycle(10, 0));
		}

		[Fact]
		public void BusyStates_DeferReload_ThenReplayOnceWhenCleared()
		{
			Assert.True(CycleHudReloadPolicy.IsReloadBusy(true, false, false));
			Assert.True(CycleHudReloadPolicy.IsReloadBusy(false, true, false));
			Assert.True(CycleHudReloadPolicy.IsReloadBusy(false, false, true));
			Assert.False(CycleHudReloadPolicy.IsReloadBusy(false, false, false));

			// Dragging, hover open and modal open each defer a due reload.
			foreach (bool[] busyFlags in new[]
			{
				new[] { true, false, false },
				new[] { false, true, false },
				new[] { false, false, true }
			})
			{
				bool busy = CycleHudReloadPolicy.IsReloadBusy(busyFlags[0], busyFlags[1], busyFlags[2]);
				Assert.Equal(CycleHudReloadAction.Defer,
					CycleHudReloadPolicy.PlanCycleReload(12, 10, true, busy, false));
				Assert.Equal(CycleHudReloadAction.Defer,
					CycleHudReloadPolicy.PlanCycleReload(12, 10, true, busy, true));
			}

			// Once busy clears, the single pending reload runs immediately.
			Assert.Equal(CycleHudReloadAction.Reload,
				CycleHudReloadPolicy.PlanCycleReload(12, 10, true, false, true));
			// After it runs, pending clears and the same cycle does not rebuild again.
			Assert.Equal(CycleHudReloadAction.None,
				CycleHudReloadPolicy.PlanCycleReload(12, 12, true, false, false));
			// Hidden HUD never auto-reloads, even with pending or busy flags set.
			Assert.Equal(CycleHudReloadAction.None,
				CycleHudReloadPolicy.PlanCycleReload(14, 10, false, false, true));
		}

		[Fact]
		public void HealthChecks_DetectEachAnomaly_AndAcceptHealthyHud()
		{
			CycleHudHealthSnapshot healthy = HealthySnapshot();
			Assert.False(CycleHudReloadPolicy.IsHealthReloadNeeded(healthy));
			Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(healthy));
			Assert.True(CycleHudReloadPolicy.ShouldCheckHealth(true, false));
			Assert.False(CycleHudReloadPolicy.ShouldCheckHealth(false, false));
			Assert.False(CycleHudReloadPolicy.ShouldCheckHealth(true, true));
			Assert.False(CycleHudReloadPolicy.ShouldRunHealthCheck(1.9f, 0f));
			Assert.True(CycleHudReloadPolicy.ShouldRunHealthCheck(2f, 0f));
			Assert.True(CycleHudReloadPolicy.ShouldRunHealthCheck(float.NaN, 0f));

			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.InstanceAlive = false, "instance-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RootAlive = false, "root-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RootActiveInHierarchy = false, "root-inactive");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleAlive = false, "capsule-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleActiveInHierarchy = false, "capsule-inactive");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CanvasAlive = false, "canvas-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CanvasEnabled = false, "canvas-disabled");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RaycasterAlive = false, "raycaster-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.DriverAlive = false, "driver-missing");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleWidth = 1f, "capsule-size-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleWidth = 0f, "capsule-size-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleWidth = float.NaN, "capsule-size-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleHeight = 1f, "capsule-size-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleHeight = float.PositiveInfinity, "capsule-size-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RootScaleX = 0f, "root-scale-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RootScaleY = float.NaN, "root-scale-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.RootScaleZ = 11f, "root-scale-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleScaleX = 0.001f, "capsule-scale-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleScaleY = float.NegativeInfinity, "capsule-scale-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CapsuleScaleZ = 12f, "capsule-scale-invalid");

			// A default snapshot represents a missing instance and always self-heals.
			Assert.True(CycleHudReloadPolicy.IsHealthReloadNeeded(new CycleHudHealthSnapshot()));
		}

		private static void AssertIssue(CycleHudHealthSnapshot healthy, SnapshotMutator mutate, string expected)
		{
			CycleHudHealthSnapshot snapshot = healthy;
			mutate(ref snapshot);
			Assert.True(CycleHudReloadPolicy.IsHealthReloadNeeded(snapshot));
			Assert.Equal(expected, CycleHudReloadPolicy.DescribeHealthIssue(snapshot));
		}

		[Fact]
		public void ManualAndToggleOn_ForceReloadUnconditionally()
		{
			Assert.True(CycleHudReloadPolicy.ShouldForceReload(true, false));
			Assert.True(CycleHudReloadPolicy.ShouldForceReload(false, true));
			Assert.True(CycleHudReloadPolicy.ShouldForceReload(true, true));
			Assert.False(CycleHudReloadPolicy.ShouldForceReload(false, false));
		}

		[Fact]
		public void NativeModalResolution_UsesRealScreenVisibility_AndRecoversFromStaleFlags()
		{
			// PauseScreen is toggled through GameObject.SetActive; KScreen.isActive can lag behind.
			Assert.True(CycleCountdownRuntimeSafety.ResolvePauseModalVisible(false, true));
			Assert.False(CycleCountdownRuntimeSafety.ResolvePauseModalVisible(true, false));
			Assert.True(CycleCountdownRuntimeSafety.ResolvePauseModalVisible(true, true));
			Assert.False(CycleCountdownRuntimeSafety.ResolvePauseModalVisible(false, false));

			// ManagementMenu.activeScreen can outlive the fullscreen screen it points at.
			Assert.True(CycleCountdownRuntimeSafety.ResolveFullscreenModalVisible(true, true));
			Assert.False(CycleCountdownRuntimeSafety.ResolveFullscreenModalVisible(true, false));
			Assert.False(CycleCountdownRuntimeSafety.ResolveFullscreenModalVisible(false, true));
			Assert.False(CycleCountdownRuntimeSafety.ResolveFullscreenModalVisible(false, false));

			// Stale raw flags from both native APIs must not suppress the HUD or skip health checks.
			var stale = new CycleNativeModalState
			{
				PauseFlag = true,
				PauseVisible = false,
				FullscreenFlag = true,
				FullscreenVisible = false
			};
			Assert.False(stale.Blocked);
			Assert.True(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(stale.Blocked));
			Assert.True(CycleHudReloadPolicy.ShouldCheckHealth(true, stale.Blocked));

			// A genuinely visible pause or fullscreen screen still blocks and suppresses the Canvas.
			var pauseVisible = new CycleNativeModalState { PauseFlag = false, PauseVisible = true };
			Assert.True(pauseVisible.Blocked);
			Assert.False(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(pauseVisible.Blocked));
			Assert.False(CycleHudReloadPolicy.ShouldCheckHealth(true, pauseVisible.Blocked));

			var fullscreenVisible = new CycleNativeModalState { FullscreenFlag = true, FullscreenVisible = true };
			Assert.True(fullscreenVisible.Blocked);
			Assert.False(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(fullscreenVisible.Blocked));
			Assert.False(CycleHudReloadPolicy.ShouldCheckHealth(true, fullscreenVisible.Blocked));

			// After closing, both real flags resolve back to healthy and the Canvas is re-enabled.
			var closed = new CycleNativeModalState();
			Assert.False(closed.Blocked);
			Assert.True(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(closed.Blocked));
			Assert.True(CycleHudReloadPolicy.ShouldCheckHealth(true, closed.Blocked));
		}

		[Fact]
		public void HealthChecks_DetectCapsulePositionAnomalies_AndAcceptSafeGeometry()
		{
			CycleHudHealthSnapshot healthy = HealthySnapshot();
			healthy.GeometryAvailable = true;
			healthy.CanvasWidth = 1280f;
			healthy.CanvasHeight = 720f;
			healthy.AnchoredX = 0.42114535f * (1280f - healthy.CapsuleWidth);
			healthy.AnchoredY = 0.9810703f * (720f - healthy.CapsuleHeight);
			Assert.True(CycleHudReloadPolicy.IsHealthyCapsulePosition(healthy));
			Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(healthy));

			// Geometry unavailable (e.g. before first layout) must not false-positive.
			CycleHudHealthSnapshot noGeometry = HealthySnapshot();
			Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(noGeometry));

			// A zero-sized Canvas is transient during scene transitions and stays healthy.
			CycleHudHealthSnapshot tinyCanvas = healthy;
			tinyCanvas.CanvasWidth = 0f;
			tinyCanvas.CanvasHeight = 0f;
			Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(tinyCanvas));

			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.AnchoredX = float.NaN, "capsule-position-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.AnchoredY = float.PositiveInfinity, "capsule-position-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.CanvasWidth = float.NaN, "capsule-position-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.AnchoredX = -100f, "capsule-position-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.AnchoredY = 5000f, "capsule-position-invalid");
			AssertIssue(healthy, (ref CycleHudHealthSnapshot s) => s.AnchoredX = s.CanvasWidth - s.CapsuleWidth + 20f, "capsule-position-invalid");
		}

		[Fact]
		public void DiagnosticSnapshot_FormatsAllRequestedFields_WithInvariantNumbers()
		{
			var snapshot = new CycleHudDiagnosticSnapshot
			{
				Stage = "reload",
				Reason = "manual-refresh",
				ParentActive = true,
				ParentName = "GUICanvas",
				HudCanvasEnabled = true,
				NativeModal = new CycleNativeModalState
				{
					PauseFlag = true,
					PauseVisible = false,
					FullscreenFlag = true,
					FullscreenVisible = false
				},
				HudVisible = true,
				RowCount = 1,
				AnchoredX = 509.5f,
				AnchoredY = 680.75f,
				RectWidth = 396f,
				RectHeight = 26f,
				CanvasWidth = 1280f,
				CanvasHeight = 720f
			};
			string text = CycleHudReloadPolicy.FormatHudDiagnostic(snapshot);
			Assert.Contains("stage=reload", text);
			Assert.Contains("reason=manual-refresh", text);
			Assert.Contains("parentActive=True", text);
			Assert.Contains("parent=GUICanvas", text);
			Assert.Contains("hudCanvasEnabled=True", text);
			Assert.Contains("nativeModal(pauseRaw=True,pauseVisible=False,fullscreenRaw=True,fullscreenVisible=False,blocked=False)", text);
			Assert.Contains("hudVisible=True", text);
			Assert.Contains("rowCount=1", text);
			Assert.Contains("anchoredPos=(509.5,680.75)", text);
			Assert.Contains("rectSize=(396,26)", text);
			Assert.Contains("canvasSize=(1280,720)", text);

			string defaults = CycleHudReloadPolicy.FormatHudDiagnostic(new CycleHudDiagnosticSnapshot());
			Assert.Contains("parent=n/a", defaults);
			Assert.Contains("rowCount=0", defaults);
			Assert.Contains("nativeModal(pauseRaw=False,pauseVisible=False,fullscreenRaw=False,fullscreenVisible=False,blocked=False)", defaults);
		}

		[Fact]
		public void ReloadDecision_PreservesPlanner_AndDoesNotRepeatHandledReminder()
		{
			var planner = new CycleReminderPlanner();
			CycleTaskBoard board = OverdueBoard(12);
			CycleReminderDecision first = planner.OnCycleCheck(board, 12, false);
			Assert.True(first.OpenDecision);
			Assert.True(first.PauseGame);
			Assert.Equal(12, planner.LastPromptedDisplayCycle);

			// A manual refresh or periodic rebuild keeps the same planner instance.
			Assert.True(CycleHudReloadPolicy.ShouldForceReload(true, false));
			Assert.Equal(CycleHudReloadAction.Reload,
				CycleHudReloadPolicy.PlanCycleReload(12, 10, true, false, false));
			CycleReminderDecision afterReload = planner.OnCycleCheck(board, 12, false);
			Assert.True(afterReload.FlashCapsule);
			Assert.False(afterReload.OpenDecision);
			Assert.False(afterReload.PauseGame);
			Assert.Equal(12, planner.LastPromptedDisplayCycle);

			// Deferred settings state also survives a rebuild.
			planner.OnDecisionClosed(board);
			planner.SetSettingsOpen(true);
			CycleReminderDecision deferred = planner.OnCycleCheck(board, 12, false);
			Assert.True(deferred.Deferred);
			Assert.True(planner.HasDeferredNewDayReminder);
			CycleReminderDecision afterClose = planner.OnSettingsClosed(board, 12);
			Assert.False(afterClose.OpenDecision);
			Assert.False(afterClose.PauseGame);
			Assert.Equal(12, planner.LastPromptedDisplayCycle);
		}
	}
}
