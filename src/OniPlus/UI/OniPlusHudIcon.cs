using System;
using UnityEngine;

namespace OniPlus.UI
{
	internal sealed class HudIconAsset
	{
		internal Texture2D Texture;
		internal Sprite Sprite;

		internal void Destroy()
		{
			if (Sprite != null)
			{
				UnityEngine.Object.Destroy(Sprite);
				Sprite = null;
			}
			if (Texture != null)
			{
				UnityEngine.Object.Destroy(Texture);
				Texture = null;
			}
		}
	}

	/// <summary>
	/// Draws the OniPlus HUD badge at runtime (deep teal rounded badge, bright cyan
	/// rim, warm-gold blueprint accents and an open-book glyph). No external assets.
	/// </summary>
	internal static class OniPlusHudIcon
	{
		internal const int TextureSize = 64;

		private static readonly Color TopFill = new Color(0.11f, 0.31f, 0.43f, 1f);
		private static readonly Color BottomFill = new Color(0.035f, 0.12f, 0.19f, 1f);
		private static readonly Color GlowColor = new Color(0.18f, 0.55f, 0.66f, 1f);
		private static readonly Color GridColor = new Color(0.55f, 0.92f, 0.95f, 1f);
		private static readonly Color BorderLight = new Color(0.48f, 0.94f, 0.93f, 1f);
		private static readonly Color BorderDark = new Color(0.22f, 0.72f, 0.79f, 1f);
		private static readonly Color PageLight = new Color(0.88f, 0.97f, 0.95f, 1f);
		private static readonly Color PageShade = new Color(0.74f, 0.90f, 0.89f, 1f);
		private static readonly Color InkColor = new Color(0.08f, 0.29f, 0.38f, 1f);
		private static readonly Color GoldColor = new Color(1f, 0.79f, 0.33f, 1f);
		private static readonly Color GoldBright = new Color(1f, 0.92f, 0.64f, 1f);

