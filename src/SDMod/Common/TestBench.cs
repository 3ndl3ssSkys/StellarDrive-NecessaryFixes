using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using MelonLoader.Utils;
using Players;
using Players.Interface.Model;
using Players.LocalClient.Controls;
using Players.Services;
using Ships;
using Ships.Interface.Model;
using Ships.Interface.Model.Parts;
using Ships.Interface.Model.Placement;
using Ships.Interface.Services;
using Ships.Interface.Settings;
using Ships.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using WorldProvision.Interface.Services;
using WorldTracking.Interface.Model;
using WorldTracking.Interface.Services;
using WorldTracking.Interface.Values;

namespace SDMod.Common;

public class TestBench
{
	public TrackedShipServer Ship;

	public int Size;

	private Vector3 _pos;

	private Quaternion _rot;

	private LocalPhysicsState _home;

	private uint _homeSpace;

	public string Made;

	public const float BodyAboveFeet = 0.825f;

	public const float EyeAboveBody = 0.65f;

	private static InputSettings.BackgroundBehavior? _bg;

	private static bool _crouchKey;

	public Vector3 PinnedAt => _pos;

	public Quaternion PinnedRotation => _rot;

	public uint HomeSpace => _homeSpace;

	public LocalPhysicsState Home => _home;

	public Vector3 Middle => new Vector3((float)(Size - 1) * 0.5f, -0.5f, (float)(Size - 1) * 0.5f);

	public static PartSettings Part(Func<PartSettings, bool> f)
	{
		return new PartSettingsProvider().GetAllPartSettings().FirstOrDefault(f);
	}

	public static TrackedPlayerServer Me()
	{
		PlayersClientTracker playersClientTracker = Svc.Get<PlayersClientTracker>();
		return Svc.Get<PlayersServerTracker>().GetTrackedPlayerFromConnectionId(playersClientTracker.LocalPlayer.ConnectionId);
	}

	public static IEnumerator Create(int size, Action<TestBench> done, float side = 0f)
	{
		TrackedPlayerServer trackedPlayerServer = Me();
		Svc.Get<ShipCreationService>();
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		IWorldTransposeServer worldTransposeServer = Svc.Get<IWorldTransposeServer>();
		Part((PartSettings p) => p.name == "IronFloor");
		uint space = trackedPlayerServer.SpaceId;
		Vector3 vector = trackedPlayerServer.Position;
		Quaternion quaternion = trackedPlayerServer.Rotation;
		for (int num = 0; num < 8; num++)
		{
			TrackedShipServer trackedShipServer = shipsServerTracker.Ships.FirstOrDefault((TrackedShipServer sh) => sh.RelativeSpaceId == space);
			if (trackedShipServer == null)
			{
				break;
			}
			vector = worldTransposeServer.Position(space, trackedShipServer.SpaceId, vector);
			quaternion = worldTransposeServer.Rotation(space, trackedShipServer.SpaceId, quaternion);
			space = trackedShipServer.SpaceId;
		}
		Vector3 vector2 = Vector3.zero;
		try
		{
			vector2 = Svc.Get<IWorldEnvironmentServerProvider>().GetGravityAtPosition(space, vector);
		}
		catch
		{
		}
		Vector3 vector3 = ((vector2.sqrMagnitude > 0.01f) ? (-vector2.normalized) : (quaternion * Vector3.up));
		Vector3 normalized = Vector3.ProjectOnPlane(quaternion * Vector3.forward, vector3).normalized;
		Vector3 pos = vector - vector3 * 0.825f + normalized * 3f + vector3 * 1.1f + Vector3.Cross(vector3, normalized) * side;
		Quaternion rot = Quaternion.LookRotation(normalized, vector3);
		yield return CreateAt(size, space, pos, rot, done, new LocalPhysicsState
		{
			Position = vector,
			Rotation = quaternion
		}, "player at " + vector.ToString("F1") + " space " + space + ", gravity " + vector2.ToString("F2") + ", player up " + (trackedPlayerServer.Rotation * Vector3.up).ToString("F2") + ", deck up " + vector3.ToString("F2") + " at " + pos.ToString("F1"));
	}

