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
    /// Un chien qui suit le personnage (dressage) marche à 1,8 m derrière lui. Affichage seulement : rien ne change dans la partie.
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
        private GameObject _root, _kennel;
        private int _frame;

        public void Sync(AdventureSession a, Transform player, float deltaTime)
        {
            if (a == null) return;
            if (_root == null) _root = new GameObject("Silhouettes : juge, rivaux, Brisecanne (V3.23.10)");
            Kennel(a);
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
                if (screen.z <= 0f) continue;
                hud.Label(screen, s.Data.Name, new Color(0.97f, 0.89f, 0.65f));
            }
        }

        /// <summary>Changement de zone : les corps sont rendus (refaits au prochain besoin) ; le chenil reste (caché hors de la zone de l'histoire).</summary>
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
        }
    }
}
