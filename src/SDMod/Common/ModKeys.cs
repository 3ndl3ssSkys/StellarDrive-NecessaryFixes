using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Core.Services;
using HarmonyLib;
using MelonLoader;
using Players.Interface.Services;
using TMPro;
using UI.Common;
using UI.Options;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SDMod.Common;

public static class ModKeys
{
	public const string Category = "ModKeybinds";

	public const string HeaderName = "___Mods";

	public const string RowPrefix = "SDModKey:";

	public const string PlacedPrefix = "SDModKey@";

	private static readonly List<ModKey> _keys = new List<ModKey>();

	private static InputActionMap _map;

	private static MelonPreferences_Category _cat;

	private static IPlayerKeybinds _hooked;

	private static InputActionRebindingExtensions.RebindingOperation _rebinding;

	private static bool _patched;

	private static readonly List<KeyValuePair<ModKey, TMP_Text>> _shown = new List<KeyValuePair<ModKey, TMP_Text>>();

	public static IReadOnlyList<ModKey> All => _keys;

	public static bool Rebinding => _rebinding != null;

	public static ModKey Add(string name, string label, string defaultPath, string carried = null, string after = null)
	{
		ModKey modKey = _keys.FirstOrDefault((ModKey k) => k.Name == name);
		if (modKey != null)
		{
			return modKey;
		}
		if (_cat == null)
		{
			_cat = MelonPreferences.GetCategory("ModKeybinds") ?? MelonPreferences.CreateCategory("ModKeybinds", "Mod keybinds");
		}
		if (_map == null)
		{
			InputActionAsset inputActionAsset = ScriptableObject.CreateInstance<InputActionAsset>();
			inputActionAsset.hideFlags = HideFlags.HideAndDontSave;
			inputActionAsset.name = "SDModKeys " + typeof(ModKeys).Namespace;
			_map = inputActionAsset.AddActionMap("SDMods");
		}
		MelonPreferences_Entry<string> melonPreferences_Entry = _cat.GetEntry<string>(name) ?? _cat.CreateEntry(name, defaultPath, label, label + " - the key, as an Input System path (<Keyboard>/c, <Mouse>/middleButton...). Also rebindable in game: Options > Keybindings > Mods.");
		if (_map.enabled)
		{
			_map.Disable();
		}
		InputAction action = _map.AddAction(name, InputActionType.Button, defaultPath, null, null, null, "Button");
		ModKey modKey2 = new ModKey(name, label, defaultPath, action, melonPreferences_Entry)
		{
			After = after
		};
		_keys.Add(modKey2);
		if (!string.IsNullOrEmpty(carried) && carried != defaultPath && melonPreferences_Entry.Value == defaultPath)
		{
			melonPreferences_Entry.Value = carried;
		}
		string text = (melonPreferences_Entry.Value ?? "").Trim();
		if (text.Length > 0 && text != defaultPath)
		{
			try
			{
				action.ApplyBindingOverride(0, text);
			}
			catch (Exception ex)
			{
				MelonLogger.Warning("[ModKeybinds] " + name + " = '" + text + "' is not a usable binding (" + ex.Message + "); using " + defaultPath);
			}
		}
		_map.Enable();
		return modKey2;
	}

	public static string CarryOld(MelonPreferences_Category cat, string keyEntry, string keyDefault, bool keyName, string jsonEntry, params string[] drop)
	{
		string text = (cat.CreateEntry(keyEntry, keyDefault).Value ?? keyDefault).Trim();
		string input = cat.CreateEntry(jsonEntry, "").Value ?? "";
		string result = null;
		Match match = Regex.Match(input, "\"path\"\\s*:\\s*\"([^\"]+)\"");
		if (match.Success)
		{
			result = match.Groups[1].Value;
		}
		else if (text.Length > 0 && text != keyDefault)
		{
			if (!keyName)
			{
				result = text;
			}
			else
			{
				string text2 = null;
				try
				{
					if (Keyboard.current != null)
					{
						text2 = Keyboard.current[(Key)Enum.Parse(typeof(Key), text, ignoreCase: true)].name;
					}
				}
				catch (Exception)
				{
				}
				result = "<Keyboard>/" + (text2 ?? (char.ToLowerInvariant(text[0]) + text.Substring(1)));
			}
		}
		cat.DeleteEntry(keyEntry);
		cat.DeleteEntry(jsonEntry);
		foreach (string identifier in drop)
		{
			cat.DeleteEntry(identifier);
		}
		return result;
	}

	public static void Patch(HarmonyLib.Harmony h)
	{
		if (!_patched)
		{
			_patched = true;
			h.Patch(AccessTools.Method(typeof(MenuNavigation), "InitMenu"), null, new HarmonyMethod(typeof(ModKeys), "MenuOpened"));
		}
	}

