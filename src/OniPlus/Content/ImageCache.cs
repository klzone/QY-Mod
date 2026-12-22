using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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
		private static MethodInfo loadImageMethod;
		private static bool loadImageResolved;
		private static bool loadImageIsInstance;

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

			string extension = Path.GetExtension(relative).ToLowerInvariant();
			if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
			{
				status = ImageLoadStatus.UnsupportedFormat;
				string shown = extension.Length == 0 ? "（无扩展名）" : extension;
				message = "当前 Unity LoadImage 不支持 " + shown + " 格式，已显示占位提示。";
				if (LoggedUnsupported.Add(relative))
					Debug.LogWarning("[OniPlus] 图片格式不受支持，跳过加载并显示占位：" + shown + " · " + relative);
				return null;
			}

			if (!ContentPackLocator.TryResolveInside(pack.RootDir, relative, out string fullPath))
			{
				status = ImageLoadStatus.PathRejected;
				message = "图片路径越界，已拒绝加载。";
				Debug.LogWarning("[OniPlus] 图片路径安全校验失败，已拒绝：" + relative);
				return null;
			}
			if (!ContentPackLocator.TryResolveExistingFile(pack.RootDir, relative, out fullPath))
			{
				status = ImageLoadStatus.Missing;
				message = "图片文件不存在或不可读：" + relative;
				Debug.LogWarning("[OniPlus] " + message);
				return null;
			}

			Texture2D texture = null;
			try
			{
				byte[] bytes = File.ReadAllBytes(fullPath);
				texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
				bool loaded = InvokeLoadImage(texture, bytes, true);
				if (!loaded || texture.width <= 0 || texture.height <= 0)
				{
					DestroyTexture(texture);
					status = ImageLoadStatus.DecodeFailed;
					message = "图片解码失败（可能是 Unity LoadImage 不支持的编码）：" + extension;
					if (LoggedDecodeFailures.Add(relative))
						Debug.LogWarning("[OniPlus] " + message + " · " + relative);
					return null;
				}
				texture.name = "OniPlusImage_" + Path.GetFileNameWithoutExtension(relative);
				texture.wrapMode = TextureWrapMode.Clamp;
				texture.filterMode = FilterMode.Bilinear;
			}
			catch (Exception ex)
			{
				DestroyTexture(texture);
				status = ImageLoadStatus.DecodeFailed;
				message = "图片读取或解码异常：" + ex.Message;
				if (LoggedDecodeFailures.Add(relative))
					Debug.LogWarning("[OniPlus] " + message + " · " + relative);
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

		/// <summary>
		/// Unity 6 exposes Texture2D.LoadImage via UnityEngine.ImageConversion in the optional
		/// UnityEngine.ImageConversionModule assembly. That module is not part of the local
		/// compile-time reference set, so resolve the same LoadImage API at runtime; fall back
		/// to the legacy instance method name if present.
		/// </summary>
		private static bool InvokeLoadImage(Texture2D texture, byte[] bytes, bool markNonReadable)
		{
			if (!loadImageResolved)
			{
				loadImageResolved = true;
				try
				{
					Type conversion = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule")
						?? Type.GetType("UnityEngine.ImageConversion, UnityEngine.CoreModule");
					if (conversion == null)
					{
						foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
						{
							try
							{
								Type candidate = assembly.GetType("UnityEngine.ImageConversion", false);
								if (candidate != null)
								{
									conversion = candidate;
									break;
								}
							}
							catch
							{
								// Ignore dynamic or uninspectable assemblies.
							}
						}
					}
					if (conversion != null)
					{
						loadImageMethod = conversion.GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static, null,
							new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) }, null);
						if (loadImageMethod == null)
						{
							loadImageMethod = conversion.GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static, null,
								new[] { typeof(Texture2D), typeof(byte[]) }, null);
						}
						if (loadImageMethod != null)
							loadImageIsInstance = false;
					}
					if (loadImageMethod == null)
					{
						loadImageMethod = typeof(Texture2D).GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Instance, null,
							new[] { typeof(byte[]), typeof(bool) }, null)
							?? typeof(Texture2D).GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Instance, null,
								new[] { typeof(byte[]) }, null);
						if (loadImageMethod != null)
							loadImageIsInstance = true;
					}
					if (loadImageMethod == null)
						Debug.LogWarning("[OniPlus] 未找到 UnityEngine.ImageConversion.LoadImage，图片解码不可用。");
				}
				catch (Exception ex)
				{
					Debug.LogWarning("[OniPlus] 解析 LoadImage API 失败: " + ex.Message);
				}
			}
			if (loadImageMethod == null)
				return false;
			try
			{
				object result;
				int parameterCount = loadImageMethod.GetParameters().Length;
				if (loadImageIsInstance)
				{
					result = parameterCount >= 2
						? loadImageMethod.Invoke(texture, new object[] { bytes, markNonReadable })
						: loadImageMethod.Invoke(texture, new object[] { bytes });
				}
				else
				{
					result = parameterCount >= 3
						? loadImageMethod.Invoke(null, new object[] { texture, bytes, markNonReadable })
						: loadImageMethod.Invoke(null, new object[] { texture, bytes });
				}
				return result is bool && (bool)result;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] LoadImage 调用失败: " + ex.Message);
				return false;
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
