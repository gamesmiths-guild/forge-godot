// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Cues;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// The values a cue was played with, as GDScript reads them.
/// </summary>
[GlobalClass]
[Icon("uid://din7fexs0x53h")]
public partial class ForgeCueParameters : RefCounted
{
	public int Magnitude => Parameters.Magnitude;

	public float NormalizedMagnitude => Parameters.NormalizedMagnitude;

	public GodotObject? Source => ScriptValues.ToObject(Parameters.Source);

	internal CueParameters Parameters { get; init; }

	internal static ForgeCueParameters? From(CueParameters? parameters)
	{
		return parameters.HasValue ? new ForgeCueParameters { Parameters = parameters.Value } : null;
	}
}
