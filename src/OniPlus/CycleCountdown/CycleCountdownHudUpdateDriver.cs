using UnityEngine;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Independent update ticker for the countdown HUD. It stays active on the
	/// overlay canvas even if the HUD root is deactivated externally, so runtime
	/// recovery can re-enable the capsule and canvas on the next frame.
	/// </summary>
	internal sealed class CycleCountdownHudUpdateDriver : MonoBehaviour
	{
		internal CycleCountdownHud Owner;

		private void Update()
		{
			CycleCountdownHud owner = Owner;
			if (owner != null)
				owner.UpdateFrame();
		}
	}
}
