using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using OniPlus.CycleCountdown;
using Xunit;

namespace OniPlus.Tests
{
	public sealed class CycleCountdownStoreTests : IDisposable
	{
		private readonly string tempRoot;
		private readonly string appRoot;
		private readonly string configPath;

		public CycleCountdownStoreTests()
		{
			tempRoot = Path.Combine(Path.GetTempPath(), "oniplus-cycle-tests-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(tempRoot);
			appRoot = Path.Combine(tempRoot, "AppRoot");
			configPath = CycleTaskStore.ResolveConfigPath(() => appRoot);
		}

		public void Dispose()
		{
			try { Directory.Delete(tempRoot, true); } catch { }
		}

		[Fact]
		public void ResolveConfigPath_IsAppRootOniPlusPrivateAndSaveIndependent()
		{
			Assert.Equal(Path.Combine(appRoot, "OniPlus", "cycle-tasks.json"), configPath);
			string otherRoot = Path.Combine(tempRoot, "OtherAppRoot");
			string otherPath = CycleTaskStore.ResolveConfigPath(() => otherRoot);
			Assert.NotEqual(configPath, otherPath);
			Assert.DoesNotContain("save", configPath, StringComparison.OrdinalIgnoreCase);

			CycleTaskStore first = CycleTaskStore.Load(() => appRoot);
			Assert.True(first.AddTask(12, CycleTaskDefaults.SurvivalCategoryId, "仅属于 AppRoot A", ""));
			Assert.True(first.Save());
			string saveA = File.ReadAllText(configPath);

			CycleTaskStore second = CycleTaskStore.Load(() => otherRoot);
			Assert.Equal(5, second.Config.ActiveTasks.Count);
			Assert.True(second.Save());
			Assert.True(File.Exists(otherPath));
			Assert.DoesNotContain("仅属于 AppRoot A", File.ReadAllText(otherPath), StringComparison.Ordinal);

			Assert.True(second.AddTask(13, CycleTaskDefaults.SurvivalCategoryId, "仅属于 AppRoot B", ""));
			Assert.True(second.Save());
			Assert.DoesNotContain("仅属于 AppRoot B", File.ReadAllText(configPath), StringComparison.Ordinal);
			Assert.Equal(saveA, File.ReadAllText(configPath));
			Assert.Contains("AppRoot", Path.GetDirectoryName(configPath), StringComparison.Ordinal);
		}

		[Fact]
		public void ResolveConfigPath_HandlesNullAndThrowingProviderSafely()
		{
			Assert.Equal(string.Empty, CycleTaskStore.ResolveConfigPath(() => throw new InvalidOperationException("no root")));
			CycleTaskStore store = CycleTaskStore.LoadFrom(string.Empty);
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.False(store.Save());
			Assert.False(store.LastSaveSucceeded);
			Assert.NotEqual(string.Empty, store.LastError);
		}

		[Fact]
		public void SaveAndLoad_RoundTripsTemplatesCategoriesTasksStatusesAndHud()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.LoadedFromCorruptBackup == false);
			Assert.True(store.AddCustomCategory("核能专项", "#F472B6", out string customId));
			Assert.Equal("#F472B6", store.Config.FindCategory(customId).ColorHex);
			Assert.False(store.Config.FindCategory(customId).BuiltIn);

			Assert.True(store.AddTask(25, customId, "新建自定义任务", "备注内容"));
			CycleTaskItem added = store.Config.ActiveTasks.Find(t => t.Title == "新建自定义任务");
			Assert.NotNull(added);
			Assert.True(added.CreatedOrder > 5);
			Assert.Equal(6, added.CreatedOrder);