	public static IEnumerator CreateAt(int size, uint space, Vector3 pos, Quaternion rot, Action<TestBench> done, LocalPhysicsState home, string made = "")
	{
		ShipCreationService shipCreationService = Svc.Get<ShipCreationService>();
		ShipsServerTracker shipsServerTracker = Svc.Get<ShipsServerTracker>();
		HullPartSettings settings = Part((PartSettings p) => p.name == "IronFloor") as HullPartSettings;
		HullPartPlacement placement = new HullPartPlacement(new HullPartPosition
		{
			Type = VoxelPartType.Floor,
			VoxelCoord = Vector3Int.zero
		}, PartOrientation.Up, PartOrientation.Forward);
		uint shipId = shipCreationService.CreateShip(new HullPart(settings, placement), new WorldTransform
		{
			SpaceId = space,
			Position = pos,
			Rotation = rot
		});
		TrackedShipServer ship = shipsServerTracker.GetShip(shipId);
		for (int num = 0; num < size; num++)
		{
			for (int num2 = 0; num2 < size; num2++)
			{
				if (num != 0 || num2 != 0)
				{
					ship.AddHullPart(settings, new HullPartPlacement(new HullPartPosition
					{
						Type = VoxelPartType.Floor,
						VoxelCoord = new Vector3Int(num, 0, num2)
					}, PartOrientation.Up, PartOrientation.Forward));
				}
			}
		}
		TestBench bench = new TestBench
		{
			Ship = ship,
			Size = size,
			_pos = pos,
			_rot = rot,
			_home = home,
			_homeSpace = space
		};
		bench.Made = made;
		for (int i = 0; i < 120; i++)
		{
			if (ship.IsRigidbodyLoaded)
			{
				break;
			}
			yield return null;
		}
		bench.Pin();
		for (int i = 0; i < 30; i++)
		{
			yield return null;
		}
		bench.Pin();
		done(bench);
	}

	public static TestBench For(TrackedShipServer ship)
	{
		return new TestBench
		{
			Ship = ship,
			Size = 0,
			_pos = ship.Position,
			_rot = ship.Rotation
		};
	}

	public IEnumerator Dispose()
	{
		TrackedPlayerServer sp = Me();
		if (sp.State.Type != PlayerStateType.Walking)
		{
			sp.SetState(new PlayerState
			{
				Type = PlayerStateType.Walking
			});
			for (int i = 0; i < 10; i++)
			{
				yield return null;
			}
		}
		Svc.Get<ISpacesServerProvider>().SetWorldObjectPhysics(sp, _homeSpace, _home);
		Svc.Get<PlayersClientTracker>().LocalPlayer.Respawn(sp.PhysicsState, _home.Rotation);
		for (int i = 0; i < 10; i++)
		{
			yield return null;
		}
		foreach (ushort item in Ship.StatefulParts.Select((StatefulPart p) => p.Id).ToList())
		{
			Ship.RemoveStatefulPart(item);
		}
		foreach (HullPartPosition item2 in Ship.GetHullParts().Keys.ToList())
		{
			Ship.RemoveHullPart(item2);
		}
		for (int i = 0; i < 10; i++)
		{
			yield return null;
		}
	}

	public string Where()
	{
		Camera main = Camera.main;
		IShipsClientProvider shipsClientProvider = Svc.Get<IShipsClientProvider>();
		if (main == null || shipsClientProvider == null || !shipsClientProvider.TryGetShipVisualTransform(Ship.Id, out var shipTransform) || shipTransform == null)
		{
			return "no camera/ship transform";
		}
		return "camera at deck " + shipTransform.InverseTransformPoint(main.transform.position).ToString("F2") + " looking " + shipTransform.InverseTransformDirection(main.transform.forward).ToString("F2") + " up " + shipTransform.InverseTransformDirection(main.transform.up).ToString("F2") + "; server deck at " + Ship.Position.ToString("F1") + " rot " + Ship.Rotation.eulerAngles.ToString("F0") + " (made " + _rot.eulerAngles.ToString("F0") + ")";
	}

