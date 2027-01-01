# Campaigns and formats

A campaign describes an ordered list of playable game states (**formats**), grouped into **eras**.
Each format defines which cards are legal in Standard and Wild, which patch version of every card is
loaded, which opponent decks may appear, and which starter decks belong to it.

The rules live in plain JSON data files under `data/`. The engine loads them through
`SabberStoneCore.Loader.CampaignFormats` without changing today's game unless a format is explicitly
selected before any card is read.

## File layout

| File | Path |
| --- | --- |
| Campaign | `data/campaigns/<campaign-id>.json` |
| Format | `data/formats/<format-id>.json` |
| Set table | `data/cards/set-table.json` |
| Cards excluded from random pools | `data/cards/never-random.json` |
| Opponent deck library | `data/opponents/<library-id>.json` |
| Starter deck file | `data/starters/<starter-id>.json` |

Every file starts with `"schemaVersion": 1` and is strict JSON (no comments, trailing commas, or
duplicate keys). IDs contain only `a-z`, `0-9`, `.` and `-`, and match their filename stem (except
the three built-in IDs for today's game listed below). Unknown fields fail validation.

## Campaign files

`data/campaigns/era-mode.json` lists eight Cataclysm patches, eight Escape from Violet Hold
patches and today's game (`violet-hold-live`), in that order. The first patch is `cataclysm-35.0.0`.
The last historical patch is `violet-hold-36.6.3`.

Concatenating the two eras' `formats` lists must reproduce the campaign order exactly.
Each era has a `start` in its own list. The campaign default (`newSaveStart`) and every offer
target (`to`) must belong to the campaign. Each era lists offers at levels 12, 25, 37, 50,
62, 75, 87 and 100. The last offer in the first era points to the start of Violet Hold.
For a save at a past patch, the Rewards Track levels of its era's offers pay 20 Standard packs in place of gold or dust, and
ask whether to move to the offer's patch when that is a later one. Loading a format does not advance a player or change a save.

`data/progression/eras-v1.json` has a row for each era with what the year wheel shows: its name, its Hearthstone year, the card
pack whose logo the client has, and the class set or mini-set that came out during the era with the patch it came with. A new
era needs a row there.

## Format files

Non-inherited fields describe the format itself:

| Field | Meaning |
| --- | --- |
| `id`, `label` | Identifier and display name |
| `date` | Release date (`yyyy-mm-dd`), for display |
| `cardsAsOf` | Retail patch version (2 to 4 numeric parts) or `"latest"` |
| `setsAsOf` | Retail patch used to query the set table (defaults to `cardsAsOf` and is required with `"latest"`) |
| `basedOn` | Optional parent format ID for inheritance (must not form a cycle) |

Inherited fields are resolved through `basedOn`. Present fields replace the inherited value
completely. Omitted fields inherit from the parent.

| Field | Meaning |
| --- | --- |
| `modes` | `["standard"]` or `["standard", "wild"]` |
| `classes` | Lowercase playable class names |
| `standardSets` | Set-table names legal in Standard |
| `standardAdd`, `standardBan` | Collectible card IDs added to or banned from Standard |
| `wildSets` | Additional set-table names entering Wild from this format onward |
| `wildAdd`, `wildBan` | Collectible card IDs added to or banned from Wild |
| `newestSet` | Newest expansion set (must be in `standardSets`) |
| `packs`, `trialSets` | Sets for packs and trial cards |
| `starterDecks` | Starter file ID (or the format's own ID for `"latest"`) |
| `opponents` | Opponent library IDs |

At most one format in a campaign may set `"cardsAsOf": "latest"`, only in `era-mode` and only as the
last format. That format keeps today's card definitions and random pools verbatim while taking its deck-legality sets
from the campaign files.

## Set table and legal cards

`data/cards/set-table.json` records each collectible card's stay in a set as `{ card, set, from,
until? }`. Rows for the same card may not overlap. A row is active at `setsAsOf` when
`from <= setsAsOf` and either `until` is omitted or `setsAsOf < until`. Rows for cards missing from
the engine's card file are skipped unless the card would be legal in a format of the campaign, which
is an error.

For a format `F` after inheritance:

```text
Standard(F) = cards of F.standardSets + F.standardAdd - F.standardBan
S(F)        = union of standardSets and wildSets for F and every format before F in campaign order
Wild(F)     = cards of S(F) + F.standardAdd + F.wildAdd - F.wildBan
```

- Bans are mode-specific and name individual printings. Bans override adds.
- Random pools for past formats take the legal cards of the mode, remove printings listed in
  `data/cards/never-random.json`, keep each card once (`CORE` first, then earliest `from`), and
  apply the engine's normal generation bans.
- Cards "from the past" are taken from `Wild(F)` without bans, excluding any printing whose
  identity appears in `Standard(F)` without bans, minus `never-random.json`. They are computed for
  Standard games as well.
- The `"latest"` format keeps today's installed random pools unchanged.

## Deck legality

`CampaignFormats.IsDeckLegal` checks decks by card identity. Reprints share legality and copy
limits. The reprint link between `REV_990` and `CORE_REV_990` counts for deck checks even
when one name has a trailing space. This leaves the installed random pools alone. Non-collectible cards such as Fabled companions
and Zilliax modules are skipped. Deck size, Fabled bundles, runes, tourists, and sideboards are
validated with the engine's existing deckbuilding rules.

## Opponents and starter decks

- Opponent libraries live in `data/opponents/<id>.json` with `schemaVersion`, `id`, and `decks`.
  Each deck has `id`, `name`, lowercase `class`, `mode` (`"standard"` or `"wild"`), `cards`,
  optional `sideboards`, and optional `patches`. `tags` tell the matchmaker how strong a deck is and
  at which ranks it is met. A deck without them is average and fits every rank. `"admission": "casual"`
  keeps a deck out of Ranked. Notes on a deck's source (`hero`, `version`, `origin`, `source`) are
  allowed but not read.
- A format selects every opponent deck from its `opponents` libraries that matches the mode,
  matches `setsAsOf` (when `patches` is present), and is legal in that mode. Other decks are skipped.
- Every class in `classes` must have at least one legal opponent deck in every mode of the format.
- Starter files live in `data/starters/<id>.json` with the same deck shape, without `mode` or
  `patches`, plus the `style` and `strategy` shown with the deck; `hero`, `source`, `sourceId` and
  `powerTier` are allowed but not read. Each class must have exactly one starter deck, legal in Standard.
- For the `"latest"` format only, `"npc-standard"` refers to `data/npc/decks-v1.json`,
  `"npc-wild"` refers to `data/npc/wild-decks-v1.json`, and setting `starterDecks` to the format's
  own ID refers to the built-in core starter decks.

## Using the loader

Call `CampaignFormats.Select("<format-id>")` once per process, before any card is read. It parses
the format header, calls `CardVersions.LoadPast` for past formats, checks the whole campaign structure and
validates the selected format's decks against the loaded cards, then installs the format's random pool manifest (unless `"latest"`). Without a selection, `Selected` stays null and the engine uses the installed card rules.

Use a fresh process for each selection. `CampaignFormats.Load` validates all decks against
one set of loaded card definitions. A malformed file stops loading with the file name and
the offending field or location. The loader reads embedded data by default. For local checks,
pass a directory containing `data/` as `dataRoot`.

## Saves and past patches

A past patch is today's game with a smaller card pool and the card values of that patch. A save
names the patch it is at in `Format`, its first field; without one it is at today's game.
`EraStartup` reads that field before any card is loaded and selects the format, so a move to another
patch needs a restart of the game. A new save starts at the patch picked on the year wheel when it is made.

- **Shared by every patch:** cards, gold, dust, packs, decks, cosmetics, class levels, runs and all of Classic.
- **Kept per era:** Standard and Wild rank, Casual rating, season, rank trophies, Rewards Track, quests and the
  claimed starter deck (`LocalProfileEras.cs`). Patches of one era share them.
- **Hidden, never removed:** at a past patch the save keeps its later cards, and decks and packs that need them, but does not
  show them. Cards of a set that was free to play are lent.
- Arena and the Modes screen stay closed at a past patch.
- A patch that leaves the game continues as today's game, and its era keeps its progress.

Checks that decide what a save may hold (`LocalCardCatalog.InActiveMeta`, `IsStandard`) always
answer for today. `LocalCardCatalog.Released` says whether the patch being played has a card.

## Checking changes

1. Keep the set table and [card versions](CARD-VERSIONS.md) in sync with each new patch.
2. Add a format that inherits from its predecessor. Repeat any still-active bans when
   replacing a ban list. Add the format to the campaign and its era.
3. Update expected counts and patch boundaries in `tests/campaigns/`. Run
   `python3 tests/run.py --suite campaigns --suite era-checks --suite past-patches --suite npc-world-past-patches`.

The campaign checks select every format separately, including today's game, and exercise
invalid files. The era checks validate decks and play five seeded Standard and Wild games
in total at the start of each era. They check the cards offered and sampled during play.
