using UnityEngine;

namespace SDMod.Common;

public static class Palette
{
	public static readonly Vector2 Gray = P(1);

	public static readonly Vector2 Dark = P(2);

	public static readonly Vector2 Light = P(3);

	public static readonly Vector2 Red = P(4);

	public static readonly Vector2 Yellow = P(5);

	public static readonly Vector2 Green = P(6);

	public static readonly Vector2 Blue = P(7);

	public static readonly Vector2 Beige = P(8);

	public static readonly Vector2 Brown = P(9);

	public static readonly Vector2 Orange = P(10);

	private static Vector2 P(int texel)
	{
		return new Vector2(((float)texel + 0.5f) / 32f, 1f / 64f);
	}
}
