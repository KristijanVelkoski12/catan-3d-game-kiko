using Hexhaven.Core;
using UnityEngine;

namespace Hexhaven
{
    /// <summary>IMGUI panel for looking at and playing Charters, including the Bounty and Decree resource pickers.</summary>
    public partial class HexhavenGame
    {
        bool charterOpen;
        CharterType? picking;                       // Bounty or Decree while its resources are being chosen
        ResourceBag picked = new ResourceBag();

        void CancelCharterPick()
        {
            picking = null;
            picked = new ResourceBag();
        }

        void ClosePanels()
        {
            tradeOpen = false;
            charterOpen = false;
            CancelCharterPick();
        }

        /// <summary>Stays enabled on other players' turns: you may always look at your own cards.</summary>
        void ChartersButton(Rect rect)
        {
            GUI.enabled = true;
            bool playable = game.HasPlayableCharter(viewer);
            string text = "<b>Charters</b> (" + game.Players[viewer].Charters.Count + ")"
                + (playable ? "\n<size=11><color=#ffd34d>ready to play</color></size>" : "");
            if (GUI.Toggle(rect, charterOpen, text, button) == charterOpen) return;
            bool open = !charterOpen;
            ClosePanels();
            charterOpen = open;
            if (game.Phase == Phase.Main) mode = BuildMode.None;
        }

        void DrawCharters(Rect r, bool myTurn)
        {
            Panel(r);
            if (picking != null && myTurn && game.CanPlayCharter(viewer, picking.Value)) DrawCharterPicker(r, picking.Value);
            else DrawCharterHand(r, myTurn);
            GUI.enabled = true;
        }

        void DrawCharterHand(Rect r, bool myTurn)
        {
            GUI.Label(new Rect(r.x + 14, r.y + 8, 600, 22), "<b>Your Charters</b>  <size=12>play one per turn, never on the turn you bought it</size>", label);
            for (int i = 0; i < CharterInfo.Count; i++)
            {
                var type = (CharterType)i;
                int count = game.CharterCount(viewer, type);
                var cell = new Rect(r.x + 14 + i * 155, r.y + 36, 150, 152);
                Swatch(cell, new Color(1, 1, 1, count > 0 ? 0.14f : 0.04f));
                GUI.enabled = count > 0;
                GUI.Label(new Rect(cell.x + 8, cell.y + 4, 136, 22), "<b>" + CharterInfo.Names[i] + "</b> × " + count, label);
                GUI.Label(new Rect(cell.x + 8, cell.y + 28, 136, 76), CharterInfo.Effects[i], new GUIStyle(small) { wordWrap = true });

                string blocked = game.CharterBlockReason(viewer, type);
                var br = new Rect(cell.x + 6, cell.y + 110, 138, 36);
                if (count == 0) continue;
                if (blocked != null) { GUI.Label(br, "<size=11>" + blocked + "</size>", centered); continue; }
                GUI.enabled = myTurn;
                if (GUI.Button(br, "<b>Play</b>", button)) PlayCharter(type);
            }
        }

        void PlayCharter(CharterType type)
        {
            mode = BuildMode.None;
            if (type == CharterType.Bounty || type == CharterType.Decree)
            {
                CancelCharterPick();
                picking = type;      // the card is only used once the choice is confirmed
                return;
            }
            ClosePanels();
            if (type == CharterType.Warden) game.PlayWarden();
            else if (type == CharterType.RoadCrew) game.PlayRoadCrew();
        }

        void DrawCharterPicker(Rect r, CharterType type)
        {
            bool bounty = type == CharterType.Bounty;
            int needed = bounty ? Game.BountySize : 1;
            GUI.Label(new Rect(r.x + 14, r.y + 8, 700, 22), bounty
                ? "<b>Bounty</b>: choose 2 resources to take from the bank"
                : "<b>Decree</b>: choose a resource to take from every opponent", label);
            for (int i = 0; i < Res.Count; i++)
            {
                var cell = new Rect(r.x + 14 + i * 155, r.y + 44, 150, 76);
                string mark = picked[i] == 0 ? "" : bounty ? "  <color=#ffd34d>+" + picked[i] + "</color>" : "  <color=#ffd34d>✓</color>";
                if (!GUI.Button(cell, "<b>" + Res.Names[i] + "</b>" + mark + "\n<size=11>you hold " + game.Players[viewer].Hand[i] + "</size>", button)) continue;
                if (picked.Total >= needed) picked = new ResourceBag();   // a further click starts the choice again
                picked[i]++;
            }

            if (GUI.Button(new Rect(r.x + 14, r.y + 140, 150, 44), "Cancel", button)) { CancelCharterPick(); return; }
            GUI.enabled = picked.Total == needed;
            string confirm = !GUI.enabled ? "Choose " + (needed - picked.Total) + (picked.Total > 0 ? " more" : "")
                : bounty ? "Take " + picked : "Take all " + Res.Names[System.Array.IndexOf(picked.Counts, 1)];
            if (GUI.Button(new Rect(r.x + 172, r.y + 140, 612, 44), "<b>" + confirm + "</b>", button))
            {
                bool ok = bounty ? game.PlayBounty(picked) : game.PlayDecree(System.Array.IndexOf(picked.Counts, 1));
                if (ok) ClosePanels();
            }
        }
    }
}
