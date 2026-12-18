using System;
using System.Diagnostics;
using HarmonyLib;
using Managers.Server;
using Players.Interface.Services;
using Players.Services;
using SDMod.Common;
using UnityEngine;
using WorldTracking.Services;

namespace NecessaryFixes;

internal static class Sleep
{
	private static AccessTools.FieldRef<WorldPhysicsServerUpdater, IPlayersWaitingServerProvider> _waiting;

	private static AccessTools.FieldRef<WorldPhysicsServerUpdater, WorldTimeServerTracker> _time;

	private static AccessTools.FieldRef<WorldPhysicsServerUpdater, PlayersServerTracker> _players;

	private static Action<WorldPhysicsServerUpdater, float> _updateShipParts;

	public static long Ticks;

	public static long Steps;

	public static double SimulatedSeconds;

	public static double LastSpeed;

	public static double CostMs;

	public static double WorstTickMs;

	private static bool _logged;

	public static void Init(HarmonyLib.Harmony h)
	{
		_waiting = AccessTools.FieldRefAccess<WorldPhysicsServerUpdater, IPlayersWaitingServerProvider>("_playersWaitingProvider");
		_time = AccessTools.FieldRefAccess<WorldPhysicsServerUpdater, WorldTimeServerTracker>("_worldTime");
		_players = AccessTools.FieldRefAccess<WorldPhysicsServerUpdater, PlayersServerTracker>("_playersServerTracker");
		_updateShipParts = AccessTools.MethodDelegate<Action<WorldPhysicsServerUpdater, float>>(AccessTools.Method(typeof(WorldPhysicsServerUpdater), "UpdateShipParts"));
		h.Patch(AccessTools.Method(typeof(WorldPhysicsServerUpdater), "PrePhysics"), null, new HarmonyMethod(typeof(Sleep), "PrePhysicsPostfix"));
	}

	private static void PrePhysicsPostfix(WorldPhysicsServerUpdater __instance, float deltaTime)
	{
		if (!NecessaryFixesMod.SleepAirFlow.Value)
		{
			return;
		}
		IPlayersWaitingServerProvider playersWaitingServerProvider = _waiting(__instance);
		PlayersServerTracker playersServerTracker = _players(__instance);
		if (playersWaitingServerProvider != null && !(playersServerTracker == null) && playersServerTracker.ActivePlayers.Count != 0 && playersWaitingServerProvider.AreAllPlayersWaiting())
		{
			WorldTimeServerTracker worldTimeServerTracker = _time(__instance);
			double num = ((worldTimeServerTracker != null) ? worldTimeServerTracker.CurrentTimeSpeed : 1.0);
			if (double.IsNaN(num) || num < 1.0)
			{
				num = 1.0;
			}
			float num2 = (float)((double)deltaTime * num);
			float num3 = Mathf.Clamp(NecessaryFixesMod.SleepMaxStep.Value, 0.02f, 1f);
			int num4 = Mathf.Max(1, Mathf.CeilToInt(num2 / num3 - 0.0001f));
			float arg = num2 / (float)num4;
			long timestamp = Stopwatch.GetTimestamp();
			for (int i = 0; i < num4; i++)
			{
				_updateShipParts(__instance, arg);
			}
			double num5 = (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
			Ticks++;
			Steps += num4;
			SimulatedSeconds += num2;
			LastSpeed = num;
			CostMs += num5;
			if (num5 > WorstTickMs)
			{
				WorstTickMs = num5;
			}
			if (!_logged)
			{
				_logged = true;
				Log.Msg("sleeping: pipes, vents and ship parts keep running while everyone sleeps (at " + num.ToString("0.0") + "x now)");
			}
		}
	}

	public static void ResetCounters()
	{
		Ticks = (Steps = 0L);
		SimulatedSeconds = (LastSpeed = (CostMs = (WorstTickMs = 0.0)));
	}
}
