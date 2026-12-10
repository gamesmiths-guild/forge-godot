// Copyright © Gamesmiths Guild.

using System;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Nodes;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// What a <c>ForgeCalculatorScript</c> reads while it calculates a magnitude for one application of its effect.
/// </summary>
[GlobalClass]
public partial class ForgeCalculatorContext : RefCounted
{
	public ForgeEntity? Owner => Effect.Ownership.Owner as ForgeEntity;

	public ForgeEntity? Source => Effect.Ownership.Source as ForgeEntity;

	public ForgeEntity? Target => TargetEntity as ForgeEntity;

	public int Level => Effect.Level;

	internal Effect Effect { get; init; } = null!;

	internal IForgeEntity TargetEntity { get; init; } = null!;

	internal EffectEvaluatedData? EvaluatedData { get; init; }

	internal Func<int, int> Capture { get; init; } = null!;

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
	/// <returns>The data, or <see langword="null"/> when it was applied without any, or with typed data from
	/// C#.</returns>
	public Variant GetContextData()
	{
		return EvaluatedData?.TryGetContextData(out Variant data) == true ? data : default;
	}
}
