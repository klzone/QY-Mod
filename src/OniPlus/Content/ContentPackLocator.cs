using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;
using OniPlus.Blueprints;
using UnityEngine;

namespace OniPlus.Content
{
	internal sealed class ContentPackLocation
	{
		public string PackDir = string.Empty;
		public string Source = string.Empty;
		public string LocalConfigPath = string.Empty;
		public readonly List<string> Attempted = new List<string>();

		public bool Found => !string.IsNullOrEmpty(PackDir);

		public string DescribeAttempts()
		{
			return Attempted.Count == 0 ? "（无可用候选路径）" : string.Join("；", Attempted.ToArray());
		}
	}

	/// <summary>
	/// Resolves the local-private content pack in priority order without copying it:
	/// 1) &lt;ModInstallDir&gt;/content-pack (symlink friendly),
	/// 2) &lt;KMod.Manager.GetDirectory() parent&gt;/OniPlus/content-pack,
	/// 3) content_pack_dir in &lt;ModInstallDir&gt;/oniplus_local.json.
	/// </summary>
	internal static class ContentPackLocator
	{
		internal const string LocalConfigFileName = "oniplus_local.json";
		internal const string ContentPackFolderName = "content-pack";

		private static string modInstallDir = string.Empty;

		internal static void SetModInstallDir(string directory)
		{
			try
			{
				modInstallDir = string.IsNullOrEmpty(directory) ? string.Empty : Path.GetFullPath(directory);
			}
			catch
			{
				modInstallDir = directory ?? string.Empty;
			}
		}

		internal static string GetModInstallDir()
		{
			try
			{
				if (!string.IsNullOrEmpty(modInstallDir))
					return modInstallDir;
				string assemblyPath = Assembly.GetExecutingAssembly().Location;
				if (!string.IsNullOrEmpty(assemblyPath))
				{
					string dir = Path.GetDirectoryName(assemblyPath);
					if (!string.IsNullOrEmpty(dir))
						return Path.GetFullPath(dir);
				}
			}
			catch
			{
				// Fall through to an empty install directory.
			}
			return string.Empty;
		}

