using System;
using System.Collections.Generic;
using System.Globalization;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownCalculatorTests
	{
		private static CycleTaskItem Task(int target, int order = 1, string id = null, string category = CycleTaskDefaults.SurvivalCategoryId, string title = "任务")
		{
			return new CycleTaskItem
			{
				Id = id ?? ("t-" + target + "-" + order),
				TargetCycle = target,
				CategoryId = category,
				Title = title,
				CreatedOrder = order
			};
		}

		private static CycleTaskConfig MultiTemplateConfig()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			config.EnabledTemplateIds.Add(CycleTaskDefaults.CompactTemplateId);
			if (!config.TemplateRuns.ContainsKey(CycleTaskDefaults.CompactTemplateId))
			{
				var run = new List<CycleTaskItem>();
				foreach (CycleTaskItem task in config.FindTemplate(CycleTaskDefaults.CompactTemplateId).Tasks)
					run.Add(task.Clone());
				config.TemplateRuns[CycleTaskDefaults.CompactTemplateId] = run;
			}
			return config;
		}

		private static CycleTaskConfig SingleTemplateConfig(params CycleTaskItem[] tasks)
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			config.ActiveTemplateId = CycleTaskDefaults.BlankTemplateId;
			config.EnabledTemplateIds = new List<string> { CycleTaskDefaults.BlankTemplateId };
			config.TemplateRuns[CycleTaskDefaults.BlankTemplateId] = new List<CycleTaskItem>(tasks);
			return config;
		}

		[Theory]
		[InlineData(0, 1)]
		[InlineData(9, 10)]
		[InlineData(99, 100)]
		public void DisplayCycleFromRaw_IsOneBased(int rawCycle, int expectedDisplayCycle)
		{
			Assert.Equal(expectedDisplayCycle, CycleTaskCalculator.DisplayCycleFromRaw(rawCycle));
		}

		[Fact]
		public void DisplayCycleFromRaw_NegativeRawClampsToOne()
		{
			Assert.Equal(1, CycleTaskCalculator.DisplayCycleFromRaw(-5));
		}

		[Fact]
		public void StandardTemplate_HasExactNodesAndCategories()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			Assert.Equal(3, config.Templates.Count);
			CycleTemplate standard = config.FindTemplate(CycleTaskDefaults.StandardTemplateId);
			Assert.NotNull(standard);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, config.ActiveTemplateId);
			Assert.Equal(new[] { 10, 30, 50, 80, 100 }, standard.Tasks.ConvertAll(t => t.TargetCycle).ToArray());
			Assert.Equal(new[] { "survival", "energy", "thermal", "energy", "exploration" }, standard.Tasks.ConvertAll(t => t.CategoryId).ToArray());
			Assert.Equal(5, config.ActiveTasks.Count);
			Assert.Contains(config.Categories, c => c.Label == "生存基建" && c.BuiltIn);
			Assert.Contains(config.Categories, c => c.Label == "能源工业" && c.BuiltIn);
			Assert.Contains(config.Categories, c => c.Label == "隔热控温" && c.BuiltIn);
			Assert.Contains(config.Categories, c => c.Label == "探索火箭" && c.BuiltIn);
			Assert.Contains(config.Categories, c => c.Label == "自定义" && c.BuiltIn);
		}

		[Fact]
		public void CompactAndBlankTemplates_MatchSpec()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTemplate compact = config.FindTemplate(CycleTaskDefaults.CompactTemplateId);
			CycleTemplate blank = config.FindTemplate(CycleTaskDefaults.BlankTemplateId);
			Assert.NotNull(compact);
			Assert.NotNull(blank);
			Assert.Equal(new[] { 15, 35, 60, 90 }, compact.Tasks.ConvertAll(t => t.TargetCycle).ToArray());
			Assert.All(compact.Tasks, t => Assert.False(string.IsNullOrWhiteSpace(t.Title)));
			Assert.All(compact.Tasks, t => Assert.NotEqual(string.Empty, t.CategoryId));
			Assert.Empty(blank.Tasks);
		}

		[Fact]
		public void StandardSpans_UseGreatestStrictlySmallerPredecessor()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 1);
			Assert.Equal(new[] { 10, 30, 50, 80, 100 }, board.Tasks.ConvertAll(t => t.TargetCycle).ToArray());
			Assert.Equal(new[] { 10, 20, 20, 30, 20 }, board.Tasks.ConvertAll(t => t.Span).ToArray());
			Assert.Equal(new[] { 0, 10, 30, 50, 80 }, board.Tasks.ConvertAll(t => t.SpanStartCycle).ToArray());
		}

		[Fact]
		public void SameCycleTasks_NeverDivideByZero_AndKeepStableCreatedOrder()
		{
			var tasks = new List<CycleTaskItem>
			{
				Task(30, 3, "b"),
				Task(30, 2, "a"),
				Task(10, 1, "p")
			};
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(tasks, 30);
			Assert.Equal(new[] { "p", "a", "b" }, board.Tasks.ConvertAll(t => t.Task.Id).ToArray());
			for (int i = 1; i < board.Tasks.Count; i++)
			{
				Assert.Equal(10, board.Tasks[i].SpanStartCycle);
				Assert.Equal(20, board.Tasks[i].Span);
				Assert.False(float.IsNaN(board.Tasks[i].Ratio));
				Assert.False(float.IsInfinity(board.Tasks[i].Ratio));
			}
			Assert.Equal(0, board.Tasks[1].Ratio);
			Assert.Equal(0, board.Tasks[2].Ratio);
			Assert.True(board.Tasks[0].IsNearestPending);
			Assert.False(board.Tasks[1].IsNearestPending);
			Assert.False(board.Tasks[2].IsNearestPending);
		}

		[Fact]
		public void FirstTaskSpan_FallsBackToZero_AndMinimumSpanIsOne()
		{
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(new[] { Task(1, 1, "only") }, 1);
			Assert.Equal(0, board.Tasks[0].SpanStartCycle);
			Assert.Equal(1, board.Tasks[0].Span);
			Assert.Equal(0f, board.Tasks[0].Ratio);
		}

		[Fact]
		public void TenAndThirtyCycles_UseDifferentProportionalSpansAtSameCycle()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			Assert.Equal(10, config.ActiveTasks[0].TargetCycle);
			Assert.Equal(30, config.ActiveTasks[1].TargetCycle);
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 6);
			CycleTaskDisplay ten = board.Tasks[0];
			CycleTaskDisplay thirty = board.Tasks[1];
			Assert.Equal(10, ten.Span);
			Assert.Equal(20, thirty.Span);
			Assert.Equal(0.4f, ten.Ratio, 3);
			Assert.Equal(1.0f, thirty.Ratio, 3);
			Assert.Equal(CycleColorZone.Warning, ten.Zone);
			Assert.Equal(CycleColorZone.Safe, thirty.Zone);
			Assert.NotEqual(ten.Color, thirty.Color);
		}

		[Fact]
		public void Timing_AwaitingCountdown_UsesTargetMinusDisplayCycle()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			Assert.Equal(6, board.NearestPending.Remaining);
			Assert.Equal(0.6f, board.NearestPending.Ratio, 3);
			Assert.Equal("[生存基建] 剩 6 周期 · 基础厕所水泵与食物稳定", CycleTaskCalculator.BuildCapsuleText(config, board));
		}

		[Fact]
		public void RatioBoundaries_MapToExactZonesAndAnchorColors()
		{
			Assert.Equal(CycleColorZone.Urgent, CycleTaskCalculator.ZoneForRatio(0f));
			Assert.Equal(CycleColorZone.Urgent, CycleTaskCalculator.ZoneForRatio(0.2f));
			Assert.Equal(CycleColorZone.Warning, CycleTaskCalculator.ZoneForRatio(0.2001f));
			Assert.Equal(CycleColorZone.Warning, CycleTaskCalculator.ZoneForRatio(0.5f));
			Assert.Equal(CycleColorZone.Safe, CycleTaskCalculator.ZoneForRatio(0.5001f));
			Assert.Equal(CycleColorZone.Safe, CycleTaskCalculator.ZoneForRatio(1f));
			Assert.Equal(CycleColorZone.Urgent, CycleTaskCalculator.ZoneForRatio(-2f));
			Assert.Equal(CycleColorZone.Safe, CycleTaskCalculator.ZoneForRatio(5f));
			Assert.True(CycleTaskCalculator.ColorForRatio(0f, false).Equals(CycleTaskCalculator.OverdueRed));
			Assert.True(CycleTaskCalculator.ColorForRatio(0.2f, false).Equals(CycleTaskCalculator.UrgentDeepOrange));
			Assert.True(CycleTaskCalculator.ColorForRatio(0.5f, false).Equals(CycleTaskCalculator.WarningAmber));
			Assert.True(CycleTaskCalculator.ColorForRatio(1f, false).Equals(CycleTaskCalculator.SafeTeal));
		}

		[Fact]
		public void ColorInterpolation_IsContinuousAcrossZoneBoundaries()
		{
			float eps = 0.0002f;
			AssertClose(CycleTaskCalculator.ColorForRatio(0.1f, false),
				CycleRgb.Lerp(CycleTaskCalculator.OverdueRed, CycleTaskCalculator.UrgentDeepOrange, 0.5f));
			AssertClose(CycleTaskCalculator.ColorForRatio(0.35f, false),
				CycleRgb.Lerp(CycleTaskCalculator.UrgentDeepOrange, CycleTaskCalculator.WarningAmber, 0.5f));
			AssertClose(CycleTaskCalculator.ColorForRatio(0.75f, false),
				CycleRgb.Lerp(CycleTaskCalculator.WarningAmber, CycleTaskCalculator.SafeTeal, 0.5f));
			AssertClose(CycleTaskCalculator.ColorForRatio(0.2f - eps, false), CycleTaskCalculator.ColorForRatio(0.2f + eps, false), 0.01f);
			AssertClose(CycleTaskCalculator.ColorForRatio(0.5f - eps, false), CycleTaskCalculator.ColorForRatio(0.5f + eps, false), 0.01f);
			AssertClose(CycleTaskCalculator.ColorForRatio(1f - eps, false), CycleTaskCalculator.ColorForRatio(1f, false), 0.01f);
		}

		[Fact]
		public void ColorProgression_IsMonotonicTowardSafeTeal()
		{
			float[] ratios = { 0.01f, 0.1f, 0.2f, 0.35f, 0.5f, 0.65f, 0.8f, 0.95f, 1f };
			CycleRgb teal = CycleTaskCalculator.SafeTeal;
			float previous = float.MaxValue;
			foreach (float ratio in ratios)
			{
				CycleRgb color = CycleTaskCalculator.ColorForRatio(ratio, false);
				float dr = color.R - teal.R;
				float dg = color.G - teal.G;
				float db = color.B - teal.B;
				float distance = (float)Math.Sqrt(dr * dr + dg * dg + db * db);
				Assert.True(distance < previous, "distance to teal should shrink at ratio " + ratio);
				previous = distance;
			}
			Assert.True(CycleTaskCalculator.ColorForRatio(0.1f, false).Equals(CycleTaskCalculator.ColorForRatio(0.1f, false)));
			Assert.False(CycleTaskCalculator.ColorForRatio(0.1f, false).Equals(CycleTaskCalculator.ColorForRatio(0.4f, false)));
		}

		[Fact]
		public void Overdue_IsDetectedAtZeroRemaining_AndUsesRedFlash()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 10);
			CycleTaskDisplay nearest = board.NearestPending;
			Assert.True(board.HasOverduePending);
			Assert.Equal(1, board.OverdueCount);
			Assert.True(nearest.IsOverdue);
			Assert.Equal(0, nearest.Remaining);
			Assert.Equal(0f, nearest.Ratio);
			Assert.Equal(CycleColorZone.Overdue, nearest.Zone);
			Assert.True(nearest.Color.Equals(CycleTaskCalculator.OverdueRed));
			Assert.Equal("已到期 · 基础厕所水泵与食物稳定", CycleTaskCalculator.BuildCapsuleText(config, board));

			CycleTaskBoard later = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 12);
			Assert.Equal(-2, later.NearestPending.Remaining);
			Assert.True(later.NearestPending.IsOverdue);
			Assert.Equal(0f, later.NearestPending.Ratio);
			Assert.True(later.NearestPending.Color.Equals(CycleTaskCalculator.OverdueRed));
		}

		[Fact]
		public void NoPendingTasks_UseSoftNeutralColorAndEmptyLabel()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			foreach (CycleTaskItem task in config.ActiveTasks)
				task.Status = CycleTaskStatus.Completed;
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 1);
			Assert.False(board.HasPending);
			Assert.Null(board.NearestPending);
			Assert.Equal(0, board.PendingCount);
			Assert.True(board.HeaderColor.Equals(CycleTaskCalculator.NeutralColor));
			Assert.True(CycleTaskCalculator.ColorForRatio(0.9f, false, false).Equals(CycleTaskCalculator.NeutralColor));
			Assert.Equal("无待办", CycleTaskCalculator.BuildCapsuleText(config, board));
		}

		[Fact]
		public void EarlyComplete_MovesNearestPendingForward_AndColorSwitches()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard before = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			CycleRgb firstColor = before.NearestPending.Color;
			Assert.Equal("std-10", before.NearestPending.Task.Id);

			config.ActiveTasks[0].Status = CycleTaskStatus.Completed;
			CycleTaskBoard afterComplete = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			Assert.Equal("std-30", afterComplete.NearestPending.Task.Id);
			Assert.Equal(4, afterComplete.PendingCount);
			Assert.Equal(CycleColorZone.Safe, afterComplete.NearestPending.Zone);
			Assert.Equal(CycleTaskCalculator.SafeTeal, afterComplete.HeaderColor);
			Assert.False(afterComplete.HeaderColor.Equals(firstColor));
			Assert.True(afterComplete.NearestPending.IsNearestPending);
			Assert.Equal(CycleTaskStatus.Completed, CycleStatusStillSame(afterComplete, "std-10"));

			config.ActiveTasks[1].Status = CycleTaskStatus.Skipped;
			CycleTaskBoard afterSkip = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			Assert.Equal("std-50", afterSkip.NearestPending.Task.Id);
			Assert.Equal(3, afterSkip.PendingCount);
			Assert.Equal(CycleTaskStatus.Skipped, CycleStatusStillSame(afterSkip, "std-30"));

			config.ActiveTasks[0].Status = CycleTaskStatus.Pending;
			CycleTaskBoard afterRestore = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			Assert.Equal("std-10", afterRestore.NearestPending.Task.Id);
			Assert.Equal(4, afterRestore.PendingCount);
			Assert.True(afterRestore.HeaderColor.Equals(firstColor));
		}

		private static CycleTaskStatus CycleStatusStillSame(CycleTaskBoard board, string id)
		{
			foreach (CycleTaskDisplay display in board.Tasks)
			{
				if (display.Task.Id == id)
					return display.Task.Status;
			}
			throw new InvalidOperationException("missing " + id);
		}

		[Theory]
		[InlineData(10, 12, 17)] // overdue: max(target, current) + 5
		[InlineData(10, 10, 15)] // exactly due: max(10, 10) + 5
		[InlineData(10, 30, 35)] // deeply overdue
		[InlineData(20, 12, 25)] // not due yet: target + 5
		public void SnoozeTarget_FollowsMaxRule(int target, int current, int expected)
		{
			Assert.Equal(expected, CycleTaskCalculator.SnoozeTarget(target, current));
		}

		[Fact]
		public void SnoozeFromOverdue_ResetsFixedFiveCycleSpan_AndLeavesRedFlash()
		{
			var tasks = new List<CycleTaskItem> { Task(10, 1, "t10"), Task(30, 2, "t30") };
			CycleTaskBoard before = CycleTaskCalculator.BuildBoard(tasks, 12);
			Assert.True(before.NearestPending.IsOverdue);

			int newTarget = CycleTaskCalculator.SnoozeTarget(tasks[0].TargetCycle, 12);
			tasks[0].TargetCycle = newTarget;
			tasks[0].SpanStartCycle = newTarget - 5;
			tasks[0].Span = 5;
			tasks[0].SnoozeCount++;

			CycleTaskBoard after = CycleTaskCalculator.BuildBoard(tasks, 12);
			Assert.Equal(17, after.NearestPending.TargetCycle);
			Assert.Equal(12, after.NearestPending.SpanStartCycle);
			Assert.Equal(5, after.NearestPending.Span);
			Assert.Equal(5, after.NearestPending.Remaining);
			Assert.Equal(1f, after.NearestPending.Ratio, 3);
			Assert.True(after.NearestPending.Ratio > 0f);
			Assert.False(after.NearestPending.IsOverdue);
			Assert.False(after.HasOverduePending);
			Assert.Equal(new[] { "t10", "t30" }, after.Tasks.ConvertAll(t => t.Task.Id).ToArray());
			Assert.Equal(1, tasks[0].SnoozeCount);
			// The fixed span must not be recalculated from neighbours after sorting.
			Assert.Equal(13, after.Tasks[1].Span);
		}

		[Fact]
		public void SnoozeBeforeDue_KeepsFixedFiveCycleSpan_WhenReordered()
		{
			var tasks = new List<CycleTaskItem> { Task(20, 1, "t20"), Task(30, 2, "t30") };
			const int current = 12;
			int newTarget = CycleTaskCalculator.SnoozeTarget(tasks[0].TargetCycle, current);
			tasks[0].TargetCycle = newTarget;
			tasks[0].SpanStartCycle = newTarget - 5;
			tasks[0].Span = 5;
			tasks[0].SnoozeCount++;

			// Add a closer predecessor so the normal span formula would differ if applied.
			tasks.Add(Task(23, 3, "t23"));
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(tasks, 22);
			CycleTaskDisplay snoozed = board.Tasks.Find(d => d.Task.Id == "t20");
			Assert.Equal(new[] { "t23", "t20", "t30" }, board.Tasks.ConvertAll(t => t.Task.Id).ToArray());
			Assert.Equal(25, snoozed.TargetCycle);
			Assert.Equal(20, snoozed.SpanStartCycle);
			Assert.Equal(5, snoozed.Span);
			Assert.Equal(3, snoozed.Remaining);
			Assert.Equal(0.6f, snoozed.Ratio, 3);
			Assert.Equal(CycleColorZone.Safe, snoozed.Zone);
			Assert.Equal(1, tasks[0].SnoozeCount);
			Assert.Equal(23, board.Tasks[0].Span);
			Assert.Equal(5, board.Tasks[2].Span);
		}

		[Fact]
		public void SnoozedTask_TurnsUrgentThenOverdueAtItsNewTarget()
		{
			var tasks = new List<CycleTaskItem>();
			CycleTaskItem task = Task(10, 1, "t10");
			task.TargetCycle = 17;
			task.SpanStartCycle = 12;
			task.Span = 5;
			task.SnoozeCount = 1;
			tasks.Add(task);

			Assert.Equal(CycleColorZone.Safe, CycleTaskCalculator.BuildBoard(tasks, 14).NearestPending.Zone);
			CycleTaskDisplay urgent = CycleTaskCalculator.BuildBoard(tasks, 16).NearestPending;
			Assert.Equal(0.2f, urgent.Ratio, 3);
			Assert.Equal(CycleColorZone.Urgent, urgent.Zone);
			CycleTaskDisplay overdue = CycleTaskCalculator.BuildBoard(tasks, 17).NearestPending;
			Assert.True(overdue.IsOverdue);
			Assert.Equal(CycleColorZone.Overdue, overdue.Zone);
		}

		[Fact]
		public void OverduePulse_IsSmooth_AndDrivenOnlyByUnscaledTime()
		{
			double period = CycleTaskCalculator.OverduePulsePeriodSeconds;
			Assert.Equal(0.0, CycleTaskCalculator.OverduePulse01(0.0), 5);
			Assert.Equal(1.0, CycleTaskCalculator.OverduePulse01(period * 0.5), 5);
			Assert.Equal(0.0, CycleTaskCalculator.OverduePulse01(period), 5);
			Assert.Equal(1.0, CycleTaskCalculator.OverduePulse01(period * 2.5), 5);
			double quarter = CycleTaskCalculator.OverduePulse01(period * 0.25);
			double threeQuarter = CycleTaskCalculator.OverduePulse01(period * 0.75);
			Assert.InRange(quarter, 0.4, 0.6);
			Assert.Equal(quarter, threeQuarter, 5);
			Assert.Equal(0.0, CycleTaskCalculator.OverduePulse01(double.NaN), 5);

			CycleRgb start = CycleTaskCalculator.OverduePulseColor(0.0);
			CycleRgb peak = CycleTaskCalculator.OverduePulseColor(period * 0.5);
			Assert.True(start.Equals(CycleTaskCalculator.OverdueRed));
			Assert.True(peak.Equals(CycleTaskCalculator.OverdueFlashBright));
			Assert.False(start.Equals(peak));
		}

		[Fact]
		public void HoverStateMachine_StaysOpenWhileInsideBridge_AndClosesAfterHalfSecondAway()
		{
			var machine = new HoverCloseStateMachine();
			Assert.Equal(0.5f, CycleTaskCalculator.HoverCloseDelaySeconds, 4);
			Assert.Equal(0.5f, machine.CloseDelaySeconds, 4);
			Assert.True(machine.Enter());
			Assert.False(machine.Enter());
			Assert.True(machine.IsOpen);

			// Capsule -> bridge -> dropdown is the caller's union (insideAnyRegion = true).
			Assert.False(machine.Tick(true, 0.5f));
			Assert.True(machine.IsOpen);
			Assert.Equal(0f, machine.ElapsedAway);

			Assert.False(machine.Tick(false, 0.49f));
			Assert.True(machine.IsClosePending);
			Assert.Equal(0.49f, machine.ElapsedAway, 4);
			Assert.Equal(0.01f, machine.RemainingDelay, 4);

			// Returning to the bridge within the 0.5s window cancels the close timer.
			Assert.False(machine.Tick(true, 0.1f));
			Assert.True(machine.IsOpen);
			Assert.False(machine.IsClosePending);
			Assert.Equal(0f, machine.ElapsedAway);
			Assert.Equal(0.5f, machine.RemainingDelay, 4);

			Assert.False(machine.Tick(false, 0.49f));
			Assert.True(machine.IsOpen);
			Assert.True(machine.Tick(false, 0.01f));
			Assert.False(machine.IsOpen);
			// Further frames after close do not re-trigger the close transition.
			Assert.False(machine.Tick(false, 5f));
			Assert.Equal(0f, machine.ElapsedAway);
		}

		[Fact]
		public void HoverStateMachine_AccumulatesCallerUnscaledDeltaEvenWhenPaused()
		{
			var machine = new HoverCloseStateMachine();
			machine.Enter();
			// Caller supplies Time.unscaledDeltaTime, which keeps flowing at timeScale 0.
			float[] unscaledDeltas = { 0.2f, 0.2f, 0.1f };
			bool closed = false;
			foreach (float delta in unscaledDeltas)
				closed |= machine.Tick(false, delta);
			Assert.True(closed);
			Assert.False(machine.IsOpen);

			machine.Enter();
			Assert.False(machine.Tick(false, 0.4f));
			Assert.True(machine.Tick(false, 0.1f));
			Assert.False(machine.IsOpen);

			machine.Enter();
			machine.ForceClose();
			Assert.False(machine.IsOpen);
			Assert.False(machine.IsClosePending);
			Assert.Equal(0f, machine.ElapsedAway);
		}

		[Fact]
		public void HoverStateMachine_IgnoresNonPositiveOrInvalidDeltas()
		{
			var machine = new HoverCloseStateMachine();
			machine.Enter();
			Assert.False(machine.Tick(false, 0f));
			Assert.False(machine.Tick(false, -1f));
			Assert.False(machine.Tick(false, float.NaN));
			Assert.Equal(0f, machine.ElapsedAway);
			Assert.True(machine.IsOpen);
		}

		[Fact]
		public void CompactCapsuleAndDropdownLabels_ReflectCountdownAndNearestTask()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			CycleTaskBoard pending = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 4);
			Assert.Equal("剩 6 周期", CycleTaskCalculator.BuildCapsuleCountdownText(pending));
			Assert.Equal(pending.NearestPending.Task.Title, CycleTaskCalculator.BuildCapsuleTitle(pending));
			Assert.Equal("剩 6 周期", CycleTaskCalculator.BuildDropdownCountdownText(pending.NearestPending));

			CycleTaskBoard overdue = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 10);
			Assert.Equal("到期 0", CycleTaskCalculator.BuildCapsuleCountdownText(overdue));
			Assert.Equal("到期 0", CycleTaskCalculator.BuildDropdownCountdownText(overdue.NearestPending));

			foreach (CycleTaskItem task in config.ActiveTasks)
				task.Status = CycleTaskStatus.Completed;
			CycleTaskBoard done = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 1);
			Assert.Equal("空闲", CycleTaskCalculator.BuildCapsuleCountdownText(done));
			Assert.Equal("无待办", CycleTaskCalculator.BuildCapsuleTitle(done));
			Assert.Equal("已完成", CycleTaskCalculator.BuildDropdownCountdownText(done.Tasks[0]));

			config.ActiveTasks[0].Status = CycleTaskStatus.Skipped;
			CycleTaskBoard skipped = CycleTaskCalculator.BuildBoard(config.ActiveTasks, 1);
			Assert.Equal("已跳过", CycleTaskCalculator.BuildDropdownCountdownText(skipped.Tasks[0]));
			Assert.Equal("—", CycleTaskCalculator.BuildDropdownCountdownText(null));
		}

		[Fact]
		public void CompletedRecapCopy_ShowsActualOriginalAndSnoozeCount_WithLegacyFallback()
		{
			var snoozed = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 135,
				SpanStartCycle = 130,
				Span = 5,
				SnoozeCount = 2,
				CompletedAtCycle = 138
			};
			Assert.Equal("已完成 · 实际第138周期（原定130 / 延期2次）", CycleTaskCalculator.BuildCompletedSummary(snoozed));
			Assert.Equal("第138完 · 延2次", CycleTaskCalculator.BuildCompletedCompactSummary(snoozed));

			var onTime = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 130,
				CompletedAtCycle = 128
			};
			Assert.Equal("已完成 · 实际第128周期（原定130）", CycleTaskCalculator.BuildCompletedSummary(onTime));
			Assert.Equal("第128周期完", CycleTaskCalculator.BuildCompletedCompactSummary(onTime));

			var legacySnoozed = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 130,
				TargetCycle = 135,
				SnoozeCount = 2
			};
			Assert.Equal("已完成（延期2次）", CycleTaskCalculator.BuildCompletedSummary(legacySnoozed));
			Assert.Equal("已完成 · 延2次", CycleTaskCalculator.BuildCompletedCompactSummary(legacySnoozed));

			var legacy = new CycleTaskItem
			{
				Status = CycleTaskStatus.Completed,
				OriginalTargetCycle = 35,
				TargetCycle = 35
			};
			Assert.Equal("已完成", CycleTaskCalculator.BuildCompletedSummary(legacy));
			Assert.Equal("已完成", CycleTaskCalculator.BuildCompletedCompactSummary(legacy));
			Assert.Equal("已完成", CycleTaskCalculator.BuildCompletedCompactSummary(
				new CycleTaskItem { Status = CycleTaskStatus.Skipped }));
		}

		[Fact]
		public void EnabledTemplateBoards_KeepIndependentSpansColorsAndOverduePulses()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			List<CycleTemplateBoard> boards = CycleTaskCalculator.BuildEnabledTemplateBoards(config, 6);
			Assert.Equal(2, boards.Count);
			CycleTemplateBoard standard = boards[0];
			CycleTemplateBoard compact = boards[1];
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, standard.TemplateId);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, compact.TemplateId);
			Assert.Equal(0, standard.EnabledOrder);
			Assert.Equal(1, compact.EnabledOrder);
			Assert.Equal(10, standard.Board.Tasks[0].Span);
			Assert.Equal(0, standard.Board.Tasks[0].SpanStartCycle);
			Assert.Equal(15, compact.Board.Tasks[0].Span);
			Assert.Equal(0, compact.Board.Tasks[0].SpanStartCycle);
			Assert.Equal(0.4f, standard.Board.NearestPending.Ratio, 3);
			Assert.Equal(0.6f, compact.Board.NearestPending.Ratio, 3);
			Assert.NotEqual(standard.Board.NearestPending.Color, compact.Board.NearestPending.Color);

			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 10);
			Assert.Equal(3, rows.Count);
			Assert.Equal(new[] { 0, 5, 20 }, rows.ConvertAll(row => row.Remaining).ToArray());
			CycleHudRow overdueRow = rows[0];
			CycleHudRow normalRow = rows[1];
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, overdueRow.TemplateId);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, normalRow.TemplateId);
			Assert.Equal(10, overdueRow.Display.TargetCycle);
			Assert.Equal(15, normalRow.Display.TargetCycle);
			Assert.True(overdueRow.IsOverdue);
			Assert.False(normalRow.IsOverdue);
			double halfPeriod = CycleTaskCalculator.OverduePulsePeriodSeconds * 0.5;
			Assert.Equal(CycleTaskCalculator.OverdueRed,
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRow, 0.0));
			Assert.Equal(CycleTaskCalculator.OverdueFlashBright,
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRow, halfPeriod));
			Assert.NotEqual(
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRow, 0.0),
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRow, halfPeriod));
			CycleRgb normalAtStart = CycleCountdownHudPalette.CapsuleRowBackground(normalRow, 0.0);
			CycleRgb normalAtHalf = CycleCountdownHudPalette.CapsuleRowBackground(normalRow, halfPeriod);
			Assert.Equal(normalRow.Display.Color, normalAtStart);
			Assert.Equal(normalAtStart, normalAtHalf);
		}

		[Fact]
		public void HudRows_SortByUrgency_WithStableEnabledAndCreatedOrder_AndSinglePlaceholderWhenIdle()
		{
			CycleTaskConfig tied = MultiTemplateConfig();
			tied.FindRun(CycleTaskDefaults.CompactTemplateId)[0].TargetCycle = 10;
			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(tied, 1);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, rows[0].TemplateId);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, rows[1].TemplateId);
			Assert.Equal(9, rows[0].Remaining);
			Assert.Equal(9, rows[1].Remaining);

			var reversed = new List<string> { CycleTaskDefaults.CompactTemplateId, CycleTaskDefaults.StandardTemplateId };
			tied.EnabledTemplateIds = reversed;
			List<CycleHudRow> reversedRows = CycleTaskCalculator.BuildHudRows(tied, 1);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, reversedRows[0].TemplateId);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, reversedRows[1].TemplateId);

			CycleTaskConfig remaining = MultiTemplateConfig();
			remaining.FindRun(CycleTaskDefaults.CompactTemplateId)[0].TargetCycle = 5;
			List<CycleHudRow> remainingRows = CycleTaskCalculator.BuildHudRows(remaining, 6);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, remainingRows[0].TemplateId);
			Assert.Equal(-1, remainingRows[0].Remaining);
			Assert.True(remainingRows[0].IsOverdue);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, remainingRows[1].TemplateId);
			Assert.Equal(4, remainingRows[1].Remaining);

			CycleTaskConfig placeholder = MultiTemplateConfig();
			foreach (CycleTaskItem task in placeholder.FindRun(CycleTaskDefaults.StandardTemplateId))
				task.Status = CycleTaskStatus.Completed;
			List<CycleHudRow> partialRows = CycleTaskCalculator.BuildHudRows(placeholder, 6);
			Assert.Single(partialRows);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, partialRows[0].TemplateId);
			Assert.Equal(15, partialRows[0].Display.TargetCycle);
			Assert.Equal(9, partialRows[0].Remaining);
			Assert.False(partialRows[0].IsPlaceholder);

			foreach (CycleTaskItem task in placeholder.FindRun(CycleTaskDefaults.CompactTemplateId))
				task.Status = CycleTaskStatus.Completed;
			List<CycleHudRow> placeholderRows = CycleTaskCalculator.BuildHudRows(placeholder, 6);
			Assert.Single(placeholderRows);
			Assert.True(placeholderRows[0].IsPlaceholder);
			Assert.False(placeholderRows[0].HasPending);
			Assert.Null(placeholderRows[0].Display);
			Assert.Equal("无待办", CycleTaskCalculator.BuildHudRowTitle(placeholderRows[0], 2));
			Assert.Equal("空闲", CycleTaskCalculator.BuildHudRowCountdownText(placeholderRows[0]));
			Assert.Equal("—", placeholderRows[0].LeftColumnText);
		}

		[Fact]
		public void HudRows_ShowAtMostFivePendingTasks_AndAllEnabledBoardsRemainAvailable()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			for (int i = 0; i < 4; i++)
			{
				string id = "extra-" + i;
				string title = "附加任务" + i;
				CycleTaskItem templateTask = Task(25, 1, id + "-t", CycleTaskDefaults.SurvivalCategoryId, title);
				config.Templates.Add(new CycleTemplate
				{
					Id = id,
					Name = "附加" + i + "任务",
					Tasks = new List<CycleTaskItem> { templateTask }
				});
				config.TemplateRuns[id] = new List<CycleTaskItem> { templateTask.Clone() };
				config.EnabledTemplateIds.Add(id);
			}
			Assert.Equal(6, CycleTaskCalculator.BuildEnabledTemplateBoards(config, 1).Count);
			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 10);
			Assert.Equal(5, rows.Count);
			Assert.Equal(5, CycleCountdownHudLayout.CapsuleMaxVisibleRows);
			for (int i = 0; i < rows.Count; i++)
				Assert.Equal(i, rows[i].RowIndex);
			Assert.Equal(2, CycleTaskCalculator.BuildHudRows(config, 10, 2).Count);
		}

		[Fact]
		public void SingleTemplate_TwoPendingTasks_RenderTwoStackedRows()
		{
			CycleTaskConfig config = SingleTemplateConfig(
				Task(85, 13, "task-7", CycleTaskDefaults.EnergyCategoryId, "主星任务"),
				Task(85, 14, "task-8", CycleTaskDefaults.SurvivalCategoryId, "副星任务"));
			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 80);
			Assert.Equal(2, rows.Count);
			Assert.Equal("task-7", rows[0].TaskId);
			Assert.Equal("task-8", rows[1].TaskId);
			Assert.Equal(0, rows[0].RowIndex);
			Assert.Equal(1, rows[1].RowIndex);
			Assert.Equal("能源工业", rows[0].LeftColumnText);
			Assert.Equal("生存基建", rows[1].LeftColumnText);
			Assert.Equal("剩 5 周期", CycleTaskCalculator.BuildHudRowCountdownText(rows[0]));
			Assert.Equal("剩 5 周期", CycleTaskCalculator.BuildHudRowCountdownText(rows[1]));
			Assert.Equal(rows[0].Display.Color, CycleCountdownHudPalette.CapsuleRowBackground(rows[0], 0.0));
			Assert.Equal(rows[1].Display.Color, CycleCountdownHudPalette.CapsuleRowBackground(rows[1], 0.0));
			Assert.Equal(55f, CycleCountdownHudLayout.CapsuleStackHeight(2), 3);
			Assert.Equal(0f, CycleCountdownHudLayout.CapsuleRowTopOffset(rows[0].RowIndex), 3);
			Assert.Equal(-29f, -CycleCountdownHudLayout.CapsuleRowTopOffset(rows[1].RowIndex), 3);
		}

		[Fact]
		public void MultipleEnabledTemplates_MergePendingRowsByUrgency()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 30);
			Assert.Equal(5, rows.Count);
			Assert.Equal(new[]
			{
				CycleTaskDefaults.StandardTemplateId,
				CycleTaskDefaults.CompactTemplateId,
				CycleTaskDefaults.StandardTemplateId,
				CycleTaskDefaults.CompactTemplateId,
				CycleTaskDefaults.StandardTemplateId
			}, rows.ConvertAll(row => row.TemplateId).ToArray());
			Assert.Equal(new[] { -20, -15, 0, 5, 20 }, rows.ConvertAll(row => row.Remaining).ToArray());
			Assert.Equal("标准开荒", rows[0].LeftColumnText);
			Assert.Equal("紧凑速通", rows[1].LeftColumnText);
			Assert.Equal("标准开荒", rows[2].LeftColumnText);
		}

		[Fact]
		public void HudRows_OnlyShowPendingTasksWithin20Cycles_WhenMixedWithDistantTasks()
		{
			CycleTaskConfig config = SingleTemplateConfig(
				Task(48, 1, "rem-minus-2"),
				Task(50, 2, "rem-0"),
				Task(60, 3, "rem-10"),
				Task(70, 4, "rem-20"),
				Task(71, 5, "rem-21"),
				Task(100, 6, "rem-50"));

			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 50);
			Assert.Equal(20, CycleTaskCalculator.HudNearWindowCycles);
			Assert.Equal(new[] { "rem-minus-2", "rem-0", "rem-10", "rem-20" }, rows.ConvertAll(row => row.TaskId).ToArray());
			Assert.Equal(new[] { -2, 0, 10, 20 }, rows.ConvertAll(row => row.Remaining).ToArray());
			Assert.DoesNotContain(rows, row => row.TaskId == "rem-21" || row.TaskId == "rem-50");
		}

		[Fact]
		public void HudRows_ShowOnlyNearestPendingTask_WhenAllTasksAreBeyond20Cycles()
		{
			CycleTaskConfig config = SingleTemplateConfig(
				Task(125, 1, "rem-25", CycleTaskDefaults.SurvivalCategoryId, "最近的远期任务"),
				Task(140, 2, "rem-40", CycleTaskDefaults.EnergyCategoryId, "更远的远期任务"));

			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 100);
			Assert.Single(rows);
			Assert.Equal("rem-25", rows[0].TaskId);
			Assert.Equal(25, rows[0].Remaining);
			Assert.True(rows[0].HasPending);
			Assert.False(rows[0].IsPlaceholder);
			Assert.Equal("最近的远期任务", CycleTaskCalculator.BuildHudRowTitle(rows[0], 1));
		}

		[Fact]
		public void HudRows_TruncateToFive_WhenMoreThanFiveTasksAreWithin20Cycles()
		{
			CycleTaskConfig config = SingleTemplateConfig(
				Task(50, 1, "within-0"),
				Task(52, 2, "within-2"),
				Task(54, 3, "within-4"),
				Task(56, 4, "within-6"),
				Task(58, 5, "within-8"),
				Task(60, 6, "within-10"));

			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 50);
			Assert.Equal(5, rows.Count);
			Assert.Equal(new[] { 0, 2, 4, 6, 8 }, rows.ConvertAll(row => row.Remaining).ToArray());
			for (int i = 0; i < rows.Count; i++)
				Assert.Equal(i, rows[i].RowIndex);
		}

		[Fact]
		public void HudRows_RecomputeAfterSnoozeSkipAndComplete_ThenShowIdlePlaceholder()
		{
			CycleTaskItem energy = Task(10, 1, "task-a", CycleTaskDefaults.EnergyCategoryId, "能源任务");
			CycleTaskItem survival = Task(12, 2, "task-b", CycleTaskDefaults.SurvivalCategoryId, "生存任务");
			CycleTaskItem thermal = Task(14, 3, "task-c", CycleTaskDefaults.ThermalCategoryId, "控温任务");
			CycleTaskConfig config = SingleTemplateConfig(energy, survival, thermal);

			List<CycleHudRow> overdueRows = CycleTaskCalculator.BuildHudRows(config, 11);
			Assert.Equal(new[] { "task-a", "task-b", "task-c" }, overdueRows.ConvertAll(row => row.TaskId).ToArray());
			Assert.True(overdueRows[0].IsOverdue);
			Assert.Equal(CycleTaskCalculator.OverdueRed,
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRows[0], 0.0));
			Assert.Equal(overdueRows[1].Display.Color,
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRows[1], 0.0));
			Assert.NotEqual(CycleTaskCalculator.OverdueRed,
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRows[1], 0.0));
			Assert.NotEqual(
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRows[1], 0.0),
				CycleCountdownHudPalette.CapsuleRowBackground(overdueRows[2], 0.0));

			energy.TargetCycle = CycleTaskCalculator.SnoozeTarget(energy.TargetCycle, 11);
			energy.SpanStartCycle = energy.TargetCycle - CycleTaskCalculator.SnoozeStep;
			energy.Span = CycleTaskCalculator.SnoozeStep;
			energy.SnoozeCount++;
			List<CycleHudRow> snoozedRows = CycleTaskCalculator.BuildHudRows(config, 11);
			Assert.Equal(16, energy.TargetCycle);
			Assert.Equal(new[] { "task-b", "task-c", "task-a" }, snoozedRows.ConvertAll(row => row.TaskId).ToArray());
			Assert.Equal(new[] { 1, 3, 5 }, snoozedRows.ConvertAll(row => row.Remaining).ToArray());
			Assert.All(snoozedRows, row => Assert.False(row.IsOverdue));
			Assert.Equal(snoozedRows[2].Display.Color, CycleCountdownHudPalette.CapsuleRowBackground(snoozedRows[2], 0.0));

			survival.Status = CycleTaskStatus.Skipped;
			List<CycleHudRow> skippedRows = CycleTaskCalculator.BuildHudRows(config, 11);
			Assert.Equal(new[] { "task-c", "task-a" }, skippedRows.ConvertAll(row => row.TaskId).ToArray());

			foreach (CycleTaskItem task in config.TemplateRuns[CycleTaskDefaults.BlankTemplateId])
				task.Status = CycleTaskStatus.Completed;
			List<CycleHudRow> idleRows = CycleTaskCalculator.BuildHudRows(config, 11);
			Assert.Single(idleRows);
			Assert.True(idleRows[0].IsPlaceholder);
			Assert.Equal("空闲", CycleTaskCalculator.BuildHudRowCountdownText(idleRows[0]));
			Assert.Equal("无待办", CycleTaskCalculator.BuildHudRowTitle(idleRows[0], 1));
		}

		[Fact]
		public void ShortTemplateNames_AndHudAndDropdownTitlePrefixes_AreCondensedOnlyForMultipleTemplates()
		{
			Assert.Equal("主星", CycleTaskCalculator.ShortTemplateName("主星任务"));
			Assert.Equal("副星", CycleTaskCalculator.ShortTemplateName("副星任务"));
			Assert.Equal("标准开荒", CycleTaskCalculator.ShortTemplateName("标准开荒节奏"));
			Assert.Equal("超长模板", CycleTaskCalculator.ShortTemplateName("超长模板名字"));
			Assert.Equal("模板", CycleTaskCalculator.ShortTemplateName(""));

			CycleTaskConfig config = MultiTemplateConfig();
			config.FindTemplate(CycleTaskDefaults.StandardTemplateId).Name = "主星任务";
			config.FindTemplate(CycleTaskDefaults.CompactTemplateId).Name = "副星任务";
			List<CycleHudRow> rows = CycleTaskCalculator.BuildHudRows(config, 10);
			Assert.Equal("主星", rows[0].ShortName);
			Assert.Equal("副星", rows[1].ShortName);
			Assert.Equal("主星", rows[0].LeftColumnText);
			Assert.Equal("副星", rows[1].LeftColumnText);
			Assert.Equal(rows[0].Display.Task.Title, CycleTaskCalculator.BuildHudRowTitle(rows[0], 2));
			Assert.Equal(rows[1].Display.Task.Title, CycleTaskCalculator.BuildHudRowTitle(rows[1], 2));

			CycleTaskConfig single = CycleTaskDefaults.CreateDefaultConfig();
			List<CycleHudRow> singleRows = CycleTaskCalculator.BuildHudRows(single, 10);
			Assert.Equal(singleRows[0].Display.Task.Title, CycleTaskCalculator.BuildHudRowTitle(singleRows[0], 1));
			Assert.Equal("生存基建", singleRows[0].LeftColumnText);
			Assert.Equal("能源工业", singleRows[1].LeftColumnText);

			List<CycleTemplateTaskDisplay> overdue = CycleTaskCalculator.CollectOverdueTemplateTasks(config, 15);
			Assert.Equal(2, overdue.Count);
			Assert.Equal("[主星] " + overdue[0].Display.Task.Title, CycleTaskCalculator.BuildDropdownTaskTitle(overdue[0], 2));
			Assert.Equal("[副星] " + overdue[1].Display.Task.Title, CycleTaskCalculator.BuildDropdownTaskTitle(overdue[1], 2));
			Assert.Equal(overdue[0].Display.Task.Title, CycleTaskCalculator.BuildDropdownTaskTitle(overdue[0], 1));
		}

		[Fact]
		public void CollectOverdueTemplateTasks_AggregatesEnabledRunsAndExcludesHandledTasks()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			List<CycleTemplateTaskDisplay> overdue = CycleTaskCalculator.CollectOverdueTemplateTasks(config, 15);
			Assert.Equal(2, overdue.Count);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, overdue[0].TemplateId);
			Assert.Equal("标准开荒节奏", overdue[0].TemplateName);
			Assert.Equal("标准开荒", overdue[0].ShortName);
			Assert.Equal(-5, overdue[0].Display.Remaining);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, overdue[1].TemplateId);
			Assert.Equal(0, overdue[1].Display.Remaining);
			Assert.Equal(15, overdue[1].Display.TargetCycle);
			Assert.All(overdue, item => Assert.True(item.Display.IsPending && item.Display.IsOverdue));

			config.FindRun(CycleTaskDefaults.StandardTemplateId)[0].Status = CycleTaskStatus.Completed;
			List<CycleTemplateTaskDisplay> afterComplete = CycleTaskCalculator.CollectOverdueTemplateTasks(config, 15);
			Assert.Single(afterComplete);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, afterComplete[0].TemplateId);

			config.FindRun(CycleTaskDefaults.CompactTemplateId)[0].Status = CycleTaskStatus.Skipped;
			Assert.Empty(CycleTaskCalculator.CollectOverdueTemplateTasks(config, 15));
		}

		[Fact]
		public void BuildEnabledSummaryBoard_AggregatesCountsAndOverdueStateAcrossTemplates()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			CycleTaskBoard summary = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 15);
			Assert.True(summary.HasPending);
			Assert.True(summary.HasOverduePending);
			Assert.Equal(9, summary.PendingCount);
			Assert.Equal(2, summary.OverdueCount);
			Assert.Equal(9, summary.Tasks.Count);
			Assert.NotNull(summary.NearestPending);
			Assert.Equal(10, summary.NearestPending.TargetCycle);
			Assert.Equal(-5, summary.NearestPending.Remaining);
			Assert.Equal(summary.NearestPending.Color, summary.HeaderColor);

			CycleTaskConfig noEnabled = CycleTaskDefaults.CreateDefaultConfig();
			noEnabled.EnabledTemplateIds.Clear();
			CycleTaskBoard empty = CycleTaskCalculator.BuildEnabledSummaryBoard(noEnabled, 15);
			Assert.False(empty.HasPending);
			Assert.False(empty.HasOverduePending);
			Assert.Equal(0, empty.PendingCount);
			Assert.Equal(0, empty.OverdueCount);
			Assert.Null(empty.NearestPending);
			Assert.Equal(CycleTaskCalculator.NeutralColor, empty.HeaderColor);
		}

		[Theory]
		[InlineData(0, 5, "00:05")]
		[InlineData(9, 8, "09:08")]
		[InlineData(15, 30, "15:30")]
		[InlineData(23, 59, "23:59")]
		public void FormatCurrentTime24Hour_UsesFixedZeroPaddedHhMm(int hour, int minute, string expected)
		{
			DateTime localTime = new DateTime(2026, 12, 26, hour, minute, 59, DateTimeKind.Local);
			Assert.Equal(expected, CycleTaskCalculator.FormatCurrentTime24Hour(localTime));
		}

		[Fact]
		public void FormatCurrentTime24Hour_IgnoresCurrentCulture()
		{
			CultureInfo original = CultureInfo.CurrentCulture;
			try
			{
				CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
				DateTime localTime = new DateTime(2026, 12, 26, 9, 8, 0, DateTimeKind.Local);
				Assert.Equal("09:08", CycleTaskCalculator.FormatCurrentTime24Hour(localTime));
			}
			finally
			{
				CultureInfo.CurrentCulture = original;
			}
		}

		[Fact]
		public void ColorHex_RoundTrips()
		{
			CycleRgb parsed;
			Assert.True(CycleRgb.TryParseHex("#2EC4B6", out parsed));
			Assert.Equal("#2EC4B6", parsed.ToHex());
			Assert.False(CycleRgb.TryParseHex("2EC4B6", out parsed));
			Assert.False(CycleRgb.TryParseHex("#ZZZZZZ", out parsed));
			Assert.False(CycleRgb.TryParseHex(null, out parsed));
		}

		private static void AssertClose(CycleRgb expected, CycleRgb actual, float tolerance = 0.0001f)
		{
			Assert.InRange(Math.Abs(expected.R - actual.R), 0f, tolerance);
			Assert.InRange(Math.Abs(expected.G - actual.G), 0f, tolerance);
			Assert.InRange(Math.Abs(expected.B - actual.B), 0f, tolerance);
		}
	}
}
