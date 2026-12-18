using System;
using HarmonyLib;
using Items.Model;
using SDMod.Common;
using Ships.Cables.Fluids;
using Ships.Parts.Electrolyzer;

namespace NecessaryFixes;

internal static class Fluids
{
	public static long Clamped;

	public static long Refused;

	public static long Retyped;

	public static long Capped;

	private static bool _inElectrolyzers;

	private static AccessTools.FieldRef<FluidGroupServerState, float> _add;

	private static AccessTools.FieldRef<FluidGroupServerState, float> _cons;

	private static bool On => NecessaryFixesMod.FixFluidNetworks.Value;

	public static void Init(HarmonyLib.Harmony h)
	{
		_add = AccessTools.FieldRefAccess<FluidGroupServerState, float>("_currentAddition");
		_cons = AccessTools.FieldRefAccess<FluidGroupServerState, float>("_currentConsumption");
		h.Patch(AccessTools.Method(typeof(FluidGroupServerState), "AddFluid"), new HarmonyMethod(typeof(Fluids), "AddFluidPrefix"));
		h.Patch(AccessTools.Method(typeof(FluidGroupServerState), "BalanceContainersPressureWithinGroup"), new HarmonyMethod(typeof(Fluids), "BalancePrefix"));
		h.Patch(AccessTools.Method(typeof(ElectrolyzersUpdater), "Update"), new HarmonyMethod(typeof(Fluids), "ElectrolyzersIn"), null, null, new HarmonyMethod(typeof(Fluids), "ElectrolyzersOut"), null);
	}

	private static void ElectrolyzersIn()
	{
		_inElectrolyzers = true;
	}

	private static Exception ElectrolyzersOut(Exception __exception)
	{
		_inElectrolyzers = false;
		return __exception;
	}

	private static bool AddFluidPrefix(FluidGroupServerState __instance, ref uint fluidItemId, float quantity)
	{
		if (!On)
		{
			return true;
		}
		if (fluidItemId == 0 && _inElectrolyzers)
		{
			fluidItemId = ItemsConstants.OxygenItemId;
			Retyped++;
		}
		if (float.IsNaN(quantity) || float.IsInfinity(quantity))
		{
			Refused++;
			return false;
		}
		uint fluidItemId2 = __instance.FluidItemId;
		bool flag = __instance.InitialTotalFluid > 0.0001f || _add(__instance) > 0f;
		if (fluidItemId != 0 && fluidItemId2 != 0 && fluidItemId != fluidItemId2 && flag)
		{
			Refused++;
			Log.Once("fluid-mix", "pipes: a part tried to put one fluid into a pipe network holding another; it was kept out");
			return false;
		}
		return true;
	}

	private static void BalancePrefix(FluidGroupServerState __instance)
	{
		if (On)
		{
			float num = _add(__instance);
			float num2 = _cons(__instance);
			if (float.IsNaN(num) || float.IsInfinity(num))
			{
				num = (_add(__instance) = 0f);
				Clamped++;
			}
			float num3 = __instance.FluidCapacity - __instance.InitialTotalFluid + num2;
			if (num > 0f && num > num3)
			{
				_add(__instance) = Math.Max(num3, 0f);
				Capped++;
			}
		}
	}

	private static float Fix(float q, float max)
	{
		if (float.IsNaN(q) || float.IsInfinity(q))
		{
			return 0f;
		}
		if (q < 0f)
		{
			return 0f;
		}
		if (max > 0f && q > max)
		{
			return max;
		}
		return q;
	}
}
