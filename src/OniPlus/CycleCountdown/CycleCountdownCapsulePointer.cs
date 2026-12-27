using UnityEngine;
using UnityEngine.EventSystems;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// UGUI pointer bridge for the countdown capsule. Left-button press, drag,
	/// and release are routed through EventSystem so the capsule consumes the
	/// pointer before underlying world or toolbar input.
	/// </summary>
	internal sealed class CycleCountdownCapsulePointer : MonoBehaviour,
		IPointerDownHandler, IDragHandler, IPointerUpHandler
	{
		private CycleCountdownHud hud;

		internal void Bind(CycleCountdownHud owner)
		{
			hud = owner;
		}

		public void OnPointerDown(PointerEventData eventData)
		{
			if (hud != null)
				hud.HandleCapsulePointerDown(eventData);
		}

		public void OnDrag(PointerEventData eventData)
		{
			if (hud != null)
				hud.HandleCapsulePointerDrag(eventData);
		}

		public void OnPointerUp(PointerEventData eventData)
		{
			if (hud != null)
				hud.HandleCapsulePointerUp(eventData);
		}

		private void OnApplicationFocus(bool hasFocus)
		{
			if (!hasFocus && hud != null)
				hud.ClearPointerState();
		}

		private void OnDisable()
		{
			if (hud != null)
				hud.ClearPointerState();
		}
	}
}
