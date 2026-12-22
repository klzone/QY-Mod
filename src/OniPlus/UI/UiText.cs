using System;
using System.Collections.Generic;
using System.Text;

namespace OniPlus.UI
{
	/// <summary>
	/// Plain-text measuring and chunking helpers for PLib labels (TMP word wrapping is
	/// disabled by the PUITuning styles, so lines are wrapped explicitly).
	/// </summary>
	internal static class UiText
	{
		internal static int CharWidth(char c)
		{
			return c > 0x2E7F ? 2 : 1;
		}

		internal static string Flatten(string text)
		{
			if (string.IsNullOrEmpty(text))
				return string.Empty;
			return text.Replace("\r", " ").Replace("\n", " ");
		}

		internal static string Truncate(string text, int maxUnits)
		{
			string flat = Flatten(text);
			if (maxUnits <= 0 || flat.Length == 0)
				return flat;
			int units = 0;
			var builder = new StringBuilder();
			foreach (char c in flat)
			{
				int width = CharWidth(c);
				if (units + width > maxUnits - 1)
				{
					builder.Append('…');
					return builder.ToString();
				}
				builder.Append(c);
				units += width;
			}
			return builder.ToString();
		}

		internal static List<string> WrapLine(string line, int maxUnits)
		{
			var lines = new List<string>();
			if (string.IsNullOrEmpty(line))
			{
				lines.Add(string.Empty);
				return lines;
			}
			var builder = new StringBuilder();
			int units = 0;
			foreach (char c in line)
			{
				int width = CharWidth(c);
				if (units + width > maxUnits && builder.Length > 0)
				{
					lines.Add(builder.ToString());
					builder.Clear();
					units = 0;
				}
				builder.Append(c);
				units += width;
			}
			if (builder.Length > 0)
				lines.Add(builder.ToString());
			if (lines.Count == 0)
				lines.Add(string.Empty);
			return lines;
		}

		internal static List<string> WrapText(string text, int maxUnits, int maxLines)
		{
			var lines = new List<string>();
			if (string.IsNullOrEmpty(text))
			{
				lines.Add(string.Empty);
				return lines;
			}
			string normalized = text.Replace("\r", string.Empty);
			foreach (string paragraph in normalized.Split('\n'))
				lines.AddRange(WrapLine(paragraph, maxUnits));
			if (maxLines > 0 && lines.Count > maxLines)
			{
				lines.RemoveRange(maxLines, lines.Count - maxLines);
				string last = lines[maxLines - 1];
				lines[maxLines - 1] = (last.Length > 1 ? last.Substring(0, last.Length - 1) : string.Empty) + "…";
			}
			return lines;
		}

		/// <summary>
		/// Splits article body text into labels no larger than maxChars (default 1500),
		/// wrapping each source line to maxUnits and preserving paragraph breaks. This keeps
		/// each TextMeshPro mesh well below the 65k vertex limit.
		/// </summary>
		internal static List<string> ChunkText(string text, int maxUnits, int maxChars)
		{
			var chunks = new List<string>();
			var current = new StringBuilder();
			string normalized = string.IsNullOrEmpty(text) ? string.Empty : text.Replace("\r", string.Empty);
			if (normalized.Length == 0)
			{
				chunks.Add(string.Empty);
				return chunks;
			}
			foreach (string paragraph in normalized.Split('\n'))
			{
				List<string> lines = WrapLine(paragraph, maxUnits);
				foreach (string line in lines)
				{
					int extra = line.Length + (current.Length > 0 ? 1 : 0);
					if (current.Length > 0 && current.Length + extra > maxChars)
					{
						chunks.Add(current.ToString());
						current.Clear();
					}
					if (current.Length > 0)
						current.Append('\n');
					current.Append(line);
					while (current.Length > maxChars)
					{
						string full = current.ToString();
						chunks.Add(full.Substring(0, maxChars));
						current.Clear();
						current.Append(full.Substring(maxChars));
					}
				}
			}
			if (current.Length > 0)
				chunks.Add(current.ToString());
			if (chunks.Count == 0)
				chunks.Add(string.Empty);
			return chunks;
		}

		/// <summary>
		/// Splits text into natural paragraph chunks no longer than maxChars so each
		/// TextMeshProUGUI mesh stays far below the 65k vertex limit. Lines are not
		/// pre-wrapped here; TMP word wrapping handles wrapping inside each block.
		/// </summary>
		internal static List<string> SplitParagraphChunks(string text, int maxChars)
		{
			var chunks = new List<string>();
			string normalized = string.IsNullOrEmpty(text) ? string.Empty : text.Replace("\r", string.Empty);
			if (normalized.Length == 0)
			{
				chunks.Add(string.Empty);
				return chunks;
			}
			if (maxChars < 1)
				maxChars = 1500;
			string[] paragraphs = normalized.Split(new[] { "\n\n" }, StringSplitOptions.None);
			var current = new StringBuilder();
			foreach (string paragraph in paragraphs)
			{
				if (paragraph.Length > maxChars)
				{
					if (current.Length > 0)
					{
						chunks.Add(current.ToString());
						current.Clear();
					}
					int offset = 0;
					while (offset < paragraph.Length)
					{
						int length = Math.Min(maxChars, paragraph.Length - offset);
						chunks.Add(paragraph.Substring(offset, length));
						offset += length;
					}
					continue;
				}
				int extra = paragraph.Length + (current.Length > 0 ? 2 : 0);
				if (current.Length > 0 && current.Length + extra > maxChars)
				{
					chunks.Add(current.ToString());
					current.Clear();
				}
				if (current.Length > 0)
					current.Append("\n\n");
				current.Append(paragraph);
			}
			if (current.Length > 0)
				chunks.Add(current.ToString());
			if (chunks.Count == 0)
				chunks.Add(string.Empty);
			return chunks;
		}
	}
}
