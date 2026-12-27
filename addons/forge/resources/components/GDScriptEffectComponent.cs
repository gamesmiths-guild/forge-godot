// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Components;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Components;

/// <summary>
/// A <see cref="ForgeEffectComponent"/> written in GDScript: <see cref="Component"/> holds a resource whose script
/// extends <c>ForgeEffectComponentScript</c>, and this forwards each component callback to it. Each application that
/// stays active runs its own copy of the script.
/// </summary>
[Tool]
[GlobalClass]
[Icon("uid://bcx7anhepqfmd")]
public partial class GDScriptEffectComponent : ForgeEffectComponent
{
	[Export(PropertyHint.ResourceType, "ForgeEffectComponentScript")]
	public Resource? Component { get; set; }

	public override IEffectComponent GetComponent()
	{
		return new ScriptComponent(Component!);
	}

	private sealed class ScriptComponent(Resource script) : IEffectComponent
	{
		private static readonly StringName _canApplyEffect = "_can_apply_effect";
		private static readonly StringName _onActiveEffectAdded = "_on_active_effect_added";
		private static readonly StringName _onPostActiveEffectAdded = "_on_post_active_effect_added";
		private static readonly StringName _onActiveEffectUnapplied = "_on_active_effect_unapplied";
		private static readonly StringName _onActiveEffectChanged = "_on_active_effect_changed";
		private static readonly StringName _onOwnershipChanged = "_on_ownership_changed";
		private static readonly StringName _onEffectApplied = "_on_effect_applied";
		private static readonly StringName _onEffectExecuted = "_on_effect_executed";
		private static readonly StringName _captureSnapshot = "_capture_snapshot";
		private static readonly StringName _restoreSnapshot = "_restore_snapshot";
		private static readonly StringName _onRestoreDetach = "_on_restore_detach";
		private static readonly StringName _onRestoreAttach = "_on_restore_attach";

		public IEffectComponent CreateInstance()
		{
			return new ScriptComponent(script.DuplicateDeep(DeepDuplicateMode.None));
		}

		public bool CanApplyEffect(in IForgeEntity target, in Effect effect)
		{
			return script.Call(_canApplyEffect, Entity(target), Spec(effect)).AsBool();
		}

		public bool OnActiveEffectAdded(IForgeEntity target, in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			return script.Call(_onActiveEffectAdded, Entity(target), Active(activeEffectEvaluatedData)).AsBool();
		}

		public void OnPostActiveEffectAdded(
			IForgeEntity target,
			in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			script.Call(_onPostActiveEffectAdded, Entity(target), Active(activeEffectEvaluatedData));
		}

		public void OnActiveEffectUnapplied(
			IForgeEntity target,
			in ActiveEffectEvaluatedData activeEffectEvaluatedData,
			bool removed,
			EffectRemovalReason reason)
		{
			script.Call(
				_onActiveEffectUnapplied,
				Entity(target),
				Active(activeEffectEvaluatedData),
				removed,
				(int)reason);
		}

		public void OnActiveEffectChanged(IForgeEntity target, in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			script.Call(_onActiveEffectChanged, Entity(target), Active(activeEffectEvaluatedData));
		}

		public void OnOwnershipChanged(IForgeEntity target, in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			script.Call(_onOwnershipChanged, Entity(target), Active(activeEffectEvaluatedData));
		}

		public void OnEffectApplied(IForgeEntity target, in EffectEvaluatedData effectEvaluatedData)
		{
			script.Call(_onEffectApplied, Entity(target), Spec(effectEvaluatedData.Effect));
		}

		public void OnEffectExecuted(IForgeEntity target, in EffectEvaluatedData effectEvaluatedData)
		{
			script.Call(_onEffectExecuted, Entity(target), Spec(effectEvaluatedData.Effect));
		}

		public object? CaptureSnapshot()
		{
			return script.Call(_captureSnapshot);
		}

		public void RestoreSnapshot(object? snapshot)
		{
			script.Call(_restoreSnapshot, (Variant)snapshot!);
		}

		public void OnRestoreDetach(IForgeEntity target, in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			script.Call(_onRestoreDetach, Entity(target), Active(activeEffectEvaluatedData));
		}

		public void OnRestoreAttach(IForgeEntity target, in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			script.Call(_onRestoreAttach, Entity(target), Active(activeEffectEvaluatedData));
		}

		private static Variant Entity(IForgeEntity target)
		{
			return Variant.From(ScriptValues.ToObject(target));
		}

		private static ForgeEffectSpec Spec(Effect effect)
		{
			return new ForgeEffectSpec { Effect = effect };
		}

		private static ForgeActiveEffect Active(in ActiveEffectEvaluatedData activeEffectEvaluatedData)
		{
			return ForgeActiveEffect.From(activeEffectEvaluatedData.ActiveEffectHandle)!;
		}
	}
}
