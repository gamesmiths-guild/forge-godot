// Copyright © Gamesmiths Guild.

#if TOOLS
using System;
using System.Collections.Generic;
using System.Linq;
using Gamesmiths.Forge.Godot.Resources.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Godot;

namespace Gamesmiths.Forge.Godot.Editor.Statescript;

/// <summary>
/// A popup dialog for adding Statescript nodes to a graph. Features a search bar, categorized tree view, description
/// panel, and Create/Cancel buttons.
/// </summary>
[Tool]
internal sealed partial class StatescriptAddNodeDialog : ConfirmationDialog, ISerializationListener
{
	private const int DialogWidth = 244;
	private const int DialogHeight = 400;

	private static readonly string _exitNodeDescription = new ExitNode().Description;

	// The top level of the tree is the Statescript archetype, in a fixed order rather than alphabetical, because that
	// is the order the archetypes are usually reached for.
	private static readonly StatescriptNodeType[] _archetypeOrder =
	[
		StatescriptNodeType.Action,
		StatescriptNodeType.Condition,
		StatescriptNodeType.State,
		StatescriptNodeType.Flow,
	];

	private LineEdit? _searchBar;
	private MenuButton? _expandCollapseButton;
	private PopupMenu? _expandCollapsePopup;
	private Tree? _tree;
	private Label? _descriptionHeader;
	private RichTextLabel? _descriptionLabel;

	private bool _isFiltering;
	private bool _uiBuilt;
	private bool _signalsConnected;

	/// <summary>
	/// Raised when the user confirms node creation. The first argument is the selected
	/// <see cref="StatescriptNodeDiscovery.NodeTypeInfo"/> (null for Exit node), the second is the
	/// <see cref="StatescriptNodeType"/>, and the third is the graph-local position to place the node.
	/// </summary>
	public event Action<StatescriptNodeDiscovery.NodeTypeInfo?, StatescriptNodeType, Vector2>? NodeCreationRequested;

	/// <summary>
	/// Gets or sets the graph-local position where the new node should be placed.
	/// </summary>
	public Vector2 SpawnPosition { get; set; }

	public StatescriptAddNodeDialog()
	{
		Title = "Add Statescript Node";
		Exclusive = true;
		Unresizable = false;
		MinSize = EditorScale.Apply(new Vector2I(DialogWidth, DialogHeight));
		Size = EditorScale.Apply(new Vector2I(DialogWidth, DialogHeight));
		OkButtonText = "Create";
	}

	public override void _EnterTree()
	{
		base._EnterTree();
		ConnectSignals();
	}

	public override void _Ready()
	{
		base._Ready();

		Transient = true;
		TransientToFocused = true;

		BuildUI();
		PopulateTree();

		GetOkButton().Disabled = true;

		ConnectSignals();
	}

	public override void _ExitTree()
	{
		base._ExitTree();
		DisconnectSignals();
	}

	public void OnBeforeSerialize()
	{
		DisconnectSignals();
		NodeCreationRequested = null;
	}

	public void OnAfterDeserialize()
	{
		_signalsConnected = false;
		ConnectSignals();
	}

	/// <summary>
	/// Shows the dialog at the specified screen position, resets search and selection state.
	/// </summary>
	/// <param name="spawnPosition">The graph-local position where the node should be created.</param>
	/// <param name="screenPosition">The screen position to show the dialog at.</param>
	public void ShowAtPosition(Vector2 spawnPosition, Vector2I screenPosition)
	{
		SpawnPosition = spawnPosition;

		if (_isFiltering)
		{
			_searchBar?.Clear();
			PopulateTree();
		}
		else
		{
			_searchBar?.Clear();
		}

		_tree?.DeselectAll();
		GetOkButton().Disabled = true;
		UpdateDescription(null);

		Position = screenPosition;
		Size = EditorScale.Apply(new Vector2I(DialogWidth, DialogHeight));
		Popup();

		_searchBar?.GrabFocus();
	}

	private static string GetArchetypeName(StatescriptNodeType archetype)
	{
		return archetype switch
		{
			StatescriptNodeType.Action => "Action",
			StatescriptNodeType.Condition => "Condition",
			StatescriptNodeType.State => "State",
			StatescriptNodeType.Flow => "Flow",
			StatescriptNodeType.Entry => "Entry",
			StatescriptNodeType.Exit => "Exit",
			_ => archetype.ToString(),
		};
	}

	private static void SetAllCollapsed(TreeItem root, bool collapsed)
	{
		TreeItem? child = root.GetFirstChild();
		while (child is not null)
		{
			child.Collapsed = collapsed;
			SetAllCollapsed(child, collapsed);
			child = child.GetNext();
		}
	}

	private void BuildUI()
	{
		var vBox = new VBoxContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
		};

		AddChild(vBox);

