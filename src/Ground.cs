using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Core.Values;
using FishNet;
using FishNet.Connection;
using FishNet.Transporting;
using HarmonyLib;
using Managers.Server;
using Managers.Server.Updaters;
using Planets.Colliders;
using Planets.EnvironmentGeneration.Tracking;
using Planets.Services;
using Planets.Terrain.Meshes.Colliders;
using Players;
using Players.Network.Services;
using Players.Services;
using SDMod.Common;
using Ships;
using Ships.Physics;
using Ships.Physics.Collision;
using Ships.Services;
using UnityEngine;
using UnityEngine.SceneManagement;
using WorldObjects;
using WorldObjects.Services;
using WorldTracking.Interface.Model;
using WorldTracking.Interface.Model.Spaces;
using WorldTracking.Interface.Services;

namespace NecessaryFixes;

internal static class Ground
{
	public struct Seen
	{
		public string What;

		public uint Id;

		public uint SpaceId;

		public Vector3 Pos;

		public GameObject Body;
	}

	public interface IPlanetCollidersProviderHeights
	{
		float Elevation(ulong planetId, Vector3 dir);
	}

	private class Heights : IPlanetCollidersProviderHeights
	{
		private readonly PlanetsServerTracker _p;

		public Heights(PlanetsServerTracker p)
		{
			_p = p;
		}

		public float Elevation(ulong planetId, Vector3 dir)
		{
			return _p.GetPlanetTerrainElevationAtPosition(planetId, dir);
		}
	}

	public static int Holes;

	public static int Audits;

	public static string LastHole = "";

	private static uint _tick;

	public static int DeadDropped;

	private static AccessTools.FieldRef<PlanetCollidersServer, PlanetColliders> _pcsInner;

	private static AccessTools.FieldRef<PlanetColliders, IDictionary> _spawnedRef;

	public static bool RescueEnabled = true;

	public static long CostTicks;

	public static double CostMs;

	public static double WorstMs;

	private static readonly RaycastHit[] _hits = new RaycastHit[128];

	private static readonly Dictionary<int, bool> _isTerrain = new Dictionary<int, bool>();

	private static readonly Dictionary<uint, float> _loggedAt = new Dictionary<uint, float>();

	public static int Repairs;

	public static int ShipLifts;

	public static int PlayerLifts;

	public static string LastLift = "";

	private static readonly Dictionary<uint, int> _below = new Dictionary<uint, int>();

	private static readonly Dictionary<uint, List<float>> _lifts = new Dictionary<uint, List<float>>();

	private static readonly Dictionary<uint, Collider[]> _shipColliders = new Dictionary<uint, Collider[]>();

	private static readonly Dictionary<uint, float> _shipCollidersAt = new Dictionary<uint, float>();

	private static readonly Dictionary<uint, float> _shipReach = new Dictionary<uint, float>();

	private static readonly Dictionary<uint, Quaternion> _shipTurn = new Dictionary<uint, Quaternion>();

	private static readonly Dictionary<uint, int> _shipParts = new Dictionary<uint, int>();

	public const float SinkingSpeed = 0.5f;

	public const float ShipDepth = 0.8f;

	public const float ShipDeepAtOnce = 3f;

	public const float PlayerDepth = 0.3f;

	public const float FeetBelowBody = 0.825f;

	public static int RestoresClamped;

	public static float LastClampedSpeed;

	private static AccessTools.FieldRef<ShipCollisionDestruction, List<ContactPoint>> _contacts;

	private static AccessTools.FieldRef<ShipCollisionDestruction, ShipRigidbody> _rb;

	private static AccessTools.FieldRef<ShipRigidbody, Rigidbody> _body;

	private static ShipRigidbody _current;

	private static readonly List<Vector3> _normals = new List<Vector3>();

	public static void Init(HarmonyLib.Harmony h)
	{
		h.Patch(AccessTools.Method(typeof(WorldPhysicsServerUpdater), "PostPhysics"), null, new HarmonyMethod(typeof(Ground), "PostPhysicsPostfix"));
		InitShips(h);
		h.Patch(AccessTools.Method(typeof(PhysicsScenesServerUpdater), "PreparePhysicsScenes"), new HarmonyMethod(typeof(Ground), "PrepareScenesPrefix"));
	}

