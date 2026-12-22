using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniPlus.Content
{
	internal sealed class SessionStateData
	{
		public string ActiveTab = "Knowledge";
		public string KnowledgeSelectedArticleId = string.Empty;
		public string KnowledgeQuery = string.Empty;
		public string KnowledgeChapterFilter = string.Empty;
		public bool KnowledgeOnlyFavorites;
		public int KnowledgePage;
		public int KnowledgeImageIndex;
		public float KnowledgeBodyScroll = 1f;
		public float KnowledgeImageZoom = 1f;
		public string BlueprintSelectedFile = string.Empty;
		public string BlueprintCategoryFilter = string.Empty;
		public string BlueprintQuery = string.Empty;
		public bool BlueprintOnlyFavorites;
		public int BlueprintPage;
		public float BlueprintDetailScroll = 1f;
		public float BlueprintVisualZoom = 1f;
	}

	/// <summary>
	/// Persists the last browsed tab, selection, filters, page, image and scroll positions
	/// under &lt;app root&gt;/OniPlus/ui-state.json. Corrupt files fall back to defaults.
	/// </summary>
	internal sealed class SessionStateStore
	{
		private const int SchemaVersion = 1;
		private static readonly object SyncRoot = new object();
		private readonly string filePath;

		internal SessionStateData Data { get; private set; }
		internal string FilePath => filePath;

		private SessionStateStore(string filePath, SessionStateData data)
		{
			this.filePath = filePath ?? string.Empty;
			Data = data ?? new SessionStateData();
		}

		internal static string ResolveStatePath()
		{
			try
			{
				string root = ContentPackLocator.GetAppRoot();
				if (string.IsNullOrEmpty(root))
					root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (string.IsNullOrEmpty(root))
					return string.Empty;
				return Path.Combine(Path.Combine(root, "OniPlus"), "ui-state.json");
			}
			catch
			{
				return string.Empty;
			}
		}

		internal static SessionStateStore Load()
		{
			return LoadFrom(ResolveStatePath());
		}

		internal static SessionStateStore LoadFrom(string path)
		{
			var data = new SessionStateData();
			if (string.IsNullOrEmpty(path))
				return new SessionStateStore(path, data);
			try
			{
				if (!File.Exists(path))
					return new SessionStateStore(path, data);
				JObject root;
				using (var textReader = new StringReader(File.ReadAllText(path, Encoding.UTF8)))
				using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
					root = JObject.Load(reader);
				JToken schema = root["schema_version"];
				if (schema != null && (schema.Type != JTokenType.Integer || schema.Value<int>() != SchemaVersion))
					return new SessionStateStore(path, data);
				string activeTab = GetString(root, "active_tab");
				if (activeTab == "Knowledge" || activeTab == "Blueprints")
					data.ActiveTab = activeTab;
				JObject knowledge = root["knowledge"] as JObject;
				if (knowledge != null)
				{
					data.KnowledgeSelectedArticleId = GetString(knowledge, "selected_article_id");
					data.KnowledgeQuery = GetString(knowledge, "query");
					data.KnowledgeChapterFilter = GetString(knowledge, "chapter_filter");
					data.KnowledgeOnlyFavorites = GetBool(knowledge, "only_favorites");
					data.KnowledgePage = Math.Max(0, GetInt(knowledge, "page", 0));
					data.KnowledgeImageIndex = Math.Max(0, GetInt(knowledge, "image_index", 0));
					data.KnowledgeBodyScroll = Clamp01(GetFloat(knowledge, "body_scroll", 1f));
					data.KnowledgeImageZoom = ClampZoom(GetFloat(knowledge, "image_zoom", 1f));
				}
				JObject blueprint = root["blueprint"] as JObject;
				if (blueprint != null)
				{
					data.BlueprintSelectedFile = GetString(blueprint, "selected_file");
					data.BlueprintCategoryFilter = GetString(blueprint, "category_filter");
					data.BlueprintQuery = GetString(blueprint, "query");
					data.BlueprintOnlyFavorites = GetBool(blueprint, "only_favorites");
					data.BlueprintPage = Math.Max(0, GetInt(blueprint, "page", 0));
					data.BlueprintDetailScroll = Clamp01(GetFloat(blueprint, "detail_scroll", 1f));
					data.BlueprintVisualZoom = ClampZoom(GetFloat(blueprint, "visual_zoom", 1f));
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取 ui-state.json 失败，使用默认状态: " + ex.Message);
			}
			return new SessionStateStore(path, data);
		}

		internal bool Save()
		{
			if (string.IsNullOrEmpty(filePath) || Data == null)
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
						["active_tab"] = Data.ActiveTab == "Blueprints" ? "Blueprints" : "Knowledge",
						["knowledge"] = new JObject
						{
							["selected_article_id"] = Data.KnowledgeSelectedArticleId ?? string.Empty,
							["query"] = Data.KnowledgeQuery ?? string.Empty,
							["chapter_filter"] = Data.KnowledgeChapterFilter ?? string.Empty,
							["only_favorites"] = Data.KnowledgeOnlyFavorites,
							["page"] = Math.Max(0, Data.KnowledgePage),
							["image_index"] = Math.Max(0, Data.KnowledgeImageIndex),
							["body_scroll"] = Clamp01(Data.KnowledgeBodyScroll),
							["image_zoom"] = ClampZoom(Data.KnowledgeImageZoom)
						},
						["blueprint"] = new JObject
						{
							["selected_file"] = Data.BlueprintSelectedFile ?? string.Empty,
							["category_filter"] = Data.BlueprintCategoryFilter ?? string.Empty,
							["query"] = Data.BlueprintQuery ?? string.Empty,
							["only_favorites"] = Data.BlueprintOnlyFavorites,
							["page"] = Math.Max(0, Data.BlueprintPage),
							["detail_scroll"] = Clamp01(Data.BlueprintDetailScroll),
							["visual_zoom"] = ClampZoom(Data.BlueprintVisualZoom)
						}
					};
					File.WriteAllText(filePath, root.ToString(Formatting.Indented), new UTF8Encoding(false));
				}
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 保存 ui-state.json 失败（不影响本次浏览）: " + ex.Message);
				return false;
			}
		}

		private static string GetString(JObject obj, string key)
		{
			JToken token = obj[key];
			if (token == null || token.Type != JTokenType.String)
				return string.Empty;
			return token.Value<string>() ?? string.Empty;
		}

		private static bool GetBool(JObject obj, string key)
		{
			JToken token = obj[key];
			if (token == null || token.Type != JTokenType.Boolean)
				return false;
			return token.Value<bool>();
		}

		private static int GetInt(JObject obj, string key, int fallback)
		{
			JToken token = obj[key];
			if (token == null)
				return fallback;
			try { return token.Value<int>(); } catch { return fallback; }
		}

		private static float GetFloat(JObject obj, string key, float fallback)
		{
			JToken token = obj[key];
			if (token == null)
				return fallback;
			try
			{
				float value = token.Value<float>();
				if (float.IsNaN(value) || float.IsInfinity(value))
					return fallback;
				return value;
			}
			catch
			{
				return fallback;
			}
		}

		private static float Clamp01(float value)
		{
			if (value < 0f) return 0f;
			if (value > 1f) return 1f;
			return value;
		}

		private static float ClampZoom(float value)
		{
			if (float.IsNaN(value) || float.IsInfinity(value))
				return 1f;
			return Mathf.Clamp(value, 0.6f, 4f);
		}
	}
}
