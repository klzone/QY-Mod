using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniPlus.Content
{
	/// <summary>
	/// Persists favorite article IDs and blueprint file names under the per-user ONI data
	/// directory (&lt;app root&gt;/OniPlus/favorites.json). All I/O is exception-guarded.
	/// </summary>
	internal sealed class FavoritesStore
	{
		private static readonly object SyncRoot = new object();
		private readonly string filePath;

		internal HashSet<string> ArticleIds { get; private set; }
		internal HashSet<string> BlueprintFiles { get; private set; }
		internal string FilePath => filePath;

		private FavoritesStore(string filePath)
		{
			this.filePath = filePath ?? string.Empty;
			ArticleIds = new HashSet<string>(StringComparer.Ordinal);
			BlueprintFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		}

		internal static string ResolveFavoritesPath()
		{
			try
			{
				string root = ContentPackLocator.GetAppRoot();
				if (string.IsNullOrEmpty(root))
					root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (string.IsNullOrEmpty(root))
					return string.Empty;
				return Path.Combine(Path.Combine(root, "OniPlus"), "favorites.json");
			}
			catch
			{
				return string.Empty;
			}
		}

		internal static FavoritesStore Load()
		{
			return LoadFrom(ResolveFavoritesPath());
		}

		internal static FavoritesStore LoadFrom(string path)
		{
			var store = new FavoritesStore(path);
			if (string.IsNullOrEmpty(path))
				return store;
			try
			{
				if (!File.Exists(path))
					return store;
				string json = File.ReadAllText(path, Encoding.UTF8);
				JObject root = JObject.Parse(json);
				JArray articles = root["article_ids"] as JArray;
				if (articles != null)
				{
					foreach (JToken token in articles)
					{
						if (token.Type == JTokenType.String)
						{
							string id = token.Value<string>();
							if (!string.IsNullOrEmpty(id))
								store.ArticleIds.Add(id);
						}
					}
				}
				JArray blueprints = root["blueprint_files"] as JArray;
				if (blueprints != null)
				{
					foreach (JToken token in blueprints)
					{
						if (token.Type == JTokenType.String)
						{
							string file = token.Value<string>();
							if (!string.IsNullOrEmpty(file))
								store.BlueprintFiles.Add(file);
						}
					}
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取收藏数据失败，使用空收藏: " + ex.Message);
			}
			return store;
		}

		internal bool IsArticleFavorite(string articleId)
		{
			return !string.IsNullOrEmpty(articleId) && ArticleIds.Contains(articleId);
		}

		internal bool IsBlueprintFavorite(string fileName)
		{
			return !string.IsNullOrEmpty(fileName) && BlueprintFiles.Contains(fileName);
		}

		internal bool ToggleArticle(string articleId)
		{
			if (string.IsNullOrEmpty(articleId))
				return false;
			bool favorite;
			lock (SyncRoot)
			{
				if (ArticleIds.Contains(articleId))
				{
					ArticleIds.Remove(articleId);
					favorite = false;
				}
				else
				{
					ArticleIds.Add(articleId);
					favorite = true;
				}
			}
			Save();
			return favorite;
		}

		internal bool ToggleBlueprint(string fileName)
		{
			if (string.IsNullOrEmpty(fileName))
				return false;
			bool favorite;
			lock (SyncRoot)
			{
				if (BlueprintFiles.Contains(fileName))
				{
					BlueprintFiles.Remove(fileName);
					favorite = false;
				}
				else
				{
					BlueprintFiles.Add(fileName);
					favorite = true;
				}
			}
			Save();
			return favorite;
		}

		private void Save()
		{
			if (string.IsNullOrEmpty(filePath))
				return;
			try
			{
				lock (SyncRoot)
				{
					string directory = Path.GetDirectoryName(filePath);
					if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
						Directory.CreateDirectory(directory);
					var root = new JObject
					{
						["schema_version"] = 1,
						["article_ids"] = new JArray(Sorted(ArticleIds)),
						["blueprint_files"] = new JArray(Sorted(BlueprintFiles))
					};
					File.WriteAllText(filePath, root.ToString(Newtonsoft.Json.Formatting.Indented), new UTF8Encoding(false));
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 保存收藏数据失败（不影响本次使用）: " + ex.Message);
			}
		}

		private static List<string> Sorted(HashSet<string> values)
		{
			var list = new List<string>(values);
			list.Sort(StringComparer.Ordinal);
			return list;
		}
	}
}