	private static void PrepareScenesPrefix()
	{
		if (!NecessaryFixesMod.GroundFix.Value)
		{
			return;
		}
		try
		{
			PlanetCollidersServer planetCollidersServer = Svc.Get<PlanetCollidersServer>();
			if (planetCollidersServer == null)
			{
				return;
			}
			bool flag = false;
			foreach (PlanetColliders.ISpawnedPlanetCollider collider in planetCollidersServer.Colliders)
			{
				if (collider == null || collider.SpawnedObject == null)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return;
			}
			if (_pcsInner == null)
			{
				_pcsInner = AccessTools.FieldRefAccess<PlanetCollidersServer, PlanetColliders>("_planetColliders");
			}
			PlanetColliders root = _pcsInner(planetCollidersServer);
			IDictionary dictionary = Traverse.Create(root).Field("_spawnedColliders").GetValue() as IDictionary;
			IDictionary dictionary2 = Traverse.Create(root).Field("_generationPasses").GetValue() as IDictionary;
			int num = 0;
			foreach (object item in dictionary.Keys.Cast<object>().ToList())
			{
				if (!(dictionary[item] is PlanetColliders.ISpawnedPlanetCollider spawnedPlanetCollider) || !(spawnedPlanetCollider.SpawnedObject != null))
				{
					dictionary.Remove(item);
					num++;
				}
			}
			dictionary2?.Clear();
			DeadDropped += num;
			Log.Once("dead-pieces", "ground: " + num + " ground piece(s) were destroyed while the game still listed them (that stops all physics); dropped them and made the ground again");
		}
		catch (Exception ex)
		{
			Log.Once("dead-pieces-fail", "ground: could not drop destroyed ground pieces: " + ex.Message);
		}
	}

	public static void Reset()
	{
		_isTerrain.Clear();
		_loggedAt.Clear();
		_below.Clear();
		_lifts.Clear();
		_shipColliders.Clear();
		_shipCollidersAt.Clear();
		_shipReach.Clear();
		_shipTurn.Clear();
		_shipParts.Clear();
	}

