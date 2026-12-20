using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniPlus.Blueprints
{
	internal sealed class BlueprintFileEntry
	{
		public string FilePath = string.Empty;
		public string FileName = string.Empty;
		public string FriendlyName = string.Empty;
		public int Version = -1;
		public int BuildingCount;
		public int SettingsCount;
		public bool Valid;
		public string Error = string.Empty;
	}

	/// <summary>
	/// Read-only scanner for the user's blueprints directory. Parses v3 JSON .blueprint
	/// files (top-level only, never recursive) and reports file metadata for the panel.
	/// </summary>
	internal static class BlueprintFileProbe
	{
		internal const string ManagedProbeFolderName = "OniPlus-P05-Probe";

		/// <summary>
		/// Resolves the user's blueprints folder as the sibling "blueprints" of the parent
		/// of KMod.Manager.GetDirectory() (which returns .../mods/). Falls back to the
		/// platform default if the game manager is unavailable.
		/// </summary>
		internal static string GetBlueprintDirectory()
		{
			try
			{
				string modsDir = KMod.Manager.GetDirectory();
				if (!string.IsNullOrEmpty(modsDir))
				{
					string trimmed = modsDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
					string root = Path.GetDirectoryName(trimmed);
					if (!string.IsNullOrEmpty(root))
						return Path.Combine(root, "blueprints");
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 通过 KMod.Manager.GetDirectory() 获取蓝图目录失败，使用平台默认路径: " + ex.Message);
			}
			return GetFallbackBlueprintDirectory();
		}

		private static string GetFallbackBlueprintDirectory()
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			{
				string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
				return Path.Combine(documents, "Klei", "OxygenNotIncluded", "blueprints");
			}
			if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
				return Path.Combine(home, "Library", "Application Support", "unity.Klei.Oxygen Not Included", "blueprints");
			return Path.Combine(home, ".config", "unity3d", "Klei", "Oxygen Not Included", "blueprints");
		}

		internal static List<BlueprintFileEntry> Scan(out string error)
		{
			var entries = new List<BlueprintFileEntry>();
			error = string.Empty;
			string directory;
			try
			{
				directory = GetBlueprintDirectory();
			}
			catch (Exception ex)
			{
				error = "无法解析蓝图目录: " + ex.Message;
				return entries;
			}

			try
			{
				if (!Directory.Exists(directory))
				{
					error = "蓝图目录不存在: " + directory;
					return entries;
				}
				string[] files = Directory.GetFiles(directory, "*.blueprint", SearchOption.TopDirectoryOnly);
				Array.Sort(files, StringComparer.OrdinalIgnoreCase);
				foreach (string file in files)
				{
					string name = Path.GetFileName(file);
					if (name.StartsWith("._", StringComparison.Ordinal))
						continue;
					entries.Add(ParseFile(file));
				}
				if (entries.Count == 0)
					error = "蓝图目录下未找到 .blueprint 文件: " + directory;
			}
			catch (Exception ex)
			{
				error = "扫描蓝图目录失败: " + ex.Message;
				Debug.LogError("[OniPlus] " + error);
			}
			return entries;
		}

		private static BlueprintFileEntry ParseFile(string path)
		{
			var entry = new BlueprintFileEntry
			{
				FilePath = path,
				FileName = Path.GetFileName(path)
			};
			try
			{
				string json = File.ReadAllText(path);
				JObject root = JObject.Parse(json);
				entry.Version = root.Value<int?>("blueprintVersion") ?? -1;
				JToken nameToken = root["friendlyname"];
				entry.FriendlyName = nameToken != null && nameToken.Type == JTokenType.String
					? nameToken.Value<string>()
					: Path.GetFileNameWithoutExtension(path);

				JArray buildings = root["buildings"] as JArray;
				entry.BuildingCount = buildings != null ? buildings.Count : 0;
				int settings = 0;
				if (buildings != null)
				{
					foreach (JToken token in buildings)
					{
						JObject building = token as JObject;
						if (building == null)
							continue;
						JArray data = building["buildingData"] as JArray;
						if (data != null)
							settings += data.Count;
					}
				}
				entry.SettingsCount = settings;
				entry.Valid = entry.Version == 3 && buildings != null;
				if (!entry.Valid)
				{
					entry.Error = entry.Version != 3
						? "并非 v3 蓝图（blueprintVersion=" + entry.Version + "）"
						: "缺少 buildings 列表";
				}
			}
			catch (Exception ex)
			{
				entry.Valid = false;
				entry.Error = ex.GetType().Name + ": " + ex.Message;
			}
			return entry;
		}
	}
}