	public static void Update()
	{
		if (_keys.Count == 0)
		{
			return;
		}
		KeepOn();
		IPlayerKeybinds service = ServiceLocator.GetService<IPlayerKeybinds>();
		if (service != _hooked || (service is UnityEngine.Object && !((UnityEngine.Object)service != null)))
		{
			if (_hooked != null && (!(_hooked is UnityEngine.Object) || (UnityEngine.Object)_hooked != null))
			{
				_hooked.OnKeybindsReset = (Action)Delegate.Remove(_hooked.OnKeybindsReset, new Action(ResetAll));
			}
			_hooked = service;
			if (service != null)
			{
				service.OnKeybindsReset = (Action)Delegate.Combine(service.OnKeybindsReset, new Action(ResetAll));
			}
		}
	}

	internal static void KeepOn()
	{
		if (_map == null || _rebinding != null)
		{
			return;
		}
		foreach (InputAction action in _map.actions)
		{
			if (!action.enabled)
			{
				action.Enable();
			}
		}
	}

	private static void ResetAll()
	{
		CancelRebind();
		foreach (ModKey key in _keys)
		{
			key.Bind(key.Default);
		}
		RefreshRows();
	}

	private static void MenuOpened(GameObject ____currentMenu)
	{
		try
		{
			if (____currentMenu != null)
			{
				Build(____currentMenu);
			}
		}
		catch (Exception ex)
		{
			MelonLogger.Warning("[ModKeys] could not add the Mods keybinds: " + ex);
		}
	}

	public static void Build(GameObject page)
	{
		if (_keys.Count == 0)
		{
			return;
		}
		ControlKeybindInput[] componentsInChildren = page.GetComponentsInChildren<ControlKeybindInput>(includeInactive: true);
		if (componentsInChildren.Length == 0)
		{
			return;
		}
		Transform list = (from r in componentsInChildren
			where !Ours(r.transform) && r.transform.parent != null
			group r by r.transform.parent into g
			orderby g.Count() descending
			select g).First().Key;
		ControlKeybindInput controlKeybindInput = componentsInChildren.LastOrDefault((ControlKeybindInput r) => r.transform.parent == list && !Ours(r.transform));
		if (controlKeybindInput == null)
		{
			return;
		}
		Transform transform = list.Find("___Mods");
		if (transform == null && _keys.Any((ModKey modKey) => modKey.After == null))
		{
			Transform transform2 = null;
			for (int num = 0; num < list.childCount; num++)
			{
				Transform child = list.GetChild(num);
				if (child.name.StartsWith("___") && child.name != "___Mods")
				{
					transform2 = child;
				}
			}
			if (transform2 == null)
			{
				return;
			}
			transform = Clone(transform2.gameObject, list, "___Mods").transform;
			TMP_Text[] componentsInChildren2 = transform.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			for (int num2 = 0; num2 < componentsInChildren2.Length; num2++)
			{
				componentsInChildren2[num2].text = "Mods";
			}
		}
		_shown.RemoveAll((KeyValuePair<ModKey, TMP_Text> p) => p.Value == null);
		foreach (ModKey key in _keys)
		{
			string text = ((key.After == null) ? "SDModKey:" : "SDModKey@") + key.Name;
			if (list.Find(text) != null)
			{
				continue;
			}
			GameObject gameObject = Clone(controlKeybindInput.gameObject, list, text, delegate(GameObject go)
			{
				ControlKeybindInput component2 = go.GetComponent<ControlKeybindInput>();
				component2.actionRef = InputActionReference.Create(key.Action);
				component2.mirroredActions = new List<InputActionReference>();
				Set(component2, "useBindingIndex", true);
				Set(component2, "bindingIndex", 0);
				Set(component2, "ignoreMouse", false);
			});
			ControlKeybindInput component = gameObject.GetComponent<ControlKeybindInput>();
			TMP_Text keyText = Get(component, "keyText") as TMP_Text;
			TMP_Text[] componentsInChildren2 = gameObject.GetComponentsInChildren<TMP_Text>(includeInactive: true);
			foreach (TMP_Text tMP_Text in componentsInChildren2)
			{
				if (tMP_Text != keyText)
				{
					tMP_Text.text = key.Label;
					break;
				}
			}
			if (keyText != null)
			{
				keyText.text = key.Shown;
			}
			Button componentInChildren = gameObject.GetComponentInChildren<Button>(includeInactive: true);
			if (componentInChildren != null)
			{
				for (int num3 = 0; num3 < componentInChildren.onClick.GetPersistentEventCount(); num3++)
				{
					componentInChildren.onClick.SetPersistentListenerState(num3, UnityEventCallState.Off);
				}
				ModKey k = key;
				componentInChildren.onClick.AddListener(delegate
				{
					StartRebind(k, keyText);
				});
			}
			_shown.Add(new KeyValuePair<ModKey, TMP_Text>(key, keyText));
		}
		foreach (ModKey item in _keys.Where((ModKey modKey) => modKey.After != null))
		{
			Transform transform3 = list.Find("SDModKey@" + item.Name);
			Transform transform4 = null;
			for (int num4 = 0; num4 < list.childCount; num4++)
			{
				if (!(transform4 == null))
				{
					break;
				}
				if (list.GetChild(num4).name == item.After)
				{
					transform4 = list.GetChild(num4);
				}
			}
			if (transform3 != null && transform4 != null)
			{
				transform3.SetSiblingIndex(transform4.GetSiblingIndex() + 1);
			}
			else if (transform3 != null && transform != null)
			{
				transform3.name = "SDModKey:" + item.Name;
			}
		}
		if (transform == null)
		{
			return;
		}
		transform.SetAsLastSibling();
		List<Transform> list2 = new List<Transform>();
		for (int num5 = 0; num5 < list.childCount; num5++)
		{
			if (list.GetChild(num5).name.StartsWith("SDModKey:"))
			{
				list2.Add(list.GetChild(num5));
			}
		}
		foreach (Transform item2 in list2.OrderBy((Transform r) => Caption(r), StringComparer.OrdinalIgnoreCase))
		{
			item2.SetAsLastSibling();
		}
	}

