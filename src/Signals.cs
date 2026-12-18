using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Core.Values;
using FishNet;
using FishNet.Connection;
using HarmonyLib;
using Managers.Server.Saving;
using Players;
using Players.Interface.Model;
using Players.Network.Model;
using Players.Network.Services;
using Players.Services;
using Players.Utils;
using SDMod.Common;
using Ships;
using Ships.Cables;
using Ships.Interface.Model;
using Ships.Interface.Model.Parts;
using Ships.Interface.Model.Parts.Common;
using Ships.Interface.Model.Parts.State;
using Ships.Interface.Model.Parts.StateTypes;
using Ships.Interface.Model.State;
using Ships.Joints;
using Ships.Parts.Rotor;
using Ships.Rooms;
using Ships.Services;
using UnityEngine;
using WorldTracking.Interface.Model;
using WorldTracking.Interface.Model.Spaces;
using WorldTracking.Interface.Model.Spaces.Common;
using WorldTracking.Interface.Services;
using WorldTracking.Spaces;
using WorldTracking.Spaces.Model;

namespace NecessaryFixes;

internal static class Signals
{
	public static long GroupsFixed;

	public static long SocketsFixed;

	public static long PartsFixed;

	private static float _next;

	private static AccessTools.FieldRef<SignalConnectionGroupValues, Dictionary<uint, double>> _values;

	private static readonly Dictionary<Type, PropertyInfo[]> _props = new Dictionary<Type, PropertyInfo[]>();

	private static readonly Dictionary<Type, MethodInfo> _clone = new Dictionary<Type, MethodInfo>();

	private static readonly HashSet<ulong> _logged = new HashSet<ulong>();

	public static bool TestHoldNaN;

	public static long StatesFixed;

	public static long InputsLimited;

	public static int RotorsFixed;

	public static int WallsSkipped;

	public static int ShipsPlaced;

	public static int PlayersMoved;

	public static int LoadPartsFixed;

	private static AccessTools.FieldRef<object, IShipStateWrite> _rotorShip;

	private const int FarWall = 1048576;

	public static int PhysicsRefused;

	private static int _placedAtStart;

	public static int PlayersRescued;

	private static bool On
	{
		get
		{
			if (NecessaryFixesMod.FixBadSignals.Value)
			{
				return !TestHoldNaN;
			}
			return false;
		}
	}

	public static void Init(HarmonyLib.Harmony h)
	{
		_values = AccessTools.FieldRefAccess<SignalConnectionGroupValues, Dictionary<uint, double>>("_groupSignalValues");
		h.Patch(AccessTools.Method(typeof(SignalConnectionGroupValues), "UpdateGroupSignalValue"), null, new HarmonyMethod(typeof(Signals), "GroupPostfix"));
		h.Patch(AccessTools.Method(typeof(SignalConnectionGroupValues), "GetSocketSignalValue"), null, new HarmonyMethod(typeof(Signals), "SocketPostfix"));
		h.Patch(AccessTools.Method(typeof(ConnectionsTracker), "GetSignalValue", new Type[1] { typeof(EntityPartSocket) }), null, new HarmonyMethod(typeof(Signals), "PartInputPostfix"));
		h.Patch(AccessTools.Method(typeof(RotorsUpdater), "Update"), new HarmonyMethod(typeof(Signals), "RotorsGuard"), new HarmonyMethod(typeof(Signals), "RotorsGuard"));
		h.Patch(AccessTools.Method(typeof(ShipRoomsVoxelsTree), "AddWall", new Type[1] { typeof(Vector3Int) }), new HarmonyMethod(typeof(Signals), "AddWallPrefix"));
		h.Patch(AccessTools.Method(typeof(PlayersServerTracker), "LoadState"), new HarmonyMethod(typeof(Signals), "PlayersLoadPrefix"));
		h.Patch(AccessTools.Method(typeof(ShipsServerTracker), "LoadShip"), new HarmonyMethod(typeof(Signals), "ShipLoadPrefix"));
		h.Patch(AccessTools.Method(typeof(ServerStateLoader), "LoadWorldFromFileEntry"), null, new HarmonyMethod(typeof(Signals), "WorldLoadedPostfix"));
		h.Patch(AccessTools.Method(typeof(ShipState), "ServerSetPhysicsState"), new HarmonyMethod(typeof(Signals), "PhysicsStatePrefix"));
		h.Patch(AccessTools.Method(typeof(TrackedShipServer), "UpdatePartState", new Type[2]
		{
			typeof(ushort),
			typeof(IStatefulPartState)
		}), new HarmonyMethod(typeof(Signals), "StatePrefix"));
	}

