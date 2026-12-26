using System;
using System.Collections;
using System.Reflection;
using OniPlus.CycleCountdown;
using OniPlus.UI;
using TMPro;

namespace OniPlus.Platform
{
	/// <summary>
	/// Prevents the global hotkey from stealing input while any TMP input field or editing
	/// KScreen (including game KInputField) is focused. Never throws to the caller.
	/// </summary>
	internal static class InputFocusGuard
	{
		private static readonly FieldInfo ScreenStackField = typeof(KScreenManager).GetField("screenStack", BindingFlags.Instance | BindingFlags.NonPublic);
		private static readonly PropertyInfo ScreenEditingProperty = typeof(KScreen).GetProperty("isEditing", BindingFlags.Instance | BindingFlags.NonPublic);

		internal static bool IsTextEditing()
		{
			try
			{
				if (CycleCountdownSettingsScreen.IsInputFocused())
					return true;
				if (OniPlusMainScreen.IsSearchInputFocused())
					return true;
				UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
				if (eventSystem != null && eventSystem.currentSelectedGameObject != null)
				{
					TMP_InputField selectedInput = eventSystem.currentSelectedGameObject.GetComponent<TMP_InputField>();
					if (selectedInput != null && selectedInput.isFocused)
						return true;
				}
				KScreenManager manager = KScreenManager.Instance;
				if (manager != null && ScreenStackField != null && ScreenEditingProperty != null)
				{
					IList stack = ScreenStackField.GetValue(manager) as IList;
					if (stack != null)
					{
						for (int i = 0; i < stack.Count; i++)
						{
							object screen = stack[i];
							if (screen is KScreen && ScreenEditingProperty.GetValue(screen) is bool editing && editing)
								return true;
						}
					}
				}
			}
			catch
			{
				// Never interfere with normal input on reflection failure.
			}
			return false;
		}
	}
}
