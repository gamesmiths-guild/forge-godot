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

		public ScriptCalculator(Resource script)
		{
			_script = script;
			AddCaptures(this, script);
		}

		public override float CalculateBaseMagnitude(
			Effect effect,
			IForgeEntity target,
			EffectEvaluatedData? effectEvaluatedData)
		{
			return _script.Call(_calculate, new ForgeCalculatorContext
			{
				Effect = effect,
				TargetEntity = target,
				EvaluatedData = effectEvaluatedData,
				Capture = index => CaptureAttributeMagnitude(
					AttributesToCapture[index],
					effect,
					target,
					effectEvaluatedData),
			}).AsSingle();
		}
	}
}
