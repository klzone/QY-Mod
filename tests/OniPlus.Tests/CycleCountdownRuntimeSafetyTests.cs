using System;
using System.Collections.Generic;
using System.IO;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownRuntimeSafetyTests : IDisposable
	{
		private readonly string tempRoot;
		private readonly string configPath;

		public CycleCountdownRuntimeSafetyTests()
		{
			tempRoot = Path.Combine(Path.GetTempPath(), "oniplus-runtime-safety-tests-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempRoot);
			configPath = Path.Combine(tempRoot, "cycle-tasks.json");
		}

		public void Dispose()
		{
			try { Directory.Delete(tempRoot, true); } catch { }
		}

		[Fact]
		public void ScreenAndHudOpenFlags_RequireLiveActiveState()
		{
			Assert.True(CycleCountdownRuntimeSafety.IsScreenOpen(true, true, false, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsScreenOpen(true, false, false, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsScreenOpen(true, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsScreenOpen(true, true, false, false, true));
			Assert.False(CycleCountdownRuntimeSafety.IsScreenOpen(true, true, false, true, false));
			Assert.False(CycleCountdownRuntimeSafety.IsScreenOpen(false, true, false, true, true));

			Assert.True(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, true, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(false, false, true, true, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, true, true, true, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, false, true, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, false, true, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, true, false, true, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, true, true, false, true, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, true, true, true, false, true));
			Assert.False(CycleCountdownRuntimeSafety.IsHudRuntimeUsable(true, false, true, true, true, true, true, false));
		}

		[Fact]
		public void RatiosAndFiniteClamping_HandleValidInvalidAndOutOfRangeValues()
		{
			Assert.Equal(0.42f, CycleCountdownRuntimeSafety.SanitizeRatio(0.42f, 0.5f), 4);
			Assert.Equal(0f, CycleCountdownRuntimeSafety.SanitizeRatio(-0.2f, 0.4f), 4);
			Assert.Equal(1f, CycleCountdownRuntimeSafety.SanitizeRatio(1.8f, 0.4f), 4);
			Assert.Equal(0.4f, CycleCountdownRuntimeSafety.SanitizeRatio(float.NaN, 0.4f), 4);
			Assert.Equal(0.4f, CycleCountdownRuntimeSafety.SanitizeRatio(float.PositiveInfinity, 0.4f), 4);
			Assert.Equal(0.4f, CycleCountdownRuntimeSafety.SanitizeRatio(float.NegativeInfinity, 0.4f), 4);
			Assert.Equal(0f, CycleCountdownRuntimeSafety.SanitizeRatio(float.NaN, float.NaN), 4);

			Assert.Equal(0.5f, CycleCountdownRuntimeSafety.ClampFinite(0.5f, 0f, 1f, 0f), 4);
			Assert.Equal(0f, CycleCountdownRuntimeSafety.ClampFinite(-3f, 0f, 1f, 0.5f), 4);
			Assert.Equal(1f, CycleCountdownRuntimeSafety.ClampFinite(3f, 0f, 1f, 0.5f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.ClampFinite(float.NaN, 0f, 1f, 0.25f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.ClampFinite(float.PositiveInfinity, 0f, 1f, 0.25f), 4);
			Assert.Equal(0f, CycleCountdownRuntimeSafety.ClampFinite(float.NaN, 0f, 1f, float.NaN), 4);

			float capsuleW = CycleCountdownHudLayout.CapsuleTotalMaxWidth;
			float normalized = CycleCountdownRuntimeSafety.NormalizePositionRatio(256f, 1280f, capsuleW, 0.5f);
			Assert.Equal(256f / (1280f - capsuleW), normalized, 4);
			Assert.Equal(0f, CycleCountdownRuntimeSafety.NormalizePositionRatio(-100f, 1280f, capsuleW, 0.5f), 4);
			Assert.Equal(1f, CycleCountdownRuntimeSafety.NormalizePositionRatio(5000f, 1280f, capsuleW, 0.5f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.NormalizePositionRatio(float.NaN, 1280f, capsuleW, 0.25f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.NormalizePositionRatio(float.PositiveInfinity, 1280f, capsuleW, 0.25f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.NormalizePositionRatio(10f, 1280f, 1280f, 0.25f), 4);
			Assert.Equal(0.25f, CycleCountdownRuntimeSafety.NormalizePositionRatio(10f, float.NaN, capsuleW, 0.25f), 4);
		}

		[Fact]
		public void CapsulePosition_ClampsInvalidAndExtremeCoordinatesAcrossOneToFiveRows()
		{
			float canvasW = 1280f;
			float canvasH = 720f;
			float capsuleW = CycleCountdownHudLayout.CapsuleTotalMaxWidth;
			float[] invalid = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -1e30f, 1e30f, -500f, 5000f };
			for (int rows = 1; rows <= CycleCountdownHudLayout.CapsuleMaxVisibleRows; rows++)
			{
				float capsuleH = CycleCountdownHudLayout.CapsuleStackHeight(rows);
				foreach (float x in invalid)
				{
					foreach (float y in invalid)
					{
						CycleHudPoint point = CycleCountdownRuntimeSafety.ClampCapsulePosition(
							x, y, canvasW, canvasH, capsuleW, capsuleH, 8f);
						Assert.True(CycleCountdownRuntimeSafety.IsFinite(point.X));
						Assert.True(CycleCountdownRuntimeSafety.IsFinite(point.Y));
						Assert.InRange(point.X, 8f, canvasW - capsuleW - 8f);
						Assert.InRange(point.Y, 8f, canvasH - capsuleH - 8f);
					}
				}
			}

			CycleHudPoint defaultPosition = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleW, 56f, false, float.NaN, float.NaN, 8f, canvasH - 84f - 56f);
			Assert.Equal((canvasW - capsuleW) * 0.5f, defaultPosition.X, 3);
			Assert.Equal(canvasH - 84f - 56f, defaultPosition.Y, 3);

			CycleHudPoint custom = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleW, 56f, true, 0.25f, 0.75f, 8f, 0f);
			Assert.Equal(0.25f * (canvasW - capsuleW), custom.X, 3);
			Assert.Equal(0.75f * (canvasH - 56f), custom.Y, 3);

			CycleHudPoint extreme = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleW, 142f, true, 99f, -99f, 8f, 0f);
			Assert.Equal(canvasW - capsuleW - 8f, extreme.X, 3);
			Assert.Equal(8f, extreme.Y, 3);

			CycleHudPoint nonFinite = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleW, 56f, true, float.NaN, float.PositiveInfinity, 8f, 0f);
			Assert.Equal((canvasW - capsuleW) * 0.5f, nonFinite.X, 3);
			Assert.Equal((canvasH - 56f) * 0.5f, nonFinite.Y, 3);

			CycleHudPoint tiny = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				10f, 10f, CycleCountdownHudLayout.CapsuleTotalMaxWidth, 142f, true, 1f, 1f, 8f, 0f);
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(tiny.X));
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(tiny.Y));
			Assert.Equal(0f, tiny.X, 4);
			Assert.Equal(0f, tiny.Y, 4);

			CycleHudPoint badCanvas = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				float.NaN, float.PositiveInfinity, capsuleW, 56f, true, 0.5f, 0.5f, 8f, 0f);
			Assert.Equal(0f, badCanvas.X, 4);
			Assert.Equal(0f, badCanvas.Y, 4);
		}

		[Fact]
		public void VisibleRows_AlwaysKeepRowZeroActiveAndNeverExceedFive()
		{
			Assert.Equal(1, CycleCountdownRuntimeSafety.VisibleRowCount(0));
			Assert.Equal(1, CycleCountdownRuntimeSafety.VisibleRowCount(-3));
			Assert.Equal(3, CycleCountdownRuntimeSafety.VisibleRowCount(3));
			Assert.Equal(5, CycleCountdownRuntimeSafety.VisibleRowCount(5));
			Assert.Equal(5, CycleCountdownRuntimeSafety.VisibleRowCount(6));
			Assert.Equal(5, CycleCountdownRuntimeSafety.VisibleRowCount(100));

			Assert.True(CycleCountdownRuntimeSafety.IsCapsuleRowActive(0, 0, 5));
			Assert.False(CycleCountdownRuntimeSafety.IsCapsuleRowActive(1, 0, 5));
			Assert.False(CycleCountdownRuntimeSafety.IsCapsuleRowActive(0, 0, 0));
			Assert.False(CycleCountdownRuntimeSafety.IsCapsuleRowActive(-1, 3, 5));
			Assert.True(CycleCountdownRuntimeSafety.IsCapsuleRowActive(0, 3, 5));
			Assert.True(CycleCountdownRuntimeSafety.IsCapsuleRowActive(2, 3, 5));
			Assert.False(CycleCountdownRuntimeSafety.IsCapsuleRowActive(3, 3, 5));
			Assert.True(CycleCountdownRuntimeSafety.IsCapsuleRowActive(4, 8, 5));
			Assert.False(CycleCountdownRuntimeSafety.IsCapsuleRowActive(5, 8, 5));
		}

		[Fact]
		public void HudVisibilityAndPositionRecovery_PersistOnlyFiniteSafeCoordinates()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.Config.HudVisible);
			Assert.True(store.SetHudVisible(false));
			Assert.False(CycleTaskStore.LoadFrom(configPath).Config.HudVisible);
			Assert.True(store.SetHudVisible(true));
			Assert.True(CycleTaskStore.LoadFrom(configPath).Config.HudVisible);

			Assert.True(store.SetHudPosition(0.2f, 0.6f));
			Assert.False(store.SetHudPosition(float.NaN, 0.5f));
			Assert.NotEqual(string.Empty, store.LastError);
			Assert.Equal(0.2f, store.Config.HudXRatio, 4);
			Assert.Equal(0.6f, store.Config.HudYRatio, 4);
			Assert.False(store.SetHudPosition(0.5f, float.PositiveInfinity));
			Assert.NotEqual(string.Empty, store.LastError);
			Assert.Equal(0.2f, store.Config.HudXRatio, 4);
			Assert.Equal(0.6f, store.Config.HudYRatio, 4);
			Assert.False(store.SetHudPosition(float.NegativeInfinity, float.NaN));
			Assert.NotEqual(string.Empty, store.LastError);
			Assert.Equal(0.2f, store.Config.HudXRatio, 4);
			Assert.Equal(0.6f, store.Config.HudYRatio, 4);

			Assert.True(store.SetHudPosition(-8f, 12f));
			Assert.Equal(0f, store.Config.HudXRatio, 4);
			Assert.Equal(1f, store.Config.HudYRatio, 4);
			CycleTaskStore reloaded = CycleTaskStore.LoadFrom(configPath);
			Assert.True(reloaded.Config.HudVisible);
			Assert.True(reloaded.Config.HudHasCustomPosition);
			Assert.Equal(0f, reloaded.Config.HudXRatio, 4);
			Assert.Equal(1f, reloaded.Config.HudYRatio, 4);

			// Corrupted runtime ratios must still resolve safely and recover to a valid saved ratio.
			reloaded.Config.HudXRatio = float.NaN;
			reloaded.Config.HudYRatio = float.PositiveInfinity;
			float canvasW = 1280f;
			float canvasH = 720f;
			float capsuleW = CycleCountdownHudLayout.CapsuleTotalMaxWidth;
			float capsuleH = CycleCountdownHudLayout.CapsuleStackHeight(5);
			CycleHudPoint safe = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
				canvasW, canvasH, capsuleW, capsuleH, reloaded.Config.HudHasCustomPosition,
				reloaded.Config.HudXRatio, reloaded.Config.HudYRatio, 8f, 0f);
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(safe.X));
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(safe.Y));
			Assert.InRange(safe.X, 8f, canvasW - capsuleW - 8f);
			Assert.InRange(safe.Y, 8f, canvasH - capsuleH - 8f);
			float nx = CycleCountdownRuntimeSafety.NormalizePositionRatio(safe.X, canvasW, capsuleW, 0.5f);
			float ny = CycleCountdownRuntimeSafety.NormalizePositionRatio(safe.Y, canvasH, capsuleH, 0.5f);
			Assert.InRange(nx, 0f, 1f);
			Assert.InRange(ny, 0f, 1f);
			Assert.True(reloaded.SetHudVisible(true));
			Assert.True(reloaded.SetHudPosition(nx, ny));
			CycleTaskStore recovered = CycleTaskStore.LoadFrom(configPath);
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(recovered.Config.HudXRatio));
			Assert.True(CycleCountdownRuntimeSafety.IsFinite(recovered.Config.HudYRatio));
			Assert.InRange(recovered.Config.HudXRatio, 0f, 1f);
			Assert.InRange(recovered.Config.HudYRatio, 0f, 1f);
		}

		[Fact]
		public void RepeatedCompleteAndSnooze_ClearsAndRefillsRowsWithoutHidingHud()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, true));
			int displayCycle = 130;
			List<CycleHudRow> initial = CycleTaskCalculator.BuildHudRows(store.Config, displayCycle);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, initial.Count);
			AssertHudRowsUsable(initial);

			foreach (string id in new[] { "std-10", "std-30", "std-50" })
				Assert.True(store.MarkCompleted(CycleTaskDefaults.StandardTemplateId, id));
			foreach (string id in new[] { "std-80", "std-100" })
				Assert.True(store.SnoozeTask(CycleTaskDefaults.StandardTemplateId, id, displayCycle));

			foreach (string id in new[] { "std-10", "std-30", "std-50" })
			{
				CycleTaskItem task = store.Config.FindRun(CycleTaskDefaults.StandardTemplateId).Find(t => t.Id == id);
				Assert.NotNull(task);
				Assert.Equal(CycleTaskStatus.Completed, task.Status);
				Assert.Equal(0, task.SnoozeCount);
			}
			foreach (string id in new[] { "std-80", "std-100" })
			{
				CycleTaskItem task = store.Config.FindRun(CycleTaskDefaults.StandardTemplateId).Find(t => t.Id == id);
				Assert.NotNull(task);
				Assert.Equal(CycleTaskStatus.Pending, task.Status);
				Assert.Equal(135, task.TargetCycle);
				Assert.Equal(1, task.SnoozeCount);
			}

			List<CycleHudRow> afterCompletionsAndSnoozes = CycleTaskCalculator.BuildHudRows(store.Config, displayCycle);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, afterCompletionsAndSnoozes.Count);
			Assert.All(afterCompletionsAndSnoozes, row =>
			{
				Assert.False(row.IsPlaceholder);
				Assert.True(row.HasPending);
				Assert.DoesNotContain(row.TaskId, new[] { "std-10", "std-30", "std-50" });
			});
			Assert.Equal(4, afterCompletionsAndSnoozes.FindAll(r => r.TemplateId == CycleTaskDefaults.CompactTemplateId).Count);
			Assert.Single(afterCompletionsAndSnoozes.FindAll(r => r.TaskId == "std-80"));
			AssertHudRowsUsable(afterCompletionsAndSnoozes);

			foreach (string id in new[] { "cmp-15", "cmp-35", "cmp-60", "cmp-90" })
				Assert.True(store.SnoozeTask(CycleTaskDefaults.CompactTemplateId, id, displayCycle));

			List<CycleHudRow> allDeferred = CycleTaskCalculator.BuildHudRows(store.Config, displayCycle + 1);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, allDeferred.Count);
			Assert.All(allDeferred, row =>
			{
				Assert.False(row.IsPlaceholder);
				Assert.True(row.HasPending);
				Assert.NotNull(row.Display);
				Assert.Equal(135, row.Display.TargetCycle);
			});
			AssertHudRowsUsable(allDeferred);

			List<CycleHudRow> dueAgain = CycleTaskCalculator.BuildHudRows(store.Config, 135);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, dueAgain.Count);
			Assert.All(dueAgain, row => Assert.False(row.IsPlaceholder));
			AssertHudRowsUsable(dueAgain);

			List<CycleHudRow> overdueAgain = CycleTaskCalculator.BuildHudRows(store.Config, 136);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, overdueAgain.Count);
			Assert.All(overdueAgain, row =>
			{
				Assert.False(row.IsPlaceholder);
				Assert.True(row.HasPending);
			});
			AssertHudRowsUsable(overdueAgain);

			Assert.True(store.SetHudVisible(false));
			Assert.False(CycleTaskStore.LoadFrom(configPath).Config.HudVisible);
			Assert.True(store.SetHudVisible(true));
			Assert.True(CycleTaskStore.LoadFrom(configPath).Config.HudVisible);
			List<CycleHudRow> afterToggle = CycleTaskCalculator.BuildHudRows(store.Config, 135);
			Assert.Equal(CycleCountdownHudLayout.CapsuleMaxVisibleRows, afterToggle.Count);
			AssertHudRowsUsable(afterToggle);

			foreach (string id in new[] { "std-80", "std-100" })
				Assert.True(store.MarkCompleted(CycleTaskDefaults.StandardTemplateId, id));
			foreach (string id in new[] { "cmp-15", "cmp-35", "cmp-60", "cmp-90" })
				Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, id));

			List<CycleHudRow> cleared = CycleTaskCalculator.BuildHudRows(store.Config, 135);
			Assert.Single(cleared);
			Assert.True(cleared[0].IsPlaceholder);
			Assert.False(cleared[0].HasPending);
			AssertHudRowsUsable(cleared);

			Assert.True(store.AddTask(CycleTaskDefaults.StandardTemplateId, 140,
				CycleTaskDefaults.SurvivalCategoryId, "重逢任务", ""));
			List<CycleHudRow> refilled = CycleTaskCalculator.BuildHudRows(store.Config, 135);
			Assert.Single(refilled);
			Assert.False(refilled[0].IsPlaceholder);
			Assert.Equal("重逢任务", refilled[0].Display.Task.Title);
			AssertHudRowsUsable(refilled);
		}

		[Fact]
		public void CompletedCycle200To230_StaysVisibleAcrossAutoReloads_ManualRefresh_AndStaleModal()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, true));
			Assert.True(store.SetHudPosition(0.42114535f, 0.9810703f));

			foreach (string templateId in new[] { CycleTaskDefaults.StandardTemplateId, CycleTaskDefaults.CompactTemplateId })
			{
				List<CycleTaskItem> run = store.Config.FindRun(templateId);
				Assert.NotNull(run);
				Assert.NotEmpty(run);
				foreach (CycleTaskItem task in run)
				{
					if (task.Status == CycleTaskStatus.Pending)
						Assert.True(store.MarkCompleted(templateId, task.Id, 200));
				}
			}

			// Cycle 200 finishes every task. Through 230 there are zero pending tasks and
			// the capsule must still render its non-empty placeholder row.
			for (int cycle = 200; cycle <= 230; cycle++)
			{
				foreach (CycleTemplate template in store.Config.Templates)
				{
					if (!store.IsTemplateEnabled(template.Id))
						continue;
					List<CycleTaskItem> run = store.Config.FindRun(template.Id) ?? new List<CycleTaskItem>();
					Assert.DoesNotContain(run, t => t.Status == CycleTaskStatus.Pending);
				}
				List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(store.Config, cycle);
				Assert.Single(rows);
				Assert.True(rows[0].IsPlaceholder);
				Assert.False(rows[0].HasPending);
				Assert.False(string.IsNullOrWhiteSpace(rows[0].ShortName));
				Assert.False(string.IsNullOrWhiteSpace(rows[0].CategoryShortName));
				Assert.False(string.IsNullOrWhiteSpace(rows[0].LeftColumnText));
				Assert.False(string.IsNullOrWhiteSpace(CycleTaskCalculator.BuildHudRowTitle(rows[0], 2)));
				Assert.False(string.IsNullOrWhiteSpace(CycleTaskCalculator.BuildHudRowCountdownText(rows[0])));
			}

			float[,] resolutions = { { 1600f, 900f }, { 1280f, 720f }, { 1920f, 1080f }, { 2560f, 1440f } };
			int lastReload = 209;
			bool pending = false;
			int reloads = 0;
			for (int cycle = 210; cycle <= 230; cycle++)
			{
				bool busy = cycle == 212 || cycle == 226;
				CycleHudReloadAction action = CycleHudReloadPolicy.PlanCycleReload(
					cycle, lastReload, store.Config.HudVisible, busy, pending);
				if (action == CycleHudReloadAction.Defer)
				{
					pending = true;
					continue;
				}
				if (action != CycleHudReloadAction.Reload)
					continue;
				pending = false;
				lastReload = cycle;
				reloads++;
				List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(store.Config, cycle);
				for (int i = 0; i < resolutions.GetLength(0); i++)
				{
					float canvasW = resolutions[i, 0];
					float canvasH = resolutions[i, 1];
					float capsuleW = CycleCountdownHudLayout.CapsuleSize(canvasW).Width;
					float capsuleH = CycleCountdownHudLayout.CapsuleStackHeight(rows.Count);
					CycleHudPoint point = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
						canvasW, canvasH, capsuleW, capsuleH, store.Config.HudHasCustomPosition,
						store.Config.HudXRatio, store.Config.HudYRatio, 8f, canvasH - 84f - capsuleH);
					Assert.True(CycleCountdownRuntimeSafety.IsFinite(point.X));
					Assert.True(CycleCountdownRuntimeSafety.IsFinite(point.Y));
					Assert.InRange(point.X, 8f, canvasW - capsuleW - 8f);
					Assert.InRange(point.Y, 8f, canvasH - capsuleH - 8f);

					CycleHudHealthSnapshot snapshot = HealthyHudGeometry(canvasW, canvasH, capsuleW, capsuleH, point);
					Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(snapshot));
					Assert.False(CycleHudReloadPolicy.IsHealthReloadNeeded(snapshot));
				}
			}
			Assert.Equal(10, reloads);
			Assert.Equal(229, lastReload);
			Assert.False(pending);
			Assert.Equal(CycleHudReloadAction.None,
				CycleHudReloadPolicy.PlanCycleReload(230, lastReload, store.Config.HudVisible, false, pending));

			// Stale native modal flags must not disable the Canvas or suppress the health check.
			var staleModal = new CycleNativeModalState
			{
				PauseFlag = true,
				PauseVisible = false,
				FullscreenFlag = true,
				FullscreenVisible = false
			};
			Assert.False(staleModal.Blocked);
			Assert.True(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(staleModal.Blocked));
			Assert.True(CycleHudReloadPolicy.ShouldCheckHealth(true, staleModal.Blocked));

			// A real modal still protects the HUD while open and recovers once closed.
			var realModal = new CycleNativeModalState { PauseFlag = false, PauseVisible = true };
			Assert.True(realModal.Blocked);
			Assert.False(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(realModal.Blocked));
			Assert.False(CycleHudReloadPolicy.ShouldCheckHealth(true, realModal.Blocked));
			var closedModal = new CycleNativeModalState();
			Assert.False(closedModal.Blocked);
			Assert.True(CycleCountdownRuntimeSafety.CanvasEnabledForNativeModal(closedModal.Blocked));
			Assert.True(CycleHudReloadPolicy.ShouldCheckHealth(true, closedModal.Blocked));

			// Manual refresh forces visibility back on even if the config file was hidden,
			// and repeated rebuilds keep the same safe position and healthy geometry.
			Assert.True(store.SetHudVisible(false));
			Assert.False(CycleTaskStore.LoadFrom(configPath).Config.HudVisible);
			Assert.Equal(CycleHudReloadAction.None,
				CycleHudReloadPolicy.PlanCycleReload(230, lastReload, false, false, false));
			for (int attempt = 0; attempt < 3; attempt++)
			{
				Assert.True(CycleHudReloadPolicy.ShouldForceReload(true, false));
				Assert.True(store.SetHudVisible(true));
				CycleTaskStore reloaded = CycleTaskStore.LoadFrom(configPath);
				Assert.True(reloaded.Config.HudVisible);
				Assert.True(reloaded.Config.HudHasCustomPosition);
				Assert.Equal(0.42114535f, reloaded.Config.HudXRatio, 4);
				Assert.Equal(0.9810703f, reloaded.Config.HudYRatio, 4);
				float capsuleW = CycleCountdownHudLayout.CapsuleSize(1280f).Width;
				float capsuleH = CycleCountdownHudLayout.CapsuleStackHeight(1);
				CycleHudPoint point = CycleCountdownRuntimeSafety.ResolveCapsulePosition(
					1280f, 720f, capsuleW, capsuleH, reloaded.Config.HudHasCustomPosition,
					reloaded.Config.HudXRatio, reloaded.Config.HudYRatio, 8f, 720f - 84f - capsuleH);
				Assert.Equal(string.Empty, CycleHudReloadPolicy.DescribeHealthIssue(
					HealthyHudGeometry(1280f, 720f, capsuleW, capsuleH, point)));
			}
		}

		private static CycleHudHealthSnapshot HealthyHudGeometry(float canvasW, float canvasH,
			float capsuleW, float capsuleH, CycleHudPoint point)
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
				CapsuleWidth = capsuleW,
				CapsuleHeight = capsuleH,
				RootScaleX = 1f,
				RootScaleY = 1f,
				RootScaleZ = 1f,
				CapsuleScaleX = 1f,
				CapsuleScaleY = 1f,
				CapsuleScaleZ = 1f,
				GeometryAvailable = true,
				CanvasWidth = canvasW,
				CanvasHeight = canvasH,
				AnchoredX = point.X,
				AnchoredY = point.Y
			};
		}

		private static void AssertHudRowsUsable(List<CycleHudRow> rows)
		{
			Assert.NotNull(rows);
			Assert.InRange(rows.Count, 1, CycleCountdownHudLayout.CapsuleMaxVisibleRows);
			Assert.True(CycleCountdownRuntimeSafety.IsCapsuleRowActive(0, rows.Count, CycleCountdownHudLayout.CapsuleMaxVisibleRows));
			for (int i = 0; i < CycleCountdownHudLayout.CapsuleMaxVisibleRows; i++)
				Assert.Equal(i < rows.Count, CycleCountdownRuntimeSafety.IsCapsuleRowActive(i, rows.Count, CycleCountdownHudLayout.CapsuleMaxVisibleRows));
		}
	}
}
