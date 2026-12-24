// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Gamesmiths.Forge.Godot.Tests.Helpers;
using GdUnit4;

namespace Gamesmiths.Forge.Godot.Tests.Scripting;

/// <summary>
/// Holds GDScript to the line length that an analyzer checks in C#.
/// </summary>
[TestSuite]
public class GDScriptLineLengthTests
{
	[TestCase]
	public void Lines_stay_within_120_columns()
	{
		IEnumerable<string> tooLong = ProjectFiles.Files(".gd")
			.SelectMany(path => File.ReadLines(path)
				.Select((line, index) => (Columns: line.Replace("\t", "    ").Length, Number: index + 1))
				.Where(line => line.Columns > 120)
				.Select(line => $"{ProjectFiles.ToResourcePath(path)}:{line.Number}"));

		tooLong.Should().BeEmpty("a line has at most 120 columns, counting a tab as four");
	}
}
