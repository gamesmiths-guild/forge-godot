// Copyright © Gamesmiths Guild.

using System;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// A GDScript handler subscribed to an entity's events or attribute changes, until it is cancelled.
/// </summary>
[GlobalClass]
[Icon("uid://dpgys4en541ep")]
public partial class ForgeSubscription : RefCounted
{
	private static readonly StringName _fired = "fired";

	private bool _cancelled;

	internal Action OnCancel { get; set; } = null!;

	public void Cancel()
	{
		_cancelled = true;
		OnCancel();
	}

	// The handler stays a Variant and is connected by the engine: Godot can't marshal a GDScript lambda or a bound
	// callable into a C# Callable, and calls it as empty.
	internal static ForgeSubscription For(Variant handler)
	{
		var subscription = new ForgeSubscription();
		subscription.AddUserSignal(_fired);
		subscription.Call(GodotObject.MethodName.Connect, _fired, handler);
		return subscription;
	}

	internal void Fire(params Variant[] args)
	{
		// A dispatch already under way still reaches a handler cancelled during it.
		if (_cancelled)
		{
			return;
		}

		EmitSignal(_fired, args);
	}
}
