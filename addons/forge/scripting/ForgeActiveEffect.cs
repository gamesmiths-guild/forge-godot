// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Nodes;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An effect active on an entity, as GDScript holds it.
/// </summary>
[GlobalClass]
public partial class ForgeActiveEffect : RefCounted
{
	public bool IsValid => Handle.IsValid;

	public int StackCount => Handle.StackCount;

	public int Level => Handle.Level;

	public ForgeEntity? Owner => Handle.Effect?.Ownership.Owner as ForgeEntity;

	public ForgeEntity? Source => Handle.Effect?.Ownership.Source as ForgeEntity;

	internal ActiveEffectHandle Handle { get; private set; } = null!;

	public void Remove()
	{
		Handle.Target?.EffectsManager.RemoveEffect(Handle);
	}

	internal static ForgeActiveEffect? From(ActiveEffectHandle? handle)
	{
		return handle is null ? null : new ForgeActiveEffect { Handle = handle };
	}
}
