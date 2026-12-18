using System;
using HarmonyLib;
using MelonLoader;
using SDMod.Common;

namespace NecessaryFixes;

public class NecessaryFixesMod : MelonMod
{
	public static MelonPreferences_Category Cat;

	public static MelonPreferences_Entry<bool> SleepAirFlow;

	public static MelonPreferences_Entry<bool> FixBadSignals;

	public static MelonPreferences_Entry<bool> LimitPartInputs;

	public static MelonPreferences_Entry<bool> FixFluidNetworks;

	public static MelonPreferences_Entry<bool> GroundFix;

	public static MelonPreferences_Entry<float> SleepMaxStep;

	public override void OnInitializeMelon()
	{
		Log.Logger = base.LoggerInstance;
		Cat = MelonPreferences.CreateCategory("NecessaryFixes");
		SleepAirFlow = Cat.CreateEntry("SleepAirFlow", default_value: true, null, "While everyone sleeps, pipes, vents, tanks and every other ship part keep working, at the sped-up time (the game stops them all, but keeps you breathing).");
		SleepMaxStep = Cat.CreateEntry("SleepMaxStep", 0.1f, null, "Longest piece of sped-up time worked out in one go while sleeping, in seconds (0.02 to 1). Smaller is closer to awake, larger is cheaper.");
		FixBadSignals = Cat.CreateEntry("FixBadSignals", default_value: true, null, "A signal that is not a number (NaN) or infinite is set to 0, on cables and in the parts that hold a value.");
		LimitPartInputs = Cat.CreateEntry("LimitPartInputs", default_value: true, null, "Pumps, valves, docking-door magnets and warp drives get at most 1 (and -1) from a signal, the most the game's own levers and seats give: a huge number from a circuit can't make them run thousands of times faster than they were made to (or send a warp drive to infinity). Cables, displays and math parts still carry the full number.");
		FixFluidNetworks = Cat.CreateEntry("FixFluidNetworks", default_value: true, null, "Pipe networks never hold more than they can, never get a second kind of fluid mixed in (fuel in an air line), and an electrolyzer's output is always oxygen.");
		GroundFix = Cat.CreateEntry("GroundFix", default_value: true, null, "Ships and players never end up inside the ground: every piece of ground is in the physics of everything standing on it, and anything that still gets in is put back on top.");
		HarmonyLib.Harmony h = base.HarmonyInstance;
		Try("sleeping", delegate
		{
			Sleep.Init(h);
		});
		Try("bad signals", delegate
		{
			Signals.Init(h);
		});
		Try("pipe networks", delegate
		{
			Fluids.Init(h);
		});
		Try("the ground", delegate
		{
			Ground.Init(h);
		});
		base.LoggerInstance.Msg("ready");
	}

	private void Try(string what, Action a)
	{
		try
		{
			a();
		}
		catch (Exception ex)
		{
			base.LoggerInstance.Error(what + " could not be set up: " + ex);
		}
	}

	public override void OnUpdate()
	{
		try
		{
			Signals.Update();
		}
		catch (Exception ex)
		{
			Log.Once("signals-update", "signals sweep: " + ex.Message);
		}
	}

	public override void OnSceneWasLoaded(int buildIndex, string sceneName)
	{
		Svc.Clear();
		Ground.Reset();
		Signals.TestHoldNaN = false;
	}
}
