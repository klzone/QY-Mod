using HarmonyLib;
using KMod;
using PeterHan.PLib.Core;

namespace OniPlus.Platform
{
	/// <summary>
	/// OniPlus mod entry point loaded by the game through KMod.UserMod2.
	/// </summary>
	public sealed class OniPlusMod : UserMod2
	{
		public override void OnLoad(Harmony harmony)
		{
			base.OnLoad(harmony);
			PUtil.InitLibrary(false);
			UnityEngine.Debug.Log("[OniPlus] P0.5 prototype loaded.");
		}
	}
}
