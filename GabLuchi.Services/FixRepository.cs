using System;
using System.IO;
using GabLuchi;

namespace GabLuchi.Services;

public class FixRepository
{
	public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GabLuchi", "fixes");

	public static string Root => (Config.FixRepositoryPath?.Trim().Length > 0) ? Config.FixRepositoryPath.Trim() : DefaultRoot;

	public static string? Resolve(string appid, string slot)
	{
		string fileName = (slot == "manifest") ? "manifest.zip" : "fix.zip";
		string path = Path.Combine(Root, appid, fileName);
		if (!File.Exists(path))
		{
			return null;
		}
		return path;
	}

	/// <summary>
	/// Keeps a copy of a freshly downloaded artifact so the next request for this appid is
	/// served locally and never touches the network again. Written via a temp file and moved
	/// into place so a crash mid-copy can never leave a truncated zip behind Resolve().
	/// </summary>
	public static void Save(string appid, string slot, string sourcePath)
	{
		string fileName = (slot == "manifest") ? "manifest.zip" : "fix.zip";
		string dir = Path.Combine(Root, appid);
		Directory.CreateDirectory(dir);
		string dest = Path.Combine(dir, fileName);
		string tmp = dest + ".tmp";
		File.Copy(sourcePath, tmp, overwrite: true);
		File.Move(tmp, dest, overwrite: true);
	}
}
