// Copyright © Gamesmiths Guild.

using System;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Networking.Replication;

namespace Gamesmiths.Forge.Godot.Core.Statescript.Providers;

/// <summary>
/// How the built-in aim data travels to the client whose player aims.
/// </summary>
internal static class AimDataCodecs
{
	public static (string Key, Type Type, ActivationDataCodec Codec)[] All { get; } =
	[
		(
			"forge.aim_3d",
			typeof(AimActivationData),
			ActivationDataCodec.For(
				static (writer, aim) =>
				{
					ScriptContextCodecs.WriteVector3(writer, aim.Origin);
					ScriptContextCodecs.WriteVector3(writer, aim.Direction);
					ScriptContextCodecs.WriteVector3(writer, aim.TargetPoint);
				},
				static reader => new AimActivationData(
					ScriptContextCodecs.ReadVector3(reader),
					ScriptContextCodecs.ReadVector3(reader),
					ScriptContextCodecs.ReadVector3(reader)))),
		(
			"forge.aim_2d",
			typeof(AimActivationData2D),
			ActivationDataCodec.For(
				static (writer, aim) =>
				{
					ScriptContextCodecs.WriteVector2(writer, aim.Origin);
					ScriptContextCodecs.WriteVector2(writer, aim.Direction);
					ScriptContextCodecs.WriteVector2(writer, aim.TargetPoint);
				},
				static reader => new AimActivationData2D(
					ScriptContextCodecs.ReadVector2(reader),
					ScriptContextCodecs.ReadVector2(reader),
					ScriptContextCodecs.ReadVector2(reader)))),
	];
}
