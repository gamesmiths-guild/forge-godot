// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using Gamesmiths.Forge.Godot.Nodes;
using Godot;

namespace Gamesmiths.Forge.Godot.Core;

/// <summary>
/// The last node to run in every physics step: it moves the session clock to the next tick, or to the tick something
/// asked for with <see cref="ForgeManagers.SetNextTick"/>, once every entity has advanced the tick the step began.
/// </summary>
internal sealed partial class ForgeTickEnd : Node
{
	// The entities that entered during this step, which it may not have run.
	private static readonly List<ForgeEntity> _entered = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="ForgeTickEnd"/> class.
	/// </summary>
	public ForgeTickEnd()
	{
		ProcessPhysicsPriority = int.MaxValue;
		ProcessMode = ProcessModeEnum.Always;
	}

	/// <inheritdoc/>
	public override void _PhysicsProcess(double delta)
	{
		base._PhysicsProcess(delta);

		long tick = ForgeManagers.Instance.Clock.Tick;
		ExceptionDispatchInfo? failure = null;

		// By index: an entity spawned by one advancing here enters the list too. One that throws keeps neither the
		// others from advancing nor the clock from moving.
		for (var i = 0; i < _entered.Count; i++)
		{
			ForgeEntity entity = _entered[i];

			if (!IsInstanceValid(entity))
			{
				continue;
			}

			try
			{
				entity.AdvanceMissedStep(tick, delta);
			}
			catch (Exception exception)
			{
				failure ??= ExceptionDispatchInfo.Capture(exception);
			}
		}

		_entered.Clear();
		ForgeManagers.Instance.EndTick();
		failure?.Throw();
	}

	internal static void Entered(ForgeEntity entity)
	{
		_entered.Add(entity);
	}
}
