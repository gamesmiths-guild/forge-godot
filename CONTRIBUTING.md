# Contributing to Forge for Godot

Pull requests are welcome, from typo fixes to bug fixes and features.

## Before you start

- **A bug:** [open an issue](https://github.com/gamesmiths-guild/forge-godot/issues/new/choose), or send the fix right away if it's small.
- **A vulnerability:** report it privately, as [SECURITY.md](SECURITY.md) explains.
- **A feature, or a change in how something works:** start a [discussion](https://github.com/gamesmiths-guild/forge-godot/discussions) first. It's better to agree on it before you write it.
- **How attributes, effects, abilities, tags, Statescript or networking behave:** that's the [core library](https://github.com/gamesmiths-guild/forge), which has its own [contributing guide](https://github.com/gamesmiths-guild/forge/blob/main/CONTRIBUTING.md). This repository holds what brings it to Godot: nodes, resources, editors, the GDScript API and samples.

## Setting up

You need Godot 4.8 .NET and the .NET 10 SDK, 10.0.200 or later. An older one can't run the analyzer that checks line lengths.

Work happens on `develop`, which builds against the core's `develop` rather than the released package, so the two repositories have to sit side by side. When you fork this one, untick **Copy the `main` branch only**.

```bash
git clone --branch develop https://github.com/gamesmiths-guild/forge.git
git clone --branch develop https://github.com/<you>/forge-godot.git
cd forge-godot
dotnet build
```

Then open the project in Godot. [tests/README.md](tests/README.md) explains how to run the tests, including the ones that need a real editor.

This checks the style, and has to print nothing. Without `--verify-no-changes`, it fixes most of what it finds:

```bash
dotnet format Gamesmiths.Forge.Godot.sln --verify-no-changes
```

Every pull request runs the build, the tests and this check, and [starts the project and the editor](tests/README.md#starting-the-project-and-the-editor), which must log no errors. It can't be merged until all of them pass. On your first one, they start once a maintainer approves the run.

If your change needs one in the core, send that one first: pull requests here build against the core's `develop`.

## What a change needs

- **Tests.** A fix comes with a test that fails without it, and a feature with tests of what it does.
- **Docs.** `docs/` describes what the plugin does now, so update the pages your change affects, and the README of any sample you touch.
- **No warnings at all.** The build runs the Menees, Roslynator, Sonar and StyleCop analyzers, and `dotnet format` adds .NET's own style rules, all set in `.editorconfig`. Neither reports anything now, so whatever you see comes from your change, and CI fails on it. In Debug, Sonar takes the project for test code and skips many of its rules, so CI also runs `dotnet build -c ExportRelease -warnaserror`. Turn a rule off only where it's wrong, with a `#pragma` around those lines and a comment that says why.
- **Lines of up to 120 columns**, counting a tab as four. In C#, the build warns about longer ones, and so does your editor. In GDScript, a test finds them.
- **An icon** for a new node or resource: an SVG in `addons/forge/icons` in the style of the others, set with `[Icon]` or `@icon`.
- **The files Godot writes.** Commit the `.uid` beside each new script, and the `.import` beside each new asset.
- **The networked samples' manifests.** Each networked sample has its own `network_manifest.tres`, which the editor doesn't update: add the UID of a new effect, ability, graph, projectile or spawned scene by hand.

Building with the editor open reloads the plugin and recreates every C# object, so editor code connects signals to named methods, never to lambdas, which don't survive it.

## Pull requests

- Branch from `develop` and open the pull request against it, with one change in each. `main` is the last release.
- The title goes into the release notes as it is, so write it as a sentence in the past tense: "Added dedicated server options."
- Say what changed, why, and how you tested it. A screenshot or a short clip helps for anything visible.
- Commit messages follow `type(scope): summary`, such as `fix(net): drop empty packets`.
- You can write a change with AI, as long as you understand every line, have tested it, and answer the review yourself.
- CodeRabbit or Greptile may review your pull request. Fix what they get right, and say so when they're wrong.

Your contribution is licensed under the project's [MIT license](LICENSE), and everyone taking part follows the [Code of Conduct](CODE_OF_CONDUCT.md).
