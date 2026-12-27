using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OniPlus.CycleCountdown
{
	internal enum CycleTaskStatus
	{
		Pending = 0,
		Completed = 1,
		Skipped = 2
	}

	internal enum CycleColorZone
	{
		Neutral = 0,
		Safe = 1,
		Warning = 2,
		Urgent = 3,
		Overdue = 4
	}

	/// <summary>
	/// Engine-independent linear RGB color used by the pure countdown logic. Unity
	/// presentation code converts it to UnityEngine.Color at the boundary.
	/// </summary>
	internal struct CycleRgb : IEquatable<CycleRgb>
	{
		public float R;
		public float G;
		public float B;

		public CycleRgb(float r, float g, float b)
		{
			R = r;
			G = g;
			B = b;
		}

		public static CycleRgb Lerp(CycleRgb from, CycleRgb to, float t)
		{
			if (t < 0f) t = 0f;
			if (t > 1f) t = 1f;
			return new CycleRgb(
				from.R + (to.R - from.R) * t,
				from.G + (to.G - from.G) * t,
				from.B + (to.B - from.B) * t);
		}

		public string ToHex()
		{
			return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", ToByte(R), ToByte(G), ToByte(B));
		}

		public static bool TryParseHex(string hex, out CycleRgb color)
		{
			color = default(CycleRgb);
			if (string.IsNullOrEmpty(hex))
				return false;
			string value = hex.Trim();
			if (value.Length != 7 || value[0] != '#')
				return false;
			int r, g, b;
			if (!TryParseByte(value, 1, out r) || !TryParseByte(value, 3, out g) || !TryParseByte(value, 5, out b))
				return false;
			color = new CycleRgb(r / 255f, g / 255f, b / 255f);
			return true;
		}

		private static bool TryParseByte(string text, int offset, out int value)
		{
			return int.TryParse(text.Substring(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
		}

		private static byte ToByte(float channel)
		{
			float clamped = channel < 0f ? 0f : (channel > 1f ? 1f : channel);
			int rounded = (int)Math.Round(clamped * 255f, MidpointRounding.AwayFromZero);
			if (rounded < 0) rounded = 0;
			if (rounded > 255) rounded = 255;
			return (byte)rounded;
		}

		public bool Equals(CycleRgb other)
		{
			return Math.Abs(R - other.R) < 0.0001f && Math.Abs(G - other.G) < 0.0001f && Math.Abs(B - other.B) < 0.0001f;
		}

		public override bool Equals(object obj)
		{
			return obj is CycleRgb && Equals((CycleRgb)obj);
		}

		public override int GetHashCode()
		{
			unchecked
			{
				int hash = R.GetHashCode();
				hash = (hash * 397) ^ G.GetHashCode();
				hash = (hash * 397) ^ B.GetHashCode();
				return hash;
			}
		}
	}

	/// <summary>
	/// Reminder category with a short label and identification color. Built-in
	/// categories are always present; custom categories are user created and persisted.
	/// </summary>
	internal sealed class CycleCategory
	{
		public string Id = string.Empty;
		public string Label = string.Empty;
		public string ColorHex = "#94A3B8";
		public bool BuiltIn;

		public CycleRgb Rgb
		{
			get
			{
				CycleRgb parsed;
				return CycleRgb.TryParseHex(ColorHex, out parsed) ? parsed : new CycleRgb(0.58f, 0.64f, 0.72f);
			}
		}

		public string ShortLabel
		{
			get
			{
				string label = string.IsNullOrEmpty(Label) ? "未分类" : Label.Trim();
				return label.Length <= 5 ? label : label.Substring(0, 5);
			}
		}

		public CycleCategory Clone()
		{
			return new CycleCategory { Id = Id, Label = Label, ColorHex = ColorHex, BuiltIn = BuiltIn };
		}
	}

	/// <summary>
	/// One countdown task inside a template or the active running list. Runtime
	/// status and snooze span fields are only meaningful for active tasks.
	/// </summary>
	internal sealed class CycleTaskItem
	{
		public string Id = string.Empty;
		public int TargetCycle;
		public string CategoryId = string.Empty;
		public string Title = string.Empty;
		public string Note = string.Empty;
		public CycleTaskStatus Status = CycleTaskStatus.Pending;
		public int CreatedOrder;
		public int SpanStartCycle;
		public int Span;
		public int SnoozeCount;
		public int OriginalTargetCycle;
		public int? CompletedAtCycle;

		public bool IsSnoozed => SnoozeCount > 0;

		public CycleTaskItem Clone()
		{
			return new CycleTaskItem
			{
				Id = Id,
				TargetCycle = TargetCycle,
				CategoryId = CategoryId,
				Title = Title,
				Note = Note,
				Status = Status,
				CreatedOrder = CreatedOrder,
				SpanStartCycle = SpanStartCycle,
				Span = Span,
				SnoozeCount = SnoozeCount,
				OriginalTargetCycle = OriginalTargetCycle,
				CompletedAtCycle = CompletedAtCycle
			};
		}

		public CycleTaskItem ToTemplateTask()
		{
			return new CycleTaskItem
			{
				Id = Id,
				TargetCycle = TargetCycle,
				CategoryId = CategoryId,
				Title = Title,
				Note = Note,
				Status = CycleTaskStatus.Pending,
				CreatedOrder = CreatedOrder,
				SpanStartCycle = 0,
				Span = 0,
				SnoozeCount = 0,
				OriginalTargetCycle = TargetCycle,
				CompletedAtCycle = null
			};
		}
	}

	/// <summary>
	/// Reusable task template definition. Template tasks are structural definitions;
	/// runtime progress lives in the active task list of the top-level snapshot.
	/// </summary>
	internal sealed class CycleTemplate
	{
		public string Id = string.Empty;
		public string Name = string.Empty;
		public bool BuiltIn;
		public List<CycleTaskItem> Tasks = new List<CycleTaskItem>();

		public CycleTemplate Clone()
		{
			var copy = new CycleTemplate { Id = Id, Name = Name, BuiltIn = BuiltIn };
			for (int i = 0; i < Tasks.Count; i++)
				copy.Tasks.Add(Tasks[i].Clone());
			return copy;
		}
	}

	/// <summary>
	/// Top-level independent local configuration snapshot persisted to
	/// &lt;app root&gt;/OniPlus/cycle-tasks.json. It is never bound to an ONI save.
	/// </summary>
	internal sealed class CycleTaskConfig
	{
		public int SchemaVersion = 2;
		public string ActiveTemplateId = CycleTaskDefaults.StandardTemplateId;
		public List<string> EnabledTemplateIds = new List<string>();
		public Dictionary<string, List<CycleTaskItem>> TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
		public int NextCreatedOrder = 1;
		public bool HudVisible = true;
		public bool HudHasCustomPosition;
		public float HudXRatio;
		public float HudYRatio;
		public List<CycleCategory> Categories = new List<CycleCategory>();
		public List<CycleTemplate> Templates = new List<CycleTemplate>();
		/// <summary>
		/// Compatibility view of the selected editing template's runtime list. The
		/// backing storage is TemplateRuns so each template keeps independent progress.
		/// An explicitly empty run stays empty instead of being repopulated.
		/// </summary>
		public List<CycleTaskItem> ActiveTasks
		{
			get
			{
				string id = ActiveTemplateId ?? string.Empty;
				if (TemplateRuns == null)
					TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
				List<CycleTaskItem> run;
				if (id.Length > 0 && TemplateRuns.TryGetValue(id, out run) && run != null)
					return run;
				return new List<CycleTaskItem>();
			}
			set
			{
				string id = ActiveTemplateId ?? string.Empty;
				if (TemplateRuns == null)
					TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
				if (id.Length > 0)
					TemplateRuns[id] = value ?? new List<CycleTaskItem>();
			}
		}

		public CycleTaskConfig Clone()
		{
			var copy = new CycleTaskConfig
			{
				SchemaVersion = SchemaVersion,
				ActiveTemplateId = ActiveTemplateId,
				NextCreatedOrder = NextCreatedOrder,
				HudVisible = HudVisible,
				HudHasCustomPosition = HudHasCustomPosition,
				HudXRatio = HudXRatio,
				HudYRatio = HudYRatio
			};
			if (EnabledTemplateIds != null)
			{
				for (int i = 0; i < EnabledTemplateIds.Count; i++)
					copy.EnabledTemplateIds.Add(EnabledTemplateIds[i]);
			}
			for (int i = 0; i < Categories.Count; i++)
				copy.Categories.Add(Categories[i].Clone());
			for (int i = 0; i < Templates.Count; i++)
				copy.Templates.Add(Templates[i].Clone());
			if (TemplateRuns != null)
			{
				foreach (KeyValuePair<string, List<CycleTaskItem>> pair in TemplateRuns)
				{
					var run = new List<CycleTaskItem>();
					if (pair.Value != null)
					{
						for (int i = 0; i < pair.Value.Count; i++)
						{
							if (pair.Value[i] != null)
								run.Add(pair.Value[i].Clone());
						}
					}
					copy.TemplateRuns[pair.Key] = run;
				}
			}
			if (!string.IsNullOrEmpty(copy.ActiveTemplateId) && !copy.TemplateRuns.ContainsKey(copy.ActiveTemplateId))
				copy.TemplateRuns[copy.ActiveTemplateId] = new List<CycleTaskItem>();
			return copy;
		}

		public CycleCategory FindCategory(string categoryId)
		{
			if (string.IsNullOrEmpty(categoryId) || Categories == null)
				return null;
			for (int i = 0; i < Categories.Count; i++)
			{
				if (string.Equals(Categories[i].Id, categoryId, StringComparison.Ordinal))
					return Categories[i];
			}
			return null;
		}

		public CycleTemplate FindTemplate(string templateId)
		{
			if (string.IsNullOrEmpty(templateId) || Templates == null)
				return null;
			for (int i = 0; i < Templates.Count; i++)
			{
				if (string.Equals(Templates[i].Id, templateId, StringComparison.Ordinal))
					return Templates[i];
			}
			return null;
		}

		public CycleTemplate ActiveTemplate => FindTemplate(ActiveTemplateId);

		public bool IsTemplateEnabled(string templateId)
		{
			if (EnabledTemplateIds == null || string.IsNullOrEmpty(templateId))
				return false;
			for (int i = 0; i < EnabledTemplateIds.Count; i++)
			{
				if (string.Equals(EnabledTemplateIds[i], templateId, StringComparison.Ordinal))
					return true;
			}
			return false;
		}

		public List<CycleTaskItem> FindRun(string templateId)
		{
			if (TemplateRuns == null || string.IsNullOrEmpty(templateId))
				return null;
			List<CycleTaskItem> run;
			return TemplateRuns.TryGetValue(templateId, out run) ? run : null;
		}
	}

	/// <summary>
	/// Deterministic per-task countdown result produced by CycleTaskCalculator.
	/// </summary>
	internal sealed class CycleTaskDisplay
	{
		public CycleTaskItem Task;
		public int TargetCycle;
		public int SpanStartCycle;
		public int Span;
		public int Remaining;
		public float Ratio;
		public CycleColorZone Zone;
		public CycleRgb Color;
		public bool IsOverdue;
		public bool IsPending;
		public bool IsNearestPending;
	}

	/// <summary>
	/// Sorted board snapshot: all tasks in stable order plus the nearest pending item
	/// driving the HUD capsule and color.
	/// </summary>
	internal sealed class CycleTaskBoard
	{
		public readonly List<CycleTaskDisplay> Tasks = new List<CycleTaskDisplay>();
		public CycleTaskDisplay NearestPending;
		public bool HasPending;
		public bool HasOverduePending;
		public int PendingCount;
		public int OverdueCount;
		public CycleRgb HeaderColor = CycleTaskCalculator.NeutralColor;
	}

	/// <summary>One enabled template's independent runtime board.</summary>
	internal sealed class CycleTemplateBoard
	{
		public string TemplateId = string.Empty;
		public string TemplateName = string.Empty;
		public string ShortName = string.Empty;
		public int EnabledOrder;
		public CycleTaskBoard Board;
	}

	/// <summary>One row in the stacked top HUD. Placeholder rows use no pending task.</summary>
	internal sealed class CycleHudRow
	{
		public string TemplateId = string.Empty;
		public string TemplateName = string.Empty;
		public string ShortName = string.Empty;
		public string TaskId = string.Empty;
		public string CategoryShortName = string.Empty;
		public string LeftColumnText = "—";
		public int EnabledOrder;
		public int RowIndex;
		public CycleTaskBoard Board;
		public CycleTaskDisplay Display;
		public bool HasPending;
		public bool IsPlaceholder;
		public bool IsOverdue;
		public int Remaining;
	}

	/// <summary>Task display paired with the enabled template that owns its runtime.</summary>
	internal sealed class CycleTemplateTaskDisplay
	{
		public string TemplateId = string.Empty;
		public string TemplateName = string.Empty;
		public string ShortName = string.Empty;
		public int EnabledOrder;
		public CycleTaskDisplay Display;
	}

	/// <summary>
	/// Built-in categories, templates and defaults. Templates are ordinary persisted
	/// records after first load, so users may edit, clone, create or delete them.
	/// </summary>
	internal static class CycleTaskDefaults
	{
		internal const string StandardTemplateId = "standard";
		internal const string CompactTemplateId = "compact";
		internal const string BlankTemplateId = "blank";
		internal const string SurvivalCategoryId = "survival";
		internal const string EnergyCategoryId = "energy";
		internal const string ThermalCategoryId = "thermal";
		internal const string ExplorationCategoryId = "exploration";
		internal const string CustomCategoryId = "custom";

		internal static readonly string[] CustomCategoryPalette =
		{
			"#F472B6", "#34D399", "#F97316", "#38BDF8", "#A3E635", "#FB7185", "#818CF8", "#FACC15"
		};

		internal static List<CycleCategory> CreateBuiltInCategories()
		{
			return new List<CycleCategory>
			{
				new CycleCategory { Id = SurvivalCategoryId, Label = "生存基建", ColorHex = "#2EC4B6", BuiltIn = true },
				new CycleCategory { Id = EnergyCategoryId, Label = "能源工业", ColorHex = "#FFB703", BuiltIn = true },
				new CycleCategory { Id = ThermalCategoryId, Label = "隔热控温", ColorHex = "#5C9DFF", BuiltIn = true },
				new CycleCategory { Id = ExplorationCategoryId, Label = "探索火箭", ColorHex = "#B388FF", BuiltIn = true },
				new CycleCategory { Id = CustomCategoryId, Label = "自定义", ColorHex = "#94A3B8", BuiltIn = true }
			};
		}

		internal static List<CycleTemplate> CreateBuiltInTemplates()
		{
			return new List<CycleTemplate>
			{
				new CycleTemplate
				{
					Id = StandardTemplateId,
					Name = "标准开荒节奏",
					BuiltIn = true,
					Tasks = new List<CycleTaskItem>
					{
						CreateTemplateTask("std-10", 10, SurvivalCategoryId, "基础厕所水泵与食物稳定", "建立基础厕所、水泵与稳定食物来源", 1),
						CreateTemplateTask("std-30", 30, EnergyCategoryId, "制氧与煤炭电力成型", "形成稳定制氧与煤炭电力，支撑基地扩张", 2),
						CreateTemplateTask("std-50", 50, ThermalCategoryId, "基地隔热圈与炼钢启动", "规划基地隔热圈并启动炼钢", 3),
						CreateTemplateTask("std-80", 80, EnergyCategoryId, "塑料石油与工业区成型", "打通石油塑料产线并建设工业区", 4),
						CreateTemplateTask("std-100", 100, ExplorationCategoryId, "降温稳态与太空探索启动", "建立稳态降温并启动太空探索", 5)
					}
				},
				new CycleTemplate
				{
					Id = CompactTemplateId,
					Name = "紧凑速通节奏",
					BuiltIn = true,
					Tasks = new List<CycleTaskItem>
					{
						CreateTemplateTask("cmp-15", 15, SurvivalCategoryId, "厕所水泵与食物链闭环", "紧凑完成入口卫生、供水与食物闭环", 1),
						CreateTemplateTask("cmp-35", 35, EnergyCategoryId, "电解制氧与煤电稳定", "快速建立电解制氧与稳定煤电", 2),
						CreateTemplateTask("cmp-60", 60, ThermalCategoryId, "隔热基地与炼钢上线", "完成基地隔热与炼钢产线", 3),
						CreateTemplateTask("cmp-90", 90, ExplorationCategoryId, "塑料石油与火箭前哨", "完成塑料石油并建立火箭前哨", 4)
					}
				},
				new CycleTemplate
				{
					Id = BlankTemplateId,
					Name = "空白模板",
					BuiltIn = true,
					Tasks = new List<CycleTaskItem>()
				}
			};
		}

		internal static CycleTaskConfig CreateDefaultConfig()
		{
			List<CycleTemplate> templates = CreateBuiltInTemplates();
			var config = new CycleTaskConfig
			{
				SchemaVersion = 2,
				ActiveTemplateId = StandardTemplateId,
				NextCreatedOrder = 6,
				HudVisible = true,
				HudHasCustomPosition = false,
				HudXRatio = 0f,
				HudYRatio = 0f,
				Categories = CreateBuiltInCategories(),
				Templates = templates,
				EnabledTemplateIds = new List<string> { StandardTemplateId }
			};
			CycleTemplate standard = config.ActiveTemplate;
			var standardRun = new List<CycleTaskItem>();
			if (standard != null)
			{
				for (int i = 0; i < standard.Tasks.Count; i++)
					standardRun.Add(standard.Tasks[i].Clone());
			}
			config.TemplateRuns[StandardTemplateId] = standardRun;
			return config;
		}

		private static CycleTaskItem CreateTemplateTask(string id, int targetCycle, string categoryId, string title, string note, int createdOrder)
		{
			return new CycleTaskItem
			{
				Id = id,
				TargetCycle = targetCycle,
				CategoryId = categoryId,
				Title = title,
				Note = note,
				Status = CycleTaskStatus.Pending,
				CreatedOrder = createdOrder,
				SpanStartCycle = 0,
				Span = 0,
				SnoozeCount = 0,
				OriginalTargetCycle = targetCycle,
				CompletedAtCycle = null
			};
		}
	}
}