		internal static HudIconAsset Create()
		{
			Texture2D texture = null;
			try
			{
				texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
				texture.name = "OniPlusHudIcon";
				texture.wrapMode = TextureWrapMode.Clamp;
				texture.filterMode = FilterMode.Bilinear;
				texture.SetPixels32(BuildPixels());
				texture.Apply(false, false);
				Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), 100f);
				sprite.name = "OniPlusHudIconSprite";
				return new HudIconAsset { Texture = texture, Sprite = sprite };
			}
			catch
			{
				if (texture != null)
					UnityEngine.Object.Destroy(texture);
				throw;
			}
		}

		private static Color32[] BuildPixels()
		{
			var pixels = new Color32[TextureSize * TextureSize];
			for (int yTop = 0; yTop < TextureSize; yTop++)
			{
				for (int x = 0; x < TextureSize; x++)
				{
					float px = x + 0.5f;
					float py = yTop + 0.5f;
					Color pixel = DrawPixel(px, py);
					pixels[(TextureSize - 1 - yTop) * TextureSize + x] = ToColor32(pixel);
				}
			}
			return pixels;
		}

		private static Color DrawPixel(float px, float py)
		{
			float outerDistance = RoundedRectDistance(px, py, 32f, 32f, 30.5f, 30.5f, 14f);
			float outerAlpha = Coverage(outerDistance);
			if (outerAlpha <= 0f)
				return new Color(0f, 0f, 0f, 0f);

			float vertical = Mathf.Clamp01((py - 2f) / 60f);
			Color fill = Color.Lerp(TopFill, BottomFill, vertical);
			float centerDistance = Mathf.Sqrt((px - 32f) * (px - 32f) + (py - 32f) * (py - 32f));
			float glow = Mathf.Clamp01(1f - centerDistance / 42f) * 0.18f;
			fill = Color.Lerp(fill, GlowColor, glow);

			bool inGridArea = px > 11f && px < 53f && py > 11f && py < 53f;
			if (inGridArea && (Mathf.Abs(px - 21.5f) < 0.55f || Mathf.Abs(px - 42.5f) < 0.55f
				|| Mathf.Abs(py - 21.5f) < 0.55f || Mathf.Abs(py - 42.5f) < 0.55f))
				fill = Color.Lerp(fill, GridColor, 0.20f);

			if (outerDistance > -3.6f)
			{
				Color border = Color.Lerp(BorderLight, BorderDark, vertical);
				float borderMix = Mathf.Clamp01((outerDistance + 3.6f) / 1.2f);
				fill = Color.Lerp(fill, border, borderMix);
			}
			Color pixel = new Color(fill.r, fill.g, fill.b, outerAlpha);

			// Open book: two pale pages with a narrow spine gap.
			float leftDistance = RoundedRectDistance(px, py, 23f, 34f, 8f, 13f, 2.5f);
			float rightDistance = RoundedRectDistance(px, py, 41f, 34f, 8f, 13f, 2.5f);
			float leftAlpha = Coverage(leftDistance);
			float rightAlpha = Coverage(rightDistance);
			if (leftAlpha > 0f)
				pixel = Blend(pixel, Color.Lerp(PageLight, PageShade, 0.18f), leftAlpha);
			if (rightAlpha > 0f)
				pixel = Blend(pixel, PageLight, rightAlpha);

			// Left page text lines.
			if (px > 17.4f && px < 28.6f && (Mathf.Abs(py - 28f) < 0.95f || Mathf.Abs(py - 32f) < 0.95f || Mathf.Abs(py - 36f) < 0.95f))
				pixel = Blend(pixel, InkColor, 0.72f);
			if (px > 17.4f && px < 24.5f && Mathf.Abs(py - 40f) < 0.95f)
				pixel = Blend(pixel, InkColor, 0.55f);

			// Right page blueprint grid (3 x 3 gold cells) and one line below.
			if (px >= 36.2f && px < 46.8f && py >= 24.8f && py < 35.4f)
			{
				float gx = (px - 36.2f) % 3.9f;
				float gy = (py - 24.8f) % 3.7f;
				if (gx < 2.5f && gy < 2.5f)
					pixel = Blend(pixel, Color.Lerp(GoldColor, GoldBright, gy / 2.5f), 0.95f);
			}
			if (px > 36.4f && px < 46.6f && Mathf.Abs(py - 40f) < 0.95f)
				pixel = Blend(pixel, InkColor, 0.62f);

			// Gold spine between the pages.
			if (px > 31.1f && px < 32.9f && py > 20.5f && py < 47.5f)
			{
				float spineMix = Mathf.Clamp01(Mathf.Min(px - 31.1f, 32.9f - px) / 0.8f);
				pixel = Blend(pixel, GoldColor, spineMix);
			}

			// Warm-gold sparkle near the top-right corner.
			float sparkle = Mathf.Abs(px - 53f) + Mathf.Abs(py - 10.5f);
			if (sparkle < 3.4f)
			{
				float sparkleAlpha = Mathf.Clamp01((3.4f - sparkle) / 1.2f);
				Color sparkleColor = sparkle < 1.1f ? GoldBright : GoldColor;
				pixel = Blend(pixel, sparkleColor, sparkleAlpha);
			}
			return pixel;
		}

		private static float RoundedRectDistance(float px, float py, float cx, float cy, float halfWidth, float halfHeight, float radius)
		{
			float dx = Mathf.Abs(px - cx) - halfWidth + radius;
			float dy = Mathf.Abs(py - cy) - halfHeight + radius;
			float ax = Mathf.Max(dx, 0f);
			float ay = Mathf.Max(dy, 0f);
			return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
		}

		private static float Coverage(float distance)
		{
			return Mathf.Clamp01(0.5f - distance);
		}

		private static Color Blend(Color dst, Color src, float alpha)
		{
			float a = Mathf.Clamp01(alpha);
			float outAlpha = a + dst.a * (1f - a);
			if (outAlpha <= 0.0001f)
				return new Color(0f, 0f, 0f, 0f);
			float r = (src.r * a + dst.r * dst.a * (1f - a)) / outAlpha;
			float g = (src.g * a + dst.g * dst.a * (1f - a)) / outAlpha;
			float b = (src.b * a + dst.b * dst.a * (1f - a)) / outAlpha;
			return new Color(r, g, b, outAlpha);
		}

		private static Color32 ToColor32(Color color)
		{
			return new Color32(
				(byte)Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255),
				(byte)Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255),
				(byte)Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255),
				(byte)Mathf.Clamp(Mathf.RoundToInt(color.a * 255f), 0, 255));
		}
	}
}
