using System;
using System.Collections.Generic;

namespace Hexhaven.Core
{
    public enum CharterType { Warden = 0, Monument = 1, RoadCrew = 2, Bounty = 3, Decree = 4 }

    public static class CharterInfo
    {
        public const int Count = 5;
        public static readonly string[] Names = { "Warden", "Monument", "Road Crew", "Bounty", "Decree" };
        public static readonly string[] Effects =
        {
            "Move the storm and plunder 1 card. Play 3 for the Strongest Guard.",
            "Worth 1 secret point. Revealed when the game ends.",
            "Place up to 2 paths for free.",
            "Take any 2 resources from the bank.",
            "Name a resource. Every opponent gives you all of theirs.",
        };
        /// <summary>Copies of each type in the 25-card deck.</summary>
        public static readonly int[] DeckCounts = { 14, 5, 2, 2, 2 };
    }

    public class CharterCard
    {
        public CharterType Type;
        public int BoughtOnTurn;
    }

    /// <summary>
    /// Charters: the hidden cards bought from a shared 25-card deck. Rules: docs/01-RULES.md, R-8.
    /// One may be played per turn, before or after the roll, but never on the turn it was bought.
    /// </summary>
    public partial class Game
    {
        public const int StrongestGuardMin = 3;
        public const int RoadCrewPaths = 2;
        public const int BountySize = 2;

        readonly List<CharterType> deck = new List<CharterType>();   // last element = top
        int turnSerial;              // counts individual turns, unlike TurnNumber which counts rounds
        Phase stormReturnPhase = Phase.Main;
        Phase roadCrewReturnPhase = Phase.Main;

        public bool CharterPlayedThisTurn { get; private set; }
        public int StrongestGuardHolder = -1;
        public int RoadCrewRemaining { get; private set; }
        /// <summary>True while the storm is being moved by a Warden instead of a rolled 7.</summary>
        public bool StormFromWarden { get; private set; }
        public int DeckCount { get { return deck.Count; } }

        void BuildDeck()
        {
            var cards = new List<CharterType>();
            for (int t = 0; t < CharterInfo.Count; t++)
                for (int i = 0; i < CharterInfo.DeckCounts[t]; i++) cards.Add((CharterType)t);
            var shuffled = cards.ToArray();
            Board.Shuffle(shuffled, Rng);
            deck.AddRange(shuffled);
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Unplayed Charters of one type in a player's hand.</summary>
        public int CharterCount(int p, CharterType type)
        {
            int n = 0;
            foreach (var c in Players[p].Charters) if (c.Type == type) n++;
            return n;
        }

        int FindPlayable(int p, CharterType type)
        {
            var cards = Players[p].Charters;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].Type == type && cards[i].BoughtOnTurn < turnSerial) return i;
            return -1;
        }

        public bool CanBuyCharter(int p)
        {
            return p == Current && Phase == Phase.Main && deck.Count > 0 && Players[p].Hand.Contains(Costs.Charter);
        }

        public bool CanPlayCharter(int p, CharterType type) { return CharterBlockReason(p, type) == null; }

        public bool HasPlayableCharter(int p)
        {
            for (int t = 0; t < CharterInfo.Count; t++) if (CanPlayCharter(p, (CharterType)t)) return true;
            return false;
        }

        /// <summary>Why the player can't play this type right now, or null if they can.</summary>
        public string CharterBlockReason(int p, CharterType type)
        {
            if (type == CharterType.Monument) return "Counts automatically";
            if (CharterCount(p, type) == 0) return "None in hand";
            if (p != Current) return "Not your turn";
            if (Phase != Phase.Roll && Phase != Phase.Main) return "Finish the current step first";
            if (CharterPlayedThisTurn) return "Already played one this turn";
            if (FindPlayable(p, type) < 0) return "Bought this turn";
            if (type == CharterType.RoadCrew)
            {
                if (Players[p].PathsLeft <= 0) return "No paths left";
                if (!HasFreePathSite(p)) return "No legal path to place";
            }
            return null;
        }

