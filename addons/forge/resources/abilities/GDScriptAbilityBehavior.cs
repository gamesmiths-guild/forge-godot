// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Tags;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Abilities;

/// <summary>
/// A <see cref="ForgeAbilityBehavior"/> written in GDScript: <see cref="Behavior"/> holds a resource whose script
/// extends <c>ForgeAbilityScript</c>, and every instance of the ability runs its own copy of it. Activation data of any
/// type reaches the script converted for GDScript, so the aim an input binding builds arrives as a dictionary with
/// <c>origin</c>, <c>direction</c> and <c>target_point</c>. An event trigger only fires on events raised with a
/// <see cref="Variant"/> payload, as GDScript raises them.
/// </summary>
/// <remarks>
/// <para>GDScript cannot extend a C# class, so this bridges the two: it forwards the ability's callbacks to the
/// script's <c>_on_started</c>, <c>_on_ended</c>, <c>_on_update</c> and <c>_on_fixed_update</c>.</para>
/// <para>A script whose <c>_is_predicted</c> returns <see langword="true"/> runs as an
/// <see cref="ISnapshotAbilityBehavior"/>: entity snapshots capture it through <c>_capture_snapshot</c>, so a client
/// predicts it and a rewind brings it back. Any other script runs on the server alone.</para>
/// </remarks>
[Tool]
[GlobalClass]
[Icon("uid://bcx7anhepqfmd")]
public partial class GDScriptAbilityBehavior : ForgeAbilityBehavior
{
	private static readonly StringName _isPredicted = "_is_predicted";

	[Export(PropertyHint.ResourceType, "ForgeAbilityScript")]
	public Resource? Behavior { get; set; }

	public override IAbilityBehavior GetBehavior()
	{
		Resource script = Behavior!.DuplicateDeep(DeepDuplicateMode.None);
		return script.Call(_isPredicted).AsBool() ? new PredictedScriptBehavior(script) : new ScriptBehavior(script);
	}

	public override AbilityTriggerData CreateEventTrigger(Tag triggerTag, int priority)
	{
		return AbilityTriggerData.ForEvent<Variant>(triggerTag, priority);
	}

	private class ScriptBehavior(Resource script) : IAbilityBehavior<Variant>
	{
		private static readonly StringName _onStarted = "_on_started";
		private static readonly StringName _onEnded = "_on_ended";
		private static readonly StringName _onUpdate = "_on_update";
		private static readonly StringName _onFixedUpdate = "_on_fixed_update";

		private Variant _data;

		protected Resource Script { get; } = script;

		public void OnStarted(AbilityBehaviorContext context)
		{
			OnStarted(context, ScriptValues.ToVariant(context.UntypedData));
		}

		public void OnStarted(AbilityBehaviorContext context, Variant data)
		{
			_data = data;
			Script.Call(_onStarted, new ForgeAbilityContext { Context = context, Data = data });
		}

		public void OnEnded(AbilityBehaviorContext context)
		{
			Script.Call(_onEnded, new ForgeAbilityContext { Context = context, Data = _data });
		}

		public void OnUpdate(double deltaTime)
		{
			Script.Call(_onUpdate, deltaTime);
		}

		public void OnFixedUpdate(double deltaTime)
		{
			Script.Call(_onFixedUpdate, deltaTime);
		}
	}

	private sealed class PredictedScriptBehavior(Resource script) : ScriptBehavior(script), ISnapshotAbilityBehavior
	{
		private static readonly StringName _captureSnapshot = "_capture_snapshot";
		private static readonly StringName _restoreSnapshot = "_restore_snapshot";
		private static readonly StringName _dropRun = "_drop_run";
		private static readonly StringName _onRestoreDetach = "_on_restore_detach";
		private static readonly StringName _onRestoreAttach = "_on_restore_attach";

		public object? CaptureSnapshot()
		{
			return Script.Call(_captureSnapshot);
		}

		public void RestoreSnapshot(object? snapshot)
		{
			Script.Call(_restoreSnapshot, (Variant)snapshot!);
		}

		public void DropRun()
		{
			Script.Call(_dropRun);
		}

		public void OnRestoreDetach()
		{
			Script.Call(_onRestoreDetach);
		}

		public void OnRestoreAttach()
		{
			Script.Call(_onRestoreAttach);
		}
	}
}
