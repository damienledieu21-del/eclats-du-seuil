using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23.1 (décision de Damien du 14 décembre 2026) : le compagnon qui attend au point de repli pendant le combat contre le Grand Solitaire
    /// (<see cref="AdventureSession.CompanionsWaiting"/>, règle de la PR #370 : un seul compagnon au combat, les autres attendent). Son corps
    /// est fait comme celui qu'il a au combat (<see cref="StyleRules.ForCombatant"/> puis <see cref="StyleLook.Dress"/> : même modèle, mêmes
    /// matières partagées du catalogue ; la capsule de repli n'a qu'un matériau partagé par tous), posé à <c>CompanionFallback</c>, immobile
    /// (pose d'attente : le corps ne bouge pas, <see cref="StyleBody.Update"/> le laisse à l'arrêt). Il disparaît (corps caché, gardé) dès
    /// qu'il n'attend plus (retour au combat, boss plus engagé) ; <see cref="Forget"/> rend les corps au changement de zone. Un corps est fait
    /// une fois par compagnon, aucune allocation par image. Affichage seulement : rien ne change dans la partie, ni dans la sauvegarde ; il
    /// ne reçoit aucun ordre (il n'est pas un combattant).
    /// </summary>
    public sealed class CompanionFallbackView
    {
        private sealed class Shown
        {
            public GameObject Body;
            public StyleBody Look;
            public WildlifeLook Wild;
            public bool Active;
            public int Seen;
        }

        /// <summary>Écart entre deux compagnons qui attendent (mètres, le long de l'axe X, centrés sur le point de repli).</summary>
        public const float Spacing = 1.3f;

        private static Material _shared;
        private readonly Dictionary<string, Shown> _bodies = new Dictionary<string, Shown>();
        private readonly List<string> _gone = new List<string>();
        private GameObject _root;
        private int _frame;

        /// <summary>Corps faits (montrés ou non).</summary>
        public int Bodies => _bodies.Count;

        /// <summary>Une image : montre ceux qui attendent, cache les autres. <paramref name="player"/> : vers lui ils se tournent à leur arrivée.</summary>
        public void Sync(AdventureSession a, Transform player, float deltaTime)
        {
            IReadOnlyList<WaitingCompanion> waiting = a != null ? a.CompanionsWaiting() : null;
            int count = waiting != null ? waiting.Count : 0;
            _frame++;
            for (int i = 0; i < count; i++)
            {
                WaitingCompanion w = waiting[i];
                if (!_bodies.TryGetValue(w.Id, out Shown s) || s.Body == null) _bodies[w.Id] = s = Make(w);
                s.Seen = _frame;
                float x = (float)w.X + (i - 0.5f * (count - 1)) * Spacing, z = (float)w.Z;
                var ground = new Vector3(x, StyleWorld.StandHeight(x, z), z);
                Vector3 centre = ground + Vector3.up;   // le corps (capsule de 2 m) est centré à 1 m du sol
                if (!s.Active)
                {
                    s.Active = true;
                    s.Body.SetActive(true);
                    s.Body.transform.position = centre;
                    if (player != null)
                    {
                        Vector3 toward = player.position - centre;
                        toward.y = 0f;
                        if (toward.sqrMagnitude > 0.01f) s.Body.transform.rotation = Quaternion.LookRotation(toward.normalized, Vector3.up);
                    }
                }
                else if ((s.Body.transform.position - centre).sqrMagnitude > 0.0001f) s.Body.transform.position = centre;   // le rang a changé
                if (s.Look != null) s.Look.Update(centre, false, deltaTime);
                else if (s.Wild != null) s.Wild.Update(centre, false, deltaTime);
            }
            foreach (KeyValuePair<string, Shown> entry in _bodies)
            {
                Shown s = entry.Value;
                if (s.Seen == _frame || !s.Active) continue;
                s.Active = false;   // revenu au combat, ou le boss n'est plus engagé : le corps se cache (et reste prêt)
                if (s.Body != null) s.Body.SetActive(false);
            }
        }

        private Shown Make(WaitingCompanion w)
        {
            if (_root == null) _root = new GameObject("Compagnons au point de repli (V3.23.1)");
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Repli : " + w.Name;
            Object.Destroy(body.GetComponent<Collider>());
            body.layer = 2;   // « Ignore Raycast » : on ne le vise pas
            body.transform.SetParent(_root.transform, false);
            if (_shared == null) _shared = ArenaView.MakeMaterial(new Color(0.3f, 0.8f, 0.4f));   // un matériau pour tous (celui d'un allié)
            body.GetComponent<Renderer>().sharedMaterial = _shared;
            body.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            string id = w.CombatantId;
            StyleSlot slot = StyleRules.ForCombatant(id, false);
            StyleBody look = StyleLook.Dress(body, slot, id, slot == StyleSlot.Hero || slot == StyleSlot.Character ? 1.8f : (float)StyleRules.BeastHeight(id));
            WildlifeLook wild = look == null && Wildlife.KindOf(id) is WildlifeKind kind && kind != WildlifeKind.None ? new WildlifeLook(body, kind) : null;
            if (look != null) look.Seed(id);
            if (look != null) foreach (Transform t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            body.SetActive(false);
            return new Shown { Body = body, Look = look, Wild = wild, Active = false };
        }

        /// <summary>Changement de zone : les corps sont rendus (ils sont refaits au prochain besoin).</summary>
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
        }
    }
}
