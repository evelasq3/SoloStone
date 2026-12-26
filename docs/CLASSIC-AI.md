# Classic neural opponent

Select **Extreme** under Ranked opponent difficulty to play the neural opponent in constructed Classic. Its search budget grows with Ranked progress. In Classic Casual, select **Neural** in the opponent picker and use the strength dial. The queue defaults to **Heuristic** until you choose Neural. Classic uses the local Classic card catalog. [Classic catalog setup](TESTING.md#testing-the-default-classic-facts-overlay)

Ranked Extreme uses neural search throughout the climb, with larger search budgets at higher ranks.
The safety fallback remains available for unsupported positions and failed or late inference.

## What the opponent sees

The neural pilot receives the public board and play history, its own hand and deck composition, and the number of opposing cards and face-down Secrets. A public opening-deal event identifies the original Coin until it leaves the hand. The pilot guesses hidden cards from public deck lists of the appropriate class in [classic-decks-v1.json](../data/npc/classic-decks-v1.json).

The simulator in [plugin/Npc/Classic](../plugin/Npc/Classic) evaluates candidate lines in sampled worlds. The play network estimates a position and scores moves. A separate opening-hand network compares choices from the seat's mulligan offer. When that network encounters an unfamiliar card, it keeps cards costing at most three.

Both live neural pilots use the shared background NPC worker. The opening offer is evaluated during match staging.
The usual opening policy handles any offer whose neural calculation has not finished by dispatch. A normal line or time budget can return a completed, legal evaluation. A hard timeout sends the current decision to the bounded heuristic. After a missing evaluation or in an unsupported position, the ordinary opponent plays the rest of that turn. An interrupted or obsolete decision is discarded. Arena, Wild, and other match types use their existing opponents.

## Model provenance

The contributor describes both networks as trained on games the Classic AI played against itself in its simulator. The training history identifies no human matches or client data.

- The initial play network learned 262 cards using 92 lists. Eighteen were this repository's Classic lists. The other 74 were 2014 deck lists published on HearthPwn, Icy Veins, and Liquipedia. Their influence remains in the exported weights.
- The play network was expanded to 382 cards and continued training with the repository's constructed and Arena lists, including variations. Six constructed lists and 40 Arena lists were held out at that stage. Three of the constructed lists had been used in the initial training.
- The mulligan network learned from the results of about seven million self-play games. It used the repository's 36 constructed lists with variations and random decks shaped by the public Arena lists. The 40 Arena lists held out above were excluded.

The weights ship as [classic-ai-net.txt](../data/npc/classic-ai-net.txt) and [classic-ai-mulligan.txt](../data/npc/classic-ai-mulligan.txt). The training code and raw games are outside this repository.

## Proofs

The client-free worker suite exercises authorization, timing, cancellation and failures with controlled jobs. The authentic Classic suite loads the play and mulligan networks, checks legal moves and full games, and compares the model's decisions across games with different hidden hands, decks, Secrets, deck orders, or random state. The Classic and Standard tuning benches exercise the current policy. [Test commands](TESTING.md#neural-opponent-checks)
