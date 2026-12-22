// Copyright © Gamesmiths Guild.

using System;
using System.Linq;
using Gamesmiths.Forge.Godot.Core;
using Godot;

namespace Gamesmiths.Forge.Example;

public partial class QuitScene : Node
{
	public override void _EnterTree()
	{
		// Every demo has a QuitScene, and package installs don't ship the repository's project.godot input map.
		AddMissingAction(
			"move_up",
			KeyEvent(Key.W),
			KeyEvent(Key.Up),
			ButtonEvent(JoyButton.DpadUp),
			AxisEvent(JoyAxis.LeftY, -1));
		AddMissingAction(
			"move_down",
			KeyEvent(Key.S),
			KeyEvent(Key.Down),
			ButtonEvent(JoyButton.DpadDown),
			AxisEvent(JoyAxis.LeftY, 1));
		AddMissingAction(
			"move_left",
			KeyEvent(Key.A),
			KeyEvent(Key.Left),
			ButtonEvent(JoyButton.DpadLeft),
			AxisEvent(JoyAxis.LeftX, -1));
		AddMissingAction(
			"move_right",
			KeyEvent(Key.D),
			KeyEvent(Key.Right),
			ButtonEvent(JoyButton.DpadRight),
			AxisEvent(JoyAxis.LeftX, 1));
		AddMissingAction("wait", KeyEvent(Key.Space));
		AddMissingAction(
			"skill_1", new InputEventMouseButton { ButtonIndex = MouseButton.Left, Device = -1 }, KeyEvent(Key.Key1));
		AddMissingAction("skill_2", KeyEvent(Key.Key2), KeyEvent(Key.Space));
		AddMissingAction("skill_3", KeyEvent(Key.Key3));
		AddMissingAction("interact", KeyEvent(Key.E));
		AddMissingAction(
			"rewind",
			KeyEvent(Key.Backspace),
			new InputEventMouseButton { ButtonIndex = MouseButton.Right, Device = -1 });
		AddMissingAction("replay", KeyEvent(Key.R));
		AddMissingAction("prediction_check", KeyEvent(Key.P));
		AddMissingAction("fire", MouseEvent(MouseButton.Left));
		AddMissingAction("alt_fire", MouseEvent(MouseButton.Right));
		AddMissingAction("jump", KeyEvent(Key.Space));
		AddMissingAction("weapon_1", KeyEvent(Key.Key1));
		AddMissingAction("weapon_2", KeyEvent(Key.Key2));
		AddMissingAction("weapon_3", KeyEvent(Key.Key3));
		AddMissingAction("weapon_4", KeyEvent(Key.Key4));
		AddMissingAction("weapon_5", KeyEvent(Key.Key5));
		AddMissingAction("weapon_next", MouseEvent(MouseButton.WheelDown));
		AddMissingAction("weapon_previous", MouseEvent(MouseButton.WheelUp));
		AddMissingAction("scoreboard", KeyEvent(Key.Tab));

		// The rewind and networked demos' entities read their input through Forge's settings rather than the input map.
		AddMissingSetting(
			ForgeSettings.InputActionsSetting,
			"skill_1",
			"skill_2",
			"interact",
			"skill_3",
			"fire",
			"alt_fire",
			"jump",
			"weapon_1",
			"weapon_2",
			"weapon_3",
			"weapon_4",
			"weapon_5",
			"weapon_next",
			"weapon_previous");
		AddMissingSetting(ForgeSettings.InputVectorsSetting, "move_left, move_right, move_up, move_down");
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("ui_cancel"))
		{
			GetTree().Root.GetNodeOrNull<Main>("Main")?.ReturnToHub();
		}
	}

	private static void AddMissingAction(StringName action, params InputEvent[] events)
	{
		if (InputMap.HasAction(action))
		{
			return;
		}

		InputMap.AddAction(action, 0.2f);

		foreach (InputEvent inputEvent in events)
		{
			InputMap.ActionAddEvent(action, inputEvent);
		}
	}

	private static void AddMissingSetting(string setting, params string[] values)
	{
		string[] current = ProjectSettings.GetSetting(setting, Array.Empty<string>()).AsStringArray();
		string[] missing = [.. values.Except(current)];

		if (missing.Length > 0)
		{
			ProjectSettings.SetSetting(setting, (string[])[.. current, .. missing]);
		}
	}

	private static InputEventKey KeyEvent(Key key)
	{
		return new InputEventKey { PhysicalKeycode = key, Device = -1 };
	}

	private static InputEventMouseButton MouseEvent(MouseButton button)
	{
		return new InputEventMouseButton { ButtonIndex = button, Device = -1 };
	}

	private static InputEventJoypadButton ButtonEvent(JoyButton button)
	{
		return new InputEventJoypadButton { ButtonIndex = button, Device = -1 };
	}

	private static InputEventJoypadMotion AxisEvent(JoyAxis axis, float value)
	{
		return new InputEventJoypadMotion { Axis = axis, AxisValue = value, Device = -1 };
	}
}
