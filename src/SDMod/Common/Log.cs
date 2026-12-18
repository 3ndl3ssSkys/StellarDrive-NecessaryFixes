using System.Collections.Generic;
using MelonLoader;

namespace SDMod.Common;

public static class Log
{
	public static MelonLogger.Instance Logger;

	private static readonly Dictionary<string, int> _repeats = new Dictionary<string, int>();

	public static void Msg(string s)
	{
		try
		{
			Logger?.Msg(s);
		}
		catch
		{
		}
	}

	public static void Warn(string s)
	{
		try
		{
			Logger?.Warning(s);
		}
		catch
		{
		}
	}

	public static void Error(string s)
	{
		try
		{
			Logger?.Error(s);
		}
		catch
		{
		}
	}

	public static void Once(string key, string s)
	{
		_repeats.TryGetValue(key, out var value);
		value++;
		_repeats[key] = value;
		if (value == 1 || value == 10 || value == 100 || value == 1000 || value == 10000)
		{
			Warn((value == 1) ? s : (s + "  (x" + value + ")"));
		}
	}
}