		var searchHBox = new HBoxContainer();
		vBox.AddChild(searchHBox);

		_searchBar = new LineEdit
		{
			PlaceholderText = "Search...",
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			ClearButtonEnabled = true,
			RightIcon = EditorInterface.Singleton.GetEditorTheme().GetIcon("Search", "EditorIcons"),
		};

		searchHBox.AddChild(_searchBar);
		RegisterTextEnter(_searchBar);

		_expandCollapseButton = new MenuButton
		{
			Flat = true,
			Icon = EditorInterface.Singleton.GetEditorTheme().GetIcon("Tools", "EditorIcons"),
			TooltipText = "Options",
		};

		_expandCollapsePopup = _expandCollapseButton.GetPopup();
		_expandCollapsePopup.AddItem("Expand All", 0);
		_expandCollapsePopup.AddItem("Collapse All", 1);
		searchHBox.AddChild(_expandCollapseButton);

		_tree = new Tree
		{
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			HideRoot = true,
			SelectMode = Tree.SelectModeEnum.Single,
		};

		vBox.AddChild(_tree);

		_descriptionHeader = new Label
		{
			Text = "Description:",
		};

		vBox.AddChild(_descriptionHeader);

		_descriptionLabel = new RichTextLabel
		{
			BbcodeEnabled = true,
			ScrollActive = true,
			CustomMinimumSize = EditorScale.Apply(new Vector2(0, 70)),
		};

		vBox.AddChild(_descriptionLabel);