	public void MoveTo(Vector3 pos, Quaternion rot)
	{
		_pos = pos;
		_rot = rot;
		Rigidbody rigidbody = null;
		try
		{
			rigidbody = ((Ship.RigidbodyObject != null) ? Ship.RigidbodyObject.GetComponent<Rigidbody>() : null);
		}
		catch (NullReferenceException)
		{
		}
		if (rigidbody != null)
		{
			rigidbody.position = pos;
			rigidbody.rotation = rot;
			rigidbody.transform.SetPositionAndRotation(pos, rot);
		}
		Pin();
	}

	public void Pin()
	{
		Svc.Get<ISpacesServerProvider>().SetWorldObjectPhysics(Ship, Ship.SpaceId, new LocalPhysicsState
		{
			Position = _pos,
			Rotation = _rot,
			Velocity = Vector3.zero
		});
		Ship.NotifyRepositioned();
		Rigidbody rigidbody = null;
		try
		{
			rigidbody = ((Ship.RigidbodyObject != null) ? Ship.RigidbodyObject.GetComponent<Rigidbody>() : null);
		}
		catch (NullReferenceException)
		{
		}
		if (!(rigidbody == null))
		{
			rigidbody.constraints = RigidbodyConstraints.FreezeAll;
			if (!rigidbody.isKinematic)
			{
				rigidbody.linearVelocity = Vector3.zero;
				rigidbody.angularVelocity = Vector3.zero;
			}
		}
	}

	public IEnumerator Shove(Vector3 localVel, float seconds, Action each = null)
	{
		Rigidbody rb = ((Ship.RigidbodyObject != null) ? Ship.RigidbodyObject.GetComponent<Rigidbody>() : null);
		if (rb != null)
		{
			rb.constraints = RigidbodyConstraints.None;
		}
		float until = Time.time + seconds;
		while (Time.time < until)
		{
			Svc.Get<ISpacesServerProvider>().SetWorldObjectPhysics(Ship, Ship.SpaceId, new LocalPhysicsState
			{
				Position = Ship.Position,
				Rotation = _rot,
				Velocity = _rot * localVel
			});
			if (rb != null && !rb.isKinematic)
			{
				rb.linearVelocity = _rot * localVel;
				rb.angularVelocity = Vector3.zero;
			}
			each?.Invoke();
			yield return null;
		}
		Pin();
	}

	public ushort Place(PartSettings s, Vector3 local, PartOrientation forward = PartOrientation.Forward, PartOrientation up = PartOrientation.Up)
	{
		return Ship.AddStatefulPart(s, new FloatingPartPlacement(local, forward, up));
	}

	public void Wall(Vector3Int voxel, VoxelPartType type)
	{
		HullPartSettings settings = Part((PartSettings p) => p.name == "IronWall") as HullPartSettings;
		PartOrientation forward = ((type == VoxelPartType.RightWall) ? PartOrientation.Right : PartOrientation.Forward);
		Ship.AddHullPart(settings, new HullPartPlacement(new HullPartPosition
		{
			Type = type,
			VoxelCoord = voxel
		}, forward, PartOrientation.Up));
	}

	public Vector3 World(Vector3 local)
	{
		return Svc.Get<IWorldTransposeServer>().Position(Ship.RelativeSpaceId, Ship.SpaceId, local);
	}

