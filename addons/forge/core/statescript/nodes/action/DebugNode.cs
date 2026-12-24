// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Globalization;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Godot;

namespace Gamesmiths.Forge.Godot.Core.Statescript.Nodes.Action;

/// <summary>
/// Action node that resolves an input value of any supported type and prints it through
/// <see cref="GD.Print(params Variant[])"/>.
/// Useful for validating resolver chains while testing Statescript graphs in the editor.
/// </summary>
/// <remarks>
/// The configuration is captured through field initializers (not a constructor body) on purpose: the base node
/// constructor invokes <see cref="DefineParameters"/>, so these fields must already be assigned when it runs. Field
/// initializers execute before the base constructor; a constructor body would run too late.
/// </remarks>
/// <param name="valueType">The type of the value to be debugged.</param>
/// <param name="isArray">Indicates whether the value is an array.</param>
/// <param name="objectTypeId">The ID of the object type, if applicable.</param>
[StatescriptCategory("Interop")]
public sealed class DebugNode(
	StatescriptVariableType valueType = StatescriptVariableType.Int,
	bool isArray = false,
	string objectTypeId = "") : ActionNode
{
	private readonly StatescriptVariableType _valueType = valueType;
	private readonly string _objectTypeId = objectTypeId ?? string.Empty;
	private readonly bool _isArray = isArray;

	/// <inheritdoc/>
	public override string Description => "Prints the resolved input value to the Godot console for debugging.";

	/// <inheritdoc/>
	protected override void DefineParameters(
		List<InputProperty> inputProperties,
		List<OutputVariable> outputVariables)
	{
		Type clrType;
		if (!string.IsNullOrEmpty(_objectTypeId)
			&& StatescriptObjectVariableTypeRegistry.TryGet(
				_objectTypeId,
				out StatescriptObjectVariableType? descriptor))
		{
			clrType = _isArray ? descriptor.ArrayClrType : descriptor.ClrType;
		}
		else
		{
			clrType = _isArray
				? StatescriptVariableTypeConverter.ToSystemArrayType(_valueType)
				: StatescriptVariableTypeConverter.ToSystemType(_valueType);
		}

		inputProperties.Add(new InputProperty("Value", clrType));
	}

	/// <inheritdoc/>
	protected override void Execute(GraphContext graphContext)
	{
		StringKey boundName = InputProperties[0].BoundName;

		if (!string.IsNullOrEmpty(_objectTypeId)
			&& StatescriptObjectVariableTypeRegistry.TryGet(
				_objectTypeId,
				out StatescriptObjectVariableType? descriptor))
		{
			if (graphContext.TryResolveObjectArray(boundName, descriptor.ClrType, out object?[]? objectValues))
			{
				GD.Print("[Statescript Debug] ", FormatObjectArray(descriptor, objectValues));
				return;
			}

			if (graphContext.TryResolveObject(boundName, descriptor.ClrType, out object? objectValue))
			{
				GD.Print("[Statescript Debug] ", descriptor.FormatDebugValue(objectValue));
				return;
			}

			GD.Print("[Statescript Debug] <unresolved>");
			return;
		}

		if (graphContext.TryResolveArray(boundName, out Variant128[]? values))
		{
			GD.Print("[Statescript Debug] ", FormatArray(values));
			return;
		}

		if (graphContext.TryResolveVariant(boundName, out Variant128 value))
		{
			GD.Print("[Statescript Debug] ", FormatValue(value));
			return;
		}

		GD.Print("[Statescript Debug] <unresolved>");
	}

	private static string FormatObjectArray(StatescriptObjectVariableType descriptor, object?[]? values)
	{
		if (values is null || values.Length == 0)
		{
			return "[]";
		}

		string[] formatted = new string[values.Length];
		for (int i = 0; i < values.Length; i++)
		{
			formatted[i] = descriptor.FormatDebugValue(values[i]);
		}

		return $"[{string.Join(", ", formatted)}]";
	}

	private string FormatValue(Variant128 value)
	{
		return _valueType switch
		{
			StatescriptVariableType.Bool => value.AsBool().ToString(),
			StatescriptVariableType.Byte => value.AsByte().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.SByte => value.AsSByte().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Char => value.AsChar().ToString(),
			StatescriptVariableType.Decimal => value.AsDecimal().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Double => value.AsDouble().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Float => value.AsFloat().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Int => value.AsInt().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.UInt => value.AsUInt().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Long => value.AsLong().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.ULong => value.AsULong().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Short => value.AsShort().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.UShort => value.AsUShort().ToString(
				CultureInfo.InvariantCulture),
			StatescriptVariableType.Vector2 => value.AsVector2().ToString(),
			StatescriptVariableType.Vector3 => value.AsVector3().ToString(),
			StatescriptVariableType.Vector4 => value.AsVector4().ToString(),
			StatescriptVariableType.Plane => value.AsPlane().ToString(),
			StatescriptVariableType.Quaternion => value.AsQuaternion().ToString(),
			_ => Convert.ToHexString(value.ToBytes()),
		};
	}

	private string FormatArray(Variant128[] values)
	{
		if (values.Length == 0)
		{
			return "[]";
		}

		string[] formatted = new string[values.Length];
		for (int i = 0; i < values.Length; i++)
		{
			formatted[i] = FormatValue(values[i]);
		}

		return $"[{string.Join(", ", formatted)}]";
	}
}
