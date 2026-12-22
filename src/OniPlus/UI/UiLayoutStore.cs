using System;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using OniPlus.Content;
using UnityEngine;

namespace OniPlus.UI
{
	/// <summary>
	/// Persists user-adjusted HUD layout under &lt;app root&gt;/OniPlus/ui-layout.json.
	/// Coordinates are normalized (0..1) so they survive resolution and UI scale changes.
	/// </summary>
	internal sealed class UiLayoutStore
	{
		private const int SchemaVersion = 1;
		private static readonly object SyncRoot = new object();
		private readonly string filePath;

		internal bool HasCustomHudPosition { get; private set; }
		internal float HudX { get; private set; }
		internal float HudY { get; private set; }
		internal bool HasCustomPinnedPosition { get; private set; }
		internal float PinnedX { get; private set; }
		internal float PinnedY { get; private set; }
		internal string FilePath => filePath;

		private UiLayoutStore(string filePath)
		{
			this.filePath = filePath ?? string.Empty;
		}

		internal static string ResolveLayoutPath()
		{
			try
			{
				string root = ContentPackLocator.GetAppRoot();
				if (string.IsNullOrEmpty(root))
					root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (string.IsNullOrEmpty(root))
					return string.Empty;
				return Path.Combine(Path.Combine(root, "OniPlus"), "ui-layout.json");
			}
			catch
			{
				return string.Empty;
			}
		}

		internal static UiLayoutStore Load()
		{
			return LoadFrom(ResolveLayoutPath());
		}

		internal static UiLayoutStore LoadFrom(string path)
		{
			var store = new UiLayoutStore(path);
			if (string.IsNullOrEmpty(path))
				return store;
			try
			{
				if (!File.Exists(path))
					return store;
				JObject root;
				using (var textReader = new StringReader(File.ReadAllText(path, Encoding.UTF8)))
				using (var reader = new Newtonsoft.Json.JsonTextReader(textReader) { DateParseHandling = Newtonsoft.Json.DateParseHandling.None })
					root = JObject.Load(reader);
				JToken schemaToken = root["schema_version"];
				if (schemaToken != null && (schemaToken.Type != JTokenType.Integer || schemaToken.Value<int>() != SchemaVersion))
					return store;
				ReadSection(root["hud_button"] as JObject, out bool hudCustom, out float hudX, out float hudY);
				if (hudCustom)
				{
					store.HasCustomHudPosition = true;
					store.HudX = hudX;
					store.HudY = hudY;
				}
				ReadSection(root["pinned_image"] as JObject, out bool pinnedCustom, out float pinnedX, out float pinnedY);
				if (pinnedCustom)
				{
					store.HasCustomPinnedPosition = true;
					store.PinnedX = pinnedX;
					store.PinnedY = pinnedY;
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取 ui-layout.json 失败，使用默认布局: " + ex.Message);
			}
			return store;
		}

		internal bool SaveHudPosition(float normalizedX, float normalizedY)
		{
			if (!IsFinite(normalizedX) || !IsFinite(normalizedY))
				return false;
			MergeOtherSections(true);
			lock (SyncRoot)
			{
				HasCustomHudPosition = true;
				HudX = Clamp01(normalizedX);
				HudY = Clamp01(normalizedY);
			}
			return Save();
		}

		internal bool ClearHudPosition()
		{
			MergeOtherSections(true);
			lock (SyncRoot)
			{
				HasCustomHudPosition = false;
				HudX = 0f;
				HudY = 0f;
			}
			return Save();
		}

		internal bool SavePinnedPosition(float normalizedX, float normalizedY)
		{
			if (!IsFinite(normalizedX) || !IsFinite(normalizedY))
				return false;
			MergeOtherSections(false);
			lock (SyncRoot)
			{
				HasCustomPinnedPosition = true;
				PinnedX = Clamp01(normalizedX);
				PinnedY = Clamp01(normalizedY);
			}
			return Save();
		}

		private void MergeOtherSections(bool keepPinnedFromDisk)
		{
			if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
				return;
			try
			{
				UiLayoutStore onDisk = LoadFrom(filePath);
				if (keepPinnedFromDisk)
				{
					HasCustomPinnedPosition = onDisk.HasCustomPinnedPosition;
					PinnedX = onDisk.PinnedX;
					PinnedY = onDisk.PinnedY;
				}
				else
				{
					HasCustomHudPosition = onDisk.HasCustomHudPosition;
					HudX = onDisk.HudX;
					HudY = onDisk.HudY;
				}
			}
			catch
			{
				// Keep in-memory values if merging fails.
			}
		}

		private bool Save()
		{
			if (string.IsNullOrEmpty(filePath))
				return false;
			try
			{
				lock (SyncRoot)
				{
					string directory = Path.GetDirectoryName(filePath);
					if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
						Directory.CreateDirectory(directory);
					var root = new JObject
					{
						["schema_version"] = SchemaVersion,
						["hud_button"] = new JObject
						{
							["has_custom_position"] = HasCustomHudPosition,
							["x_ratio"] = HasCustomHudPosition ? HudX : 0f,
							["y_ratio"] = HasCustomHudPosition ? HudY : 0f
						},
						["pinned_image"] = new JObject
						{
							["has_custom_position"] = HasCustomPinnedPosition,
							["x_ratio"] = HasCustomPinnedPosition ? PinnedX : 0f,
							["y_ratio"] = HasCustomPinnedPosition ? PinnedY : 0f
						}
					};
					File.WriteAllText(filePath, root.ToString(Newtonsoft.Json.Formatting.Indented), new UTF8Encoding(false));
				}
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 保存 ui-layout.json 失败（不影响本次拖动）: " + ex.Message);
				return false;
			}
		}

		private static bool IsFinite(float value)
		{
			return !float.IsNaN(value) && !float.IsInfinity(value);
		}

		private static void ReadSection(JObject section, out bool hasCustom, out float x, out float y)
		{
			hasCustom = false;
			x = 0f;
			y = 0f;
			if (section == null)
				return;
			JToken customToken = section["has_custom_position"];
			JToken xToken = section["x_ratio"];
			JToken yToken = section["y_ratio"];
			if (customToken == null || xToken == null || yToken == null)
				return;
			try
			{
				bool custom = customToken.Type == JTokenType.Boolean && customToken.Value<bool>();
				float valueX = xToken.Value<float>();
				float valueY = yToken.Value<float>();
				if (custom && IsFinite(valueX) && IsFinite(valueY))
				{
					hasCustom = true;
					x = Clamp01(valueX);
					y = Clamp01(valueY);
				}
			}
			catch
			{
				// Ignore malformed section.
			}
		}

		private static float Clamp01(float value)
		{
			if (value < 0f)
				return 0f;
			if (value > 1f)
				return 1f;
			return value;
		}
	}
}