	public Quaternion Look(Vector3 feetLocal, Vector3 targetLocal)
	{
		ISpacesServerProvider spacesServerProvider = Svc.Get<ISpacesServerProvider>();
		IWorldTransposeServer worldTransposeServer = Svc.Get<IWorldTransposeServer>();
		PlayersClientTracker playersClientTracker = Svc.Get<PlayersClientTracker>();
		TrackedPlayerServer trackedPlayerServer = Me();
		Vector3 vector = Eye(feetLocal);
		Vector3 vector2 = Vector3.ProjectOnPlane(targetLocal - vector, Vector3.up);
		Quaternion rotation = Quaternion.LookRotation((vector2.sqrMagnitude > 0.0001f) ? vector2 : Vector3.forward, Vector3.up);
		Quaternion quaternion = Quaternion.LookRotation(targetLocal - vector, Vector3.up);
		Vector3 position = World(feetLocal + Vector3.up * 0.825f);
		spacesServerProvider.SetWorldObjectPhysics(trackedPlayerServer, Ship.SpaceId, new LocalPhysicsState
		{
			Position = position,
			Rotation = worldTransposeServer.Rotation(Ship.RelativeSpaceId, Ship.SpaceId, rotation),
			Velocity = Vector3.zero
		});
		playersClientTracker.LocalPlayer.Respawn(trackedPlayerServer.PhysicsState, worldTransposeServer.Rotation(Ship.RelativeSpaceId, trackedPlayerServer.SpaceId, quaternion));
		Aim(quaternion);
		return quaternion;
	}

	public Quaternion LookDir(Vector3 dirLocal)
	{
		return Quaternion.LookRotation(dirLocal, Vector3.up);
	}

	public static Vector3 Eye(Vector3 feetLocal)
	{
		return feetLocal + Vector3.up * 1.4749999f;
	}

	public void Remove(ushort part)
	{
		Ship.RemoveStatefulPart(part);
	}

	public static IInteractableObject Hovered()
	{
		InteractableHoverTracker interactableHoverTracker = Svc.Get<InteractableHoverTracker>();
		if (!(interactableHoverTracker != null))
		{
			return null;
		}
		return interactableHoverTracker.CurrentHoveredInteractable;
	}

	public IEnumerator HoverAt(Vector3 feetLocal, Vector3 targetLocal, int frames = 25)
	{
		Quaternion q = Look(feetLocal, targetLocal);
		for (int i = 0; i < frames; i++)
		{
			Camera main = Camera.main;
			if (main != null && Svc.Get<IShipsClientProvider>().TryGetShipVisualTransform(Ship.Id, out var shipTransform))
			{
				Vector3 vector = shipTransform.InverseTransformPoint(main.transform.position);
				if ((targetLocal - vector).sqrMagnitude > 0.0001f)
				{
					q = Quaternion.LookRotation(targetLocal - vector, Vector3.up);
				}
			}
			Aim(q);
			yield return null;
		}
	}

	public static bool PressInteract()
	{
		PlayerInteractionControl playerInteractionControl = UnityEngine.Object.FindFirstObjectByType<PlayerInteractionControl>();
		IInteractableObject interactableObject = Hovered();
		if (playerInteractionControl == null || !playerInteractionControl.isActiveAndEnabled || interactableObject == null)
		{
			return false;
		}
		interactableObject.Interact(InteractionType.Interact);
		return true;
	}

	public static void ListenUnfocused()
	{
		InputSettings settings = InputSystem.settings;
		if (!_bg.HasValue)
		{
			_bg = settings.backgroundBehavior;
		}
		settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
		InputDevice[] array = new InputDevice[2]
		{
			Keyboard.current,
			Mouse.current
		};
		foreach (InputDevice inputDevice in array)
		{
			if (inputDevice != null && !inputDevice.enabled)
			{
				InputSystem.EnableDevice(inputDevice);
			}
		}
	}

	public static void RestoreInput()
	{
		KeysUp();
		if (_bg.HasValue)
		{
			InputSystem.settings.backgroundBehavior = _bg.Value;
		}
		_bg = null;
	}

	public static void KeysDown(params Key[] keys)
	{
		ListenUnfocused();
		InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
	}

	public static void KeysUp()
	{
		if (Keyboard.current != null)
		{
			InputSystem.QueueStateEvent(Keyboard.current, default(KeyboardState));
		}
		if (Mouse.current != null)
		{
			InputSystem.QueueStateEvent(Mouse.current, new MouseState
			{
				position = Mouse.current.position.ReadValue()
			});
		}
	}

