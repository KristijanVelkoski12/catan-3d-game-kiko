# Decisions

Interpretations made where the request or the specification left room (see `CLAUDE.md`).

## Charters in the prototype (2026-12-27)

| Topic | Decision | Why |
|---|---|---|
| Where to implement | `prototype/` | It is the only playable version. `game/` does not exist yet and `scaffold/` contains only engine signatures |
| Card names | Warden, Monument, Road Crew, Bounty, Decree, Strongest Guard | The originality rule in `CLAUDE.md`. The mapping to the classic terms is in `11-CHARTERS.md` |
| Details not in the request: cost, timing, one per turn, not on the turn bought | Followed R-4.2, R-8 and R-11.4 | The requested deck and effects already match those rules, so `01-RULES.md` needed no change |
| Bank stock | Still unlimited in the prototype | A finite bank (R-1.3, R-5.3) would change production and trading, not just Charters |
| Plunder victim | Still random when several opponents qualify, for Wardens as for a 7 | Keeps both cases the same. Choosing the victim (R-7.4) is a separate planned item |
| Victory check at the start of a turn | Added (R-12.3) | An award gained during someone else's turn, together with Monuments, can reach the target |

## Island seeds in the prototype (2026-12-27)

| Topic | Decision | Why |
|---|---|---|
| What is shared | The seed number only | It is enough to rebuild the island, and easy to read out or type |
| Where to import | Start menu only | Loading another island means starting a new game |
| Text seeds | Hashed with FNV-1a instead of `string.GetHashCode` | .NET doesn't guarantee the built-in hash is the same everywhere. A word seed used before this change now gives a different island; number seeds are unaffected |
