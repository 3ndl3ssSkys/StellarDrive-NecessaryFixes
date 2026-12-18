using System;
using System.Collections.Generic;
using System.Reflection;
using Core.Values;
using Players.LocalClient;
using Players.LocalClient.Controls;
using Players.LocalClient.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SDMod.Common;

public class ModMenu
{
	public string Title;

	public Rect Window;

	public Action<ModMenu> Draw;

	public Action OnClosed;

	public bool TextFocused;

	public bool HoldMovement;

	public bool Passive;

	public string HintText = "ESC to close";

	public float Width = 460f;

	public float Height = 360f;

	private readonly int _id;

	private readonly List<MonoBehaviour> _suppressed = new List<MonoBehaviour>();

	private readonly List<MonoBehaviour> _movement = new List<MonoBehaviour>();

	private CursorLockMode _prevLock;

	private bool _prevVisible;

	private static GUISkin _skin;

	private static GUIStyle _title;

	private static GUIStyle _hint;

	private static GUIStyle _note;

	private static Color _line = new Color(0.35f, 0.78f, 1f, 1f);

	private static readonly List<Texture2D> _textures = new List<Texture2D>();

	private static bool _warm;

	private static bool _paletteFound;

	private static int _warmScene = -1;

	private const string Glyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?()[]{}-+=*/%'\"<>_#@&";

	private static Transform _player;

	public bool IsOpen { get; private set; }

	public static Color LineColor
	{
		get
		{
			EnsureSkin();
			return _line;
		}
	}

	public static GUIStyle Hint
	{
		get
		{
			EnsureSkin();
			return _hint;
		}
	}

	public static GUIStyle Note
	{
		get
		{
			EnsureSkin();
			return _note;
		}
	}

	public static GUIStyle TitleStyle
	{
		get
		{
			EnsureSkin();
			return _title;
		}
	}

	public ModMenu(string title, int id)
	{
		Title = title;
		_id = id;
	}

	public void Open()
	{
		if (!IsOpen)
		{
			IsOpen = true;
			float num = Mathf.Min(Width, (float)Screen.width - 60f);
			float num2 = Mathf.Min(Height, (float)Screen.height - 60f);
			Window = new Rect(((float)Screen.width - num) * 0.5f, ((float)Screen.height - num2) * 0.5f, num, num2);
			if (!Passive)
			{
				_prevLock = Cursor.lockState;
				_prevVisible = Cursor.visible;
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
				Suppress(on: true);
			}
		}
	}

	public void Close()
	{
		if (!IsOpen)
		{
			return;
		}
		IsOpen = false;
		TextFocused = false;
		GUIUtility.keyboardControl = 0;
		if (Passive)
		{
			try
			{
				OnClosed?.Invoke();
				return;
			}
			catch (Exception ex)
			{
				Log.Warn("menu close: " + ex.Message);
				return;
			}
		}
		Suppress(on: false);
		Cursor.lockState = _prevLock;
		Cursor.visible = _prevVisible;
		ReloadGameControls();
		try
		{
			OnClosed?.Invoke();
		}
		catch (Exception ex2)
		{
			Log.Warn("menu close: " + ex2.Message);
		}
	}

	public void Update()
	{
		if (!IsOpen || Passive)
		{
			return;
		}
		foreach (MonoBehaviour item in _suppressed)
		{
			if (item != null && item.enabled)
			{
				item.enabled = false;
			}
		}
		bool flag = TextFocused || HoldMovement;
		foreach (MonoBehaviour item2 in _movement)
		{
			if (item2 != null && item2.enabled == flag)
			{
				item2.enabled = !flag;
			}
		}
		if (Cursor.lockState != CursorLockMode.None)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
		{
			Close();
		}
	}

	public void OnGUI()
	{
		WarmUp();
		if (IsOpen)
		{
			GUI.depth = -100;
			GUISkin skin = GUI.skin;
			EnsureSkin();
			GUI.skin = _skin;
			Window = GUI.Window(_id, Window, DrawWindow, GUIContent.none);
			GUI.skin = skin;
		}
	}

	private void DrawWindow(int id)
	{
		Outline(new Rect(0f, 0f, Window.width, Window.height), 2f, _line);
		GUILayout.Space(4f);
		GUILayout.BeginHorizontal();
		GUILayout.Label(Title, _title);
		GUILayout.FlexibleSpace();
		GUILayout.Label(HintText, _hint);
		GUILayout.EndHorizontal();
		GUILayout.Space(4f);
		try
		{
			Draw?.Invoke(this);
		}
		catch (Exception ex)
		{
			GUILayout.Label("error: " + ex.Message);
			Log.Once("menu-" + Title, "menu draw: " + ex);
		}
		GUI.DragWindow(new Rect(0f, 0f, 10000f, 28f));
	}

