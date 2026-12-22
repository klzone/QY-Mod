using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace OniPlus.Content
{
	/// <summary>
	/// Loads and validates schema_version == 1 content packs. All failures are returned as
	/// Chinese messages and logged; callers never receive an uncaught exception.
	/// </summary>
	internal static class ContentPackLoader
	{
		private static ContentPack cached;
		private static ContentPackLocation lastLocation;
		private static string lastError = string.Empty;

		internal static ContentPack Current => cached;
		internal static ContentPackLocation LastLocation => lastLocation;
		internal static string LastError => lastError;

		internal static bool EnsureLoaded(out string error, bool forceReload = false)
		{
			error = string.Empty;
			if (cached != null && !forceReload)
				return true;
			if (forceReload)
			{
				cached = null;
				lastError = string.Empty;
			}
			try
			{
				ContentPackLocation location = ContentPackLocator.Locate();
				lastLocation = location;
				if (!location.Found)
				{
					lastError = "未检测到本地私有内容包（schema_version 1）。已尝试：" + location.DescribeAttempts();
					Debug.LogWarning("[OniPlus] " + lastError);
					error = lastError;
					return false;
				}
				ContentPack pack = LoadFrom(location);
				cached = pack;
				lastError = string.Empty;
				Debug.Log("[OniPlus] 内容包已加载：" + pack.RootDir + "（来源：" + location.Source + "）· " + pack.Stats.ToLogLine());
				return true;
			}
			catch (Exception ex)
			{
				cached = null;
				string dir = lastLocation != null && lastLocation.Found ? lastLocation.PackDir : "（未解析）";
				lastError = "内容包加载失败（" + dir + "）：" + ex.Message;
				Debug.LogError("[OniPlus] " + lastError + "\n" + ex);
				error = lastError;
				return false;
			}
		}

		internal static string GetDiagnosticSummary()
		{
			var builder = new StringBuilder();
			if (lastLocation == null)
			{
				builder.Append("内容包：尚未尝试加载");
				return builder.ToString();
			}
			if (cached != null)
			{
				builder.Append("内容包：已加载 · 来源 ").Append(lastLocation.Source)
					.Append(" · 目录 ").Append(cached.RootDir).AppendLine()
					.Append("  统计：").Append(cached.Stats.ToLogLine());
			}
			else
			{
				builder.Append("内容包：未加载 · 原因 ").Append(lastError).AppendLine()
					.Append("  已尝试：").Append(lastLocation.DescribeAttempts());
			}
			return builder.ToString();
		}

		private static ContentPack LoadFrom(ContentPackLocation location)
		{
			string root = location.PackDir;
			string manifestPath = Path.Combine(root, "manifest.json");
			if (!File.Exists(manifestPath))
				throw new InvalidDataException("缺少 manifest.json");
			JObject manifest = ParseJsonObject(File.ReadAllText(manifestPath, Encoding.UTF8));
			int schema = GetInt(manifest, "schema_version", -1);
			if (schema != 1)
				throw new InvalidDataException("manifest.json 的 schema_version 不是 1（实际 " + schema + "）");

			JArray files = manifest["files"] as JArray;
			if (files == null)
				throw new InvalidDataException("manifest.json 缺少 files[]");
			var verifiedPaths = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < files.Count; i++)
			{
				JObject file = files[i] as JObject;
				if (file == null)
					throw new InvalidDataException("manifest.json files[" + i + "] 结构无效");
				string relative = GetString(file, "path");
				long expectedBytes = GetLong(file, "bytes", -1L);
				string expectedSha = GetString(file, "sha256");
				if (relative.Length == 0 || expectedBytes < 0 || expectedSha.Length == 0)
					throw new InvalidDataException("manifest.json files[" + i + "] 缺少 path/bytes/sha256");
				if (!ContentPackLocator.TryResolveExistingFile(root, relative, out string fullPath))
					throw new InvalidDataException("manifest 文件路径越界或不存在：" + relative);
				var info = new FileInfo(fullPath);
				if (info.Length != expectedBytes)
					throw new InvalidDataException("manifest 文件大小不匹配：" + relative + "（期望 " + expectedBytes + "，实际 " + info.Length + "）");
				string actualSha = ComputeSha256(fullPath);
				if (!string.Equals(actualSha, expectedSha, StringComparison.OrdinalIgnoreCase))
					throw new InvalidDataException("manifest 文件 SHA-256 不匹配：" + relative);
				verifiedPaths.Add(relative);
			}
			foreach (string required in new[] { "articles.json", "blueprints-index.json", "search-index.json" })
			{
				if (!verifiedPaths.Contains(required))
					throw new InvalidDataException("manifest.json 未列出必需产物：" + required);
			}

			ContentPack pack = new ContentPack { RootDir = root };
			pack.Stats = ParseStats(manifest, location);
			LoadArticles(pack);
			LoadBlueprints(pack);
			LoadSearchIndex(pack);
			pack.Stats.Articles = pack.Articles.Count;
			pack.Stats.Blueprints = pack.Blueprints.Count;
			return pack;
		}

		private static ContentPackStats ParseStats(JObject manifest, ContentPackLocation location)
		{
			var stats = new ContentPackStats
			{
				PackDir = location.PackDir,
				Source = location.Source,
				PackId = GetString(manifest, "pack_id"),
				GeneratedAt = GetString(manifest, "generated_at"),
				ContentLicense = GetString(manifest, "content_license")
			};
			JObject assets = manifest["assets"] as JObject;
			if (assets != null)
			{
				stats.Assets = GetInt(assets, "count", 0);
				stats.AssetBytes = GetLong(assets, "bytes", 0L);
			}
			JObject yuque = manifest.SelectToken("sources.yuque") as JObject;
			if (yuque != null)
				stats.ImageReferences = GetInt(yuque, "image_references", 0);
			JArray warnings = manifest["warnings"] as JArray;
			stats.Warnings = warnings != null ? warnings.Count : 0;
			return stats;
		}

		private static void LoadArticles(ContentPack pack)
		{
			JObject root = ParseObjectInside(pack.RootDir, "articles.json");
			RequireSchema(root, "articles.json");
			JArray articles = root["articles"] as JArray;
			if (articles == null)
				throw new InvalidDataException("articles.json 缺少 articles[]");
			var checkedAssets = new HashSet<string>(StringComparer.Ordinal);
			for (int i = 0; i < articles.Count; i++)
			{
				JObject item = articles[i] as JObject;
				if (item == null)
					throw new InvalidDataException("articles[" + i + "] 结构无效");
				var article = new ArticleRecord
				{
					Id = GetString(item, "id"),
					Title = GetString(item, "title"),
					Summary = GetString(item, "summary"),
					BodyRef = GetString(item, "body_ref"),
					ChapterPath = GetStringList(item, "chapter_path"),
					Tags = GetStringList(item, "tags")
				};
				if (article.Id.Length == 0 || article.Title.Length == 0 || article.BodyRef.Length == 0)
					throw new InvalidDataException("articles[" + i + "] 缺少 id/title/body_ref");
				if (!ContentPackLocator.TryResolveExistingFile(pack.RootDir, article.BodyRef, out _))
					throw new InvalidDataException("文章 " + article.Id + " 的 body_ref 无效或不存在：" + article.BodyRef);
				JArray images = item["images"] as JArray;
				if (images != null)
				{
					for (int j = 0; j < images.Count; j++)
					{
						JObject image = images[j] as JObject;
						if (image == null)
							throw new InvalidDataException("文章 " + article.Id + " images[" + j + "] 结构无效");
						var reference = new ArticleImageRef
						{
							Asset = GetString(image, "asset"),
							Sha256 = GetString(image, "sha256"),
							Alt = GetString(image, "alt"),
							Bytes = GetLong(image, "bytes", 0L)
						};
						if (reference.Asset.Length == 0)
							throw new InvalidDataException("文章 " + article.Id + " 的图片缺少 asset");
						if (checkedAssets.Add(reference.Asset))
						{
							if (!ContentPackLocator.TryResolveExistingFile(pack.RootDir, reference.Asset, out _))
								throw new InvalidDataException("文章 " + article.Id + " 的图片路径越界或不存在：" + reference.Asset);
						}
						article.Images.Add(reference);
					}
				}
				if (pack.ArticlesById.ContainsKey(article.Id))
					throw new InvalidDataException("articles.json 出现重复文章 ID：" + article.Id);
				pack.Articles.Add(article);
				pack.ArticlesById[article.Id] = article;
			}
		}

		private static void LoadBlueprints(ContentPack pack)
		{
			JObject root = ParseObjectInside(pack.RootDir, "blueprints-index.json");
			RequireSchema(root, "blueprints-index.json");
			JArray blueprints = root["blueprints"] as JArray;
			if (blueprints == null)
				throw new InvalidDataException("blueprints-index.json 缺少 blueprints[]");
			for (int i = 0; i < blueprints.Count; i++)
			{
				JObject item = blueprints[i] as JObject;
				if (item == null)
					throw new InvalidDataException("blueprints[" + i + "] 结构无效");
				var record = new BlueprintRecord
				{
					Id = GetString(item, "id"),
					Name = GetString(item, "name"),
					File = GetString(item, "file"),
					BlueprintVersion = GetInt(item, "blueprint_version", 0),
					BuildingCount = GetInt(item, "building_count", 0),
					SettingsCount = GetInt(item, "settings_count", 0),
					DistinctPrefabCount = GetInt(item, "distinct_prefab_count", 0),
					Tags = GetStringList(item, "tags"),
					Sha256 = GetString(item, "sha256"),
					Valid = GetBool(item, "valid")
				};
				if (record.Id.Length == 0 || record.File.Length == 0)
					throw new InvalidDataException("blueprints[" + i + "] 缺少 id/file");
				if (record.File.IndexOf('/') >= 0 || record.File.IndexOf('\\') >= 0 || record.File == ".." || record.File.IndexOf("..", StringComparison.Ordinal) >= 0)
					throw new InvalidDataException("blueprints[" + i + "] file 不是纯文件名：" + record.File);
				JArray topPrefabs = item["top_prefabs"] as JArray;
				if (topPrefabs != null)
				{
					for (int j = 0; j < topPrefabs.Count; j++)
					{
						JObject prefab = topPrefabs[j] as JObject;
						if (prefab == null)
							continue;
						record.TopPrefabs.Add(new BlueprintPrefabCount
						{
							PrefabId = GetString(prefab, "prefab_id"),
							Count = GetInt(prefab, "count", 0)
						});
					}
				}
				if (pack.BlueprintsById.ContainsKey(record.Id))
					throw new InvalidDataException("blueprints-index.json 出现重复 ID：" + record.Id);
				pack.Blueprints.Add(record);
				pack.BlueprintsById[record.Id] = record;
				pack.BlueprintsByFile[record.File] = record;
			}
		}

		private static void LoadSearchIndex(ContentPack pack)
		{
			JObject root = ParseObjectInside(pack.RootDir, "search-index.json");
			RequireSchema(root, "search-index.json");
			JObject bits = root["field_bits"] as JObject;
			if (bits != null)
			{
				pack.SearchIndex.TitleBit = GetInt(bits, "title", 1);
				pack.SearchIndex.TagBit = GetInt(bits, "tag", 2);
				pack.SearchIndex.BodyBit = GetInt(bits, "body", 4);
			}
			JArray docs = root["docs"] as JArray;
			if (docs == null)
				throw new InvalidDataException("search-index.json 缺少 docs[]");
			if (GetInt(root, "doc_count", docs.Count) != docs.Count)
				throw new InvalidDataException("search-index.json doc_count 与 docs[] 数量不一致");
			int articleDocs = 0;
			int blueprintDocs = 0;
			for (int i = 0; i < docs.Count; i++)
			{
				JObject item = docs[i] as JObject;
				if (item == null)
					throw new InvalidDataException("search-index.json docs[" + i + "] 结构无效");
				var doc = new SearchDoc
				{
					Id = GetString(item, "id"),
					Kind = GetString(item, "kind"),
					Title = GetString(item, "title"),
					Tags = GetStringList(item, "tags"),
					Ref = GetString(item, "ref")
				};
				if (doc.Kind == "article")
				{
					if (!pack.ArticlesById.ContainsKey(doc.Id))
						throw new InvalidDataException("search-index.json 引用了未知文章：" + doc.Id);
					articleDocs++;
				}
				else if (doc.Kind == "blueprint")
				{
					if (!pack.BlueprintsById.ContainsKey(doc.Id))
						throw new InvalidDataException("search-index.json 引用了未知蓝图：" + doc.Id);
					blueprintDocs++;
				}
				else
				{
					throw new InvalidDataException("search-index.json docs[" + i + "] kind 无效：" + doc.Kind);
				}
				pack.SearchIndex.Docs.Add(doc);
			}
			if (articleDocs != pack.Articles.Count || blueprintDocs != pack.Blueprints.Count)
				throw new InvalidDataException("search-index.json 与 articles/blueprints 数量不一致（文章索引 " + articleDocs + "/" + pack.Articles.Count + "，蓝图索引 " + blueprintDocs + "/" + pack.Blueprints.Count + "）");
			pack.SearchIndex.Terms = ParsePostings(root["terms"] as JObject, "terms", docs.Count);
			pack.SearchIndex.Chars = ParsePostings(root["chars"] as JObject, "chars", docs.Count);
		}

		private static Dictionary<string, List<SearchPosting>> ParsePostings(JObject source, string name, int docCount)
		{
			var result = new Dictionary<string, List<SearchPosting>>(StringComparer.Ordinal);
			if (source == null)
				throw new InvalidDataException("search-index.json 缺少 " + name);
			foreach (JProperty property in source.Properties())
			{
				JArray array = property.Value as JArray;
				if (array == null)
					throw new InvalidDataException("search-index.json " + name + "[" + property.Name + "] 结构无效");
				var list = new List<SearchPosting>(array.Count);
				for (int i = 0; i < array.Count; i++)
				{
					JArray pair = array[i] as JArray;
					if (pair == null || pair.Count != 2)
						throw new InvalidDataException("search-index.json " + name + "[" + property.Name + "] posting 结构无效");
					int docIndex = pair[0].Value<int>();
					int mask = pair[1].Value<int>();
					if (docIndex < 0 || docIndex >= docCount || mask <= 0)
						throw new InvalidDataException("search-index.json " + name + "[" + property.Name + "] posting 越界");
					list.Add(new SearchPosting { DocIndex = docIndex, Mask = mask });
				}
				result[property.Name] = list;
			}
			return result;
		}

		internal static ArticleBody TryGetBody(ArticleRecord article, out string error)
		{
			error = string.Empty;
			if (article == null)
			{
				error = "未选择文章";
				return null;
			}
			ContentPack pack = cached;
			if (pack == null)
			{
				error = "内容包未加载";
				return null;
			}
			if (pack.BodyCache.TryGetValue(article.Id, out ArticleBody cachedBody))
				return cachedBody;
			try
			{
				if (!ContentPackLocator.TryResolveExistingFile(pack.RootDir, article.BodyRef, out string fullPath))
				{
					error = "正文路径越界或不存在：" + article.BodyRef;
					return null;
				}
				JObject root = ParseJsonObject(File.ReadAllText(fullPath, Encoding.UTF8));
				RequireSchema(root, article.BodyRef);
				string id = GetString(root, "id");
				if (id.Length > 0 && !string.Equals(id, article.Id, StringComparison.Ordinal))
					throw new InvalidDataException("正文 id 与文章不匹配：" + id + " != " + article.Id);
				var body = new ArticleBody
				{
					Id = id.Length > 0 ? id : article.Id,
					Title = GetString(root, "title"),
					PlainText = GetString(root, "plain_text")
				};
				JArray sections = root["sections"] as JArray;
				if (sections != null)
				{
					for (int i = 0; i < sections.Count; i++)
					{
						JObject section = sections[i] as JObject;
						if (section == null)
							continue;
						body.Sections.Add(new ArticleSection
						{
							Index = GetInt(section, "index", i),
							Heading = GetString(section, "heading"),
							Text = GetString(section, "text")
						});
					}
				}
				if (body.PlainText.Length == 0 && body.Sections.Count > 0)
				{
					var builder = new StringBuilder();
					foreach (ArticleSection section in body.Sections)
					{
						if (!string.IsNullOrEmpty(section.Heading))
							builder.Append(section.Heading).Append("\n\n");
						if (!string.IsNullOrEmpty(section.Text))
							builder.Append(section.Text).Append("\n\n");
					}
					body.PlainText = builder.ToString().Trim();
				}
				pack.BodyCache[article.Id] = body;
				return body;
			}
			catch (Exception ex)
			{
				error = "正文加载失败（" + article.Id + "）：" + ex.Message;
				Debug.LogError("[OniPlus] " + error);
				return null;
			}
		}

		private static JObject ParseObjectInside(string root, string relative)
		{
			if (!ContentPackLocator.TryResolveExistingFile(root, relative, out string fullPath))
				throw new InvalidDataException("路径越界或文件不存在：" + relative);
			return ParseJsonObject(File.ReadAllText(fullPath, Encoding.UTF8));
		}

		private static JObject ParseJsonObject(string json)
		{
			using (var textReader = new StringReader(json))
			using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
			{
				return JObject.Load(reader);
			}
		}

		private static void RequireSchema(JObject root, string label)
		{
			int schema = GetInt(root, "schema_version", -1);
			if (schema != 1)
				throw new InvalidDataException(label + " 的 schema_version 不是 1（实际 " + schema + "）");
		}

		private static string ComputeSha256(string path)
		{
			using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
			using (var sha = SHA256.Create())
			{
				byte[] hash = sha.ComputeHash(stream);
				return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
			}
		}

		private static string GetString(JObject obj, string key)
		{
			JToken token = obj[key];
			if (token == null || token.Type != JTokenType.String)
				return string.Empty;
			return token.Value<string>() ?? string.Empty;
		}

		private static int GetInt(JObject obj, string key, int fallback)
		{
			JToken token = obj[key];
			if (token == null)
				return fallback;
			try
			{
				return token.Value<int>();
			}
			catch
			{
				return fallback;
			}
		}

		private static long GetLong(JObject obj, string key, long fallback)
		{
			JToken token = obj[key];
			if (token == null)
				return fallback;
			try
			{
				return token.Value<long>();
			}
			catch
			{
				return fallback;
			}
		}

		private static bool GetBool(JObject obj, string key)
		{
			JToken token = obj[key];
			if (token == null)
				return false;
			try
			{
				return token.Value<bool>();
			}
			catch
			{
				return false;
			}
		}

		private static List<string> GetStringList(JObject obj, string key)
		{
			var list = new List<string>();
			JArray array = obj[key] as JArray;
			if (array == null)
				return list;
			foreach (JToken token in array)
			{
				if (token.Type == JTokenType.String)
				{
					string value = token.Value<string>();
					if (!string.IsNullOrEmpty(value))
						list.Add(value);
				}
			}
			return list;
		}
	}
}
