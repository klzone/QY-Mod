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
				JObject hud = root["hud_button"] as JObject;
				if (hud == null)
					return store;
				JToken customToken = hud["has_custom_position"];
				JToken xToken = hud["x_ratio"];
				JToken yToken = hud["y_ratio"];
				if (customToken == null || xToken == null || yToken == null)
					return store;
				bool custom = customToken.Type == JTokenType.Boolean && customToken.Value<bool>();
				float x = xToken.Value<float>();
				float y = yToken.Value<float>();
				if (custom && IsFinite(x) && IsFinite(y))
				{
					store.HasCustomHudPosition = true;
					store.HudX = Clamp01(x);
					store.HudY = Clamp01(y);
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
			lock (SyncRoot)
			{
				HasCustomHudPosition = false;
				HudX = 0f;
				HudY = 0f;
			}
			return Save();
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
