using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace OniPlus.Content
{
	/// <summary>
	/// In-memory search over the content pack. Uses the prebuilt inverted index
	/// (cjk-bigram + lowercased ASCII tokens, single-CJK-char fallback) combined with
	/// case-insensitive substring scoring. Weighting: title &gt; chapter/tag &gt; summary/body.
	/// </summary>
	internal sealed class SearchService
	{
		private static readonly Regex CjkRegex = new Regex(@"[\u3400-\u4dbf\u4e00-\u9fff]+", RegexOptions.Compiled);
		private static readonly Regex AsciiRegex = new Regex(@"[A-Za-z0-9_+\-]+", RegexOptions.Compiled);
		private static readonly Regex SeparatorRegex = new Regex(@"[_+\-]+", RegexOptions.Compiled);
		private static readonly Regex CaseSplitRegex = new Regex(@"(?<=[a-z0-9])(?=[A-Z])", RegexOptions.Compiled);
		private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

		private readonly ContentPack pack;
		private readonly Dictionary<int, ArticleRecord> docArticles = new Dictionary<int, ArticleRecord>();
		private readonly Dictionary<int, BlueprintRecord> docBlueprints = new Dictionary<int, BlueprintRecord>();
		private readonly Dictionary<string, int> articleOrder = new Dictionary<string, int>(StringComparer.Ordinal);
		private readonly Dictionary<string, int> blueprintOrder = new Dictionary<string, int>(StringComparer.Ordinal);
		private readonly Dictionary<string, string> blueprintPrefabText = new Dictionary<string, string>(StringComparer.Ordinal);

		internal SearchService(ContentPack pack)
		{
			this.pack = pack;
			for (int i = 0; i < pack.Articles.Count; i++)
				articleOrder[pack.Articles[i].Id] = i;
			for (int i = 0; i < pack.Blueprints.Count; i++)
			{
				BlueprintRecord record = pack.Blueprints[i];
				blueprintOrder[record.Id] = i;
				var builder = new StringBuilder();
				foreach (BlueprintPrefabCount prefab in record.TopPrefabs)
				{
					if (builder.Length > 0)
						builder.Append(' ');
					builder.Append(prefab.PrefabId);
				}
				blueprintPrefabText[record.Id] = builder.ToString();
			}
			for (int i = 0; i < pack.SearchIndex.Docs.Count; i++)
			{
				SearchDoc doc = pack.SearchIndex.Docs[i];
				if (doc.Kind == "article" && pack.ArticlesById.TryGetValue(doc.Id, out ArticleRecord article))
					docArticles[i] = article;
				else if (doc.Kind == "blueprint" && pack.BlueprintsById.TryGetValue(doc.Id, out BlueprintRecord blueprint))
					docBlueprints[i] = blueprint;
			}
		}

		internal List<ArticleRecord> SearchArticles(string query, bool onlyFavorites, string chapterFilter, ISet<string> favoriteIds)
		{
			string normalized = NormalizeQuery(query);
			bool hasQuery = normalized.Length > 0;
			var scores = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (ArticleRecord article in pack.Articles)
			{
				if (onlyFavorites && (favoriteIds == null || !favoriteIds.Contains(article.Id)))
					continue;
				if (!string.IsNullOrEmpty(chapterFilter) && !string.Equals(article.ChapterText, chapterFilter, StringComparison.Ordinal))
					continue;
				scores[article.Id] = hasQuery ? ScoreArticleSubstring(article, normalized) : 0;
			}
			if (hasQuery)
				ApplyPostings(normalized, scores, docArticles, (article, mask, single) => article.Id, TitleBit, TagBit, BodyBit);
			var result = new List<ArticleRecord>();
			foreach (KeyValuePair<string, int> pair in scores)
			{
				if (!hasQuery || pair.Value > 0)
					result.Add(pack.ArticlesById[pair.Key]);
			}
			var capturedScores = scores;
			result.Sort((left, right) =>
			{
				int scoreCompare = capturedScores[right.Id].CompareTo(capturedScores[left.Id]);
				if (scoreCompare != 0)
					return scoreCompare;
				return articleOrder[left.Id].CompareTo(articleOrder[right.Id]);
			});
			return result;
		}

		internal List<BlueprintRecord> SearchBlueprints(string query, bool onlyFavorites, string categoryFilter, ISet<string> favoriteFiles)
		{
			string normalized = NormalizeQuery(query);
			bool hasQuery = normalized.Length > 0;
			var scores = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (BlueprintRecord blueprint in pack.Blueprints)
			{
				if (onlyFavorites && (favoriteFiles == null || !favoriteFiles.Contains(blueprint.File)))
					continue;
				if (!string.IsNullOrEmpty(categoryFilter) && !blueprint.Tags.Contains(categoryFilter))
					continue;
				scores[blueprint.Id] = hasQuery ? ScoreBlueprintSubstring(blueprint, normalized) : 0;
			}
			if (hasQuery)
				ApplyPostings(normalized, scores, docBlueprints, (blueprint, mask, single) => blueprint.Id, TitleBit, TagBit, BodyBit);
			var result = new List<BlueprintRecord>();
			foreach (KeyValuePair<string, int> pair in scores)
			{
				if (!hasQuery || pair.Value > 0)
					result.Add(pack.BlueprintsById[pair.Key]);
			}
			var capturedScores = scores;
			result.Sort((left, right) =>
			{
				int scoreCompare = capturedScores[right.Id].CompareTo(capturedScores[left.Id]);
				if (scoreCompare != 0)
					return scoreCompare;
				return blueprintOrder[left.Id].CompareTo(blueprintOrder[right.Id]);
			});
			return result;
		}

		internal List<string> GetArticleChapters()
		{
			var counts = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (ArticleRecord article in pack.Articles)
			{
				string chapter = article.ChapterText;
				if (chapter.Length == 0)
					continue;
				counts.TryGetValue(chapter, out int count);
				counts[chapter] = count + 1;
			}
			return SortByFrequency(counts);
		}

		internal List<string> GetBlueprintCategories()
		{
			var counts = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (BlueprintRecord blueprint in pack.Blueprints)
			{
				foreach (string tag in blueprint.Tags)
				{
					counts.TryGetValue(tag, out int count);
					counts[tag] = count + 1;
				}
			}
			return SortByFrequency(counts);
		}

		private static List<string> SortByFrequency(Dictionary<string, int> counts)
		{
			var entries = new List<KeyValuePair<string, int>>(counts);
			entries.Sort((left, right) =>
			{
				int frequencyCompare = right.Value.CompareTo(left.Value);
				if (frequencyCompare != 0)
					return frequencyCompare;
				return string.CompareOrdinal(left.Key, right.Key);
			});
			var result = new List<string>(entries.Count);
			foreach (KeyValuePair<string, int> entry in entries)
				result.Add(entry.Key);
			return result;
		}

		private int TitleBit => pack.SearchIndex.TitleBit;
		private int TagBit => pack.SearchIndex.TagBit;
		private int BodyBit => pack.SearchIndex.BodyBit;

		private int ScoreArticleSubstring(ArticleRecord article, string normalizedQuery)
		{
			int score = 0;
			if (ContainsIgnoreCase(article.Title, normalizedQuery))
				score += 40;
			if (article.ChapterText.Length > 0 && ContainsIgnoreCase(article.ChapterText, normalizedQuery))
				score += 16;
			foreach (string tag in article.Tags)
			{
				if (ContainsIgnoreCase(tag, normalizedQuery))
					score += 14;
			}
			if (ContainsIgnoreCase(article.Summary, normalizedQuery))
				score += 6;
			ArticleBody body = ContentPackLoader.TryGetBody(article, out _);
			if (body != null)
				score += CountOccurrencesIgnoreCase(body.PlainText, normalizedQuery, 5) * 2;
			return score;
		}

		private int ScoreBlueprintSubstring(BlueprintRecord blueprint, string normalizedQuery)
		{
			int score = 0;
			if (ContainsIgnoreCase(blueprint.Name, normalizedQuery))
				score += 40;
			if (ContainsIgnoreCase(blueprint.File, normalizedQuery))
				score += 10;
			foreach (string tag in blueprint.Tags)
			{
				if (ContainsIgnoreCase(tag, normalizedQuery))
					score += 14;
			}
			if (blueprintPrefabText.TryGetValue(blueprint.Id, out string prefabs) && ContainsIgnoreCase(prefabs, normalizedQuery))
				score += 12;
			return score;
		}

		private void ApplyPostings<TRecord>(
			string normalizedQuery,
			Dictionary<string, int> scores,
			Dictionary<int, TRecord> docMap,
			Func<TRecord, int, bool, string> idSelector,
			int titleBit,
			int tagBit,
			int bodyBit)
		{
			var terms = new HashSet<string>(StringComparer.Ordinal);
			var singleChars = new HashSet<string>(StringComparer.Ordinal);
			TokenizeQuery(normalizedQuery, terms, singleChars);
			foreach (string term in terms)
			{
				if (!pack.SearchIndex.Terms.TryGetValue(term, out List<SearchPosting> postings))
					continue;
				foreach (SearchPosting posting in postings)
				{
					if (!docMap.TryGetValue(posting.DocIndex, out TRecord record))
						continue;
					string id = idSelector(record, posting.Mask, false);
					if (!scores.ContainsKey(id))
						continue;
					int weight = HighestBitWeight(posting.Mask, titleBit, tagBit, bodyBit, 12, 7, 2);
					scores[id] = scores[id] + weight;
				}
			}
			foreach (string character in singleChars)
			{
				if (!pack.SearchIndex.Chars.TryGetValue(character, out List<SearchPosting> postings))
					continue;
				foreach (SearchPosting posting in postings)
				{
					if (!docMap.TryGetValue(posting.DocIndex, out TRecord record))
						continue;
					string id = idSelector(record, posting.Mask, true);
					if (!scores.ContainsKey(id))
						continue;
					int weight = HighestBitWeight(posting.Mask, titleBit, tagBit, bodyBit, 5, 3, 1);
					scores[id] = scores[id] + weight;
				}
			}
		}

		private static int HighestBitWeight(int mask, int titleBit, int tagBit, int bodyBit, int titleWeight, int tagWeight, int bodyWeight)
		{
			if ((mask & titleBit) != 0)
				return titleWeight;
			if ((mask & tagBit) != 0)
				return tagWeight;
			if ((mask & bodyBit) != 0)
				return bodyWeight;
			return 0;
		}

		private static void TokenizeQuery(string normalized, HashSet<string> terms, HashSet<string> singleChars)
		{
			foreach (Match match in CjkRegex.Matches(normalized))
			{
				string run = match.Value;
				if (run.Length == 1)
				{
					singleChars.Add(run);
					continue;
				}
				for (int i = 0; i < run.Length - 1; i++)
					terms.Add(run.Substring(i, 2));
			}
			foreach (Match match in AsciiRegex.Matches(normalized))
			{
				string raw = match.Value;
				string full = raw.ToLowerInvariant();
				if (full.Length >= 2 || IsDigits(full))
					terms.Add(full);
				foreach (string part in SeparatorRegex.Split(raw))
				{
					if (part.Length == 0)
						continue;
					foreach (string piece in CaseSplitRegex.Split(part))
					{
						string token = piece.ToLowerInvariant();
						if (token.Length >= 2 || IsDigits(token))
							terms.Add(token);
					}
				}
			}
		}

		private static bool IsDigits(string value)
		{
			if (value.Length == 0)
				return false;
			for (int i = 0; i < value.Length; i++)
			{
				if (value[i] < '0' || value[i] > '9')
					return false;
			}
			return true;
		}

		internal static string NormalizeQuery(string query)
		{
			if (string.IsNullOrEmpty(query))
				return string.Empty;
			try
			{
				return WhitespaceRegex.Replace(query.Normalize(NormalizationForm.FormKC).Trim(), " ").ToLowerInvariant();
			}
			catch
			{
				return WhitespaceRegex.Replace(query.Trim(), " ").ToLowerInvariant();
			}
		}

		private static bool ContainsIgnoreCase(string text, string normalizedQuery)
		{
			if (string.IsNullOrEmpty(text) || normalizedQuery.Length == 0)
				return false;
			return text.IndexOf(normalizedQuery, StringComparison.OrdinalIgnoreCase) >= 0;
		}

		private static int CountOccurrencesIgnoreCase(string text, string needle, int limit)
		{
			if (string.IsNullOrEmpty(text) || needle.Length == 0)
				return 0;
			int count = 0;
			int index = 0;
			while (count < limit)
			{
				int found = text.IndexOf(needle, index, StringComparison.OrdinalIgnoreCase);
				if (found < 0)
					break;
				count++;
				index = found + needle.Length;
			}
			return count;
		}
	}
}
