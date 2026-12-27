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
		internal const int CurrentSchemaVersion = 2;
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
			int schemaVersion = schemaToken != null && schemaToken.Type == JTokenType.Integer ? schemaToken.Value<int>() : -1;
			if (schemaVersion != 1 && schemaVersion != CurrentSchemaVersion)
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
						CycleTaskItem task = ReadTask(taskToken as JObject, knownCategoryIds, taskIds, false, false, 0, ref taskOrderFloor);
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

			// v2 parallel templates. v1 files migrate active_template_id into a
			// single enabled template and active_tasks into that template's run.
			var enabledIds = new HashSet<string>(StringComparer.Ordinal);
			JArray enabledToken = root["enabled_template_ids"] as JArray;
			if (enabledToken != null)
			{
				foreach (JToken token in enabledToken)
				{
					if (token == null || token.Type != JTokenType.String)
						continue;
					string id = (token.Value<string>() ?? string.Empty).Trim();
					if (id.Length > 0 && templateIds.Contains(id) && enabledIds.Add(id))
						result.EnabledTemplateIds.Add(id);
				}
			}
			else if (activeTemplateId.Length > 0 && enabledIds.Add(activeTemplateId))
			{
				result.EnabledTemplateIds.Add(activeTemplateId);
			}

			JObject runsToken = root["template_runs"] as JObject;
			if (runsToken != null)
			{
				foreach (JProperty property in runsToken.Properties())
				{
					string runTemplateId = (property.Name ?? string.Empty).Trim();
					if (runTemplateId.Length == 0 || !templateIds.Contains(runTemplateId))
						continue;
					JArray runTokens = property.Value as JArray;
					if (runTokens == null)
						continue;
					var runIds = new HashSet<string>(StringComparer.Ordinal);
					var run = new List<CycleTaskItem>();
					foreach (JToken taskToken in runTokens)
					{
						int originalFallback = FindTemplateTaskTarget(result.FindTemplate(runTemplateId), taskToken as JObject);
						CycleTaskItem task = ReadTask(taskToken as JObject, knownCategoryIds, runIds, true, true, originalFallback, ref taskOrderFloor);
						if (task != null)
							run.Add(task);
					}
					result.TemplateRuns[runTemplateId] = run;
				}
			}

			List<CycleTaskItem> activeRun;
			if (!result.TemplateRuns.TryGetValue(activeTemplateId, out activeRun))
			{
				activeRun = new List<CycleTaskItem>();
				var activeIds = new HashSet<string>(StringComparer.Ordinal);
				if (activeTasksToken == null && activeTemplate.Tasks.Count > 0)
				{
					// Legacy files without active_tasks fall back to the template definitions.
					// An explicitly persisted empty array stays empty (user removed every task).
					for (int i = 0; i < activeTemplate.Tasks.Count; i++)
						activeRun.Add(ResetRuntimeTask(activeTemplate.Tasks[i]));
				}
				else if (activeTasksToken != null)
				{
					foreach (JToken taskToken in activeTasksToken)
					{
						int originalFallback = FindTemplateTaskTarget(activeTemplate, taskToken as JObject);
						CycleTaskItem task = ReadTask(taskToken as JObject, knownCategoryIds, activeIds, true, true, originalFallback, ref taskOrderFloor);
						if (task != null)
							activeRun.Add(task);
					}
				}
				result.TemplateRuns[activeTemplateId] = activeRun;
			}

			for (int i = 0; i < result.EnabledTemplateIds.Count; i++)
			{
				string enabledId = result.EnabledTemplateIds[i];
				if (result.TemplateRuns.ContainsKey(enabledId))
					continue;
				CycleTemplate enabledTemplate = result.FindTemplate(enabledId);
				var enabledRun = new List<CycleTaskItem>();
				if (enabledTemplate != null)
				{
					for (int j = 0; j < enabledTemplate.Tasks.Count; j++)
						enabledRun.Add(ResetRuntimeTask(enabledTemplate.Tasks[j]));
				}
				result.TemplateRuns[enabledId] = enabledRun;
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

		private static int FindTemplateTaskTarget(CycleTemplate template, JObject token)
		{
			if (template == null || token == null)
				return 0;
			string id = ReadTrimmedString(token, "id");
			if (id.Length == 0)
				return 0;
			for (int i = 0; i < template.Tasks.Count; i++)
			{
				if (string.Equals(template.Tasks[i].Id, id, StringComparison.Ordinal))
					return template.Tasks[i].TargetCycle;
			}
			return 0;
		}

		private static CycleTaskItem ReadTask(JObject item, HashSet<string> knownCategoryIds, HashSet<string> seenIds,
			bool allowRuntimeFields, bool requireTitleAndTarget, int originalTargetFallback, ref int taskOrderFloor)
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
			int originalTargetCycle = originalTargetFallback > 0 ? originalTargetFallback : targetCycle;
			JToken originalToken = item["original_target_cycle"];
			if (originalToken != null && originalToken.Type == JTokenType.Integer && originalToken.Value<int>() > 0)
				originalTargetCycle = originalToken.Value<int>();
			var task = new CycleTaskItem
			{
				Id = id,
				TargetCycle = targetCycle,
				OriginalTargetCycle = originalTargetCycle,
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
				JToken completedToken = item["completed_at_cycle"];
				if (completedToken != null && completedToken.Type == JTokenType.Integer && completedToken.Value<int>() > 0)
					task.CompletedAtCycle = completedToken.Value<int>();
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
			copy.CompletedAtCycle = null;
			if (copy.OriginalTargetCycle > 0)
				copy.TargetCycle = copy.OriginalTargetCycle;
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
			var enabledIds = new JArray();
			var seenEnabled = new HashSet<string>(StringComparer.Ordinal);
			if (config.EnabledTemplateIds != null)
			{
				foreach (string enabledId in config.EnabledTemplateIds)
				{
					if (!string.IsNullOrEmpty(enabledId) && config.FindTemplate(enabledId) != null && seenEnabled.Add(enabledId))
						enabledIds.Add(enabledId);
				}
			}
			root["enabled_template_ids"] = enabledIds;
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
			var runs = new JObject();
			if (config.TemplateRuns != null)
			{
				foreach (CycleTemplate template in config.Templates)
				{
					List<CycleTaskItem> run;
					if (config.TemplateRuns.TryGetValue(template.Id, out run) && run != null)
						runs[template.Id] = SerializeTasks(run);
				}
			}
			root["template_runs"] = runs;
			var activeTasks = new JArray();
			var activeIds = new HashSet<string>(StringComparer.Ordinal);
			List<CycleTaskItem> selectedRun = config.FindRun(config.ActiveTemplateId);
			if (selectedRun != null)
			{
				foreach (CycleTaskItem task in selectedRun)
				{
					if (task != null && activeIds.Add(task.Id))
						activeTasks.Add(WriteTask(task));
				}
			}
			root["active_tasks"] = activeTasks;
			return root;
		}

		private static JArray SerializeTasks(List<CycleTaskItem> tasks)
		{
			var array = new JArray();
			var seen = new HashSet<string>(StringComparer.Ordinal);
			if (tasks == null)
				return array;
			foreach (CycleTaskItem task in tasks)
			{
				if (task != null && seen.Add(task.Id))
					array.Add(WriteTask(task));
			}
			return array;
		}

		private static JObject WriteTask(CycleTaskItem task)
		{
			return new JObject
			{
				["id"] = task.Id,
				["target_cycle"] = task.TargetCycle,
				["original_target_cycle"] = task.OriginalTargetCycle > 0 ? task.OriginalTargetCycle : task.TargetCycle,
				["category_id"] = task.CategoryId,
				["title"] = task.Title,
				["note"] = task.Note ?? string.Empty,
				["status"] = (int)task.Status,
				["created_order"] = task.CreatedOrder,
				["span_start_cycle"] = task.SpanStartCycle,
				["span"] = task.Span,
				["snooze_count"] = task.SnoozeCount,
				["completed_at_cycle"] = task.CompletedAtCycle.HasValue
					? new JValue(task.CompletedAtCycle.Value) : (JToken)JValue.CreateNull()
			};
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

		private CycleTaskItem FindTaskInRun(string templateId, string taskId)
		{
			if (string.IsNullOrEmpty(taskId) || Config == null)
				return null;
			List<CycleTaskItem> run = Config.FindRun(string.IsNullOrEmpty(templateId) ? Config.ActiveTemplateId : templateId);
			if (run == null)
				return null;
			for (int i = 0; i < run.Count; i++)
			{
				if (string.Equals(run[i].Id, taskId, StringComparison.Ordinal))
					return run[i];
			}
			return null;
		}

		private CycleTaskItem FindActiveTask(string taskId)
		{
			return FindTaskInRun(Config != null ? Config.ActiveTemplateId : string.Empty, taskId);
		}

		private List<CycleTaskItem> EnsureRun(string templateId)
		{
			if (Config == null || string.IsNullOrEmpty(templateId))
				return null;
			CycleTemplate template = Config.FindTemplate(templateId);
			if (template == null)
				return null;
			if (Config.TemplateRuns == null)
				Config.TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
			List<CycleTaskItem> run;
			if (!Config.TemplateRuns.TryGetValue(templateId, out run) || run == null)
			{
				run = new List<CycleTaskItem>();
				for (int i = 0; i < template.Tasks.Count; i++)
				{
					CycleTaskItem task = ResetRuntimeTask(template.Tasks[i]);
					if (task.CreatedOrder <= 0)
						task.CreatedOrder = ReserveCreatedOrder();
					run.Add(task);
				}
				Config.TemplateRuns[templateId] = run;
			}
			return run;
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
			if (config.TemplateRuns != null)
			{
				foreach (KeyValuePair<string, List<CycleTaskItem>> pair in config.TemplateRuns)
				{
					if (pair.Value == null)
						continue;
					for (int i = 0; i < pair.Value.Count; i++)
					{
						if (pair.Value[i] != null)
							yield return pair.Value[i].Id;
					}
				}
			}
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
			if (Config.TemplateRuns != null)
			{
				foreach (KeyValuePair<string, List<CycleTaskItem>> pair in Config.TemplateRuns)
				{
					if (pair.Value == null)
						continue;
					for (int i = 0; i < pair.Value.Count; i++)
						max = Math.Max(max, pair.Value[i].CreatedOrder);
				}
			}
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

		internal bool IsTemplateEnabled(string templateId)
		{
			return Config != null && Config.IsTemplateEnabled(templateId);
		}

		internal bool SetTemplateEnabled(string templateId, bool enabled)
		{
			ClearError();
			CycleTemplate template = Config != null ? Config.FindTemplate(templateId) : null;
			if (template == null)
				return Fail("模板不存在或已被删除。");
			if (Config.EnabledTemplateIds == null)
				Config.EnabledTemplateIds = new List<string>();
			if (enabled)
			{
				if (!Config.IsTemplateEnabled(template.Id))
					Config.EnabledTemplateIds.Add(template.Id);
				EnsureRun(template.Id);
			}
			else
			{
				Config.EnabledTemplateIds.RemoveAll(id => string.Equals(id, template.Id, StringComparison.Ordinal));
			}
			return Commit();
		}

		internal bool SwitchTemplate(string templateId)
		{
			ClearError();
			CycleTemplate template = Config.FindTemplate(templateId);
			if (template == null)
				return Fail("模板不存在或已被删除。");
			Config.ActiveTemplateId = template.Id;
			EnsureRun(template.Id);
			return Commit();
		}

		internal bool SaveCurrentToTemplate()
		{
			ClearError();
			CycleTemplate template = Config.ActiveTemplate;
			if (template == null)
				return Fail("当前激活模板不存在。");
			List<CycleTaskItem> run = EnsureRun(template.Id);
			LoadTemplateTasksIntoTemplate(template, run ?? new List<CycleTaskItem>());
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
			List<CycleTaskItem> sourceRun = EnsureRun(Config.ActiveTemplateId) ?? new List<CycleTaskItem>();
			LoadTemplateTasksIntoTemplate(template, sourceRun);
			Config.Templates.Add(template);
			var copiedRun = new List<CycleTaskItem>();
			for (int i = 0; i < sourceRun.Count; i++)
				copiedRun.Add(sourceRun[i].Clone());
			if (Config.TemplateRuns == null)
				Config.TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
			Config.TemplateRuns[templateId] = copiedRun;
			if (Config.EnabledTemplateIds == null)
				Config.EnabledTemplateIds = new List<string>();
			if (!Config.IsTemplateEnabled(templateId))
				Config.EnabledTemplateIds.Add(templateId);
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
			if (Config.TemplateRuns == null)
				Config.TemplateRuns = new Dictionary<string, List<CycleTaskItem>>(StringComparer.Ordinal);
			Config.TemplateRuns[templateId] = new List<CycleTaskItem>();
			if (Config.EnabledTemplateIds == null)
				Config.EnabledTemplateIds = new List<string>();
			if (!Config.IsTemplateEnabled(templateId))
				Config.EnabledTemplateIds.Add(templateId);
			Config.ActiveTemplateId = templateId;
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
			if (Config.EnabledTemplateIds != null)
				Config.EnabledTemplateIds.RemoveAll(id => string.Equals(id, templateId, StringComparison.Ordinal));
			if (Config.TemplateRuns != null)
				Config.TemplateRuns.Remove(templateId);
			if (wasActive)
			{
				CycleTemplate fallback = Config.Templates[0];
				Config.ActiveTemplateId = fallback.Id;
				EnsureRun(fallback.Id);
			}
			return Commit();
		}

		private void ResetRunProgress(CycleTemplate template, List<CycleTaskItem> run)
		{
			if (run == null)
				return;
			for (int i = 0; i < run.Count; i++)
			{
				CycleTaskItem task = run[i];
				int targetCycle = task.OriginalTargetCycle;
				if (targetCycle <= 0 && template != null)
				{
					for (int j = 0; j < template.Tasks.Count; j++)
					{
						if (string.Equals(template.Tasks[j].Id, task.Id, StringComparison.Ordinal))
						{
							targetCycle = template.Tasks[j].TargetCycle;
							break;
						}
					}
				}
				if (targetCycle <= 0)
					targetCycle = task.TargetCycle;
				task.TargetCycle = targetCycle;
				task.OriginalTargetCycle = targetCycle;
				task.Status = CycleTaskStatus.Pending;
				task.CompletedAtCycle = null;
				task.SnoozeCount = 0;
				task.Span = 0;
				task.SpanStartCycle = 0;
			}
		}

		internal bool ResetCurrentTemplateProgress()
		{
			ClearError();
			CycleTemplate template = Config.ActiveTemplate;
			if (template == null)
				return Fail("当前激活模板不存在。");
			ResetRunProgress(template, EnsureRun(template.Id));
			return Commit();
		}

		internal bool ResetAllEnabledProgress()
		{
			ClearError();
			if (Config.EnabledTemplateIds == null || Config.EnabledTemplateIds.Count == 0)
				return Fail("当前没有已启用模板可重置。");
			for (int i = 0; i < Config.EnabledTemplateIds.Count; i++)
			{
				string templateId = Config.EnabledTemplateIds[i];
				CycleTemplate template = Config.FindTemplate(templateId);
				if (template != null)
					ResetRunProgress(template, EnsureRun(templateId));
			}
			return Commit();
		}

		internal bool ResetAllProgress()
		{
			// Compatibility alias: resolve the selected editing template only.
			return ResetCurrentTemplateProgress();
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
			return AddTask(Config != null ? Config.ActiveTemplateId : string.Empty, targetCycle, categoryId, title, note);
		}

		internal bool AddTask(string templateId, int targetCycle, string categoryId, string title, string note)
		{
			ClearError();
			if (!CycleTaskValidator.ValidateTargetCycle(targetCycle, out string targetError))
				return Fail(targetError);
			if (!CycleTaskValidator.ValidateTitle(title, out string titleError))
				return Fail(titleError);
			if (FindCategory(categoryId) == null)
				return Fail("请选择有效的任务分类。");
			List<CycleTaskItem> run = EnsureRun(templateId);
			if (run == null)
				return Fail("模板不存在或已被删除。");
			string taskId = GenerateUniqueId("task-", CollectTaskIds(Config), index => index.ToString(CultureInfo.InvariantCulture));
			run.Add(new CycleTaskItem
			{
				Id = taskId,
				TargetCycle = targetCycle,
				OriginalTargetCycle = targetCycle,
				CategoryId = categoryId,
				Title = title.Trim(),
				Note = (note ?? string.Empty).Trim(),
				Status = CycleTaskStatus.Pending,
				CreatedOrder = ReserveCreatedOrder(),
				SpanStartCycle = 0,
				Span = 0,
				SnoozeCount = 0,
				CompletedAtCycle = null
			});
			return Commit();
		}

		internal bool UpdateTask(string taskId, int targetCycle, string categoryId, string title, string note)
		{
			return UpdateTask(Config != null ? Config.ActiveTemplateId : string.Empty, taskId, targetCycle, categoryId, title, note);
		}

		internal bool UpdateTask(string templateId, string taskId, int targetCycle, string categoryId, string title, string note)
		{
			ClearError();
			CycleTaskItem task = FindTaskInRun(templateId ?? Config.ActiveTemplateId, taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			if (!CycleTaskValidator.ValidateTargetCycle(targetCycle, out string targetError))
				return Fail(targetError);
			if (!CycleTaskValidator.ValidateTitle(title, out string titleError))
				return Fail(titleError);
			if (FindCategory(categoryId) == null)
				return Fail("请选择有效的任务分类。");
			task.TargetCycle = targetCycle;
			task.OriginalTargetCycle = targetCycle;
			task.CompletedAtCycle = null;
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
			return DeleteTask(Config != null ? Config.ActiveTemplateId : string.Empty, taskId);
		}

		internal bool DeleteTask(string templateId, string taskId)
		{
			ClearError();
			CycleTaskItem task = FindTaskInRun(templateId ?? Config.ActiveTemplateId, taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			List<CycleTaskItem> run = Config.FindRun(templateId ?? Config.ActiveTemplateId);
			if (run == null)
				return Fail("模板不存在或已被删除。");
			run.Remove(task);
			return Commit();
		}

		internal bool SetTaskStatus(string taskId, CycleTaskStatus status)
		{
			return SetTaskStatus(Config != null ? Config.ActiveTemplateId : string.Empty, taskId, status, null);
		}

		internal bool SetTaskStatus(string templateId, string taskId, CycleTaskStatus status)
		{
			return SetTaskStatus(templateId, taskId, status, null);
		}

		internal bool SetTaskStatus(string templateId, string taskId, CycleTaskStatus status, int? completedAtCycle)
		{
			ClearError();
			CycleTaskItem task = FindTaskInRun(templateId ?? Config.ActiveTemplateId, taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			if (status == CycleTaskStatus.Completed)
			{
				task.Status = CycleTaskStatus.Completed;
				task.CompletedAtCycle = completedAtCycle.HasValue && completedAtCycle.Value > 0 ? completedAtCycle : null;
			}
			else if (status == CycleTaskStatus.Skipped)
			{
				task.Status = CycleTaskStatus.Skipped;
				task.CompletedAtCycle = null;
			}
			else
			{
				task.Status = CycleTaskStatus.Pending;
				task.CompletedAtCycle = null;
				task.SnoozeCount = 0;
				task.Span = 0;
				task.SpanStartCycle = 0;
				if (task.OriginalTargetCycle > 0)
					task.TargetCycle = task.OriginalTargetCycle;
			}
			return Commit();
		}

		internal bool MarkCompleted(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Completed);
		internal bool MarkCompleted(string taskId, int? completedAtCycle) => SetTaskStatus(Config != null ? Config.ActiveTemplateId : string.Empty, taskId, CycleTaskStatus.Completed, completedAtCycle);
		internal bool MarkSkipped(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Skipped);
		internal bool RestorePending(string taskId) => SetTaskStatus(taskId, CycleTaskStatus.Pending);
		internal bool MarkCompleted(string templateId, string taskId) => SetTaskStatus(templateId, taskId, CycleTaskStatus.Completed);
		internal bool MarkCompleted(string templateId, string taskId, int? completedAtCycle) => SetTaskStatus(templateId, taskId, CycleTaskStatus.Completed, completedAtCycle);
		internal bool MarkSkipped(string templateId, string taskId) => SetTaskStatus(templateId, taskId, CycleTaskStatus.Skipped);
		internal bool RestorePending(string templateId, string taskId) => SetTaskStatus(templateId, taskId, CycleTaskStatus.Pending);

		internal bool SnoozeTask(string taskId, int currentDisplayCycle)
		{
			return SnoozeTask(Config != null ? Config.ActiveTemplateId : string.Empty, taskId, currentDisplayCycle);
		}

		internal bool SnoozeTask(string templateId, string taskId, int currentDisplayCycle)
		{
			ClearError();
			CycleTaskItem task = FindTaskInRun(templateId ?? Config.ActiveTemplateId, taskId);
			if (task == null)
				return Fail("任务不存在或已被删除。");
			if (currentDisplayCycle <= 0)
				return Fail("当前显示周期必须为正整数。");
			int newTarget = CycleTaskCalculator.SnoozeTarget(task.TargetCycle, currentDisplayCycle);
			int span = CycleTaskCalculator.SnoozeStep;
			if (task.OriginalTargetCycle <= 0)
				task.OriginalTargetCycle = task.TargetCycle;
			task.TargetCycle = newTarget;
			task.CompletedAtCycle = null;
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
