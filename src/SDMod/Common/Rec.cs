using System;
using System.Reflection;

namespace SDMod.Common;

public static class Rec
{
	public static T With<T>(T rec, params object[] nameValuePairs) where T : class
	{
		MethodInfo method = rec.GetType().GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		T val = ((method != null) ? ((T)method.Invoke(rec, null)) : rec);
		for (int i = 0; i + 1 < nameValuePairs.Length; i += 2)
		{
			Set(val, (string)nameValuePairs[i], nameValuePairs[i + 1]);
		}
		return val;
	}

	public static void Set(object rec, string prop, object value)
	{
		Type type = rec.GetType();
		while (type != null)
		{
			PropertyInfo property = type.GetProperty(prop, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null)
			{
				MethodInfo setMethod = property.GetSetMethod(nonPublic: true);
				if (setMethod != null)
				{
					setMethod.Invoke(rec, new object[1] { value });
					return;
				}
			}
			FieldInfo field = type.GetField("<" + prop + ">k__BackingField", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				field.SetValue(rec, value);
				return;
			}
			type = type.BaseType;
		}
		throw new MissingMemberException(rec.GetType().Name, prop);
	}

	public static object Get(object rec, string prop)
	{
		Type type = rec.GetType();
		while (type != null)
		{
			PropertyInfo property = type.GetProperty(prop, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.GetGetMethod(nonPublic: true) != null)
			{
				return property.GetGetMethod(nonPublic: true).Invoke(rec, null);
			}
			FieldInfo field = type.GetField("<" + prop + ">k__BackingField", BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (field != null)
			{
				return field.GetValue(rec);
			}
			type = type.BaseType;
		}
		throw new MissingMemberException(rec.GetType().Name, prop);
	}

	public static T New<T>(params object[] nameValuePairs) where T : class, new()
	{
		T val = new T();
		for (int i = 0; i + 1 < nameValuePairs.Length; i += 2)
		{
			Set(val, (string)nameValuePairs[i], nameValuePairs[i + 1]);
		}
		return val;
	}
}
