using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23.10 (essai en jeu du 15 décembre 2026 : aucun juge ni rival au lac le jour du concours ; ni chien ni chenil à la ferme pour le
    /// dressage de Brisecanne) : les silhouettes placées par le cœur (<see cref="AdventureSession.StageFigures"/>) et le chenil de la ferme
    /// (<see cref="FarmKennel"/>). Corps faits comme ceux des PNJ et des compagnons (<see cref="StyleLook.Dress"/> : un corps humain pour le
    /// juge et les quatre rivaux, le corps du compagnon Brisecanne pour le chien), sinon la capsule de repli ; nom au-dessus d'eux à portée
    /// (<see cref="Labels"/>). Le chenil est fait de formes simples (niche de planches, toit, gamelle, enclos bas), sans achat ni obstacle.
    /// Un chien qui suit le personnage (dressage) marche à 1,8 m derrière lui. V3.23.13 : la cage de la garde autour de Mâchefer
    /// (<see cref="GuardCage"/> ; ses côtés sont des obstacles bas du cœur, que <see cref="SpaceView"/> ne dessine pas). Affichage seulement :
    /// rien ne change dans la partie.
    /// </summary>
    public sealed class StageFiguresView
    {
        private sealed class Shown
        {
            public GameObject Body;
            public StyleBody Look;
            public StageFigure Data;
            public bool Active;
            public int Seen;
            public float Height;
        }

        private static readonly Color Wood = new Color(0.45f, 0.32f, 0.2f), Roof = new Color(0.32f, 0.2f, 0.14f), Bowl = new Color(0.55f, 0.56f, 0.58f),
            Person = new Color(0.85f, 0.78f, 0.6f), Dog = new Color(0.62f, 0.42f, 0.22f);

        /// <summary>Distance (m) d'un chien qui suit, derrière le personnage ; vitesse (m/s) à laquelle il rattrape sa place.</summary>
        public const float FollowBehind = 1.8f, FollowSpeed = 5.5f;

        /// <summary>Distance (m) sous laquelle le nom d'une silhouette se montre.</summary>
        public const float LabelRange = 14f;

        private readonly Dictionary<string, Shown> _bodies = new Dictionary<string, Shown>();
        private readonly List<string> _gone = new List<string>();
        private GameObject _root, _kennel, _cage;
        private Transform _cageDoor;
        private GameObject _cageLock;
        private float _cageDoorAngle;
        private int _frame;

        /// <summary>V3.23.13 : angle (degrés, autour de la verticale) de la porte de la cage ouverte, et vitesse à laquelle elle tourne (degrés/s).</summary>
        public const float CageDoorOpen = -100f, CageDoorSpeed = 120f;

        private static readonly Color Iron = new Color(0.2f, 0.2f, 0.22f), Stone = new Color(0.5f, 0.48f, 0.44f), Straw = new Color(0.78f, 0.66f, 0.32f),
            Brass = new Color(0.72f, 0.56f, 0.22f);

        public void Sync(AdventureSession a, Transform player, float deltaTime)
        {
            if (a == null) return;
            if (_root == null) _root = new GameObject("Silhouettes : juge, rivaux, Brisecanne (V3.23.10)");
            Kennel(a);
            Cage(a, deltaTime);
            IReadOnlyList<StageFigure> figures = a.InScene ? null : a.StageFigures();
            _frame++;
            int count = figures != null ? figures.Count : 0;
            for (int i = 0; i < count; i++)
            {
                StageFigure f = figures[i];
                if (!_bodies.TryGetValue(f.Id, out Shown s) || s.Body == null) _bodies[f.Id] = s = Make(f);
                s.Seen = _frame;
                s.Data = f;
                Vector3 target = new Vector3((float)f.X, 0f, (float)f.Z);
                if (f.Follows && player != null)
                {
                    Vector3 back = player.position - player.forward * FollowBehind;
                    target = new Vector3(back.x, 0f, back.z);
                }
                // Revue Codex de la PR #381 (P2) : StyleLook.Dress habille une capsule centrée au-dessus du sol (les pieds à y = −1 en local),
                // comme CompanionFallbackView : le centre est à la demi-hauteur effective de la capsule (son échelle en y) au-dessus du sol.
                float lift = s.Body.transform.localScale.y;
                target.y = StyleWorld.StandHeight(target.x, target.z) + lift;
                Vector3 at = s.Body.transform.position;
                bool moving = false;
                if (!s.Active || (at - target).sqrMagnitude > 64f)
                {
                    s.Active = true;
                    s.Body.SetActive(true);
                    at = target;
                }
                else if (f.Follows)
                {
                    Vector3 step = Vector3.MoveTowards(at, target, FollowSpeed * deltaTime);
                    moving = (step - at).sqrMagnitude > 1e-6f;
                    at = step;
                    at.y = StyleWorld.StandHeight(at.x, at.z) + lift;
                }
                else at = target;
                s.Body.transform.position = at;
                Vector3 look = moving ? target - at : new Vector3((float)f.FaceX, at.y, (float)f.FaceZ) - at;
                if (f.Follows && !moving && player != null) look = player.position - at;
                look.y = 0f;
                if (look.sqrMagnitude > 0.0004f)
                    s.Body.transform.rotation = Quaternion.Slerp(s.Body.transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), Mathf.Clamp01(deltaTime * 8f));
                if (s.Look != null)
                {
                    s.Look.Pace(moving ? FollowSpeed : 0f);
                    s.Look.Update(at, false, deltaTime);
                }
            }
            foreach (KeyValuePair<string, Shown> entry in _bodies)
            {
                Shown s = entry.Value;
                if (s.Seen == _frame || !s.Active) continue;
                s.Active = false;
                if (s.Body != null) s.Body.SetActive(false);
            }
        }

        private Shown Make(StageFigure f)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Silhouette : " + f.Name;
            Object.Destroy(body.GetComponent<Collider>());
            body.layer = 2;   // « Ignore Raycast » : on ne la vise pas
            body.transform.SetParent(_root.transform, false);
            bool dog = f.Kind == FigureKind.Dog;
            float height = dog ? (float)StyleRules.BeastHeight(f.Look) : 1.75f;
            body.transform.localScale = dog ? new Vector3(0.45f, 0.35f, 0.45f) : new Vector3(0.8f, 1f, 0.8f);
            body.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(dog ? Dog : Person);
            StyleSlot slot = dog ? StyleRules.ForCombatant(f.Look, false) : StyleSlot.Character;
            StyleBody look = StyleLook.Dress(body, slot, f.Look, height);
            if (look != null)
            {
                look.Seed(f.Look);
                foreach (Transform t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            }
            body.SetActive(false);
            return new Shown { Body = body, Look = look, Data = f, Active = false, Height = dog ? height + 0.5f : 2.3f };
        }

        /// <summary>Le chenil de la ferme des champs : formes simples, posé une fois, montré dans la zone de l'histoire seulement.</summary>
        private void Kennel(AdventureSession a)
        {
            bool here = a.KennelHere && !a.InScene;
            if (here && _kennel == null)
            {
                _kennel = new GameObject("Chenil de la ferme (V3.23.10)");
                _kennel.transform.SetParent(_root.transform, false);
                Transform t = _kennel.transform;
                Vector3 at = StyleWorld.OnGround(new Vector3((float)FarmKennel.X, 0f, (float)FarmKennel.Z));
                // La niche : caisse de planches ouverte vers le sud (la cour), toit à deux pans.
                Part(PrimitiveType.Cube, "Fond", Wood, t, new Vector3(1.1f, 0.8f, 0.08f), at + new Vector3(0f, 0.4f, 0.45f));
                Part(PrimitiveType.Cube, "Flanc ouest", Wood, t, new Vector3(0.08f, 0.8f, 0.9f), at + new Vector3(-0.51f, 0.4f, 0f));
                Part(PrimitiveType.Cube, "Flanc est", Wood, t, new Vector3(0.08f, 0.8f, 0.9f), at + new Vector3(0.51f, 0.4f, 0f));
                Part(PrimitiveType.Cube, "Montant", Wood, t, new Vector3(0.25f, 0.8f, 0.08f), at + new Vector3(-0.4f, 0.4f, -0.45f));
                Part(PrimitiveType.Cube, "Montant", Wood, t, new Vector3(0.25f, 0.8f, 0.08f), at + new Vector3(0.4f, 0.4f, -0.45f));
                Part(PrimitiveType.Cube, "Linteau", Wood, t, new Vector3(1.1f, 0.18f, 0.08f), at + new Vector3(0f, 0.71f, -0.45f));
                Part(PrimitiveType.Cube, "Plancher", Wood, t, new Vector3(1.1f, 0.05f, 0.95f), at + new Vector3(0f, 0.03f, 0f));
                Part(PrimitiveType.Cube, "Pan ouest", Roof, t, new Vector3(0.72f, 0.06f, 1.1f), at + new Vector3(-0.28f, 1.0f, 0f)).localRotation = Quaternion.Euler(0f, 0f, 38f);
                Part(PrimitiveType.Cube, "Pan est", Roof, t, new Vector3(0.72f, 0.06f, 1.1f), at + new Vector3(0.28f, 1.0f, 0f)).localRotation = Quaternion.Euler(0f, 0f, -38f);
                Part(PrimitiveType.Cylinder, "Gamelle", Bowl, t, new Vector3(0.28f, 0.04f, 0.28f), at + new Vector3(0.75f, 0.04f, -1.1f));
                // L'enclos bas : quatre piquets et deux lisses de chaque côté, ouvert vers la cour.
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -1.4f : 1.4f, z = i < 2 ? 0.7f : -1.9f;
                    Part(PrimitiveType.Cube, "Piquet", Wood, t, new Vector3(0.09f, 0.7f, 0.09f), at + new Vector3(x, 0.35f, z));
                }
                foreach (float x in new[] { -1.4f, 1.4f })
                    foreach (float y in new[] { 0.3f, 0.6f })
                        Part(PrimitiveType.Cube, "Lisse", Wood, t, new Vector3(0.05f, 0.06f, 2.6f), at + new Vector3(x, y, -0.6f));
                foreach (float y in new[] { 0.3f, 0.6f })
                    Part(PrimitiveType.Cube, "Lisse du fond", Wood, t, new Vector3(2.8f, 0.06f, 0.05f), at + new Vector3(0f, y, 0.7f));
            }
            if (_kennel != null && _kennel.activeSelf != here) _kennel.SetActive(here);
        }

        /// <summary>
        /// V3.23.13 (« Fait mâchefer », 15 décembre 2026) : la cage de la garde autour de la place de Mâchefer (<see cref="GuardCage"/>),
        /// formes simples, posée une fois : socle de pierre sous les barreaux, barreaux de fer sur les quatre côtés (là où le cœur a ses
        /// obstacles bas), poteaux d'angle et traverses, toit de planches à deux pans, paille et seau dedans, porte à l'est (gonds au nord)
        /// avec son cadenas. Mâchefer dedans : porte fermée, cadenas ; cage vide (après le verdict, ou s'il n'a jamais été livré) : porte
        /// ouverte vers l'extérieur, sans cadenas. Aucun achat, aucun modèle.
        /// </summary>
        private void Cage(AdventureSession a, float deltaTime)
        {
            GuardCageState? state = a.InScene ? null : a.GuardCageNow();
            bool here = state.HasValue;
            if (here && _cage == null)
            {
                _cage = new GameObject("Cage de la garde (V3.23.13)");
                _cage.transform.SetParent(_root.transform, false);
                Transform t = _cage.transform;
                Vector3 at = StyleWorld.OnGround(new Vector3((float)GuardCage.X, 0f, (float)GuardCage.Z));
                Material iron = ArenaView.MakeMaterial(Iron), stone = ArenaView.MakeMaterial(Stone), roof = ArenaView.MakeMaterial(Roof),
                    wood = ArenaView.MakeMaterial(Wood), straw = ArenaView.MakeMaterial(Straw), brass = ArenaView.MakeMaterial(Brass);
                float mid = (float)((GuardCage.Inner + GuardCage.Outer) / 2), height = (float)GuardCage.BarHeight, door = (float)GuardCage.DoorWidth / 2f;
                float side = 2f * mid;
                // Le socle : quatre longrines de pierre sous les barreaux.
                Part(PrimitiveType.Cube, "Socle nord", stone, t, new Vector3(side + 0.3f, 0.25f, 0.3f), at + new Vector3(0f, 0.125f, mid));
                Part(PrimitiveType.Cube, "Socle sud", stone, t, new Vector3(side + 0.3f, 0.25f, 0.3f), at + new Vector3(0f, 0.125f, -mid));
                Part(PrimitiveType.Cube, "Socle ouest", stone, t, new Vector3(0.3f, 0.25f, side - 0.3f), at + new Vector3(-mid, 0.125f, 0f));
                Part(PrimitiveType.Cube, "Socle est", stone, t, new Vector3(0.3f, 0.25f, side - 0.3f), at + new Vector3(mid, 0.125f, 0f));
                // Les barreaux, tous les 20 cm ; à l'est, pas dans l'ouverture de la porte.
                for (int i = 0; i <= 12; i++)
                {
                    float u = -mid + i * (side / 12f);
                    Bar(iron, t, at + new Vector3(u, 0f, mid), height);
                    Bar(iron, t, at + new Vector3(u, 0f, -mid), height);
                    if (i == 0 || i == 12) continue;   // les coins ont déjà leurs barreaux (nord et sud)
                    Bar(iron, t, at + new Vector3(-mid, 0f, u), height);
                    if (Mathf.Abs(u) > door + 0.05f) Bar(iron, t, at + new Vector3(mid, 0f, u), height);
                }
                // Poteaux d'angle, traverses du haut et du milieu (coupée par la porte à l'est), montants de la porte.
                foreach (float x in new[] { -mid, mid })
                    foreach (float z in new[] { -mid, mid })
                        Part(PrimitiveType.Cube, "Poteau d'angle", iron, t, new Vector3(0.12f, height + 0.25f, 0.12f), at + new Vector3(x, (height + 0.25f) / 2f, z));
                foreach (float y in new[] { 1.2f, height + 0.2f })
                {
                    Part(PrimitiveType.Cube, "Traverse nord", iron, t, new Vector3(side, 0.07f, 0.07f), at + new Vector3(0f, y, mid));
                    Part(PrimitiveType.Cube, "Traverse sud", iron, t, new Vector3(side, 0.07f, 0.07f), at + new Vector3(0f, y, -mid));
                    Part(PrimitiveType.Cube, "Traverse ouest", iron, t, new Vector3(0.07f, 0.07f, side), at + new Vector3(-mid, y, 0f));
                    if (y > 2f) Part(PrimitiveType.Cube, "Traverse est", iron, t, new Vector3(0.07f, 0.07f, side), at + new Vector3(mid, y, 0f));
                    else
                    {
                        float piece = mid - door;
                        Part(PrimitiveType.Cube, "Traverse est", iron, t, new Vector3(0.07f, 0.07f, piece), at + new Vector3(mid, y, door + piece / 2f));
                        Part(PrimitiveType.Cube, "Traverse est", iron, t, new Vector3(0.07f, 0.07f, piece), at + new Vector3(mid, y, -door - piece / 2f));
                    }
                }
                foreach (float z in new[] { -door, door })
                    Part(PrimitiveType.Cube, "Montant de la porte", iron, t, new Vector3(0.1f, height, 0.1f), at + new Vector3(mid, 0.25f + height / 2f, z));
                Part(PrimitiveType.Cube, "Gâche du cadenas", iron, t, new Vector3(0.14f, 0.1f, 0.04f), at + new Vector3(mid + 0.06f, 1.15f, -door));
                // Le toit : deux pans de planches (faîtage est-ouest) et sa poutre.
                Part(PrimitiveType.Cube, "Faîtage", wood, t, new Vector3(side + 0.6f, 0.12f, 0.12f), at + new Vector3(0f, height + 0.85f, 0f));
                Part(PrimitiveType.Cube, "Pan nord", roof, t, new Vector3(side + 0.6f, 0.07f, 1.75f), at + new Vector3(0f, height + 0.55f, 0.75f)).localRotation = Quaternion.Euler(28f, 0f, 0f);
                Part(PrimitiveType.Cube, "Pan sud", roof, t, new Vector3(side + 0.6f, 0.07f, 1.75f), at + new Vector3(0f, height + 0.55f, -0.75f)).localRotation = Quaternion.Euler(-28f, 0f, 0f);
                // Dedans, dans les coins (Mâchefer se tient au milieu) : la paille et le seau.
                Part(PrimitiveType.Cube, "Paille", straw, t, new Vector3(0.9f, 0.1f, 0.55f), at + new Vector3(-0.55f, 0.05f, 0.6f)).localRotation = Quaternion.Euler(0f, 12f, 0f);
                Part(PrimitiveType.Cylinder, "Seau", wood, t, new Vector3(0.28f, 0.16f, 0.28f), at + new Vector3(0.72f, 0.16f, 0.72f));
                // La porte : gonds au nord de l'ouverture ; ses barreaux vont vers le sud (axe −z local) ; elle tourne vers l'extérieur (l'est).
                var hinge = new GameObject("Porte de la cage");
                hinge.transform.SetParent(t, false);
                hinge.transform.position = at + new Vector3(mid, 0f, door);
                _cageDoor = hinge.transform;
                float width = 2f * door;
                for (int i = 1; i <= 4; i++) Bar(iron, _cageDoor, at + new Vector3(mid, 0f, door - i * width / 5f), height);
                foreach (float y in new[] { 0.3f, 1.2f, height + 0.15f })
                    Part(PrimitiveType.Cube, "Cadre de la porte", iron, _cageDoor, new Vector3(0.07f, 0.07f, width), at + new Vector3(mid, y, 0f));
                // Le cadenas, sur le bord libre de la porte, face à la gâche (accroché à la porte : il part avec elle, caché porte ouverte).
                var padlock = new GameObject("Cadenas");
                padlock.transform.SetParent(_cageDoor, false);
                padlock.transform.position = at + new Vector3(mid + 0.1f, 1.08f, -door + 0.04f);
                Part(PrimitiveType.Cube, "Corps du cadenas", brass, padlock.transform, new Vector3(0.06f, 0.13f, 0.11f), padlock.transform.position);
                Part(PrimitiveType.Cylinder, "Anse du cadenas", iron, padlock.transform, new Vector3(0.07f, 0.05f, 0.07f), padlock.transform.position + new Vector3(0f, 0.1f, 0f));
                _cageLock = padlock;
                _cageDoorAngle = state.Value.DoorOpen ? CageDoorOpen : 0f;
            }
            if (_cage != null && _cage.activeSelf != here) _cage.SetActive(here);
            if (!here || _cageDoor == null) return;
            float target = state.Value.DoorOpen ? CageDoorOpen : 0f;
            _cageDoorAngle = Mathf.MoveTowards(_cageDoorAngle, target, CageDoorSpeed * Mathf.Max(0f, deltaTime));
            _cageDoor.localRotation = Quaternion.Euler(0f, _cageDoorAngle, 0f);
            if (_cageLock != null && _cageLock.activeSelf != !state.Value.DoorOpen) _cageLock.SetActive(!state.Value.DoorOpen);
        }

        /// <summary>V3.23.13 : un barreau de fer rond (3 cm de rayon) planté sur le socle, de la hauteur donnée.</summary>
        private static void Bar(Material iron, Transform parent, Vector3 foot, float height) =>
            Part(PrimitiveType.Cylinder, "Barreau", iron, parent, new Vector3(0.06f, height / 2f, 0.06f), foot + new Vector3(0f, 0.25f + height / 2f, 0f));

        private static Transform Part(PrimitiveType shape, string name, Material material, Transform parent, Vector3 scale, Vector3 position)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.localScale = scale;
            piece.transform.position = position;
            piece.GetComponent<Renderer>().sharedMaterial = material;
            return piece.transform;
        }

        private static Transform Part(PrimitiveType shape, string name, Color color, Transform parent, Vector3 scale, Vector3 position)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);
            piece.transform.localScale = scale;
            piece.transform.position = position;
            piece.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(color);
            return piece.transform;
        }

        /// <summary>Noms des silhouettes proches du joueur (interface uGUI), comme ceux des PNJ.</summary>
        public void Labels(Camera camera, Vector3 player, HudView hud)
        {
            if (camera == null || hud == null) return;
            foreach (KeyValuePair<string, Shown> entry in _bodies)
            {
                Shown s = entry.Value;
                if (!s.Active || s.Body == null || s.Data == null) continue;
                Vector3 at = s.Body.transform.position;
                float dx = at.x - player.x, dz = at.z - player.z;
                if (dx * dx + dz * dz > LabelRange * LabelRange) continue;
                Vector3 screen = camera.WorldToScreenPoint(new Vector3(at.x, s.Height + StyleWorld.StandHeight(at.x, at.z), at.z));
                if (screen.z < WorldLabels.MinDepth) continue;   // V3.23.20
                if (hud.Speaker != null || hud.Presence.Staged) continue;   // V3.25.7 : un dialogue ouvert, le seul nom de qui parle
                hud.Label(screen, s.Data.Name, new Color(0.97f, 0.89f, 0.65f), false, s.Data.Id, Mathf.Sqrt(dx * dx + dz * dz), false, at);
            }
        }

        /// <summary>Changement de zone : les corps sont rendus (refaits au prochain besoin) ; le chenil et la cage restent (caché hors de la zone de l'histoire).</summary>
        public void Forget()
        {
            _gone.Clear();
            foreach (string id in _bodies.Keys) _gone.Add(id);
            foreach (string id in _gone)
            {
                if (_bodies[id].Body != null) Object.Destroy(_bodies[id].Body);
                _bodies.Remove(id);
            }
            _gone.Clear();
        }

        public void Destroy()
        {
            Forget();
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _kennel = null;
            _cage = null;
            _cageDoor = null;
            _cageLock = null;
        }
    }
}
