using System;
using System.Collections.Generic;
using UnityEngine;

namespace SDMod.Common;

public static class Looks
{
	private static Texture2D _atlas;

	private static Material _base;

	private static readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();

	public static Material Get(string key, Color tint, float roughness = 1f, float metalness = 0f, Color? emission = null)
	{
		if (_cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		Material material = BaseMaterial();
		if (material != null)
		{
			value = new Material(material);
			value.name = "SDMod_" + key;
			value.DisableKeyword("SHIP_COLOR_PALETTE");
			if (value.HasProperty("_Albedo"))
			{
				value.SetTexture("_Albedo", Atlas());
			}
			if (value.HasProperty("_Color"))
			{
				value.SetColor("_Color", tint);
			}
			if (value.HasProperty("_Roughness"))
			{
				value.SetFloat("_Roughness", roughness);
			}
			if (value.HasProperty("_Metalness"))
			{
				value.SetFloat("_Metalness", metalness);
			}
			if (emission.HasValue && value.HasProperty("_EmissionColor"))
			{
				value.EnableKeyword("_EMISSION");
				value.SetColor("_EmissionColor", emission.Value);
			}
		}
		else
		{
			value = new Material(Shader.Find("Universal Render Pipeline/Lit"));
			value.name = "SDMod_" + key + "_fallback";
			value.SetTexture("_BaseMap", Atlas());
			value.SetColor("_BaseColor", tint);
		}
		value.hideFlags = HideFlags.DontUnloadUnusedAsset;
		_cache[key] = value;
		return value;
	}

	public static Material BaseMaterial()
	{
		if (_base != null)
		{
			return _base;
		}
		Material[] array = Resources.FindObjectsOfTypeAll<Material>();
		foreach (Material material in array)
		{
			if (!(material == null) && !(material.shader == null) && !(material.shader.name != "Custom/PlanetObject") && !material.IsKeywordEnabled("SHIP_COLOR_PALETTE") && !material.IsKeywordEnabled("_EMISSION") && material.HasProperty("_Albedo"))
			{
				_base = material;
				if (material.name == "StorageChest" || material.name == "Beacon")
				{
					break;
				}
			}
		}
		return _base;
	}

	public static Texture2D Atlas()
	{
		if (_atlas != null)
		{
			return _atlas;
		}
		Color32[] array = new Color32[1048576];
		System.Random random = new System.Random(1234);
		for (int i = 0; i < 16; i++)
		{
			int num = i % 4;
			int num2 = i / 4;
			int num3 = num * 256;
			int num4 = 1024 - (num2 + 1) * 256;
			bool flag = num2 <= 1;
			bool flag2 = false;
			bool flag3 = false;
			bool flag4 = false;
			bool flag5 = false;
			float num5;
			switch (i)
			{
			case 0:
				num5 = 0.86f;
				break;
			case 1:
				num5 = 0.8f;
				break;
			case 2:
				num5 = 0.84f;
				flag4 = true;
				break;
			case 3:
				num5 = 0.84f;
				flag5 = true;
				break;
			case 4:
				num5 = 0.74f;
				flag2 = true;
				break;
			case 5:
				num5 = 0.66f;
				flag2 = true;
				flag3 = true;
				break;
			case 6:
				num5 = 0.74f;
				flag2 = true;
				flag4 = true;
				break;
			case 7:
				num5 = 0.42f;
				flag2 = true;
				break;
			case 8:
				num5 = 0.86f;
				break;
			case 9:
				num5 = 0.72f;
				flag2 = true;
				break;
			case 10:
				num5 = 0.45f;
				break;
			case 11:
				num5 = 0.95f;
				break;
			case 12:
				num5 = 0.97f;
				break;
			case 13:
				num5 = 0.72f;
				break;
			case 14:
				num5 = 0.35f;
				break;
			default:
				num5 = 0.04f;
				break;
			}
			float num6 = (float)random.NextDouble() * 10f;
			float num7 = (float)random.NextDouble() * 10f;
			for (int j = 0; j < 256; j++)
			{
				for (int k = 0; k < 256; k++)
				{
					float num8 = (float)k / 256f;
					float num9 = (float)j / 256f;
					float num10 = num5;
					if (i < 12)
					{
						num10 += (Mathf.PerlinNoise(num6 + num8 * 3f, num7 + num9 * 3f) - 0.5f) * 0.07f + (num9 - 0.5f) * 0.04f;
					}
					if (flag2)
					{
						float num11 = (flag3 ? 9f : 13f);
						float num12 = (float)(k + j) % num11;
						float num13 = Mathf.Clamp01(1.2f - num9 * 1.1f + num8 * 0.3f);
						if (num12 < 2.2f && num13 > 0.35f && Mathf.PerlinNoise(num7 + (float)k * 0.05f, num6 + (float)j * 0.05f) > 0.3f)
						{
							num10 = Mathf.Min(num10, 0.18f);
						}
					}
					if (flag4)
					{
						int num14 = 42;
						if (((Mathf.Abs(k - num14) < 2 || Mathf.Abs(k - (256 - num14)) < 2) && j > num14 && j < 256 - num14) || ((Mathf.Abs(j - num14) < 2 || Mathf.Abs(j - (256 - num14)) < 2) && k > num14 && k < 256 - num14))
						{
							num10 = 0.12f;
						}
					}
					if (flag5)
					{
						int num15 = 36;
						int[] array2 = new int[2]
						{
							num15,
							256 - num15
						};
						foreach (int num16 in array2)
						{
							int[] array3 = new int[2]
							{
								num15,
								256 - num15
							};
							foreach (int num17 in array3)
							{
								float num18 = Mathf.Sqrt((k - num16) * (k - num16) + (j - num17) * (j - num17));
								if (num18 < 9f)
								{
									num10 = ((num18 > 6f) ? 0.1f : 0.93f);
								}
							}
						}
					}
					if (flag)
					{
						float num19 = Mathf.PerlinNoise(num6 + (float)(k + j) * 0.02f, num7) * 3f;
						float num20 = 5f + num19;
						float num21 = 5f + num19;
						float num22 = 5f + num19;
						float num23 = 8f + num19;
						if ((float)k < num20 || (float)k > 255f - num21 || (float)j < num23 || (float)j > 255f - num22)
						{
							num10 = 0.03f;
						}
					}
					byte b = (byte)(Mathf.Clamp01(num10) * 255f);
					array[(num4 + j) * 1024 + num3 + k] = new Color32(b, b, b, byte.MaxValue);
				}
			}
		}
		_atlas = new Texture2D(1024, 1024, TextureFormat.RGBA32, mipChain: true);
		_atlas.name = "SDMod_InkAtlas";
		_atlas.SetPixels32(array);
		_atlas.wrapMode = TextureWrapMode.Clamp;
		_atlas.filterMode = FilterMode.Trilinear;
		_atlas.anisoLevel = 4;
		_atlas.Apply(updateMipmaps: true, makeNoLongerReadable: false);
		_atlas.hideFlags = HideFlags.DontUnloadUnusedAsset;
		return _atlas;
	}

	public static Texture2D Paint(string name, int w, int h, Func<int, int, Color> fn)
	{
		Texture2D texture2D = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true);
		texture2D.name = name;
		Color[] array = new Color[w * h];
		for (int i = 0; i < h; i++)
		{
			for (int j = 0; j < w; j++)
			{
				array[i * w + j] = fn(j, i);
			}
		}
		texture2D.SetPixels(array);
		texture2D.wrapMode = TextureWrapMode.Clamp;
		texture2D.filterMode = FilterMode.Trilinear;
		texture2D.Apply(updateMipmaps: true, makeNoLongerReadable: false);
		texture2D.hideFlags = HideFlags.DontUnloadUnusedAsset;
		return texture2D;
	}

	public static Material WithTexture(string key, Texture2D tex, Color tint, float roughness = 1f)
	{
		if (_cache.TryGetValue(key, out var value) && value != null)
		{
			return value;
		}
		value = new Material(Get("base-" + key, tint, roughness));
		value.name = "SDMod_" + key;
		if (value.HasProperty("_Albedo"))
		{
			value.SetTexture("_Albedo", tex);
		}
		if (value.HasProperty("_BaseMap"))
		{
			value.SetTexture("_BaseMap", tex);
		}
		value.hideFlags = HideFlags.DontUnloadUnusedAsset;
		_cache[key] = value;
		return value;
	}
}
