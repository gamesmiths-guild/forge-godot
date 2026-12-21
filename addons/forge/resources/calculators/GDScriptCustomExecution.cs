// Copyright © Gamesmiths Guild.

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
		private readonly ForgeExecutionContext _context;
		private bool _calling;

		public ScriptExecution(Resource script)
		{
			_script = script;
			GDScriptCustomCalculator.AddCaptures(this, script);
			_context = NewContext();
		}

		public override ModifierEvaluatedData[] EvaluateExecution(
			Effect effect,
			IForgeEntity target,
			EffectEvaluatedData? effectEvaluatedData)
		{
			// One context serves every call, but a call the script sets off in the middle of its own gets one of its
			// own.
			bool outermost = !_calling;
			ForgeExecutionContext context = outermost ? _context : NewContext();
			context.Effect = effect;
			context.TargetEntity = target;
			context.EvaluatedData = effectEvaluatedData;
			_calling = true;

			try
			{
				_script.Call(_execute, context);
				return [.. context.Modifiers];
			}
			finally
			{
				// The context outlives the call, so it lets go of the entity.
				context.Effect = null!;
				context.TargetEntity = null!;
				context.EvaluatedData = null;
				context.Modifiers.Clear();
				_calling = !outermost;
			}
		}

		private ForgeExecutionContext NewContext()
		{
			var context = new ForgeExecutionContext { Modifiers = [] };
			context.Capture = index => CaptureAttributeMagnitude(
				AttributesToCapture[index],
				context.Effect,
				context.TargetEntity,
				context.EvaluatedData);
			return context;
		}
	}
}