	private static void PostPhysicsPostfix()
	{
		long timestamp = Stopwatch.GetTimestamp();
		try
		{
			PostPhysicsWork();
		}
		finally
		{
			double num = (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
			CostTicks++;
			CostMs += num;
			if (num > WorstMs)
			{
				WorstMs = num;
			}
		}
	}

	private static void PostPhysicsWork()
	{
		_tick++;
		if (RescueEnabled)
		{
			try
			{
				Rescue(_tick);
			}
			catch (Exception ex)
			{
				Log.Once("ground-rescue", "ground rescue: " + ex);
			}
		}
		if (_tick % 10 != 0)
		{
			return;
		}
		try
		{
			Audit();
		}
		catch (Exception ex2)
		{
			Log.Once("ground-audit", "ground audit: " + ex2);
		}
	}

	public static bool IsTerrain(Collider c)
	{
		int instanceID = c.GetInstanceID();
		if (!_isTerrain.TryGetValue(instanceID, out var value))
		{
			value = c.GetComponentInParent<PlanetMeshColliderChunk>() != null;
			if (_isTerrain.Count > 20000)
			{
				_isTerrain.Clear();
			}
			_isTerrain[instanceID] = value;
		}
		return value;
	}

	public static float Height(ISpacesProvider spaces, IPlanetCollidersProviderHeights planets, uint spaceId, Vector3 local, out Vector3 up)
	{
		up = Vector3.up;
		PlanetSurfaceSpace planetSurfaceSpace = spaces.GetSpace(spaceId) as PlanetSurfaceSpace;
		if (planetSurfaceSpace == null)
		{
			return float.NaN;
		}
		Vector3Double vector3Double = planetSurfaceSpace.Center + (Vector3Double)local;
		double magnitude = vector3Double.Magnitude;
		if (magnitude < 1.0)
		{
			return float.NaN;
		}
		up = (Vector3)(vector3Double / magnitude);
		return (float)(magnitude - (double)planets.Elevation(planetSurfaceSpace.PlanetId, up));
	}

	public static float TerrainAt(Scene scene, Vector3 p, Vector3 up, float reach = 200f)
	{
		if (!scene.IsValid())
		{
			return float.NaN;
		}
		int num = scene.GetPhysicsScene().Raycast(p + up * reach, -up, _hits, reach * 2f, -1, QueryTriggerInteraction.Ignore);
		float num2 = float.NaN;
		for (int i = 0; i < num; i++)
		{
			Collider collider = _hits[i].collider;
			if (!(collider == null) && IsTerrain(collider))
			{
				float num3 = Vector3.Dot(_hits[i].point - p, up);
				if (float.IsNaN(num2) || num3 > num2)
				{
					num2 = num3;
				}
			}
		}
		return num2;
	}

	public static List<Seen> Objects()
	{
		List<Seen> list = new List<Seen>();
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		PlayersServerTracker playersServerTracker = Svc.Get<PlayersServerTracker>();
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		WorldObjectsServerTracker worldObjectsServerTracker = Svc.Get<WorldObjectsServerTracker>();
		if (spacesServerProvider == null)
		{
			return list;
		}
		if (playersServerTracker != null)
		{
			foreach (TrackedPlayerServer activePlayer in playersServerTracker.ActivePlayers)
			{
				if (activePlayer != null && activePlayer.ServerRigidbody != null && spacesServerProvider.GetSpace(activePlayer.SpaceId) is PlanetSurfaceSpace && !activePlayer.IsCheatFlying)
				{
					list.Add(new Seen
					{
						What = "player " + activePlayer.Name,
						Id = activePlayer.Id,
						SpaceId = activePlayer.SpaceId,
						Pos = activePlayer.Position,
						Body = activePlayer.ServerRigidbody.gameObject
					});
				}
			}
		}
		if (shipsServerTracker != null)
		{
			foreach (TrackedShipServer loadedRootShip in shipsServerTracker.LoadedRootShips)
			{
				if (loadedRootShip != null && loadedRootShip.IsRigidbodyLoaded && loadedRootShip.RigidbodyObject != null && spacesServerProvider.GetSpace(loadedRootShip.SpaceId) is PlanetSurfaceSpace)
				{
					list.Add(new Seen
					{
						What = "ship #" + loadedRootShip.Id + " (" + loadedRootShip.PartCount + " parts)",
						Id = loadedRootShip.Id,
						SpaceId = loadedRootShip.SpaceId,
						Pos = loadedRootShip.Position,
						Body = loadedRootShip.RigidbodyObject
					});
				}
			}
		}
		if (worldObjectsServerTracker != null)
		{
			foreach (TrackedWorldObjectServer @object in worldObjectsServerTracker.Objects)
			{
				if (@object != null && @object.IsRigidbodyLoaded && @object.LoadedRigidbody != null && spacesServerProvider.GetSpace(@object.SpaceId) is PlanetSurfaceSpace)
				{
					list.Add(new Seen
					{
						What = "object #" + @object.Id,
						Id = @object.Id,
						SpaceId = @object.SpaceId,
						Pos = @object.Position,
						Body = @object.LoadedRigidbody.gameObject
					});
				}
			}
		}
		return list;
	}

	public static void Audit()
	{
		if (!Net.IsServer)
		{
			return;
		}
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		PlanetsServerTracker planetsServerTracker = Svc.Get<PlanetsServerTracker>();
		if (spacesServerProvider == null || planetsServerTracker == null)
		{
			return;
		}
		Audits++;
		IPlanetCollidersProviderHeights planets = new Heights(planetsServerTracker);
		foreach (Seen item in Objects())
		{
			Vector3 up;
			float num = Height(spacesServerProvider, planets, item.SpaceId, item.Pos, out up);
			if (!float.IsNaN(num) && !(num > 40f) && !(num < -60f) && float.IsNaN(TerrainAt(item.Body.scene, item.Pos, up)))
			{
				Holes++;
				if (!_loggedAt.TryGetValue(item.Id, out var value) || !(Time.realtimeSinceStartup - value < 5f))
				{
					_loggedAt[item.Id] = Time.realtimeSinceStartup;
					string text = Explain(item, up);
					string text2 = (NecessaryFixesMod.GroundFix.Value ? Repair(item) : "GroundFix off: left as it is");
					LastHole = DateTime.Now.ToString("HH:mm:ss") + " " + item.What + " " + num.ToString("0.0", CultureInfo.InvariantCulture) + " m above the exact ground, no terrain piece under it in its own physics scene; " + text + " -> " + text2;
					Log.Warn("ground: " + LastHole);
				}
			}
		}
	}

	public static string Explain(Seen o, Vector3 up)
	{
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		PlanetCollidersServer planetCollidersServer = Svc.Get<PlanetCollidersServer>();
		List<string> list = new List<string>();
		list.Add("it is in space " + o.SpaceId + " (" + spacesServerProvider.GetSpace(o.SpaceId)?.ToString() + "), scene '" + o.Body.scene.name + "'");
		int num = 0;
		int num2 = 0;
		Ray ray = new Ray(o.Pos + up * 300f, -up);
		SpawnedRefs();
		foreach (PlanetColliders.ISpawnedPlanetCollider collider in planetCollidersServer.Colliders)
		{
			if (collider == null || collider.SpawnedObject == null)
			{
				list.Add("a listed piece whose object is gone");
				continue;
			}
			PlanetObjectPhysics spawnedObject = collider.SpawnedObject;
			MeshCollider[] componentsInChildren = spawnedObject.GetComponentsInChildren<MeshCollider>(includeInactive: true);
			foreach (MeshCollider meshCollider in componentsInChildren)
			{
				if (!IsTerrain(meshCollider))
				{
					continue;
				}
				Vector3 vector = meshCollider.bounds.center;
				if (spawnedObject.SpaceId != o.SpaceId)
				{
					try
					{
						vector = Svc.Get<IWorldTransposeServer>().Position(spawnedObject.SpaceId, o.SpaceId, vector);
					}
					catch
					{
						continue;
					}
				}
				Bounds bounds = new Bounds(vector, meshCollider.bounds.size);
				if (bounds.IntersectRay(ray))
				{
					num++;
					bool flag = meshCollider.gameObject.scene == o.Body.scene;
					if (flag)
					{
						num2++;
					}
					if (num <= 3)
					{
						list.Add("piece '" + meshCollider.name + "' in space " + spawnedObject.SpaceId + ", scene '" + meshCollider.gameObject.scene.name + "'" + (flag ? "" : " (ANOTHER SCENE)") + ", enabled " + meshCollider.enabled + "/" + meshCollider.gameObject.activeInHierarchy + ", made for " + Causes(collider));
					}
				}
			}
		}
		list.Add(num + " terrain piece(s) on a vertical line through it, " + num2 + " in its scene");
		return string.Join("; ", list.ToArray());
	}

	private static string Causes(PlanetColliders.ISpawnedPlanetCollider c)
	{
		try
		{
			if (!(Traverse.Create(c).Field("ObjectsCausingThisCollider").GetValue() is IEnumerable enumerable))
			{
				return "?";
			}
			List<string> list = new List<string>();
			foreach (object item in enumerable)
			{
				ITrackedWorldObject trackedWorldObject = item as ITrackedWorldObject;
				list.Add((trackedWorldObject != null) ? ("#" + trackedWorldObject.Id + " in space " + trackedWorldObject.SpaceId) : item.ToString());
			}
			return "[" + string.Join(", ", list.ToArray()) + "]";
		}
		catch (Exception ex)
		{
			return "(" + ex.Message + ")";
		}
	}

	private static Dictionary<object, object> SpawnedRefs()
	{
		return null;
	}

	public static string Repair(Seen o)
	{
		try
		{
			object value = Traverse.Create(Svc.Get<PlanetCollidersServer>()).Field("_planetColliders").GetValue();
			IDictionary dictionary = Traverse.Create(value).Field("_spawnedColliders").GetValue() as IDictionary;
			IDictionary dictionary2 = Traverse.Create(value).Field("_generationPasses").GetValue() as IDictionary;
			int num = 0;
			foreach (object item in dictionary.Keys.Cast<object>().ToList())
			{
				PlanetColliders.ISpawnedPlanetCollider spawnedPlanetCollider = dictionary[item] as PlanetColliders.ISpawnedPlanetCollider;
				bool flag = spawnedPlanetCollider == null || spawnedPlanetCollider.SpawnedObject == null;
				if (!flag && spawnedPlanetCollider.SpawnedObject.GetComponentInChildren<PlanetMeshColliderChunk>(includeInactive: true) != null)
				{
					MeshCollider componentInChildren = spawnedPlanetCollider.SpawnedObject.GetComponentInChildren<MeshCollider>(includeInactive: true);
					flag = componentInChildren == null || componentInChildren.sharedMesh == null;
				}
				if (flag)
				{
					if (spawnedPlanetCollider != null && spawnedPlanetCollider.SpawnedObject != null)
					{
						UnityEngine.Object.Destroy(spawnedPlanetCollider.SpawnedObject.gameObject);
					}
					dictionary.Remove(item);
					num++;
				}
			}
			bool flag2 = dictionary2?.Contains(o.Id) ?? false;
			if (flag2)
			{
				dictionary2.Remove(o.Id);
			}
			Repairs++;
			return "repaired: " + num + " dead piece record(s) dropped, " + (flag2 ? "its ground made afresh next tick" : "it had no ground record");
		}
		catch (Exception ex)
		{
			Log.Once("ground-repair", "ground: could not repair: " + ex.Message);
			return "repair failed: " + ex.Message;
		}
	}

	public static IEnumerable<string> Report()
	{
		yield return "ground: " + Audits + " audits, " + Holes + " time(s) something near the ground had no terrain piece under it in its own physics scene";
		if (LastHole.Length > 0)
		{
			yield return "  last: " + LastHole;
		}
		yield return "  repairs " + Repairs + "; crash restores kept out of the ground " + RestoresClamped + "; lifted out: " + ShipLifts + " ship(s), " + PlayerLifts + " player(s)" + ((LastLift.Length > 0) ? (" (last: " + LastLift + ")") : "");
	}

	private static float ExactHeight(uint spaceId, Vector3 local)
	{
		PlanetSurfaceSpace planetSurfaceSpace = Svc.Get<ISpacesServerProvider>().GetSpace(spaceId) as PlanetSurfaceSpace;
		PlanetsServerTracker planetsServerTracker = Svc.Get<PlanetsServerTracker>();
		if (planetSurfaceSpace == null || planetsServerTracker == null)
		{
			return float.NaN;
		}
		Vector3Double vector3Double = planetSurfaceSpace.Center + (Vector3Double)local;
		double magnitude = vector3Double.Magnitude;
		if (!(magnitude < 1.0))
		{
			return (float)(magnitude - (double)planetsServerTracker.GetPlanetTerrainElevationAtPosition(planetSurfaceSpace.PlanetId, (Vector3)(vector3Double / magnitude)));
		}
		return float.NaN;
	}

	private static bool MayLift(uint id, string what)
	{
		float now = Time.realtimeSinceStartup;
		if (!_lifts.TryGetValue(id, out var value))
		{
			value = (_lifts[id] = new List<float>());
		}
		value.RemoveAll((float x) => now - x > 10f);
		if (value.Count >= 5)
		{
			Log.Once("lifts-" + id, "ground: " + what + " keeps ending up in the ground; leaving it be");
			return false;
		}
		value.Add(now);
		return true;
	}

	private static Vector3 Up(uint spaceId, Vector3 local)
	{
		PlanetSurfaceSpace planetSurfaceSpace = Svc.Get<ISpacesServerProvider>().GetSpace(spaceId) as PlanetSurfaceSpace;
		if (planetSurfaceSpace == null)
		{
			return Vector3.zero;
		}
		Vector3Double vector3Double = planetSurfaceSpace.Center + (Vector3Double)local;
		if (!(vector3Double.Magnitude > 1.0))
		{
			return Vector3.zero;
		}
		return (Vector3)(vector3Double / vector3Double.Magnitude);
	}

	public static void Rescue(uint tick)
	{
		if (!NecessaryFixesMod.GroundFix.Value || !Net.IsServer)
		{
			return;
		}
		PlayersServerTracker playersServerTracker = Svc.Get<PlayersServerTracker>();
		if (playersServerTracker != null)
		{
			foreach (TrackedPlayerServer activePlayer in playersServerTracker.ActivePlayers)
			{
				CheckPlayer(activePlayer);
			}
		}
		if (tick % 5 == 0)
		{
			CheckShips();
		}
	}

	private static void CheckPlayer(TrackedPlayerServer p)
	{
		if (p == null || p.IsCheatFlying || p.ServerRigidbody == null)
		{
			if (p != null)
			{
				_below.Remove(p.Id);
			}
			return;
		}
		Vector3 vector = Up(p.SpaceId, p.Position);
		if (vector == Vector3.zero)
		{
			_below.Remove(p.Id);
			return;
		}
		Vector3 p2 = p.Position - vector * 0.825f;
		float num = TerrainAt(p.ServerRigidbody.gameObject.scene, p2, vector, 60f);
		if (float.IsNaN(num) || num < 0.3f)
		{
			_below.Remove(p.Id);
			return;
		}
		_below.TryGetValue(p.Id, out var value);
		value = (_below[p.Id] = value + 1);
		if (value >= 3 && MayLift(p.Id, "player " + p.Name))
		{
			Vector3 pos = p.Position + vector * (num + 0.05f);
			PlaceOnTop(p, pos);
			PlayerLifts++;
			_below.Remove(p.Id);
			LastLift = DateTime.Now.ToString("HH:mm:ss") + " player " + p.Name + " " + num.ToString("0.00", CultureInfo.InvariantCulture) + " m into the ground, put back on top";
			Log.Msg("ground: " + LastLift);
		}
	}

	public static void PlaceOnTop(TrackedPlayerServer p, Vector3 pos)
	{
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		spacesServerProvider.SetWorldObjectPhysics(p, p.SpaceId, new LocalPhysicsState
		{
			Position = pos,
			Rotation = p.Rotation,
			Velocity = Vector3.zero
		});
		try
		{
			if (!p.ServerRigidbody.isKinematic)
			{
				p.ServerRigidbody.linearVelocity = Vector3.zero;
				p.ServerRigidbody.angularVelocity = Vector3.zero;
			}
		}
		catch
		{
		}
		try
		{
			PlanetSurfaceSpace planetSurfaceSpace = spacesServerProvider.GetSpace(p.SpaceId) as PlanetSurfaceSpace;
			PlayerRespawnService playerRespawnService = UnityEngine.Object.FindFirstObjectByType<PlayerRespawnService>();
			NetworkConnection networkConnection = null;
			foreach (NetworkConnection value in InstanceFinder.ServerManager.Clients.Values)
			{
				if (value.ClientId == p.ConnectionId)
				{
					networkConnection = value;
				}
			}
			if (planetSurfaceSpace != null && playerRespawnService != null && networkConnection != null)
			{
				AccessTools.Method(typeof(PlayerRespawnService), "NotifyRespawnAtSurface").Invoke(playerRespawnService, new object[5]
				{
					networkConnection,
					planetSurfaceSpace,
					p.PhysicsState,
					Quaternion.LookRotation(p.Rotation * Vector3.forward, p.Rotation * Vector3.up),
					Channel.Reliable
				});
			}
		}
		catch (Exception ex)
		{
			Log.Once("place-notify", "ground: could not tell a player's game where they are: " + ex.Message);
		}
	}

	private static void CheckShips()
	{
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		if (shipsServerTracker == null)
		{
			return;
		}
		float realtimeSinceStartup = Time.realtimeSinceStartup;
		foreach (TrackedShipServer loadedRootShip in shipsServerTracker.LoadedRootShips)
		{
			if (loadedRootShip == null || !loadedRootShip.IsRigidbodyLoaded || loadedRootShip.RigidbodyObject == null)
			{
				continue;
			}
			Vector3 vector = Up(loadedRootShip.SpaceId, loadedRootShip.Position);
			if (vector == Vector3.zero)
			{
				_below.Remove(loadedRootShip.Id);
				continue;
			}
			Rigidbody component = loadedRootShip.RigidbodyObject.GetComponent<Rigidbody>();
			if (component == null || component.isKinematic)
			{
				continue;
			}
			if (0f - Vector3.Dot(component.linearVelocity, vector) < 0.5f)
			{
				_below.Remove(loadedRootShip.Id);
				continue;
			}
			Collider[] array;
			if (!_shipColliders.TryGetValue(loadedRootShip.Id, out var value) || !_shipTurn.TryGetValue(loadedRootShip.Id, out var value2) || !_shipParts.TryGetValue(loadedRootShip.Id, out var value3) || value3 != loadedRootShip.PartCount || Quaternion.Angle(value2, loadedRootShip.RigidbodyObject.transform.rotation) > 5f || value.Any((Collider c) => c == null))
			{
				Collider[] componentsInChildren = loadedRootShip.RigidbodyObject.GetComponentsInChildren<Collider>();
				List<KeyValuePair<float, Collider>> list = new List<KeyValuePair<float, Collider>>(componentsInChildren.Length);
				float num = 0f;
				Vector3 position = loadedRootShip.RigidbodyObject.transform.position;
				array = componentsInChildren;
				foreach (Collider collider in array)
				{
					if (!(collider == null) && collider.enabled && !collider.isTrigger)
					{
						Vector3 vector2 = FixesLowest(collider, vector);
						list.Add(new KeyValuePair<float, Collider>(Vector3.Dot(vector2, vector), collider));
						float magnitude = (vector2 - position).magnitude;
						if (magnitude > num)
						{
							num = magnitude;
						}
					}
				}
				list.Sort((KeyValuePair<float, Collider> x, KeyValuePair<float, Collider> y) => x.Key.CompareTo(y.Key));
				value = (from x in list.Take(16)
					select x.Value).ToArray();
				_shipColliders[loadedRootShip.Id] = value;
				_shipCollidersAt[loadedRootShip.Id] = realtimeSinceStartup;
				_shipReach[loadedRootShip.Id] = num;
				_shipTurn[loadedRootShip.Id] = loadedRootShip.RigidbodyObject.transform.rotation;
				_shipParts[loadedRootShip.Id] = loadedRootShip.PartCount;
			}
			if (value.Length == 0)
			{
				continue;
			}
			_shipReach.TryGetValue(loadedRootShip.Id, out var value4);
			float num3 = ExactHeight(loadedRootShip.SpaceId, loadedRootShip.RigidbodyObject.transform.position);
			if (!float.IsNaN(num3) && num3 > value4 + 10f)
			{
				_below.Remove(loadedRootShip.Id);
				continue;
			}
			Scene scene = loadedRootShip.RigidbodyObject.scene;
			float num4 = 0f;
			array = value;
			foreach (Collider collider2 in array)
			{
				if (!(collider2 == null))
				{
					float num5 = TerrainAt(scene, FixesLowest(collider2, vector), vector, 60f);
					if (!float.IsNaN(num5) && num5 > num4)
					{
						num4 = num5;
					}
				}
			}
			if (num4 < 0.8f)
			{
				_below.Remove(loadedRootShip.Id);
				continue;
			}
			_below.TryGetValue(loadedRootShip.Id, out var value5);
			value5 = (_below[loadedRootShip.Id] = value5 + 1);
			if ((value5 >= 2 || !(num4 < 3f)) && MayLift(loadedRootShip.Id, "ship #" + loadedRootShip.Id))
			{
				component.position += vector * (num4 + 0.1f);
				Vector3 linearVelocity = component.linearVelocity;
				float num7 = Vector3.Dot(linearVelocity, vector);
				if (num7 < 0f)
				{
					component.linearVelocity = linearVelocity - vector * num7;
				}
				ShipLifts++;
				_below.Remove(loadedRootShip.Id);
				LastLift = DateTime.Now.ToString("HH:mm:ss") + " ship #" + loadedRootShip.Id + " (" + loadedRootShip.PartCount + " parts) " + num4.ToString("0.00", CultureInfo.InvariantCulture) + " m into the ground, lifted out";
				Log.Msg("ground: " + LastLift);
			}
		}
	}

	public static Vector3 FixesLowest(Collider c, Vector3 up)
	{
		Vector3 center;
		Vector3 vector;
		if (c is BoxCollider boxCollider)
		{
			center = boxCollider.center;
			vector = boxCollider.size;
		}
		else if (c is MeshCollider meshCollider && meshCollider.sharedMesh != null)
		{
			center = meshCollider.sharedMesh.bounds.center;
			vector = meshCollider.sharedMesh.bounds.size;
		}
		else if (c is SphereCollider sphereCollider)
		{
			center = sphereCollider.center;
			vector = Vector3.one * sphereCollider.radius * 2f;
		}
		else
		{
			if (!(c is CapsuleCollider capsuleCollider))
			{
				Bounds bounds = c.bounds;
				float num = Mathf.Abs(bounds.extents.x * up.x) + Mathf.Abs(bounds.extents.y * up.y) + Mathf.Abs(bounds.extents.z * up.z);
				return bounds.center - up * num;
			}
			center = capsuleCollider.center;
			vector = new Vector3(capsuleCollider.radius * 2f, capsuleCollider.radius * 2f, capsuleCollider.radius * 2f);
			vector[capsuleCollider.direction] = Mathf.Max(capsuleCollider.height, capsuleCollider.radius * 2f);
		}
		Transform transform = c.transform;
		Vector3 result = transform.TransformPoint(center);
		float num2 = float.MaxValue;
		for (int i = 0; i < 8; i++)
		{
			Vector3 position = center + Vector3.Scale(vector * 0.5f, new Vector3(((i & 1) != 0) ? 1 : (-1), ((i & 2) != 0) ? 1 : (-1), ((i & 4) != 0) ? 1 : (-1)));
			Vector3 vector2 = transform.TransformPoint(position);
			float num3 = Vector3.Dot(vector2, up);
			if (num3 < num2)
			{
				num2 = num3;
				result = vector2;
			}
		}
		return result;
	}

	public static void InitShips(HarmonyLib.Harmony h)
	{
		_contacts = AccessTools.FieldRefAccess<ShipCollisionDestruction, List<ContactPoint>>("_contacts");
		_rb = AccessTools.FieldRefAccess<ShipCollisionDestruction, ShipRigidbody>("shipRigidbody");
		_body = AccessTools.FieldRefAccess<ShipRigidbody, Rigidbody>("_rigidbody");
		h.Patch(AccessTools.Method(typeof(ShipCollisionDestruction), "UpdateDestruction"), new HarmonyMethod(typeof(Ground), "DestructionPrefix"), null, null, new HarmonyMethod(typeof(Ground), "DestructionFinalizer"), null);
		h.Patch(AccessTools.Method(typeof(ShipRigidbody), "RestoreVelocity"), null, new HarmonyMethod(typeof(Ground), "RestorePostfix"));
	}

	private static void DestructionPrefix(ShipCollisionDestruction __instance)
	{
		_current = null;
		_normals.Clear();
		if (!NecessaryFixesMod.GroundFix.Value)
		{
			return;
		}
		List<ContactPoint> list = _contacts(__instance);
		if (list == null || list.Count == 0)
		{
			return;
		}
		ShipRigidbody shipRigidbody = _rb(__instance);
		Rigidbody rigidbody = ((shipRigidbody != null) ? _body(shipRigidbody) : null);
		if (rigidbody == null)
		{
			return;
		}
		foreach (ContactPoint item in list)
		{
			if (!(item.otherCollider == null) && IsTerrain(item.otherCollider))
			{
				Vector3 vector = item.normal;
				if (Vector3.Dot(rigidbody.worldCenterOfMass - item.point, vector) < 0f)
				{
					vector = -vector;
				}
				_normals.Add(vector.normalized);
			}
		}
		if (_normals.Count > 0)
		{
			_current = shipRigidbody;
		}
	}

	private static Exception DestructionFinalizer(Exception __exception)
	{
		_current = null;
		_normals.Clear();
		return __exception;
	}

	private static void RestorePostfix(ShipRigidbody __instance)
	{
		if (__instance != _current || _normals.Count == 0)
		{
			return;
		}
		Rigidbody rigidbody = _body(__instance);
		if (rigidbody == null || rigidbody.isKinematic)
		{
			return;
		}
		Vector3 linearVelocity = rigidbody.linearVelocity;
		Vector3 vector = linearVelocity;
		foreach (Vector3 normal in _normals)
		{
			float num = Vector3.Dot(linearVelocity, normal);
			if (num < 0f)
			{
				linearVelocity -= num * normal;
			}
		}
		if (linearVelocity != vector)
		{
			rigidbody.linearVelocity = linearVelocity;
			RestoresClamped++;
			LastClampedSpeed = (vector - linearVelocity).magnitude;
		}
	}
}
