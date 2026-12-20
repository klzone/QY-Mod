using System;
using System.Reflection;
using HarmonyLib;
using KMod;
using OniPlus.UI;
using PeterHan.PLib.Actions;
using PeterHan.PLib.Core;
using UnityEngine;

namespace OniPlus.Platform
{
	/// <summary>
	/// OniPlus mod entry point loaded by the game through KMod.UserMod2.
	/// </summary>
	public sealed class OniPlusMod : UserMod2
	{
		internal static PAction TogglePanelAction { get; private set; }

		public override void OnLoad(Harmony harmony)
		{
			base.OnLoad(harmony);
			PUtil.InitLibrary();
			try
			{
				PActionManager actionManager = new PActionManager();
				TogglePanelAction = actionManager.CreateAction(
					"OniPlus.togglePrototypePanel",
					new LocString("OniPlus 原型面板"),
					new PKeyBinding(KKeyCode.O, Modifier.Alt));
				Debug.Log("[OniPlus] 已注册 PLib 快捷键 OniPlus.togglePrototypePanel（默认 Alt+O）。");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 注册 PLib 快捷键失败: " + ex);
			}
			try
			{
				harmony.PatchAll(Assembly.GetExecutingAssembly());
				Debug.Log("[OniPlus] P0.5 prototype loaded (panel hotkey Alt+O).");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 应用 Harmony 按键补丁失败: " + ex);
			}
		}
	}

	/// <summary>
	/// Minimal in-colony key listener. Game.Instance is null on the main menu, so the
	/// hotkey is ignored there; PlayerController.OnKeyDown is the shared in-game input path.
	/// </summary>
	[HarmonyPatch(typeof(PlayerController), nameof(PlayerController.OnKeyDown))]
	internal static class PlayerControllerOnKeyDownPatch
	{
		[HarmonyPrefix]
		private static bool Prefix(KButtonEvent e)
		{
			try
			{
				if (Game.Instance == null || e == null || e.Consumed)
					return true;
				PAction action = OniPlusMod.TogglePanelAction;
				if (action == null)
					return true;
				if (e.TryConsume(action.GetKAction()))
				{
					OniPlusPrototypeScreen.Toggle();
					return false;
				}
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 面板快捷键处理异常: " + ex);
			}
			return true;
		}
	}
}
