using System.IO;
using Managers.Interface;
using MelonLoader.Utils;

namespace SDMod.Common;

public static class ModFiles
{
	public static string UserDataDir(string mod)
	{
		string text = Path.Combine(MelonEnvironment.UserDataDirectory, mod);
		Directory.CreateDirectory(text);
		return text;
	}

	public static string CurrentWorldDir()
	{
		try
		{
			string saveFileFullName = MainGameSceneLoadData.SaveFileFullName;
			if (string.IsNullOrEmpty(saveFileFullName))
			{
				return null;
			}
			return Path.GetDirectoryName(saveFileFullName);
		}
		catch
		{
			return null;
		}
	}
}
