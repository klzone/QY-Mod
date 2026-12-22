using System;
using System.Collections.Generic;

namespace OniPlus.Content
{
	internal sealed class ArticleImageRef
	{
		public string Asset = string.Empty;
		public string Sha256 = string.Empty;
		public string Alt = string.Empty;
		public long Bytes;
	}

	internal sealed class ArticleRecord
	{
		public string Id = string.Empty;
		public string Title = string.Empty;
		public List<string> ChapterPath = new List<string>();
		public string Summary = string.Empty;
		public string BodyRef = string.Empty;
		public List<ArticleImageRef> Images = new List<ArticleImageRef>();
		public List<string> Tags = new List<string>();

		public string ChapterText
		{
			get
			{
				if (ChapterPath == null || ChapterPath.Count == 0)
					return string.Empty;
				return string.Join(" / ", ChapterPath.ToArray());
			}
		}
	}

	internal sealed class ArticleSection
	{
		public int Index;
		public string Heading = string.Empty;
		public string Text = string.Empty;
	}

	internal sealed class ArticleBody
	{
		public string Id = string.Empty;
		public string Title = string.Empty;
		public string PlainText = string.Empty;
		public List<ArticleSection> Sections = new List<ArticleSection>();
	}

	internal sealed class BlueprintPrefabCount
	{
		public string PrefabId = string.Empty;
		public int Count;
	}

	internal sealed class BlueprintRecord
	{
		public string Id = string.Empty;
		public string Name = string.Empty;
		public string File = string.Empty;
		public int BlueprintVersion;
		public int BuildingCount;
		public int SettingsCount;
		public int DistinctPrefabCount;
		public List<BlueprintPrefabCount> TopPrefabs = new List<BlueprintPrefabCount>();
		public List<string> Tags = new List<string>();
		public string Sha256 = string.Empty;
		public bool Valid;
	}

	internal sealed class SearchDoc
	{
		public string Id = string.Empty;
		public string Kind = string.Empty;
		public string Title = string.Empty;
		public List<string> Tags = new List<string>();
		public string Ref = string.Empty;
	}

	internal struct SearchPosting
	{
		public int DocIndex;
		public int Mask;
	}

	internal sealed class SearchIndexData
	{
		public List<SearchDoc> Docs = new List<SearchDoc>();
		public Dictionary<string, List<SearchPosting>> Terms = new Dictionary<string, List<SearchPosting>>(StringComparer.Ordinal);
		public Dictionary<string, List<SearchPosting>> Chars = new Dictionary<string, List<SearchPosting>>(StringComparer.Ordinal);
		public int TitleBit = 1;
		public int TagBit = 2;
		public int BodyBit = 4;
	}

	internal sealed class ContentPackStats
	{
		public string PackDir = string.Empty;
		public string Source = string.Empty;
		public string PackId = string.Empty;
		public string GeneratedAt = string.Empty;
		public string ContentLicense = string.Empty;
		public int Articles;
		public int Blueprints;
		public int Assets;
		public long AssetBytes;
		public int ImageReferences;
		public int Warnings;

		public string ToLogLine()
		{
			return "文章 " + Articles + " · 蓝图 " + Blueprints + " · 图片 " + Assets + " (" + AssetBytes + " bytes) · 图片引用 " + ImageReferences
				+ " · pack_id " + PackId + " · license " + ContentLicense + " · 生成时间 " + GeneratedAt + " · 告警 " + Warnings;
		}
	}

	internal sealed class ContentPack
	{
		public string RootDir = string.Empty;
		public ContentPackStats Stats = new ContentPackStats();
		public List<ArticleRecord> Articles = new List<ArticleRecord>();
		public Dictionary<string, ArticleRecord> ArticlesById = new Dictionary<string, ArticleRecord>(StringComparer.Ordinal);
		public List<BlueprintRecord> Blueprints = new List<BlueprintRecord>();
		public Dictionary<string, BlueprintRecord> BlueprintsById = new Dictionary<string, BlueprintRecord>(StringComparer.Ordinal);
		public Dictionary<string, BlueprintRecord> BlueprintsByFile = new Dictionary<string, BlueprintRecord>(StringComparer.OrdinalIgnoreCase);
		public SearchIndexData SearchIndex = new SearchIndexData();
		public Dictionary<string, ArticleBody> BodyCache = new Dictionary<string, ArticleBody>(StringComparer.Ordinal);
	}
}
