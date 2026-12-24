// Copyright © Gamesmiths Guild.

using Gamesmiths.Forge.Effects.Components;
using Godot;

namespace Gamesmiths.Forge.Godot.Resources.Components;

[Tool]
[GlobalClass]
[Icon("uid://bnj3nt4ymkt6p")]
public abstract partial class ForgeEffectComponent : Resource
{
	public abstract IEffectComponent GetComponent();
}
