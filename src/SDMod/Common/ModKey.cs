using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SDMod.Common;

public sealed class ModKey
{
	public readonly string Name;

	public readonly string Label;

	public readonly string Default;

	public string After;

	public readonly InputAction Action;

	internal readonly MelonPreferences_Entry<string> Saved;

	private int _sampled = -9;

	private int _downFrame = -9;

	private int _upFrame = -9;

	private bool _was;

	public bool Down
	{
		get
		{
			Sample();
			return _downFrame == Time.frameCount;
		}
	}

	public bool Held
	{
		get
		{
			Sample();
			return _was;
		}
	}

	public bool Up
	{
		get
		{
			Sample();
			return _upFrame == Time.frameCount;
		}
	}

	public string Path => Action.bindings[0].effectivePath;

	public string Shown => Action.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions);

	internal ModKey(string name, string label, string def, InputAction action, MelonPreferences_Entry<string> saved)
	{
		Name = name;
		Label = label;
		Default = def;
		Action = action;
		Saved = saved;
	}

	private void Sample()
	{
		int frameCount = Time.frameCount;
		if (_sampled == frameCount)
		{
			return;
		}
		ModKeys.KeepOn();
		bool flag = Action.enabled && Action.IsPressed();
		if (_sampled == frameCount - 1)
		{
			if (flag && !_was)
			{
				_downFrame = frameCount;
			}
			if (!flag && _was)
			{
				_upFrame = frameCount;
			}
		}
		_sampled = frameCount;
		_was = flag;
	}

	public void Bind(string path)
	{
		bool enabled = Action.enabled;
		Action.Disable();
		if (string.IsNullOrEmpty(path) || path == Default)
		{
			Action.RemoveAllBindingOverrides();
		}
		else
		{
			Action.ApplyBindingOverride(0, path);
		}
		if (enabled)
		{
			Action.Enable();
		}
		if (Saved.Value != Path)
		{
			Saved.Value = Path;
			MelonPreferences.Save();
		}
	}
}