	public static void MouseDown(MouseButton button)
	{
		ListenUnfocused();
		Mouse current = Mouse.current;
		MouseState mouseState = new MouseState
		{
			position = current.position.ReadValue()
		};
		InputSystem.QueueStateEvent(current, mouseState.WithButton(button));
	}

	public static void CrouchKey(PlayerWalkingControls w, float v)
	{
		FieldInfo fieldInfo = ((w != null) ? typeof(PlayerWalkingControls).GetField("crouchInput") : null);
		if (fieldInfo != null)
		{
			fieldInfo.SetValue(w, (fieldInfo.FieldType == typeof(bool)) ? ((object)(v > 0f)) : ((object)v));
		}
		bool flag = v > 0f;
		if (flag != _crouchKey)
		{
			_crouchKey = flag;
			if (flag)
			{
				KeysDown(Key.LeftCtrl);
			}
			else
			{
				KeysUp();
			}
		}
	}

	public static IEnumerator Tap(Key key, int frames = 3)
	{
		KeysDown(key);
		for (int i = 0; i < frames; i++)
		{
			yield return null;
		}
		KeysUp();
		yield return null;
		yield return null;
	}

	public static bool PressPickUp()
	{
		return Hovered()?.Interact(InteractionType.PickUp) ?? false;
	}

	public static string RayReport(float dist = 5f)
	{
		Camera main = Camera.main;
		if (main == null)
		{
			return "no camera";
		}
		int layerMask = (1 << LayerMask.NameToLayer("Default")) | (1 << LayerMask.NameToLayer("Ship")) | (1 << LayerMask.NameToLayer("Interactable")) | (1 << LayerMask.NameToLayer("WorldObject"));
		RaycastHit[] array = new RaycastHit[32];
		int num = ClientScene.PhysicsScene.Raycast(main.transform.position, main.transform.forward, array, dist, layerMask);
		if (num == 0)
		{
			return "the ray hits nothing within " + dist + " m";
		}
		return string.Join("; ", (from h in array.Take(num)
			orderby h.distance
			select h.collider.name + " (tag " + h.collider.tag + ", layer " + LayerMask.LayerToName(h.collider.gameObject.layer) + ", " + h.distance.ToString("F2") + " m, trigger " + h.collider.isTrigger + ")").ToArray());
	}

	public static string Describe(IInteractableObject h)
	{
		if (h == null)
		{
			return "nothing";
		}
		Component component = h as Component;
		string obj = ((component != null) ? (component.GetType().Name + " '" + component.name + "'") : h.GetType().Name);
		string text = ((h.Interactions != null) ? string.Join("/", h.Interactions.Select((PartInteractionConfig i) => i.type.ToString()).ToArray()) : "");
		return obj + " [" + text + "]";
	}

	public void Aim(Quaternion camLocal)
	{
		PlayerLookControls playerLookControls = UnityEngine.Object.FindFirstObjectByType<PlayerLookControls>();
		if (!(playerLookControls == null))
		{
			uint num = (uint)Refl.Get(playerLookControls, "_currentSpaceId");
			playerLookControls.Rotation = ((num == Ship.RelativeSpaceId) ? camLocal : Svc.Get<IWorldTransposeClient>().Rotation(Ship.RelativeSpaceId, num, camLocal));
		}
	}

	public IEnumerator Shot(string name, Quaternion aim, int settleFrames = 30)
	{
		Texture2D tex = null;
		yield return Grab(name, aim, delegate(Texture2D t)
		{
			tex = t;
		}, settleFrames);
		UnityEngine.Object.Destroy(tex);
	}

