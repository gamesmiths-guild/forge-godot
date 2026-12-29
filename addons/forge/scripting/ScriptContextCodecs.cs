// Copyright © Gamesmiths Guild.

using System;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Networking.Replication;
using Godot;

namespace Gamesmiths.Forge.Godot.Scripting;

/// <summary>
/// How the data GDScript applies effects and activates abilities with travels: the C# types
/// <see cref="ForgeEffectSpec.ApplyTo"/> and <see cref="ForgeAbilityHandle.TryActivate"/> pass simple values as, and
/// <see cref="Variant"/> for the rest.
/// </summary>
internal static class ScriptContextCodecs
{
	public const string KeyPrefix = "forge.script.";

	public static (string Key, Type Type, EffectContextCodec Context, ActivationDataCodec Activation)[] All { get; } =
	[
		Entry("bool", (writer, value) => writer.WriteBool(value), reader => reader.ReadBool()),
		Entry("int", (writer, value) => writer.WriteVarInt(value), reader => (int)reader.ReadVarInt()),
		Entry("float", (writer, value) => writer.WriteFloat(value), reader => reader.ReadFloat()),
		Entry(
			"string",
			(writer, value) => writer.WriteString(value),
			reader => reader.ReadString(reader.BitsRemaining / 8)),
		Entry("vector2", WriteVector2, ReadVector2),
		Entry("vector3", WriteVector3, ReadVector3),
		Entry("variant", WriteVariant, ReadVariant),
	];

	internal static Variant ReadVariant(BitReader reader)
	{
		ulong length = reader.ReadVarUInt();

		// The other machine wrote the length, so it's checked before anything is allocated for it.
		if (length > (ulong)reader.BitsRemaining / 8)
		{
			throw new MalformedPacketException($"A value of {length} bytes is longer than its packet.");
		}

		byte[] bytes = new byte[length];
		reader.ReadBytes(bytes);
		return GD.BytesToVar(bytes);
	}

	internal static void WriteVector2(BitWriter writer, Vector2 value)
	{
		writer.WriteFloat(value.X);
		writer.WriteFloat(value.Y);
	}

	internal static Vector2 ReadVector2(BitReader reader)
	{
		return new Vector2(reader.ReadFloat(), reader.ReadFloat());
	}

	internal static void WriteVector3(BitWriter writer, Vector3 value)
	{
		writer.WriteFloat(value.X);
		writer.WriteFloat(value.Y);
		writer.WriteFloat(value.Z);
	}

	internal static Vector3 ReadVector3(BitReader reader)
	{
		return new Vector3(reader.ReadFloat(), reader.ReadFloat(), reader.ReadFloat());
	}

	private static (string Key, Type Type, EffectContextCodec Context, ActivationDataCodec Activation) Entry<TData>(
		string name,
		Action<BitWriter, TData> write,
		Func<BitReader, TData> read)
	{
		return (
			KeyPrefix + name,
			typeof(TData),
			EffectContextCodec.For(write, read),
			ActivationDataCodec.For(write, read));
	}

	private static void WriteVariant(BitWriter writer, Variant value)
	{
		byte[] bytes = GD.VarToBytes(value);
		writer.WriteVarUInt((ulong)bytes.Length);
		writer.WriteBytes(bytes);
	}
}
