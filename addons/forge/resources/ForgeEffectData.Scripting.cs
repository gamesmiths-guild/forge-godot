// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Scripting;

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
	public ForgeEffectSpec CreateEffect(ForgeEntity? owner, ForgeEntity? source, int level)
	{
		return new ForgeEffectSpec { Effect = new Effect(GetEffectData(), new EffectOwnership(owner, source), level) };
	}
}
