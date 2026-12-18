using System;
using System.Collections.Generic;
using Core.Services;
using UnityEngine;

namespace SDMod.Common;

public static class Svc
{
	private static readonly Dictionary<Type, object> _cache = new Dictionary<Type, object>();

	public static T Get<T>() where T : class
	{
		if (_cache.TryGetValue(typeof(T), out var value))
		{
			UnityEngine.Object obj = value as UnityEngine.Object;
			if (value != null && (!(value is UnityEngine.Object) || obj != null))
			{
				return (T)value;
			}
			_cache.Remove(typeof(T));
		}
		T val = null;
		try
		{
			val = ServiceLocator.GetService<T>();
		}
		catch
		{
		}
		if (val != null)
		{
			_cache[typeof(T)] = val;
		}
		return val;
	}

	public static void Clear()
	{
		_cache.Clear();
	}
}
