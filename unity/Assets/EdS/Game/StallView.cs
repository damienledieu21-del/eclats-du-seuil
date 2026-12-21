using System.Collections.Generic;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier », décisions de Damien du 19 décembre 2026, 20 h 30 ; V3.24.6b : forge-armurerie et officine,
    /// location auprès du prévôt du marché) : en formes simples, sans modèle
    /// acheté, l'étal de chaque échoppe du joueur au marché du Bourg (tréteaux, auvent aux couleurs de l'échoppe, enseigne), garni des pièces
    /// posées (une forme par case, pains et pâtisseries en miches dorées), un client qui s'arrête quelques secondes à chaque vente en personne ;
    /// et la fenêtre de l'échoppe ouverte avec F à l'étal (louer, poser et reprendre, héler les passants, commande du jour). Affichage
    /// seulement : chaque geste passe par le cœur (refus atomiques), aucun obstacle.
    /// </summary>
    public sealed class StallView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Wood = new Color(0.47f, 0.33f, 0.2f), DarkWood = new Color(0.3f, 0.21f, 0.13f), Canvas = new Color(0.86f, 0.78f, 0.6f),
            Stripe = new Color(0.62f, 0.2f, 0.16f), Crust = new Color(0.78f, 0.52f, 0.24f), Golden = new Color(0.9f, 0.68f, 0.3f), Cream = new Color(0.95f, 0.9f, 0.78f),
            Cloth = new Color(0.32f, 0.36f, 0.5f), Skin = new Color(0.86f, 0.7f, 0.58f);

        // V3.24.6b : les couleurs de la forge-armurerie (fer, toile sombre) et de l'officine (fioles, toile verte), en formes simples.
        private static readonly Color Iron = new Color(0.45f, 0.47f, 0.5f), BrightIron = new Color(0.7f, 0.72f, 0.75f), Soot = new Color(0.22f, 0.22f, 0.24f),
            Herb = new Color(0.38f, 0.55f, 0.3f), Vial = new Color(0.55f, 0.75f, 0.6f), Leaf = new Color(0.24f, 0.42f, 0.22f);

        // V3.24.6c : les couleurs de la menuiserie (bois clair, toile ocre) et de l'atelier de lapidaire (pierre, cristal, toile bleue).
        private static readonly Color Plank = new Color(0.68f, 0.5f, 0.32f), Oak = new Color(0.8f, 0.63f, 0.42f), Ochre = new Color(0.72f, 0.48f, 0.18f),
            Stone = new Color(0.62f, 0.61f, 0.58f), Crystal = new Color(0.72f, 0.85f, 0.95f), Slate = new Color(0.25f, 0.33f, 0.5f);

        // V3.24.6d : les couleurs de la poissonnerie (écailles, toile d'eau) et du comptoir de minerai (minerai, lingots, toile rouille).
        private static readonly Color Scales = new Color(0.55f, 0.65f, 0.72f), FreshScales = new Color(0.78f, 0.88f, 0.94f), Water = new Color(0.2f, 0.45f, 0.55f),
            Ore = new Color(0.42f, 0.36f, 0.33f), Ingot = new Color(0.75f, 0.55f, 0.38f), Rust = new Color(0.55f, 0.3f, 0.18f);

        /// <summary>V3.24.6b : rayures de l'auvent selon le métier de l'échoppe (rouge du four par défaut).</summary>
        private static Color StripeOf(ArtisanStall s)
        {
            switch (s.Profession)
            {
                case "forge": return Soot;
                case "herboristerie": return Leaf;
                case "bucheronnage": return Ochre;   // V3.24.6c
                case "taille_de_pierre": return Slate;
                case "peche": return Water;   // V3.24.6d
                case "minage": return Rust;
                default: return Stripe;
            }
        }

        /// <summary>V3.24.6b : teinte d'une pièce posée selon le métier (miches, fers, fioles), plus claire pour une pièce de qualité.</summary>
        private static Color GoodsOf(ArtisanStall s, ItemQuality quality, bool fresh = false)
        {
            bool fine = quality != ItemQuality.Normal;
            if (s.Profession == "forge") return fine ? BrightIron : Iron;
            if (s.Profession == "herboristerie") return fine ? Vial : Herb;
            if (s.Profession == "bucheronnage") return fine ? Oak : Plank;   // V3.24.6c
            if (s.Profession == "taille_de_pierre") return fine ? Crystal : Stone;
            if (s.Profession == "peche") return fresh ? FreshScales : Scales;   // V3.24.6d : un poisson du jour brille
            if (s.Profession == "minage") return fine ? Ingot : Ore;
            return fine ? Golden : Crust;
        }

        /// <summary>
        /// V3.24.6b, V3.24.6c : forme d'une pièce posée selon le métier : fers et meubles (cubes) à la forge-armurerie, à la menuiserie et chez
        /// le lapidaire, fioles (cylindres) à l'officine, miches (sphères) ailleurs ; <paramref name="scale"/> : ses proportions.
        /// </summary>
        private static PrimitiveType ShapeOf(ArtisanStall s, float size, out Vector3 scale)
        {
            switch (s.Profession)
            {
                case "forge":
                    scale = new Vector3(size, size * 0.25f, size * 0.7f);
                    return PrimitiveType.Cube;
                case "herboristerie":
                    scale = new Vector3(size * 0.5f, size * 0.5f, size * 0.5f);
                    return PrimitiveType.Cylinder;
                case "bucheronnage":
                    scale = new Vector3(size, size * 0.6f, size * 0.6f);
                    return PrimitiveType.Cube;
                case "taille_de_pierre":
                    scale = new Vector3(size * 0.7f, size * 0.7f, size * 0.7f);
                    return PrimitiveType.Cube;
                case "peche":   // V3.24.6d : des poissons allongés
                    scale = new Vector3(size * 1.3f, size * 0.35f, size * 0.5f);
                    return PrimitiveType.Sphere;
                case "minage":
                    scale = new Vector3(size * 0.8f, size * 0.5f, size * 0.6f);
                    return PrimitiveType.Cube;
                default:
                    scale = new Vector3(size, size * 0.6f, size);
                    return PrimitiveType.Sphere;
            }
        }

        /// <summary>Lignes du sac par page de la fenêtre.</summary>
        public const int BagLines = 8;

        /// <summary>Un client reste à l'étal ce temps-là après son achat (secondes de jeu : 100 ticks du monde).</summary>
        public const long VisitTicks = 100;

        private readonly GameObject _root;
        private GameObject _built;
        private string _key;
        private float _since = 1f;
        private int _bagPage;
        private readonly List<GameObject> _visitors = new List<GameObject>();

        // Relecture indépendante de la PR #408 : la clé du décor ne se refait (chaîne, StringBuilder) que si l'état des échoppes, la zone ou le
        // catalogue changent de référence (l'état sauvegardé est immuable : remplacé à chaque changement).
        private object _keyState, _keyZone, _keyBook;
        private bool _keyOutside;

        public StallView()
        {
            _root = new GameObject("Échoppes d'artisan (V3.24.6)");
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure : l'étal refait quand ses pièces changent (relu deux fois par seconde), les clients à l'étal.</summary>
        public void Sync(AdventureSession a, float deltaTime)
        {
            if (a == null || a.World == null) return;
            _since += deltaTime;
            if (_since >= 0.5f)
            {
                _since = 0f;
                bool outside = a.World.InStoryZone && a.World.Definition != null && !a.InScene && a.StallsBook != null;
                bool same = outside == _keyOutside && ReferenceEquals(_keyState, a.World.StallsState) && ReferenceEquals(_keyZone, a.World.Definition)
                    && ReferenceEquals(_keyBook, a.StallsBook) && _key != null;
                if (!same)
                {
                    _keyOutside = outside;
                    _keyState = a.World.StallsState;
                    _keyZone = a.World.Definition;
                    _keyBook = a.StallsBook;
                    string key = outside ? Key(a) : string.Empty;
                    if (key != _key)
                    {
                        _key = key;
                        Rebuild(a, outside);
                    }
                }
            }
            Visitors(a);
            if (a.StallOpen == null) _bagPage = 0;
        }

        private static string Key(AdventureSession a)
        {
            var b = new System.Text.StringBuilder(a.World.Definition.Id);
            foreach (ArtisanStall s in a.StallsBook.Stalls)
            {
                b.Append('|').Append(s.Id);
                if (a.World.StallsState.Of(s.Id) is SavedStall st)
                {
                    b.Append(":loue:").Append(s.TierIndex(st.Reputation));
                    foreach (SavedStallSlot slot in st.Slots) b.Append(',').Append(slot.Item).Append('x').Append(slot.Count).Append(slot.FreshDay >= 0 ? "f" : "");
                }
            }
            return b.ToString();
        }

        private void Rebuild(AdventureSession a, bool outside)
        {
            if (_built != null) Object.Destroy(_built);
            _built = new GameObject("Étals");
            _built.transform.SetParent(_root.transform, false);
            if (!outside) return;
            foreach (ArtisanStall s in a.StallsBook.Stalls)
                if (s.Zone == a.World.Definition.Id) Stall(s, a.World.StallsState.Of(s.Id));
        }

        // --- L'étal --------------------------------------------------------------------------------------------------------------

        private void Stall(ArtisanStall s, SavedStall state)
        {
            Transform t = Anchor("étal " + s.Id, s.At.X.Raw / 10000f, s.At.Z.Raw / 10000f, s.Facing.X.Raw / 10000f, s.Facing.Z.Raw / 10000f);
            // Tréteaux et plateau, côté place (le joueur se tient derrière, les clients devant).
            Piece(PrimitiveType.Cube, "plateau", Wood, t, new Vector3(0f, 0.85f, 0f), new Vector3(2.6f, 0.08f, 1.1f));
            for (int i = 0; i < 4; i++)
                Piece(PrimitiveType.Cube, "pied" + i, DarkWood, t, new Vector3((i % 2) * 2.3f - 1.15f, 0.42f, (i / 2) * 0.8f - 0.4f), new Vector3(0.1f, 0.84f, 0.1f));
            // Auvent rayé sur quatre perches (rayures : l'échoppe est louée ; toile nue : à louer).
            for (int i = 0; i < 4; i++)
                Piece(PrimitiveType.Cube, "perche" + i, DarkWood, t, new Vector3((i % 2) * 2.5f - 1.25f, 1.25f, (i / 2) * 1.3f - 0.65f), new Vector3(0.07f, 2.5f, 0.07f));
            Piece(PrimitiveType.Cube, "auvent", Canvas, t, new Vector3(0f, 2.5f, 0f), new Vector3(2.8f, 0.05f, 1.6f), Quaternion.Euler(-8f, 0f, 0f));
            if (state != null)
                for (int i = 0; i < 4; i++)
                    Piece(PrimitiveType.Cube, "rayure" + i, StripeOf(s), t, new Vector3(-1.05f + 0.7f * i, 2.53f, 0f), new Vector3(0.3f, 0.05f, 1.62f), Quaternion.Euler(-8f, 0f, 0f));
            // L'enseigne, côté place.
            Piece(PrimitiveType.Cube, "enseigne", Cream, t, new Vector3(0f, 2.2f, 0.8f), new Vector3(1.1f, 0.35f, 0.04f));
            if (state == null) return;
            // Les pièces posées : une forme par case (jusqu'à trois miches par case, plus grosses pour une pièce rare).
            for (int i = 0; i < state.Slots.Count; i++)
            {
                SavedStallSlot slot = state.Slots[i];
                float x = -1.05f + (i % 6) * 0.42f, z = i < 6 ? 0.25f : -0.25f;
                int shown = Mathf.Min(3, slot.Count);
                float size = s.Good(slot.Item) is StallGood g && g.Price >= 60 ? 0.34f : 0.22f;
                Color tone = GoodsOf(s, slot.Quality, slot.FreshDay >= 0);
                PrimitiveType shape = ShapeOf(s, size, out Vector3 scale);
                for (int k = 0; k < shown; k++)
                    Piece(shape, "piece" + i + "_" + k, tone, t, new Vector3(x + (k - 1) * 0.08f, 0.93f + 0.07f * k, z), scale);
            }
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

        private Transform Anchor(string name, float x, float z, float fx, float fz)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_built.transform, false);
            go.transform.position = StyleWorld.OnGround(new Vector3(x, 0f, z));
            go.transform.rotation = Quaternion.LookRotation(new Vector3(fx, 0f, fz));
            return go.transform;
        }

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
