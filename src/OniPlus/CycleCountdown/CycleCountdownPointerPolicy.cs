using System;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Pure pointer-gating policy for the cycle countdown HUD. Unity EventSystem
	/// already dispatches capsule pointer events to the topmost valid graphic, so
	/// pointer down/drag/up only reject explicit modal/fullscreen states. A second
	/// RaycastAll check is advisory for hover-close behavior and must never veto
	/// an otherwise valid capsule pointer. Kept engine-independent for unit tests.
	/// </summary>
	internal static class CycleCountdownPointerPolicy
	{
		internal static bool IsExplicitModalBlocked(
			bool mainPanelOpen,
			bool settingsOpen,
			bool decisionOpen,
			bool pauseScreenActive,
			bool managementFullscreenActive)
		{
			return mainPanelOpen || settingsOpen || decisionOpen
				|| pauseScreenActive || managementFullscreenActive;
		}

		internal static bool ShouldAcceptCapsulePointer(bool explicitModalBlocked)
		{
			return !explicitModalBlocked;
		}

		/// <summary>
		/// Conservative overload used by tests to pin the EventSystem ownership contract:
		/// arbitrary additional RaycastAll hits (foreign transparent siblings or own
		/// child graphics) do not block a pointer already routed to the capsule.
		/// </summary>
		internal static bool ShouldAcceptCapsulePointer(
			bool explicitModalBlocked,
			bool raycastAllContainsOtherOrOwnChildHits)
		{
			return !explicitModalBlocked;
		}

		/// <summary>
		/// Hover-close only treats the first non-HUD graphic in the ordered RaycastAll
		/// result as real coverage. Any hit inside the HUD root hierarchy is self-owned.
		/// </summary>
		internal static bool IsPointerCoveredByForeignUi(
			bool raycastHasHit,
			bool firstValidHitIsOwnHierarchy)
		{
			if (!raycastHasHit)
				return false;
			return !firstValidHitIsOwnHierarchy;
		}

		internal static bool ShouldCloseHoverForForeignCoverage(
			bool explicitModalBlocked,
			bool pointerCoveredByForeignUi)
		{
			return explicitModalBlocked || pointerCoveredByForeignUi;
		}
	}
}
