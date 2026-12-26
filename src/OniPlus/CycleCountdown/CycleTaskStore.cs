using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OniPlus.CycleCountdown
{
	/// <summary>
	/// Narrow input validation shared by the pure store and the UGUI settings window.
	/// </summary>
	internal static class CycleTaskValidator
	{
		internal static bool TryParseTargetCycle(string text, out int targetCycle, out string error)
		{
			targetCycle = 0;
			error = string.Empty;
			if (string.IsNullOrWhiteSpace(text))
			{
				error = "目标周期不能为空，请输入正整数。";
				return false;
			}
			string trimmed = text.Trim();
			for (int i = 0; i < trimmed.Length; i++)
			{
				if (trimmed[i] < '0' || trimmed[i] > '9')
				{
					error = "目标周期必须为正整数。";
					return false;
				}
			}
			if (!int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out targetCycle) || targetCycle <= 0)
			{
				error = "目标周期必须为大于 0 的正整数。";
				return false;
			}
			return true;
		}

		internal static bool ValidateTargetCycle(int targetCycle, out string error)
		{
			if (targetCycle <= 0)
			{
				error = "目标周期必须为大于 0 的正整数。";
				return false;
			}
			error = string.Empty;
			return true;
		}

		internal static bool ValidateTitle(string title, out string error)
		{
			if (string.IsNullOrWhiteSpace(title))
			{
				error = "任务名称不能为空。";
				return false;
			}
			error = string.Empty;
			return true;
		}
	}

	/// <summary>
	/// Independent local countdown configuration store under
	/// &lt;app root&gt;/OniPlus/cycle-tasks.json. It is never bound to an ONI save.
	/// Writes use a same-directory temporary file followed by an atomic replace or
	/// move. Corrupt files are backed up and replaced in memory with built-in defaults.
	/// </summary>
	internal sealed class CycleTaskStore
	{
		internal const string ConfigFileName = "cycle-tasks.json";
		internal const int CurrentSchemaVersion = 1;
		private static readonly object SaveSyncRoot = new object();

		private readonly string filePath;

		internal CycleTaskConfig Config { get; private set; }
		internal string FilePath => filePath;
		internal string LastError { get; private set; }
		internal bool LastSaveSucceeded { get; private set; }
		internal int Revision { get; private set; }
		internal bool LoadedFromCorruptBackup { get; private set; }
		internal string BackupFilePath { get; private set; }
		internal string LoadWarning { get; private set; }

		private CycleTaskStore(string path, CycleTaskConfig config)
		{
			filePath = path ?? string.Empty;
			Config = config ?? CycleTaskDefaults.CreateDefaultConfig();
			LastError = string.Empty;
			LastSaveSucceeded = true;
			LoadedFromCorruptBackup = false;
			BackupFilePath = string.Empty;
			LoadWarning = string.Empty;
		}

		/// <summary>
		/// Mirrors UiLayoutStore/SessionStateStore path resolution and exception guards
		/// while staying free of UnityEngine. The presentation adapter supplies
		/// ContentPackLocator.GetAppRoot.
		/// </summary>
		internal static string ResolveConfigPath(Func<string> appRootProvider)
		{
			try
			{
				string root = appRootProvider != null ? appRootProvider() : null;
				if (string.IsNullOrEmpty(root))
					root = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (string.IsNullOrEmpty(root))
					return string.Empty;
				return Path.Combine(Path.Combine(root, "OniPlus"), ConfigFileName);
			}
			catch
			{
				return string.Empty;
			}
		}

		internal static CycleTaskStore Load(Func<string> appRootProvider)
		{
			return LoadFrom(ResolveConfigPath(appRootProvider));
		}

		internal static CycleTaskStore LoadFrom(string path)
		{
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				return new CycleTaskStore(path, CycleTaskDefaults.CreateDefaultConfig());
			try
			{
				JObject root;
				using (var textReader = new StringReader(File.ReadAllText(path, Encoding.UTF8)))
				using (var reader = new JsonTextReader(textReader) { DateParseHandling = DateParseHandling.None })
					root = JObject.Load(reader);
				CycleTaskConfig config;
				string warning;
				if (!TryReadConfig(root, out config, out warning))
				{
					CycleTaskStore corruptStore = new CycleTaskStore(path, CycleTaskDefaults.CreateDefaultConfig());
					corruptStore.MarkCorrupt(path, warning);
					return corruptStore;
				}
				var store = new CycleTaskStore(path, config);
				store.LoadWarning = warning ?? string.Empty;
				return store;
			}
			catch (Exception ex)
			{
				CycleTaskStore corruptStore = new CycleTaskStore(path, CycleTaskDefaults.CreateDefaultConfig());
				corruptStore.MarkCorrupt(path, ex.Message);
				return corruptStore;
			}
		}

		private void MarkCorrupt(string path, string message)
		{
			LoadedFromCorruptBackup = true;
			LoadWarning = string.IsNullOrEmpty(message) ? "cycle-tasks.json is corrupt" : message;
			BackupFilePath = BackupCorruptFile(path);
		}

		private static string BackupCorruptFile(string path)
		{
			try
			{
				if (string.IsNullOrEmpty(path) || !File.Exists(path))
					return string.Empty;
				string directory = Path.GetDirectoryName(path);
				string stem = Path.GetFileNameWithoutExtension(path);
				string stamp = System.DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
				string candidate = Path.Combine(directory ?? string.Empty, stem + ".corrupt-" + stamp + ".json");
				int suffix = 1;
				while (File.Exists(candidate))
				{
					candidate = Path.Combine(directory ?? string.Empty, stem + ".corrupt-" + stamp + "-" + suffix.ToString(CultureInfo.InvariantCulture) + ".json");
					suffix++;
				}
				File.Copy(path, candidate, false);
				return candidate;
			}
			catch
			{
				return string.Empty;
			}
		}

		private static bool TryReadConfig(JObject root, out CycleTaskConfig config, out string warning)
		{
			config = null;
			warning = string.Empty;
			if (root == null)
			{
				warning = "cycle-tasks.json root must be an object";
				return false;
			}
			JToken schemaToken = root["schema_version"];
			if (schemaToken == null || schemaToken.Type != JTokenType.Integer || schemaToken.Value<int>() != CurrentSchemaVersion)
			{
				warning = "cycle-tasks.json schema_version is missing or unsupported";
				return false;
			}
			JArray templatesToken = root["templates"] as JArray;
			JArray categoriesToken = root["categories"] as JArray;
			JArray activeTasksToken = root["active_tasks"] as JArray;
			if (templatesToken == null || categoriesToken == null)
			{
				warning = "cycle-tasks.json is missing required template or category arrays";
				return false;
			}

			var result = new CycleTaskConfig
			{
				SchemaVersion = CurrentSchemaVersion,
				HudVisible = GetBool(root, "hud_visible", true),
				HudHasCustomPosition = GetBool(root, "hud_has_custom_position", false),
				HudXRatio = Clamp01(GetFloat(root, "hud_x_ratio", 0f)),
				HudYRatio = Clamp01(GetFloat(root, "hud_y_ratio", 0f)),
				Categories = CycleTaskDefaults.CreateBuiltInCategories()
			};

			var knownCategoryIds = new HashSet<string>(StringComparer.Ordinal);
			var categoryLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (CycleCategory builtIn in result.Categories)
			{
				knownCategoryIds.Add(builtIn.Id);
				categoryLabels.Add(builtIn.Label);
			}
			foreach (JToken token in categoriesToken)
			{
				JObject item = token as JObject;
				if (item == null)
					continue;
				string id = ReadTrimmedString(item, "id");
				string label = ReadTrimmedString(item, "label");
				string colorHex = ReadTrimmedString(item, "color_hex");
				CycleCategory existing = result.FindCategory(id);
				if (existing != null && existing.BuiltIn)
				{
					if (label.Length > 0)
						existing.Label = label;
					CycleRgb parsed;
					if (CycleRgb.TryParseHex(colorHex, out parsed))
						existing.ColorHex = colorHex.ToUpperInvariant();
					continue;
				}
				if (id.Length == 0 || label.Length == 0 || knownCategoryIds.Contains(id) || categoryLabels.Contains(label))
					continue;
				if (!CycleRgb.TryParseHex(colorHex, out CycleRgb _))
					colorHex = PickPaletteColor(result.Categories.Count);
				result.Categories.Add(new CycleCategory { Id = id, Label = label, ColorHex = colorHex.ToUpperInvariant(), BuiltIn = false });
				knownCategoryIds.Add(id);
				categoryLabels.Add(label);
			}

			var templateIds = new HashSet<string>(StringComparer.Ordinal);
			int taskOrderFloor = 1;
			foreach (JToken token in templatesToken)
			{
				JObject item = token as JObject;
				if (item == null)
					continue;
				string id = ReadTrimmedString(item, "id");
				string name = ReadTrimmedString(item, "name");
				if (id.Length == 0 || name.Length == 0 || templateIds.Contains(id))
					continue;
				var template = new CycleTemplate
				{
					Id = id,
					Name = name,
					BuiltIn = GetBool(item, "built_in", false)
				};
				JArray taskTokens = item["tasks"] as JArray;
				if (taskTokens != null)
				{
					var taskIds = new HashSet<string>(StringComparer.Ordinal);
					foreach (JToken taskToken in taskTokens)
					{
						CycleTaskItem task = ReadTask(taskToken as JObject, knownCategoryIds, taskIds, false, false, ref taskOrderFloor);
						if (task != null)
							template.Tasks.Add(task);
					}
				}
				templateIds.Add(id);
				result.Templates.Add(template);
			}
			if (result.Templates.Count == 0)
			{
				warning = "cycle-tasks.json contains no valid templates";
				return false;
			}

			string activeTemplateId = ReadTrimmedString(root, "active_template_id");
			CycleTemplate activeTemplate = result.FindTemplate(activeTemplateId);
			if (activeTemplate == null)
			{
				activeTemplate = result.Templates[0];
				activeTemplateId = activeTemplate.Id;
			}
			result.ActiveTemplateId = activeTemplateId;

			var activeIds = new HashSet<string>(StringComparer.Ordinal);
			if (activeTasksToken == null && activeTemplate.Tasks.Count > 0)
			{
				// Legacy files without active_tasks fall back to the template definitions.
				// An explicitly persisted empty array stays empty (user removed every task).
				for (int i = 0; i < activeTemplate.Tasks.Count; i++)
					result.ActiveTasks.Add(ResetRuntimeTask(activeTemplate.Tasks[i]));
			}
			else if (activeTasksToken != null)
			{
				foreach (JToken taskToken in activeTasksToken)
				{
					CycleTaskItem task = ReadTask(taskToken as JObject, knownCategoryIds, activeIds, true, true, ref taskOrderFloor);
					if (task != null)
						result.ActiveTasks.Add(task);
				}
			}

			int nextOrder = GetInt(root, "next_created_order", 1);
			result.NextCreatedOrder = Math.Max(1, Math.Max(nextOrder, taskOrderFloor));
			if (activeTemplateId.Length > 0)
			{
				// Built-in categories remain authoritative even for older files.
				EnsureBuiltInCategoryOrder(result);
			}
			config = result;
			return true;
		}

		private static void EnsureBuiltInCategoryOrder(CycleTaskConfig config)
		{
			var desired = CycleTaskDefaults.CreateBuiltInCategories();
			foreach (CycleCategory builtIn in desired)
			{
				if (config.FindCategory(builtIn.Id) == null)
					config.Categories.Insert(0, builtIn);
			}
		}

		private static CycleTaskItem ReadTask(JObject item, HashSet<string> knownCategoryIds, HashSet<string> seenIds,
			bool allowRuntimeFields, bool requireTitleAndTarget, ref int taskOrderFloor)
		{
			if (item == null)
				return null;
			string id = ReadTrimmedString(item, "id");
			string title = ReadTrimmedString(item, "title");
			string categoryId = ReadTrimmedString(item, "category_id");
			if (id.Length == 0 || seenIds.Contains(id))
				return null;
			if (title.Length == 0 || !knownCategoryIds.Contains(categoryId))
				return null;
			JToken targetToken = item["target_cycle"];
			if (targetToken == null || targetToken.Type != JTokenType.Integer)
				return null;
			int targetCycle = targetToken.Value<int>();
			if (targetCycle <= 0)
				return null;
			int createdOrder = Math.Max(0, GetInt(item, "created_order", 0));
			if (createdOrder <= 0)
				createdOrder = taskOrderFloor;
			if (createdOrder >= taskOrderFloor)
				taskOrderFloor = createdOrder + 1;
			var task = new CycleTaskItem
			{
				Id = id,
				TargetCycle = targetCycle,
				CategoryId = categoryId,
				Title = title,
				Note = ReadTrimmedString(item, "note"),
				Status = CycleTaskStatus.Pending,
				CreatedOrder = createdOrder
			};
			if (allowRuntimeFields)
			{
				int status = GetInt(item, "status", 0);
				task.Status = status == (int)CycleTaskStatus.Completed ? CycleTaskStatus.Completed
					: status == (int)CycleTaskStatus.Skipped ? CycleTaskStatus.Skipped : CycleTaskStatus.Pending;
				task.SnoozeCount = Math.Max(0, GetInt(item, "snooze_count", 0));
				if (task.SnoozeCount > 0)
				{
					task.Span = Math.Max(1, GetInt(item, "span", CycleTaskCalculator.SnoozeStep));
					task.SpanStartCycle = GetInt(item, "span_start_cycle", Math.Max(0, targetCycle - task.Span));
					if (task.SpanStartCycle < 0)
						task.SpanStartCycle = 0;
				}
			}
			seenIds.Add(id);
			return task;
		}

		private static CycleTaskItem ResetRuntimeTask(CycleTaskItem source)
		{
			CycleTaskItem copy = source.Clone();
			copy.Status = CycleTaskStatus.Pending;
			copy.SpanStartCycle = 0;
			copy.Span = 0;
			copy.SnoozeCount = 0;
			return copy;
		}

		private static string ReadTrimmedString(JObject obj, string key)
		{
			JToken token = obj[key];
			if (token == null || token.Type != JTokenType.String)
				return string.Empty;
			string value = token.Value<string>();
			return value != null ? value.Trim() : string.Empty;
		}

		private static bool GetBool(JObject obj, string key, bool fallback)
		{
			JToken token = obj[key];
			return token != null && token.Type == JTokenType.Boolean ? token.Value<bool>() : fallback;
		}

		private static int GetInt(JObject obj, string key, int fallback)
		{
			JToken token = obj[key];
			if (token == null || token.Type != JTokenType.Integer)
				return fallback;
			try { return token.Value<int>(); } catch { return fallback; }
		}

		private static float GetFloat(JObject obj, string key, float fallback)
		{
			JToken token = obj[key];
			if (token == null || (token.Type != JTokenType.Float && token.Type != JTokenType.Integer))
				return fallback;
			try
			{
				float value = token.Value<float>();
				return float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
			}
			catch
			{
				return fallback;
			}
		}

		private static float Clamp01(float value)
		{
			if (float.IsNaN(value) || value < 0f)
				return 0f;
			if (value > 1f)
				return 1f;
			return value;
		}

		internal bool Save()
		{
			if (string.IsNullOrEmpty(filePath) || Config == null)
			{
				LastSaveSucceeded = false;
				LastError = "无法确定周期任务配置文件路径。";
				return false;
			}
			try
			{
				string json = Serialize(Config).ToString(Formatting.Indented);
				lock (SaveSyncRoot)
				{
					string directory = Path.GetDirectoryName(filePath);
					if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
						Directory.CreateDirectory(directory);
					string tempPath = filePath + ".tmp-" + Guid.NewGuid().ToString("N");
					try
					{
						File.WriteAllText(tempPath, json, new UTF8Encoding(false));
						if (File.Exists(filePath))
						{
							try
							{
								File.Replace(tempPath, filePath, null);
							}
							catch
							{
								File.Copy(tempPath, filePath, true);
								File.Delete(tempPath);
							}
						}
						else
						{
							File.Move(tempPath, filePath);
						}
					}
					finally
					{
						try
						{
							if (File.Exists(tempPath))
								File.Delete(tempPath);
						}
						catch
						{
							// Best-effort temp file cleanup.
						}
					}
				}
				LastSaveSucceeded = true;
				return true;
			}
			catch (Exception ex)
			{
				LastSaveSucceeded = false;
				LastError = "保存 cycle-tasks.json 失败：" + ex.Message;
				return false;
			}
		}

		private static JObject Serialize(CycleTaskConfig config)
		{
			var root = new JObject
			{
				["schema_version"] = CurrentSchemaVersion,
				["active_template_id"] = config.ActiveTemplateId ?? string.Empty,
				["next_created_order"] = Math.Max(1, config.NextCreatedOrder),
				["hud_visible"] = config.HudVisible,
				["hud_has_custom_position"] = config.HudHasCustomPosition,
				["hud_x_ratio"] = Clamp01(config.HudXRatio),
				["hud_y_ratio"] = Clamp01(config.HudYRatio)
			};
			var categories = new JArray();
			foreach (CycleCategory category in config.Categories)
			{
				categories.Add(new JObject
				{
					["id"] = category.Id,
					["label"] = category.Label,
					["color_hex"] = category.ColorHex,
					["built_in"] = category.BuiltIn
				});
			}
			root["categories"] = categories;
			var templates = new JArray();
			foreach (CycleTemplate template in config.Templates)
			{
				var templateTasks = new JArray();
				foreach (CycleTaskItem task in template.Tasks)
				{
					templateTasks.Add(new JObject
					{
						["id"] = task.Id,
						["target_cycle"] = task.TargetCycle,
						["category_id"] = task.CategoryId,
						["title"] = task.Title,
						["note"] = task.Note ?? string.Empty,
						["created_order"] = task.CreatedOrder
					});
				}
				templates.Add(new JObject
				{
					["id"] = template.Id,
					["name"] = template.Name,
					["built_in"] = template.BuiltIn,
					["tasks"] = templateTasks
				});
			}
			root["templates"] = templates;
			var activeTasks = new JArray();
			foreach (CycleTaskItem task in config.ActiveTasks)
			{
				activeTasks.Add(new JObject
				{
					["id"] = task.Id,
					["target_cycle"] = task.TargetCycle,
					["category_id"] = task.CategoryId,
					["title"] = task.Title,
					["note"] = task.Note ?? string.Empty,
					["status"] = (int)task.Status,
					["created_order"] = task.CreatedOrder,
					["span_start_cycle"] = task.SpanStartCycle,
					["span"] = task.Span,
					["snooze_count"] = task.SnoozeCount
				});
			}
			root["active_tasks"] = activeTasks;
			return root;
		}

		private bool Commit()
		{
			Revision++;
			return Save();
		}

		private bool Fail(string message)
		{
			LastError = message ?? string.Empty;
			return false;
		}

		private void ClearError()
		{
			LastError = string.Empty;
		}

		private CycleTaskItem FindActiveTask(string taskId)
		{
			if (string.IsNullOrEmpty(taskId) || Config == null)
				return null;
			for (int i = 0; i < Config.ActiveTasks.Count; i++)
			{
				if (string.Equals(Config.ActiveTasks[i].Id, taskId, StringComparison.Ordinal))
					return Config.ActiveTasks[i];
			}
			return null;
		}

		private CycleCategory FindCategory(string categoryId)
		{
			return Config != null ? Config.FindCategory(categoryId) : null;
		}

		private static string PickPaletteColor(int index)
		{
			string[] palette = CycleTaskDefaults.CustomCategoryPalette;
			return palette[((index % palette.Length) + palette.Length) % palette.Length];
		}

		private static string GenerateUniqueId(string prefix, IEnumerable<string> existingIds, Func<int, string> nextCandidate)
		{
			var existing = new HashSet<string>(StringComparer.Ordinal);
			if (existingIds != null)
			{
				foreach (string id in existingIds)
				{
					if (!string.IsNullOrEmpty(id))
						existing.Add(id);
				}
			}
			int index = 1;
			while (true)
			{
				string candidate = prefix + nextCandidate(index);
				if (!existing.Contains(candidate))
					return candidate;
				index++;
			}
		}

		private static IEnumerable<string> CollectTemplateIds(CycleTaskConfig config)
		{
			for (int i = 0; i < config.Templates.Count; i++)
				yield return config.Templates[i].Id;
		}

		private static IEnumerable<string> CollectTaskIds(CycleTaskConfig config)
		{
			for (int i = 0; i < config.ActiveTasks.Count; i++)
				yield return config.ActiveTasks[i].Id;
			for (int i = 0; i < config.Templates.Count; i++)
			{
				for (int j = 0; j < config.Templates[i].Tasks.Count; j++)
					yield return config.Templates[i].Tasks[j].Id;
			}
		}

		private int ReserveCreatedOrder()
		{
			if (Config.NextCreatedOrder <= 0)
				Config.NextCreatedOrder = 1;
			return Config.NextCreatedOrder++;
		}

		private void RefreshOrderFloor()
		{
			int max = 0;
			for (int i = 0; i < Config.ActiveTasks.Count; i++)
				max = Math.Max(max, Config.ActiveTasks[i].CreatedOrder);
			for (int i = 0; i < Config.Templates.Count; i++)
			{
				for (int j = 0; j < Config.Templates[i].Tasks.Count; j++)
					max = Math.Max(max, Config.Templates[i].Tasks[j].CreatedOrder);
			}
			Config.NextCreatedOrder = Math.Max(Config.NextCreatedOrder, max + 1);
		}

		private static void LoadTemplateTasksIntoTemplate(CycleTemplate template, List<CycleTaskItem> source)
		{
			template.Tasks.Clear();
			for (int i = 0; i < source.Count; i++)
				template.Tasks.Add(source[i].ToTemplateTask());
		}

		private void LoadTemplateIntoActive(CycleTemplate template)
		{
			Config.ActiveTasks.Clear();
			for (int i = 0; i < template.Tasks.Count; i++)
			{
				CycleTaskItem task = ResetRuntimeTask(template.Tasks[i]);
				if (task.CreatedOrder <= 0)
					task.CreatedOrder = ReserveCreatedOrder();
				Config.ActiveTasks.Add(task);
			}
			RefreshOrderFloor();
		}

		internal bool SwitchTemplate(string templateId)
		{
			ClearError();
			CycleTemplate template = Config.FindTemplate(templateId);
			if (template == null)
				return Fail("模板不存在或已被删除。");
			Config.ActiveTemplateId = template.Id;
			LoadTemplateIntoActive(template);
			return Commit();
		}

		internal bool SaveCurrentToTemplate()
		{
			ClearError();
			CycleTemplate template = Config.ActiveTemplate;
			if (template == null)
				return Fail("当前激活模板不存在。");
			LoadTemplateTasksIntoTemplate(template, Config.ActiveTasks);
			return Commit();
		}

		internal bool SaveAsNewTemplate(string name)
		{
			ClearError();
			if (string.IsNullOrWhiteSpace(name))
				return Fail("新模板名称不能为空。");
			string templateId = GenerateUniqueId("custom-template-", CollectTemplateIds(Config), index => index.ToString(CultureInfo.InvariantCulture));
			var template = new CycleTemplate
			{
				Id = templateId,
				Name = name.Trim(),
				BuiltIn = false
			};
			LoadTemplateTasksIntoTemplate(template, Config.ActiveTasks);
			Config.Templates.Add(template);
			Config.ActiveTemplateId = templateId;
			RefreshOrderFloor();
			return Commit();
		}

		internal bool CreateBlankTemplate(string name)
		{
			ClearError();
			if (string.IsNullOrWhiteSpace(name))
				return Fail("新模板名称不能为空。");
			string templateId = GenerateUniqueId("custom-template-", CollectTemplateIds(Config), index => index.ToString(CultureInfo.InvariantCulture));
			var template = new CycleTemplate
			{
				Id = templateId,
				Name = name.Trim(),
				BuiltIn = false,
				Tasks = new List<CycleTaskItem>()
			};
			Config.Templates.Add(template);
			Config.ActiveTemplateId = templateId;
			Config.ActiveTasks.Clear();
			return Commit();
		}

		internal bool DeleteTemplate(string templateId)
		{
			ClearError();
			CycleTemplate template = Config.FindTemplate(templateId);
			if (template == null)
				return Fail("模板不存在或已被删除。");
			if (Config.Templates.Count <= 1)
				return Fail("至少需要保留一个模板。");
			bool wasActive = string.Equals(Config.ActiveTemplateId, templateId, StringComparison.Ordinal);
			Config.Templates.Remove(template);
			if (wasActive)
			{
				CycleTemplate fallback = Config.Templates[0];
				Config.ActiveTemplateId = fallback.Id;
				LoadTemplateIntoActive(fallback);
			}
			return Commit();
		}

		internal bool ResetAllProgress()
		{
			ClearError();
			// Reset the running list in place so unsaved task edits and newly added
			// tasks survive a new-colony quick reset; switching templates reloads them.
			// Snoozed tasks also revert to the active template's planned target cycle.
			CycleTemplate activeTemplate = Config.FindTemplate(Config.ActiveTemplateId);
			for (int i = 0; i < Config.ActiveTasks.Count; i++)
			{
				CycleTaskItem task = Config.ActiveTasks[i];
				if (task.SnoozeCount > 0 && activeTemplate != null)
				{
					for (int j = 0; j < activeTemplate.Tasks.Count; j++)
					{
						if (string.Equals(activeTemplate.Tasks[j].Id, task.Id, StringComparison.Ordinal))
						{
							task.TargetCycle = activeTemplate.Tasks[j].TargetCycle;
							break;
						}
					}
				}
				task.Status = CycleTaskStatus.Pending;
				task.SnoozeCount = 0;
				task.Span = 0;
				task.SpanStartCycle = 0;
			}
			return Commit();
		}

		internal bool AddCustomCategory(string label, string colorHex, out string categoryId)
		{
			categoryId = string.Empty;
			ClearError();
			if (string.IsNullOrWhiteSpace(label))
				return Fail("自定义分类名称不能为空。");
			string trimmedLabel = label.Trim();
			for (int i = 0; i < Config.Categories.Count; i++)
			{
				if (string.Equals(Config.Categories[i].Label, trimmedLabel, StringComparison.OrdinalIgnoreCase))
					return Fail("分类名称已存在。");
			}
			string resolvedColor = colorHex;
			if (string.IsNullOrWhiteSpace(resolvedColor))
			{
				int customCount = 0;
				for (int i = 0; i < Config.Categories.Count; i++)
				{
					if (!Config.Categories[i].BuiltIn)
						customCount++;
				}
				resolvedColor = PickPaletteColor(customCount);
			}
			CycleRgb parsed;
			if (!CycleRgb.TryParseHex(resolvedColor, out parsed))
				return Fail("分类颜色格式必须为 #RRGGBB。");
			var ids = new List<string>();
			for (int i = 0; i < Config.Categories.Count; i++)
				ids.Add(Config.Categories[i].Id);
			categoryId = GenerateUniqueId("custom-", ids, index => index.ToString(CultureInfo.InvariantCulture));
			Config.Categories.Add(new CycleCategory
			{
				Id = categoryId,
				Label = trimmedLabel,
				ColorHex = resolvedColor.Trim().ToUpperInvariant(),
				BuiltIn = false
			});
			return Commit();
		}

		internal bool AddTask(int targetCycle, string categoryId, string title, string note)
		{
			ClearError();
			if (!CycleTaskValidator.ValidateTargetCycle(targetCycle, out string targetError))
				return Fail(targetError);
			if (!CycleTaskValidator.ValidateTitle(title, out string titleError))
				return Fail(titleError);
			if (FindCategory(categoryId) == null)
				return Fail("请选择有效的任务分类。");
			string taskId = GenerateUniqueId("task-", CollectTaskIds(Config), index => index.ToString(CultureInfo.InvariantCulture));
			Config.ActiveTasks.Add(new CycleTaskItem
			{
				Id = taskId,
				TargetCycle = targetCycle,
				CategoryId = categoryId,
				Title = title.Trim(),
				Note = (note ?? string.Empty).Trim(),
				Status = CycleTaskStatus.Pending,
				CreatedOrder = ReserveCreatedOrder(),
				SpanStartCycle = 0,
				Span = 0,
				SnoozeCount = 0
			});
			return Commit();
		}

		internal bool UpdateTask(string taskId, int targetCycle, string categoryId, string title, string note)
		{
			ClearError();
			CycleTaskItem task = FindActiveTask(taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			if (!CycleTaskValidator.ValidateTargetCycle(targetCycle, out string targetError))
				return Fail(targetError);
			if (!CycleTaskValidator.ValidateTitle(title, out string titleError))
				return Fail(titleError);
			if (FindCategory(categoryId) == null)
				return Fail("请选择有效的任务分类。");
			task.TargetCycle = targetCycle;
			task.CategoryId = categoryId;
			task.Title = title.Trim();
			task.Note = (note ?? string.Empty).Trim();
			// A manual target change replaces any prior snooze override.
			task.SpanStartCycle = 0;
			task.Span = 0;
			task.SnoozeCount = 0;
			return Commit();
		}

		internal bool DeleteTask(string taskId)
		{
			ClearError();
			CycleTaskItem task = FindActiveTask(taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			Config.ActiveTasks.Remove(task);
			return Commit();
		}

		internal bool SetTaskStatus(string taskId, CycleTaskStatus status)
		{
			ClearError();
			CycleTaskItem task = FindActiveTask(taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			task.Status = status == CycleTaskStatus.Completed ? CycleTaskStatus.Completed
				: status == CycleTaskStatus.Skipped ? CycleTaskStatus.Skipped : CycleTaskStatus.Pending;
			return Commit();
		}

		internal bool MarkCompleted(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Completed);
		internal bool MarkSkipped(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Skipped);
		internal bool RestorePending(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Pending);

		internal bool SnoozeTask(string taskId, int currentDisplayCycle)
		{
			ClearError();
			CycleTaskItem task = FindActiveTask(taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			if (currentDisplayCycle <= 0)
				return Fail("当前显示周期必须为正整数。");
			int newTarget = CycleTaskCalculator.SnoozeTarget(task.TargetCycle, currentDisplayCycle);
			int span = CycleTaskCalculator.SnoozeStep;
			task.TargetCycle = newTarget;
			task.SpanStartCycle = newTarget - span;
			task.Span = span;
			task.SnoozeCount = Math.Max(0, task.SnoozeCount) + 1;
			return Commit();
		}

		internal bool SetHudVisible(bool visible)
		{
			ClearError();
			Config.HudVisible = visible;
			return Commit();
		}

		internal bool SetHudPosition(float normalizedX, float normalizedY)
		{
			ClearError();
			if (float.IsNaN(normalizedX) || float.IsInfinity(normalizedX) || float.IsNaN(normalizedY) || float.IsInfinity(normalizedY))
				return Fail("HUD 偏移必须为有限数值。");
			Config.HudHasCustomPosition = true;
			Config.HudXRatio = Clamp01(normalizedX);
			Config.HudYRatio = Clamp01(normalizedY);
			return Commit();
		}
	}
}
