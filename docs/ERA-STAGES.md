# Engine era stages

Use `SabberStoneCore.Formats.EraStageSpec` to describe a stage and
`EraStageResolver.Resolve(spec, definitions)` to validate it against an explicit
sequence of engine `Card` definitions. Resolution can be used for previews.
Assign the resulting `ResolvedEraStage` to `GameConfig.EraStage` when opening
a match. Leave the property unset to use the existing installed format and
generation policy.

## Describe and resolve a stage

- Give the stage a format ID, stage ID, revision, balance version and rule
  version. Supply definitions with their intended stats, tags and registered
  effects. Version labels identify those inputs, and the host supplies the
  card source and registered effects for each version.
- Register authored suspendable effects once under a module-qualified,
  versioned recipe key. Reuse the registered task when resolving the same
  stage again. Custom stages use the task graph captured at registration.
  Give changed steps a new key and bump the stage's rule version.
  The gameplay fingerprint includes version labels and the recipe key of a
  card's direct suspendable power or battlecry. Keep version labels accurate
  when changing callbacks or nested effects, whose behavior is supplied by
  the registered implementation.
- Use the numeric card-set IDs for the deck, ordinary generation and Past
  rosters. Ordinary generation and Past set lists are disjoint. A
  `NewestSet`, when provided, names a set in ordinary generation.
- Use an `EraCardOverride` to change the membership of an exact printing, or
  to attach release bounds to it. A null membership keeps the set-derived
  membership. Explicit flags replace the set-derived membership, and
  `EraCardPools.None` excludes the printing. Release bounds are calendar
  dates. A printing is available on `AvailableFrom` through the day before
  `AvailableUntil`, evaluated against the stage's `AvailabilityDate`.
- Declare dependencies explicitly. Starting heroes, powers, the Coin,
  scripted tokens, choice actors and enchantments may need
  `EraCardPools.Dependency`. This flag alone permits direct use and adds no
  deck or random generation membership. Author and exercise the dependency
  roster alongside the cards that use it.
- Use `DeckAdmission(cardId, heroClass)` for exact-printing and optional class
  checks. `FindCard(cardId)` gives a detached copy of an admitted definition.
  Reprints retain their exact IDs and share a copy identity when linked by the
  supplied definitions. Match opening checks stage membership, class and
  constructed copy limits. The host manages collection ownership.

A resolved stage has ordered deck, generation, Past and dependency IDs. Its
`GameplayFingerprint` identifies the gameplay inputs, definitions and
ordered pools. A `ProgressionReference` is optional metadata and does not
change gameplay identity.

## Mixed-expansion example

This stage uses Expert (3), League of Explorers (20) and Journey to Un'Goro
(27). The card source includes the listed dependencies and the explicitly
excluded printing. The two submitted decks use available printings.

```csharp
int[] sets = { 3, 20, 27 };
var direct = new[] { "HERO_08", "CS2_034", "HERO_01", "CS2_102", "GAME_005", "UNG_809t1" };
var overrides = direct.Select(id => new EraCardOverride(id, EraCardPools.Dependency))
    .Append(new EraCardOverride("LOE_077", EraCardPools.None));

var spec = new EraStageSpec("constructed", "mixed", "1", "balance-1", "rules-1",
    EraStageKind.Wild, sets, sets, cardOverrides: overrides);
var stage = EraStageResolver.Resolve(spec, definitions);
var reason = stage.DeckAdmission("LOE_077", CardClass.MAGE); // Excluded

var game = new Game(new GameConfig {
    EraStage = stage, FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild,
    Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
    Player1Deck = mageDeck, Player2Deck = warriorDeck
});
game.StartGame();
```

Declare the scripted dependencies used by every card you plan to play. See the
`era-stage-matches` proof for complete supplied definitions, starting decks,
a Fire Fly Battlecry and an active Rewind. [EraStageProof.cs](../tests/engine-proof/EraStageProof.cs)

## Open and restore a match

Set `GameConfig.FormatType` to `FT_STANDARD` for a custom Standard stage and
to `FT_WILD` for custom Pre-Standard and Wild stages. Pre-Standard represents
a format before Standard rotation. The custom stage kind selects the engine's
generation mode, and the stage supplies its rosters. Use the match's
`EraStage` and `OfflinePools` to inspect its binding. Select
`ResolvedEraStage.VioletHold` with the Standard format and generation mode
to use the installed manifest and ordering.

Clones and Rewind keep the match's resolved stage. Game snapshots store a
pool identity. When restoring a custom match, provide a `GameConfig` with a
matching resolved stage to `Game.LoadSnapshot`. Retain the specification and
card source needed to resolve that stage again. Missing or different custom
stage inputs fail the load. Existing replay formats follow their existing
pool-selection rules.

The framework resolves supplied card facts, membership and match inputs.
Stage authors are responsible for the accuracy of release windows, definitions
and effects used by a particular stage. Run the engine proofs with the
commands in [Testing](TESTING.md#engine-era-stages).
