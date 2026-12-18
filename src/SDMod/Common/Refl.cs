using System;
using System.Reflection;

namespace SDMod.Common;

public static class Refl
{
	public const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	public static object Get(object o, string field)
	{
		if (o == null)
		{
			return null;
		}
		Type type = o.GetType();
		while (type != null)
		{
			FieldInfo field2 = type.GetField(field, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (field2 != null)
			{
				return field2.GetValue(o);
			}
			PropertyInfo property = type.GetProperty(field, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.GetIndexParameters().Length == 0)
			{
				return property.GetValue(o, null);
			}
			type = type.BaseType;
		}
		return null;
	}

	public static T Get<T>(object o, string field) where T : class
	{
		return Get(o, field) as T;
	}

	public static bool Set(object o, string field, object value)
	{
		if (o == null)
		{
			return false;
		}
		Type type = o.GetType();
		while (type != null)
		{
			FieldInfo field2 = type.GetField(field, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (field2 != null)
			{
				field2.SetValue(o, value);
				return true;
			}
			PropertyInfo property = type.GetProperty(field, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanWrite)
			{
				property.SetValue(o, value, null);
				return true;
			}
			type = type.BaseType;
		}
		return false;
	}

	public static object Call(object o, string method, params object[] args)
	{
		if (o == null)
		{
			return null;
		}
		Type type = o.GetType();
		while (type != null)
		{
			MethodInfo[] methods = type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (!(methodInfo.Name != method) && methodInfo.GetParameters().Length == ((args != null) ? args.Length : 0))
				{
					return methodInfo.Invoke(methodInfo.IsStatic ? null : o, args);
				}
			}
			type = type.BaseType;
		}
		return null;
	}

	public static MethodInfo Method(Type t, string name, params Type[] args)
	{
		if (t == null)
		{
			return null;
		}
		if (args == null || args.Length == 0)
		{
			MethodInfo[] methods = t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name == name)
				{
					return methodInfo;
				}
			}
			return null;
		}
		return t.GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, args, null);
	}
}
