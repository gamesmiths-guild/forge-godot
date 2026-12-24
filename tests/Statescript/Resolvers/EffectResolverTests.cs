// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using FluentAssertions;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Properties;
using Gamesmiths.Forge.Tags;
using GdUnit4;
using ForgeGraph = Gamesmiths.Forge.Statescript.Graph;

namespace Gamesmiths.Forge.Godot.Tests.Statescript.Resolvers;

/// <summary>
/// The Effect resolver sets the SetByCaller magnitudes authored on it on every effect it builds.
/// </summary>
[TestSuite]
public class EffectResolverTests
{
	private const string DamageTag = "set_by_caller.damage";

	[TestCase]
	[RequireGodotRuntime]
	public void An_effect_is_built_with_its_caller_magnitudes()
	{
		EffectResolverResource resource = WithDamage(12.5);
		resource.Effect = new ForgeEffectData();

		resource.TryBuildObjectResolver(new ForgeGraph(), out IObjectResolver? resolver).Should().BeTrue();

		CheckDamage(((IObjectResolver<Effect>)resolver!).Resolve(new GraphContext())!, 12.5f);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Every_effect_of_an_array_gets_the_caller_magnitudes()
	{
		EffectResolverResource resource = WithDamage(12.5);
		resource.IsArray = true;
		resource.Effects = [new ForgeEffectData(), new ForgeEffectData()];

		resource.TryBuildArrayResolver(new ForgeGraph(), out _, out IObjectArrayResolver? resolver).Should().BeTrue();

		Effect[] effects = ((IObjectArrayResolver<Effect>)resolver!).ResolveArray(new GraphContext());

		effects.Should().HaveCount(2);

		foreach (Effect effect in effects)
		{
			CheckDamage(effect, 12.5f);
		}
	}

	// The second row is one just added in the editor, still without a tag.
	private static EffectResolverResource WithDamage(double magnitude)
	{
		return new EffectResolverResource
		{
			SetByCallerTags = [DamageTag, string.Empty],
			SetByCallerMagnitudes =
			[
				new VariantResolverResource { Value = magnitude },
				new VariantResolverResource { Value = 1.0 },
			],
		};
	}

	private static void CheckDamage(Effect effect, float expected)
	{
		effect.DataTag.Should().Equal(new Dictionary<Tag, float>
		{
			[Tag.RequestTag(ForgeManagers.Instance.TagsManager, DamageTag)] = expected,
		});
	}
}