			Assert.True(store.MarkCompleted(store.Config.ActiveTasks[0].Id));
			Assert.True(store.MarkSkipped(store.Config.ActiveTasks[1].Id));
			Assert.True(store.SnoozeTask(store.Config.ActiveTasks[2].Id, 12));
			Assert.True(store.SetHudVisible(false));
			Assert.True(store.SetHudPosition(0.25f, 0.75f));
			Assert.True(store.LastSaveSucceeded);
			Assert.True(File.Exists(configPath));
			Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(configPath), "*.tmp-*"));

			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.False(loaded.LoadedFromCorruptBackup);
			Assert.Equal(store.Config.ActiveTemplateId, loaded.Config.ActiveTemplateId);
			Assert.Equal(store.Config.NextCreatedOrder, loaded.Config.NextCreatedOrder);
			Assert.False(loaded.Config.HudVisible);
			Assert.True(loaded.Config.HudHasCustomPosition);
			Assert.Equal(0.25f, loaded.Config.HudXRatio, 4);
			Assert.Equal(0.75f, loaded.Config.HudYRatio, 4);
			Assert.Equal(3, loaded.Config.Templates.Count);
			Assert.Equal(6, loaded.Config.Categories.Count);
			CycleCategory loadedCategory = loaded.Config.FindCategory(customId);
			Assert.NotNull(loadedCategory);
			Assert.Equal("核能专项", loadedCategory.Label);
			Assert.Equal("#F472B6", loadedCategory.ColorHex);
			Assert.False(loadedCategory.BuiltIn);

			Assert.Equal(6, loaded.Config.ActiveTasks.Count);
			Assert.Equal(CycleTaskStatus.Completed, loaded.Config.ActiveTasks[0].Status);
			Assert.Equal(CycleTaskStatus.Skipped, loaded.Config.ActiveTasks[1].Status);
			CycleTaskItem snoozed = loaded.Config.ActiveTasks[2];
			Assert.Equal(55, snoozed.TargetCycle);
			Assert.Equal(50, snoozed.SpanStartCycle);
			Assert.Equal(5, snoozed.Span);
			Assert.Equal(1, snoozed.SnoozeCount);
			CycleTaskItem loadedAdded = loaded.Config.ActiveTasks[5];
			Assert.Equal(25, loadedAdded.TargetCycle);
			Assert.Equal(customId, loadedAdded.CategoryId);
			Assert.Equal("备注内容", loadedAdded.Note);
			Assert.Equal(CycleTaskStatus.Pending, loadedAdded.Status);

			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(loaded.Config.ActiveTasks, 12);
			Assert.False(board.HasOverduePending);
			Assert.Equal("task-1", board.NearestPending.Task.Id);
			Assert.Equal(25, board.NearestPending.TargetCycle);
			Assert.Equal(13, board.NearestPending.Remaining);
		}

		[Fact]
		public void EmptyActiveTaskList_RoundTripsWithoutRepopulatingFromTemplate()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			for (int i = store.Config.ActiveTasks.Count - 1; i >= 0; i--)
				Assert.True(store.DeleteTask(store.Config.ActiveTasks[i].Id));
			Assert.Empty(store.Config.ActiveTasks);
			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Empty(loaded.Config.ActiveTasks);
			Assert.Equal(5, loaded.Config.FindTemplate(CycleTaskDefaults.StandardTemplateId).Tasks.Count);
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(loaded.Config.ActiveTasks, 1);
			Assert.Equal("无待办", CycleTaskCalculator.BuildCapsuleText(loaded.Config, board));
		}

		[Fact]
		public void CorruptJson_IsBackedUp_AndStoreFallsBackToBuiltInDefaults()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(configPath));
			File.WriteAllText(configPath, "{ this is not valid json !!! " );
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.LoadedFromCorruptBackup);
			Assert.True(File.Exists(store.BackupFilePath));
			Assert.Contains("cycle-tasks.corrupt-", Path.GetFileName(store.BackupFilePath));
			Assert.Equal("{ this is not valid json !!! ", File.ReadAllText(store.BackupFilePath));
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.Equal(3, store.Config.Templates.Count);
			Assert.Equal(5, store.Config.Categories.Count);
			Assert.Equal(new[] { 10, 30, 50, 80, 100 }, store.Config.ActiveTasks.ConvertAll(t => t.TargetCycle).ToArray());

			// Saving after fallback heals the main file and then loads cleanly.
			Assert.True(store.Save());
			CycleTaskStore healed = CycleTaskStore.LoadFrom(configPath);
			Assert.False(healed.LoadedFromCorruptBackup);
			Assert.Equal(5, healed.Config.ActiveTasks.Count);
			Assert.True(File.Exists(store.BackupFilePath));
			Assert.StartsWith("#", store.Config.Categories[0].ColorHex);
		}

		[Fact]
		public void UnsupportedSchemaOrMissingArrays_AreBackedUpAndFallBack()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(configPath));
			File.WriteAllText(configPath, "{\"schema_version\":999,\"templates\":[],\"categories\":[]}");
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.LoadedFromCorruptBackup);
			Assert.True(File.Exists(store.BackupFilePath));
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.Contains("schema_version", store.LoadWarning);

			File.WriteAllText(configPath, "{ \"schema_version\": 1 }");
			CycleTaskStore second = CycleTaskStore.LoadFrom(configPath);
			Assert.True(second.LoadedFromCorruptBackup);
			Assert.NotEqual(store.BackupFilePath, second.BackupFilePath);
			Assert.Equal(3, second.Config.Templates.Count);
		}

		[Fact]
		public void TemplateSwitching_SaveAsNew_Blank_DuplicateAndDelete_WorkAndPersist()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.CompactTemplateId));
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(new[] { 15, 35, 60, 90 }, store.Config.ActiveTasks.ConvertAll(t => t.TargetCycle).ToArray());

			Assert.True(store.AddTask(110, CycleTaskDefaults.ExplorationCategoryId, "自定义延长任务", ""));
			Assert.True(store.MarkCompleted(store.Config.ActiveTasks[0].Id));
			Assert.True(store.SaveCurrentToTemplate());
			CycleTemplate compact = store.Config.FindTemplate(CycleTaskDefaults.CompactTemplateId);
			Assert.Equal(5, compact.Tasks.Count);
			Assert.Contains(compact.Tasks, t => t.Title == "自定义延长任务" && t.TargetCycle == 110);
			Assert.All(compact.Tasks, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));

			Assert.True(store.SaveAsNewTemplate("我的节奏"));
			string newTemplateId = store.Config.ActiveTemplateId;
			Assert.NotEqual(CycleTaskDefaults.CompactTemplateId, newTemplateId);
			CycleTemplate newTemplate = store.Config.FindTemplate(newTemplateId);
			Assert.NotNull(newTemplate);
			Assert.Equal("我的节奏", newTemplate.Name);
			Assert.False(newTemplate.BuiltIn);
			Assert.Equal(5, newTemplate.Tasks.Count);
			Assert.Equal(5, store.Config.ActiveTasks.Count);

			Assert.True(store.CreateBlankTemplate("空白定制"));
			string blankId = store.Config.ActiveTemplateId;
			Assert.Empty(store.Config.ActiveTasks);
			Assert.Empty(store.Config.FindTemplate(blankId).Tasks);
			Assert.True(store.AddTask(7, CycleTaskDefaults.CustomCategoryId, "定制第一步", ""));

			// Each template owns its runtime progress; switching back keeps compact's own state.
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.CompactTemplateId));
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.Equal(CycleTaskStatus.Completed, store.Config.ActiveTasks[0].Status);
			Assert.Contains(store.Config.ActiveTasks, t => t.Title == "自定义延长任务");
			Assert.True(store.SwitchTemplate(blankId));
			Assert.Single(store.Config.ActiveTasks);
			Assert.Equal("定制第一步", store.Config.ActiveTasks[0].Title);

			Assert.False(store.DeleteTemplate("does-not-exist"));
			Assert.True(store.DeleteTemplate(blankId));
			Assert.Null(store.Config.FindTemplate(blankId));
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(5, store.Config.ActiveTasks.Count);

			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Null(loaded.Config.FindTemplate(blankId));
			Assert.NotNull(loaded.Config.FindTemplate(newTemplateId));
			Assert.Equal(5, loaded.Config.FindTemplate(CycleTaskDefaults.CompactTemplateId).Tasks.Count);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, loaded.Config.ActiveTemplateId);

			// Deleting down to the last remaining template is rejected.
			foreach (CycleTemplate template in loaded.Config.Templates.ToArray())
			{
				if (loaded.Config.Templates.Count > 1)
					Assert.True(loaded.DeleteTemplate(template.Id), template.Id);
			}
			Assert.Single(loaded.Config.Templates);
			Assert.False(loaded.DeleteTemplate(loaded.Config.Templates[0].Id));
			Assert.NotEqual(string.Empty, loaded.LastError);
		}

		[Fact]
		public void SaveAsNewTemplate_RejectsBlankName_AndExistingTemplateIsUntouched()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			int templateCount = store.Config.Templates.Count;
			Assert.False(store.SaveAsNewTemplate(""));
			Assert.False(store.SaveAsNewTemplate("   "));
			Assert.False(store.CreateBlankTemplate(null));
			Assert.Equal(templateCount, store.Config.Templates.Count);
			Assert.NotEqual(string.Empty, store.LastError);
		}

		[Fact]
		public void ResetAllProgress_ClearsStatusesAndSnooze_KeepingCurrentTaskList()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.MarkCompleted(store.Config.ActiveTasks[0].Id));
			Assert.True(store.MarkSkipped(store.Config.ActiveTasks[1].Id));
			Assert.True(store.SnoozeTask(store.Config.ActiveTasks[2].Id, 12));
			Assert.True(store.AddTask(15, CycleTaskDefaults.SurvivalCategoryId, "临时任务", ""));

			Assert.True(store.ResetAllProgress());
			Assert.Equal(6, store.Config.ActiveTasks.Count);
			Assert.All(store.Config.ActiveTasks, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.All(store.Config.ActiveTasks, t => Assert.Equal(0, t.SnoozeCount));
			Assert.All(store.Config.ActiveTasks, t => Assert.Equal(0, t.Span));
			Assert.All(store.Config.ActiveTasks, t => Assert.Equal(0, t.SpanStartCycle));
			Assert.Equal(new[] { 10, 30, 50, 80, 100, 15 }, store.Config.ActiveTasks.ConvertAll(t => t.TargetCycle).ToArray());
			Assert.Contains(store.Config.ActiveTasks, t => t.Title == "临时任务");

			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.All(loaded.Config.ActiveTasks, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.Equal(6, loaded.Config.ActiveTasks.Count);
		}

		[Fact]
		public void CustomCategory_ValidationRejectsBlankDuplicateAndBadColor_AndAcceptsValid()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.False(store.AddCustomCategory("", "#112233", out _));
			Assert.False(store.AddCustomCategory("   ", "#112233", out _));
			Assert.False(store.AddCustomCategory("生存基建", "#112233", out _));
			Assert.False(store.AddCustomCategory("坏颜色", "red", out _));
			Assert.False(store.AddCustomCategory("坏颜色2", "#12345", out _));
			Assert.Equal(5, store.Config.Categories.Count);

			Assert.True(store.AddCustomCategory("核能专项", "", out string autoColorId));
			CycleCategory autoColor = store.Config.FindCategory(autoColorId);
			Assert.NotNull(autoColor);
			Assert.Contains(autoColor.ColorHex, CycleTaskDefaults.CustomCategoryPalette);
			Assert.False(store.AddCustomCategory("核能专项", "#112233", out _));

			Assert.True(store.AddCustomCategory("物流优化", "#38bdf8", out string explicitId));
			Assert.Equal("#38BDF8", store.Config.FindCategory(explicitId).ColorHex);
			Assert.NotEqual(autoColorId, explicitId);
			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal("物流优化", loaded.Config.FindCategory(explicitId).Label);
			Assert.Equal(7, loaded.Config.Categories.Count);
		}

		[Theory]
		[InlineData("", false)]
		[InlineData("   ", false)]
		[InlineData("0", false)]
		[InlineData("-3", false)]
		[InlineData("3.5", false)]
		[InlineData("abc", false)]
		[InlineData("+5", false)]
		[InlineData("1e3", false)]
		[InlineData("999999999999999999999999", false)]
		[InlineData("1", true)]
		[InlineData("10", true)]
		[InlineData(" 42 ", true)]
		[InlineData("007", true)]
		public void Validator_TryParseTargetCycle_AcceptsOnlyPositiveIntegers(string text, bool expected)
		{
			bool ok = CycleTaskValidator.TryParseTargetCycle(text, out int parsed, out string error);
			Assert.Equal(expected, ok);
			if (expected)
			{
				Assert.True(parsed > 0);
				Assert.Equal(string.Empty, error);
			}
			else
			{
				Assert.Equal(0, parsed);
				Assert.NotEqual(string.Empty, error);
			}
		}

		[Fact]
		public void AddTask_RejectsInvalidTargetTitleCategory_AndKeepsStateUnchanged()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.False(store.AddTask(0, CycleTaskDefaults.SurvivalCategoryId, "零周期", ""));
			Assert.False(store.AddTask(-5, CycleTaskDefaults.SurvivalCategoryId, "负周期", ""));
			Assert.False(store.AddTask(10, CycleTaskDefaults.SurvivalCategoryId, "", ""));
			Assert.False(store.AddTask(10, CycleTaskDefaults.SurvivalCategoryId, "   ", ""));
			Assert.False(store.AddTask(10, "no-such-category", "坏分类", ""));
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.Equal(6, store.Config.NextCreatedOrder);
			Assert.Equal(0, store.Revision);
			Assert.NotEqual(string.Empty, store.LastError);
			Assert.False(File.Exists(configPath));
			Assert.False(store.UpdateTask("missing", 10, CycleTaskDefaults.SurvivalCategoryId, "标题", ""));
			Assert.False(store.UpdateTask(store.Config.ActiveTasks[0].Id, 0, CycleTaskDefaults.SurvivalCategoryId, "标题", ""));
			Assert.False(store.UpdateTask(store.Config.ActiveTasks[0].Id, 15, CycleTaskDefaults.SurvivalCategoryId, " ", ""));
			Assert.False(store.UpdateTask(store.Config.ActiveTasks[0].Id, 15, "missing", "标题", ""));
			Assert.Equal(10, store.Config.ActiveTasks[0].TargetCycle);
			Assert.Equal("基础厕所水泵与食物稳定", store.Config.ActiveTasks[0].Title);
		}

		[Fact]
		public void UpdateTask_ChangesFields_ClearsSnoozeOverride_AndAllocatesUniqueIds()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			string firstId = store.Config.ActiveTasks[0].Id;
			Assert.True(store.SnoozeTask(firstId, 10));
			Assert.True(store.AddCustomCategory("新分类", "#ABCDEF", out string categoryId));
			Assert.True(store.UpdateTask(firstId, 18, categoryId, "  改后的任务  ", "  备注  "));
			CycleTaskItem edited = store.Config.ActiveTasks[0];
			Assert.Equal(18, edited.TargetCycle);
			Assert.Equal(categoryId, edited.CategoryId);
			Assert.Equal("改后的任务", edited.Title);
			Assert.Equal("备注", edited.Note);
			Assert.Equal(1, edited.CreatedOrder);
			Assert.Equal(0, edited.SnoozeCount);
			Assert.Equal(0, edited.Span);
			Assert.Equal(0, edited.SpanStartCycle);

			Assert.True(store.AddTask(18, categoryId, "同周期二号", ""));
			string secondId = store.Config.ActiveTasks[store.Config.ActiveTasks.Count - 1].Id;
			Assert.NotEqual(firstId, secondId);
			Assert.True(store.AddTask(18, categoryId, "同周期三号", ""));
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(store.Config.ActiveTasks, 1);
			Assert.Equal(firstId, board.Tasks[0].Task.Id);
			Assert.Equal(secondId, board.Tasks[1].Task.Id);
		}

		[Fact]
		public void SnoozeAndStatusOperations_PersistAndRejectMissingOrInvalidInput()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			string firstId = store.Config.ActiveTasks[0].Id;
			Assert.False(store.SnoozeTask("missing", 12));
			Assert.False(store.SnoozeTask(firstId, 0));
			Assert.False(store.MarkCompleted("missing"));
			Assert.False(store.DeleteTask("missing"));
			Assert.False(store.SetHudPosition(float.NaN, 0.5f));
			Assert.False(store.SetHudPosition(0.5f, float.PositiveInfinity));
			Assert.Equal(10, store.Config.ActiveTasks[0].TargetCycle);

			Assert.True(store.SnoozeTask(firstId, 13));
			CycleTaskItem snoozed = store.Config.ActiveTasks[0];
			Assert.Equal(18, snoozed.TargetCycle);
			Assert.Equal(13, snoozed.SpanStartCycle);
			Assert.Equal(5, snoozed.Span);
			Assert.Equal(1, snoozed.SnoozeCount);
			CycleTaskBoard board = CycleTaskCalculator.BuildBoard(store.Config.ActiveTasks, 13);
			Assert.True(board.NearestPending.Ratio > 0f);
			Assert.False(board.NearestPending.IsOverdue);

			Assert.True(store.SnoozeTask(firstId, 20));
			Assert.Equal(25, snoozed.TargetCycle);
			Assert.Equal(20, snoozed.SpanStartCycle);
			Assert.Equal(5, snoozed.Span);
			Assert.Equal(2, snoozed.SnoozeCount);

			Assert.True(store.MarkSkipped(firstId));
			Assert.Equal(CycleTaskStatus.Skipped, snoozed.Status);
			Assert.True(store.RestorePending(firstId));
			Assert.Equal(CycleTaskStatus.Pending, snoozed.Status);
			Assert.Null(snoozed.CompletedAtCycle);
			Assert.Equal(0, snoozed.SnoozeCount);
			Assert.Equal(10, snoozed.TargetCycle);
			Assert.Equal(10, snoozed.OriginalTargetCycle);
			Assert.Equal(0, snoozed.Span);
			Assert.Equal(0, snoozed.SpanStartCycle);
			Assert.True(store.MarkCompleted(firstId));
			Assert.Equal(CycleTaskStatus.Completed, snoozed.Status);

			Assert.True(store.SetHudPosition(-3f, 9f));
			Assert.Equal(0f, store.Config.HudXRatio);
			Assert.Equal(1f, store.Config.HudYRatio);

			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(CycleTaskStatus.Completed, loaded.Config.ActiveTasks[0].Status);
			Assert.Equal(10, loaded.Config.ActiveTasks[0].TargetCycle);
			Assert.Equal(10, loaded.Config.ActiveTasks[0].OriginalTargetCycle);
			Assert.Equal(0, loaded.Config.ActiveTasks[0].SnoozeCount);
			Assert.Equal(0, loaded.Config.ActiveTasks[0].Span);
			Assert.Equal(0, loaded.Config.ActiveTasks[0].SpanStartCycle);
			Assert.Null(loaded.Config.ActiveTasks[0].CompletedAtCycle);
		}

		[Fact]
		public void CompletedAtCycle_PersistsAndReloads_WithNullFallbackWhenClockMissing()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, true));
			string firstId = store.Config.ActiveTasks[0].Id;
			string secondId = store.Config.ActiveTasks[1].Id;
			string compactTaskId = store.Config.FindRun(CycleTaskDefaults.CompactTemplateId)[2].Id;
			Assert.True(store.SnoozeTask(firstId, 12));
			Assert.True(store.MarkCompleted(firstId, 138));
			CycleTaskItem completed = store.Config.ActiveTasks[0];
			Assert.Equal(CycleTaskStatus.Completed, completed.Status);
			Assert.Equal(138, completed.CompletedAtCycle);
			Assert.Equal(10, completed.OriginalTargetCycle);
			Assert.Equal(1, completed.SnoozeCount);
			Assert.Equal(17, completed.TargetCycle);

			Assert.True(store.MarkCompleted(secondId, (int?)null));
			Assert.Null(store.Config.ActiveTasks[1].CompletedAtCycle);
			Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, compactTaskId, 128));
			Assert.Equal(128, store.Config.FindRun(CycleTaskDefaults.CompactTemplateId)[2].CompletedAtCycle);
			Assert.Null(store.Config.ActiveTasks[2].CompletedAtCycle);

			JObject audit = JObject.Parse(File.ReadAllText(configPath));
			JArray activeTasks = (JArray)audit["active_tasks"];
			Assert.Equal(138, (int)activeTasks[0]["completed_at_cycle"]);
			Assert.Equal(10, (int)activeTasks[0]["original_target_cycle"]);
			Assert.Equal(1, (int)activeTasks[0]["snooze_count"]);
			Assert.Equal(JTokenType.Null, activeTasks[1]["completed_at_cycle"].Type);
			Assert.Equal(JTokenType.Null, activeTasks[2]["completed_at_cycle"].Type);
			Assert.Equal(128, (int)audit["template_runs"][CycleTaskDefaults.CompactTemplateId][2]["completed_at_cycle"]);

			CycleTaskStore reloaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(138, reloaded.Config.ActiveTasks[0].CompletedAtCycle);
			Assert.Equal(10, reloaded.Config.ActiveTasks[0].OriginalTargetCycle);
			Assert.Equal(1, reloaded.Config.ActiveTasks[0].SnoozeCount);
			Assert.Equal(17, reloaded.Config.ActiveTasks[0].TargetCycle);
			Assert.Null(reloaded.Config.ActiveTasks[1].CompletedAtCycle);
			Assert.Null(reloaded.Config.ActiveTasks[2].CompletedAtCycle);
			Assert.Equal(128, reloaded.Config.FindRun(CycleTaskDefaults.CompactTemplateId)[2].CompletedAtCycle);
		}

		[Fact]
		public void ResetAndRestore_ClearCompletedAtCycleAndSnooze_AndRestoreOriginalTarget()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, true));
			List<CycleTaskItem> standardRun = store.Config.FindRun(CycleTaskDefaults.StandardTemplateId);
			List<CycleTaskItem> compactRun = store.Config.FindRun(CycleTaskDefaults.CompactTemplateId);
			Assert.True(store.SnoozeTask(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id, 15));
			Assert.Equal(20, standardRun[0].TargetCycle);
			Assert.True(store.MarkCompleted(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id, 142));
			Assert.True(store.SnoozeTask(CycleTaskDefaults.CompactTemplateId, compactRun[2].Id, 20));
			Assert.Equal(65, compactRun[2].TargetCycle);
			Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, compactRun[2].Id, 141));
			Assert.Equal(141, compactRun[2].CompletedAtCycle);

			Assert.True(store.RestorePending(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id));
			Assert.Equal(CycleTaskStatus.Pending, standardRun[0].Status);
			Assert.Null(standardRun[0].CompletedAtCycle);
			Assert.Equal(0, standardRun[0].SnoozeCount);
			Assert.Equal(10, standardRun[0].TargetCycle);
			Assert.Equal(10, standardRun[0].OriginalTargetCycle);
			Assert.Equal(0, standardRun[0].Span);
			Assert.Equal(0, standardRun[0].SpanStartCycle);

			Assert.True(store.SnoozeTask(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id, 15));
			Assert.True(store.MarkCompleted(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id, 143));
			Assert.True(store.ResetAllProgress());
			Assert.All(standardRun, t =>
			{
				Assert.Equal(CycleTaskStatus.Pending, t.Status);
				Assert.Null(t.CompletedAtCycle);
				Assert.Equal(0, t.SnoozeCount);
				Assert.Equal(0, t.Span);
				Assert.Equal(0, t.SpanStartCycle);
			});
			Assert.Equal(10, standardRun[0].TargetCycle);
			Assert.Equal(141, compactRun[2].CompletedAtCycle);

			Assert.True(store.ResetAllEnabledProgress());
			Assert.Null(compactRun[2].CompletedAtCycle);
			Assert.Equal(0, compactRun[2].SnoozeCount);
			Assert.Equal(60, compactRun[2].TargetCycle);
			Assert.Equal(60, compactRun[2].OriginalTargetCycle);
			Assert.Equal(0, compactRun[2].Span);
			Assert.Equal(0, compactRun[2].SpanStartCycle);

			Assert.True(store.AddTask(CycleTaskDefaults.CompactTemplateId, 110, CycleTaskDefaults.ExplorationCategoryId, "临时任务", ""));
			CycleTaskItem temporary = compactRun.Find(t => t.Title == "临时任务");
			Assert.True(store.SnoozeTask(CycleTaskDefaults.CompactTemplateId, temporary.Id, 120));
			Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, temporary.Id, 150));
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.CompactTemplateId));
			Assert.True(store.ResetCurrentTemplateProgress());
			Assert.Equal(CycleTaskStatus.Pending, temporary.Status);
			Assert.Null(temporary.CompletedAtCycle);
			Assert.Equal(0, temporary.SnoozeCount);
			Assert.Equal(110, temporary.TargetCycle);
		}

		[Fact]
		public void InvalidTemplateOperations_AreRejected()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.False(store.SwitchTemplate("no-such-template"));
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(5, store.Config.ActiveTasks.Count);
			Assert.True(store.MarkCompleted(store.Config.ActiveTasks[0].Id));
			Assert.False(store.SwitchTemplate(""));
			Assert.Equal(CycleTaskStatus.Completed, store.Config.ActiveTasks[0].Status);
		}

		[Fact]
		public void LegacyV1Json_MigratesEnabledTemplateAndActiveTasks_WithStableRoundTrip()
		{
			Directory.CreateDirectory(Path.GetDirectoryName(configPath));
			var legacy = new JObject
			{
				["schema_version"] = 1,
				["active_template_id"] = CycleTaskDefaults.CompactTemplateId,
				["next_created_order"] = 5,
				["hud_visible"] = true,
				["hud_has_custom_position"] = false,
				["hud_x_ratio"] = 0.25f,
				["hud_y_ratio"] = 0.5f,
				["categories"] = new JArray(),
				["templates"] = new JArray
				{
					new JObject
					{
						["id"] = CycleTaskDefaults.CompactTemplateId,
						["name"] = "紧凑节奏",
						["built_in"] = true,
						["tasks"] = new JArray
						{
							new JObject
							{
								["id"] = "cmp-1", ["target_cycle"] = 15,
								["category_id"] = CycleTaskDefaults.SurvivalCategoryId,
								["title"] = "基础营地", ["note"] = "", ["created_order"] = 1
							},
							new JObject
							{
								["id"] = "cmp-2", ["target_cycle"] = 35,
								["category_id"] = CycleTaskDefaults.EnergyCategoryId,
								["title"] = "稳定供电", ["note"] = "", ["created_order"] = 2
							}
						}
					}
				},
				["active_tasks"] = new JArray
				{
					new JObject
					{
						["id"] = "cmp-1", ["target_cycle"] = 20,
						["category_id"] = CycleTaskDefaults.SurvivalCategoryId,
						["title"] = "基础营地", ["note"] = "旧版延迟进度",
						["status"] = (int)CycleTaskStatus.Pending,
						["created_order"] = 1,
						["span_start_cycle"] = 15, ["span"] = 5, ["snooze_count"] = 2
					},
					new JObject
					{
						["id"] = "cmp-2", ["target_cycle"] = 35,
						["category_id"] = CycleTaskDefaults.EnergyCategoryId,
						["title"] = "稳定供电", ["note"] = "",
						["status"] = (int)CycleTaskStatus.Completed,
						["created_order"] = 2,
						["span_start_cycle"] = 0, ["span"] = 0, ["snooze_count"] = 0
					}
				}
			};
			File.WriteAllText(configPath, legacy.ToString());

			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.False(store.LoadedFromCorruptBackup);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(new[] { CycleTaskDefaults.CompactTemplateId }, store.Config.EnabledTemplateIds.ToArray());
			List<CycleTaskItem> run = store.Config.FindRun(CycleTaskDefaults.CompactTemplateId);
			Assert.NotNull(run);
			Assert.Equal(2, run.Count);
			Assert.Equal(20, run[0].TargetCycle);
			Assert.Equal(15, run[0].OriginalTargetCycle);
			Assert.Null(run[0].CompletedAtCycle);
			Assert.Equal(CycleTaskStatus.Pending, run[0].Status);
			Assert.Equal(15, run[0].SpanStartCycle);
			Assert.Equal(5, run[0].Span);
			Assert.Equal(2, run[0].SnoozeCount);
			Assert.Equal("旧版延迟进度", run[0].Note);
			Assert.Equal(CycleTaskStatus.Completed, run[1].Status);
			Assert.Equal(0, run[1].SnoozeCount);
			Assert.Equal(35, run[1].OriginalTargetCycle);
			Assert.Null(run[1].CompletedAtCycle);

			Assert.True(store.Save());
			string saved = File.ReadAllText(configPath);
			JObject savedRoot = JObject.Parse(saved);
			Assert.Equal(2, (int)savedRoot["schema_version"]);
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, (string)savedRoot["enabled_template_ids"][0]);
			Assert.IsType<JArray>(savedRoot["template_runs"][CycleTaskDefaults.CompactTemplateId]);
			Assert.IsType<JArray>(savedRoot["active_tasks"]);
			Assert.Equal(2, ((JArray)savedRoot["active_tasks"]).Count);
			Assert.Equal(15, (int)savedRoot["active_tasks"][0]["original_target_cycle"]);
			Assert.Equal(JTokenType.Null, savedRoot["active_tasks"][0]["completed_at_cycle"].Type);
			Assert.Equal(JTokenType.Null, savedRoot["active_tasks"][1]["completed_at_cycle"].Type);

			CycleTaskStore reloaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(new[] { CycleTaskDefaults.CompactTemplateId }, reloaded.Config.EnabledTemplateIds.ToArray());
			List<CycleTaskItem> reloadedRun = reloaded.Config.FindRun(CycleTaskDefaults.CompactTemplateId);
			Assert.Equal(20, reloadedRun[0].TargetCycle);
			Assert.Equal(15, reloadedRun[0].SpanStartCycle);
			Assert.Equal(5, reloadedRun[0].Span);
			Assert.Equal(2, reloadedRun[0].SnoozeCount);
			Assert.Equal(CycleTaskStatus.Completed, reloadedRun[1].Status);
			Assert.True(reloaded.Save());
			Assert.Equal(saved, File.ReadAllText(configPath));
		}

		[Fact]
		public void NewAndSaveAsTemplates_JoinEnabledSet_WithoutReplacingExisting_AndDeleteRemovesThem()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId }, store.Config.EnabledTemplateIds.ToArray());

			Assert.True(store.SwitchTemplate(CycleTaskDefaults.CompactTemplateId));
			Assert.Equal(CycleTaskDefaults.CompactTemplateId, store.Config.ActiveTemplateId);
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId }, store.Config.EnabledTemplateIds.ToArray());

			Assert.True(store.SaveAsNewTemplate("主星任务"));
			string mainId = store.Config.ActiveTemplateId;
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId, mainId }, store.Config.EnabledTemplateIds.ToArray());
			Assert.Equal(mainId, store.Config.ActiveTemplateId);

			Assert.True(store.CreateBlankTemplate("副星任务"));
			string subId = store.Config.ActiveTemplateId;
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId, mainId, subId }, store.Config.EnabledTemplateIds.ToArray());
			Assert.Equal(subId, store.Config.ActiveTemplateId);

			Assert.True(store.SwitchTemplate(CycleTaskDefaults.StandardTemplateId));
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId, mainId, subId }, store.Config.EnabledTemplateIds.ToArray());
			Assert.Equal(5, store.Config.ActiveTasks.Count);

			Assert.True(store.SetTemplateEnabled(subId, false));
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId, mainId }, store.Config.EnabledTemplateIds.ToArray());
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, store.Config.ActiveTemplateId);
			Assert.NotNull(store.Config.FindRun(subId));
			Assert.True(store.SetTemplateEnabled(subId, true));
			Assert.Contains(subId, store.Config.EnabledTemplateIds);
			Assert.False(store.SetTemplateEnabled("missing-template", true));
			Assert.NotEqual(string.Empty, store.LastError);

			Assert.True(store.DeleteTemplate(mainId));
			Assert.DoesNotContain(mainId, store.Config.EnabledTemplateIds);
			Assert.Null(store.Config.FindRun(mainId));
			Assert.True(store.SwitchTemplate(subId));
			Assert.True(store.DeleteTemplate(subId));
			Assert.DoesNotContain(subId, store.Config.EnabledTemplateIds);
			Assert.Equal(CycleTaskDefaults.StandardTemplateId, store.Config.ActiveTemplateId);

			CycleTaskStore loaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId }, loaded.Config.EnabledTemplateIds.ToArray());
			Assert.Null(loaded.Config.FindTemplate(mainId));
			Assert.Null(loaded.Config.FindTemplate(subId));
			Assert.Null(loaded.Config.FindRun(mainId));
			Assert.Null(loaded.Config.FindRun(subId));
		}

		[Fact]
		public void EnabledTemplates_KeepIndependentProgress_AndResetApisHaveDistinctScope()
		{
			CycleTaskStore store = CycleTaskStore.LoadFrom(configPath);
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, true));
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId, CycleTaskDefaults.CompactTemplateId }, store.Config.EnabledTemplateIds.ToArray());
			List<CycleTaskItem> standardRun = store.Config.FindRun(CycleTaskDefaults.StandardTemplateId);
			List<CycleTaskItem> compactRun = store.Config.FindRun(CycleTaskDefaults.CompactTemplateId);
			Assert.NotNull(standardRun);
			Assert.NotNull(compactRun);

			Assert.True(store.MarkCompleted(CycleTaskDefaults.StandardTemplateId, standardRun[0].Id));
			Assert.True(store.SnoozeTask(CycleTaskDefaults.StandardTemplateId, standardRun[2].Id, 12));
			Assert.True(store.AddTask(CycleTaskDefaults.CompactTemplateId, 110, CycleTaskDefaults.ExplorationCategoryId, "副星临时任务", ""));
			Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, compactRun[0].Id));
			Assert.True(store.MarkSkipped(CycleTaskDefaults.CompactTemplateId, compactRun[1].Id));
			Assert.True(store.SnoozeTask(CycleTaskDefaults.CompactTemplateId, compactRun[2].Id, 20));

			Assert.Equal(CycleTaskStatus.Completed, standardRun[0].Status);
			Assert.Equal(CycleTaskStatus.Completed, compactRun[0].Status);
			Assert.Equal(CycleTaskStatus.Pending, standardRun[1].Status);
			Assert.Equal(CycleTaskStatus.Skipped, compactRun[1].Status);
			Assert.Equal(55, standardRun[2].TargetCycle);
			Assert.Equal(50, standardRun[2].SpanStartCycle);
			Assert.Equal(5, standardRun[2].Span);
			Assert.Equal(1, standardRun[2].SnoozeCount);
			Assert.Equal(65, compactRun[2].TargetCycle);
			Assert.Equal(60, compactRun[2].SpanStartCycle);
			Assert.Equal(5, compactRun[2].Span);
			Assert.Equal(1, compactRun[2].SnoozeCount);
			Assert.Equal(5, compactRun.Count);
			Assert.Equal(5, standardRun.Count);

			// Switching edits only; both runs keep their own state.
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.StandardTemplateId));
			Assert.Equal(CycleTaskStatus.Completed, store.Config.FindRun(CycleTaskDefaults.StandardTemplateId)[0].Status);
			Assert.Equal(CycleTaskStatus.Skipped, store.Config.FindRun(CycleTaskDefaults.CompactTemplateId)[1].Status);

			// Compatibility alias resets the selected editing template only.
			Assert.True(store.ResetAllProgress());
			Assert.All(standardRun, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.All(standardRun, t => Assert.Equal(0, t.SnoozeCount));
			Assert.Equal(50, standardRun[2].TargetCycle);
			Assert.Equal(CycleTaskStatus.Completed, compactRun[0].Status);
			Assert.Equal(CycleTaskStatus.Skipped, compactRun[1].Status);
			Assert.Equal(65, compactRun[2].TargetCycle);

			Assert.True(store.ResetAllEnabledProgress());
			Assert.All(standardRun, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.All(compactRun, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.All(compactRun, t => Assert.Equal(0, t.SnoozeCount));
			Assert.Equal(60, compactRun[2].TargetCycle);
			Assert.Equal(0, compactRun[2].Span);
			Assert.Equal(0, compactRun[2].SpanStartCycle);
			Assert.Equal(5, compactRun.Count);
			Assert.Contains(compactRun, t => t.Title == "副星临时任务" && t.TargetCycle == 110);

			// Disabled templates keep their progress when enabled templates are reset.
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.CompactTemplateId));
			Assert.True(store.ResetCurrentTemplateProgress());
			Assert.True(store.MarkCompleted(CycleTaskDefaults.CompactTemplateId, compactRun[0].Id));
			Assert.True(store.SetTemplateEnabled(CycleTaskDefaults.CompactTemplateId, false));
			Assert.True(store.SwitchTemplate(CycleTaskDefaults.StandardTemplateId));
			Assert.True(store.MarkSkipped(CycleTaskDefaults.StandardTemplateId, standardRun[1].Id));
			Assert.True(store.ResetAllEnabledProgress());
			Assert.All(standardRun, t => Assert.Equal(CycleTaskStatus.Pending, t.Status));
			Assert.Equal(CycleTaskStatus.Completed, compactRun[0].Status);

			CycleTaskStore reloaded = CycleTaskStore.LoadFrom(configPath);
			Assert.Equal(new[] { CycleTaskDefaults.StandardTemplateId }, reloaded.Config.EnabledTemplateIds.ToArray());
			Assert.Equal(CycleTaskStatus.Completed, reloaded.Config.FindRun(CycleTaskDefaults.CompactTemplateId)[0].Status);
			Assert.Equal(5, reloaded.Config.FindRun(CycleTaskDefaults.CompactTemplateId).Count);
		}
	}
}
