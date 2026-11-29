// Copyright © Gamesmiths Guild.

using System.Linq;
using Godot;

namespace Gamesmiths.Forge.Example;

public partial class Main : Node
{
	private const string HubScenePath = "uid://c555ix6yk55jj";

	private Node? _currentScene;

	public override void _Ready()
	{
		ReturnToHub();

		// Exported games can't take a scene path on the command line, so a demo is picked by its folder's number.
		string? demo = UserArguments.Value("--demo");

		if (demo is null)
		{
			return;
		}

		PackedScene? scene = int.TryParse(demo, out int number) && _currentScene is Hub hub
			? hub.Demos.FirstOrDefault(x => x?.Scene?.ResourcePath.Contains($"/demos/{number:00}_") == true)?.Scene
			: null;

		if (scene is null)
		{
			GD.PushError($"There's no demo numbered {demo}.");
			return;
		}

		ChangeScene(scene);
	}

	public void ReturnToHub()
	{
		ChangeScene(HubScenePath);
	}

	public void ChangeScene(string scenePath)
	{
		ChangeScene(GD.Load<PackedScene>(scenePath));
	}

	public void ChangeScene(PackedScene scene)
	{
		_currentScene?.QueueFree();

		_currentScene = scene.Instantiate();

		if (_currentScene is Hub hub)
		{
			hub.DemoSelected += ChangeScene;
		}

		AddChild(_currentScene);
	}
}
