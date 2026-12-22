using System;
using System.Collections.Generic;
using System.Reflection;
using KMod;
using UnityEngine;

namespace OniPlus.Blueprints
{
	internal sealed class BlueprintModStatus
	{
		public bool ExpandedEnabled;
		public bool ExpandedAssemblyLoaded;
		public string ExpandedVersion = "未知";
		public bool VersionMismatch;
		public bool HasConflict;
		public readonly List<string> OtherBlueprintMods = new List<string>();
		public string Summary = "Blueprints Expanded: 检测中";
		public string ConflictSummary = "冲突检测：检测中";
	}

	/// <summary>
	/// Detects Blueprints Expanded (BlueprintsV2) and other blueprint mods using the loaded
	/// assemblies and Global.Instance.modManager.mods. Never throws to the caller.
	/// </summary>
	internal static class BlueprintModDetector
	{
		internal const string ExpectedExpandedVersion = "7.9.2";
		internal const string ExpandedAssemblyName = "BlueprintsV2";

		private const int ExpectedMajor = 7;
		private const int ExpectedMinor = 9;
		private const int ExpectedBuild = 2;

		private static string lastLoggedState;

		internal static BlueprintModStatus Detect()
		{
			var status = new BlueprintModStatus();
			try
			{
				Mod expandedMod = null;
				KMod.Manager manager = Global.Instance != null ? Global.Instance.modManager : null;
				List<Mod> mods = manager != null ? manager.mods : null;
				if (mods != null)
				{
					foreach (Mod mod in mods)
					{
						if (mod == null)
							continue;
						string title = SafeTitle(mod);
						string staticId = mod.staticID ?? string.Empty;
						if (IsExpandedMod(staticId, title))
						{
							if (expandedMod == null)
								expandedMod = mod;
							continue;
						}
						if (IsEnabled(mod) && LooksLikeBlueprintMod(staticId, title))
						{
							string desc = string.IsNullOrEmpty(title) ? staticId : title + " (" + staticId + ")";
							status.OtherBlueprintMods.Add(desc);
						}
					}
				}

				Assembly asm = FindLoadedAssembly(ExpandedAssemblyName);
				status.ExpandedAssemblyLoaded = asm != null;
				bool modMarkedEnabled = expandedMod != null && IsEnabled(expandedMod);
				if (asm != null)
				{
					Version version = asm.GetName().Version;
					status.ExpandedVersion = FormatVersion(version);
					status.VersionMismatch = !MatchesBaseline(version);
					status.ExpandedEnabled = true;
				}
				else if (expandedMod != null)
				{
					string packagedVersion = expandedMod.packagedModInfo != null ? expandedMod.packagedModInfo.version : null;
					status.ExpandedVersion = string.IsNullOrEmpty(packagedVersion) ? "未知" : packagedVersion;
					status.ExpandedEnabled = false;
				}

				status.HasConflict = status.OtherBlueprintMods.Count > 0;

				if (!status.ExpandedAssemblyLoaded)
				{
					status.Summary = modMarkedEnabled
						? "Blueprints Expanded: 已启用但程序集未加载（探针禁用）"
						: "Blueprints Expanded: 未检测到（探针禁用）";
					status.ConflictSummary = status.HasConflict
						? "多蓝图 Mod：检测到 " + string.Join("、", status.OtherBlueprintMods.ToArray()) + "，缺少已加载的 Expanded"
						: "冲突检测：未发现其他已启用蓝图 Mod";
				}
				else
				{
					string versionNote = status.VersionMismatch
						? "（实际版本与基线 " + ExpectedExpandedVersion + " 不一致，已告警）"
						: "（匹配基线 " + ExpectedExpandedVersion + "）";
					status.Summary = "Blueprints Expanded: " + status.ExpandedVersion + versionNote;
					status.ConflictSummary = status.HasConflict
						? "多蓝图 Mod 共存：" + string.Join("、", status.OtherBlueprintMods.ToArray()) + "；已优先 Expanded，请禁用其他蓝图 Mod"
						: "冲突检测：未发现其他已启用蓝图 Mod";
				}

				string logKey = status.Summary + "|" + status.ConflictSummary;
				if (!string.Equals(logKey, lastLoggedState, StringComparison.Ordinal))
				{
					lastLoggedState = logKey;
					if (status.ExpandedAssemblyLoaded && status.VersionMismatch)
						Debug.LogWarning("[OniPlus] " + status.Summary);
					if (!status.ExpandedAssemblyLoaded)
						Debug.LogWarning("[OniPlus] " + status.Summary + "；探针 A/B 已禁用。");
					if (status.HasConflict)
						Debug.LogWarning("[OniPlus] " + status.ConflictSummary);
					Debug.Log("[OniPlus] 蓝图 Mod 探测：" + status.Summary + "；" + status.ConflictSummary);
				}
			}
			catch (Exception ex)
			{
				status.ExpandedEnabled = false;
				status.ExpandedAssemblyLoaded = false;
				status.Summary = "Blueprints Expanded: 检测异常（探针禁用）";
				status.ConflictSummary = "冲突检测异常: " + ex.GetType().Name + ": " + ex.Message;
				Debug.LogError("[OniPlus] 蓝图 Mod 探测异常: " + ex);
			}
			return status;
		}

		private static bool IsExpandedMod(string staticId, string title)
		{
			if (string.Equals(staticId, ExpandedAssemblyName, StringComparison.OrdinalIgnoreCase))
				return true;
			if (string.IsNullOrEmpty(title))
				return false;
			return title.IndexOf("blueprints expanded", StringComparison.OrdinalIgnoreCase) >= 0
				|| title.IndexOf("blueprints v2", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static bool LooksLikeBlueprintMod(string staticId, string title)
		{
			string combined = (staticId ?? string.Empty) + " " + (title ?? string.Empty);
			return combined.IndexOf("blueprint", StringComparison.OrdinalIgnoreCase) >= 0
				|| combined.IndexOf("蓝图", StringComparison.Ordinal) >= 0;
		}

		private static bool IsEnabled(Mod mod)
		{
			try
			{
				if (!mod.enabled)
					return false;
				return mod.IsEnabledForActiveDlc();
			}
			catch
			{
				return false;
			}
		}

		private static string SafeTitle(Mod mod)
		{
			try
			{
				return mod.title ?? string.Empty;
			}
			catch
			{
				return string.Empty;
			}
		}

		internal static Assembly FindLoadedAssembly(string assemblyName)
		{
			try
			{
				foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
				{
					if (asm == null || asm.IsDynamic)
						continue;
					try
					{
						if (string.Equals(asm.GetName().Name, assemblyName, StringComparison.Ordinal))
							return asm;
					}
					catch
					{
						// Ignore assemblies whose metadata cannot be inspected.
					}
				}
			}
			catch
			{
				// Ignore polling failures and let the caller degrade safely.
			}
			return null;
		}

		private static bool MatchesBaseline(Version version)
		{
			return version != null && version.Major == ExpectedMajor && version.Minor == ExpectedMinor && version.Build == ExpectedBuild;
		}

		private static string FormatVersion(Version version)
		{
			if (version == null)
				return "未知";
			if (version.Revision > 0)
				return version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;
			return version.Major + "." + version.Minor + "." + version.Build;
		}
	}
}