	public static bool Bad(double v)
	{
		if (!double.IsNaN(v) && !double.IsInfinity(v) && !(v > 3.4028234663852886E+38))
		{
			return v < -3.4028234663852886E+38;
		}
		return true;
	}

	private static void GroupPostfix(SignalConnectionGroupValues __instance, uint groupId)
	{
		if (On && _values != null)
		{
			Dictionary<uint, double> dictionary = _values(__instance);
			if (dictionary != null && dictionary.TryGetValue(groupId, out var value) && Bad(value))
			{
				dictionary[groupId] = 0.0;
				GroupsFixed++;
			}
		}
	}

	private static void SocketPostfix(ref double __result)
	{
		if (On && Bad(__result))
		{
			__result = 0.0;
			SocketsFixed++;
		}
	}

	private static void PartInputPostfix(EntityPartSocket socket, ref double __result)
	{
		if (!NecessaryFixesMod.LimitPartInputs.Value || (__result <= 1.0 && __result >= -1.0))
		{
			return;
		}
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		TrackedShipServer trackedShipServer = ((shipsServerTracker != null) ? shipsServerTracker.GetShip(socket.EntityId) : null);
		if (trackedShipServer != null && trackedShipServer.TryGetStatefulPart(socket.Socket.PartId, out var part))
		{
			IStatefulPartState state = part.State;
			if (state is FluidPumpState || state is FluidValveState || state is DockingDoorState || state is WarpDriveState)
			{
				__result = ((__result > 1.0) ? 1.0 : (-1.0));
				InputsLimited++;
			}
		}
	}

	private static void RotorsGuard(object __instance)
	{
		if (!On)
		{
			return;
		}
		try
		{
			if (_rotorShip == null)
			{
				_rotorShip = AccessTools.FieldRefAccess<IShipStateWrite>(typeof(RotorsUpdater), "_ship");
			}
			IShipStateWrite shipStateWrite = _rotorShip(__instance);
			if (shipStateWrite == null)
			{
				return;
			}
			List<KeyValuePair<ushort, IStatefulPartState>> list = null;
			foreach (StatefulPart allStatefulPart in shipStateWrite.GetAllStatefulParts<RotorState>())
			{
				IStatefulPartState statefulPartState = Clean(allStatefulPart.State);
				if (statefulPartState != null)
				{
					List<KeyValuePair<ushort, IStatefulPartState>> obj = list ?? new List<KeyValuePair<ushort, IStatefulPartState>>();
					list = obj;
					obj.Add(new KeyValuePair<ushort, IStatefulPartState>(allStatefulPart.Id, statefulPartState));
				}
			}
			if (list == null)
			{
				return;
			}
			foreach (KeyValuePair<ushort, IStatefulPartState> item in list)
			{
				shipStateWrite.UpdatePartState(item.Key, item.Value);
				RotorsFixed++;
				Log.Once("rotor-nan-" + shipStateWrite.Id + "-" + item.Key, "signals: ship " + shipStateWrite.Id + " rotor " + item.Key + " had a NaN or infinite angle; it holds at 0 until its input is a number again");
			}
		}
		catch (Exception ex)
		{
			Log.Once("rotor-guard", "signals: rotor guard: " + ex.Message);
		}
	}