	public IEnumerator Grab(string name, Quaternion aim, Action<Texture2D> got, int settleFrames = 30)
	{
		for (int i = 0; i < settleFrames; i++)
		{
			Aim(aim);
			yield return null;
		}
		yield return new WaitForEndOfFrame();
		Texture2D texture2D = ScreenCapture.CaptureScreenshotAsTexture();
		if (name != null)
		{
			Save(name, texture2D);
		}
		got(texture2D);
	}

	public static IEnumerator Screen(string name)
	{
		yield return new WaitForEndOfFrame();
		Texture2D texture2D = ScreenCapture.CaptureScreenshotAsTexture();
		Save(name, texture2D);
		UnityEngine.Object.Destroy(texture2D);
	}

	public static void Save(string name, Texture2D tex)
	{
		string text = Path.Combine(MelonEnvironment.UserDataDirectory, "DemoVerify", "shots");
		Directory.CreateDirectory(text);
		File.WriteAllBytes(Path.Combine(text, name + ".png"), tex.EncodeToPNG());
	}

	public static float Diff(Texture2D a, Texture2D b, Rect r)
	{
		if (a.width != b.width || a.height != b.height)
		{
			return 1f;
		}
		Color32[] pixels = a.GetPixels32();
		Color32[] pixels2 = b.GetPixels32();
		int num = Mathf.Clamp((int)(r.xMin * (float)a.width), 0, a.width - 1);
		int num2 = Mathf.Clamp((int)(r.xMax * (float)a.width), num + 1, a.width);
		int num3 = Mathf.Clamp((int)(r.yMin * (float)a.height), 0, a.height - 1);
		int num4 = Mathf.Clamp((int)(r.yMax * (float)a.height), num3 + 1, a.height);
		double num5 = 0.0;
		int num6 = 0;
		for (int i = num3; i < num4; i++)
		{
			for (int j = num; j < num2; j++)
			{
				Color32 color = pixels[i * a.width + j];
				Color32 color2 = pixels2[i * a.width + j];
				num5 += (double)(Math.Abs(color.r - color2.r) + Math.Abs(color.g - color2.g) + Math.Abs(color.b - color2.b));
				num6 += 3;
			}
		}
		if (num6 != 0)
		{
			return (float)(num5 / (double)num6 / 255.0);
		}
		return 0f;
	}

	public static int Changed(Texture2D a, Texture2D b, Rect r, int threshold = 40)
	{
		if (a.width != b.width || a.height != b.height)
		{
			return int.MaxValue;
		}
		Color32[] pixels = a.GetPixels32();
		Color32[] pixels2 = b.GetPixels32();
		int num = Mathf.Clamp((int)(r.xMin * (float)a.width), 0, a.width - 1);
		int num2 = Mathf.Clamp((int)(r.xMax * (float)a.width), num + 1, a.width);
		int num3 = Mathf.Clamp((int)(r.yMin * (float)a.height), 0, a.height - 1);
		int num4 = Mathf.Clamp((int)(r.yMax * (float)a.height), num3 + 1, a.height);
		int num5 = 0;
		for (int i = num3; i < num4; i++)
		{
			for (int j = num; j < num2; j++)
			{
				Color32 color = pixels[i * a.width + j];
				Color32 color2 = pixels2[i * a.width + j];
				if (Math.Abs(color.r - color2.r) > threshold || Math.Abs(color.g - color2.g) > threshold || Math.Abs(color.b - color2.b) > threshold)
				{
					num5++;
				}
			}
		}
		return num5;
	}

	public Vector3 OnScreen(Vector3 local)
	{
		Camera main = Camera.main;
		if (main == null)
		{
			return new Vector3(-1f, -1f, -1f);
		}
		return main.WorldToViewportPoint(ClientWorld(local));
	}

	public Vector3 ClientWorld(Vector3 local)
	{
		IShipsClientProvider shipsClientProvider = Svc.Get<IShipsClientProvider>();
		if (shipsClientProvider != null && shipsClientProvider.TryGetShipVisualTransform(Ship.Id, out var shipTransform) && shipTransform != null)
		{
			return shipTransform.TransformPoint(local);
		}
		return World(local);
	}
}
