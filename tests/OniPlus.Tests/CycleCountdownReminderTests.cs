using System.Collections.Generic;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownReminderTests
	{
		private static CycleTaskBoard Board(int displayCycle, byte firstStatus = 0)
		{
			var tasks = new List<CycleTaskItem>
			{
				new CycleTaskItem { Id = "a", TargetCycle = 10, CategoryId = "survival", Title = "A", CreatedOrder = 1, Status = (CycleTaskStatus)firstStatus },
				new CycleTaskItem { Id = "b", TargetCycle = 30, CategoryId = "energy", Title = "B", CreatedOrder = 2 }
			};
			return CycleTaskCalculator.BuildBoard(tasks, displayCycle);
		}

		private static CycleTaskConfig MultiTemplateConfig()
		{
			CycleTaskConfig config = CycleTaskDefaults.CreateDefaultConfig();
			config.EnabledTemplateIds.Add(CycleTaskDefaults.CompactTemplateId);
			var run = new List<CycleTaskItem>();
			foreach (CycleTaskItem task in config.FindTemplate(CycleTaskDefaults.CompactTemplateId).Tasks)
				run.Add(task.Clone());
			config.TemplateRuns[CycleTaskDefaults.CompactTemplateId] = run;
			return config;
		}

		[Fact]
		public void InitialCheck_OpensDecisionAndRequestsPause_WhenOverdue()
		{
			var planner = new CycleReminderPlanner();
			CycleReminderDecision decision = planner.OnCycleCheck(Board(10), 10, true);
			Assert.True(decision.FlashCapsule);
			Assert.True(decision.OpenDecision);
			Assert.True(decision.PauseGame);
			Assert.False(decision.Deferred);
		}

		[Fact]
		public void NewDayCheck_OpensDecisionOnlyOncePerCycle()
		{
			var planner = new CycleReminderPlanner();
			CycleReminderDecision first = planner.OnCycleCheck(Board(10), 10, false);
			Assert.True(first.OpenDecision);
			Assert.True(first.PauseGame);

			CycleReminderDecision duplicate = planner.OnCycleCheck(Board(10), 10, false);
			Assert.True(duplicate.FlashCapsule);
			Assert.False(duplicate.OpenDecision);
			Assert.False(duplicate.PauseGame);

			CycleReminderDecision nextCycle = planner.OnCycleCheck(Board(11), 11, false);
			Assert.True(nextCycle.OpenDecision);
		}

		[Fact]
		public void DecisionAlreadyOpen_DoesNotStackAnotherPopup()
		{
			var planner = new CycleReminderPlanner();
			planner.OnDecisionOpened();
			CycleReminderDecision decision = planner.OnCycleCheck(Board(10), 10, true);
			Assert.False(decision.OpenDecision);
			Assert.True(decision.FlashCapsule);
			Assert.False(decision.PauseGame);
			planner.OnDecisionClosed(Board(10));
			Assert.False(planner.DecisionOpen);
		}

		[Fact]
		public void SettingsOpen_DefersNewDayReminder_ThenOpensOnClose()
		{
			var planner = new CycleReminderPlanner();
			planner.SetSettingsOpen(true);
			CycleReminderDecision during = planner.OnCycleCheck(Board(10), 10, false);
			Assert.True(during.FlashCapsule);
			Assert.False(during.OpenDecision);
			Assert.False(during.PauseGame);
			Assert.True(during.Deferred);
			Assert.True(planner.HasDeferredNewDayReminder);

			CycleReminderDecision afterClose = planner.OnSettingsClosed(Board(10), 10);
			Assert.True(afterClose.FlashCapsule);
			Assert.True(afterClose.OpenDecision);
			Assert.True(afterClose.PauseGame);
			Assert.False(planner.SettingsOpen);
			Assert.False(planner.HasDeferredNewDayReminder);
		}

		[Fact]
		public void OverdueTaskAddedInSettings_OnlyFlashesAfterClose_DoesNotAutoPause()
		{
			var planner = new CycleReminderPlanner();
			planner.SetSettingsOpen(true);
			CycleReminderDecision afterClose = planner.OnSettingsClosed(Board(10), 10);
			Assert.True(afterClose.FlashCapsule);
			Assert.False(afterClose.OpenDecision);
			Assert.False(afterClose.PauseGame);
			Assert.False(planner.HasDeferredNewDayReminder);

			// Clicking the flashing capsule invokes the same cycle check for the same cycle.
			CycleReminderDecision click = planner.OnCycleCheck(Board(10), 10, false);
			Assert.True(click.OpenDecision);
			Assert.True(click.PauseGame);
		}

		[Fact]
		public void NoOverdueTasks_ClearsDeferredFlag_AndDoesNothing()
		{
			var planner = new CycleReminderPlanner();
			planner.SetSettingsOpen(true);
			planner.OnCycleCheck(Board(5), 5, false);
			CycleReminderDecision decision = planner.OnSettingsClosed(Board(5), 5);
			Assert.False(decision.FlashCapsule);
			Assert.False(decision.OpenDecision);
			Assert.False(decision.PauseGame);
			Assert.False(planner.HasDeferredNewDayReminder);
		}

		[Fact]
		public void CompletedOverdueTask_DoesNotTriggerReminder()
		{
			var planner = new CycleReminderPlanner();
			CycleReminderDecision decision = planner.OnCycleCheck(Board(10, (byte)CycleTaskStatus.Completed), 10, true);
			Assert.False(decision.FlashCapsule);
			Assert.False(decision.OpenDecision);
			Assert.False(decision.PauseGame);
		}

		[Fact]
		public void MultipleOverdueTasks_ShareOneDecision_NotAStorm()
		{
			var tasks = new List<CycleTaskItem>
			{
				new CycleTaskItem { Id = "a", TargetCycle = 10, CategoryId = "survival", Title = "A", CreatedOrder = 1 },
				new CycleTaskItem { Id = "b", TargetCycle = 10, CategoryId = "energy", Title = "B", CreatedOrder = 2 }
			};
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(tasks, 12);
			var planner = new CycleReminderPlanner();
			CycleReminderDecision decision = planner.OnCycleCheck(board, 12, false);
			Assert.True(decision.OpenDecision);
			Assert.Equal(2, board.OverdueCount);
			planner.OnDecisionOpened();
			Assert.False(planner.OnCycleCheck(board, 12, false).OpenDecision);
		}

		[Fact]
		public void MultiTemplateSummary_OpensSinglePauseDecision_AndAggregatesUntilAllHandled()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			CycleTaskBoard summary = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 15);
			Assert.True(summary.HasOverduePending);
			Assert.Equal(2, summary.OverdueCount);
			var planner = new CycleReminderPlanner();
			CycleReminderDecision opened = planner.OnCycleCheck(summary, 15, false);
			Assert.True(opened.FlashCapsule);
			Assert.True(opened.OpenDecision);
			Assert.True(opened.PauseGame);
			planner.OnDecisionOpened();
			CycleReminderDecision duplicate = planner.OnCycleCheck(summary, 15, false);
			Assert.False(duplicate.OpenDecision);
			Assert.False(duplicate.PauseGame);
			planner.OnDecisionClosed(summary);

			// Handling only the standard task still leaves the compact task overdue.
			config.FindRun(CycleTaskDefaults.StandardTemplateId)[0].Status = CycleTaskStatus.Completed;
			CycleTaskBoard oneLeft = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 16);
			Assert.True(oneLeft.HasOverduePending);
			Assert.Equal(1, oneLeft.OverdueCount);
			CycleReminderDecision reopened = planner.OnCycleCheck(oneLeft, 16, false);
			Assert.True(reopened.OpenDecision);
			Assert.True(reopened.PauseGame);

			// Handling the remaining compact task clears the reminder and never auto-resumes.
			config.FindRun(CycleTaskDefaults.CompactTemplateId)[0].Status = CycleTaskStatus.Skipped;
			CycleTaskBoard cleared = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 16);
			Assert.False(cleared.HasOverduePending);
			Assert.Equal(0, cleared.OverdueCount);
			planner.OnDecisionClosed(cleared);
			CycleReminderDecision done = planner.OnCycleCheck(cleared, 16, false);
			Assert.False(done.FlashCapsule);
			Assert.False(done.OpenDecision);
			Assert.False(done.PauseGame);
			Assert.False(planner.HasDeferredNewDayReminder);
		}

		[Fact]
		public void MultiTemplateSummary_InSettings_DefersThenOpensOnce_AndIgnoresDisabledTemplates()
		{
			CycleTaskConfig config = MultiTemplateConfig();
			CycleTaskBoard summary = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 15);
			var planner = new CycleReminderPlanner();
			planner.SetSettingsOpen(true);
			CycleReminderDecision during = planner.OnCycleCheck(summary, 15, false);
			Assert.True(during.FlashCapsule);
			Assert.False(during.OpenDecision);
			Assert.False(during.PauseGame);
			Assert.True(during.Deferred);
			Assert.True(planner.HasDeferredNewDayReminder);
			CycleReminderDecision afterClose = planner.OnSettingsClosed(summary, 15);
			Assert.True(afterClose.OpenDecision);
			Assert.True(afterClose.PauseGame);
			Assert.False(planner.SettingsOpen);
			Assert.False(planner.HasDeferredNewDayReminder);
			Assert.False(planner.OnCycleCheck(summary, 15, false).OpenDecision);

			config.EnabledTemplateIds.Remove(CycleTaskDefaults.CompactTemplateId);
			config.FindRun(CycleTaskDefaults.StandardTemplateId)[0].Status = CycleTaskStatus.Completed;
			CycleTaskBoard disabledOnly = CycleTaskCalculator.BuildEnabledSummaryBoard(config, 15);
			Assert.False(disabledOnly.HasOverduePending);
			var offPlanner = new CycleReminderPlanner();
			CycleReminderDecision off = offPlanner.OnCycleCheck(disabledOnly, 15, true);
			Assert.False(off.OpenDecision);
			Assert.False(off.PauseGame);
		}
	}
}