        /// <summary>Is there an edge a Road Crew could use? Independent of phase, as it can be played before the roll.</summary>
        bool HasFreePathSite(int p)
        {
            foreach (var e in Board.Edges) if (e.Owner < 0 && ConnectsToNetwork(p, e.Id)) return true;
            return false;
        }

        // ------------------------------------------------------------------ actions

        public bool BuyCharter()
        {
            if (!CanBuyCharter(Current)) return false;
            var pl = CurrentPlayer;
            pl.Hand.Subtract(Costs.Charter);
            var type = deck[deck.Count - 1];
            deck.RemoveAt(deck.Count - 1);
            pl.Charters.Add(new CharterCard { Type = type, BoughtOnTurn = turnSerial });
            Say(pl.Name + " buys a Charter.");   // the log is public, so never name the type
            Version++;
            CheckWin();                          // a Monument can win on the turn it is bought
            return true;
        }

        void ConsumeCharter(CharterType type)
        {
            CurrentPlayer.Charters.RemoveAt(FindPlayable(Current, type));
            CharterPlayedThisTurn = true;
            Version++;
            Say(CurrentPlayer.Name + " plays a " + CharterInfo.Names[(int)type] + ".");
        }

        public bool PlayWarden()
        {
            if (!CanPlayCharter(Current, CharterType.Warden)) return false;
            ConsumeCharter(CharterType.Warden);
            CurrentPlayer.WardensPlayed++;
            UpdateStrongestGuard();
            CheckWin();                          // the award can win before the storm moves
            if (Phase != Phase.GameOver) BeginStormMove(Phase, true);
            return true;
        }

        void BeginStormMove(Phase returnTo, bool fromWarden)
        {
            stormReturnPhase = returnTo;
            StormFromWarden = fromWarden;
            Phase = Phase.MoveStorm;
        }

        void UpdateStrongestGuard()
        {
            int count = CurrentPlayer.WardensPlayed;
            if (StrongestGuardHolder == Current || count < StrongestGuardMin) return;
            if (StrongestGuardHolder >= 0 && count <= Players[StrongestGuardHolder].WardensPlayed) return; // ties keep the holder
            StrongestGuardHolder = Current;
            Say(CurrentPlayer.Name + " now holds the Strongest Guard (" + count + ").");
        }

        public bool PlayRoadCrew()
        {
            if (!CanPlayCharter(Current, CharterType.RoadCrew)) return false;
            ConsumeCharter(CharterType.RoadCrew);
            RoadCrewRemaining = Math.Min(RoadCrewPaths, CurrentPlayer.PathsLeft);
            roadCrewReturnPhase = Phase;
            Phase = Phase.RoadCrew;
            return true;
        }

        /// <summary>Called after each free path: ends the effect when both are placed or no legal spot remains.</summary>
        void AdvanceRoadCrew()
        {
            RoadCrewRemaining--;
            if (RoadCrewRemaining > 0 && LegalPaths(Current).Count > 0) return;
            RoadCrewRemaining = 0;
            Phase = roadCrewReturnPhase;
        }

        public bool PlayBounty(ResourceBag get)
        {
            if (!CanPlayCharter(Current, CharterType.Bounty) || get == null || get.Total != BountySize) return false;
            for (int r = 0; r < Res.Count; r++) if (get[r] < 0) return false;
            ConsumeCharter(CharterType.Bounty);
            CurrentPlayer.Hand.Add(get);
            Say(CurrentPlayer.Name + " takes " + get + " from the bank.");
            return true;
        }

        public bool PlayDecree(int resource)
        {
            if (resource < 0 || resource >= Res.Count || !CanPlayCharter(Current, CharterType.Decree)) return false;
            ConsumeCharter(CharterType.Decree);
            int total = 0;
            foreach (var pl in Players)
            {
                if (pl.Id == Current) continue;
                total += pl.Hand[resource];
                pl.Hand[resource] = 0;
            }
            CurrentPlayer.Hand[resource] += total;
            Say(CurrentPlayer.Name + " decrees " + Res.Names[resource] + " and takes " + total + ".");
            return true;
        }
    }
}