	private static bool Ours(Transform t)
	{
		if (!t.name.StartsWith("SDModKey:"))
		{
			return t.name.StartsWith("SDModKey@");
		}
		return true;
	}

	private static string Caption(Transform row)
	{
		TMP_Text componentInChildren = row.GetComponentInChildren<TMP_Text>(includeInactive: true);
		if (!(componentInChildren != null))
		{
			return row.name;
		}
		return componentInChildren.text;
	}

	private static GameObject Clone(GameObject original, Transform parent, string name, Action<GameObject> setUp = null)
	{
		GameObject gameObject = new GameObject("SDModKeysHold");
		gameObject.SetActive(value: false);
		GameObject gameObject2 = UnityEngine.Object.Instantiate(original, gameObject.transform);
		gameObject2.name = name;
		Component[] componentsInChildren = gameObject2.GetComponentsInChildren<Component>(includeInactive: true);
		foreach (Component component in componentsInChildren)
		{
			if (component != null && component.GetType().Name == "LocalizeStringEvent")
			{
				UnityEngine.Object.DestroyImmediate(component);
			}
		}
		setUp?.Invoke(gameObject2);
		gameObject2.transform.SetParent(parent, worldPositionStays: false);
		UnityEngine.Object.Destroy(gameObject);
		return gameObject2;
	}

	private static void RefreshRows()
	{
		foreach (KeyValuePair<ModKey, TMP_Text> item in _shown)
		{
			if (item.Value != null)
			{
				item.Value.text = item.Key.Shown;
			}
		}
	}

	public static void StartRebind(ModKey key, TMP_Text shown)
	{
		if (_rebinding != null)
		{
			CancelRebind();
		}
		key.Action.Disable();
		if (shown != null)
		{
			shown.text = "...";
		}
		_rebinding = key.Action.PerformInteractiveRebinding(0).WithExpectedControlType("Button").WithCancelingThrough("<Keyboard>/escape")
			.WithControlsExcluding("<Pointer>/press")
			.WithControlsExcluding("<Touchscreen>")
			.OnMatchWaitForAnother(0.1f)
			.OnComplete(delegate
			{
				Finish(key, shown, done: true);
			})
			.OnCancel(delegate
			{
				Finish(key, shown, done: false);
			});
		_rebinding.Start();
	}

	private static void Finish(ModKey key, TMP_Text shown, bool done)
	{
		try
		{
			_rebinding?.Dispose();
		}
		catch (Exception)
		{
		}
		_rebinding = null;
		key.Action.Enable();
		if (done)
		{
			key.Saved.Value = key.Path;
			MelonPreferences.Save();
			MelonLogger.Msg("[ModKeybinds] " + key.Label + " is now " + key.Shown);
		}
		if (shown != null)
		{
			shown.text = key.Shown;
		}
	}

	private static void CancelRebind()
	{
		if (_rebinding != null)
		{
			try
			{
				_rebinding.Cancel();
			}
			catch (Exception)
			{
			}
			try
			{
				_rebinding?.Dispose();
			}
			catch (Exception)
			{
			}
			_rebinding = null;
		}
	}

	public static string RowText(ModKey key)
	{
		foreach (KeyValuePair<ModKey, TMP_Text> item in _shown)
		{
			if (item.Key == key && item.Value != null)
			{
				return item.Value.text;
			}
		}
		return "";
	}

	private static void Set(object o, string field, object v)
	{
		FieldInfo field2 = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (field2 != null)
		{
			field2.SetValue(o, v);
		}
	}

	private static object Get(object o, string field)
	{
		FieldInfo field2 = o.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (!(field2 != null))
		{
			return null;
		}
		return field2.GetValue(o);
	}
}