	public string TextField(string name, string value, int max)
	{
		GUI.SetNextControlName(name);
		string result = GUILayout.TextField(value ?? "", max);
		TextFocused = GUI.GetNameOfFocusedControl() == name;
		return result;
	}

	public static void WarmUp()
	{
		if (Event.current == null || Event.current.type != EventType.Repaint)
		{
			return;
		}
		int num = SceneManager.GetActiveScene().handle;
		if (_warm && (_paletteFound || num == _warmScene))
		{
			return;
		}
		_warmScene = num;
		if (!_paletteFound && _skin != null)
		{
			foreach (Texture2D texture in _textures)
			{
				if (texture != null)
				{
					UnityEngine.Object.Destroy(texture);
				}
			}
			_textures.Clear();
			_skin = null;
		}
		EnsureSkin();
		GUIContent content = new GUIContent("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?()[]{}-+=*/%'\"<>_#@&");
		GUIStyle[] array = new GUIStyle[7] { _skin.label, _skin.button, _skin.textField, _skin.box, _title, _hint, _note };
		for (int i = 0; i < array.Length; i++)
		{
			array[i]?.CalcSize(content);
		}
		_warm = true;
	}

	private static Transform PlayerRoot()
	{
		if (_player != null)
		{
			return _player;
		}
		PlayerLookControls playerLookControls = UnityEngine.Object.FindFirstObjectByType<PlayerLookControls>();
		_player = ((playerLookControls != null) ? playerLookControls.transform.root : null);
		return _player;
	}

	private void Suppress(bool on)
	{
		if (!on)
		{
			foreach (MonoBehaviour item3 in _suppressed)
			{
				if (item3 != null)
				{
					item3.enabled = true;
				}
			}
			foreach (MonoBehaviour item4 in _movement)
			{
				if (item4 != null)
				{
					item4.enabled = true;
				}
			}
			_suppressed.Clear();
			_movement.Clear();
			return;
		}
		_suppressed.Clear();
		_movement.Clear();
		Off<PlayerLookControls>();
		Off<PlayerPrimaryActionControl>();
		Off<PlayerSecondaryActionControl>();
		Off<PlayerTertiaryControl>();
		Off<PlayerScrollControl>();
		Off<PlayerToolSelectionControls>();
		Off<PlayerInteractionControl>();
		Off<PlayerObjectInteractionDetector>();
		Off<PlayerChatControl>();
		Off<PlayerInventoryControl>();
		Off<PlayerGuideControl>();
		Off<PlayerEscapeControl>();
		Transform transform = PlayerRoot();
		if (transform != null)
		{
			_movement.AddRange(transform.GetComponentsInChildren<PlayerWalkingControls>(includeInactive: true));
			_movement.AddRange(transform.GetComponentsInChildren<PlayerCheatFlyControls>(includeInactive: true));
			return;
		}
		PlayerWalkingControls[] array = UnityEngine.Object.FindObjectsByType<PlayerWalkingControls>(FindObjectsSortMode.None);
		foreach (PlayerWalkingControls item in array)
		{
			_movement.Add(item);
		}
		PlayerCheatFlyControls[] array2 = UnityEngine.Object.FindObjectsByType<PlayerCheatFlyControls>(FindObjectsSortMode.None);
		foreach (PlayerCheatFlyControls item2 in array2)
		{
			_movement.Add(item2);
		}
	}

