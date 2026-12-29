// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Modifiers;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// What a <c>ForgeExecutionScript</c> reads and writes while it evaluates one application of its effect.
/// </summary>
[GlobalClass]
[Icon("uid://dy874wbbpsewt")]
public partial class ForgeExecutionContext : ForgeCalculatorContext
{
	internal List<ModifierEvaluatedData> Modifiers { get; set; } = null!;

	/// <summary>
	/// Changes one of the target's attributes as a result of the execution.
	/// </summary>
	/// <param name="attribute">The attribute's key.</param>
	/// <param name="operation">A <c>ForgeExecutionScript.Operation</c>.</param>
	/// <param name="magnitude">The amount.</param>
	public void AddModifier(string attribute, int operation, float magnitude)
	{
		Modifiers.Add(new ModifierEvaluatedData(
			TargetEntity.Attributes[attribute],
			(ModifierOperation)operation,
			magnitude));
	}
}
