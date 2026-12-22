using System;
using UnityEngine;

namespace OniPlus.Blueprints
{
	/// <summary>
	/// Renders a colored pixel-grid schematic Texture2D from BlueprintLayoutData.
	/// Owns the single cached schematic texture and destroys it on blueprint switch,
	/// cache clear or panel close.
	/// </summary>
	internal static class BlueprintSchematicRenderer
	{
		private const int Margin = 8;
		private const int LegendHeight = 26;

		private static readonly BlueprintSchematicCategory[] LegendOrder =
		{
			BlueprintSchematicCategory.Insulation, BlueprintSchematicCategory.Tile, BlueprintSchematicCategory.Permeable,
			BlueprintSchematicCategory.Core, BlueprintSchematicCategory.Door, BlueprintSchematicCategory.Liquid,
			BlueprintSchematicCategory.Gas, BlueprintSchematicCategory.Power, BlueprintSchematicCategory.Automation,
			BlueprintSchematicCategory.Other
		};

		private static string cachedKey = string.Empty;
		private static BlueprintLayoutData cachedData;
		private static Texture2D cachedTexture;

		internal static BlueprintLayoutData GetOrRender(string filePath, string displayName, out Texture2D texture)
		{
			string key = (filePath ?? string.Empty) + "|" + (displayName ?? string.Empty);
			if (cachedTexture != null && cachedData != null && cachedKey == key)
			{
				texture = cachedTexture;
				return cachedData;
			}
			BlueprintLayoutData data = BlueprintLayoutAnalyzer.Analyze(filePath, displayName);
			DestroyCachedTexture();
			cachedKey = key;
			cachedData = data;
			if (data.Valid)
			{
				try
				{
					cachedTexture = Render(data);
					if (cachedTexture == null)
						data.Error = "生成结构简图失败。";
				}
				catch (Exception ex)
				{
					data.Error = "生成结构简图异常：" + ex.Message;
					DestroyCachedTexture();
				}
			}
			texture = cachedTexture;
			return data;
		}

		internal static void ClearCache()
		{
			DestroyCachedTexture();
			cachedData = null;
			cachedKey = string.Empty;
		}

		private static void DestroyCachedTexture()
		{
			if (cachedTexture != null)
			{
				try { UnityEngine.Object.Destroy(cachedTexture); } catch { }
				cachedTexture = null;
			}
		}

		private static Texture2D Render(BlueprintLayoutData data)
		{
			if (data == null || !data.Valid || data.Width <= 0 || data.Height <= 0)
				return null;
			int gridW = data.Width;
			int gridH = data.Height;
			// Higher base density keeps cell edges crisp when zoomed to 400% (Point sampling).
			int cell = Mathf.Clamp(Mathf.FloorToInt(900f / Mathf.Max(gridW, gridH)), 22, 52);
			int texW = Mathf.Max(220, Margin * 2 + gridW * cell);
			int gridY0 = Margin + LegendHeight;
			int texH = gridY0 + gridH * cell + Margin;
			Color32 background = C(14, 20, 27);
			Color32 cellBackground = C(22, 32, 42);
			var pixels = new Color32[texW * texH];
			for (int i = 0; i < pixels.Length; i++)
				pixels[i] = background;

			var masks = new int[gridW * gridH];
			foreach (BlueprintBuildingEntry building in data.Buildings)
			{
				int cx = building.X - data.MinX;
				int cy = building.Y - data.MinY;
				if (cx < 0 || cx >= gridW || cy < 0 || cy >= gridH)
					continue;
				BlueprintSchematicCategory category = BlueprintLayoutAnalyzer.Classify(building.Def);
				masks[cy * gridW + cx] |= 1 << (int)category;
			}

			int tileMask = (1 << (int)BlueprintSchematicCategory.Tile) | (1 << (int)BlueprintSchematicCategory.Insulation)
				| (1 << (int)BlueprintSchematicCategory.Permeable);
			for (int cy = 0; cy < gridH; cy++)
			{
				for (int cx = 0; cx < gridW; cx++)
				{
					int x0 = Margin + cx * cell;
					int y0 = gridY0 + cy * cell;
					FillRect(pixels, texW, texH, x0 + 1, y0 + 1, cell - 2, cell - 2, cellBackground);
					int mask = masks[cy * gridW + cx];
					if ((mask & tileMask) != 0)
					{
						Color32 fill = (mask & (1 << (int)BlueprintSchematicCategory.Insulation)) != 0
							? CategoryColor(BlueprintSchematicCategory.Insulation)
							: (mask & (1 << (int)BlueprintSchematicCategory.Permeable)) != 0
								? CategoryColor(BlueprintSchematicCategory.Permeable)
								: CategoryColor(BlueprintSchematicCategory.Tile);
						FillRect(pixels, texW, texH, x0 + 1, y0 + 1, cell - 2, cell - 2, fill);
					}
					else if ((mask & (1 << (int)BlueprintSchematicCategory.Other)) != 0)
					{
						FillRect(pixels, texW, texH, x0 + 3, y0 + 3, cell - 6, cell - 6, CategoryColor(BlueprintSchematicCategory.Other));
					}
					if ((mask & (1 << (int)BlueprintSchematicCategory.Door)) != 0)
						FillRect(pixels, texW, texH, x0 + cell / 2 - 2, y0 + 3, 4, cell - 6, CategoryColor(BlueprintSchematicCategory.Door));
					if ((mask & (1 << (int)BlueprintSchematicCategory.Core)) != 0)
					{
						int size = Mathf.Max(6, cell - 10);
						FillRect(pixels, texW, texH, x0 + (cell - size) / 2, y0 + (cell - size) / 2, size, size, CategoryColor(BlueprintSchematicCategory.Core));
					}
					if ((mask & (1 << (int)BlueprintSchematicCategory.Liquid)) != 0)
						FillRect(pixels, texW, texH, x0 + 2, y0 + 2, cell - 4, 3, CategoryColor(BlueprintSchematicCategory.Liquid));
					if ((mask & (1 << (int)BlueprintSchematicCategory.Gas)) != 0)
						FillRect(pixels, texW, texH, x0 + 2, y0 + cell - 5, cell - 4, 3, CategoryColor(BlueprintSchematicCategory.Gas));
					if ((mask & (1 << (int)BlueprintSchematicCategory.Power)) != 0)
						FillRect(pixels, texW, texH, x0 + 2, y0 + 4, 3, cell - 8, CategoryColor(BlueprintSchematicCategory.Power));
					if ((mask & (1 << (int)BlueprintSchematicCategory.Automation)) != 0)
						FillRect(pixels, texW, texH, x0 + cell - 5, y0 + 4, 3, cell - 8, CategoryColor(BlueprintSchematicCategory.Automation));
				}
			}

			int legendX = Margin;
			foreach (BlueprintSchematicCategory category in LegendOrder)
			{
				if (!data.CategoriesPresent.Contains(category) || legendX + 14 > texW)
					continue;
				FillRect(pixels, texW, texH, legendX, 8, 12, 12, CategoryColor(category));
				legendX += 18;
			}

			var texture = new Texture2D(texW, texH, TextureFormat.RGBA32, false);
			texture.name = "OniPlusBlueprintSchematic";
			texture.wrapMode = TextureWrapMode.Clamp;
			texture.filterMode = FilterMode.Point;
			texture.SetPixels32(pixels);
			texture.Apply(false, false);
			return texture;
		}

