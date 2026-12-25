// Copyright © Gamesmiths Guild.

using System;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Tags;
using GdUnit4;
using Godot;

namespace Gamesmiths.Forge.Godot.Tests.Nodes;

[TestSuite]
public class ForgeNetworkOverlayTests
{
	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	[TestCase]
	public void The_tag_report_lists_the_tags_sent_most_sent_first()
	{
		var tagsManager = new TagsManager(["effect.fire", "effect.wet", "state.awake"]);
		var writer = new BitWriter();
		var fire = Tag.RequestTag(tagsManager, "effect.fire");
		var wet = Tag.RequestTag(tagsManager, "effect.wet");

		Tag.NetSerialize(tagsManager, fire, writer);
		Tag.NetSerialize(tagsManager, wet, writer);
		Tag.NetSerialize(tagsManager, wet, writer);

		string[] lines = ForgeNetworkOverlay.TagUsageReport(tagsManager).Split('\n');

		lines.Should().HaveCount(3, "a tag never sent is left out");
		lines[0].Should().Contain("forge/networking/commonly_replicated_tags");
		lines[1].Trim().Should().Be("2  effect.wet");
		lines[2].Trim().Should().Be("1  effect.fire");
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_overlay_answers_to_the_keys_set_on_it()
	{
		var overlay = new ForgeNetworkOverlay
		{
			ToggleKey = Key.F9,
			ConditionerKey = Key.F10,
			TagReportKey = Key.F11,
		};

		WithOverlay(overlay, session =>
		{
			Press(Key.F3).Should().BeFalse("the game can use the key itself");
			Press(Key.F4).Should().BeFalse("the game can use the key itself");
			Press(Key.F5).Should().BeFalse("the game can use the key itself");
			Readout(overlay).Visible.Should().BeFalse();
			session.LatencyMs.Should().Be(0);

			Press(Key.F9).Should().BeTrue();
			Press(Key.F10).Should().BeTrue();
			Press(Key.F11).Should().BeTrue();
			Readout(overlay).Visible.Should().BeTrue();
			session.LatencyMs.Should().Be(50);
		});
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_key_set_for_two_actions_does_both()
	{
		var overlay = new ForgeNetworkOverlay { ToggleKey = Key.F4 };

		WithOverlay(overlay, session =>
		{
			Press(Key.F4).Should().BeTrue();

			Readout(overlay).Visible.Should().BeTrue();
			session.LatencyMs.Should().Be(50);
		});
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_overlay_without_keys_takes_none()
	{
		var overlay = new ForgeNetworkOverlay
		{
			ShownAtStart = true,
			ToggleKey = Key.None,
			ConditionerKey = Key.None,
			TagReportKey = Key.None,
		};

		WithOverlay(overlay, session =>
		{
			// A key the system can't name arrives as None.
			foreach (Key key in new[] { Key.F3, Key.F4, Key.F5, Key.None })
			{
				Press(key).Should().BeFalse();
			}

			Readout(overlay).Visible.Should().BeTrue();
			session.LatencyMs.Should().Be(0);
		});
	}

	[TestCase]
	[RequireGodotRuntime]
	public void The_overlay_names_the_keys_it_answers_to()
	{
		var overlay = new ForgeNetworkOverlay { ShownAtStart = true, ToggleKey = Key.F9, TagReportKey = Key.None };

		WithOverlay(overlay, _ =>
		{
			overlay._Process(0);

			Readout(overlay).Text.Should().EndWith("\nF9 hides this, F4 cycles the conditioner");
		});
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_release_build_shows_no_overlay_and_leaves_its_keys_to_the_game()
	{
		var overlay = new ForgeNetworkOverlay { IsDebugBuild = false, ShownAtStart = true };

		WithOverlay(overlay, session =>
		{
			overlay.GetChildCount().Should().Be(0);
			overlay.IsProcessing().Should().BeFalse("there's no text to refresh");

			foreach (Key key in new[] { Key.F3, Key.F4, Key.F5 })
			{
				Press(key).Should().BeFalse();
			}

			session.LatencyMs.Should().Be(0);
		});
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_overlay_kept_in_a_release_build_works_without_the_conditioner()
	{
		var overlay = new ForgeNetworkOverlay { IsDebugBuild = false, KeepInRelease = true };

		WithOverlay(overlay, session =>
		{
			session.HasConditioner = false;

			Press(Key.F3).Should().BeTrue();
			Press(Key.F4).Should().BeFalse("there's nothing for it to cycle");
			overlay._Process(0);

			Readout(overlay).Visible.Should().BeTrue();
			Readout(overlay).Text.Should().EndWith("\nF3 hides this, F5 prints the tags sent")
				.And.NotContain("conditioner");
			session.LatencyMs.Should().Be(0);
		});
	}

	// Runs a test with the overlay and a session of its own in the tree.
	private static void WithOverlay(ForgeNetworkOverlay overlay, Action<ForgeNetworkSession> test)
	{
		var session = new ForgeNetworkSession();
		overlay.Session = session;
		Root.AddChild(session);
		Root.AddChild(overlay);

		try
		{
			test(session);
		}
		finally
		{
			overlay.Free();
			session.Free();
		}
	}

	private static Label Readout(ForgeNetworkOverlay overlay)
	{
		return overlay.GetNode<Label>("Readout");
	}

	// Presses a key, and tells whether something took it before the game could.
	private static bool Press(Key key)
	{
		Root.PushInput(new InputEventKey { Keycode = key, Pressed = true });
		return Root.IsInputHandled();
	}
}
