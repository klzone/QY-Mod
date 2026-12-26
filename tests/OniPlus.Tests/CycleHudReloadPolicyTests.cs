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
