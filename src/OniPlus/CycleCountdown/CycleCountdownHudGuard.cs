using System;
using UnityEngine;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Lightweight colony-session guard attached to Game.Instance. It watches
	/// GameHashes.NewDay and rebuilds the countdown HUD every two display cycles,
	/// replays a deferred rebuild once drag/hover/modal states clear, and runs a
	/// low-frequency unscaled-time health check that self-heals a missing or
	/// broken HUD. Removed cleanly by Game.OnCleanUp.
	/// </summary>
	internal sealed class CycleCountdownHudGuard : MonoBehaviour
	{
		private static CycleCountdownHudGuard Instance;

		private int newDaySubscription = -1;
		private bool subscribedOnce;
		private int lastReloadDisplayCycle;
		private bool pendingReload;
		private bool lastKnownHudVisible = true;
		private float lastHealthCheckTime;
		private bool cleanedUp;
		private bool healthFailureLogged;

		internal static void EnsureAttached()
		{
			try
			{
				Game game = Game.Instance;
				if (game == null || game.gameObject == null)
					return;
				CycleCountdownHudGuard existing = Instance;
				if (existing != null && existing.gameObject != null && !existing.cleanedUp)
				{
					existing.SubscribeNewDay();
					existing.RefreshVisibilityCache();
					return;
				}
				Instance = null;
				CycleCountdownHudGuard guard = game.gameObject.AddComponent<CycleCountdownHudGuard>();
				guard.lastHealthCheckTime = Time.unscaledTime;
				guard.lastReloadDisplayCycle = CycleCountdownUiSupport.GetDisplayCycle();
				guard.RefreshVisibilityCache();
				Instance = guard;
				guard.SubscribeNewDay();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD guard attach warning: " + ex.Message);
			}
		}

		internal static void Detach()
		{
			CycleCountdownHudGuard guard = Instance;
			Instance = null;
			if (guard == null)
				return;
			try { guard.CleanupInternal(); } catch { }
			try
			{
				if (guard != null && guard.gameObject != null)
					UnityEngine.Object.Destroy(guard);
			}
			catch
			{
				// Best-effort cleanup of the HUD guard.
			}
		}

		internal static void NotifyReloaded()
		{
			CycleCountdownHudGuard guard = Instance;
			if (guard == null || guard.cleanedUp)
				return;
			guard.lastReloadDisplayCycle = CycleCountdownUiSupport.GetDisplayCycle();
			guard.pendingReload = false;
		}

		private void SubscribeNewDay()
		{
			if (cleanedUp || newDaySubscription >= 0 || (subscribedOnce && GameClock.Instance == null))
				return;
			try
			{
				GameClock clock = GameClock.Instance;
				if (clock == null)
					return;
				newDaySubscription = clock.Subscribe((int)GameHashes.NewDay, OnNewDay);
				subscribedOnce = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD guard NewDay subscription failed: " + ex.Message);
			}
		}

		private void OnNewDay(object data)
		{
			if (cleanedUp)
				return;
			try
			{
				RefreshVisibilityCache();
				if (!lastKnownHudVisible)
				{
					pendingReload = false;
					return;
				}
				int currentCycle = CycleCountdownUiSupport.GetDisplayCycle();
				if (!CycleHudReloadPolicy.ShouldReloadForCycle(currentCycle, lastReloadDisplayCycle))
					return;
				// Rebuild from Update so the HUD never unsubscribes itself while the
				// GameClock is still dispatching NewDay to other listeners.
				pendingReload = true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD guard NewDay warning: " + ex.Message);
			}
		}

		private void RefreshVisibilityCache()
		{
			CycleCountdownHud hud = CycleCountdownHud.CurrentInstance;
			if (hud != null)
				lastKnownHudVisible = hud.IsHudVisibleConfigured;
		}

		private void Update()
		{
			if (cleanedUp)
				return;
			try
			{
				if (newDaySubscription < 0)
					SubscribeNewDay();
				RefreshVisibilityCache();
				int currentCycle = CycleCountdownUiSupport.GetDisplayCycle();
				CycleCountdownHud hud = CycleCountdownHud.CurrentInstance;
				bool visible = hud != null ? hud.IsHudVisibleConfigured : lastKnownHudVisible;
				if (!visible)
					pendingReload = false;
				bool due = pendingReload || CycleHudReloadPolicy.ShouldReloadForCycle(currentCycle, lastReloadDisplayCycle);
				bool busy = due && hud != null && hud.IsReloadBusy;
				CycleHudReloadAction action = CycleHudReloadPolicy.PlanCycleReload(
					currentCycle, lastReloadDisplayCycle, visible, busy, pendingReload);
				if (action == CycleHudReloadAction.Defer)
				{
					pendingReload = true;
				}
				else if (action == CycleHudReloadAction.Reload)
				{
					string reason = pendingReload ? "pending-cycle" : "cycle";
					CycleCountdownHud.ForceReloadHud(reason);
					lastReloadDisplayCycle = currentCycle;
					pendingReload = false;
				}
				float now = Time.unscaledTime;
				if (CycleHudReloadPolicy.ShouldRunHealthCheck(now, lastHealthCheckTime))
				{
					lastHealthCheckTime = now;
					RunHealthCheck();
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] CycleCountdown HUD guard update warning: " + ex.Message);
			}
		}

		private void RunHealthCheck()
		{
			CycleCountdownHud hud = CycleCountdownHud.CurrentInstance;
			bool visible = hud != null ? hud.IsHudVisibleConfigured : lastKnownHudVisible;
			if (!CycleHudReloadPolicy.ShouldCheckHealth(visible, CycleCountdownHud.IsNativeModalState()))
				return;
			if (!IsOverlayCanvasAvailable())
				return;
			CycleHudHealthSnapshot snapshot = CycleCountdownHud.CaptureHealthSnapshot();
			string issue = CycleHudReloadPolicy.DescribeHealthIssue(snapshot);
			if (string.IsNullOrEmpty(issue))
			{
				healthFailureLogged = false;
				return;
			}
			CycleCountdownHud rebuilt = CycleCountdownHud.ForceReloadHud("health:" + issue);
			if (rebuilt != null)
			{
				lastReloadDisplayCycle = CycleCountdownUiSupport.GetDisplayCycle();
				pendingReload = false;
				healthFailureLogged = false;
				Debug.LogWarning("[OniPlus] CycleCountdown HUD health self-heal: " + issue);
			}
			else if (!healthFailureLogged)
			{
				healthFailureLogged = true;
				Debug.LogWarning("[OniPlus] CycleCountdown HUD health self-heal failed: " + issue);
			}
		}

		private static bool IsOverlayCanvasAvailable()
		{
			GameScreenManager manager = GameScreenManager.Instance;
			if (manager == null || manager.ssOverlayCanvas == null)
				return false;
			return manager.ssOverlayCanvas.gameObject != null && manager.ssOverlayCanvas.gameObject.activeInHierarchy;
		}

		private void CleanupInternal()
		{
			cleanedUp = true;
			pendingReload = false;
			if (newDaySubscription >= 0)
			{
				try
				{
					GameClock clock = GameClock.Instance;
					if (clock != null)
						clock.Unsubscribe(newDaySubscription);
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[OniPlus] CycleCountdown HUD guard NewDay unsubscription warning: " + ex.Message);
				}
				newDaySubscription = -1;
			}
		}

		private void OnDestroy()
		{
			if (ReferenceEquals(Instance, this))
				Instance = null;
			if (!cleanedUp)
				CleanupInternal();
		}
	}
}
