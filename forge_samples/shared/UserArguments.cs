// Copyright © Gamesmiths Guild.

using System;
using Godot;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// Reads the samples' arguments, the ones after Godot's own <c>--</c>.
/// </summary>
public static class UserArguments
{
	/// <summary>
	/// Gets the value of an argument given as <c>name=value</c>.
	/// </summary>
	/// <param name="name">The argument's name, such as <c>--port</c>.</param>
	/// <returns>The value, or <see langword="null"/> when the argument isn't there.</returns>
	public static string? Value(string name)
	{
		string prefix = name + "=";
		string? argument = Array.Find(
			OS.GetCmdlineUserArgs(),
			x => x.StartsWith(prefix, StringComparison.Ordinal));
		return argument?[prefix.Length..];
	}
}
