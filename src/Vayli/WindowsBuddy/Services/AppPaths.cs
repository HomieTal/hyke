using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using WindowsBuddy.Core;

namespace WindowsBuddy.Services;

public static class AppPaths
{
	public const string OverrideVariable = "HYKE_DATA_DIR";

	public const string LegacyOverrideVariable = "WINDOWSBUDDY_DATA_DIR";

	public const string CurrentFolderName = "HykeNotch";

	public const string LegacyFolderName = "WindowsBuddy";

	private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

	private static string _folderName = "HykeNotch";

	private static int _packaged = -1;

	private static string _familyName;

	public static string FolderName => _folderName;

	private static string Override
	{
		get
		{
			string environmentVariable = Environment.GetEnvironmentVariable("HYKE_DATA_DIR");
			if (string.IsNullOrWhiteSpace(environmentVariable))
			{
				environmentVariable = Environment.GetEnvironmentVariable("WINDOWSBUDDY_DATA_DIR");
			}
			if (!string.IsNullOrWhiteSpace(environmentVariable))
			{
				return environmentVariable.Trim();
			}
			return null;
		}
	}

	public static bool IsSandboxed => Override != null;

	public static string InstanceSuffix
	{
		get
		{
			string text = Override;
			if (text == null)
			{
				return "";
			}
			uint num = 2166136261u;
			string text2 = text.ToLowerInvariant();
			foreach (char c in text2)
			{
				num ^= c;
				num *= 16777619;
			}
			return "_qa" + num.ToString("x8");
		}
	}

	public static string DataDir => Path.Combine(LocalAppData, FolderName);

	public static string LocalAppData
	{
		get
		{
			if (Override == null)
			{
				return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			}
			return Path.Combine(Override, "Local");
		}
	}

	public static string RoamingAppData
	{
		get
		{
			if (Override == null)
			{
				return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
			}
			return Path.Combine(Override, "Roaming");
		}
	}

	public static bool IsPackaged
	{
		get
		{
			if (_packaged < 0)
			{
				try
				{
					int packageFullNameLength = 0;
					int currentPackageFullName = GetCurrentPackageFullName(ref packageFullNameLength, null);
					_packaged = ((currentPackageFullName != 15700) ? 1 : 0);
				}
				catch
				{
					_packaged = 0;
				}
			}
			return _packaged == 1;
		}
	}

	public static string PackageFamilyName
	{
		get
		{
			if (_familyName != null || !IsPackaged)
			{
				return _familyName;
			}
			try
			{
				int packageFamilyNameLength = 0;
				GetCurrentPackageFamilyName(ref packageFamilyNameLength, null);
				StringBuilder stringBuilder = new StringBuilder(packageFamilyNameLength);
				if (packageFamilyNameLength > 0 && GetCurrentPackageFamilyName(ref packageFamilyNameLength, stringBuilder) == 0)
				{
					_familyName = stringBuilder.ToString();
				}
			}
			catch
			{
			}
			return _familyName;
		}
	}

