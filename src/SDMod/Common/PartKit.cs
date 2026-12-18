using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishNet;
using HarmonyLib;
using Items.Model;
using Players.Interface.Model;
using Players.Services;
using Research.Interface.Services;
using Research.Interface.Values;
using Ships.Interface.Model.Parts;
using Ships.Interface.Services;
using Ships.Interface.Settings;
using Ships.Parts.Common;
using Ships.Services;
using TMPro;
using UI.BuildMenu;
using UI.Interaction;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;

namespace SDMod.Common;

public static class PartKit
{
	public static readonly List<PartDef> Defs = new List<PartDef>();

	private static readonly Dictionary<ushort, PartDef> _byId = new Dictionary<ushort, PartDef>();

	private static GameObject _holder;

	private static bool _patched;

	private static FieldInfo _dictField;

	private static FieldInfo _costField;

	private static readonly List<KeyValuePair<Func<PartSettings, bool>, Action<PartSettings>>> _vanillaHooks = new List<KeyValuePair<Func<PartSettings, bool>, Action<PartSettings>>>();

	private static readonly HashSet<PartSettings> _hooked = new HashSet<PartSettings>();

	private static readonly Dictionary<object, int> _done = new Dictionary<object, int>();

	private static int _placeScene = -1;

	private static float _placeUntil;

	private static float _placeNext;

	private static ResearchSettingsList[] _lists;

	private static BuildMenu[] _menus;

	private static readonly Dictionary<LocalizedString, string> _labels = new Dictionary<LocalizedString, string>();

	private static PartInteractionConfig? _pickUp;

	private static TMP_FontAsset _font;

	public static void Register(PartDef def)
	{
		Defs.Add(def);
		_byId[def.Id] = def;
	}

	public static bool IsOurs(ushort id)
	{
		return _byId.ContainsKey(id);
	}

	public static PartDef Get(ushort id)
	{
		_byId.TryGetValue(id, out var value);
		return value;
	}

	public static bool IsOurs(PartSettings s)
	{
		if (s != null)
		{
			return _byId.ContainsKey(s.id);
		}
		return false;
	}

