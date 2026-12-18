using System;
using System.Collections.Generic;
using Ships.Interface.Model;
using Ships.Interface.Settings;
using Ships.Parts.Common;
using UnityEngine;

namespace SDMod.Common;

public class PartDef
{
	public ushort Id;

	public string AssetName;

	public string Label;

	public string Description = "";

	public string StateClass;

	public SnappingStyle Snap = SnappingStyle.PreciseOnFloor;

	public float Mass = 10f;

	public Vector3 Size = Vector3.one;

	public List<KeyValuePair<uint, int>> Cost = new List<KeyValuePair<uint, int>>();

	public Vector3 BoundsCenter = new Vector3(0f, 0.5f, 0f);

	public Vector3 BoundsSize = Vector3.one;

	public Type VisualType = typeof(DefaultShipPartVisuals);

	public Action<Transform> BuildVisual;

	public Type InteractionType;

	public Vector3 InteractCenter = new Vector3(0f, 0.5f, 0f);

	public Vector3 InteractSize = Vector3.one;

	public Action<GameObject> PostBuild;

	public ushort MenuAfter;

	public string[] Research;

	public string MenuTab;

	public PartSettings Settings;

	public GameObject Prefab;
}