	private void Off<T>() where T : MonoBehaviour
	{
		Transform transform = PlayerRoot();
		T[] array = ((transform != null) ? transform.GetComponentsInChildren<T>(includeInactive: true) : UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None));
		foreach (T val in array)
		{
			if (!(val == null) && val.enabled)
			{
				val.enabled = false;
				_suppressed.Add(val);
			}
		}
	}

	public static void ReloadGameControls()
	{
		try
		{
			MethodInfo method = typeof(PlayerControlsActivator).GetMethod("ReloadEnabledScripts", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (!(method == null))
			{
				PlayerControlsActivator[] array = UnityEngine.Object.FindObjectsByType<PlayerControlsActivator>(FindObjectsSortMode.None);
				foreach (PlayerControlsActivator obj in array)
				{
					method.Invoke(obj, (method.GetParameters().Length == 0) ? null : new object[method.GetParameters().Length]);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Once("reload-controls", "could not reload controls: " + ex.Message);
		}
	}

	private static void EnsureSkin()
	{
		if (_skin != null)
		{
			return;
		}
		Color c = new Color(0.04f, 0.07f, 0.1f, 0.95f);
		Color color = new Color(0.85f, 0.92f, 1f, 1f);
		Color textColor = Color.white;
		try
		{
			GameColorPalette[] array = Resources.FindObjectsOfTypeAll<GameColorPalette>();
			if (array != null && array.Length != 0)
			{
				_paletteFound = true;
				_line = array[0].uiLineColor;
				c = array[0].uiBackgroundColor;
				color = array[0].uiTextColor;
				textColor = array[0].uiTextColorSelected;
			}
		}
		catch
		{
		}
		c.a = Mathf.Max(c.a, 0.94f);
		_skin = UnityEngine.Object.Instantiate(GUI.skin);
		_skin.hideFlags = HideFlags.DontSave;
		_skin.window.normal.background = Tex(c);
		_skin.window.onNormal.background = _skin.window.normal.background;
		_skin.window.padding = new RectOffset(12, 12, 10, 10);
		_skin.box.normal.background = Tex(Fade(_line, 0.09f));
		_skin.box.normal.textColor = color;
		_skin.button.normal.background = Tex(Fade(_line, 0.22f));
		_skin.button.hover.background = Tex(Fade(_line, 0.45f));
		_skin.button.active.background = Tex(Fade(_line, 0.7f));
		_skin.button.onNormal.background = _skin.button.active.background;
		_skin.button.normal.textColor = color;
		_skin.button.hover.textColor = textColor;
		_skin.button.active.textColor = textColor;
		_skin.button.onNormal.textColor = textColor;
		_skin.button.padding = new RectOffset(10, 10, 6, 6);
		_skin.button.fontSize = 14;
		_skin.label.normal.textColor = color;
		_skin.label.wordWrap = true;
		_skin.label.fontSize = 14;
		_skin.textField.normal.background = Tex(Fade(Color.black, 0.45f));
		_skin.textField.focused.background = _skin.textField.normal.background;
		_skin.textField.normal.textColor = textColor;
		_skin.textField.focused.textColor = textColor;
		_skin.textField.padding = new RectOffset(6, 6, 5, 5);
		_skin.textField.fontSize = 14;
		_skin.textArea.normal.background = _skin.textField.normal.background;
		_skin.textArea.focused.background = _skin.textField.normal.background;
		_skin.textArea.normal.textColor = textColor;
		_skin.textArea.focused.textColor = textColor;
		_skin.toggle.normal.textColor = color;
		_skin.toggle.onNormal.textColor = textColor;
		_skin.scrollView.normal.background = Tex(Fade(Color.black, 0.18f));
		_title = new GUIStyle(_skin.label)
		{
			fontSize = 17,
			fontStyle = FontStyle.Bold,
			wordWrap = false
		};
		_title.normal.textColor = Color.Lerp(_line, Color.white, 0.55f);
		_hint = new GUIStyle(_skin.label)
		{
			fontSize = 11,
			wordWrap = false,
			alignment = TextAnchor.MiddleRight
		};
		_hint.normal.textColor = Fade(color, 0.6f);
		_note = new GUIStyle(_skin.label)
		{
			fontSize = 12,
			wordWrap = true,
			alignment = TextAnchor.UpperLeft
		};
		_note.normal.textColor = Fade(color, 0.7f);
	}

	public static Color Fade(Color c, float a)
	{
		c.a = a;
		return c;
	}

	public static Texture2D Tex(Color c)
	{
		Texture2D texture2D = new Texture2D(4, 4, TextureFormat.RGBA32, mipChain: false);
		texture2D.hideFlags = HideFlags.DontSave;
		Color[] array = new Color[16];
		for (int i = 0; i < 16; i++)
		{
			array[i] = c;
		}
		texture2D.SetPixels(array);
		texture2D.Apply();
		_textures.Add(texture2D);
		return texture2D;
	}

	public static void Outline(Rect r, float w, Color c)
	{
		Color color = GUI.color;
		GUI.color = c;
		Texture2D whiteTexture = Texture2D.whiteTexture;
		GUI.DrawTexture(new Rect(r.x, r.y, r.width, w), whiteTexture);
		GUI.DrawTexture(new Rect(r.x, r.yMax - w, r.width, w), whiteTexture);
		GUI.DrawTexture(new Rect(r.x, r.y, w, r.height), whiteTexture);
		GUI.DrawTexture(new Rect(r.xMax - w, r.y, w, r.height), whiteTexture);
		GUI.color = color;
	}
}
