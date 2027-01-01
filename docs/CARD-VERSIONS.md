# Card versions

A date picks the last version of each card at or before that patch. A card without a
history always uses its registered behaviour. Normal play uses today's definitions.

For example, Infest the Scullery summons minions whose cost increases with hero attacks.

| From | Minions | Starting cost |
|---|---|---|
| 36.0.0 | 1 | 4 |
| 36.2.2 | 2 | 3 |
| 36.6.3 | 2 | 2 |

## Where a version goes

- Costs, stats, keywords and text live in whole card rows in `facts/patches/<patch>.json`.
  Each file names its patch and source. The first file, 35.0.0, includes earlier
  HearthstoneJSON rows still in effect at the start of Cataclysm. Subsequent files
  carry changes through Escape from Violet Hold. Keep the Reincarnate and Kobold
  Illusionist rows even where they match the main facts. Their registered scripts
  rewrite the printed text at load time.
- Behaviour lives in the lists in `engine/SabberStoneCore/src/CardSets/Versions/CardVersionHistory*.cs`.
  Shared rules that changed between dates live in `DatedRules.cs`.

For a retail change, append a version and name its source. For a bug fix, correct
each version that had the bug. Infest the Scullery reads its starting cost from
the printed script tag. Only the number of minions needs a behaviour change.

```csharp
Add("JAIL_200",
    Original(() => InfestTheScullery.WithCount(1)),
    Registered("36.2.2", "Patch 36.2.2 (2026-08-18): summon two minions instead of one"));
```

`Original` is the first behaviour in the supported history. `Registered` uses the script
in `CardSets/`. A list can start with `Registered()` if a later version changes that script.

## Loading a date

Call `CardVersions.LoadPast` once before reading any cards, in a fresh process for each
date. It takes a patch from 35.0.0 up to, but not including, the main file's 37.0.0.
The engine overlays the last historical row through that patch on the main facts.
Missing rows use the main file. At the main patch and later, only newer files apply.

The loader applies behaviour before reprints copy their originals and again when a
card module or a rebalanced Core card supplies its script. A version must therefore
set values and be safe to apply twice.

## Following a retail patch

1. Add a patch file with whole rows in the same format as the main overlay.
2. Append any changed behaviour to the lists. Check the installed random pool catalog
   in `data/pools/` for membership. Past dates use the selected cards’ stats for filtering.
3. Raise `CardVersions.Newest` once the patch is complete.

```text
{ "schemaVersion": 1, "patch": "37.2.2", "source": "<patch notes URL>", "cards": [ <row>, ... ] }
```

Run `python3 tests/run.py --suite card-versions --suite card-versions-next-patch` to
check the lists, dated rows and plays, and a synthetic update over today's game.