		_uiBuilt = true;
	}

	private void PopulateTree(string filter = "")
	{
		if (_tree is null)
		{
			return;
		}

		_isFiltering = !string.IsNullOrWhiteSpace(filter);
		_tree.Clear();
		TreeItem root = _tree.CreateItem();

		IReadOnlyList<StatescriptNodeDiscovery.NodeTypeInfo> discoveredTypes =
			StatescriptNodeDiscovery.GetPaletteNodeTypes();

		// The same matching as Godot's Quick Open dialog, so typos, word order and split words still find a node.
		Dictionary<string, float> scores = [];
		if (_isFiltering)
		{
			string[] names = [.. discoveredTypes.Select(typeInfo => typeInfo.DisplayName), "Exit", "Exit Node"];
			using var fuzzySearch = new FuzzySearch { MaxResults = names.Length };

			foreach (FuzzySearchMatch match in fuzzySearch.SearchAll(filter, names))
			{
				scores[match.Target] = match.Score;
			}
		}

		Dictionary<string, TreeItem> itemsByName = [];

		foreach (StatescriptNodeType archetype in _archetypeOrder)
		{
			// Best matches first within each group. OrderBy is stable, so the unfiltered order is kept.
			List<StatescriptNodeDiscovery.NodeTypeInfo> matches = [
				.. discoveredTypes
				.Where(typeInfo => typeInfo.NodeType == archetype
					&& (!_isFiltering || scores.ContainsKey(typeInfo.DisplayName)))
				.OrderByDescending(typeInfo => scores.GetValueOrDefault(typeInfo.DisplayName)),
			];

			if (matches.Count == 0)
			{
				continue;
			}

			TreeItem archetypeItem = CreateCategoryItem(root, GetArchetypeName(archetype));

			// Uncategorized nodes sit directly under the archetype, which keeps every core node exactly where it has
			// always been. Subject-matter subgroups follow, in alphabetical order.
			foreach (StatescriptNodeDiscovery.NodeTypeInfo typeInfo in matches.Where(
				typeInfo => typeInfo.Category.Length == 0))
			{
				itemsByName.TryAdd(typeInfo.DisplayName, CreateNodeItem(archetypeItem, typeInfo));
			}

			IEnumerable<string> subgroupNames = matches
				.Select(typeInfo => typeInfo.Category)
				.Where(category => category.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderBy(category => category, StringComparer.OrdinalIgnoreCase);

			foreach (string subgroupName in subgroupNames)
			{
				TreeItem subgroupItem = CreateCategoryItem(archetypeItem, subgroupName);

				foreach (StatescriptNodeDiscovery.NodeTypeInfo typeInfo in matches.Where(
					typeInfo => string.Equals(typeInfo.Category, subgroupName, StringComparison.OrdinalIgnoreCase)))
				{
					itemsByName.TryAdd(typeInfo.DisplayName, CreateNodeItem(subgroupItem, typeInfo));
				}
			}
		}

		if (!_isFiltering || scores.ContainsKey("Exit") || scores.ContainsKey("Exit Node"))
		{
			TreeItem exitItem = _tree.CreateItem(root);
			exitItem.SetText(0, "Exit");
			exitItem.SetMetadata(0, "__exit__");
			itemsByName.TryAdd("Exit", exitItem);
			itemsByName.TryAdd("Exit Node", exitItem);
		}

		SetAllCollapsed(root, !_isFiltering);

		UpdateDescription(null);

		// Selecting the best match lets Enter in the search bar create it.
		TreeItem? bestItem = itemsByName
			.Where(pair => scores.ContainsKey(pair.Key))
			.OrderByDescending(pair => scores[pair.Key])
			.Select(pair => pair.Value)
			.FirstOrDefault();

		if (bestItem is not null)
		{
			bestItem.Select(0);
			_tree.ScrollToItem(bestItem);
		}
	}

	private TreeItem CreateCategoryItem(TreeItem parent, string name)
	{
		TreeItem item = _tree!.CreateItem(parent);
		item.SetText(0, name);
		item.SetSelectable(0, false);
		return item;
	}

	private TreeItem CreateNodeItem(TreeItem parent, StatescriptNodeDiscovery.NodeTypeInfo typeInfo)
	{
		TreeItem item = _tree!.CreateItem(parent);
		item.SetText(0, typeInfo.DisplayName);
		item.SetMetadata(0, typeInfo.RuntimeTypeName);
		return item;
	}

	private void OnSearchTextChanged(string newText)
	{
		GetOkButton().Disabled = true;
		PopulateTree(newText);
	}

	private void OnExpandCollapseMenuPressed(long id)
	{
		if (_tree is null)
		{
			return;
		}

		TreeItem? root = _tree.GetRoot();
		if (root is null)
		{
			return;
		}

		SetAllCollapsed(root, id != 0);
	}

	private void OnTreeItemSelected()
	{
		if (_tree is null)
		{
			return;
		}

		TreeItem? selected = _tree.GetSelected();
		if (selected?.IsSelectable(0) != true)
		{
			GetOkButton().Disabled = true;
			UpdateDescription(null);
			return;
		}

		GetOkButton().Disabled = false;

		string metadata = selected.GetMetadata(0).AsString();
		UpdateDescription(metadata);
	}

	private void OnTreeItemActivated()
	{
		if (_tree?.GetSelected() is not null && !GetOkButton().Disabled)
		{
			OnConfirmed();
			Hide();
		}
	}

	private void OnConfirmed()
	{
		if (_tree is null)
		{
			return;
		}

		TreeItem? selected = _tree.GetSelected();
		if (selected?.IsSelectable(0) != true)
		{
			return;
		}

		string metadata = selected.GetMetadata(0).AsString();

		if (metadata == "__exit__")
		{
			NodeCreationRequested?.Invoke(null, StatescriptNodeType.Exit, SpawnPosition);
		}
		else
		{
			StatescriptNodeDiscovery.NodeTypeInfo? typeInfo =
				StatescriptNodeDiscovery.FindByRuntimeTypeName(metadata);

			if (typeInfo is not null)
			{
				NodeCreationRequested?.Invoke(typeInfo, typeInfo.NodeType, SpawnPosition);
			}
		}
	}

	private void OnCanceled()
	{
		// Method intentionally left blank, no action needed on cancel.
	}

	private void UpdateDescription(string? runtimeTypeName)
	{
		if (_descriptionLabel is null)
		{
			return;
		}

		if (runtimeTypeName is null)
		{
			_descriptionLabel.Text = string.Empty;
			return;
		}

		if (runtimeTypeName == "__exit__")
		{
			_descriptionLabel.Text = _exitNodeDescription;
			return;
		}

		StatescriptNodeDiscovery.NodeTypeInfo? typeInfo =
			StatescriptNodeDiscovery.FindByRuntimeTypeName(runtimeTypeName);

		_descriptionLabel.Text = typeInfo?.Description ?? string.Empty;
	}

	private void DisconnectSignals()
	{
		if (!_signalsConnected)
		{
			return;
		}

		_signalsConnected = false;

		Confirmed -= OnConfirmed;
		Canceled -= OnCanceled;

		_searchBar?.TextChanged -= OnSearchTextChanged;

		_expandCollapsePopup?.IdPressed -= OnExpandCollapseMenuPressed;

		if (_tree is not null)
		{
			_tree.ItemSelected -= OnTreeItemSelected;
			_tree.ItemActivated -= OnTreeItemActivated;
		}
	}

	private void ConnectSignals()
	{
		if (!_uiBuilt || _signalsConnected)
		{
			return;
		}

		_signalsConnected = true;

		Confirmed += OnConfirmed;
		Canceled += OnCanceled;

		_searchBar?.TextChanged += OnSearchTextChanged;

		_expandCollapsePopup?.IdPressed += OnExpandCollapseMenuPressed;

		if (_tree is not null)
		{
			_tree.ItemSelected += OnTreeItemSelected;
			_tree.ItemActivated += OnTreeItemActivated;
		}
	}
}
#endif