	private static bool AddWallPrefix(Vector3Int wallCoord)
	{
		if (Mathf.Abs((float)wallCoord.x) < 1048576f && Mathf.Abs((float)wallCoord.y) < 1048576f && Mathf.Abs((float)wallCoord.z) < 1048576f)
		{
			return true;
		}
		WallsSkipped++;
		if (WallsSkipped <= 5 || WallsSkipped % 1000 == 0)
		{
			Log.Warn("ship rooms: skipped a wall at " + wallCoord.ToString() + " (" + WallsSkipped + " so far): a ship part is somewhere impossible (a NaN position), which would make the room grid grow without end");
		}
		return false;
	}

	private static bool BadF(float f)
	{
		if (!float.IsNaN(f))
		{
			return float.IsInfinity(f);
		}
		return true;
	}

	private static bool BadV(Vector3 v)
	{
		if (!BadF(v.x) && !BadF(v.y))
		{
			return BadF(v.z);
		}
		return true;
	}

	private static bool BadQ(Quaternion q)
	{
		if (!BadF(q.x) && !BadF(q.y) && !BadF(q.z) && !BadF(q.w))
		{
			if (q.x == 0f && q.y == 0f && q.z == 0f)
			{
				return q.w == 0f;
			}
			return false;
		}
		return true;
	}

	private static bool PhysicsStatePrefix(ShipPhysicsState physicsState)
	{
		if (!On)
		{
			return true;
		}
		if (!BadV(physicsState.Position) && !BadQ(physicsState.Rotation) && !BadV(physicsState.Velocity))
		{
			return true;
		}
		PhysicsRefused++;
		Log.Once("ship-nan-physics", "ships: a ship was about to be given a NaN place or speed; it keeps its last real one");
		return false;
	}

	private static void WorldLoadedPostfix()
	{
		if (!NecessaryFixesMod.FixBadSignals.Value)
		{
			return;
		}
		try
		{
			CleanWorld();
		}
		catch (Exception ex)
		{
			Log.Warn("signals: could not clean the loaded world: " + ex);
		}
	}

	public static void CleanWorld()
	{
		_placedAtStart = 0;
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		if (shipsServerTracker == null || spacesServerProvider == null)
		{
			return;
		}
		int num = 0;
		foreach (TrackedShipServer ship in shipsServerTracker.Ships)
		{
			if (ship == null)
			{
				continue;
			}
			foreach (StatefulPart item in ship.StatefulParts.ToList())
			{
				if (item.State != null)
				{
					IStatefulPartState statefulPartState = Clean(item.State);
					if (statefulPartState != null)
					{
						ship.UpdatePartState(item.Id, statefulPartState);
						num++;
					}
				}
			}
		}
		LoadPartsFixed += num;
		if (num > 0)
		{
			Log.Warn("signals: " + num + " part(s) in this world held NaN or infinite numbers; set to 0 as it loaded");
		}
		SpacesServer spacesServer = Svc.Get<SpacesServer>();
		int num2 = 0;
		int num3 = 0;
		if (spacesServer != null)
		{
			foreach (ISpaceServerState item2 in spacesServer.SpaceStates.ToList())
			{
				num3++;
				if (item2 == null || item2.GenericSpace == null || !HasBadNumber(item2.GenericSpace))
				{
					continue;
				}
				num2++;
				foreach (ITrackedWorldObjectServer item3 in item2.WorldObjects.ToList())
				{
					ToStartingPoint(spacesServerProvider, item3, "it was in a space with no real place (NaN)");
				}
			}
		}
		ShipsJointsTreeTrackerServer shipsJointsTreeTrackerServer = Svc.Get<ShipsJointsTreeTrackerServer>();
		PlanetSurfaceSpace playerStartSpaceAsPosition = PlayerDefaultState.GetPlayerStartSpaceAsPosition();
		foreach (TrackedShipServer item4 in shipsServerTracker.Ships.ToList())
		{
			ShipPhysicsState physicsState = item4.PhysicsState;
			if (BadV(physicsState.Position) || BadQ(physicsState.Rotation) || BadV(physicsState.Velocity))
			{
				if (shipsJointsTreeTrackerServer != null && shipsJointsTreeTrackerServer.TryGetShipJoint(item4.Id, out var joint) && joint.Parent != null)
				{
					spacesServerProvider.SetWorldObjectPhysics(item4, item4.SpaceId, new LocalPhysicsState
					{
						Position = Vector3.zero,
						Rotation = Quaternion.identity,
						Velocity = Vector3.zero
					});
					Log.Warn("ships: ship #" + item4.Id + " was saved with no real place (NaN); it hangs on another ship, so its joint puts it back in place");
				}
				else
				{
					ToStartingPoint(spacesServerProvider, item4, "it was saved with no real place (NaN)");
				}
				ShipsPlaced++;
			}
		}
		Log.Msg("signals: world checked as it loaded: " + shipsServerTracker.Ships.Count + " ship(s), " + num3 + " space(s); " + num + " part(s) cleaned, " + num2 + " NaN space(s), " + ShipsPlaced + " ship(s) given a real place so far");
		PlayersServerTracker playersServerTracker = Svc.Get<PlayersServerTracker>();
		if (!(playersServerTracker != null))
		{
			return;
		}
		foreach (PlayerStateSnapshot item5 in playersServerTracker.InactivePlayers.ToList())
		{
			if (BadV(item5.Position))
			{
				spacesServerProvider.MoveWorldObject(item5, playerStartSpaceAsPosition);
				item5.Rotation = PlayerDefaultState.DefaultRotation;
				item5.CameraRotation = PlayerDefaultState.DefaultCameraRot;
				item5.Velocity = Vector3.zero;
				PlayersMoved++;
				Log.Warn("players: " + item5.Name + " was saved with no real place (NaN); they start at the starting point");
			}
		}
	}

