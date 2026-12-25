# Security

A networked game reads packets sent by other players' machines, and the plugin trusts none of them. One that crashes the game, freezes it, fills its memory, runs code or acts for another player is a vulnerability, even if only a modified client would send it.

## Reporting a vulnerability

Please don't open a public issue. [Report it privately on GitHub](https://github.com/gamesmiths-guild/forge-godot/security/advisories/new), or write to social@gamesmiths.gg. Say which version you use and how to reproduce it.

The networking itself is part of the [core library](https://github.com/gamesmiths-guild/forge). If you can't tell which of the two the problem is in, report it to either.

Only the maintainers can see a report. It's published as a security advisory once a release has the fix.

## Supported versions

Fixes go into the next release. Older versions don't get patches of their own.
