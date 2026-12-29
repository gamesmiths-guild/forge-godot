// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Resources.Abilities;

namespace Gamesmiths.Forge.Godot.Tests.Helpers;

/// <summary>
/// An ability behavior resource whose behavior records what each entity's run was activated with, and runs on. The
/// client of the entity's player runs it too.
/// </summary>
internal sealed partial class RecordingDataBehavior : ForgeAbilityBehavior
{
	public Dictionary<IForgeEntity, object?> Received { get; } = [];

	public override IAbilityBehavior GetBehavior()
	{
		return new DataBehavior(this);
	}

	private sealed class DataBehavior(RecordingDataBehavior owner) : ISnapshotAbilityBehavior
	{
		private readonly RecordingDataBehavior _owner = owner;

		public void OnStarted(AbilityBehaviorContext context)
		{
			_owner.Received[context.Owner] = context.UntypedData;
		}

		public void OnEnded(AbilityBehaviorContext context)
		{
		}

		public object? CaptureSnapshot()
		{
			return null;
		}

		public void RestoreSnapshot(object? snapshot)
		{
		}

		public void DropRun()
		{
		}
	}
}
