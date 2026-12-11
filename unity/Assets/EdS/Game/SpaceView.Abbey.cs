using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.1 (essai complet du 10 décembre 2026, défaut 3) : l'abbaye en ruine des Vallons prend les modèles de son kit
    /// (<c>Resources/Abbaye</c>, <see cref="AbbeyLooks.Models"/>) : murs de la nef, chevet, restes de façade, arcades du cloître, murs du
    /// dortoir, enceinte, tours de la porterie, statues brisées. Les modules de chaque obstacle (<see cref="AbbeyLooks.Modules"/>, règles
    /// pures testées) sont posés par <see cref="PoseModel"/> (emprise remplie exactement, échelle avant le lacet), chacun sur son sol. La
    /// zone pose ceux dont le centre est sous sa fenêtre (<see cref="Covered"/>), les cases les autres (<see cref="CellStreamView"/>).
    /// Repli : s'il manque un seul modèle du kit, l'abbaye garde son habit d'avant (paroi de rochers, tour de guet, rocher). Jamais dans
    /// l'Envers (le reflet de l'abbaye a ses propres pièces). Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static bool? _abbeyReady;

        /// <summary>Le modèle <paramref name="name"/> du kit de l'abbaye, ou null (cherché une seule fois).</summary>
        internal static GameObject AbbeyModel(string name) => CryptModel(AbbeyLooks.Folder, name);

        /// <summary>Le kit de l'abbaye est-il complet (ses douze modèles chargés, avec leurs matières) ? Sinon l'habit d'avant reste partout.</summary>
        internal static bool AbbeyReady
        {
            get
            {
                if (!_abbeyReady.HasValue) _abbeyReady = AbbeyLooks.Models.All(m => AbbeyModel(m) != null);
                return _abbeyReady.Value;
            }
        }

        /// <summary>
        /// Pose le module <paramref name="module"/> de l'obstacle <paramref name="obstacle"/> sous <paramref name="parent"/>, au sol le plus
        /// bas sous lui (<paramref name="height"/> : hauteur du sol affiché ; centre et deux bouts du module : son pied ne flotte jamais).
        /// Null si le modèle manque.
        /// </summary>
        internal static GameObject AbbeyPose(Transform parent, string obstacle, AbbeyModule module, System.Func<float, float, float> height)
        {
            float x0 = (float)module.MinX, z0 = (float)module.MinZ, x1 = (float)module.MaxX, z1 = (float)module.MaxZ;
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
            bool alongX = x1 - x0 >= z1 - z0;
            float ground = height == null ? 0f : Mathf.Min(height(cx, cz),
                Mathf.Min(alongX ? height(x0, cz) : height(cx, z0), alongX ? height(x1, cz) : height(cx, z1)));
            return PoseModel(parent, AbbeyModel(module.Model), obstacle + " (module " + (module.Index + 1) + ")", x0, z0, x1, z1, (float)module.Height, ground,
                (float)module.Yaw, true);
        }

        /// <summary>
        /// Revue Codex de la PR #353 : les modules sous la fenêtre peinte (<see cref="Covered"/>) des pièces de l'abbaye absentes de la session
        /// (elles ne touchent pas sa fenêtre sans marge) : les cases ne les posent pas, la zone les pose d'après l'aire entière.
        /// </summary>
        private void AbbeyBeyond(CombatSpace space, AdventureMap map)
        {
            if (_envers || map == null || ReferenceEquals(map.Whole, map) || !AbbeyReady) return;
            Rect window = Covered;
            if (window.width <= 0f || window.height <= 0f) return;
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.StandHeight;
            foreach (var (obstacle, module) in AbbeyLooks.BeyondSession(map.Whole.Obstacles, space.Obstacles,
                (window.x, window.y, window.x + window.width, window.y + window.height), DeviceQuality.Tier))
            {
                GameObject look = AbbeyPose(_root.transform, obstacle, module, height);
                if (look != null && AbbeyLooks.Occludes(module.Model)) AddModelOccluders(look);
            }
        }

        /// <summary>Dessine l'obstacle <paramref name="o"/> s'il est une pièce de l'abbaye habillée par le kit ; faux sinon (l'habit d'avant).</summary>
        private bool AbbeyObstacle(SpaceObstacle o, List<Vector3> points)
        {
            if (!AbbeyLooks.HasModels(AbbeyLooks.PieceFor(o.Id)) || !AbbeyReady) return false;
            var outline = points.Select(p => ((double)p.x, (double)p.z)).ToList();
            Rect window = Covered;
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.StandHeight;
            foreach (AbbeyModule module in AbbeyLooks.Modules(o.Id, outline, DeviceQuality.Tier))
            {
                // Les modules hors de la fenêtre de la zone sont ceux des cases (CellDecor) : ni double, ni manque.
                if (window.width > 0f && window.height > 0f && !AbbeyLooks.Inside(module, window.x, window.y, window.x + window.width, window.y + window.height)) continue;
                GameObject look = AbbeyPose(_root.transform, o.Id, module, height);
                if (look != null && AbbeyLooks.Occludes(module.Model)) AddModelOccluders(look);
            }
            _draped = true;   // chaque module est posé sur son sol : pas de relèvement d'ensemble (Obstacle)
            return true;
        }
    }
}
