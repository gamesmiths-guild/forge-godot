// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// An effect active on an entity, as GDScript holds it.
/// </summary>
[GlobalClass]
[Icon("uid://cx1t7umbro6sb")]
public partial class ForgeActiveEffect : RefCounted
{
	public bool IsValid => Handle.IsValid;

	/// <summary>
	/// Gets the name of the effect's data, or an empty string once it is no longer active.
	/// </summary>
	public string Name => Handle.Effect?.EffectData.Name ?? string.Empty;

	/// <summary>
	/// Gets how long the effect has left, in seconds: -1 for an infinite effect, 0 once it is no longer active.
	/// </summary>
	public double RemainingDuration => Handle.RemainingDuration;

	/// <summary>
	/// Gets the effect's full duration, in seconds: -1 for an infinite effect, 0 once it is no longer active.
	/// </summary>
	public double TotalDuration => Handle.TotalDuration;

	public int StackCount => Handle.StackCount;

	public int Level => Handle.Level;

	public GodotObject? Owner => ScriptValues.ToObject(Handle.Effect?.Ownership.Owner);

	public GodotObject? Source => ScriptValues.ToObject(Handle.Effect?.Ownership.Source);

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
