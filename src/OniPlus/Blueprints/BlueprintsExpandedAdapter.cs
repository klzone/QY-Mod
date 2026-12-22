using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace OniPlus.Blueprints
{
	internal sealed class SymbolProbeSummary
	{
		public bool ExpandedAssemblyFound;
		public string Compact = "反射探测：未执行";
		public string Detail = string.Empty;
	}

	internal sealed class ProbeOutcome
	{
		public bool Success;
		public string Summary = string.Empty;
		public string Detail = string.Empty;
	}

	/// <summary>
	/// The single place in OniPlus that uses reflection against Blueprints Expanded
	/// (BlueprintsV2) 7.9.2. All member lookups are checked before use and every probe
	/// reports clear failures instead of throwing into the UI or the game.
	/// </summary>
	internal static class BlueprintsExpandedAdapter
	{
		private const BindingFlags StaticAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
		private const BindingFlags InstanceAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

		private const string ExpandedAssemblyName = "BlueprintsV2";
		private const string BlueprintTypeName = "BlueprintsV2.BlueprintData.Blueprint";
		private const string UseToolTypeName = "BlueprintsV2.Tools.UseBlueprintTool";
		private const string BlueprintStateTypeName = "BlueprintsV2.BlueprintData.BlueprintState";
		private const string ApiMethodsTypeName = "BlueprintsV2.ModAPI.API_Methods";
		private const string SelectionScreenTypeName = "BlueprintsV2.UnityUI.BlueprintSelectionScreen";
		private const string ModAssetsTypeName = "BlueprintsV2.ModAssets";
		private const string FileHandlingTypeName = "BlueprintsV2.ModAssets+BlueprintFileHandling";
		private const string ManagedProbeFolderName = BlueprintFileProbe.ManagedProbeFolderName;

		internal static SymbolProbeSummary ProbeSymbols()
		{
			var summary = new SymbolProbeSummary();
			try
			{
				Assembly asm = FindExpandedAssembly();
				summary.ExpandedAssemblyFound = asm != null;
				if (asm == null)
				{
					summary.Compact = "反射探测：未找到 BlueprintsV2 程序集";
					summary.Detail = "BlueprintsV2 程序集未加载，全部反射符号不可用。";
					return summary;
				}

				Type blueprintType = FindType(asm, BlueprintTypeName);
				Type toolType = FindType(asm, UseToolTypeName);
				Type stateType = FindType(asm, BlueprintStateTypeName);
				Type apiType = FindType(asm, ApiMethodsTypeName);
				Type selectionType = FindType(asm, SelectionScreenTypeName);
				Type fileHandlingType = FindType(asm, FileHandlingTypeName);
				Type modAssetsType = FindType(asm, ModAssetsTypeName);

				bool blueprintOk = blueprintType != null
					&& GetMember(blueprintType, "FriendlyName", InstanceAny) != null
					&& GetMember(blueprintType, "FilePath", InstanceAny) != null
					&& GetMember(blueprintType, "BuildingConfigurations", InstanceAny) != null;
				bool toolOk = toolType != null;
				MethodInfo onSelected = blueprintType != null && toolType != null
					? GetMethod(toolType, "OnBlueprintSelected", InstanceAny, blueprintType)
					: null;
				MethodInfo onActivate = toolType != null
					? GetMethod(toolType, "OnActivateTool", InstanceAny)
					: null;
				bool stateOk = stateType != null
					&& HasMethod(stateType, "CurrentStateInfo", StaticAny)
					&& HasMethod(stateType, "VisualizeBlueprint", StaticAny)
					&& HasMethod(stateType, "UseBlueprint", StaticAny);
				int apiMethodCount = 0;
				int apiFieldCount = 0;
				if (apiType != null)
				{
					try
					{
						apiMethodCount = apiType.GetMethods(StaticAny | BindingFlags.DeclaredOnly).Length;
						apiFieldCount = apiType.GetFields(StaticAny | BindingFlags.DeclaredOnly).Length;
					}
					catch
					{
						// Counts are diagnostic only.
					}
				}
				MethodInfo showWindow = null;
				if (selectionType != null && blueprintType != null)
				{
					Type callbackType = typeof(System.Action<>).MakeGenericType(blueprintType);
					showWindow = GetMethod(selectionType, "ShowWindow", StaticAny, callbackType, blueprintType, typeof(bool));
				}
				bool fileHandlingOk = fileHandlingType != null
					&& HasMethod(fileHandlingType, "LoadBlueprint", StaticAny)
					&& HasMethod(fileHandlingType, "ReloadBlueprints", StaticAny)
					&& HasMethod(fileHandlingType, "HandleBlueprintLoading", StaticAny)
					&& HasMethod(fileHandlingType, "GetBlueprintDirectory", StaticAny)
					&& GetMember(fileHandlingType, "RootFolder", StaticAny) != null
					&& GetMember(fileHandlingType, "BlueprintFolders", StaticAny) != null;
				bool modAssetsOk = modAssetsType != null
					&& GetMember(modAssetsType, "SelectedBlueprint", StaticAny) != null
					&& GetMember(modAssetsType, "SelectedFolder", StaticAny) != null;
				bool toolInstanceOk = toolType != null && GetMember(toolType, "Instance", StaticAny) != null;
				bool selectionInstanceOk = selectionType != null && GetMember(selectionType, "Instance", StaticAny) != null;

				summary.Compact = "反射: Blueprint " + Ok(blueprintOk)
					+ " · UseBlueprintTool " + Ok(toolOk)
					+ " · OnBlueprintSelected " + Ok(onSelected != null)
					+ " · BlueprintState " + Ok(stateOk)
					+ " · API_Methods " + Ok(apiType != null)
					+ " · SelectionScreen.ShowWindow " + Ok(showWindow != null)
					+ " · FileHandling " + Ok(fileHandlingOk);

				var detail = new List<string>();
				detail.Add("程序集: BlueprintsV2 " + FormatVersion(asm.GetName().Version));
				detail.Add("Blueprint: " + Ok(blueprintOk) + " (FriendlyName/FilePath/BuildingConfigurations)");
				detail.Add("UseBlueprintTool: " + Ok(toolOk) + "，Instance=" + Ok(toolInstanceOk) + "，OnActivateTool=" + Ok(onActivate != null) + "，OnBlueprintSelected(Blueprint)=" + Ok(onSelected != null));
				detail.Add("BlueprintState: " + Ok(stateOk) + " (CurrentStateInfo/VisualizeBlueprint/UseBlueprint)");
				detail.Add("API_Methods (internal): " + (apiType != null ? "存在，静态方法 " + apiMethodCount + " 个，静态字段 " + apiFieldCount + " 个" : "缺失"));
				detail.Add("BlueprintSelectionScreen (internal): " + Ok(selectionType != null) + "，Instance=" + Ok(selectionInstanceOk) + "，ShowWindow(Action<Blueprint>, Blueprint, bool)=" + Ok(showWindow != null));
				detail.Add("BlueprintFileHandling: " + Ok(fileHandlingOk) + " (LoadBlueprint/ReloadBlueprints/HandleBlueprintLoading/GetBlueprintDirectory/RootFolder/BlueprintFolders)");
				detail.Add("ModAssets.SelectedBlueprint/SelectedFolder: " + Ok(modAssetsOk));
				detail.Add("7.9.2 行为: OnActivateTool() 固定调用 BlueprintSelectionScreen.ShowWindow(OnBlueprintSelected, ModAssets.SelectedBlueprint, true)，即强制弹出选择窗。");
				summary.Detail = string.Join("\n", detail.ToArray());
			}
			catch (Exception ex)
			{
				summary.Compact = "反射探测异常: " + ex.GetType().Name;
				summary.Detail = "反射探测异常: " + ex;
			}
			return summary;
		}

		internal static string GetLiveStateSummary()
		{
			try
			{
				Type toolType = FindTypeByName(UseToolTypeName);
				object tool = toolType != null ? GetStaticMemberValue(toolType, "Instance") : null;
				bool toolActive = false;
				if (IsAlive(tool))
				{
					object active = GetInstanceMemberValue(tool, "ToolActive");
					toolActive = active is bool activeFlag && activeFlag;
				}

				Type selectionType = FindTypeByName(SelectionScreenTypeName);
				object selection = selectionType != null ? GetStaticMemberValue(selectionType, "Instance") : null;
				bool selectionVisible = false;
				if (IsAlive(selection))
				{
					KScreen screen = selection as KScreen;
					selectionVisible = screen != null && screen.isActiveAndEnabled;
				}

				Type modAssetsType = FindTypeByName(ModAssetsTypeName);
				object selected = modAssetsType != null ? GetStaticMemberValue(modAssetsType, "SelectedBlueprint") : null;
				string selectedPath = selected != null ? GetBlueprintFilePath(selected) : string.Empty;
				Type apiType = FindTypeByName(ApiMethodsTypeName);
				return "实时状态: UseBlueprintTool.ToolActive=" + toolActive
					+ "，BlueprintSelectionScreen.Visible=" + selectionVisible
					+ "，ModAssets.SelectedBlueprint=" + (string.IsNullOrEmpty(selectedPath) ? "null" : Path.GetFileName(selectedPath))
					+ "，API_Methods=" + (apiType != null ? "存在" : "缺失");
			}
			catch (Exception ex)
			{
				return "实时状态读取失败: " + ex.Message;
			}
		}

		internal static ProbeOutcome RunProbeA(string blueprintPath)
		{
			string fileName = Path.GetFileName(blueprintPath);
			BlueprintModStatus status = BlueprintModDetector.Detect();
			if (!status.ExpandedEnabled)
				return Failure("探针 A 未执行：未检测到已加载的 Blueprints Expanded（BlueprintsV2）。");
			if (string.IsNullOrEmpty(blueprintPath) || !File.Exists(blueprintPath))
				return Failure("探针 A 未执行：蓝图文件不存在（" + blueprintPath + "）。");

			bool activationAttempted = false;
			try
			{
				Log("Probe A: 开始直接蓝图交接，文件=" + blueprintPath);
				Type blueprintType = RequireType(BlueprintTypeName);
				Type toolType = RequireType(UseToolTypeName);
				Type selectionType = RequireType(SelectionScreenTypeName);
				Type fileHandlingType = RequireType(FileHandlingTypeName);
				Type modAssetsType = RequireType(ModAssetsTypeName);

				MethodInfo onSelected = RequireMethod(toolType, "OnBlueprintSelected", InstanceAny, blueprintType);
				RequireMethod(selectionType, "ShowWindow", StaticAny, typeof(System.Action<>).MakeGenericType(blueprintType), blueprintType, typeof(bool));
				if (!HasMethod(fileHandlingType, "LoadBlueprint", StaticAny) || !HasMethod(fileHandlingType, "ReloadBlueprints", StaticAny))
					throw new InvalidOperationException("当前 BlueprintsV2 程序集缺少 BlueprintFileHandling.LoadBlueprint/ReloadBlueprints（可能版本不匹配）。");

				bool reloaded = ReloadBlueprintFolders("Probe A");
				object blueprint = FindLoadedBlueprint(blueprintPath);
				if (blueprint == null)
				{
					blueprint = LoadBlueprintByExpanded(blueprintPath);
					if (blueprint != null)
						Log("Probe A: 已通过 BlueprintFileHandling.LoadBlueprint 加载蓝图对象。");
				}
				else
				{
					Log("Probe A: 已在 Expanded 蓝图目录缓存中找到对应蓝图对象。");
				}
				if (blueprint == null)
					throw new InvalidOperationException("Expanded 的加载机制未能载入该 .blueprint 文件。");
				Log("Probe A: 已加载蓝图《" + GetBlueprintDisplayName(blueprint, fileName) + "》，建筑数=" + GetCollectionCount(GetInstanceMemberValue(blueprint, "BuildingConfigurations")));

				object tool = GetUseBlueprintToolInstance();
				if (tool == null)
					throw new InvalidOperationException("UseBlueprintTool.Instance 为空，Expanded 放置工具尚未创建。");
				if (PlayerController.Instance == null)
					throw new InvalidOperationException("PlayerController.Instance 为空（当前不在局内）。");

				Log("Probe A: 调用 PlayerController.ActivateTool(UseBlueprintTool)。");
				activationAttempted = true;
				bool wasActive = ActivateUseBlueprintTool(tool);
				bool toolActiveAfterActivate = GetToolActive(tool);
				bool windowVisible = IsSelectionWindowVisible();
				Log("Probe A: OnActivateTool 行为观测：此前工具已激活=" + wasActive
					+ "，ToolActive=" + toolActiveAfterActivate
					+ "，BlueprintSelectionScreen 可见=" + windowVisible
					+ "（7.9.2 的 OnActivateTool 固定调用 ShowWindow 强制弹窗）。");

				Log("Probe A: 调用 UseBlueprintTool.OnBlueprintSelected(Blueprint) 直接交接。");
				InvokeUnwrapped(onSelected, tool, new object[] { blueprint });

				bool windowClosed = CloseExpandedSelectionWindow("Probe A");
				object selectedNow = GetStaticMemberValue(modAssetsType, "SelectedBlueprint");
				bool selectedMatches = SameBlueprint(selectedNow, blueprint);
				bool toolActiveFinal = GetToolActive(tool);
				Log("Probe A: 交接后状态：ModAssets.SelectedBlueprint 匹配=" + selectedMatches
					+ "，ToolActive=" + toolActiveFinal
					+ "，选择窗已关闭=" + windowClosed);

				if (!windowClosed)
					throw new InvalidOperationException("Expanded 选择窗未能受控关闭（KScreen.Show(false) 失败）。");
				if (!selectedMatches)
					throw new InvalidOperationException("交接后 ModAssets.SelectedBlueprint 未指向选中蓝图。");
				if (!toolActiveFinal)
					throw new InvalidOperationException("交接后 UseBlueprintTool.ToolActive 仍为 false。");

				return new ProbeOutcome
				{
					Success = true,
					Summary = "探针 A 成功：已通过 Expanded 直接交接《" + fileName + "》，选择窗已受控关闭，可移动鼠标左键放置（详见 Player.log）。",
					Detail = "Probe A 完成: reloaded=" + reloaded + ", windowVisibleAfterActivate=" + windowVisible + ", selectedMatches=" + selectedMatches + ", toolActive=" + toolActiveFinal
				};
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 探针 A 异常: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
				if (activationAttempted)
				{
					TryCloseExpandedSelectionWindow("Probe A 回滚");
					RollbackToSelectTool("Probe A 回滚");
				}
				return Failure("探针 A 失败：" + ex.Message);
			}
		}

		internal static ProbeOutcome RunProbeB(string blueprintPath)
		{
			string fileName = Path.GetFileName(blueprintPath);
			BlueprintModStatus status = BlueprintModDetector.Detect();
			if (!status.ExpandedEnabled)
				return Failure("探针 B 未执行：未检测到已加载的 Blueprints Expanded（BlueprintsV2）。");
			if (string.IsNullOrEmpty(blueprintPath) || !File.Exists(blueprintPath))
				return Failure("探针 B 未执行：蓝图文件不存在（" + blueprintPath + "）。");

			bool activationAttempted = false;
			try
			{
				Log("Probe B: 开始受管目录降级路径，文件=" + blueprintPath);
				Type blueprintType = RequireType(BlueprintTypeName);
				Type toolType = RequireType(UseToolTypeName);
				Type selectionType = RequireType(SelectionScreenTypeName);
				Type fileHandlingType = RequireType(FileHandlingTypeName);
				Type modAssetsType = RequireType(ModAssetsTypeName);

				RequireMethod(selectionType, "ShowWindow", StaticAny, typeof(System.Action<>).MakeGenericType(blueprintType), blueprintType, typeof(bool));
				if (!HasMethod(fileHandlingType, "ReloadBlueprints", StaticAny))
					throw new InvalidOperationException("当前 BlueprintsV2 程序集缺少 BlueprintFileHandling.ReloadBlueprints（可能版本不匹配）。");

				string blueprintsDir = GetExpandedBlueprintDirectory();
				if (string.IsNullOrEmpty(blueprintsDir))
					blueprintsDir = BlueprintFileProbe.GetBlueprintDirectory();
				string managedDir = Path.Combine(blueprintsDir, ManagedProbeFolderName);
				Directory.CreateDirectory(managedDir);
				string destinationPath = Path.Combine(managedDir, fileName);
				File.Copy(blueprintPath, destinationPath, true);
				Log("Probe B: 已复制选中蓝图到受管子目录 " + destinationPath);

				ReloadBlueprintFolders("Probe B");
				object folder = FindFolderByName(ManagedProbeFolderName);
				if (folder == null)
					throw new InvalidOperationException("重载后未在 Expanded 中找到受管文件夹 " + ManagedProbeFolderName + "。");
				object blueprint = FindLoadedBlueprint(destinationPath);
				if (blueprint == null)
					throw new InvalidOperationException("重载后未在受管文件夹中找到蓝图对象。");

				if (!SetStaticMemberValue(modAssetsType, "SelectedFolder", folder) || !SetStaticMemberValue(modAssetsType, "SelectedBlueprint", blueprint))
					throw new InvalidOperationException("无法写入 ModAssets.SelectedFolder/SelectedBlueprint 预选状态。");
				Log("Probe B: 已预选 ModAssets.SelectedFolder=" + ManagedProbeFolderName + "，SelectedBlueprint=" + fileName);

				object tool = GetUseBlueprintToolInstance();
				if (tool == null)
					throw new InvalidOperationException("UseBlueprintTool.Instance 为空，Expanded 放置工具尚未创建。");
				if (PlayerController.Instance == null)
					throw new InvalidOperationException("PlayerController.Instance 为空（当前不在局内）。");
				activationAttempted = true;
				ActivateUseBlueprintTool(tool);

				bool windowVisible = IsSelectionWindowVisible();
				object target = IsSelectionWindowVisible() ? GetSelectionWindowMember("TargetBlueprint") : null;
				bool preselected = target != null && SameBlueprint(target, blueprint);
				Log("Probe B: 选择窗可见=" + windowVisible + "，TargetBlueprint 已预选受管副本=" + preselected);
				if (!windowVisible)
					throw new InvalidOperationException("激活 UseBlueprintTool 后未显示 Expanded 选择窗。");
				if (!preselected)
					throw new InvalidOperationException("Expanded 选择窗未预选受管蓝图副本。");

				return new ProbeOutcome
				{
					Success = true,
					Summary = "探针 B 就绪：副本已写入 blueprints/" + ManagedProbeFolderName + "/ 并在 Expanded 选择窗预选《" + fileName + "》，点击一次放置即进入放置模式。",
					Detail = "Probe B 完成: destination=" + destinationPath + ", selectionWindowVisible=" + windowVisible + ", targetPreselected=" + preselected
				};
			}
			catch (Exception ex)
			{
				Debug.LogError("[OniPlus] 探针 B 异常: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
				if (activationAttempted)
				{
					TryCloseExpandedSelectionWindow("Probe B 回滚");
					RollbackToSelectTool("Probe B 回滚");
				}
				return Failure("探针 B 失败：" + ex.Message);
			}
		}

		private static object GetSelectionWindowMember(string memberName)
		{
			Type selectionType = FindTypeByName(SelectionScreenTypeName);
			object selection = selectionType != null ? GetStaticMemberValue(selectionType, "Instance") : null;
			if (!IsAlive(selection))
				return null;
			return GetInstanceMemberValue(selection, memberName);
		}

		private static bool IsSelectionWindowVisible()
		{
			Type selectionType = FindTypeByName(SelectionScreenTypeName);
			object selection = selectionType != null ? GetStaticMemberValue(selectionType, "Instance") : null;
			if (!IsAlive(selection))
				return false;
			KScreen screen = selection as KScreen;
			return screen != null && screen.isActiveAndEnabled;
		}

		private static ProbeOutcome Failure(string message)
		{
			Log(message);
			return new ProbeOutcome { Success = false, Summary = message, Detail = message };
		}

		private static bool ReloadBlueprintFolders(string context)
		{
			Type fileHandlingType = FindTypeByName(FileHandlingTypeName);
			MethodInfo reload = fileHandlingType != null ? GetMethod(fileHandlingType, "ReloadBlueprints", StaticAny, typeof(bool)) : null;
			if (reload == null)
			{
				Log(context + ": 未找到 BlueprintFileHandling.ReloadBlueprints(bool)，跳过重载。");
				return false;
			}
			InvokeUnwrapped(reload, null, new object[] { false });
			Log(context + ": 已触发 BlueprintFileHandling.ReloadBlueprints(false)。");
			return true;
		}

		private static object FindLoadedBlueprint(string path)
		{
			Type fileHandlingType = FindTypeByName(FileHandlingTypeName);
			if (fileHandlingType == null)
				return null;
			var folders = new List<object>();
			object root = GetStaticMemberValue(fileHandlingType, "RootFolder");
			if (IsAlive(root))
				folders.Add(root);
			object folderList = GetStaticMemberValue(fileHandlingType, "BlueprintFolders");
			IEnumerable enumerable = folderList as IEnumerable;
			if (enumerable != null)
			{
				foreach (object folder in enumerable)
				{
					if (IsAlive(folder))
						folders.Add(folder);
				}
			}
			foreach (object folder in folders)
			{
				object blueprintsValue = GetInstanceMemberValue(folder, "Blueprints");
				IEnumerable blueprints = blueprintsValue as IEnumerable;
				if (blueprints == null)
					continue;
				foreach (object blueprint in blueprints)
				{
					if (!IsAlive(blueprint))
						continue;
					if (SamePath(GetBlueprintFilePath(blueprint), path))
						return blueprint;
				}
			}
			return null;
		}

		private static object FindFolderByName(string folderName)
		{
			Type fileHandlingType = FindTypeByName(FileHandlingTypeName);
			if (fileHandlingType == null)
				return null;
			object folderList = GetStaticMemberValue(fileHandlingType, "BlueprintFolders");
			IEnumerable enumerable = folderList as IEnumerable;
			if (enumerable == null)
				return null;
			foreach (object folder in enumerable)
			{
				if (!IsAlive(folder))
					continue;
				string name = GetInstanceMemberValue(folder, "Name") as string;
				if (string.Equals(name, folderName, StringComparison.Ordinal))
					return folder;
			}
			return null;
		}

		private static object LoadBlueprintByExpanded(string path)
		{
			Type fileHandlingType = FindTypeByName(FileHandlingTypeName);
			Type blueprintType = FindTypeByName(BlueprintTypeName);
			if (fileHandlingType == null || blueprintType == null)
				return null;
			MethodInfo load = GetMethod(fileHandlingType, "LoadBlueprint", StaticAny, typeof(string), blueprintType.MakeByRefType());
			if (load == null)
				return null;
			object[] args = { path, null };
			object result = InvokeUnwrapped(load, null, args);
			object blueprint = args[1];
			bool loaded = result is bool loadedFlag && loadedFlag;
			return loaded && IsAlive(blueprint) ? blueprint : null;
		}

		private static string GetExpandedBlueprintDirectory()
		{
			Type fileHandlingType = FindTypeByName(FileHandlingTypeName);
			MethodInfo method = fileHandlingType != null ? GetMethod(fileHandlingType, "GetBlueprintDirectory", StaticAny) : null;
			if (method == null)
				return string.Empty;
			object result = InvokeUnwrapped(method, null, null);
			return result as string ?? string.Empty;
		}

		private static object GetUseBlueprintToolInstance()
		{
			Type toolType = FindTypeByName(UseToolTypeName);
			if (toolType == null)
				return null;
			object tool = GetStaticMemberValue(toolType, "Instance");
			return IsAlive(tool) ? tool : null;
		}

		private static bool GetToolActive(object tool)
		{
			if (!IsAlive(tool))
				return false;
			object value = GetInstanceMemberValue(tool, "ToolActive");
			return value is bool activeFlag && activeFlag;
		}

		private static bool ActivateUseBlueprintTool(object tool)
		{
			PlayerController controller = PlayerController.Instance;
			if (controller == null)
				throw new InvalidOperationException("PlayerController.Instance 为空（当前不在局内）。");
			InterfaceTool interfaceTool = tool as InterfaceTool;
			if (interfaceTool == null)
				throw new InvalidOperationException("UseBlueprintTool 实例不是 InterfaceTool。");

			bool wasActive = ReferenceEquals(controller.ActiveTool, interfaceTool);
			if (wasActive)
			{
				if (SelectTool.Instance != null)
				{
					controller.ActivateTool(SelectTool.Instance);
					controller.ActivateTool(interfaceTool);
					Log("Probe: UseBlueprintTool 原本已激活，已先切回 SelectTool 再重新激活（再次触发 OnActivateTool）。");
				}
				else
				{
					MethodInfo activate = RequireMethod(interfaceTool.GetType(), "OnActivateTool", InstanceAny);
					InvokeUnwrapped(activate, interfaceTool, null);
					Log("Probe: UseBlueprintTool 原本已激活，已直接调用 OnActivateTool() 重新打开选择窗。");
				}
			}
			else
			{
				controller.ActivateTool(interfaceTool);
			}
			return wasActive;
		}

		private static bool CloseExpandedSelectionWindow(string context)
		{
			Type selectionType = FindTypeByName(SelectionScreenTypeName);
			object selection = selectionType != null ? GetStaticMemberValue(selectionType, "Instance") : null;
			if (!IsAlive(selection))
			{
				Log(context + ": 无 Expanded 选择窗实例需要关闭。");
				return true;
			}
			KScreen screen = selection as KScreen;
			if (screen == null)
			{
				Log(context + ": Expanded 选择窗实例不是 KScreen，无法受控关闭。");
				return false;
			}
			if (!screen.isActiveAndEnabled)
			{
				Log(context + ": Expanded 选择窗原本已隐藏。");
				return true;
			}

			Log(context + ": 使用 KScreen.Show(false)（与 ESC 相同路径）受控关闭 Expanded 选择窗。");
			try
			{
				screen.Show(false);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] " + context + ": KScreen.Show(false) 失败: " + ex.Message);
			}
			if (screen != null && !screen.isActiveAndEnabled)
			{
				object currentlyActive = GetInstanceMemberValue(screen, "CurrentlyActive");
				Log(context + ": Expanded 选择窗已隐藏，CurrentlyActive=" + (currentlyActive != null ? currentlyActive.ToString() : "未知"));
				return true;
			}

			Log(context + ": Show(false) 后选择窗仍激活，尝试 KScreen.Deactivate()。");
			try
			{
				screen.Deactivate();
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] " + context + ": KScreen.Deactivate() 失败: " + ex.Message);
				return false;
			}
			return true;
		}

		private static void TryCloseExpandedSelectionWindow(string context)
		{
			try
			{
				CloseExpandedSelectionWindow(context);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] " + context + ": 关闭选择窗异常: " + ex.Message);
			}
		}

		private static void RollbackToSelectTool(string context)
		{
			try
			{
				PlayerController controller = PlayerController.Instance;
				if (controller != null && SelectTool.Instance != null && !ReferenceEquals(controller.ActiveTool, SelectTool.Instance))
				{
					controller.ActivateTool(SelectTool.Instance);
					Log(context + ": 已切回 SelectTool，避免工具保持半激活状态。");
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] " + context + ": 切回 SelectTool 失败: " + ex.Message);
			}
		}

		private static string GetBlueprintDisplayName(object blueprint, string fallback)
		{
			string friendly = GetInstanceMemberValue(blueprint, "FriendlyName") as string;
			return string.IsNullOrEmpty(friendly) ? fallback : friendly;
		}

		private static string GetBlueprintFilePath(object blueprint)
		{
			return GetInstanceMemberValue(blueprint, "FilePath") as string ?? string.Empty;
		}

		private static bool SameBlueprint(object a, object b)
		{
			if (!IsAlive(a) || !IsAlive(b))
				return false;
			if (ReferenceEquals(a, b))
				return true;
			string pathA = GetBlueprintFilePath(a);
			string pathB = GetBlueprintFilePath(b);
			return pathA.Length > 0 && SamePath(pathA, pathB);
		}

		private static bool SamePath(string a, string b)
		{
			if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
				return false;
			try
			{
				return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
			}
			catch
			{
				return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
			}
		}

		internal static int GetCollectionCount(object value)
		{
			if (value == null)
				return 0;
			ICollection collection = value as ICollection;
			if (collection != null)
				return collection.Count;
			IEnumerable enumerable = value as IEnumerable;
			if (enumerable == null)
				return 0;
			int count = 0;
			foreach (object _ in enumerable)
				count++;
			return count;
		}

		private static Assembly FindExpandedAssembly()
		{
			return BlueprintModDetector.FindLoadedAssembly(ExpandedAssemblyName);
		}

		private static Type FindType(Assembly asm, string fullName)
		{
			try
			{
				return asm != null ? asm.GetType(fullName, false) : null;
			}
			catch
			{
				return null;
			}
		}

		private static Type FindTypeByName(string fullName)
		{
			return FindType(FindExpandedAssembly(), fullName);
		}

		private static Type RequireType(string fullName)
		{
			Type type = FindTypeByName(fullName);
			if (type == null)
				throw new InvalidOperationException("当前 BlueprintsV2 程序集缺少类型 " + fullName + "（可能版本不匹配）。");
			return type;
		}

		private static MemberInfo GetMember(Type type, string name, BindingFlags flags)
		{
			if (type == null || string.IsNullOrEmpty(name))
				return null;
			try
			{
				MemberInfo[] members = type.GetMember(name, MemberTypes.Field | MemberTypes.Property | MemberTypes.Method, flags);
				return members.Length > 0 ? members[0] : null;
			}
			catch
			{
				return null;
			}
		}

		private static bool HasMethod(Type type, string name, BindingFlags flags)
		{
			if (type == null)
				return false;
			try
			{
				foreach (MethodInfo method in type.GetMethods(flags))
				{
					if (string.Equals(method.Name, name, StringComparison.Ordinal))
						return true;
				}
			}
			catch
			{
				// Missing or unreadable metadata counts as missing.
			}
			return false;
		}

		private static MethodInfo GetMethod(Type type, string name, BindingFlags flags, params Type[] parameterTypes)
		{
			if (type == null)
				return null;
			try
			{
				foreach (MethodInfo method in type.GetMethods(flags))
				{
					if (!string.Equals(method.Name, name, StringComparison.Ordinal))
						continue;
					ParameterInfo[] parameters = method.GetParameters();
					if (parameters.Length != parameterTypes.Length)
						continue;
					bool match = true;
					for (int i = 0; i < parameters.Length; i++)
					{
						Type expected = parameterTypes[i];
						if (expected != null && parameters[i].ParameterType != expected && !parameters[i].ParameterType.IsAssignableFrom(expected))
						{
							match = false;
							break;
						}
					}
					if (match)
						return method;
				}
			}
			catch
			{
				// Missing or unreadable metadata counts as missing.
			}
			return null;
		}

		private static MethodInfo RequireMethod(Type type, string name, BindingFlags flags, params Type[] parameterTypes)
		{
			MethodInfo method = GetMethod(type, name, flags, parameterTypes);
			if (method == null)
				throw new InvalidOperationException("当前 BlueprintsV2 程序集缺少符号 " + type.Name + "." + name + "（可能版本不匹配）。");
			return method;
		}

		private static object InvokeUnwrapped(MethodInfo method, object target, object[] args)
		{
			try
			{
				return method.Invoke(target, args);
			}
			catch (TargetInvocationException ex)
			{
				if (ex.InnerException != null)
					throw ex.InnerException;
				throw;
			}
		}

		private static bool IsAlive(object obj)
		{
			if (obj == null)
				return false;
			UnityEngine.Object unityObject = obj as UnityEngine.Object;
			if (!ReferenceEquals(unityObject, null))
				return unityObject != null;
			return true;
		}

		private static object GetStaticMemberValue(Type type, string name)
		{
			if (type == null)
				return null;
			try
			{
				FieldInfo field = type.GetField(name, StaticAny);
				if (field != null)
					return field.GetValue(null);
				PropertyInfo property = type.GetProperty(name, StaticAny);
				if (property != null && property.CanRead)
					return property.GetValue(null, null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取静态成员 " + type.Name + "." + name + " 失败: " + ex.Message);
			}
			return null;
		}

		private static bool SetStaticMemberValue(Type type, string name, object value)
		{
			if (type == null)
				return false;
			try
			{
				FieldInfo field = type.GetField(name, StaticAny);
				if (field != null)
				{
					field.SetValue(null, value);
					return true;
				}
				PropertyInfo property = type.GetProperty(name, StaticAny);
				if (property != null && property.CanWrite)
				{
					property.SetValue(null, value, null);
					return true;
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 写入静态成员 " + type.Name + "." + name + " 失败: " + ex.Message);
			}
			return false;
		}

		private static object GetInstanceMemberValue(object instance, string name)
		{
			if (instance == null)
				return null;
			try
			{
				Type type = instance.GetType();
				FieldInfo field = type.GetField(name, InstanceAny);
				if (field != null)
					return field.GetValue(instance);
				PropertyInfo property = type.GetProperty(name, InstanceAny);
				if (property != null && property.CanRead)
					return property.GetValue(instance, null);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取实例成员 " + name + " 失败: " + ex.Message);
			}
			return null;
		}

		private static string Ok(bool ok)
		{
			return ok ? "OK" : "缺失";
		}

		private static string FormatVersion(Version version)
		{
			if (version == null)
				return "未知";
			if (version.Revision > 0)
				return version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;
			return version.Major + "." + version.Minor + "." + version.Build;
		}

		private static void Log(string message)
		{
			Debug.Log("[OniPlus] " + message);
		}
	}
}
