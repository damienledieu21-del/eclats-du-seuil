using System.Collections.Generic;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30 ; V3.24.6b : forge-armurerie et officine,
    /// location auprès du prévôt du marché) : l'étal de chaque échoppe du
    /// joueur au marché du Bourg (« StallView.Etals.cs »), un client qui s'arrête quelques secondes à chaque vente en personne ;
    /// et la fenêtre de l'échoppe ouverte avec F à l'étal (louer, poser et reprendre, héler les passants, commande du jour). Affichage
    /// seulement : chaque geste passe par le cœur (refus atomiques), aucun obstacle.
    /// </summary>
    public sealed partial class StallView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Wood = new Color(0.47f, 0.33f, 0.2f), Cloth = new Color(0.32f, 0.36f, 0.5f), Skin = new Color(0.86f, 0.7f, 0.58f);

        /// <summary>Lignes du sac par page de la fenêtre.</summary>
        public const int BagLines = 8;

        /// <summary>Un client reste à l'étal ce temps-là après son achat (secondes de jeu : 100 ticks du monde).</summary>
        public const long VisitTicks = 100;

        private readonly GameObject _root;
        private int _bagPage;
        private readonly List<GameObject> _visitors = new List<GameObject>();

        public StallView()
        {
            _root = new GameObject("Échoppes d'artisan (V3.24.6)");
        }

        public void Destroy()
        {
            Forget();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure : les étals (<see cref="Stalls"/> : refaits seulement quand ils changent) et leurs clients.</summary>
        public void Sync(AdventureSession a, float deltaTime)
        {
            if (a == null || a.World == null) return;
            Stalls(a, deltaTime);
            Visitors(a);
            if (a.StallOpen == null) _bagPage = 0;
        }

        // --- Les clients ---------------------------------------------------------------------------------------------------------

        private void Visitors(AdventureSession a)
        {
            IReadOnlyList<(string Stall, long Tick)> visits = a.StallVisits;
            long now = a.World.Zone.WorldTick;
            int shown = 0;
            for (int i = 0; i < visits.Count; i++)
            {
                (string id, long tick) = visits[i];
                if (now - tick > VisitTicks || now < tick || a.StallsBook == null || !(a.StallsBook.Stall(id) is ArtisanStall s)
                    || a.World.Definition == null || s.Zone != a.World.Definition.Id) continue;
                while (_visitors.Count <= shown) _visitors.Add(Visitor(shown));
                GameObject v = _visitors[shown];
                float fx = s.Facing.X.Raw / 10000f, fz = s.Facing.Z.Raw / 10000f;
                float side = (shown - 1) * 0.7f;
                var at = new Vector3(s.At.X.Raw / 10000f + fx * 1.5f + fz * side, 0f, s.At.Z.Raw / 10000f + fz * 1.5f - fx * side);
                v.transform.position = StyleWorld.OnGround(at);
                v.transform.rotation = Quaternion.LookRotation(new Vector3(-fx, 0f, -fz));
                v.SetActive(true);
                shown++;
            }
            for (int i = shown; i < _visitors.Count; i++) _visitors[i].SetActive(false);
        }

        private GameObject Visitor(int index)
        {
            var go = new GameObject("client " + index);
            go.transform.SetParent(_root.transform, false);
            Piece(PrimitiveType.Capsule, "corps", Cloth, go.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.5f, 0.8f, 0.5f));
            Piece(PrimitiveType.Sphere, "tete", Skin, go.transform, new Vector3(0f, 1.75f, 0f), new Vector3(0.3f, 0.3f, 0.3f));
            Piece(PrimitiveType.Cube, "panier", Wood, go.transform, new Vector3(0.3f, 0.9f, 0.15f), new Vector3(0.3f, 0.18f, 0.22f));
            go.SetActive(false);
            return go;
        }

        // --- La fenêtre de l'échoppe ---------------------------------------------------------------------------------------------

        /// <summary>Dessine la fenêtre de l'échoppe (dans <c>OnGUI</c>, après <see cref="Hud.Begin"/>) ; rend vrai si elle est refermée.</summary>
        public bool DrawPanel(AdventureSession a)
        {
            if (a == null || a.StallOpen == null) return false;
            float w = Mathf.Min(1180f, Hud.Width - 80f), h = 830f, x = (Hud.Width - w) / 2f, y = 100f;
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
                Hud.Small(new Rect(x + 30, ly + 4, half - 150, 30), Hud.Plain(slots[i].Text));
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
                Hud.Small(new Rect(rx, ly + 4, half - 250, 40), Hud.Plain(line.Text));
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

        // --- Formes ------------------------------------------------------------------------------------------------------------------

        private static Transform Piece(PrimitiveType shape, string name, Color color, Transform parent, Vector3 at, Vector3 scale, Quaternion? rotation = null)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = MaterialFor(color);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = at;
            piece.transform.localScale = scale;
            if (rotation is Quaternion r) piece.transform.localRotation = r;
            return piece.transform;
        }

        private static Material MaterialFor(Color color)
        {
            if (Materials.TryGetValue(color, out Material m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }
    }
}
