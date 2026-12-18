using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishNet.Connection;
using HarmonyLib;
using Managers.Interface.Model;
using Managers.Server.Services;
using Players;
using Players.Interface.Model;
using Players.Services;
using Ships;
using Ships.Cables;
using Ships.Interface.Model.Parts;
using Ships.Interface.Model.Parts.Common;
using Ships.Interface.Model.Parts.StateTypes;
using Ships.Interface.Model.Placement;
using Ships.Interface.Settings;
using Ships.Services;

namespace SDMod.Common;

public static class Pickable
{
	private static Func<PartSettings, bool> _mine;

	private static readonly Dictionary<PartContext, uint> _held = new Dictionary<PartContext, uint>();

	public static int PickedUp;

	public static int PutDown;

	public static void Patch(HarmonyLib.Harmony h, Func<PartSettings, bool> mine)
	{
		_mine = mine;
		MethodInfo methodInfo = typeof(ShipInteractionService).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo m) => m.Name.StartsWith("RpcLogic___PickUpPart_ServerRPC"));
		MethodInfo methodInfo2 = typeof(ShipInteractionService).GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo m) => m.Name.StartsWith("RpcLogic___PlaceHeldPart_ServerRPC"));
		if (methodInfo == null || methodInfo2 == null)
		{
			throw new Exception("no pick-up / put-down RPC in this build");
		}
		h.Patch(methodInfo, new HarmonyMethod(typeof(Pickable), "PickPrefix"));
		h.Patch(methodInfo2, new HarmonyMethod(typeof(Pickable), "PlacePrefix"));
	}

	private static TrackedPlayerServer PlayerOf(NetworkConnection conn)
	{
		if (!(conn == null))
		{
			return Svc.Get<PlayersServerTracker>()?.GetTrackedPlayerFromConnectionId(conn.ClientId);
		}
		return null;
	}

	private static bool PickPrefix(PartInteractNetworkRequest __0, NetworkConnection __1)
	{
		try
		{
			TrackedShipServer trackedShipServer = Svc.Get<ShipsServerTracker>()?.GetShip(__0.ShipId);
			if (trackedShipServer == null || !trackedShipServer.TryGetStatefulPart(__0.PartId, out var part) || part.Settings == null || !_mine(part.Settings))
			{
				return true;
			}
			TrackedPlayerServer trackedPlayerServer = PlayerOf(__1);
			if (trackedPlayerServer == null)
			{
				return false;
			}
			PlayerStateType stateVal = trackedPlayerServer.StateVal;
			if (stateVal != PlayerStateType.Walking && stateVal != PlayerStateType.CheatFlying)
			{
				return false;
			}
			PartContext partContext = new PartContext
			{
				ShipId = trackedShipServer.Id,
				PartId = part.Id
			};
			if (_held.TryGetValue(partContext, out var value) && value != trackedPlayerServer.Id && StillHolding(value, partContext))
			{
				return false;
			}
			_held[partContext] = trackedPlayerServer.Id;
			trackedPlayerServer.SetState(new PlayerState
			{
				Type = ((stateVal == PlayerStateType.Walking) ? PlayerStateType.WalkingHoldingShipPart : PlayerStateType.CheatFlyingHoldingShipPart),
				EntityId = trackedShipServer.Id,
				PartId = part.Id
			});
			PickedUp++;
			return false;
		}
		catch (Exception ex)
		{
			Log.Once("pick-" + typeof(Pickable).Namespace, "pick up: " + ex.Message);
			return true;
		}
	}

	private static bool StillHolding(uint playerId, PartContext pc)
	{
		TrackedPlayerServer trackedPlayerServer = Svc.Get<PlayersServerTracker>()?.ActivePlayers.FirstOrDefault((TrackedPlayerServer x) => x.Id == playerId);
		if (trackedPlayerServer == null)
		{
			return false;
		}
		PlayerState state = trackedPlayerServer.State;
		if ((state.Type == PlayerStateType.WalkingHoldingShipPart || state.Type == PlayerStateType.CheatFlyingHoldingShipPart) && state.EntityId == pc.ShipId)
		{
			return state.PartId == pc.PartId;
		}
		return false;
	}

	private static bool PlacePrefix(PlaceHeldPartNetworkRequest __0, NetworkConnection __1)
	{
		try
		{
			TrackedPlayerServer trackedPlayerServer = PlayerOf(__1);
			if (trackedPlayerServer == null)
			{
				return true;
			}
			PlayerStateType stateVal = trackedPlayerServer.StateVal;
			if (stateVal != PlayerStateType.WalkingHoldingShipPart && stateVal != PlayerStateType.CheatFlyingHoldingShipPart)
			{
				return true;
			}
			ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
			TrackedShipServer ship = shipsServerTracker.GetShip(trackedPlayerServer.State.EntityId);
			if (ship == null || !ship.TryGetStatefulPart(trackedPlayerServer.State.PartId, out var part) || part.Settings == null || !_mine(part.Settings))
			{
				return true;
			}
			TrackedShipServer ship2 = shipsServerTracker.GetShip(__0.ShipId);
			if (ship2 == null)
			{
				return false;
			}
			Move(trackedPlayerServer, ship, part, ship2, __0.Placement);
			return false;
		}
		catch (Exception ex)
		{
			Log.Once("place-" + typeof(Pickable).Namespace, "put down: " + ex.Message);
			return true;
		}
	}

	public static ushort Move(TrackedPlayerServer p, TrackedShipServer from, StatefulPart part, TrackedShipServer to, IPartPlacement placement)
	{
		CablesServerTracker cablesServerTracker = Svc.Get<CablesServerTracker>();
		PartContext partContext = new PartContext
		{
			ShipId = from.Id,
			PartId = part.Id
		};
		List<CableData> list = cablesServerTracker.GetCablesConnectedToPart(partContext).ToList();
		IStatefulPartState state = part.State;
		PartSettings settings = part.Settings;
		from.RemoveStatefulPart(part.Id);
		ushort num = to.AddStatefulPart(settings, placement);
		to.UpdatePartState(num, state);
		foreach (CableData item in list)
		{
			CablePlugSocket plugA = item.State.PlugA;
			CablePlugSocket plugB = item.State.PlugB;
			if (plugA.EntityId == from.Id && plugA.PartSocket.PartId == part.Id)
			{
				plugA = new CablePlugSocket
				{
					EntityId = to.Id,
					PartSocket = new PartSocket(num, plugA.PartSocket.SocketId)
				};
			}
			else
			{
				plugB = new CablePlugSocket
				{
					EntityId = to.Id,
					PartSocket = new PartSocket(num, plugB.PartSocket.SocketId)
				};
			}
			cablesServerTracker.AddCable(new CableState
			{
				Type = item.State.Type,
				PlugA = plugA,
				PlugB = plugB
			});
		}
		_held.Remove(partContext);
		p?.SetState(new PlayerState
		{
			Type = ((p.StateVal == PlayerStateType.WalkingHoldingShipPart) ? PlayerStateType.Walking : PlayerStateType.CheatFlying)
		});
		PutDown++;
		return num;
	}
}
