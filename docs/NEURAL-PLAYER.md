# The neural player for Standard, Wild and Classic

Start in [Player.cs](../plugin/Npc/Neural/Player.cs). A player owns one seat's search and guesses for one match.
The model weights are shared. Each search has its own working memory. The player can be exercised with
`python tests/run.py --suite standard-ai`.

## Where it plays

A save on the Neural difficulty meets it in Ranked at full strength at every rank, against Hard's opponents and decks.
The right half of the Casual dial and of the spectator dial sets its strength from 1 to 100 (`NpcAiPolicy.Tune`): a lower
one looks at fewer lines and plays some moves without the network. Casual starts at 100 on a Neural save.
Standard, Wild and Classic each have a network. Arena and the adventures keep the ordinary AI.
`NativeMatch.ConfigureNeuralPilot` makes that choice at the start of a match. When a position cannot be played, the
ordinary AI finishes the turn and the network tries again on the next one.

## What the player knows

`FairBotState` copies the position with the opponent's hidden cards and deck order removed. Its history,
play records and stored card descriptions must agree. A Secret stays anonymous in play, after a counter
and inside a Soldier of Cannonmaster Smythe. A Secret destroyed by Flare becomes public.

`SeatMemory` adds the owner's registered list and observations such as which hand slot holds the opening
Coin and which cards were drawn or returned. `Belief.cs` compares public plays against the opponent
class's deck lists. It gives less weight to lists that cannot explain those plays. For each line it samples
a list, removes seen cards, fills hidden slots and guesses Secrets without duplicates where possible.
Each line runs on a fresh copy with a new seed and shuffled decks. The engine never gets those guesses
in the real match.

## From a position to a move

`Catalog.cs` and `CardWords.cs` encode card facts. `View.cs` adds the public board, hand, counters and
available actions. The Standard vocabulary includes 13 additional counters in `MoreCounters.cs`,
including Leylines and Void Souls. Wild's network has all counters of that file, and an entry of its own
for many cards that random effects can't make. A network reads only the counters that its own list names.
The opponent cannot see the owner’s companion choices.
`Net.cs` produces a win estimate and a preference for each move. At the opening,
the player compares keeps over 24 possible redraws each.

Classic has an older kind of network. `ClassicEvaluator.cs` writes the position into the table of
`plugin/Npc/Classic/ClassicTable.cs`, `ClassicNet.cs` reads it, and `ClassicMulligan.cs` is a small network
for the opening hand. `ClassicCardList.cs` holds its cards in the order of its rows: never reorder them.
The guesses and the lookahead are the same for all three.

`Search.cs` explores likely actions through the rules engine. It balances the mean result of a move with
the model's preference and the number of attempts. Practice leaves a network too sure of
its first idea, so the lookahead raises its chances to the power `Certainty` in `NetworkCatalog.cs` (0.25).
More moves then get a try. Classic's network plays worse that way and keeps its own chances (1).
After the turn ends the lookahead can sample two more turns.
It favors a move that repeatedly wins immediately, otherwise one with many completed visits. A worker
can return an evaluated legal move at its soft limit. A late result is discarded at the hard limit.
The ordinary opponent can take over when there is no usable answer.

A move gets at most 2 seconds, and a quarter of what is left of 12 seconds for the whole turn, but at least
0.65 unless the turn is about to run out. A move that is clearly ahead is played early. In a spectated match
the 2 and 12 seconds double. Below strength 100 a move gets less.

## Replacing the network

Use a compatible text model. Keep its two weight files in order, along with its ordered vocabulary
and counter names in `data/npc/standard-ai-*.txt` or `data/npc/wild-ai-*.txt`. The dimensions and counter
order must match `Net.cs` and `View.cs`. `card-traits.txt` records exceptions to printed facts. New cards normally need no entry.

Check the embedded names in `plugin/Npc/Networks.targets`. Update the format's row of
`data/npc/networks.tsv` with the lowercase SHA-256 hashes of the files as committed, in this order,
separated by commas, for `net-1.txt`, `net-2.txt`, `words.txt`, `counters.txt` and the format's deck lists.
Classic's files are `classic-ai-net.txt`, `classic-ai-mulligan.txt` and its deck lists. The hash of the
deck lists changes with every edit of them.
An absent file or wrong hash makes the model unavailable.

Run `standard-ai`, `engine-proof`, `ai-golden` and `npc-world`. The paired games in
`tests/standard-ai/EngineFairPlay.cs` change hidden information and compare moves, scores and search
lengths. They also plant leaks to check that the comparison can detect them. Classic's cards come from the
installed client, so its games are the suite `classic-ai-client` ([how to run it](TESTING.md)).
