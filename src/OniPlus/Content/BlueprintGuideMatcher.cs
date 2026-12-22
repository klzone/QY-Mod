using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace OniPlus.Content
{
	internal sealed class GuideArticleMatch
	{
		public ArticleRecord Article;
		public int Score;
		public readonly List<string> Keywords = new List<string>();
	}

	internal sealed class GuideImageRef
	{
		public ArticleRecord Article;
		public ArticleImageRef Image;
		public int ArticleScore;
	}

	internal sealed class BlueprintGuideResult
	{
		public readonly List<GuideArticleMatch> Matches = new List<GuideArticleMatch>();
		public readonly List<GuideImageRef> Images = new List<GuideImageRef>();

		public GuideArticleMatch BestMatch => Matches.Count > 0 ? Matches[0] : null;
		public bool HasGuideImages => Images.Count > 0;
	}

	internal sealed class BlueprintGuideReference
	{
		public string ArticleId = string.Empty;
		public string ArticleTitle = string.Empty;
		public readonly List<string> Paragraphs = new List<string>();
	}

	/// <summary>
	/// Pure keyword/bigram matcher between local blueprints and the 146 local guide
	/// articles. It also extracts short construction-relevant paragraph snippets and
	/// never logs or copies full private article content.
	/// </summary>
	internal sealed class BlueprintGuideMatcher
	{
		private const int MaxImages = 30;
		private const int MaxParagraphChars = 240;

		private static readonly Regex SideSuffixRegex = new Regex(@"[-－].*$", RegexOptions.Compiled);
		private static readonly Regex LeadingQuantityRegex = new Regex(@"^[0-9零一二三四五六七八九十]+[类个人只格]", RegexOptions.Compiled);
		private static readonly Regex TrailingQuantityRegex = new Regex(@"[0-9]+[只个人格类]", RegexOptions.Compiled);
		private static readonly Regex ChineseRunRegex = new Regex(@"[\u3400-\u4dbf\u4e00-\u9fff]+", RegexOptions.Compiled);
		private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);
		private static readonly Regex ParagraphSplitRegex = new Regex(@"\n\s*\n", RegexOptions.Compiled);
		private static readonly Regex BoilerplateRegex = new Regex(@"^(作者|更新时间|来源|原文|转载|编辑|校对|B站|bilibili|语雀|本文|版权)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly HashSet<string> StopBigrams = new HashSet<string>(StringComparer.Ordinal)
		{
			"模块", "基地", "中央", "开发", "养殖", "布局", "系统", "设计", "高压", "普通", "蒸汽", "研究"
		};

		private static readonly Dictionary<string, string[]> SemanticKeywords = new Dictionary<string, string[]>(StringComparer.Ordinal)
		{
			["制氧"] = new[] { "制氧", "电解", "氧气" },
			["水库"] = new[] { "水库", "储水", "水池", "蓄水", "液库" },
			["储水"] = new[] { "储水", "水库", "水池", "液库" },
			["保鲜"] = new[] { "保鲜", "厨房", "餐厅", "食物" },
			["厨房"] = new[] { "厨房", "保鲜", "餐厅", "食物" },
			["冷却"] = new[] { "冷却", "液冷", "蒸汽机", "温控" },
			["火山"] = new[] { "火山", "地热", "岩浆", "喷孔" },
			["储油石"] = new[] { "储油石", "石油", "原油", "油井" },
			["养殖"] = new[] { "养殖", "喂养", "牧场" },
			["喂养"] = new[] { "喂养", "养殖" },
			["科研"] = new[] { "科研", "研究", "研究站" },
			["研究"] = new[] { "研究", "科研", "研究站" },
			["基地"] = new[] { "基地", "布局", "复制人" },
			["开拓"] = new[] { "开拓", "基地", "复制人" },
			["太空"] = new[] { "太空", "火箭", "舱" },
			["火箭"] = new[] { "火箭", "太空" },
			["发电"] = new[] { "发电", "电力", "电池", "电网", "蒸汽机" },
			["电池"] = new[] { "电池", "电力", "电网" },
			["消毒"] = new[] { "消毒", "杀菌", "氯" },
			["炼钢"] = new[] { "炼钢", "金属精炼", "冶炼" },
			["冶炼"] = new[] { "冶炼", "炼钢", "金属精炼" },
			["炼油"] = new[] { "炼油", "石油", "塑料", "聚合物" },
			["塑料"] = new[] { "塑料", "聚合物", "炼油" },
			["高压"] = new[] { "高压", "气密", "气压" },
			["普通"] = new[] { "普通", "常压", "电解" },
			["复制人"] = new[] { "复制人", "基地" },
			["哈奇"] = new[] { "哈奇", "甲虫" },
			["甲虫"] = new[] { "甲虫", "哈奇" },
			["狐鹿"] = new[] { "狐鹿" },
			["发光虫"] = new[] { "发光虫" },
			["尖兽"] = new[] { "尖块兽", "尖兽" },
			["逸晰"] = new[] { "逸蜥", "逸晰" },
			["鹦鹉"] = new[] { "霸王鹦", "鹦鹉" },
			["研究仓"] = new[] { "研究", "科研", "太空员舱" },
			["蒸汽"] = new[] { "蒸汽", "蒸汽机", "蒸汽喷孔" },
			["工厂"] = new[] { "工厂", "工业", "精炼" }
		};

		private static readonly Dictionary<string, string[]> TagKeywords = new Dictionary<string, string[]>(StringComparer.Ordinal)
		{
			["液体管理"] = new[] { "液体", "液冷", "水库", "管道", "水泵" },
			["电力"] = new[] { "电力", "发电", "电池" },
			["自动化"] = new[] { "自动化", "逻辑", "信号" },
			["温控"] = new[] { "温控", "冷却", "液冷", "隔热" },
			["辐射"] = new[] { "辐射" },
			["火箭与太空"] = new[] { "太空", "火箭" },
			["基地布局"] = new[] { "基地", "布局", "复制人" },
			["冶炼与工业"] = new[] { "冶炼", "炼钢", "金属精炼" },
			["石化"] = new[] { "石化", "石油", "塑料", "炼油" },
			["消毒"] = new[] { "消毒" },
			["种植"] = new[] { "种植", "植物", "农场" },
			["养殖"] = new[] { "养殖", "喂养" },
			["制氧"] = new[] { "制氧", "氧气", "电解" },
			["火山与地热"] = new[] { "火山", "地热", "岩浆" }
		};

		private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["逸晰"] = "逸蜥",
			["尖兽"] = "尖块兽",
			["鹦鹉"] = "霸王鹦"
		};

		private static readonly string[] ConstructionKeywords =
		{
			"建设", "建造", "步骤", "施工", "要诀", "关键", "注意", "原理", "水门", "气体", "空气", "液体",
			"液冷", "管道", "布局", "接法", "连接", "温度", "隔热", "密封", "气密", "启动", "材料", "运行",
			"功率", "蒸汽", "电力", "自动化", "抽气", "排气", "进水", "出水", "循环"
		};

		private sealed class DocIndex
		{
			public ArticleRecord Article;
			public string Title;
			public string Tags;
			public string Chapter;
			public string Summary;
			public string Body;
		}

		private readonly ContentPack pack;
		private readonly List<DocIndex> docs = new List<DocIndex>();

		internal BlueprintGuideMatcher(ContentPack pack)
		{
			this.pack = pack;
			if (pack == null)
				return;
			foreach (ArticleRecord article in pack.Articles)
			{
				try
				{
					ArticleBody body = ContentPackLoader.TryGetBody(article, out _);
					docs.Add(new DocIndex
					{
						Article = article,
						Title = Normalize(article.Title),
						Tags = Normalize(string.Join(" ", article.Tags.ToArray())),
						Chapter = Normalize(article.ChapterText),
						Summary = Normalize(article.Summary),
						Body = body != null ? Normalize(body.PlainText) : string.Empty
					});
				}
				catch
				{
					// Skip malformed entries; matching must never throw into the UI.
				}
			}
		}

		internal BlueprintGuideResult Match(BlueprintRecord blueprint)
		{
			var result = new BlueprintGuideResult();
			if (blueprint == null || string.IsNullOrEmpty(blueprint.Name) || docs.Count == 0)
				return result;
			try
			{
				List<string> terms = BuildTerms(blueprint, out List<string> bigrams, out List<string> tagTerms, out string baseName);
				var scored = new List<GuideArticleMatch>();
				string baseLower = Normalize(baseName);
				foreach (DocIndex doc in docs)
				{
					int score = 0;
					int titleHits = 0;
					var keywords = new List<string>();
					if (baseLower.Length >= 2 && doc.Title.IndexOf(baseLower, StringComparison.Ordinal) >= 0)
					{
						score += 45;
						titleHits++;
						keywords.Add(baseName);
					}
					foreach (string term in terms)
					{
						if (doc.Title.IndexOf(term, StringComparison.Ordinal) >= 0)
						{
							score += 13;
							titleHits++;
							keywords.Add(term);
						}
						else if (doc.Tags.IndexOf(term, StringComparison.Ordinal) >= 0)
						{
							score += 6;
							keywords.Add(term);
						}
						else if (doc.Chapter.IndexOf(term, StringComparison.Ordinal) >= 0 || doc.Summary.IndexOf(term, StringComparison.Ordinal) >= 0)
						{
							score += 4;
							keywords.Add(term);
						}
						else
						{
							int count = CountOccurrences(doc.Body, term, 2);
							if (count > 0)
								score += count;
						}
					}
					foreach (string bg in bigrams)
					{
						if (doc.Title.IndexOf(bg, StringComparison.Ordinal) >= 0)
						{
							score += 6;
							titleHits++;
							keywords.Add(bg);
						}
						else if (doc.Tags.IndexOf(bg, StringComparison.Ordinal) >= 0)
							score += 3;
						else if (doc.Chapter.IndexOf(bg, StringComparison.Ordinal) >= 0)
							score += 2;
					}
					foreach (string term in tagTerms)
					{
						if (doc.Title.IndexOf(term, StringComparison.Ordinal) >= 0)
						{
							score += 4;
							keywords.Add(term);
						}
						else if (doc.Tags.IndexOf(term, StringComparison.Ordinal) >= 0)
							score += 3;
						else if (doc.Summary.IndexOf(term, StringComparison.Ordinal) >= 0)
							score += 2;
					}
					if (score >= 12 && (titleHits >= 1 || score >= 25))
					{
						var match = new GuideArticleMatch { Article = doc.Article, Score = score };
						foreach (string keyword in Distinct(keywords, 6))
							match.Keywords.Add(keyword);
						scored.Add(match);
					}
				}
				scored.Sort((left, right) =>
				{
					int compare = right.Score.CompareTo(left.Score);
					if (compare != 0)
						return compare;
					return string.CompareOrdinal(left.Article.Title, right.Article.Title);
				});
				int limit = Math.Min(5, scored.Count);
				for (int i = 0; i < limit; i++)
					result.Matches.Add(scored[i]);

				int articlesWithImages = 0;
				foreach (GuideArticleMatch match in result.Matches)
				{
					if (match.Article == null || match.Article.Images.Count == 0)
						continue;
					if (articlesWithImages >= 3 || result.Images.Count >= MaxImages)
						break;
					articlesWithImages++;
					var orderedImages = new List<ArticleImageRef>(match.Article.Images);
					orderedImages.Sort((left, right) => right.Bytes.CompareTo(left.Bytes));
					foreach (ArticleImageRef image in orderedImages)
					{
						if (result.Images.Count >= MaxImages)
							break;
						result.Images.Add(new GuideImageRef { Article = match.Article, Image = image, ArticleScore = match.Score });
					}
				}
			}
			catch
			{
				// Keep partial matches; never throw into UI.
			}
			return result;
		}

		internal List<BlueprintGuideReference> BuildReferences(BlueprintGuideResult result, BlueprintRecord blueprint, int maxArticles = 2, int maxParagraphsPerArticle = 3)
		{
			var references = new List<BlueprintGuideReference>();
			if (result == null || result.Matches.Count == 0)
				return references;
			int articles = 0;
			foreach (GuideArticleMatch match in result.Matches)
			{
				if (articles >= maxArticles || match.Article == null)
					break;
				ArticleBody body = ContentPackLoader.TryGetBody(match.Article, out _);
				if (body == null || string.IsNullOrEmpty(body.PlainText))
					continue;
				List<string> paragraphs = ExtractParagraphs(body.PlainText, match.Keywords, blueprint, maxParagraphsPerArticle);
				if (paragraphs.Count == 0)
					continue;
				var reference = new BlueprintGuideReference
				{
					ArticleId = match.Article.Id,
					ArticleTitle = match.Article.Title
				};
				reference.Paragraphs.AddRange(paragraphs);
				references.Add(reference);
				articles++;
			}
			return references;
		}

		private static List<string> ExtractParagraphs(string plainText, List<string> matchKeywords, BlueprintRecord blueprint, int maxParagraphs)
		{
			var result = new List<string>();
			if (string.IsNullOrEmpty(plainText) || maxParagraphs <= 0)
				return result;
			string normalized = plainText.Replace("\r", string.Empty);
			string[] raw = ParagraphSplitRegex.Split(normalized);
			if (raw.Length < 2)
				raw = normalized.Split('\n');
			var scored = new List<KeyValuePair<int, string>>();
			for (int i = 0; i < raw.Length; i++)
			{
				string paragraph = WhitespaceRegex.Replace(raw[i], " ").Trim();
				if (paragraph.Length < 12 || BoilerplateRegex.IsMatch(paragraph))
					continue;
				int score = 0;
				foreach (string keyword in ConstructionKeywords)
				{
					if (paragraph.IndexOf(keyword, StringComparison.Ordinal) >= 0)
						score++;
				}
				if (matchKeywords != null)
				{
					foreach (string keyword in matchKeywords)
					{
						if (paragraph.IndexOf(keyword, StringComparison.Ordinal) >= 0)
							score += 3;
					}
				}
				if (blueprint != null && !string.IsNullOrEmpty(blueprint.Name) && paragraph.IndexOf(blueprint.Name, StringComparison.Ordinal) >= 0)
					score += 4;
				if (paragraph.Length > 700)
					score--;
				scored.Add(new KeyValuePair<int, string>(score, paragraph));
			}
			if (scored.Count == 0)
				return result;
			var ordered = new List<KeyValuePair<int, string>>(scored);
			ordered.Sort((left, right) => right.Key.CompareTo(left.Key));
			var selected = new List<KeyValuePair<int, string>>();
			for (int i = 0; i < ordered.Count && selected.Count < maxParagraphs; i++)
				selected.Add(ordered[i]);
			selected.Sort((left, right) => scored.IndexOf(left).CompareTo(scored.IndexOf(right)));
			foreach (KeyValuePair<int, string> item in selected)
			{
				string text = item.Value.Length > MaxParagraphChars ? item.Value.Substring(0, MaxParagraphChars - 1).TrimEnd() + "…" : item.Value;
				result.Add(text);
			}
			return result;
		}

		private static List<string> BuildTerms(BlueprintRecord blueprint, out List<string> bigrams, out List<string> tagTerms, out string baseName)
		{
			var terms = new List<string>();
			string name = blueprint.Name ?? string.Empty;
			baseName = TrailingQuantityRegex.Replace(SideSuffixRegex.Replace(name, string.Empty), string.Empty).Trim();
			baseName = LeadingQuantityRegex.Replace(baseName, string.Empty).Trim();
			foreach (KeyValuePair<string, string[]> pair in SemanticKeywords)
			{
				if (name.IndexOf(pair.Key, StringComparison.Ordinal) >= 0)
					AddRangeDistinct(terms, pair.Value);
			}
			foreach (KeyValuePair<string, string> pair in Aliases)
			{
				if (name.IndexOf(pair.Key, StringComparison.Ordinal) >= 0)
					AddDistinct(terms, pair.Value);
			}
			bigrams = ExtractBigrams(baseName);
			tagTerms = new List<string>();
			if (blueprint.Tags != null)
			{
				foreach (string tag in blueprint.Tags)
				{
					if (tag != null && TagKeywords.TryGetValue(tag, out string[] keywords))
						AddRangeDistinct(tagTerms, keywords);
				}
			}
			return Distinct(terms, 40);
		}

		private static List<string> ExtractBigrams(string baseName)
		{
			var result = new List<string>();
			foreach (Match match in ChineseRunRegex.Matches(baseName ?? string.Empty))
			{
				string run = match.Value;
				for (int i = 0; i < run.Length - 1; i++)
				{
					string bg = run.Substring(i, 2);
					if (!StopBigrams.Contains(bg))
						AddDistinct(result, bg);
				}
			}
			return result;
		}

		private static void AddRangeDistinct(List<string> list, string[] values)
		{
			if (values == null)
				return;
			foreach (string value in values)
				AddDistinct(list, value);
		}

		private static void AddDistinct(List<string> list, string value)
		{
			if (!string.IsNullOrEmpty(value) && !list.Contains(value))
				list.Add(value);
		}

		private static List<string> Distinct(List<string> values, int max)
		{
			var result = new List<string>();
			foreach (string value in values)
			{
				if (!string.IsNullOrEmpty(value) && !result.Contains(value))
				{
					result.Add(value);
					if (result.Count >= max)
						break;
				}
			}
			return result;
		}

		private static string Normalize(string value)
		{
			return WhitespaceRegex.Replace((value ?? string.Empty).ToLowerInvariant(), " ").Trim();
		}

		private static int CountOccurrences(string text, string needle, int limit)
		{
			if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(needle))
				return 0;
			int count = 0;
			int index = 0;
			while (count < limit)
			{
				int found = text.IndexOf(needle, index, StringComparison.Ordinal);
				if (found < 0)
					break;
				count++;
				index = found + needle.Length;
			}
			return count;
		}
	}
}