	private static bool SpaceExists(uint id)
	{
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		if (spacesServerProvider != null && spacesServerProvider.TryGetSpace(id, out var space) && space != null)
		{
			return !HasBadNumber(space);
		}
		return false;
	}

	private static uint StartSpot(float sideways, out Vector3 local, out Quaternion rot)
	{
		SpacesServer spacesServer = Svc.Get<SpacesServer>();
		PlanetSurfaceSpace playerStartSpaceAsPosition = PlayerDefaultState.GetPlayerStartSpaceAsPosition();
		(uint, ISpace) orCreateSpaceForPosition = spacesServer.GetOrCreateSpaceForPosition(playerStartSpaceAsPosition);
		PlanetSurfaceSpace planetSurfaceSpace = (PlanetSurfaceSpace)orCreateSpaceForPosition.Item2;
		Vector3 vector = (Vector3)(playerStartSpaceAsPosition.Center / playerStartSpaceAsPosition.Center.Magnitude);
		Vector3 normalized = Vector3.Cross(vector, Vector3.forward).normalized;
		local = (Vector3)(playerStartSpaceAsPosition.Center - planetSurfaceSpace.Center) + vector * ((sideways > 0f) ? 20f : 1.5f) + normalized * sideways;
		rot = Quaternion.LookRotation(Vector3.Cross(normalized, vector), vector);
		return orCreateSpaceForPosition.Item1;
	}