	public static void Patch(HarmonyLib.Harmony h)
	{
		if (!_patched)
		{
			_patched = true;
			_dictField = typeof(PartSettingsProvider).GetField("_partsDict", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			_costField = typeof(PartSettings).GetField("buildingCost", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			MethodInfo method = typeof(PartSettingsProvider).GetMethod("EnsureDictIsCached", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			h.Patch(method, null, new HarmonyMethod(typeof(PartKit).GetMethod("EnsurePostfix", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
			MethodInfo methodInfo = Refl.Method(typeof(BuildMenu), "LoadTabPanel");
			if (methodInfo != null)
			{
				h.Patch(methodInfo, new HarmonyMethod(typeof(PartKit).GetMethod("MenuPrefix", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
			}
			MethodInfo methodInfo2 = Refl.Method(typeof(InteractionTooltipsActivator), "InstantiateTooltip");
			if (methodInfo2 != null)
			{
				h.Patch(methodInfo2, null, new HarmonyMethod(typeof(PartKit).GetMethod("TooltipPostfix", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
			}
		}
	}

	public static void OnVanilla(Func<PartSettings, bool> match, Action<PartSettings> modify)
	{
		_vanillaHooks.Add(new KeyValuePair<Func<PartSettings, bool>, Action<PartSettings>>(match, modify));
	}

	private static void RunVanillaHooks(Dictionary<ushort, PartSettings> dict)
	{
		if (_vanillaHooks.Count == 0)
		{
			return;
		}
		foreach (PartSettings value in dict.Values)
		{
			if (value == null || _byId.ContainsKey(value.id) || _hooked.Contains(value))
			{
				continue;
			}
			_hooked.Add(value);
			foreach (KeyValuePair<Func<PartSettings, bool>, Action<PartSettings>> vanillaHook in _vanillaHooks)
			{
				try
				{
					if (vanillaHook.Key(value))
					{
						vanillaHook.Value(value);
					}
				}
				catch (Exception ex)
				{
					Log.Once("vanilla-" + value.id, "could not adjust part " + value.fullLabel + ": " + ex.Message);
				}
			}
		}
	}

	private static void EnsurePostfix(PartSettingsProvider __instance)
	{
		try
		{
			if (!(_dictField.GetValue(__instance) is Dictionary<ushort, PartSettings> dictionary) || (_done.TryGetValue(dictionary, out var value) && value == dictionary.Count))
			{
				return;
			}
			RunVanillaHooks(dictionary);
			if (Defs.Count == 0)
			{
				_done[dictionary] = dictionary.Count;
				return;
			}
			if (dictionary.ContainsKey(Defs[Defs.Count - 1].Id) && dictionary.ContainsKey(Defs[0].Id))
			{
				_done[dictionary] = dictionary.Count;
				return;
			}
			foreach (PartDef def in Defs)
			{
				if (dictionary.ContainsKey(def.Id))
				{
					if (dictionary[def.Id] != def.Settings)
					{
						Log.Once("partid-" + def.Id, "part id " + def.Id + " is already taken by '" + dictionary[def.Id].name + "' - " + def.Label + " not added.");
					}
				}
				else
				{
					PartSettings partSettings = Build(def);
					if (partSettings != null)
					{
						dictionary[def.Id] = partSettings;
					}
				}
			}
			_done[dictionary] = dictionary.Count;
		}
		catch (Exception ex)
		{
			Log.Once("partkit-ensure", "PartKit: " + ex);
		}
	}

	public static PartSettings Build(PartDef d)
	{
		if (d.Settings != null)
		{
			return d.Settings;
		}
		try
		{
			if (_holder == null)
			{
				_holder = new GameObject("SDMod_PartPrefabs_" + typeof(PartKit).Namespace);
				UnityEngine.Object.DontDestroyOnLoad(_holder);
				_holder.transform.position = new Vector3(0f, -90000f, 0f);
			}
			GameObject gameObject = new GameObject(d.AssetName);
			gameObject.transform.SetParent(_holder.transform, worldPositionStays: false);
			ShipPartBounds shipPartBounds = gameObject.AddComponent<ShipPartBounds>();
			shipPartBounds.center = d.BoundsCenter;
			shipPartBounds.bounds = d.BoundsSize;
			GameObject gameObject2 = new GameObject("Visual");
			gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject2.AddComponent(d.VisualType ?? typeof(DefaultShipPartVisuals));
			d.BuildVisual?.Invoke(gameObject2.transform);
			GameObject gameObject3 = new GameObject("Interactions");
			gameObject3.transform.SetParent(gameObject.transform, worldPositionStays: false);
			gameObject3.AddComponent<DefaultShipPartInteractions>();
			if (d.InteractionType != null)
			{
				GameObject gameObject4 = new GameObject(d.AssetName);
				gameObject4.layer = LayerMask.NameToLayer("Interactable");
				gameObject4.tag = "Interactable";
				gameObject4.transform.SetParent(gameObject3.transform, worldPositionStays: false);
				BoxCollider boxCollider = gameObject4.AddComponent<BoxCollider>();
				boxCollider.center = d.InteractCenter;
				boxCollider.size = d.InteractSize;
				gameObject4.AddComponent(d.InteractionType);
			}
			d.PostBuild?.Invoke(gameObject);
			PartSettings partSettings = ScriptableObject.CreateInstance<PartSettings>();
			partSettings.name = d.AssetName;
			partSettings.hideFlags = HideFlags.DontUnloadUnusedAsset;
			partSettings.id = d.Id;
			partSettings.fullLabel = d.Label;
			partSettings.description = d.Description;
			partSettings.internalStateClass = d.StateClass;
			partSettings.snappingStyle = d.Snap;
			partSettings.localizedDescription = new LocalizedString();
			partSettings.part = gameObject;
			partSettings.mass = d.Mass;
			partSettings.size = d.Size;
			partSettings.thumbnailRotation = Quaternion.identity;
			List<ItemInstance> list = new List<ItemInstance>();
			ItemSettings[] source = Resources.FindObjectsOfTypeAll<ItemSettings>();
			foreach (KeyValuePair<uint, int> kv in d.Cost)
			{
				ItemSettings itemSettings = source.FirstOrDefault((ItemSettings i) => i.id == kv.Key);
				if (itemSettings != null)
				{
					list.Add(new ItemInstance(itemSettings, kv.Value));
				}
			}
			_costField.SetValue(partSettings, list);
			d.Settings = partSettings;
			d.Prefab = gameObject;
			Log.Msg("registered part " + d.Id + " '" + d.Label + "' (" + (d.StateClass ?? "stateless") + ")");
			return partSettings;
		}
		catch (Exception ex)
		{
			Log.Error("could not build part " + d.Label + ": " + ex);
			return null;
		}
	}

	private static void MenuPrefix(BuildMenu __instance)
	{
		try
		{
			PlaceAll();
		}
		catch (Exception ex)
		{
			Log.Once("partkit-menu", "PartKit build menu: " + ex.Message);
		}
	}

	public static void Tick()
	{
		if (Defs.Count == 0)
		{
			return;
		}
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		if (realtimeSinceStartup < _placeNext)
		{
			return;
		}
		_placeNext = realtimeSinceStartup + 1f;
		PlayersClientTracker playersClientTracker = Svc.Get<PlayersClientTracker>();
		bool flag = (playersClientTracker == null || playersClientTracker.LocalPlayer == null) && IsDedicatedServerWorld();
		if (!flag && (playersClientTracker == null || playersClientTracker.LocalPlayer == null))
		{
			return;
		}
		int num = SceneManager.GetActiveScene().handle;
		if (num != _placeScene)
		{
			_placeScene = num;
			_placeUntil = realtimeSinceStartup + 75f;
			_lists = null;
			_menus = null;
		}
		if (realtimeSinceStartup > _placeUntil)
		{
			return;
		}
		try
		{
			if (flag)
			{
				PlaceResearch();
			}
			else
			{
				PlaceAll();
			}
		}
		catch (Exception ex)
		{
			Log.Once("partkit-place", "PartKit research and menu placement: " + ex.Message);
		}
	}

	public static bool IsDedicatedServerWorld()
	{
		try
		{
			return InstanceFinder.IsServerStarted && !InstanceFinder.IsClientStarted && Svc.Get<ShipsServerTracker>() != null;
		}
		catch
		{
			return false;
		}
	}

	public static ResearchSettings ResearchFor(PartDef d)
	{
		if (_lists == null || _lists.Length == 0)
		{
			_lists = Resources.FindObjectsOfTypeAll<ResearchSettingsList>();
		}
		if (d.Research != null)
		{
			string[] research = d.Research;
			foreach (string name in research)
			{
				ResearchSettingsList[] lists = _lists;
				foreach (ResearchSettingsList researchSettingsList in lists)
				{
					if (!(researchSettingsList == null) && researchSettingsList.list != null)
					{
						ResearchSettings researchSettings = researchSettingsList.list.FirstOrDefault((ResearchSettings x) => x != null && x.techName == name);
						if (researchSettings != null)
						{
							return researchSettings;
						}
					}
				}
			}
		}
		if (d.MenuAfter != 0)
		{
			ResearchSettingsList[] lists = _lists;
			foreach (ResearchSettingsList researchSettingsList2 in lists)
			{
				if (researchSettingsList2 == null || researchSettingsList2.list == null)
				{
					continue;
				}
				ResearchSettings researchSettings2 = researchSettingsList2.list.FirstOrDefault((ResearchSettings x) => x != null && x.unlockedParts != null && x.unlockedParts.Any((PartSettings p) => p != null && p.id == d.MenuAfter) && !x.techName.StartsWith("Spare Parts"));
				if (researchSettings2 != null)
				{
					return researchSettings2;
				}
			}
		}
		return null;
	}

	public static void PlaceAll()
	{
		PlaceResearch();
		if (_menus == null || _menus.Length == 0 || _menus.Any((BuildMenu m) => m == null))
		{
			_menus = Resources.FindObjectsOfTypeAll<BuildMenu>();
		}
		BuildMenu[] menus = _menus;
		for (int num = 0; num < menus.Length; num++)
		{
			PlaceInMenu(menus[num]);
		}
	}

	public static void PlaceResearch()
	{
		if (_lists == null || _lists.Length == 0)
		{
			_lists = Resources.FindObjectsOfTypeAll<ResearchSettingsList>();
		}
		foreach (PartDef d in Defs)
		{
			if (d.Settings == null)
			{
				continue;
			}
			ResearchSettings researchSettings = ResearchFor(d);
			if (researchSettings == null)
			{
				continue;
			}
			ResearchSettingsList[] lists = _lists;
			foreach (ResearchSettingsList researchSettingsList in lists)
			{
				if (researchSettingsList == null || researchSettingsList.list == null)
				{
					continue;
				}
				foreach (ResearchSettings item in researchSettingsList.list)
				{
					if (item != null && item != researchSettings && item.unlockedParts != null && item.unlockedParts.Contains(d.Settings))
					{
						item.unlockedParts = item.unlockedParts.Where((PartSettings p) => p != d.Settings).ToArray();
					}
				}
			}
			if (researchSettings.unlockedParts == null)
			{
				researchSettings.unlockedParts = new PartSettings[0];
			}
			if (!researchSettings.unlockedParts.Contains(d.Settings))
			{
				researchSettings.unlockedParts = researchSettings.unlockedParts.Concat(new PartSettings[1] { d.Settings }).ToArray();
			}
		}
	}

	private static void PlaceInMenu(BuildMenu menu)
	{
		BuildMenuTabConfig[] array = ((menu != null) ? (Refl.Get(menu, "tabsConfig") as BuildMenuTabConfig[]) : null);
		if (array == null)
		{
			return;
		}
		foreach (PartDef d in Defs)
		{
			if (d.MenuAfter == 0 && d.MenuTab != null && d.Settings != null)
			{
				BuildMenuTabConfig buildMenuTabConfig = array.FirstOrDefault((BuildMenuTabConfig t) => t != null && t.name == d.MenuTab);
				if (buildMenuTabConfig == null)
				{
					buildMenuTabConfig = new BuildMenuTabConfig
					{
						name = d.MenuTab,
						rows = new BuildMenuTabConfig.BuildMenuRow[0]
					};
					buildMenuTabConfig.icon = ((array.Length != 0 && array[^1] != null) ? array[^1].icon : null);
					array = array.Concat(new BuildMenuTabConfig[1] { buildMenuTabConfig }).ToArray();
					Refl.Set(menu, "tabsConfig", array);
				}
				if (buildMenuTabConfig.rows == null)
				{
					buildMenuTabConfig.rows = new BuildMenuTabConfig.BuildMenuRow[0];
				}
				BuildMenuTabConfig[] array2 = array;
				foreach (BuildMenuTabConfig buildMenuTabConfig2 in array2)
				{
					if (buildMenuTabConfig2 == buildMenuTabConfig || buildMenuTabConfig2 == null || buildMenuTabConfig2.rows == null)
					{
						continue;
					}
					BuildMenuTabConfig.BuildMenuRow[] rows = buildMenuTabConfig2.rows;
					foreach (BuildMenuTabConfig.BuildMenuRow buildMenuRow in rows)
					{
						if (buildMenuRow.parts.Contains(d.Settings))
						{
							buildMenuRow.parts = buildMenuRow.parts.Where((PartSettings p) => p != d.Settings).ToArray();
						}
					}
				}
				if (!buildMenuTabConfig.rows.Any((BuildMenuTabConfig.BuildMenuRow r) => r.parts.Contains(d.Settings)))
				{
					BuildMenuTabConfig.BuildMenuRow buildMenuRow2 = ((buildMenuTabConfig.rows.Length != 0) ? buildMenuTabConfig.rows[buildMenuTabConfig.rows.Length - 1] : null);
					if (buildMenuRow2 == null || buildMenuRow2.parts.Length >= 8)
					{
						buildMenuRow2 = new BuildMenuTabConfig.BuildMenuRow
						{
							parts = new PartSettings[0]
						};
						buildMenuTabConfig.rows = buildMenuTabConfig.rows.Concat(new BuildMenuTabConfig.BuildMenuRow[1] { buildMenuRow2 }).ToArray();
					}
					buildMenuRow2.parts = buildMenuRow2.parts.Concat(new PartSettings[1] { d.Settings }).ToArray();
				}
			}
			else
			{
				if (d.MenuAfter == 0 || d.Settings == null)
				{
					continue;
				}
				BuildMenuTabConfig.BuildMenuRow buildMenuRow3 = null;
				BuildMenuTabConfig[] array2 = array;
				for (int num = 0; num < array2.Length; num++)
				{
					BuildMenuTabConfig.BuildMenuRow[] rows = array2[num].rows;
					foreach (BuildMenuTabConfig.BuildMenuRow buildMenuRow4 in rows)
					{
						if (buildMenuRow3 == null && buildMenuRow4.parts.Any((PartSettings p) => p != null && p.id == d.MenuAfter && p != d.Settings))
						{
							buildMenuRow3 = buildMenuRow4;
						}
					}
				}
				if (buildMenuRow3 == null)
				{
					Log.Once("menu-" + d.Id, "no build menu row has part " + d.MenuAfter + " - " + d.Label + " is not listed.");
					continue;
				}
				array2 = array;
				for (int num = 0; num < array2.Length; num++)
				{
					BuildMenuTabConfig.BuildMenuRow[] rows = array2[num].rows;
					foreach (BuildMenuTabConfig.BuildMenuRow buildMenuRow5 in rows)
					{
						if (buildMenuRow5 != buildMenuRow3 && buildMenuRow5.parts.Contains(d.Settings))
						{
							buildMenuRow5.parts = buildMenuRow5.parts.Where((PartSettings p) => p != d.Settings).ToArray();
						}
					}
				}
				if (!buildMenuRow3.parts.Contains(d.Settings))
				{
					List<PartSettings> list = new List<PartSettings>(buildMenuRow3.parts);
					list.Insert(list.FindIndex((PartSettings p) => p != null && p.id == d.MenuAfter) + 1, d.Settings);
					buildMenuRow3.parts = list.ToArray();
				}
			}
		}
	}

	public static bool IsUnlocked(PartSettings s)
	{
		try
		{
			IResearchProvider researchProvider = Svc.Get<IResearchProvider>();
			return researchProvider == null || s == null || researchProvider.IsPartUnlocked(s);
		}
		catch
		{
			return true;
		}
	}

	public static LocalizedString Label(string text)
	{
		foreach (KeyValuePair<LocalizedString, string> label in _labels)
		{
			if (label.Value == text)
			{
				return label.Key;
			}
		}
		LocalizedString localizedString = new LocalizedString();
		_labels[localizedString] = text;
		return localizedString;
	}

	private static void TooltipPostfix(object __instance, LocalizedString localizedString)
	{
		if (localizedString == null || !_labels.TryGetValue(localizedString, out var value))
		{
			return;
		}
		try
		{
			Transform transform = Refl.Get(Refl.Get(__instance, "_instantiatedCanvas"), "tipsWrapper") as Transform;
			if (!(transform == null) && transform.childCount != 0)
			{
				Transform child = transform.GetChild(transform.childCount - 1);
				LocalizeStringEvent componentInChildren = child.GetComponentInChildren<LocalizeStringEvent>();
				if (componentInChildren != null)
				{
					componentInChildren.enabled = false;
				}
				TMP_Text tMP_Text = ((componentInChildren != null) ? componentInChildren.GetComponent<TMP_Text>() : child.GetComponentInChildren<TMP_Text>());
				if (tMP_Text != null)
				{
					tMP_Text.text = value;
				}
			}
		}
		catch (Exception ex)
		{
			Log.Once("tooltip", "tooltip label: " + ex.Message);
		}
	}

	public static PartInteractionConfig Interact(string label)
	{
		return new PartInteractionConfig
		{
			type = InteractionType.Interact,
			localizedLabel = Label(label)
		};
	}

	public static PartInteractionConfig PickUp()
	{
		if (_pickUp.HasValue)
		{
			return _pickUp.Value;
		}
		PartSettings[] array = Resources.FindObjectsOfTypeAll<PartSettings>();
		foreach (PartSettings partSettings in array)
		{
			if (partSettings == null || partSettings.part == null)
			{
				continue;
			}
			PartInteraction[] componentsInChildren = partSettings.part.GetComponentsInChildren<PartInteraction>(includeInactive: true);
			foreach (PartInteraction partInteraction in componentsInChildren)
			{
				if (partInteraction.GetType().Assembly != typeof(PartInteraction).Assembly || partInteraction.Interactions == null)
				{
					continue;
				}
				foreach (PartInteractionConfig interaction in partInteraction.Interactions)
				{
					if (interaction.type == InteractionType.PickUp)
					{
						_pickUp = interaction;
						return interaction;
					}
				}
			}
		}
		return new PartInteractionConfig
		{
			type = InteractionType.PickUp,
			localizedLabel = Label("Pick up")
		};
	}

	public static TMP_FontAsset Font()
	{
		if (_font != null)
		{
			return _font;
		}
		TMP_FontAsset[] source = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
		_font = source.FirstOrDefault((TMP_FontAsset f) => f.name.Contains("Anta")) ?? source.FirstOrDefault((TMP_FontAsset f) => f.name.Contains("Mulish")) ?? source.FirstOrDefault();
		return _font;
	}

	public static TextMeshPro Text(Transform parent, string name, Vector3 localPos, Quaternion localRot, float size, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.transform.localPosition = localPos;
		gameObject.transform.localRotation = localRot;
		TextMeshPro textMeshPro = gameObject.AddComponent<TextMeshPro>();
		TMP_FontAsset tMP_FontAsset = Font();
		if (tMP_FontAsset != null)
		{
			textMeshPro.font = tMP_FontAsset;
		}
		textMeshPro.fontSize = size;
		textMeshPro.color = color;
		textMeshPro.alignment = align;
		textMeshPro.enableWordWrapping = true;
		textMeshPro.text = "";
		return textMeshPro;
	}
}
