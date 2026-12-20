// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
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

		foreach (ForgeEntity entity in _entered)
		{
			if (IsInstanceValid(entity))
			{
				entity.AdvanceMissedStep(tick, delta);
			}
		}

		_entered.Clear();
		ForgeManagers.Instance.EndTick();
	}

	internal static void Entered(ForgeEntity entity)
	{
		_entered.Add(entity);
	}
}
