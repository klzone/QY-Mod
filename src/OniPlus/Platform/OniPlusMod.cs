using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using KMod;
using OniPlus.Blueprints;
using OniPlus.Content;
using OniPlus.CycleCountdown;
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
				string installDir = null;
				string assemblyPath = Assembly.GetExecutingAssembly().Location;
				if (!string.IsNullOrEmpty(assemblyPath))
					installDir = Path.GetDirectoryName(assemblyPath);
				if (string.IsNullOrEmpty(installDir))
					installDir = !string.IsNullOrEmpty(path) ? path : (mod != null ? mod.ContentPath : null);
				ContentPackLocator.SetModInstallDir(installDir);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 记录 ModInstallDir 失败: " + ex.Message);
			}
			try
			{
				PActionManager actionManager = new PActionManager();
				TogglePanelAction = actionManager.CreateAction(
					"OniPlus.togglePrototypePanel",
					new LocString("OniPlus 知识与蓝图中心"),
					new PKeyBinding(KKeyCode.O, Modifier.Alt));
				Debug.Log("[OniPlus] 已注册 PLib 快捷键 OniPlus.togglePrototypePanel（默认 Alt+O，知识与蓝图中心）。");
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 注册 PLib 快捷键失败: " + ex);
			}
			try
			{
				harmony.PatchAll(Assembly.GetExecutingAssembly());
				Debug.Log("[OniPlus] P2 loaded (Knowledge + Blueprint Center, panel hotkey Alt+O).");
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
				if (InputFocusGuard.IsTextEditing())
					return true;
				PAction action = OniPlusMod.TogglePanelAction;
				if (action == null)
					return true;
				if (e.TryConsume(action.GetKAction()))
				{
					OniPlusMainScreen.Toggle();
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

	/// <summary>
	/// Creates the HUD entry icon only for an active colony Game. The button is parented to
	/// GameScreenManager.ssOverlayCanvas and is destroyed together with the colony Game.
	/// </summary>
	[HarmonyPatch(typeof(Game), "OnSpawn")]
	internal static class GameOnSpawnPatch
	{
		[HarmonyPostfix]
		private static void Postfix()
		{
			try
			{
				OniPlusHudButton.EnsureCreated();
				CycleCountdownHud.EnsureCreated();
				CycleCountdownHudGuard.EnsureAttached();
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 殖民地 HUD 入口初始化异常: " + ex);
			}
		}
	}

	[HarmonyPatch(typeof(Game), "OnCleanUp")]
	internal static class GameOnCleanUpPatch
	{
		[HarmonyPrefix]
		private static void Prefix()
		{
			try
			{
				OniPlusHudButton.DestroyInstance();
				CycleCountdownHudGuard.Detach();
				CycleCountdownHud.DestroyInstance();
				OniPlusPinnedImageOverlay.DestroyInstance();
				BlueprintSchematicRenderer.ClearCache();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 清理殖民地 HUD 入口异常: " + ex.Message);
			}
		}
	}
}
