using System.Collections.Generic;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Result flags passed from the pure reminder planner to the Unity presentation layer.
	/// </summary>
	internal struct CycleReminderDecision
	{
		public bool FlashCapsule;
		public bool OpenDecision;
		public bool PauseGame;
		public bool Deferred;
	}

	/// <summary>
	/// Pure due-reminder coordinator. It prevents popup storms, defers NewDay reminders
	/// while the settings window is open, and distinguishes deferred NewDay reminders
	/// (auto-open + pause after settings close) from overdue tasks newly added or edited
	/// in settings (flash only; click the capsule to process).
	/// </summary>
	internal sealed class CycleReminderPlanner
	{
		internal bool SettingsOpen { get; private set; }
		internal bool DecisionOpen { get; private set; }
		internal bool HasDeferredNewDayReminder { get; private set; }
		internal int LastPromptedDisplayCycle { get; private set; } = int.MinValue;

		internal void SetSettingsOpen(bool open)
		{
			SettingsOpen = open;
		}

		internal void OnDecisionOpened()
		{
			DecisionOpen = true;
		}

		internal void OnDecisionClosed(CycleTaskBoard board)
		{
			DecisionOpen = false;
			if (board == null || !board.HasOverduePending)
				HasDeferredNewDayReminder = false;
		}

		/// <summary>
		/// Called at game start and on every GameHashes.NewDay / cycle change. A settings
		/// window suppresses pause and popup; a deferred NewDay reminder is handled when
		/// settings closes. A decision already open is never duplicated.
		/// </summary>
		internal CycleReminderDecision OnCycleCheck(CycleTaskBoard board, int displayCycle, bool isInitialCheck = false)
		{
			var decision = new CycleReminderDecision();
			bool hasOverdue = board != null && board.HasOverduePending;
			decision.FlashCapsule = hasOverdue;
			if (!hasOverdue)
			{
				HasDeferredNewDayReminder = false;
				return decision;
			}
			if (SettingsOpen)
			{
				HasDeferredNewDayReminder = true;
				decision.Deferred = true;
				return decision;
			}
			if (DecisionOpen)
				return decision;
			if (!isInitialCheck && LastPromptedDisplayCycle == displayCycle)
				return decision;
			LastPromptedDisplayCycle = displayCycle;
			decision.OpenDecision = true;
			decision.PauseGame = true;
			return decision;
		}

		/// <summary>
		/// Called once when the settings screen has fully deactivated. Only a deferred
		/// NewDay check opens the decision window and requests pause. Newly added overdue
		/// tasks leave OpenDecision false so the capsule flashes until clicked.
		/// </summary>
		internal CycleReminderDecision OnSettingsClosed(CycleTaskBoard board, int displayCycle)
		{
			var decision = new CycleReminderDecision();
			SettingsOpen = false;
			bool hasOverdue = board != null && board.HasOverduePending;
			decision.FlashCapsule = hasOverdue;
			if (!hasOverdue)
			{
				HasDeferredNewDayReminder = false;
				return decision;
			}
			if (!HasDeferredNewDayReminder)
				return decision;
			HasDeferredNewDayReminder = false;
			if (DecisionOpen || LastPromptedDisplayCycle == displayCycle)
				return decision;
			LastPromptedDisplayCycle = displayCycle;
			decision.OpenDecision = true;
			decision.PauseGame = true;
			return decision;
		}
	}
}
