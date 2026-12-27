using System;
using System.Collections.Generic;
using System.Linq;
using Hexhaven.Core;

/// <summary>
/// Run: dotnet run -c Release --project tools/prototype-sim [number of games]
/// Rule checks for the prototype's Charters and island seeds, then all-bot games with invariants. Exit code 0 = all good.
/// </summary>
static class PrototypeSim
{
    static int failures;

    static void Check(bool ok, string what)
    {
        if (ok) return;
        failures++;
        Console.WriteLine("FAIL  " + what);
    }

    static int Main(string[] args)
    {
        int games = args.Length > 0 ? int.Parse(args[0]) : 2000;
        var tests = new List<Action> { Deck, Buying, Timing, Warden, StrongestGuard, GuardWins, RoadCrew, RoadCrewLimits, RoadCrewWins, Bounty, Decree, Monument, Secrecy, StartOfTurnWin, Seeds };
        foreach (var t in tests)
        {
            int before = failures;
            t();
            Console.WriteLine((failures == before ? "ok    " : "FAIL  ") + t.Method.Name);
        }
        Simulate(games);
        Console.WriteLine(failures == 0 ? "ALL PASSED" : failures + " FAILURES");
        return failures == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- helpers

    static Game NewGame(int seed = 1)
    {
        var g = new Game(seed, new[] { "A", "B", "C", "D" }, new[] { true, true, true, true });
        while (g.InSetup) Bot.Step(g);
        return g;
    }

    static void ToMain(Game g)
    {
        if (g.Phase == Phase.Roll) g.RollDice();
        if (g.Phase == Phase.MoveStorm) g.MoveStorm(FirstStormTile(g));
    }

    static int FirstStormTile(Game g) { return g.Board.Tiles.First(t => g.CanMoveStorm(t.Id)).Id; }

    static void NextTurn(Game g) { ToMain(g); g.EndTurn(); }

    static void SetHand(Game g, int p, params int[] n) { for (int r = 0; r < Res.Count; r++) g.Players[p].Hand[r] = n[r]; }

    /// <summary>Adds a card bought before the game's first turn, so it is playable.</summary>
    static void Give(Game g, int p, CharterType t, int copies = 1)
    {
        for (int i = 0; i < copies; i++) g.Players[p].Charters.Add(new CharterCard { Type = t, BoughtOnTurn = -1 });
    }

    /// <summary>Raises visible points to the given number by handing out buildings, ignoring placement rules.</summary>
    static void SetBuildingPoints(Game g, int p, int points)
    {
        foreach (var v in g.Board.Vertices)
        {
            if (g.PublicVictoryPoints(p) >= points) return;
            if (v.Owner == p && v.Building == Building.Outpost) v.Building = Building.Keep;
        }
        foreach (var v in g.Board.Vertices)
        {
            if (g.PublicVictoryPoints(p) >= points) return;
            if (g.SiteIsOpen(v.Id)) { v.Owner = p; v.Building = Building.Outpost; }
        }
        Check(g.PublicVictoryPoints(p) == points, "test setup: building points");
    }

    // ---------------------------------------------------------------- rule checks

    static void Deck()
    {
        var sequences = new List<string>();
        for (int run = 0; run < 2; run++)
        {
            var g = NewGame(7);
            ToMain(g);
            for (int i = 0; i < 25; i++)
            {
                SetHand(g, 0, 0, 0, 1, 1, 1);
                Check(g.DeckCount == 25 - i && g.BuyCharter(), "buy card " + i);
            }
            var expected = new[] { 14, 5, 2, 2, 2 };
            for (int t = 0; t < 5; t++) Check(g.CharterCount(0, (CharterType)t) == expected[t], "deck count of " + (CharterType)t);
            SetHand(g, 0, 0, 0, 1, 1, 1);
            Check(!g.BuyCharter() && g.Players[0].Hand.Total == 3, "empty deck: no purchase, no charge");
            sequences.Add(string.Join(",", g.Players[0].Charters.Select(c => c.Type.ToString())));
        }
        Check(sequences[0] == sequences[1], "same seed gives the same deck");
    }

    static void Buying()
    {
        var g = NewGame();
        SetHand(g, 0, 0, 0, 1, 1, 1);
        Check(!g.BuyCharter(), "no buying before the roll");
        ToMain(g);
        SetHand(g, 0, 5, 5, 1, 1, 0);
        Check(!g.BuyCharter(), "needs iron");
        SetHand(g, 0, 1, 1, 2, 3, 4);
        Check(g.BuyCharter(), "buy");
        Check(g.Players[0].Hand.Counts.SequenceEqual(new[] { 1, 1, 1, 2, 3 }), "cost is 1 fiber, 1 grain, 1 iron");
        Check(!g.CanBuyCharter(1), "only the current player buys");
    }

    static void Timing()
    {
        var g = NewGame();
        ToMain(g);
        g.Players[0].Charters.Clear();
        int tries = 0;
        do { SetHand(g, 0, 0, 0, 1, 1, 1); g.BuyCharter(); } while (g.CharterCount(0, CharterType.Warden) == 0 && ++tries < 25);
        if (g.Phase != Phase.Main) { Check(false, "test setup: still in main"); return; }
        Check(!g.PlayWarden(), "not on the turn it was bought");
        Give(g, 0, CharterType.Warden, 2);
        Check(!g.CanPlayCharter(1, CharterType.Warden), "other players can't play");
        Check(g.PlayWarden(), "an older copy can be played");
        g.MoveStorm(FirstStormTile(g));
        Check(!g.PlayWarden(), "one per turn");
        for (int i = 0; i < 4; i++) NextTurn(g);
        Check(g.Current == 0 && g.PlayWarden(), "bought cards are playable next turn, before the roll");
        Check(!g.RollDice() && !g.EndTurn() && !g.BuyCharter(), "storm must be moved first");
        g.MoveStorm(FirstStormTile(g));
        Check(g.Phase == Phase.Roll, "still has to roll");
        g.RollDice();
        if (g.Phase == Phase.MoveStorm) g.MoveStorm(FirstStormTile(g));
        Check(g.Phase == Phase.Main && !g.PlayWarden(), "a pre-roll play uses up the turn's Charter");
    }

    static void Warden()
    {
        var g = NewGame();
        ToMain(g);
        Give(g, 0, CharterType.Warden);
        for (int p = 1; p < 4; p++) SetHand(g, p, 2, 2, 2, 2, 2);
        SetHand(g, 0, 0, 0, 0, 0, 0);
        Check(g.PlayWarden() && g.Phase == Phase.MoveStorm && g.StormFromWarden, "warden starts a storm move");
        Check(g.Players.Skip(1).All(p => p.Hand.Total == 10), "a warden causes no discards");
        Check(!g.MoveStorm(g.StormTile), "storm has to move");
        int tile = g.Board.Tiles.First(t => g.CanMoveStorm(t.Id) && g.StealTargets(t.Id).Count > 0).Id;
        int victim = g.StealTargets(tile)[0];
        Check(g.MoveStorm(tile, victim), "move");
        Check(g.Players[0].Hand.Total == 1 && g.Players[victim].Hand.Total == 9, "plunders exactly 1 from the victim");
        Check(g.Phase == Phase.Main && g.Players[0].WardensPlayed == 1 && g.Players[0].Charters.Count == 0, "back to main, card used");
    }

    static void PlayWardenNow(Game g) { Check(g.PlayWarden(), "play warden"); if (g.Phase == Phase.MoveStorm) g.MoveStorm(FirstStormTile(g)); }

    static void StrongestGuard()
    {
        var g = NewGame();
        Give(g, 0, CharterType.Warden, 4);
        Give(g, 1, CharterType.Warden, 5);
        // turn by turn: A and B each play one per round
        for (int round = 1; round <= 5; round++)
        {
            if (round <= 4) PlayWardenNow(g);
            int expectA = round < 3 ? -1 : 0;
            Check(g.StrongestGuardHolder == expectA, "holder after A's play in round " + round);
            int vpA = g.PublicVictoryPoints(0);
            NextTurn(g);
            PlayWardenNow(g);
            Check(g.StrongestGuardHolder == (round < 3 ? -1 : round <= 4 ? 0 : 1), "ties keep the holder, exceeding takes it, round " + round);
            if (round == 5) Check(g.PublicVictoryPoints(0) == vpA - 2, "losing the award costs 2 points");
            NextTurn(g); NextTurn(g); NextTurn(g);
        }
    }

    static void GuardWins()
    {
        var g = NewGame();
        g.Players[0].WardensPlayed = 2;
        Give(g, 0, CharterType.Warden);
        SetBuildingPoints(g, 0, 8);
        Check(g.PlayWarden() && g.Phase == Phase.GameOver && g.Winner == 0, "Strongest Guard wins at once, before the storm moves");
    }

    static void RoadCrew()
    {
        foreach (bool beforeRoll in new[] { true, false })
        {
            var g = NewGame();
            if (!beforeRoll) ToMain(g);
            var from = g.Phase;
            Give(g, 0, CharterType.RoadCrew);
            SetHand(g, 0, 0, 0, 0, 0, 0);
            int left = g.Players[0].PathsLeft;
            Check(g.PlayRoadCrew() && g.RoadCrewRemaining == 2, "two free paths");
            Check(!g.RollDice() && !g.EndTurn(), "nothing else while placing");
            var bad = g.Board.Edges.First(e => e.Owner < 0 && !g.LegalPaths(0).Contains(e.Id));
            Check(!g.PlacePath(bad.Id), "placement rules still apply");
            Check(g.PlacePath(g.LegalPaths(0)[0]) && g.Phase == Phase.RoadCrew && g.RoadCrewRemaining == 1, "first path");
            Check(g.PlacePath(g.LegalPaths(0)[0]) && g.Phase == from, "second path, back to " + from);
            Check(g.Players[0].PathsLeft == left - 2 && g.Players[0].Hand.Total == 0, "uses pieces but no resources");
            Check(g.LegalPaths(0).Count == 0, "paths cost resources again");
        }
    }

    static void RoadCrewLimits()
    {
        var g = NewGame();
        Give(g, 0, CharterType.RoadCrew);
        g.Players[0].PathsLeft = 0;
        Check(!g.PlayRoadCrew() && g.Players[0].Charters.Count == 1, "not playable without path pieces");
        g.Players[0].PathsLeft = 1;
        Check(g.PlayRoadCrew() && g.PlacePath(g.LegalPaths(0)[0]) && g.Phase == Phase.Roll, "one piece left places one path");

        // exactly one free edge on the whole board
        g = NewGame();
        Give(g, 0, CharterType.RoadCrew);
        int open = g.Board.Edges.First(e => e.Owner < 0 && g.Board.Vertices[e.A].Owner == 0).Id;
        foreach (var e in g.Board.Edges) if (e.Owner < 0 && e.Id != open) e.Owner = 1;
        Check(g.PlayRoadCrew() && g.PlacePath(open) && g.Phase == Phase.Roll, "ends early with no legal edge left");
        Give(g, 0, CharterType.RoadCrew);
        for (int i = 0; i < 4; i++) NextTurn(g);
        Check(!g.CanPlayCharter(0, CharterType.RoadCrew), "not playable without a legal edge");
    }

    static void RoadCrewWins()
    {
        var g = NewGame();
        Give(g, 0, CharterType.RoadCrew);
        // pay for paths until the player is one short of the award
        ToMain(g);
        int guard = 0;
        while (g.ComputeLongestPath(0) < 4 && guard++ < 12)
        {
            SetHand(g, 0, 1, 1, 0, 0, 0);
            int best = g.LegalPaths(0).OrderByDescending(e => LengthWith(g, e)).First();
            g.PlacePath(best);
        }
        Check(g.ComputeLongestPath(0) == 4, "test setup: length 4");
        for (int i = 0; i < 4; i++) NextTurn(g);
        int edge = -1;
        SetHand(g, 0, 0, 0, 0, 0, 0);
        SetBuildingPoints(g, 0, 8);
        Check(g.PlayRoadCrew(), "play");
        edge = g.LegalPaths(0).OrderByDescending(e => LengthWith(g, e)).First();
        g.PlacePath(edge);
        Check(g.Phase == Phase.GameOver && g.Winner == 0, "Longest Path from a free path wins before the roll");
    }

    static int LengthWith(Game g, int e)
    {
        g.Board.Edges[e].Owner = 0;
        int n = g.ComputeLongestPath(0);
        g.Board.Edges[e].Owner = -1;
        return n;
    }

    static void Bounty()
    {
        var g = NewGame();
        Give(g, 0, CharterType.Bounty, 2);
        SetHand(g, 0, 0, 0, 0, 0, 0);
        Check(!g.PlayBounty(ResourceBag.Of(1, 0, 0, 0, 0)), "not 1 card");
        Check(!g.PlayBounty(ResourceBag.Of(1, 1, 1, 0, 0)), "not 3 cards");
        Check(!g.PlayBounty(ResourceBag.Of(3, -1, 0, 0, 0)), "no negatives");
        Check(g.Players[0].Charters.Count == 2, "invalid picks don't use the card");
        Check(g.PlayBounty(ResourceBag.Of(0, 0, 0, 0, 2)), "two of the same");
        Check(g.Players[0].Hand[4] == 2 && g.Players[0].Hand.Total == 2 && g.Phase == Phase.Roll, "gains 2, phase unchanged");
        for (int i = 0; i < 4; i++) NextTurn(g);
        SetHand(g, 0, 0, 0, 0, 0, 0);
        Check(g.PlayBounty(ResourceBag.Of(1, 1, 0, 0, 0)) && g.Players[0].Hand.Total == 2, "two different");
    }

    static void Decree()
    {
        var g = NewGame();
        ToMain(g);
        Give(g, 0, CharterType.Decree);
        SetHand(g, 0, 0, 0, 0, 1, 0);
        SetHand(g, 1, 1, 0, 0, 3, 0);
        SetHand(g, 2, 0, 2, 0, 0, 0);
        SetHand(g, 3, 0, 0, 0, 2, 1);
        Check(!g.PlayDecree(-1) && !g.PlayDecree(5), "needs a real resource");
        Check(g.PlayDecree((int)Resource.Grain), "play");
        Check(g.Players[0].Hand[3] == 6 && g.Players.Skip(1).All(p => p.Hand[3] == 0), "takes all grain");
        Check(g.Players[1].Hand.Total == 1 && g.Players[2].Hand.Total == 2 && g.Players[3].Hand.Total == 1, "other cards untouched");
        Check(g.Phase == Phase.Main, "phase unchanged");
    }

    static void Monument()
    {
        var g = NewGame();
        ToMain(g);
        Give(g, 0, CharterType.Monument, 1);
        Check(g.VictoryPoints(0) == g.PublicVictoryPoints(0) + 1, "1 hidden point");
        Check(!g.CanPlayCharter(0, CharterType.Monument), "never played");

        // buying one for the winning point wins on the spot
        for (int seed = 1; seed < 200; seed++)
        {
            g = NewGame(seed);
            ToMain(g);
            SetBuildingPoints(g, 0, 9);
            SetHand(g, 0, 0, 0, 1, 1, 1);
            g.BuyCharter();
            bool monument = g.CharterCount(0, CharterType.Monument) == 1;
            Check(monument == (g.Phase == Phase.GameOver), "wins exactly when the card is a Monument, seed " + seed);
            if (monument) { Check(g.Winner == 0 && g.Log.Any(l => l.Contains("reveals 1 Monument")), "revealed on winning"); return; }
        }
        Check(false, "no seed drew a Monument");
    }

    static void Secrecy()
    {
        var g = NewGame();
        ToMain(g);
        for (int i = 0; i < 25; i++)
        {
            SetHand(g, 0, 0, 0, 1, 1, 1);
            g.BuyCharter();
            Check(CharterInfo.Names.All(n => !g.Log[g.Log.Count - 1].Contains(n)), "log must not name the bought card");
        }
    }

    static void StartOfTurnWin()
    {
        var g = NewGame();
        ToMain(g);
        SetBuildingPoints(g, 1, 10);
        Check(g.Phase == Phase.Main, "no win during someone else's turn");
        g.EndTurn();
        Check(g.Phase == Phase.GameOver && g.Winner == 1, "wins when their own turn starts");
    }

    static string Layout(int seed, int players)
    {
        var g = new Game(seed, new[] { "A", "B", "C", "D" }.Take(players).ToArray(), new bool[players]);
        return string.Join(" ", g.Board.Tiles.Select(t => t.Terrain + ":" + t.Number)) + " " + string.Join(" ", g.Board.Vertices.Select(v => v.Harbor));
    }

    static void Seeds()
    {
        int s;
        foreach (int n in new[] { 0, 1, 48213, 99999, int.MaxValue })
            Check(MapSeed.TryParse(n.ToString(), out s) && s == n, "exported seed " + n + " imports unchanged");
        Check(MapSeed.TryParse(" 48213\r\n", out s) && s == 48213, "surrounding whitespace is ignored");
        Check(MapSeed.TryParse("a", out s) && s == (int)(0xE40C292Cu % 1000000000), "words use FNV-1a, so they match on every machine");
        foreach (var word in new[] { "island", "-5", "99999999999", "My Isle" })
            Check(MapSeed.TryParse(word, out s) && s >= 0, "text seed " + word);
        foreach (var bad in new[] { null, "", "   ", "1\n2", new string('x', MapSeed.MaxLength + 1) })
            Check(!MapSeed.TryParse(bad, out s), "rejects unusable text");
        Check(Layout(48213, 4) == Layout(48213, 4), "same seed, same island");
        Check(Layout(48213, 4) == Layout(48213, 3), "player count doesn't change the island");
        Check(Layout(48213, 4) != Layout(48214, 4), "different seed, different island");
    }

    // ---------------------------------------------------------------- all-bot games

    static void Simulate(int games)
    {
        int finished = 0, rounds = 0, guardWins = 0, monumentWins = 0, bought = 0;
        var wins = new int[4];
        var gamesWith = new int[CharterInfo.Count];
        for (int seed = 1; seed <= games; seed++)
        {
            var g = new Game(seed, new[] { "A", "B", "C", "D" }, new[] { true, true, true, true });
            var played = new int[CharterInfo.Count];
            g.Logged += m => { for (int t = 0; t < CharterInfo.Count; t++) if (m.EndsWith(" plays a " + CharterInfo.Names[t] + ".")) played[t]++; };
            int steps = 0;
            while (g.Phase != Phase.GameOver && steps++ < 20000)
            {
                Bot.Step(g);
                if (!Invariants(g, played)) { Console.WriteLine("      seed " + seed + " step " + steps); return; }
            }
            bought += 25 - g.DeckCount;
            for (int t = 0; t < CharterInfo.Count; t++) if (played[t] > 0) gamesWith[t]++;
            if (g.Phase != Phase.GameOver) continue;
            finished++;
            rounds += g.TurnNumber;
            wins[g.Winner]++;
            if (g.StrongestGuardHolder == g.Winner) guardWins++;
            if (g.CharterCount(g.Winner, CharterType.Monument) > 0) monumentWins++;
        }
        Console.WriteLine("games " + games + ", finished " + finished + ", mean rounds " + ((double)rounds / Math.Max(1, finished)).ToString("0.0")
            + ", seat wins " + string.Join("/", wins) + ", Charters bought per game " + ((double)bought / games).ToString("0.0"));
        Console.WriteLine("winner held Strongest Guard " + guardWins + ", winner held a Monument " + monumentWins);
        foreach (var t in new[] { CharterType.Warden, CharterType.RoadCrew, CharterType.Bounty, CharterType.Decree })
        {
            Console.WriteLine("games with a " + t + " played: " + (100.0 * gamesWith[(int)t] / games).ToString("0") + "%");
            Check(gamesWith[(int)t] >= games * 0.2, "bots play " + t + " in at least 20% of games");
        }
        Check(finished >= games * 0.99, "at least 99% of games finish");
    }

    static bool Invariants(Game g, int[] played)
    {
        int before = failures;
        int held = g.Players.Sum(p => p.Charters.Count);
        Check(held + g.DeckCount + played.Sum() == 25, "25 Charters in total");
        Check(g.Players.Sum(p => p.WardensPlayed) == played[(int)CharterType.Warden], "played Wardens add up");
        foreach (var p in g.Players)
        {
            Check(p.Hand.Counts.All(n => n >= 0), "no negative hands");
            Check(p.PathsLeft >= 0 && p.PathsLeft + g.Board.Edges.Count(e => e.Owner == p.Id) == 15, "15 paths each");
        }
        int most = g.Players.Max(p => p.WardensPlayed);
        if (g.StrongestGuardHolder >= 0) Check(most >= 3 && g.Players[g.StrongestGuardHolder].WardensPlayed == most, "holder has the most Wardens");
        else Check(most < 3, "somebody holds the award from 3 Wardens");
        Check(g.Phase == Phase.RoadCrew == g.RoadCrewRemaining > 0, "Road Crew counter matches the phase");
        if (g.Phase == Phase.GameOver) Check(g.VictoryPoints(g.Winner) >= Game.PointsToWin && g.Winner == g.Current, "winner has the points on their own turn");
        return failures == before;
    }
}