	private static void PlayersLoadPrefix(IEnumerable<PlayerStateSnapshot> playerStates)
	{
		if (!NecessaryFixesMod.FixBadSignals.Value || playerStates == null)
		{
			return;
		}
		try
		{
			foreach (PlayerStateSnapshot playerState in playerStates)
			{
				if (playerState != null && (!SpaceExists(playerState.SpaceId) || BadV(playerState.Position) || BadV(playerState.Velocity)))
				{
					playerState.SpaceId = StartSpot(0f, out var local, out var _);
					playerState.Position = local;
					playerState.Velocity = Vector3.zero;
					playerState.Rotation = PlayerDefaultState.DefaultRotation;
					playerState.CameraRotation = PlayerDefaultState.DefaultCameraRot;
					PlayersMoved++;
					Log.Warn("players: " + playerState.Name + " was saved with no real place (NaN, or a space that isn't there); they start at the starting point");
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warn("players: could not check saved players: " + ex.Message);
		}
	}

	private static void ShipLoadPrefix(IShipState shipToLoad)
	{
		if (!NecessaryFixesMod.FixBadSignals.Value || shipToLoad == null)
		{
			return;
		}
		try
		{
			int num = 0;
			if (shipToLoad.StatefulParts != null)
			{
				StatefulPart[] statefulParts = shipToLoad.StatefulParts;
				foreach (StatefulPart statefulPart in statefulParts)
				{
					if (statefulPart != null && statefulPart.State != null)
					{
						IStatefulPartState statefulPartState = Clean(statefulPart.State);
						if (statefulPartState != null)
						{
							statefulPart.State = statefulPartState;
							num++;
						}
					}
				}
			}
			LoadPartsFixed += num;
			bool flag = SpaceExists(shipToLoad.SpaceId);
			if (!flag || BadV(shipToLoad.Position) || BadQ(shipToLoad.Rotation) || BadV(shipToLoad.Velocity))
			{
				ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
				ISpace space = null;
				if (flag)
				{
					spacesServerProvider.TryGetSpace(shipToLoad.SpaceId, out space);
				}
				if (flag && space is ShipRelativeSpace)
				{
					Rec.Set(shipToLoad, "Position", Vector3.zero);
					Rec.Set(shipToLoad, "Rotation", Quaternion.identity);
					Rec.Set(shipToLoad, "Velocity", Vector3.zero);
					Log.Warn("ships: ship #" + shipToLoad.Id + " was saved with no real place (NaN); it hangs on another ship, so its joint puts it back in place");
				}
				else
				{
					Vector3 local;
					Quaternion rot;
					uint num2 = StartSpot(40f + 15f * (float)_placedAtStart++, out local, out rot);
					Rec.Set(shipToLoad, "SpaceId", num2);
					Rec.Set(shipToLoad, "Position", local);
					Rec.Set(shipToLoad, "Rotation", rot);
					Rec.Set(shipToLoad, "Velocity", Vector3.zero);
					Log.Warn("ships: ship #" + shipToLoad.Id + " was saved with no real place (NaN" + (flag ? "" : ", in a space the save doesn't have") + "); it is now at the world's starting point, " + (40 + 15 * (_placedAtStart - 1)) + " m to the side and 20 m up");
				}
				ShipsPlaced++;
			}
		}
		catch (Exception ex)
		{
			Log.Warn("ships: could not check a saved ship: " + ex.Message);
		}
	}

	private static void ToStartingPoint(ISpacesServerProvider spaces, ITrackedWorldObjectServer o, string why)
	{
		PlanetSurfaceSpace playerStartSpaceAsPosition = PlayerDefaultState.GetPlayerStartSpaceAsPosition();
		spaces.MoveWorldObject(o, playerStartSpaceAsPosition);
		if (o is TrackedShipServer trackedShipServer)
		{
			PlanetSurfaceSpace planetSurfaceSpace = (PlanetSurfaceSpace)spaces.GetSpace(trackedShipServer.SpaceId);
			Vector3 vector = (Vector3)(playerStartSpaceAsPosition.Center / playerStartSpaceAsPosition.Center.Magnitude);
			Vector3 normalized = Vector3.Cross(vector, Vector3.forward).normalized;
			Vector3 position = (Vector3)(playerStartSpaceAsPosition.Center - planetSurfaceSpace.Center) + vector * 20f + normalized * (40f + 15f * (float)_placedAtStart++);
			spaces.SetWorldObjectPhysics(trackedShipServer, trackedShipServer.SpaceId, new LocalPhysicsState
			{
				Position = position,
				Rotation = Quaternion.LookRotation(Vector3.Cross(normalized, vector), vector),
				Velocity = Vector3.zero
			});
			ShipsPlaced++;
			Log.Warn("ships: ship #" + trackedShipServer.Id + " (" + trackedShipServer.PartCount + " parts): " + why + "; it is now at the world's starting point, " + (40 + 15 * (_placedAtStart - 1)) + " m to the side");
		}
		else if (o is PlayerStateSnapshot playerStateSnapshot)
		{
			playerStateSnapshot.Rotation = PlayerDefaultState.DefaultRotation;
			playerStateSnapshot.CameraRotation = PlayerDefaultState.DefaultCameraRot;
			playerStateSnapshot.Velocity = Vector3.zero;
			PlayersMoved++;
			Log.Warn("players: " + playerStateSnapshot.Name + ": " + why + "; they start at the starting point");
		}
	}

	public static bool HasBadNumber(object o, int depth = 0)
	{
		if (o == null || depth > 4)
		{
			return false;
		}
		if (o is float f)
		{
			return BadF(f);
		}
		if (o is double d)
		{
			if (!double.IsNaN(d))
			{
				return double.IsInfinity(d);
			}
			return true;
		}
		Type type = o.GetType();
		if (type.IsPrimitive || type.IsEnum || o is string || o is UnityEngine.Object)
		{
			return false;
		}
		FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		foreach (FieldInfo fieldInfo in fields)
		{
			Type fieldType = fieldInfo.FieldType;
			if ((fieldType == typeof(float) || fieldType == typeof(double) || (fieldType.IsValueType && !fieldType.IsPrimitive && !fieldType.IsEnum)) && HasBadNumber(fieldInfo.GetValue(o), depth + 1))
			{
				return true;
			}
		}
		return false;
	}

	private static void StatePrefix(ref IStatefulPartState state)
	{
		if (On && state != null && (state is ISignalEmitterState || state is ISignalProcessorState || state is RotorState || state is SignalDisplayState))
		{
			IStatefulPartState statefulPartState = Clean(state);
			if (statefulPartState != null)
			{
				state = statefulPartState;
				StatesFixed++;
			}
		}
	}

	private static void RescueNaNPlayers()
	{
		PlayersServerTracker playersServerTracker = Svc.Get<PlayersServerTracker>();
		if (playersServerTracker == null)
		{
			return;
		}
		foreach (TrackedPlayerServer activePlayer in playersServerTracker.ActivePlayers)
		{
			if (activePlayer == null)
			{
				continue;
			}
			PlayerPhysicsState physicsState = activePlayer.PhysicsState;
			if (!BadV(physicsState.Position) && !BadV(physicsState.Velocity) && !BadQ(physicsState.Rotation))
			{
				continue;
			}
			try
			{
				PlayerRespawnService playerRespawnService = UnityEngine.Object.FindFirstObjectByType<PlayerRespawnService>();
				NetworkConnection networkConnection = null;
				foreach (NetworkConnection value in InstanceFinder.ServerManager.Clients.Values)
				{
					if (value.ClientId == activePlayer.ConnectionId)
					{
						networkConnection = value;
					}
				}
				if (!(playerRespawnService == null) && !(networkConnection == null))
				{
					AccessTools.Method(typeof(PlayerRespawnService), "RespawnAtSurface").Invoke(playerRespawnService, new object[1] { networkConnection });
					PlayersRescued++;
					Log.Warn("players: " + activePlayer.Name + " had no real place or speed (NaN); moved to the starting point");
				}
			}
			catch (Exception ex)
			{
				Log.Once("nan-player", "players: could not move a NaN player: " + ex.Message);
			}
		}
	}

	public static void Update()
	{
		if (On && Net.IsServer)
		{
			RescueNaNPlayers();
		}
		if (!On || Time.realtimeSinceStartup < _next)
		{
			return;
		}
		_next = Time.realtimeSinceStartup + 1f;
		if (!Net.IsServer)
		{
			return;
		}
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		if (shipsServerTracker == null)
		{
			return;
		}
		foreach (TrackedShipServer ship in shipsServerTracker.Ships)
		{
			if (ship == null)
			{
				continue;
			}
			List<KeyValuePair<ushort, IStatefulPartState>> list = null;
			try
			{
				foreach (StatefulPart statefulPart in ship.StatefulParts)
				{
					IStatefulPartState state = statefulPart.State;
					if (state is ISignalEmitterState || state is ISignalProcessorState || state is RotorState || state is SignalDisplayState)
					{
						IStatefulPartState statefulPartState = Clean(state);
						if (statefulPartState != null)
						{
							List<KeyValuePair<ushort, IStatefulPartState>> obj = list ?? new List<KeyValuePair<ushort, IStatefulPartState>>();
							list = obj;
							obj.Add(new KeyValuePair<ushort, IStatefulPartState>(statefulPart.Id, statefulPartState));
						}
					}
				}
				if (list == null)
				{
					continue;
				}
				foreach (KeyValuePair<ushort, IStatefulPartState> item in list)
				{
					ship.UpdatePartState(item.Key, item.Value);
					PartsFixed++;
					if (_logged.Add(((ulong)ship.Id << 16) | item.Key))
					{
						Log.Msg("signals: ship " + ship.Id + " part " + item.Key + " (" + item.Value.GetType().Name + ") held NaN or infinity; set to 0");
					}
				}
			}
			catch (Exception ex)
			{
				Log.Once("signals-sweep", "signals: sweep failed on ship " + ship.Id + ": " + ex.Message);
			}
		}
	}

	public static IStatefulPartState Clean(IStatefulPartState st)
	{
		Type type = st.GetType();
		PropertyInfo[] properties;
		if (!_props.TryGetValue(type, out var value))
		{
			List<PropertyInfo> list = new List<PropertyInfo>();
			properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public);
			foreach (PropertyInfo propertyInfo in properties)
			{
				if (propertyInfo.CanRead && propertyInfo.CanWrite && propertyInfo.GetIndexParameters().Length == 0)
				{
					Type propertyType = propertyInfo.PropertyType;
					if (propertyType == typeof(double) || propertyType == typeof(float) || propertyType == typeof(Vector3) || propertyType == typeof(Vector2) || propertyType == typeof(Vector3Double))
					{
						list.Add(propertyInfo);
					}
				}
			}
			value = (_props[type] = list.ToArray());
			_clone[type] = type.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Public);
		}
		if (value.Length == 0)
		{
			return null;
		}
		object obj = null;
		properties = value;
		foreach (PropertyInfo propertyInfo2 in properties)
		{
			object obj2 = Fix(propertyInfo2.GetValue(st, null));
			if (obj2 == null)
			{
				continue;
			}
			if (obj == null)
			{
				MethodInfo methodInfo = _clone[type];
				if (methodInfo == null)
				{
					return null;
				}
				obj = methodInfo.Invoke(st, null);
			}
			propertyInfo2.SetValue(obj, obj2, null);
		}
		return obj as IStatefulPartState;
	}

