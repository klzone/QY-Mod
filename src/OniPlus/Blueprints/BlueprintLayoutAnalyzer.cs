using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OniPlus.Blueprints
{
	internal enum BlueprintSchematicCategory
	{
		Other = 0,
		Tile = 1,
		Insulation = 2,
		Permeable = 3,
		Door = 4,
		Liquid = 5,
		Gas = 6,
		Power = 7,
		Automation = 8,
		Core = 9
	}

	internal sealed class BlueprintBuildingEntry
	{
		public int X;
		public int Y;
		public string Def = string.Empty;
		public int Orientation;
		public int Flags;
		public readonly List<int> Elements = new List<int>();
	}

	internal sealed class BlueprintNameCount
	{
		public string Name = string.Empty;
		public int Count;
	}

	internal sealed class BlueprintLayoutData
	{
		public bool Valid;
		public string Error = string.Empty;
		public string FilePath = string.Empty;
		public string DisplayName = string.Empty;
		public int MinX;
		public int MinY;
		public int Width;
		public int Height;
		public int BuildingCount;
		public int SettingsCount;
		public readonly List<BlueprintBuildingEntry> Buildings = new List<BlueprintBuildingEntry>();
		public readonly List<BlueprintNameCount> MaterialCounts = new List<BlueprintNameCount>();
		public readonly List<BlueprintNameCount> CoreEquipment = new List<BlueprintNameCount>();
		public readonly List<string> Hints = new List<string>();
		public readonly HashSet<BlueprintSchematicCategory> CategoriesPresent = new HashSet<BlueprintSchematicCategory>();
	}

	/// <summary>
	/// Parses a local v3 .blueprint JSON into a deterministic grid layout, material
	/// summary, core-equipment top list and construction hints. Pure managed code.
	/// </summary>
	internal static class BlueprintLayoutAnalyzer
	{
		private static readonly Dictionary<int, string> MaterialNames = new Dictionary<int, string>
		{
			[-355957251] = "火成岩", [-105943486] = "花岗岩", [-1725038055] = "铜", [-1736594426] = "赤铜矿",
			[-755153220] = "铅", [493438017] = "砂岩", [1608833498] = "铁矿石", [183408504] = "沉积岩",
			[1306370440] = "铁", [-899253461] = "钢", [-1708952091] = "页岩", [-2079931820] = "钻石",
			[361868060] = "金汞齐", [1624244999] = "泥土", [623986332] = "玻璃", [1559722904] = "导热质",
			[-1142341158] = "聚丙烯", [-1713958528] = "超级隔热材料", [-279785280] = "金",
			[16214647] = "木材", [-1411918265] = "钴矿石", [2108244480] = "铝", [-1467370314] = "陶瓷",
			[-474151749] = "黑曜石"
		};

		internal static BlueprintLayoutData Analyze(string filePath, string displayName)
		{
			var data = new BlueprintLayoutData
			{
				FilePath = filePath ?? string.Empty,
				DisplayName = displayName ?? string.Empty
			};
			if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
			{
				data.Error = "本机未找到该 .blueprint 文件，无法生成结构简图。";
				return data;
			}
			try
			{
				JObject root;
				using (var textReader = new StringReader(File.ReadAllText(filePath, Encoding.UTF8)))
				using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
					root = JObject.Load(reader);
				JArray buildings = root["buildings"] as JArray;
				if (buildings == null)
				{
					data.Error = "蓝图文件缺少 buildings 列表。";
					return data;
				}
				int minX = int.MaxValue;
				int minY = int.MaxValue;
				int maxX = int.MinValue;
				int maxY = int.MinValue;
				int settingsCount = 0;
				var materials = new Dictionary<string, int>(StringComparer.Ordinal);
				var coreCounts = new Dictionary<string, int>(StringComparer.Ordinal);
				bool hasLiquidPump = false;
				bool hasGasPump = false;
				bool hasElectrolyzer = false;
				bool hasThermalCore = false;

				for (int i = 0; i < buildings.Count; i++)
				{
					JObject building = buildings[i] as JObject;
					if (building == null)
						continue;
					JObject offset = building["offset"] as JObject;
					int x = offset != null ? GetInt(offset, "x", 0) : 0;
					int y = offset != null ? GetInt(offset, "y", 0) : 0;
					string def = GetString(building, "buildingdef");
					if (def.Length == 0)
						def = "Unknown";
					var entry = new BlueprintBuildingEntry
					{
						X = x,
						Y = y,
						Def = def,
						Orientation = GetInt(building, "orientation", 0),
						Flags = GetInt(building, "flags", 0)
					};
					JArray selected = building["selected_elements"] as JArray;
					if (selected != null)
					{
						foreach (JToken token in selected)
						{
							if (token.Type != JTokenType.Integer)
								continue;
							int hash = token.Value<int>();
							entry.Elements.Add(hash);
							string material = MaterialName(hash);
							materials.TryGetValue(material, out int count);
							materials[material] = count + 1;
						}
					}
					JArray buildingData = building["buildingData"] as JArray;
					if (buildingData != null)
						settingsCount += buildingData.Count;
					data.Buildings.Add(entry);
					if (x < minX) minX = x;
					if (x > maxX) maxX = x;
					if (y < minY) minY = y;
					if (y > maxY) maxY = y;
					BlueprintSchematicCategory category = Classify(def);
					data.CategoriesPresent.Add(category);
					if (IsCoreEquipment(def))
					{
						coreCounts.TryGetValue(def, out int coreCount);
						coreCounts[def] = coreCount + 1;
						string lower = def.ToLowerInvariant();
						if (lower.Contains("liquidpump")) hasLiquidPump = true;
						if (lower.Contains("gaspump")) hasGasPump = true;
						if (lower.Contains("electrolyzer")) hasElectrolyzer = true;
						if (lower.Contains("aquatuner") || lower.Contains("turbine") || lower.Contains("thermoregulator") || lower.Contains("liquidconditioner"))
							hasThermalCore = true;
					}
				}
				if (data.Buildings.Count == 0 || minX == int.MaxValue)
				{
					data.Error = "蓝图 buildings 列表为空。";
					return data;
				}
				data.MinX = minX;
				data.MinY = minY;
				data.Width = maxX - minX + 1;
				data.Height = maxY - minY + 1;
				data.BuildingCount = data.Buildings.Count;
				data.SettingsCount = settingsCount;
				AddSortedCounts(materials, data.MaterialCounts, 8);
				AddSortedCounts(coreCounts, data.CoreEquipment, 8);
				BuildHints(data, hasLiquidPump, hasGasPump, hasElectrolyzer, hasThermalCore);
				data.Valid = true;
				return data;
			}
			catch (Exception ex)
			{
				data.Valid = false;
				data.Error = "解析蓝图失败：" + ex.Message;
				return data;
			}
		}

		internal static BlueprintSchematicCategory Classify(string def)
		{
			string lower = (def ?? string.Empty).ToLowerInvariant();
			if (lower.Contains("gaspermeablemembrane"))
				return BlueprintSchematicCategory.Permeable;
			if (lower.Contains("door") || lower.Contains("airlock") || lower.Contains("pressure"))
				return BlueprintSchematicCategory.Door;
			if (lower.Contains("insulationtile") || lower.Contains("insulatedtile") || lower.Contains("thermalblock"))
				return BlueprintSchematicCategory.Insulation;
			if (lower.Contains("tile") || lower.Contains("brick") || lower.Contains("block"))
				return BlueprintSchematicCategory.Tile;
			if (lower.Contains("liquid"))
				return BlueprintSchematicCategory.Liquid;
			if (lower.Contains("gas"))
				return BlueprintSchematicCategory.Gas;
			if (IsCoreEquipment(def))
				return BlueprintSchematicCategory.Core;
			if (lower.Contains("wire") || lower.Contains("battery") || lower.Contains("generator") || lower.Contains("transformer") || lower.Contains("power") || lower.Contains("turbine"))
				return BlueprintSchematicCategory.Power;
			if (lower.Contains("logic") || lower.Contains("automation") || lower.Contains("sensor") || lower.Contains("switch") || lower.Contains("signal"))
				return BlueprintSchematicCategory.Automation;
			return BlueprintSchematicCategory.Other;
		}

		internal static bool IsCoreEquipment(string def)
		{
			string lower = (def ?? string.Empty).ToLowerInvariant();
			if (lower.Length == 0 || lower.Contains("wire") || lower.Contains("conduit") || lower.Contains("tile") || lower.Contains("door")
				|| lower.Contains("membrane") || lower.Contains("bridge") || lower.Contains("valve") || lower.Contains("shutoff"))
				return false;
			return lower.Contains("generator") || lower.Contains("battery") || lower.Contains("transformer") || lower.Contains("pump")
				|| lower.Contains("turbine") || lower.Contains("aquatuner") || lower.Contains("thermoregulator") || lower.Contains("refinery")
				|| lower.Contains("polymerizer") || lower.Contains("forge") || lower.Contains("crusher") || lower.Contains("kiln")
				|| lower.Contains("electrolyzer") || lower.Contains("skimmer") || lower.Contains("sieve") || lower.Contains("desalinator")
				|| lower.Contains("conditioner") || lower.Contains("filter") || lower.Contains("reservoir") || lower.Contains("refrigerator")
				|| lower.Contains("grill") || lower.Contains("cooker") || lower.Contains("musher") || lower.Contains("research")
				|| lower.Contains("telescope") || lower.Contains("geotuner") || lower.Contains("storage") || lower.Contains("ration");
		}

		internal static string MaterialName(int hash)
		{
			return MaterialNames.TryGetValue(hash, out string name) ? name : "材料#" + hash;
		}

		private static void AddSortedCounts(Dictionary<string, int> source, List<BlueprintNameCount> target, int limit)
		{
			var entries = new List<KeyValuePair<string, int>>(source);
			entries.Sort((left, right) =>
			{
				int countCompare = right.Value.CompareTo(left.Value);
				return countCompare != 0 ? countCompare : string.CompareOrdinal(left.Key, right.Key);
			});
			for (int i = 0; i < entries.Count && i < limit; i++)
				target.Add(new BlueprintNameCount { Name = entries[i].Key, Count = entries[i].Value });
		}

		private static void BuildHints(BlueprintLayoutData data, bool hasLiquidPump, bool hasGasPump, bool hasElectrolyzer, bool hasThermalCore)
		{
			bool hasLiquid = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Liquid);
			bool hasGas = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Gas);
			bool hasDoor = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Door);
			bool hasPermeable = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Permeable);
			bool hasPower = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Power);
			bool hasAutomation = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Automation);
			bool hasInsulation = data.CategoriesPresent.Contains(BlueprintSchematicCategory.Insulation);
			string name = data.DisplayName ?? string.Empty;
			if (hasDoor && (hasLiquid || hasGas))
				data.Hints.Add("检测到门类与液体/气体管路组合，可作为水门或气密隔离结构参考，注意液量与两侧压差。");
			if (hasPermeable)
				data.Hints.Add("含透气砖/透气膜，可辅助气体交换或分区，注意与液体接触时的行为。");
			if (hasThermalCore || name.IndexOf("冷却", StringComparison.Ordinal) >= 0)
				data.Hints.Add("含液冷/温控核心设备，建议先完成隔热围护与冷却液循环再启动。");
			if (hasElectrolyzer || name.IndexOf("制氧", StringComparison.Ordinal) >= 0 || name.IndexOf("高压", StringComparison.Ordinal) >= 0)
				data.Hints.Add("与制氧/气压结构相关，注意气密围护、排气通道与气压控制。");
			if (hasPower || hasAutomation)
				data.Hints.Add("含电力或自动化线路，建议将高瓦线、变压器与自动化信号分层布线。");
			if (hasLiquidPump || hasGasPump)
				data.Hints.Add("包含液体/气体泵或排口，施工时注意管道进出方向与桥接优先级。");
			if ((hasInsulation || hasLiquid) && data.Hints.Count < 5)
				data.Hints.Add("含隔热砖或液体管路，注意砖块包覆顺序与管道隔热段连续性。");
			if (data.Hints.Count == 0)
				data.Hints.Add("未识别到特殊结构关键词，请按结构简图逐格确认砖块、管路与设备朝向。");
			if (data.Hints.Count > 5)
				data.Hints.RemoveRange(5, data.Hints.Count - 5);
		}

		private static string GetString(JObject obj, string key)
		{
			JToken token = obj[key];
			return token != null && token.Type == JTokenType.String ? (token.Value<string>() ?? string.Empty) : string.Empty;
		}

		private static int GetInt(JObject obj, string key, int fallback)
		{
			JToken token = obj[key];
			if (token == null)
				return fallback;
			try { return token.Value<int>(); } catch { return fallback; }
		}
	}
}
