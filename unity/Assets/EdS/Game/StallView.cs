using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30 ; V3.24.6b : forge-armurerie et officine,
    /// location auprès du prévôt du marché) : l'étal de chaque échoppe du
    /// joueur au marché du Bourg (« StallView.Etals.cs »), un villageois qui vient à chaque vente en personne (« StallView.Clients.cs ») ;
    /// et la fenêtre de l'échoppe ouverte avec F à l'étal (louer, poser et reprendre, héler les passants, commande du jour). Affichage
    /// seulement : chaque geste passe par le cœur (refus atomiques), aucun obstacle.
    /// </summary>
    public sealed partial class StallView
    {
        /// <summary>Lignes du sac par page de la fenêtre.</summary>
        public const int BagLines = 8;

        private readonly GameObject _root;
        private int _bagPage;

        public StallView()
        {
            _root = new GameObject("Échoppes d'artisan (V3.24.6)");
        }

        public void Destroy()
        {
            Forget();
            Dismiss();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure : les étals (<see cref="Stalls"/> : refaits seulement quand ils changent) et leurs clients.</summary>
        public void Sync(AdventureSession a, float deltaTime)
        {
            if (a == null || a.World == null) return;
            Stalls(a, deltaTime);
            Clients(a, deltaTime);
            if (a.StallOpen == null) _bagPage = 0;
        }

        // --- La fenêtre de l'échoppe ---------------------------------------------------------------------------------------------

        /// <summary>Dessine la fenêtre de l'échoppe (dans <c>OnGUI</c>, après <see cref="Hud.Begin"/>) ; rend vrai si elle est refermée.</summary>
        public bool DrawPanel(AdventureSession a)
        {
            if (a == null || a.StallOpen == null) return false;
            if (a.StallHaggle != null || a.StallOutcome != null) return Haggle(a);   // V3.30.0 : un client marchande, ou vient de finir
            float w = Mathf.Min(1400f, Hud.Width - 80f), h = 830f, x = (Hud.Width - w) / 2f, y = 100f;
            Hud.Panel(new Rect(x, y, w, h), new Color(0.16f, 0.12f, 0.08f, 0.94f));
            Hud.Panel(new Rect(x + 12, y + 12, w - 24, h - 24), new Color(0.82f, 0.75f, 0.58f, 0.2f));
            Hud.Title(new Rect(x + 30, y + 22, w - 60, 48), a.StallTitle);
            bool closed = false;
            if (!a.StallRented)
            {
                Hud.Text(new Rect(x + 30, y + 90, w - 60, 180), Hud.Plain(a.StallRentText));
                // V3.24.6b (décision de Damien du 20 décembre 2026) : avec le prévôt du marché, l'étal se loue auprès de lui (son dialogue) ;
                // sans prévôt (catalogue de version 1), ici.
                if (!a.StallRentByProvost && Hud.Button(new Rect(x + 30, y + 290, 320, 50), a.StallRentButton, true)) a.RentStall();
            }
            else Rented(a, x, y, w, h);
            // V3.25.3 : ce que la grande commande attend de cette échoppe, louée ou non (de ta main, sinon par l'artisan).
            string grand = a.StallGrandText;
            if (grand != null)
            {
                Hud.SmallFit(new Rect(x + 30, y + h - 122, w - 340, 48), Hud.Plain(grand), 2);
                if (Hud.Button(new Rect(x + w - 300, y + h - 122, 270, 44), a.StallGrandButton, true)) a.GiveStallGrandPart();
            }
            if (Hud.Button(new Rect(x + w - 190, y + h - 66, 160, 44), a.Text("text.v3246.stall.close"), true))
            {
                a.CloseStall();
                closed = true;
            }
            return closed;
        }

        private void Rented(AdventureSession a, float x, float y, float w, float h)
        {
            Hud.Small(new Rect(x + 30, y + 74, w - 60, 30), Hud.Plain(a.StallTierText));
            Hud.Small(new Rect(x + 30, y + 104, w - 60, 30), Hud.Plain(a.StallDayText));
            float half = (w - 80f) / 2f;
            // L'étal, à gauche : une ligne par case, « Reprendre ».
            Hud.Text(new Rect(x + 30, y + 140, half, 34), Hud.Plain(a.StallSlotsTitle));
            IReadOnlyList<StallSlotLine> slots = a.StallSlots();
            if (slots.Count == 0) Hud.Small(new Rect(x + 30, y + 180, half, 30), a.Text("text.v3246.stall.empty_stall"));
            for (int i = 0; i < slots.Count && i < 12; i++)
            {
                float ly = y + 178 + i * 36;
                // Essai du 23 décembre 2026 : une ligne par case ; un long nom rapetisse, le prix a sa colonne et reste toujours lisible.
                Hud.SmallFit(new Rect(x + 30, ly + 4, half - 250, 28), Hud.Plain(slots[i].Name), 1);
                Hud.SmallFit(new Rect(x + 30 + half - 245, ly + 4, 100, 28), slots[i].Price, 1);
                if (Hud.Button(new Rect(x + 30 + half - 140, ly, 130, 32), a.Text("text.v3246.stall.take"), true)) a.TakeFromStall(slots[i].Index);
            }
            // Le sac, à droite : les pièces que l'échoppe vend, « Poser 1 », « Poser tout ».
            float rx = x + 50 + half;
            Hud.Text(new Rect(rx, y + 140, half, 34), a.Text("text.v3246.stall.bag"));
            IReadOnlyList<StallBagLine> bag = a.StallBag();
            if (bag.Count == 0) Hud.Small(new Rect(rx, y + 180, half, 30), a.Text("text.v3246.stall.empty_bag"));
            int pages = Mathf.Max(1, (bag.Count + BagLines - 1) / BagLines);
            _bagPage = Mathf.Clamp(_bagPage, 0, pages - 1);
            for (int i = 0; i < BagLines; i++)
            {
                int k = _bagPage * BagLines + i;
                if (k >= bag.Count) break;
                StallBagLine line = bag[k];
                float ly = y + 178 + i * 50;
                Hud.SmallFit(new Rect(rx, ly, half - 250, 48), Hud.Plain(line.Text), 2);
                if (Hud.Button(new Rect(rx + half - 240, ly, 110, 40), a.Text("text.v3246.stall.place_one"), line.Placeable >= 1)) a.PlaceOnStall(line.Place, 1);
                if (Hud.Button(new Rect(rx + half - 120, ly, 120, 40), string.Format(a.Text("text.v3246.stall.place_all"), line.Placeable), line.Placeable >= 2))
                    a.PlaceOnStall(line.Place, line.Placeable);
            }
            if (pages > 1)
            {
                float py = y + 178 + BagLines * 50;
                if (Hud.Button(new Rect(rx, py, 90, 36), "◀", _bagPage > 0)) _bagPage--;
                Hud.Small(new Rect(rx + 100, py + 4, 100, 30), (_bagPage + 1) + " / " + pages);
                if (Hud.Button(new Rect(rx + 200, py, 90, 36), "▶", _bagPage < pages - 1)) _bagPage++;
            }
            // La commande, en bas : celle en cours (Livrer) ou celle du jour (Accepter).
            float oy = y + h - 190;
            string order = a.StallOrderText;
            string offer = a.StallOfferText;
            if (order != null)
            {
                Hud.Small(new Rect(x + 30, oy, w - 260, 60), Hud.Plain(order));
                if (Hud.Button(new Rect(x + w - 220, oy, 190, 44), a.Text("text.v3246.stall.deliver"), a.StallOrderReady)) a.DeliverStallOrder();
            }
            else if (offer != null)
            {
                Hud.Small(new Rect(x + 30, oy, w - 260, 60), Hud.Plain(offer));
                if (Hud.Button(new Rect(x + w - 220, oy, 190, 44), a.Text("text.v3246.stall.accept"), true)) a.TakeStallOrder();
            }
            else Hud.Small(new Rect(x + 30, oy, w - 260, 30), a.Text("text.v3246.stall.no_order"));
            if (Hud.Button(new Rect(x + 30, y + h - 66, 300, 44), a.Text("text.v3246.stall.call"), a.StallCanCall)) a.CallCustomer();
        }

        // --- Le client qui marchande (V3.30.0) --------------------------------------------------------------------------------------

        /// <summary>
        /// La scène, au même style, en plus petit : ce qu'il dit, la pièce et son prix affiché, trois réponses (aussi 1, 2, 3, et les flèches pour ta contre-offre) ;
        /// « Laisser réfléchir » (4, F ou Échap) referme : le client paiera le prix affiché. Rend vrai si l'écran est refermé.
        /// </summary>
        private static bool Haggle(AdventureSession a)
        {
            float w = Mathf.Min(1100f, Hud.Width - 80f), h = 460f, x = (Hud.Width - w) / 2f, y = 300f;
            Hud.Panel(new Rect(x, y, w, h), new Color(0.16f, 0.12f, 0.08f, 0.94f));
            Hud.Panel(new Rect(x + 12, y + 12, w - 24, h - 24), new Color(0.82f, 0.75f, 0.58f, 0.2f));
            StallHaggleView v = a.StallHaggle;
            if (v == null)
            {
                (string words, string result) = a.StallOutcome.Value;
                Hud.Title(new Rect(x + 30, y + 22, w - 60, 48), a.StallTitle);
                Hud.Text(new Rect(x + 30, y + 110, w - 60, 90), Hud.Plain(words));
                Hud.Text(new Rect(x + 30, y + 220, w - 60, 60), Hud.Plain(result));
                if (Hud.Button(new Rect(x + w - 330, y + h - 74, 300, 46), a.Text("text.v330.clients.back"), true)) a.DismissStallOutcome();
                return false;
            }
            Hud.Title(new Rect(x + 30, y + 22, w - 60, 48), v.Title);
            if (v.Memory != null) Hud.SmallFit(new Rect(x + 30, y + 78, w - 60, 30), Hud.Plain(v.Memory), 1);
            Hud.Text(new Rect(x + 30, y + 114, w - 60, 76), Hud.Plain(v.Words));
            Hud.SmallFit(new Rect(x + 30, y + 200, w - 60, 30), Hud.Plain(v.Piece), 1);
            Hud.Text(new Rect(x + 30, y + 232, 400, 36), v.Offer);
            Hud.SmallFit(new Rect(x + 440, y + 236, w - 470, 30), v.Mood, 1);
            float third = (w - 80f) / 3f, by = y + 288;
            if (Hud.Button(new Rect(x + 30, by, third, 50), v.Accept, true)) a.AnswerStall(EdS.World.StallAnswer.Accept);
            else if (Hud.Button(new Rect(x + 40 + third, by, third, 50), v.Hold, true)) a.AnswerStall(EdS.World.StallAnswer.Hold);
            else if (v.Counter != null)
            {
                float cx = x + 50 + third * 2f;
                if (Hud.Button(new Rect(cx, by, 52, 50), "-", v.CanLower)) a.NudgeStallCounter(-1);
                if (Hud.Button(new Rect(cx + third - 52, by, 52, 50), "+", v.CanRaise)) a.NudgeStallCounter(1);
                if (Hud.Button(new Rect(cx + 58, by, third - 116, 50), v.Counter, true)) a.AnswerStall(EdS.World.StallAnswer.Counter);
            }
            Hud.SmallFit(new Rect(x + 30, y + h - 70, w - 380, 46), a.Text("text.v330.clients.ignore_note"), 2);
            if (!Hud.Button(new Rect(x + w - 330, y + h - 74, 300, 46), a.Text("text.v330.clients.ignore"), true)) return false;
            a.CloseStall();
            return true;
        }
    }
}