	private static object Fix(object v)
	{
		if (v is double v2)
		{
			if (!Bad(v2))
			{
				return null;
			}
			return 0.0;
		}
		if (v is float f)
		{
			if (!float.IsNaN(f) && !float.IsInfinity(f))
			{
				return null;
			}
			return 0f;
		}
		if (v is Vector3 vector)
		{
			if (!Bad(vector.x) && !Bad(vector.y) && !Bad(vector.z))
			{
				return null;
			}
			return new Vector3(Bad(vector.x) ? 0f : vector.x, Bad(vector.y) ? 0f : vector.y, Bad(vector.z) ? 0f : vector.z);
		}
		if (v is Vector2 vector2)
		{
			if (!Bad(vector2.x) && !Bad(vector2.y))
			{
				return null;
			}
			return new Vector2(Bad(vector2.x) ? 0f : vector2.x, Bad(vector2.y) ? 0f : vector2.y);
		}
		if (v is Vector3Double vector3Double)
		{
			if (!Bad(vector3Double.x) && !Bad(vector3Double.y) && !Bad(vector3Double.z))
			{
				return null;
			}
			return new Vector3Double(Bad(vector3Double.x) ? 0.0 : vector3Double.x, Bad(vector3Double.y) ? 0.0 : vector3Double.y, Bad(vector3Double.z) ? 0.0 : vector3Double.z);
		}
		return null;
	}
}
