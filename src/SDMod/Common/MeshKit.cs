using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SDMod.Common;

public class MeshKit
{
	public const int CellPlain = 0;

	public const int CellPlainAlt = 1;

	public const int CellPanel = 2;

	public const int CellRivet = 3;

	public const int CellHatch = 4;

	public const int CellHatchDense = 5;

	public const int CellHatchPanel = 6;

	public const int CellDark = 7;

	public const int CellSoft = 8;

	public const int CellSoftHatch = 9;

	public const int CellSoftDark = 10;

	public const int CellSoftLight = 11;

	public const int CellFillWhite = 12;

	public const int CellFillMid = 13;

	public const int CellFillDark = 14;

	public const int CellFillBlack = 15;

	private readonly List<Vector3> _v = new List<Vector3>();

	private readonly List<Vector3> _n = new List<Vector3>();

	private readonly List<Vector2> _uv = new List<Vector2>();

	private readonly List<Vector2> _uv2 = new List<Vector2>();

	private readonly List<int> _t = new List<int>();

	public Matrix4x4 M = Matrix4x4.identity;

	public Vector2 Pal = Palette.Light;

	public int VertexCount => _v.Count;

	public static Rect Cell(int cell)
	{
		int num = cell % 4;
		int num2 = cell / 4;
		return new Rect((float)num * 0.25f + 0.004f, 1f - (float)(num2 + 1) * 0.25f + 0.004f, 0.242f, 0.242f);
	}

