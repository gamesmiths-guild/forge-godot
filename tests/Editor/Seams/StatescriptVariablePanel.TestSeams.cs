// Copyright © Gamesmiths Guild.

#if TOOLS
using System.Linq;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <content>
/// Entry points used by the editor test suite to drive the variables panel the way its controls do.
/// </content>
/// <remarks>
/// A partial of the shipping panel, kept under <c>tests/</c> so it compiles only for this repository's own Debug
/// builds and never reaches an installed copy of the plugin.
/// </remarks>
internal sealed partial class StatescriptVariablePanel
{
	/// <summary>
	/// Changes a variable's initial value through the recording path its value editor uses.
	/// </summary>
	/// <param name="variableName">The variable to change.</param>
	/// <param name="value">The new initial value.</param>
	internal void TestOnlySetVariableValue(string variableName, Variant value)
	{
		StatescriptGraphVariable? variable = _graph?.Variables.FirstOrDefault(x => x.VariableName == variableName);
		if (variable is not null)
		{
			SetVariableValue(variable, value);
		}
	}

	/// <summary>
	/// Presses a variable's name button, which selects it.
	/// </summary>
	/// <param name="variableName">The variable to select.</param>
	internal void TestOnlySelectVariable(string variableName)
	{
		_variableList!.FindChildren("*", owned: false).OfType<Button>()
			.Single(x => x.HasMeta(VariableNameButtonMetaKey)
				&& x.GetMeta(VariableNameButtonMetaKey).AsString() == variableName)
			.ButtonPressed = true;
	}

	/// <summary>
	/// Presses a variable's remove button.
	/// </summary>
	/// <param name="variableName">The variable to remove.</param>
	internal void TestOnlyRemoveVariable(string variableName)
	{
		int index = _graph!.Variables.ToList().FindIndex(x => x.VariableName == variableName);

		_variableList!.FindChildren("*", owned: false).OfType<Button>()
			.Single(x => x.HasMeta(VariableIndexMetaKey) && x.GetMeta(VariableIndexMetaKey).AsInt32() == index)
			.EmitSignal(BaseButton.SignalName.Pressed);
	}
}
#endif
