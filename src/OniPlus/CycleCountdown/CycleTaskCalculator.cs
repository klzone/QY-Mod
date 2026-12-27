using System;
using System.Collections.Generic;
using System.Globalization;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Pure deterministic countdown calculations: cycle alignment, task spans,
	/// proportional color zones, sorting, due detection, snooze target, unscaled
	/// overdue pulse and the one-second hover-close state machine.
	/// </summary>
	internal static class CycleTaskCalculator
	{
		internal const int SnoozeStep = 5;
		internal const int HudNearWindowCycles = 20;
		internal const float UrgentUpperRatio = 0.20f;
		internal const float WarningUpperRatio = 0.50f;
		internal const float HoverCloseDelaySeconds = 0.5f;
		internal const double OverduePulsePeriodSeconds = 0.8;

		// Red -> deep orange -> amber yellow -> safe teal as ratio rises from 0 to 1.
		internal static readonly CycleRgb OverdueRed = new CycleRgb(0.94f, 0.13f, 0.13f);
		internal static readonly CycleRgb OverdueFlashBright = new CycleRgb(1.00f, 0.36f, 0.28f);
		internal static readonly CycleRgb UrgentDeepOrange = new CycleRgb(0.95f, 0.42f, 0.11f);
		internal static readonly CycleRgb WarningAmber = new CycleRgb(1.00f, 0.82f, 0.24f);
		internal static readonly CycleRgb SafeTeal = new CycleRgb(0.18f, 0.86f, 0.68f);
		internal static readonly CycleRgb NeutralColor = new CycleRgb(0.70f, 0.76f, 0.82f);

		/// <summary>
		/// ONI GameClock.GetCycle() is 0-based; the entire countdown pipeline uses
		/// displayCycle = rawCycle + 1 (1-based positive integer).
		/// </summary>
		internal static int DisplayCycleFromRaw(int rawCycle)
		{
			if (rawCycle < 0)
				rawCycle = 0;
			return rawCycle + 1;
		}

		internal static int SnoozeTarget(int currentTargetCycle, int currentDisplayCycle)
		{
			int basis = Math.Max(currentTargetCycle, currentDisplayCycle);
			return basis + SnoozeStep;
		}

		internal static float Clamp01(float value)
		{
			if (float.IsNaN(value))
				return 0f;
			if (value < 0f)
				return 0f;
			if (value > 1f)
				return 1f;
			return value;
		}

		internal static CycleColorZone ZoneForRatio(float ratio)
		{
			float clamped = Clamp01(ratio);
			if (clamped <= UrgentUpperRatio)
				return CycleColorZone.Urgent;
			if (clamped <= WarningUpperRatio)
				return CycleColorZone.Warning;
			return CycleColorZone.Safe;
		}

		/// <summary>
		/// Smooth piecewise-linear color: red (ratio 0) -> deep orange (0.20) ->
		/// amber yellow (0.50) -> teal (1.0). Overdue tasks use the red endpoint.
		/// </summary>
		internal static CycleRgb ColorForRatio(float ratio, bool overdue, bool hasPending = true)
		{
			if (!hasPending)
				return NeutralColor;
			if (overdue)
				return OverdueRed;
			float clamped = Clamp01(ratio);
			if (clamped <= UrgentUpperRatio)
			{
				float t = UrgentUpperRatio <= 0f ? 1f : clamped / UrgentUpperRatio;
				return CycleRgb.Lerp(OverdueRed, UrgentDeepOrange, t);
			}
			if (clamped <= WarningUpperRatio)
			{
				float span = WarningUpperRatio - UrgentUpperRatio;
				float t = span <= 0f ? 1f : (clamped - UrgentUpperRatio) / span;
				return CycleRgb.Lerp(UrgentDeepOrange, WarningAmber, t);
			}
			float safeT = (clamped - WarningUpperRatio) / (1f - WarningUpperRatio);
			return CycleRgb.Lerp(WarningAmber, SafeTeal, safeT);
		}

		/// <summary>
		/// Smooth 0..1 pulse driven by unscaled game time so overdue flashing keeps
		/// running while the simulation is paused (timeScale == 0).
		/// </summary>
		internal static double OverduePulse01(double unscaledTime, double periodSeconds = OverduePulsePeriodSeconds)
		{
			if (periodSeconds <= 0.0)
				periodSeconds = OverduePulsePeriodSeconds;
			if (double.IsNaN(unscaledTime) || double.IsInfinity(unscaledTime))
				return 0.0;
			double phase = unscaledTime % periodSeconds;
			if (phase < 0.0)
				phase += periodSeconds;
			return 0.5 * (1.0 - Math.Cos(2.0 * Math.PI * phase / periodSeconds));
		}

		internal static CycleRgb OverduePulseColor(double unscaledTime, double periodSeconds = OverduePulsePeriodSeconds)
		{
			float pulse = (float)OverduePulse01(unscaledTime, periodSeconds);
			return CycleRgb.Lerp(OverdueRed, OverdueFlashBright, pulse);
		}

		internal static List<CycleTaskItem> SortTasks(IEnumerable<CycleTaskItem> tasks)
		{
			var sorted = new List<CycleTaskItem>();
			if (tasks != null)
			{
				foreach (CycleTaskItem task in tasks)
				{
					if (task != null)
						sorted.Add(task);
				}
			}
			sorted.Sort(CompareTasks);
			return sorted;
		}

		private static int CompareTasks(CycleTaskItem left, CycleTaskItem right)
		{
			int byTarget = left.TargetCycle.CompareTo(right.TargetCycle);
			if (byTarget != 0)
				return byTarget;
			int byOrder = left.CreatedOrder.CompareTo(right.CreatedOrder);
			if (byOrder != 0)
				return byOrder;
			return string.CompareOrdinal(left.Id ?? string.Empty, right.Id ?? string.Empty);
		}

		/// <summary>
		/// Sorts by targetCycle then createdOrder, computes spans for every task and
		/// produces the HUD board. Normal tasks derive spanStart from the greatest
		/// strictly smaller targetCycle in the list (0 when none); snoozed tasks keep
		/// their recorded fixed spanStart/span. Equal targets share the same predecessor
		/// so spans never divide by zero.
		/// </summary>
		internal static CycleTaskBoard BuildBoard(IList<CycleTaskItem> tasks, int displayCycle)
		{
			var board = new CycleTaskBoard();
			List<CycleTaskItem> sorted = SortTasks(tasks);
			int lastLowerTarget = 0;
			bool hasLowerTarget = false;
			int index = 0;
			var displays = new List<CycleTaskDisplay>(sorted.Count);
			while (index < sorted.Count)
			{
				int target = sorted[index].TargetCycle;
				int groupEnd = index + 1;
				while (groupEnd < sorted.Count && sorted[groupEnd].TargetCycle == target)
					groupEnd++;

				for (int i = index; i < groupEnd; i++)
				{
					CycleTaskItem task = sorted[i];
					int spanStart;
					int span;
					if (task.IsSnoozed)
					{
						span = task.Span > 0 ? task.Span : SnoozeStep;
						if (span < 1)
							span = 1;
						spanStart = task.SpanStartCycle > 0 ? task.SpanStartCycle : Math.Max(0, target - span);
					}
					else
					{
						spanStart = hasLowerTarget ? lastLowerTarget : 0;
						span = Math.Max(1, target - spanStart);
					}

					int remaining = target - displayCycle;
					float ratio = Clamp01((float)remaining / span);
					bool overdue = remaining <= 0;
					bool pending = task.Status == CycleTaskStatus.Pending;
					var display = new CycleTaskDisplay
					{
						Task = task,
						TargetCycle = target,
						SpanStartCycle = spanStart,
						Span = span,
						Remaining = remaining,
						Ratio = ratio,
						Zone = overdue ? CycleColorZone.Overdue : ZoneForRatio(ratio),
						Color = ColorForRatio(ratio, overdue, true),
						IsOverdue = overdue,
						IsPending = pending
					};
					displays.Add(display);
					if (pending)
					{
						board.HasPending = true;
						board.PendingCount++;
						if (overdue)
						{
							board.HasOverduePending = true;
							board.OverdueCount++;
						}
					}
				}

				lastLowerTarget = target;
				hasLowerTarget = true;
				index = groupEnd;
			}

			for (int i = 0; i < displays.Count; i++)
			{
				CycleTaskDisplay display = displays[i];
				if (board.NearestPending == null && display.IsPending)
				{
					board.NearestPending = display;
					display.IsNearestPending = true;
				}
				board.Tasks.Add(display);
			}
			board.HeaderColor = board.NearestPending != null ? board.NearestPending.Color : NeutralColor;
			return board;
		}

		internal static string ShortTemplateName(string templateName)
		{
			string value = string.IsNullOrWhiteSpace(templateName) ? "模板" : templateName.Trim();
			string[] suffixes = { "任务模板", "模板", "任务", "节奏" };
			bool stripped;
			do
			{
				stripped = false;
				for (int i = 0; i < suffixes.Length; i++)
				{
					if (value.Length > suffixes[i].Length + 1 && value.EndsWith(suffixes[i], StringComparison.Ordinal))
					{
						value = value.Substring(0, value.Length - suffixes[i].Length).Trim();
						stripped = true;
						break;
					}
				}
			} while (stripped);
			if (value.Length == 0)
				value = "模板";
			return value.Length <= 4 ? value : value.Substring(0, 4);
		}

		internal static List<CycleTemplateBoard> BuildEnabledTemplateBoards(CycleTaskConfig config, int displayCycle)
		{
			var result = new List<CycleTemplateBoard>();
			if (config == null || config.EnabledTemplateIds == null)
				return result;
			var seen = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < config.EnabledTemplateIds.Count; i++)
			{
				string templateId = config.EnabledTemplateIds[i];
				if (string.IsNullOrEmpty(templateId) || !seen.Add(templateId))
					continue;
				CycleTemplate template = config.FindTemplate(templateId);
				if (template == null)
					continue;
				List<CycleTaskItem> run = config.FindRun(templateId);
				if (run == null)
				{
					run = new List<CycleTaskItem>();
					for (int j = 0; j < template.Tasks.Count; j++)
						run.Add(template.Tasks[j].ToTemplateTask());
				}
				result.Add(new CycleTemplateBoard
				{
					TemplateId = template.Id,
					TemplateName = template.Name,
					ShortName = ShortTemplateName(template.Name),
					EnabledOrder = result.Count,
					Board = BuildBoard(run, displayCycle)
				});
			}
			return result;
		}

		internal static List<CycleHudRow> BuildHudRows(CycleTaskConfig config, int displayCycle, int maxVisibleRows = CycleCountdownHudLayout.CapsuleMaxVisibleRows)
		{
			var rows = new List<CycleHudRow>();
			List<CycleTemplateBoard> boards = BuildEnabledTemplateBoards(config, displayCycle);
			for (int i = 0; i < boards.Count; i++)
			{
				CycleTemplateBoard templateBoard = boards[i];
				if (templateBoard.Board == null)
					continue;
				for (int j = 0; j < templateBoard.Board.Tasks.Count; j++)
				{
					CycleTaskDisplay display = templateBoard.Board.Tasks[j];
					if (display == null || !display.IsPending || display.Task == null)
						continue;
					CycleCategory category = config != null ? config.FindCategory(display.Task.CategoryId) : null;
					string categoryShort = category != null && !string.IsNullOrEmpty(category.ShortLabel)
						? category.ShortLabel : "未分类";
					string leftColumn = boards.Count > 1 ? templateBoard.ShortName : categoryShort;
					rows.Add(new CycleHudRow
					{
						TemplateId = templateBoard.TemplateId,
						TemplateName = templateBoard.TemplateName,
						ShortName = templateBoard.ShortName,
						TaskId = display.Task.Id ?? string.Empty,
						CategoryShortName = categoryShort,
						LeftColumnText = leftColumn,
						EnabledOrder = templateBoard.EnabledOrder,
						Board = templateBoard.Board,
						Display = display,
						HasPending = true,
						IsPlaceholder = false,
						IsOverdue = display.IsOverdue,
						Remaining = display.Remaining
					});
				}
			}
			if (rows.Count == 0)
			{
				rows.Add(new CycleHudRow
				{
					ShortName = "—",
					CategoryShortName = "未分类",
					LeftColumnText = "—",
					HasPending = false,
					IsPlaceholder = true,
					Remaining = int.MaxValue
				});
			}
			rows.Sort(CompareHudRows);
			if (rows.Count > 0 && rows[0].HasPending)
			{
				int nearCount = 0;
				while (nearCount < rows.Count && rows[nearCount].HasPending && rows[nearCount].Remaining <= HudNearWindowCycles)
					nearCount++;
				if (nearCount > 0)
					rows.RemoveRange(nearCount, rows.Count - nearCount);
				else if (rows.Count > 1)
					rows.RemoveRange(1, rows.Count - 1);
			}
			int count = maxVisibleRows < 1 ? 1 : (maxVisibleRows > CycleCountdownHudLayout.CapsuleMaxVisibleRows ? CycleCountdownHudLayout.CapsuleMaxVisibleRows : maxVisibleRows);
			if (rows.Count > count)
				rows.RemoveRange(count, rows.Count - count);
			for (int i = 0; i < rows.Count; i++)
				rows[i].RowIndex = i;
			return rows;
		}

		private static int CompareHudRows(CycleHudRow left, CycleHudRow right)
		{
			if (left.HasPending != right.HasPending)
				return left.HasPending ? -1 : 1;
			if (left.HasPending)
			{
				if (left.IsOverdue != right.IsOverdue)
					return left.IsOverdue ? -1 : 1;
				int byRemaining = left.Remaining.CompareTo(right.Remaining);
				if (byRemaining != 0)
					return byRemaining;
				int byEnabled = left.EnabledOrder.CompareTo(right.EnabledOrder);
				if (byEnabled != 0)
					return byEnabled;
				int leftCreated = left.Display != null && left.Display.Task != null ? left.Display.Task.CreatedOrder : int.MaxValue;
				int rightCreated = right.Display != null && right.Display.Task != null ? right.Display.Task.CreatedOrder : int.MaxValue;
				int byCreated = leftCreated.CompareTo(rightCreated);
				if (byCreated != 0)
					return byCreated;
				int leftTarget = left.Display != null ? left.Display.TargetCycle : int.MaxValue;
				int rightTarget = right.Display != null ? right.Display.TargetCycle : int.MaxValue;
				int byTarget = leftTarget.CompareTo(rightTarget);
				if (byTarget != 0)
					return byTarget;
			}
			int byTemplate = string.CompareOrdinal(left.TemplateId ?? string.Empty, right.TemplateId ?? string.Empty);
			if (byTemplate != 0)
				return byTemplate;
			return string.CompareOrdinal(left.TaskId ?? string.Empty, right.TaskId ?? string.Empty);
		}

		internal static string BuildHudRowTitle(CycleHudRow row, int enabledTemplateCount)
		{
			if (row == null || row.Display == null || row.Display.Task == null)
				return "无待办";
			return string.IsNullOrEmpty(row.Display.Task.Title) ? "无待办" : row.Display.Task.Title;
		}

		internal static List<CycleTemplateTaskDisplay> CollectOverdueTemplateTasks(CycleTaskConfig config, int displayCycle)
		{
			var overdue = new List<CycleTemplateTaskDisplay>();
			List<CycleTemplateBoard> boards = BuildEnabledTemplateBoards(config, displayCycle);
			for (int i = 0; i < boards.Count; i++)
			{
				CycleTemplateBoard templateBoard = boards[i];
				if (templateBoard.Board == null)
					continue;
				for (int j = 0; j < templateBoard.Board.Tasks.Count; j++)
				{
					CycleTaskDisplay display = templateBoard.Board.Tasks[j];
					if (display == null || !display.IsPending || !display.IsOverdue)
						continue;
					overdue.Add(new CycleTemplateTaskDisplay
					{
						TemplateId = templateBoard.TemplateId,
						TemplateName = templateBoard.TemplateName,
						ShortName = templateBoard.ShortName,
						EnabledOrder = templateBoard.EnabledOrder,
						Display = display
					});
				}
			}
			overdue.Sort(CompareOverdueTemplateTasks);
			return overdue;
		}

		private static int CompareOverdueTemplateTasks(CycleTemplateTaskDisplay left, CycleTemplateTaskDisplay right)
		{
			int byRemaining = left.Display.Remaining.CompareTo(right.Display.Remaining);
			if (byRemaining != 0)
				return byRemaining;
			return left.EnabledOrder.CompareTo(right.EnabledOrder);
		}

		internal static CycleTaskBoard BuildEnabledSummaryBoard(CycleTaskConfig config, int displayCycle)
		{
			var summary = new CycleTaskBoard();
			List<CycleTemplateBoard> boards = BuildEnabledTemplateBoards(config, displayCycle);
			for (int i = 0; i < boards.Count; i++)
			{
				CycleTaskBoard board = boards[i].Board;
				if (board == null)
					continue;
				for (int j = 0; j < board.Tasks.Count; j++)
				{
					CycleTaskDisplay display = board.Tasks[j];
					if (display == null)
						continue;
					summary.Tasks.Add(display);
					if (!display.IsPending)
						continue;
					summary.HasPending = true;
					summary.PendingCount++;
					if (display.IsOverdue)
					{
						summary.HasOverduePending = true;
						summary.OverdueCount++;
					}
					if (summary.NearestPending == null || CompareDisplays(display, summary.NearestPending) < 0)
						summary.NearestPending = display;
				}
			}
			summary.HeaderColor = summary.NearestPending != null ? summary.NearestPending.Color : NeutralColor;
			return summary;
		}

		private static int CompareDisplays(CycleTaskDisplay left, CycleTaskDisplay right)
		{
			if (left.IsOverdue != right.IsOverdue)
				return left.IsOverdue ? -1 : 1;
			return left.Remaining.CompareTo(right.Remaining);
		}

		internal static string BuildDropdownTaskTitle(CycleTemplateTaskDisplay item, int enabledTemplateCount)
		{
			if (item == null || item.Display == null || item.Display.Task == null)
				return "无待办";
			string title = item.Display.Task.Title ?? string.Empty;
			if (enabledTemplateCount > 1 && !string.IsNullOrEmpty(item.ShortName))
				return "[" + item.ShortName + "] " + title;
			return title;
		}

		internal static string BuildCapsuleText(CycleTaskConfig config, CycleTaskBoard board)
		{
			if (board == null || board.NearestPending == null)
				return "无待办";
			CycleTaskDisplay nearest = board.NearestPending;
			if (nearest.IsOverdue)
				return "已到期 · " + nearest.Task.Title;
			string label = "未分类";
			CycleCategory category = config != null ? config.FindCategory(nearest.Task.CategoryId) : null;
			if (category != null)
				label = category.ShortLabel;
			return "[" + label + "] 剩 " + nearest.Remaining + " 周期 · " + nearest.Task.Title;
		}

		/// <summary>
		/// Compact countdown badge text for the left side of the HUD capsule.
		/// Overdue tasks collapse the displayed countdown to zero.
		/// </summary>
		internal static string BuildCapsuleCountdownText(CycleTaskBoard board)
		{
			if (board == null || board.NearestPending == null)
				return "空闲";
			CycleTaskDisplay nearest = board.NearestPending;
			if (nearest.IsOverdue)
				return "到期 0";
			return "剩 " + nearest.Remaining + " 周期";
		}

		/// <summary>Per-row capsule countdown; each aggregated pending task uses its own display.</summary>
		internal static string BuildHudRowCountdownText(CycleHudRow row)
		{
			if (row == null || !row.HasPending || row.Display == null)
				return "空闲";
			if (row.Display.IsOverdue || row.IsOverdue)
				return "到期 0";
			return "剩 " + row.Display.Remaining + " 周期";
		}

		/// <summary>
		/// Nearest pending task title shown on the right side of the HUD capsule.
		/// </summary>
		internal static string BuildCapsuleTitle(CycleTaskBoard board)
		{
			CycleTaskDisplay nearest = board != null ? board.NearestPending : null;
			if (nearest == null || nearest.Task == null || string.IsNullOrEmpty(nearest.Task.Title))
				return "无待办";
			return nearest.Task.Title;
		}

		/// <summary>
		/// Current local wall-clock time in fixed 24-hour HH:mm form, independent
		/// of the machine's culture settings.
		/// </summary>
		internal static string FormatCurrentTime24Hour(System.DateTime localTime)
		{
			return localTime.ToString("HH:mm", CultureInfo.InvariantCulture);
		}

		/// <summary>
		/// Compact countdown text for one row in the hover dropdown. Finished tasks
		/// show their final state and overdue pending tasks display zero.
		/// </summary>
		internal static string BuildDropdownCountdownText(CycleTaskDisplay display)
		{
			if (display == null)
				return "—";
			if (!display.IsPending)
			{
				bool completed = display.Task != null && display.Task.Status == CycleTaskStatus.Completed;
				return completed ? "已完成" : "已跳过";
			}
			if (display.IsOverdue)
				return "到期 0";
			return "剩 " + display.Remaining + " 周期";
		}

		internal static int OriginalTargetCycle(CycleTaskItem task)
		{
			if (task == null)
				return 0;
			return task.OriginalTargetCycle > 0 ? task.OriginalTargetCycle : task.TargetCycle;
		}

		/// <summary>
		/// Full recap copy for a completed task in the settings task list.
		/// Legacy records without a recorded completion cycle degrade gracefully.
		/// </summary>
		internal static string BuildCompletedSummary(CycleTaskItem task)
		{
			if (task == null || task.Status != CycleTaskStatus.Completed)
				return "已完成";
			int snoozes = Math.Max(0, task.SnoozeCount);
			if (!task.CompletedAtCycle.HasValue || task.CompletedAtCycle.Value <= 0)
				return snoozes > 0 ? "已完成（延期" + snoozes.ToString(CultureInfo.InvariantCulture) + "次）" : "已完成";
			string actual = task.CompletedAtCycle.Value.ToString(CultureInfo.InvariantCulture);
			string original = OriginalTargetCycle(task).ToString(CultureInfo.InvariantCulture);
			string recap = "已完成 · 实际第" + actual + "周期（原定" + original;
			if (snoozes > 0)
				recap += " / 延期" + snoozes.ToString(CultureInfo.InvariantCulture) + "次";
			return recap + "）";
		}

		/// <summary>
		/// Compact single-line recap for the hover dropdown metadata column.
		/// </summary>
		internal static string BuildCompletedCompactSummary(CycleTaskItem task)
		{
			if (task == null || task.Status != CycleTaskStatus.Completed)
				return "已完成";
			int snoozes = Math.Max(0, task.SnoozeCount);
			if (!task.CompletedAtCycle.HasValue || task.CompletedAtCycle.Value <= 0)
				return snoozes > 0 ? "已完成 · 延" + snoozes.ToString(CultureInfo.InvariantCulture) + "次" : "已完成";
			string actual = task.CompletedAtCycle.Value.ToString(CultureInfo.InvariantCulture);
			if (snoozes > 0)
				return "第" + actual + "完 · 延" + snoozes.ToString(CultureInfo.InvariantCulture) + "次";
			return "第" + actual + "周期完";
		}
	}

	/// <summary>
	/// Pure hover state machine for the capsule + bridge + dropdown hover region.
	/// Callers must feed Time.unscaledDeltaTime and treat the capsule, bridge and
	/// dropdown union as <c>insideAnyRegion</c>. Leaving starts a 0.5s countdown;
	/// returning inside at any time cancels it immediately.
	/// </summary>
	internal sealed class HoverCloseStateMachine
	{
		private float closeDelaySeconds;

		internal bool IsOpen { get; private set; }
		internal bool IsClosePending => IsOpen && ElapsedAway > 0f && ElapsedAway < closeDelaySeconds;
		internal float ElapsedAway { get; private set; }
		internal float RemainingDelay => IsOpen ? Math.Max(0f, closeDelaySeconds - ElapsedAway) : 0f;
		internal float CloseDelaySeconds => closeDelaySeconds;

		internal HoverCloseStateMachine(float closeDelaySeconds = CycleTaskCalculator.HoverCloseDelaySeconds)
		{
			this.closeDelaySeconds = closeDelaySeconds > 0f ? closeDelaySeconds : CycleTaskCalculator.HoverCloseDelaySeconds;
		}

		/// <summary>Pointer entered the unified hover region. Returns true when opening.</summary>
		internal bool Enter()
		{
			ElapsedAway = 0f;
			if (IsOpen)
				return false;
			IsOpen = true;
			return true;
		}

		/// <summary>Pointer stayed inside; always cancels a pending close countdown.</summary>
		internal void Stay()
		{
			if (IsOpen)
				ElapsedAway = 0f;
		}

		/// <summary>
		/// Advance one frame. Returns true only when the state transitioned to closed
		/// this frame. When inside any region the dropdown opens/stays open and the
		/// close timer resets to zero.
		/// </summary>
		internal bool Tick(bool insideAnyRegion, float unscaledDeltaSeconds)
		{
			if (insideAnyRegion)
			{
				Stay();
				return false;
			}
			if (!IsOpen)
			{
				ElapsedAway = 0f;
				return false;
			}
			float delta = unscaledDeltaSeconds > 0f && !float.IsNaN(unscaledDeltaSeconds) ? unscaledDeltaSeconds : 0f;
			ElapsedAway += delta;
			if (ElapsedAway + 0.00001f >= closeDelaySeconds)
			{
				IsOpen = false;
				ElapsedAway = 0f;
				return true;
			}
			return false;
		}

		internal void ForceClose()
		{
			IsOpen = false;
			ElapsedAway = 0f;
		}
	}
}
