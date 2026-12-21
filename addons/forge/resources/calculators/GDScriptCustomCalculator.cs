// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Calculator;
using Gamesmiths.Forge.Effects.Magnitudes;
using Gamesmiths.Forge.Godot.Scripting;
using Godot;
using Godot.Collections;

namespace Gamesmiths.Forge.Godot.Resources.Calculators;

/// <summary>
/// A <see cref="ForgeCustomCalculator"/> written in GDScript: <see cref="Calculator"/> holds a resource whose script
/// extends <c>ForgeCalculatorScript</c>, and this forwards each calculation to its <c>_calculate</c>.
/// </summary>
[Tool]
[GlobalClass]
[Icon("uid://b3mnlhfvbttw0")]
public partial class GDScriptCustomCalculator : ForgeCustomCalculator
{
	private static readonly StringName _captures = "_captures";

	[Export(PropertyHint.ResourceType, "ForgeCalculatorScript")]
	public Resource? Calculator { get; set; }

	public override CustomModifierMagnitudeCalculator GetCustomCalculatorClass()
	{
		return new ScriptCalculator(Calculator!);
	}

	/// <summary>
	/// Declares the attributes a calculator or execution script captured with <c>capture_attribute</c>.
	/// </summary>
	/// <param name="calculator">The calculator to declare them on.</param>
	/// <param name="script">The script that captured them.</param>
	internal static void AddCaptures(CustomCalculator calculator, Resource script)
	{
		foreach (Dictionary capture in script.Get(_captures).AsGodotArray<Dictionary>())
		{
			calculator.AttributesToCapture.Add(new AttributeCaptureDefinition(
				capture["attribute"].AsString(),
				(AttributeCaptureSource)capture["source"].AsInt32(),
				capture["snapshot"].AsBool()));
		}
	}

	private sealed class ScriptCalculator : CustomModifierMagnitudeCalculator
	{
		private static readonly StringName _calculate = "_calculate";

		private readonly Resource _script;
		private readonly ForgeCalculatorContext _context;
		private bool _calling;

		public ScriptCalculator(Resource script)
		{
			_script = script;
			AddCaptures(this, script);
			_context = NewContext();
		}

		public override float CalculateBaseMagnitude(
			Effect effect,
			IForgeEntity target,
			EffectEvaluatedData? effectEvaluatedData)
		{
			// One context serves every call, but a call the script sets off in the middle of its own gets one of its
			// own.
			bool outermost = !_calling;
			ForgeCalculatorContext context = outermost ? _context : NewContext();
			context.Effect = effect;
			context.TargetEntity = target;
			context.EvaluatedData = effectEvaluatedData;
			_calling = true;

			try
			{
				return _script.Call(_calculate, context).AsSingle();
			}
			finally
			{
				// The context outlives the call, so it lets go of the entity.
				context.Effect = null!;
				context.TargetEntity = null!;
				context.EvaluatedData = null;
				_calling = !outermost;
			}
		}

		private ForgeCalculatorContext NewContext()
		{
			var context = new ForgeCalculatorContext();
			context.Capture = index => CaptureAttributeMagnitude(
				AttributesToCapture[index],
				context.Effect,
				context.TargetEntity,
				context.EvaluatedData);
			return context;
		}
	}
}
