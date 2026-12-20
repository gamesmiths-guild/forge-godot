// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources;

public partial class ForgeEffectData
{
	/// <summary>
	/// Makes an effect from this data, to set up and apply from GDScript.
	/// </summary>
	/// <param name="owner">The entity responsible for the effect.</param>
	/// <param name="source">The entity it comes from, such as a projectile, or the owner itself.</param>
	/// <param name="level">The effect's level.</param>
	/// <returns>The effect.</returns>
	public ForgeEffectSpec CreateEffect(GodotObject? owner, GodotObject? source, int level)
	{
		var ownership = new EffectOwnership(ScriptValues.ToEntity(owner), ScriptValues.ToEntity(source));
		return new ForgeEffectSpec { Effect = new Effect(GetEffectData(), ownership, level) };
	}
}
