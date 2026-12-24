// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Godot.Resources.Attributes;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// The attributes of a set built from a <see cref="ForgeAttributeSetDefinition"/>, as its
/// <c>ForgeAttributeSetScript</c> hooks read and change them. Attributes are named as in the definition, such as
/// <c>"Health"</c>, in any case.
/// </summary>
[GlobalClass]
[Icon("uid://c78cte75gqea0")]
public partial class ForgeAttributes : RefCounted
{
	internal DefinedAttributeSet AttributeSet { get; init; } = null!;

	/// <summary>
	/// Gets an attribute's current value, with every modifier on it.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <returns>The value.</returns>
	public int GetValue(string attribute)
	{
		return AttributeSet.Find(attribute).CurrentValue;
	}

	/// <summary>
	/// Gets an attribute's base value, without the modifiers of effects that last.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <returns>The value.</returns>
	public int GetBaseValue(string attribute)
	{
		return AttributeSet.Find(attribute).BaseValue;
	}

	/// <summary>
	/// Gets an attribute's minimum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <returns>The minimum.</returns>
	public int GetMin(string attribute)
	{
		return AttributeSet.Find(attribute).Min;
	}

	/// <summary>
	/// Gets an attribute's maximum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <returns>The maximum.</returns>
	public int GetMax(string attribute)
	{
		return AttributeSet.Find(attribute).Max;
	}

	/// <summary>
	/// Sets an attribute's base value, clamped to its minimum and maximum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <param name="value">The value.</param>
	public void SetBaseValue(string attribute, int value)
	{
		DefinedAttributeSet.SetBaseValue(AttributeSet.Find(attribute), value);
	}

	/// <summary>
	/// Adds to an attribute's base value, clamped to its minimum and maximum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <param name="value">How much to add, or take away when negative.</param>
	public void AddToBaseValue(string attribute, int value)
	{
		DefinedAttributeSet.AddToBaseValue(AttributeSet.Find(attribute), value);
	}

	/// <summary>
	/// Sets an attribute's minimum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <param name="value">The minimum.</param>
	public void SetMinValue(string attribute, int value)
	{
		DefinedAttributeSet.SetMinValue(AttributeSet.Find(attribute), value);
	}

	/// <summary>
	/// Sets an attribute's maximum.
	/// </summary>
	/// <param name="attribute">The attribute's name.</param>
	/// <param name="value">The maximum.</param>
	public void SetMaxValue(string attribute, int value)
	{
		DefinedAttributeSet.SetMaxValue(AttributeSet.Find(attribute), value);
	}
}
