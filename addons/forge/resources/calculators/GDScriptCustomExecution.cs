// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Calculator;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Calculators;

/// <summary>
/// A <see cref="ForgeCustomExecution"/> written in GDScript: <see cref="Execution"/> holds a resource whose script
/// extends <c>ForgeExecutionScript</c>, and this forwards each evaluation to its <c>_execute</c>.
/// </summary>
[Tool]
[GlobalClass]
[Icon("uid://dy874wbbpsewt")]
public partial class GDScriptCustomExecution : ForgeCustomExecution
{
	[Export(PropertyHint.ResourceType, "ForgeExecutionScript")]
	public Resource? Execution { get; set; }

	public override CustomExecution GetExecutionClass()
	{
		return new ScriptExecution(Execution!);
	}

	private sealed class ScriptExecution : CustomExecution
	{
		private static readonly StringName _execute = "_execute";

		private readonly Resource _script;

		public ScriptExecution(Resource script)
		{
			_script = script;
			GDScriptCustomCalculator.AddCaptures(this, script);
		}

		public override ModifierEvaluatedData[] EvaluateExecution(
			Effect effect,
			IForgeEntity target,
			EffectEvaluatedData? effectEvaluatedData)
		{
			List<ModifierEvaluatedData> modifiers = [];

			_script.Call(_execute, new ForgeExecutionContext
			{
				Effect = effect,
				TargetEntity = target,
				EvaluatedData = effectEvaluatedData,
				Modifiers = modifiers,
				Capture = index => CaptureAttributeMagnitude(
					AttributesToCapture[index],
					effect,
					target,
					effectEvaluatedData),
			});

			return [.. modifiers];
		}
	}
}