		/// <summary>
		/// Parent of the blueprint directory: the per-user ONI data root.
		/// BlueprintFileProbe already resolves KMod.Manager.GetDirectory() with platform fallbacks.
		/// </summary>
		internal static string GetAppRoot()
		{
			try
			{
				string blueprintDir = BlueprintFileProbe.GetBlueprintDirectory();
				if (!string.IsNullOrEmpty(blueprintDir))
					return Path.GetDirectoryName(blueprintDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			}
			catch
			{
				// Fall back to the platform default below.
			}
			return string.Empty;
		}

		internal static List<string> DescribeCandidatePaths()
		{
			var lines = new List<string>();
			string modDir = GetModInstallDir();
			if (!string.IsNullOrEmpty(modDir))
				lines.Add(Path.Combine(modDir, ContentPackFolderName));
			string appRoot = GetAppRoot();
			if (!string.IsNullOrEmpty(appRoot))
				lines.Add(Path.Combine(Path.Combine(appRoot, "OniPlus"), ContentPackFolderName));
			if (!string.IsNullOrEmpty(modDir))
				lines.Add(Path.Combine(modDir, LocalConfigFileName));
			return lines;
		}

		internal static ContentPackLocation Locate()
		{
			var location = new ContentPackLocation();
			string modDir = GetModInstallDir();
			if (!string.IsNullOrEmpty(modDir))
			{
				string direct = Path.Combine(modDir, ContentPackFolderName);
				location.Attempted.Add(direct);
				if (IsPackDirectory(direct))
					return Accept(location, direct, "ModInstallDir/content-pack");
			}

			string appRoot = GetAppRoot();
			if (!string.IsNullOrEmpty(appRoot))
			{
				string perUser = Path.Combine(Path.Combine(appRoot, "OniPlus"), ContentPackFolderName);
				location.Attempted.Add(perUser);
				if (IsPackDirectory(perUser))
					return Accept(location, perUser, "OniPlus/content-pack");
			}

			if (!string.IsNullOrEmpty(modDir))
			{
				string configPath = Path.Combine(modDir, LocalConfigFileName);
				location.LocalConfigPath = configPath;
				location.Attempted.Add(configPath + " -> content_pack_dir");
				string configured = ReadConfiguredPackDir(configPath, modDir);
				if (!string.IsNullOrEmpty(configured))
				{
					location.Attempted.Add(configured);
					if (IsPackDirectory(configured))
						return Accept(location, configured, "oniplus_local.json/content_pack_dir");
				}
			}
			return location;
		}

		private static ContentPackLocation Accept(ContentPackLocation location, string dir, string source)
		{
			try
			{
				location.PackDir = Path.GetFullPath(dir);
			}
			catch
			{
				location.PackDir = dir;
			}
			location.Source = source;
			return location;
		}

		private static bool IsPackDirectory(string directory)
		{
			try
			{
				return !string.IsNullOrEmpty(directory)
					&& Directory.Exists(directory)
					&& File.Exists(Path.Combine(directory, "manifest.json"));
			}
			catch
			{
				return false;
			}
		}

		private static string ReadConfiguredPackDir(string configPath, string modDir)
		{
			try
			{
				if (!File.Exists(configPath))
					return string.Empty;
				string json = File.ReadAllText(configPath);
				JObject root = JObject.Parse(json);
				JToken token = root["content_pack_dir"];
				if (token == null || token.Type != JTokenType.String)
					return string.Empty;
				string configured = (token.Value<string>() ?? string.Empty).Trim();
				if (configured.Length == 0)
					return string.Empty;
				if (configured == "~")
					configured = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				else if (configured.StartsWith("~/", StringComparison.Ordinal))
					configured = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), configured.Substring(2));
				if (!Path.IsPathRooted(configured))
					configured = Path.Combine(modDir, configured);
				return Path.GetFullPath(configured);
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[OniPlus] 读取 oniplus_local.json 失败: " + ex.Message);
				return string.Empty;
			}
		}

		/// <summary>
		/// Normalizes a pack-relative POSIX path and rejects absolute paths, drive prefixes,
		/// and any ".." segment. The normalized result must stay strictly inside rootDir.
		/// </summary>
		internal static bool TryResolveInside(string rootDir, string relativePath, out string fullPath)
		{
			fullPath = string.Empty;
			try
			{
				if (string.IsNullOrEmpty(rootDir) || string.IsNullOrEmpty(relativePath))
					return false;
				string relative = relativePath.Replace('\\', '/');
				if (relative.StartsWith("/", StringComparison.Ordinal) || relative.IndexOf(':') >= 0)
					return false;
				if (Path.IsPathRooted(relative))
					return false;
				string[] segments = relative.Split('/');
				for (int i = 0; i < segments.Length; i++)
				{
					if (string.Equals(segments[i], "..", StringComparison.Ordinal))
						return false;
				}
				string rootFull = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
				string candidate = Path.GetFullPath(Path.Combine(rootFull, relative.Replace('/', Path.DirectorySeparatorChar)));
				string prefix = rootFull + Path.DirectorySeparatorChar;
				if (!candidate.StartsWith(prefix, StringComparison.Ordinal))
					return false;
				fullPath = candidate;
				return true;
			}
			catch
			{
				fullPath = string.Empty;
				return false;
			}
		}

		/// <summary>
		/// Resolves an existing, non-symlink file strictly inside rootDir.
		/// </summary>
		internal static bool TryResolveExistingFile(string rootDir, string relativePath, out string fullPath)
		{
			if (!TryResolveInside(rootDir, relativePath, out fullPath))
				return false;
			try
			{
				if (!File.Exists(fullPath))
					return false;
				if ((File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0)
					return false;
				return true;
			}
			catch
			{
				return false;
			}
		}
	}
}
