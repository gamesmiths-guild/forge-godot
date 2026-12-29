// Copyright © Gamesmiths Guild.

using System;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// What a <c>ForgeCalculatorScript</c> reads while it calculates a magnitude for one application of its effect. It
/// holds for the call only: the next call reuses it.
/// </summary>
[GlobalClass]
[Icon("uid://b3mnlhfvbttw0")]
public partial class ForgeCalculatorContext : RefCounted
{
	public GodotObject? Owner => ScriptValues.ToObject(Effect.Ownership.Owner);

	public GodotObject? Source => ScriptValues.ToObject(Effect.Ownership.Source);

	public GodotObject? Target => ScriptValues.ToObject(TargetEntity);

	public int Level => Effect.Level;

	internal Effect Effect { get; set; } = null!;

	internal IForgeEntity TargetEntity { get; set; } = null!;

	internal EffectEvaluatedData? EvaluatedData { get; set; }

	internal Func<int, int> Capture { get; set; } = null!;

	/// <summary>
	/// Reads an attribute the script captured.
	/// </summary>
	/// <param name="capture">What <c>capture_attribute</c> returned for it.</param>
	/// <returns>The attribute's value, with the effect's own pending changes to it included.</returns>
	public int GetCapturedValue(int capture)
	{
		return Capture(capture);
	}

	/// <summary>
	/// Gets the data the effect was applied with from GDScript.
	/// </summary>
	/// <returns>The data, converted for GDScript when it was applied from C#, or <see langword="null"/> when it was
	/// applied without any.</returns>
	public Variant GetContextData()
	{
		return ScriptValues.ToVariant(EvaluatedData?.UntypedContextData);
	}
}
