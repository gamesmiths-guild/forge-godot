// Copyright © Gamesmiths Guild.

using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Helpers;

/// <summary>
/// Keeps this machine's devices out of the tests.
/// </summary>
internal static class TestInput
{
	/// <summary>
	/// Takes every device off the project's input actions, so that only the test presses them.
	/// </summary>
	/// <remarks>
	/// Godot reads gamepads without a window too, so a stick someone holds would walk a test's player.
	/// </remarks>
	public static void DetachDevices()
	{
		foreach (StringName action in InputMap.GetActions())
		{
			Input.ActionRelease(action);
			InputMap.ActionEraseEvents(action);
		}
	}
}
