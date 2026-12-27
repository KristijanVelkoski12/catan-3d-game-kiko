# Hexhaven: game plan

Hexhaven is an original 3D hex-island strategy game for 3–4 players, built in Unity. It uses the genre's familiar mechanics: dice-driven resource production, building on hex corners and edges, trading, and a race to 10 points. All names, art and rules details are its own.

## 1. Rules (as implemented)

| Concept | Hexhaven |
|---|---|
| Board | 19 hex tiles (radius 2) on a beach, ringed by ocean |
| Terrain → resource | Forest → **Timber**, Clay Pit → **Clay**, Flax Field → **Fiber**, Farmland → **Grain**, Mine → **Iron**, Ruins → nothing |
| Number tokens | 2–12 (no 7); 6s and 8s are never adjacent |
| Pieces per player | 15 Paths, 5 Outposts, 4 Keeps |
| Path | 1 Timber + 1 Clay; must connect to your network |
| Outpost (1 VP) | Timber + Clay + Fiber + Grain; on a corner, no building on any adjacent corner, connected by your path |
| Keep (2 VP) | 2 Grain + 3 Iron; upgrades one of your outposts and produces double |
| Setup | Snake draft (1-2-3-4-4-3-2-1): outpost + adjacent path; your second outpost pays out its neighbouring tiles |
| Roll of 7 | Anyone holding more than 7 cards loses half (chosen at random). The roller moves the **Storm**, which blocks that tile's harvest, and plunders 1 random card from an opponent on that tile |
| Harbors | 9 coastal docks: 4 generic (3:1) and 5 specialised (2:1). The default bank rate is 4:1 |
| Charter | Fiber + Grain + Iron; draws the top card of a shared 25-card deck (see below) |
| Longest Path | +2 VP for the longest continuous path of 5 or more. Ties keep the current holder, and opponents' buildings break paths |
| Strongest Guard | +2 VP for the first player to have played 3 Wardens. Another player takes it only by playing more |
| Victory | 10 VP on your own turn, counting your secret Monuments. Also checked as your turn starts |

### Charters (development cards)

| Card | Copies | Effect |
|---|---|---|
| **Warden** | 14 | Move the Storm to a different tile and plunder 1 random card from an opponent there. Nobody discards. Stays counted towards the Strongest Guard |
| **Monument** | 5 | 1 VP, counted at once but kept secret. Never played; revealed when the game ends |
| **Road Crew** | 2 | Place up to 2 Paths for free. Normal placement rules apply, and it ends early if you run out of pieces or legal edges |
| **Bounty** | 2 | Take any 2 resources from the bank, the same or different |
| **Decree** | 2 | Name a resource; every opponent gives you all of theirs |

- Buy only after rolling, as many as you can afford. The deck is shuffled once from the island seed and never refilled.
- Play at most one per turn, before or after the roll, and never on the turn you bought it. Monuments don't count towards this limit.
- Opponents see how many Charters you hold and how many Wardens you have played, but not what you hold.
- Charters don't count towards the 7-card hand limit and can't be traded or plundered.

Differences from the full rules in `docs/01-RULES.md`: the prototype's bank never runs out, so a Bounty can always take any 2 resources, and when several opponents share the Storm's new tile the plundered one is picked at random. Both predate Charters.

### Island seeds

Every island comes from a seed, which sets the terrain, numbers and harbors whatever the number of players.

- **Export:** the seed is shown in the turn panel during a game, with a **Copy** button. The start menu has one too. Copy always gives the seed as a number.
- **Import:** on the start menu, press **Paste** or type into the seed box. The preview updates at once; press Start game to play it. Importing doesn't change a game in progress.
- A seed is a whole number or any text up to 24 characters. Text is converted to a number the same way on every machine.
- The seed also fixes the dice and Charter deck, but those only play out the same if every player makes the same choices.

## 2. Architecture

```
Assets/Hexhaven/
  Scripts/Core/      Pure C# rules engine. No UnityEngine, so it can be unit-tested and simulated headless
    ResourceTypes.cs   resources, terrain, costs, ResourceBag
    MapSeed.cs         turns typed or pasted text into an island seed
    Board.cs           hex geometry, corner/edge graph, terrain and number shuffle, harbor placement
    Game.cs            turn/phase state machine, legality checks, production, storm, trading, longest path, scoring
    Game.Charters.cs   Charter deck, buying, playing each card, Strongest Guard
    Bot.cs             heuristic AI, one action per Step() so turns animate
  Scripts/Game/      Unity layer
    HexhavenGame.cs    MonoBehaviour entry point: camera/light setup, bot pacing, human input, auto-bootstrap
    HexhavenGame.Hud.cs IMGUI HUD: start menu, scoreboard, dice, hand, build/trade actions, log, game over
    HexhavenGame.Charters.cs  Charter panel and the Bounty/Decree resource pickers
    BoardView.cs       builds the 3D island (procedural low-poly meshes), pieces, storm, placement markers, picking
    MeshFactory.cs     flat-shaded prism/pyramid/box/roof meshes generated at runtime
    Palette.cs         colours plus a material cache that picks a URP or Built-in shader automatically
    CameraRig.cs       orbit/zoom/pan camera
    InputShim.cs       works with either the legacy Input Manager or the Input System package
  Editor/HexhavenMenu.cs  "Hexhaven > Create Game Scene / Play" menu items
```

Design choices:
- **No imported assets.** All geometry is generated at runtime, so the folder drops into any project.
- **Rules are separate from presentation.** The view polls `Game.Version` and only syncs when something changed.
- **Picking without colliders.** The mouse ray is intersected with the board plane, then snapped to the nearest legal corner, edge or tile.
- **Pipeline- and input-agnostic.** It runs in Built-in or URP, with legacy input or the new Input System.

## 3. Milestones

1. ✅ Rules engine plus AI, verified by 2,000 headless all-bot games: 1,999 finished, averaging about 24 rounds, with seat win rates of 23–27%, no invariant violations, and the distance rule checked.
2. ✅ Procedural 3D board: terrain dioramas, number tokens, harbors, storm cloud.
3. ✅ Pieces, placement markers, hover, pop-in animation.
4. ✅ HUD: menu, scoreboard, hand, build/trade, dice, log, tooltip, game over.
5. ✅ Hot-seat: any mix of human and CPU seats.
6. ✅ Charters (development cards) and the Strongest Guard, playable by humans and bots. Verified headless by rule checks plus 2,000 all-bot games: all finished, averaging about 23 rounds, with seat win rates of 23–27% and no invariant violations. The HUD compiles against Unity 6000.6 but has not yet been checked on screen.
7. ✅ Island seeds: show and copy the current seed, paste or type one to load it. Not yet checked on screen.
8. ⏭ Next: player-to-player trade offers, choosing your own discards and steal target, sound and particles, a save/load system, online multiplayer (see the `setup-multiplayer-services` Unity skill).

## 4. Headless checks

Runs the Charter and seed checks and then all-bot games with invariants. Needs the .NET 8 SDK or newer, not Unity. The exit code is 0 when everything passes.

```bash
dotnet run -c Release --project tools/prototype-sim 2000
```
