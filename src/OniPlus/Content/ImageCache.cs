using System;
using System.Collections.Generic;
using UnityEngine;

namespace OniPlus.Content
{
	internal enum ImageLoadStatus
	{
		Ok,
		NoPack,
		PathRejected,
		Missing,
		UnsupportedFormat,
		DecodeFailed
	}

	/// <summary>
	/// Lazy LRU cache for article images. Never preloads the pack's 4,126 local files;
	/// keeps at most 12 Texture2D instances and explicitly destroys evicted textures with
	/// UnityEngine.Object.Destroy. Panel close clears and destroys every cached texture.
	/// Pinned overlays must call ImageDecoder.TryDecode for their own private texture copies.
	/// </summary>
	internal static class ImageCache
	{
		internal const int MaxEntries = 12;

		private sealed class CacheEntry
		{
			public string Key = string.Empty;
			public Texture2D Texture;
			public LinkedListNode<CacheEntry> Node;
		}

		private static readonly Dictionary<string, CacheEntry> Entries = new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
		private static readonly LinkedList<CacheEntry> Lru = new LinkedList<CacheEntry>();
		private static readonly HashSet<string> LoggedUnsupported = new HashSet<string>(StringComparer.Ordinal);
		private static readonly HashSet<string> LoggedDecodeFailures = new HashSet<string>(StringComparer.Ordinal);

		internal static int Count => Entries.Count;

		internal static Texture2D Get(ContentPack pack, string relativeAsset, out ImageLoadStatus status, out string message)
		{
			status = ImageLoadStatus.Ok;
			message = string.Empty;
			if (pack == null || string.IsNullOrEmpty(pack.RootDir) || string.IsNullOrEmpty(relativeAsset))
			{
				status = ImageLoadStatus.NoPack;
				message = "内容包未加载，无法读取图片。";
				return null;
			}
			string relative = relativeAsset.Replace('\\', '/');
			string key = pack.RootDir + "|" + relative;
			if (Entries.TryGetValue(key, out CacheEntry existing))
			{
				Touch(existing);
				return existing.Texture;
			}

			Texture2D texture = ImageDecoder.TryDecode(pack, relative, out status, out message);
			if (texture == null)
			{
				switch (status)
				{
					case ImageLoadStatus.UnsupportedFormat:
						if (LoggedUnsupported.Add(relative))
							Debug.LogWarning("[OniPlus] " + message + " · " + relative);
						break;
					case ImageLoadStatus.DecodeFailed:
						if (LoggedDecodeFailures.Add(relative))
							Debug.LogWarning("[OniPlus] " + message + " · " + relative);
						break;
					case ImageLoadStatus.PathRejected:
						Debug.LogWarning("[OniPlus] " + message + " · " + relative);
						break;
					case ImageLoadStatus.Missing:
						Debug.LogWarning("[OniPlus] " + message);
						break;
				}
				return null;
			}

			var entry = new CacheEntry { Key = key, Texture = texture };
			entry.Node = Lru.AddFirst(entry);
			Entries[key] = entry;
			while (Entries.Count > MaxEntries)
				EvictOldest();
			return texture;
		}

		private static void Touch(CacheEntry entry)
		{
			if (entry.Node != null && entry.Node.List != null)
			{
				Lru.Remove(entry.Node);
				Lru.AddFirst(entry.Node);
			}
		}

		private static void EvictOldest()
		{
			LinkedListNode<CacheEntry> oldest = Lru.Last;
			if (oldest == null)
				return;
			CacheEntry entry = oldest.Value;
			Lru.RemoveLast();
			Entries.Remove(entry.Key);
			DestroyTexture(entry.Texture);
			Debug.Log("[OniPlus] ImageCache 淘汰纹理并释放显存：" + entry.Key + "（上限 " + MaxEntries + " 张）");
		}

		internal static void Clear()
		{
			int released = 0;
			foreach (CacheEntry entry in Entries.Values)
			{
				if (DestroyTexture(entry.Texture))
					released++;
			}
			Entries.Clear();
			Lru.Clear();
			LoggedUnsupported.Clear();
			LoggedDecodeFailures.Clear();
			if (released > 0)
				Debug.Log("[OniPlus] ImageCache 已释放 " + released + " 张缓存纹理（面板关闭）。");
		}

		private static bool DestroyTexture(Texture2D texture)
		{
			if (texture == null)
				return false;
			try
			{
				UnityEngine.Object.Destroy(texture);
				return true;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 释放纹理失败: " + ex.Message);
				return false;
			}
		}
	}
}