		private static void FillRect(Color32[] pixels, int width, int height, int x, int y, int rectWidth, int rectHeight, Color32 color)
		{
			int x0 = Math.Max(0, x);
			int y0 = Math.Max(0, y);
			int x1 = Math.Min(width, x + rectWidth);
			int y1 = Math.Min(height, y + rectHeight);
			for (int yy = y0; yy < y1; yy++)
			{
				int row = yy * width;
				for (int xx = x0; xx < x1; xx++)
					pixels[row + xx] = color;
			}
		}

		private static Color32 C(int r, int g, int b)
		{
			return new Color32((byte)r, (byte)g, (byte)b, 255);
		}

		internal static Color32 CategoryColor(BlueprintSchematicCategory category)
		{
			switch (category)
			{
				case BlueprintSchematicCategory.Insulation: return C(184, 143, 82);
				case BlueprintSchematicCategory.Tile: return C(107, 128, 148);
				case BlueprintSchematicCategory.Permeable: return C(56, 148, 158);
				case BlueprintSchematicCategory.Door: return C(191, 112, 235);
				case BlueprintSchematicCategory.Liquid: return C(51, 140, 255);
				case BlueprintSchematicCategory.Gas: return C(64, 217, 224);
				case BlueprintSchematicCategory.Power: return C(250, 209, 77);
				case BlueprintSchematicCategory.Automation: return C(102, 224, 128);
				case BlueprintSchematicCategory.Core: return C(255, 107, 53);
				default: return C(148, 158, 173);
			}
		}

		internal static string CategoryName(BlueprintSchematicCategory category)
		{
			switch (category)
			{
				case BlueprintSchematicCategory.Insulation: return "隔热砖";
				case BlueprintSchematicCategory.Tile: return "普通砖";
				case BlueprintSchematicCategory.Permeable: return "透气砖";
				case BlueprintSchematicCategory.Door: return "门类";
				case BlueprintSchematicCategory.Liquid: return "液体管路/泵";
				case BlueprintSchematicCategory.Gas: return "气体管路/泵";
				case BlueprintSchematicCategory.Power: return "电线";
				case BlueprintSchematicCategory.Automation: return "自动化";
				case BlueprintSchematicCategory.Core: return "核心设备";
				default: return "其他";
			}
		}

		internal static string CategoryHex(BlueprintSchematicCategory category)
		{
			Color32 c = CategoryColor(category);
			return c.r.ToString("X2") + c.g.ToString("X2") + c.b.ToString("X2");
		}
	}
}
