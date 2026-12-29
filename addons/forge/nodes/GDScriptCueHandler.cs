// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Cues;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;

namespace Gamesmiths.Forge.Godot.Nodes;

/// <summary>
/// A cue handler written in GDScript: <see cref="Handler"/> holds a resource whose script extends
/// <c>ForgeCueScript</c>, and this node forwards its cue's callbacks to it.
/// </summary>
/// <remarks>
/// GDScript cannot extend a C# class, so this bridges the two. The script receives the handler node, to add instances
/// to the scene, and only hears of cues played on a live target.
/// </remarks>
[GlobalClass]
[Icon("uid://cvaor4djqjkv7")]
public partial class GDScriptCueHandler : ForgeCueHandler
{
	private static readonly StringName _onApply = "_on_apply";
	private static readonly StringName _onExecute = "_on_execute";
	private static readonly StringName _onUpdate = "_on_update";
	private static readonly StringName _onRemove = "_on_remove";

	private Resource? _handler;

	[Export(PropertyHint.ResourceType, "ForgeCueScript")]
	public Resource? Handler { get; set; }

	public override void _Ready()
	{
		base._Ready();

		// A copy, so two handlers sharing one script resource keep their state apart.
		_handler = Handler?.DuplicateDeep(Resource.DeepDuplicateMode.None);
	}

#pragma warning disable CA1707, IDE1006, SA1300 // Identifiers should not contain underscores
	public override void _CueOnApply(IForgeEntity forgeEntity, CueParameters? parameters)
	{
		_handler?.Call(
			_onApply,
			this,
			Variant.From(ScriptValues.ToObject(forgeEntity)),
			Variant.From(ForgeCueParameters.From(parameters)));
	}

	public override void _CueOnExecute(IForgeEntity forgeEntity, CueParameters? parameters)
	{
		_handler?.Call(
			_onExecute,
			this,
			Variant.From(ScriptValues.ToObject(forgeEntity)),
			Variant.From(ForgeCueParameters.From(parameters)));
	}

	public override void _CueOnUpdate(IForgeEntity forgeEntity, CueParameters? parameters)
	{
		_handler?.Call(
			_onUpdate,
			this,
			Variant.From(ScriptValues.ToObject(forgeEntity)),
			Variant.From(ForgeCueParameters.From(parameters)));
	}

	public override void _CueOnRemove(IForgeEntity forgeEntity, bool interrupted)
	{
		_handler?.Call(_onRemove, this, Variant.From(ScriptValues.ToObject(forgeEntity)), interrupted);
	}
#pragma warning restore CA1707, IDE1006, SA1300 // Identifiers should not contain underscores
}
