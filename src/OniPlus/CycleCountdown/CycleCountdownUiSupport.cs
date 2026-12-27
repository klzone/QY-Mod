using OniPlus.Content;
using UnityEngine;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Thin Unity boundary helpers for the pure cycle countdown layer. All cycle
	/// alignment, color math and task state live in CycleTaskCalculator and
	/// CycleTaskStore; this file only converts types and reads the game clock.
	/// </summary>
	internal static class CycleCountdownUiSupport
	{
		internal static int GetDisplayCycle()
		{
			int displayCycle;
			if (TryGetDisplayCycle(out displayCycle))
				return displayCycle;
			return 1;
		}

		internal static bool TryGetDisplayCycle(out int displayCycle)
		{
			displayCycle = 1;
			try
			{
				GameClock clock = GameClock.Instance;
				if (clock != null)
				{
					displayCycle = CycleTaskCalculator.DisplayCycleFromRaw(clock.GetCycle());
					return true;
				}
			}
			catch
			{
				// The clock is unavailable; callers fall back to a null completion cycle.
			}
			return false;
		}

		internal static Color ToColor(CycleRgb rgb, float alpha = 1f)
		{
			return new Color(rgb.R, rgb.G, rgb.B, alpha);
		}

		internal static Color WithAlpha(Color color, float alpha)
		{
			color.a = alpha;
			return color;
		}

		internal static CycleTaskStore LoadStore()
		{
			return CycleTaskStore.Load(ContentPackLocator.GetAppRoot);
		}

		internal static string FormatCycle(int cycle)
		{
			return cycle.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		internal static void DestroyChildren(Transform parent)
		{
			if (parent == null)
				return;
			for (int i = parent.childCount - 1; i >= 0; i--)
			{
				Transform child = parent.GetChild(i);
				if (child == null)
					continue;
				GameObject childObject = child.gameObject;
				childObject.SetActive(false);
				Object.Destroy(childObject);
			}
		}
	}
}