	public static string OpenableDataDir => ResolveOpenableDataDir(IsPackaged && !IsSandboxed, PackageFamilyName, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), FolderName, DataDir, Directory.Exists);

	internal static void UseLegacyFolderForThisSession()
	{
		_folderName = "WindowsBuddy";
	}

	// The product folder was renamed from the earlier brand to HykeNotch. Move the
	// old folder across exactly once; if it cannot be moved (typically because this
	// executable still lives inside it), keep reading the old folder for this
	// session so no data is ever hidden, and never delete anything.
	public static void MigrateLegacyDataFolder()
	{
		if (Override != null)
		{
			return;
		}
		string current = Path.Combine(LocalAppData, CurrentFolderName);
		string legacy = Path.Combine(LocalAppData, "Vayli");
		try
		{
			if (!Directory.Exists(legacy))
			{
				return;
			}
			string self = "";
			try
			{
				self = System.Reflection.Assembly.GetExecutingAssembly().Location ?? "";
			}
			catch
			{
			}
			if (self.StartsWith(legacy + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetDirectoryName(self), legacy, StringComparison.OrdinalIgnoreCase))
			{
				_folderName = "Vayli";
				TransactionLogger.Info("Legacy data folder kept for this session: the app still runs from inside it.");
				return;
			}
			if (!Directory.Exists(current))
			{
				Directory.Move(legacy, current);
				TransactionLogger.Info("Migrated the data folder to " + current);
				return;
			}
			// The new folder already exists (a fresh install landed in it) while the
			// old one still holds the profile: carry the profile files across.
			if (!HasProfile(legacy) || HasProfile(current))
			{
				return;
			}
			foreach (string dir in Directory.GetDirectories(legacy))
			{
				if (Path.GetFileName(dir).Equals("bin", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				string target = Path.Combine(current, Path.GetFileName(dir));
				if (!Directory.Exists(target))
				{
					Directory.Move(dir, target);
				}
			}
			foreach (string file in Directory.GetFiles(legacy))
			{
				string target = Path.Combine(current, Path.GetFileName(file));
				if (!File.Exists(target))
				{
					File.Move(file, target);
				}
			}
			TransactionLogger.Info("Migrated the profile from the old data folder into " + current);
		}
		catch (Exception ex)
		{
			if (Directory.Exists(legacy) && !Directory.Exists(current))
			{
				_folderName = "Vayli";
			}
			TransactionLogger.Warn("Legacy data folder migration skipped: " + ex.Message);
		}
	}

	private static bool HasProfile(string dir)
	{
		try
		{
			return File.Exists(Path.Combine(dir, "firstrun.done")) || Directory.Exists(Path.Combine(dir, "settings")) || Directory.Exists(Path.Combine(dir, "clipboard"));
		}
		catch
		{
			return false;
		}
	}

	// Rewrites a path that still points into an older brand's data folder
	// (Vayli, WindowsBuddy) onto the current one, so stores written before the
	// rename keep loading after the folder has been moved across. Paths that
	// are already current come back untouched.
	public static string RemapLegacyDataPath(string fullPath)
	{
		try
		{
			string current = Path.Combine(LocalAppData, FolderName).TrimEnd(Path.DirectorySeparatorChar);
			foreach (string name in new string[2] { "Vayli", LegacyFolderName })
			{
				string legacy = Path.Combine(LocalAppData, name).TrimEnd(Path.DirectorySeparatorChar);
				if (string.Equals(legacy, current, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				if (fullPath.StartsWith(legacy + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
				{
					return current + Path.DirectorySeparatorChar + fullPath.Substring(legacy.Length + 1);
				}
			}
		}
		catch
		{
		}
		return fullPath;
	}

	public static string UseTempFolder(string name)
	{
		string text = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "WindowsBuddyQA")) + Path.DirectorySeparatorChar;
		string fullPath = Path.GetFullPath(Path.Combine(text, name, "data"));
		if (!fullPath.StartsWith(text, StringComparison.OrdinalIgnoreCase))
		{
			throw new ArgumentException("QA profile must stay inside WindowsBuddyQA", "name");
		}
		try
		{
			if (Directory.Exists(fullPath))
			{
				Directory.Delete(fullPath, recursive: true);
			}
		}
		catch
		{
		}
		Directory.CreateDirectory(fullPath);
		Environment.SetEnvironmentVariable("HYKE_DATA_DIR", fullPath);
		return fullPath;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder packageFullName);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetCurrentPackageFamilyName(ref int packageFamilyNameLength, StringBuilder packageFamilyName);

	public static string PhysicalDataDirFor(string realLocalAppData, string familyName, string folderName)
	{
		return Path.Combine(realLocalAppData, "Packages", familyName, "LocalCache", "Local", folderName);
	}

	public static string ResolveOpenableDataDir(bool packaged, string familyName, string realLocalAppData, string folderName, string virtualDataDir, Func<string, bool> directoryExists)
	{
		if (!packaged || string.IsNullOrEmpty(familyName))
		{
			return virtualDataDir;
		}
		string text = PhysicalDataDirFor(realLocalAppData, familyName, folderName);
		if (!directoryExists(text))
		{
			return virtualDataDir;
		}
		return text;
	}
}