	public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell, Vector2? uvScale = null)
	{
		a = M.MultiplyPoint3x4(a);
		b = M.MultiplyPoint3x4(b);
		c = M.MultiplyPoint3x4(c);
		d = M.MultiplyPoint3x4(d);
		Vector3 normalized = Vector3.Cross(b - a, d - a).normalized;
		if (normalized == Vector3.zero)
		{
			normalized = Vector3.Cross(c - b, a - b).normalized;
		}
		Rect rect = Cell(cell);
		int count = _v.Count;
		_v.Add(a);
		_v.Add(b);
		_v.Add(c);
		_v.Add(d);
		for (int i = 0; i < 4; i++)
		{
			_n.Add(normalized);
			_uv2.Add(Pal);
		}
		_uv.Add(new Vector2(rect.xMin, rect.yMin));
		_uv.Add(new Vector2(rect.xMax, rect.yMin));
		_uv.Add(new Vector2(rect.xMax, rect.yMax));
		_uv.Add(new Vector2(rect.xMin, rect.yMax));
		_t.Add(count);
		_t.Add(count + 1);
		_t.Add(count + 2);
		_t.Add(count);
		_t.Add(count + 2);
		_t.Add(count + 3);
	}

	public void Tri(Vector3 a, Vector3 b, Vector3 c, int cell)
	{
		a = M.MultiplyPoint3x4(a);
		b = M.MultiplyPoint3x4(b);
		c = M.MultiplyPoint3x4(c);
		Vector3 vector = Vector3.Cross(b - a, c - a);
		if (!(vector.sqrMagnitude < 1E-16f))
		{
			Vector3 normalized = vector.normalized;
			Rect rect = Cell(cell);
			int count = _v.Count;
			_v.Add(a);
			_v.Add(b);
			_v.Add(c);
			for (int i = 0; i < 3; i++)
			{
				_n.Add(normalized);
				_uv2.Add(Pal);
			}
			_uv.Add(new Vector2(rect.xMin, rect.yMin));
			_uv.Add(new Vector2(rect.xMax, rect.yMin));
			_uv.Add(new Vector2(rect.center.x, rect.yMax));
			_t.Add(count);
			_t.Add(count + 1);
			_t.Add(count + 2);
		}
	}

	public void Box(Vector3 center, Vector3 size, params int[] cells)
	{
		Vector3 vector = size * 0.5f;
		int cell = CellAt(cells, 0, 0);
		int cell2 = CellAt(cells, 1, 4);
		int cell3 = CellAt(cells, 2, 0);
		int cell4 = CellAt(cells, 3, 4);
		int cell5 = CellAt(cells, 4, 0);
		int cell6 = CellAt(cells, 5, 1);
		Vector3 vector2 = center + new Vector3(0f - vector.x, 0f - vector.y, 0f - vector.z);
		Vector3 vector3 = center + new Vector3(vector.x, 0f - vector.y, 0f - vector.z);
		Vector3 vector4 = center + new Vector3(0f - vector.x, vector.y, 0f - vector.z);
		Vector3 vector5 = center + new Vector3(vector.x, vector.y, 0f - vector.z);
		Vector3 vector6 = center + new Vector3(0f - vector.x, 0f - vector.y, vector.z);
		Vector3 vector7 = center + new Vector3(vector.x, 0f - vector.y, vector.z);
		Vector3 vector8 = center + new Vector3(0f - vector.x, vector.y, vector.z);
		Vector3 vector9 = center + new Vector3(vector.x, vector.y, vector.z);
		Quad(vector4, vector8, vector9, vector5, cell);
		Quad(vector2, vector3, vector7, vector6, cell2);
		Quad(vector3, vector5, vector9, vector7, cell3);
		Quad(vector6, vector8, vector4, vector2, cell4);
		Quad(vector7, vector9, vector8, vector6, cell5);
		Quad(vector2, vector4, vector5, vector3, cell6);
	}

	public void BevelBox(Vector3 center, Vector3 size, float bevel, int faceCell = 0, int bevelCell = 13, int bottomCell = 4)
	{
		Vector3 vector = size * 0.5f;
		float num = Mathf.Min(bevel, Mathf.Min(vector.x, Mathf.Min(vector.y, vector.z)) * 0.95f);
		Vector3 vector2 = vector - new Vector3(num, num, num);
		Quad(center + new Vector3(0f - vector2.x, vector.y, 0f - vector2.z), center + new Vector3(0f - vector2.x, vector.y, vector2.z), center + new Vector3(vector2.x, vector.y, vector2.z), center + new Vector3(vector2.x, vector.y, 0f - vector2.z), faceCell);
		Quad(center + new Vector3(0f - vector2.x, 0f - vector.y, 0f - vector2.z), center + new Vector3(vector2.x, 0f - vector.y, 0f - vector2.z), center + new Vector3(vector2.x, 0f - vector.y, vector2.z), center + new Vector3(0f - vector2.x, 0f - vector.y, vector2.z), bottomCell);
		Quad(center + new Vector3(vector.x, 0f - vector2.y, 0f - vector2.z), center + new Vector3(vector.x, vector2.y, 0f - vector2.z), center + new Vector3(vector.x, vector2.y, vector2.z), center + new Vector3(vector.x, 0f - vector2.y, vector2.z), faceCell);
		Quad(center + new Vector3(0f - vector.x, 0f - vector2.y, vector2.z), center + new Vector3(0f - vector.x, vector2.y, vector2.z), center + new Vector3(0f - vector.x, vector2.y, 0f - vector2.z), center + new Vector3(0f - vector.x, 0f - vector2.y, 0f - vector2.z), 4);
		Quad(center + new Vector3(vector2.x, 0f - vector2.y, vector.z), center + new Vector3(vector2.x, vector2.y, vector.z), center + new Vector3(0f - vector2.x, vector2.y, vector.z), center + new Vector3(0f - vector2.x, 0f - vector2.y, vector.z), faceCell);
		Quad(center + new Vector3(0f - vector2.x, 0f - vector2.y, 0f - vector.z), center + new Vector3(0f - vector2.x, vector2.y, 0f - vector.z), center + new Vector3(vector2.x, vector2.y, 0f - vector.z), center + new Vector3(vector2.x, 0f - vector2.y, 0f - vector.z), faceCell);
		for (int i = -1; i <= 1; i += 2)
		{
			for (int j = -1; j <= 1; j += 2)
			{
				Vector3 a = center + new Vector3((float)i * vector2.x, (float)j * vector.y, 0f - vector2.z);
				Vector3 vector3 = center + new Vector3((float)i * vector2.x, (float)j * vector.y, vector2.z);
				Vector3 c = center + new Vector3((float)i * vector.x, (float)j * vector2.y, vector2.z);
				Vector3 vector4 = center + new Vector3((float)i * vector.x, (float)j * vector2.y, 0f - vector2.z);
				if (i * j > 0)
				{
					Quad(a, vector3, c, vector4, bevelCell);
				}
				else
				{
					Quad(a, vector4, c, vector3, bevelCell);
				}
			}
		}
		for (int k = -1; k <= 1; k += 2)
		{
			for (int l = -1; l <= 1; l += 2)
			{
				Vector3 a2 = center + new Vector3((float)k * vector2.x, 0f - vector2.y, (float)l * vector.z);
				Vector3 vector5 = center + new Vector3((float)k * vector2.x, vector2.y, (float)l * vector.z);
				Vector3 c2 = center + new Vector3((float)k * vector.x, vector2.y, (float)l * vector2.z);
				Vector3 vector6 = center + new Vector3((float)k * vector.x, 0f - vector2.y, (float)l * vector2.z);
				if (k * l < 0)
				{
					Quad(a2, vector5, c2, vector6, bevelCell);
				}
				else
				{
					Quad(a2, vector6, c2, vector5, bevelCell);
				}
			}
		}
		for (int m = -1; m <= 1; m += 2)
		{
			for (int n = -1; n <= 1; n += 2)
			{
				Vector3 a3 = center + new Vector3(0f - vector2.x, (float)m * vector2.y, (float)n * vector.z);
				Vector3 vector7 = center + new Vector3(vector2.x, (float)m * vector2.y, (float)n * vector.z);
				Vector3 c3 = center + new Vector3(vector2.x, (float)m * vector.y, (float)n * vector2.z);
				Vector3 vector8 = center + new Vector3(0f - vector2.x, (float)m * vector.y, (float)n * vector2.z);
				if (m * n > 0)
				{
					Quad(a3, vector7, c3, vector8, bevelCell);
				}
				else
				{
					Quad(a3, vector8, c3, vector7, bevelCell);
				}
			}
		}
		for (int num2 = -1; num2 <= 1; num2 += 2)
		{
			for (int num3 = -1; num3 <= 1; num3 += 2)
			{
				for (int num4 = -1; num4 <= 1; num4 += 2)
				{
					Vector3 a4 = center + new Vector3((float)num2 * vector.x, (float)num3 * vector2.y, (float)num4 * vector2.z);
					Vector3 vector9 = center + new Vector3((float)num2 * vector2.x, (float)num3 * vector.y, (float)num4 * vector2.z);
					Vector3 vector10 = center + new Vector3((float)num2 * vector2.x, (float)num3 * vector2.y, (float)num4 * vector.z);
					if (num2 * num3 * num4 > 0)
					{
						Tri(a4, vector9, vector10, bevelCell);
					}
					else
					{
						Tri(a4, vector10, vector9, bevelCell);
					}
				}
			}
		}
	}

	public void Lathe(Vector3 center, IList<Vector2> profile, int segments, int cell = 8, bool capBottom = true, bool capTop = true, float phase = 0f)
	{
		Cell(cell);
		for (int i = 0; i < segments; i++)
		{
			float f = phase + (float)i * MathF.PI * 2f / (float)segments;
			float f2 = phase + (float)(i + 1) * MathF.PI * 2f / (float)segments;
			Vector3 vector = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f));
			Vector3 vector2 = new Vector3(Mathf.Cos(f2), 0f, Mathf.Sin(f2));
			for (int j = 0; j < profile.Count - 1; j++)
			{
				Vector2 vector3 = profile[j];
				Vector2 vector4 = profile[j + 1];
				Vector3 a = center + vector * vector3.x + Vector3.up * vector3.y;
				Vector3 vector5 = center + vector2 * vector3.x + Vector3.up * vector3.y;
				Vector3 c = center + vector2 * vector4.x + Vector3.up * vector4.y;
				Vector3 b = center + vector * vector4.x + Vector3.up * vector4.y;
				if (vector3.x < 1E-05f)
				{
					Tri(vector5, b, c, cell);
				}
				else if (vector4.x < 1E-05f)
				{
					Tri(a, b, vector5, cell);
				}
				else
				{
					QuadUV(a, b, c, vector5, cell, (float)i / (float)segments, (float)(i + 1) / (float)segments, (float)j / (float)(profile.Count - 1), (float)(j + 1) / (float)(profile.Count - 1));
				}
			}
			if (capBottom && profile[0].x > 1E-05f)
			{
				Vector3 a2 = center + Vector3.up * profile[0].y;
				Tri(a2, center + vector * profile[0].x + Vector3.up * profile[0].y, center + vector2 * profile[0].x + Vector3.up * profile[0].y, 4);
			}
			Vector2 vector6 = profile[profile.Count - 1];
			if (capTop && vector6.x > 1E-05f)
			{
				Vector3 a3 = center + Vector3.up * vector6.y;
				Tri(a3, center + vector2 * vector6.x + Vector3.up * vector6.y, center + vector * vector6.x + Vector3.up * vector6.y, 11);
			}
		}
	}

	private void QuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cell, float u0, float u1, float v0, float v1)
	{
		a = M.MultiplyPoint3x4(a);
		b = M.MultiplyPoint3x4(b);
		c = M.MultiplyPoint3x4(c);
		d = M.MultiplyPoint3x4(d);
		Vector3 normalized = Vector3.Cross(b - a, d - a).normalized;
		if (normalized == Vector3.zero)
		{
			normalized = Vector3.Cross(c - b, a - b).normalized;
		}
		Rect rect = Cell(cell);
		int count = _v.Count;
		_v.Add(a);
		_v.Add(b);
		_v.Add(c);
		_v.Add(d);
		for (int i = 0; i < 4; i++)
		{
			_n.Add(normalized);
			_uv2.Add(Pal);
		}
		_uv.Add(new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, u0), Mathf.Lerp(rect.yMin, rect.yMax, v0)));
		_uv.Add(new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, u0), Mathf.Lerp(rect.yMin, rect.yMax, v1)));
		_uv.Add(new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, u1), Mathf.Lerp(rect.yMin, rect.yMax, v1)));
		_uv.Add(new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, u1), Mathf.Lerp(rect.yMin, rect.yMax, v0)));
		_t.Add(count);
		_t.Add(count + 1);
		_t.Add(count + 2);
		_t.Add(count);
		_t.Add(count + 2);
		_t.Add(count + 3);
	}

	public void Extrude(IList<Vector2> outline, float z0, float z1, int capCell = 0, int sideCell = 13, int backCell = 4)
	{
		Vector2 zero = Vector2.zero;
		foreach (Vector2 item in outline)
		{
			zero += item;
		}
		zero /= (float)outline.Count;
		int count = outline.Count;
		for (int i = 0; i < count; i++)
		{
			Vector2 vector = outline[i];
			Vector2 vector2 = outline[(i + 1) % count];
			TriUVPlanar(new Vector3(zero.x, zero.y, z1), new Vector3(vector.x, vector.y, z1), new Vector3(vector2.x, vector2.y, z1), capCell, outline);
			TriUVPlanar(new Vector3(zero.x, zero.y, z0), new Vector3(vector2.x, vector2.y, z0), new Vector3(vector.x, vector.y, z0), backCell, outline);
			Quad(new Vector3(vector.x, vector.y, z0), new Vector3(vector2.x, vector2.y, z0), new Vector3(vector2.x, vector2.y, z1), new Vector3(vector.x, vector.y, z1), sideCell);
		}
	}

	private void TriUVPlanar(Vector3 a, Vector3 b, Vector3 c, int cell, IList<Vector2> outline)
	{
		Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
		Vector2 max = new Vector2(float.MinValue, float.MinValue);
		foreach (Vector2 item in outline)
		{
			min = Vector2.Min(min, item);
			max = Vector2.Max(max, item);
		}
		Rect r = Cell(cell);
		Func<Vector3, Vector2> func = (Vector3 p) => new Vector2(Mathf.Lerp(r.xMin, r.xMax, Mathf.InverseLerp(min.x, max.x, p.x)), Mathf.Lerp(r.yMin, r.yMax, Mathf.InverseLerp(min.y, max.y, p.y)));
		Vector3 vector = M.MultiplyPoint3x4(a);
		Vector3 vector2 = M.MultiplyPoint3x4(b);
		Vector3 vector3 = M.MultiplyPoint3x4(c);
		Vector3 normalized = Vector3.Cross(vector2 - vector, vector3 - vector).normalized;
		int count = _v.Count;
		_v.Add(vector);
		_v.Add(vector2);
		_v.Add(vector3);
		for (int num = 0; num < 3; num++)
		{
			_n.Add(normalized);
			_uv2.Add(Pal);
		}
		_uv.Add(func(a));
		_uv.Add(func(b));
		_uv.Add(func(c));
		_t.Add(count);
		_t.Add(count + 1);
		_t.Add(count + 2);
	}

	public static List<Vector2> RoundedTopSlab(float width, float height, float archSegments = 8f)
	{
		List<Vector2> list = new List<Vector2>();
		float num = width * 0.5f;
		float num2 = Mathf.Max(0f, height - num);
		list.Add(new Vector2(0f - num, 0f));
		list.Add(new Vector2(num, 0f));
		list.Add(new Vector2(num, num2));
		for (int i = 1; (float)i < archSegments; i++)
		{
			float f = MathF.PI * (float)i / archSegments;
			list.Add(new Vector2(Mathf.Cos(f) * num, num2 + Mathf.Sin(f) * num));
		}
		list.Add(new Vector2(0f - num, num2));
		return list;
	}

	public Mesh ToMesh(string name)
	{
		Mesh mesh = new Mesh();
		mesh.name = name;
		if (_v.Count > 65000)
		{
			mesh.indexFormat = IndexFormat.UInt32;
		}
		mesh.SetVertices(_v);
		for (int i = 0; i < _n.Count; i++)
		{
			if (_n[i].sqrMagnitude < 1E-12f || float.IsNaN(_n[i].x))
			{
				_n[i] = Vector3.up;
			}
		}
		mesh.SetNormals(_n);
		mesh.SetUVs(0, _uv);
		mesh.SetUVs(1, _uv2);
		mesh.SetTriangles(_t, 0);
		mesh.RecalculateBounds();
		mesh.RecalculateTangents();
		mesh.UploadMeshData(markNoLongerReadable: false);
		return mesh;
	}

	public GameObject ToObject(string name, Transform parent, Material mat, int layer = 0)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.layer = layer;
		gameObject.transform.SetParent(parent, worldPositionStays: false);
		gameObject.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
		gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
		return gameObject;
	}

	private static int CellAt(int[] cells, int i, int dflt)
	{
		if (cells == null || cells.Length == 0)
		{
			return dflt;
		}
		if (cells.Length == 1)
		{
			return cells[0];
		}
		if (i >= cells.Length)
		{
			return dflt;
		}
		return cells[i];
	}
}
