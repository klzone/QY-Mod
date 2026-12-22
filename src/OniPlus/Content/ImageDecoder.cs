using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace OniPlus.Content
{
	/// <summary>
	/// Decodes one fresh, independently owned Texture2D from the local content pack.
	/// Callers own the returned texture and must call UnityEngine.Object.Destroy.
	/// ImageCache uses it for cached entry creation; pinned overlays use it for private copies.
	/// </summary>
	internal static class ImageDecoder
	{
		private static MethodInfo loadImageMethod;
		private static bool loadImageResolved;
		private static bool loadImageIsInstance;

		internal static Texture2D TryDecode(ContentPack pack, string relativeAsset, out ImageLoadStatus status, out string message)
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
			string extension = Path.GetExtension(relative).ToLowerInvariant();
			if (extension != ".png" && extension != ".jpg" && extension != ".jpeg")
			{
				status = ImageLoadStatus.UnsupportedFormat;
				string shown = extension.Length == 0 ? "（无扩展名）" : extension;
				message = "当前 Unity LoadImage 不支持 " + shown + " 格式，已显示占位提示。";
				return null;
			}
			if (!ContentPackLocator.TryResolveInside(pack.RootDir, relative, out string fullPath))
			{
				status = ImageLoadStatus.PathRejected;
				message = "图片路径越界，已拒绝加载。";
				return null;
			}
			if (!ContentPackLocator.TryResolveExistingFile(pack.RootDir, relative, out fullPath))
			{
				status = ImageLoadStatus.Missing;
				message = "图片文件不存在或不可读：" + relative;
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
					UnityEngine.Object.Destroy(texture);
					status = ImageLoadStatus.DecodeFailed;
					message = "图片解码失败（可能是 Unity LoadImage 不支持的编码）：" + extension;
					return null;
				}
				texture.name = "OniPlusImage_" + Path.GetFileNameWithoutExtension(relative);
				texture.wrapMode = TextureWrapMode.Clamp;
				texture.filterMode = FilterMode.Bilinear;
				return texture;
			}
			catch (Exception ex)
			{
				if (texture != null)
					UnityEngine.Object.Destroy(texture);
				status = ImageLoadStatus.DecodeFailed;
				message = "图片读取或解码异常：" + ex.Message;
				return null;
			}
		}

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
	}
}
