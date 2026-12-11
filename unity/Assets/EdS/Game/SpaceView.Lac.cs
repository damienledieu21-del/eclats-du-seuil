using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.2 (essai complet du 10 décembre 2026, défaut 9 : « Pontons du lac : aucun ponton ni barque ») : le kit du lac des Aubes et de
    /// ses marais. Obstacles du marais habillés de leurs modèles (<see cref="LakeLooks.PieceFor"/> : cabanes sur pilotis, le porche vers le
    /// lac ; roselières en touffes de roseaux ; ruine de l'île) ; pontons, barques amarrées qui se balancent, barques au sec, séchoirs à
    /// filets et roseaux les pieds dans l'eau, posés d'après la rive (<see cref="LakeLooks.Layout"/>). Modèles pris dans
    /// <c>Resources/Lac/&lt;nom&gt;</c> (<see cref="LakeLooks.Models"/>) ; sans son modèle, un obstacle garde l'habit d'avant (maison du
    /// catalogue, muret, rochers) et une pièce des pontons n'est pas posée. Affichage seulement : aucune collision, aucun obstacle ; rien
    /// dans l'Envers ni dans un dessous.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>
        /// Dessine l'obstacle s'il est une pièce du marais du lac et que son modèle est là ; faux sinon (l'habit d'avant le dessine). Chaque
        /// pièce est posée sur son sol (pas de relèvement d'ensemble).
        /// </summary>
        private bool LakeObstacle(SpaceObstacle obstacle, List<Vector3> points)
        {
            if (_envers || _cave) return false;
            LakePiece piece = LakeLooks.PieceFor(obstacle.Id);
            if (piece == LakePiece.None) return false;
            string name = LakeLooks.ModelFor(piece);
            GameObject model = CryptModel(LakeLooks.Folder, name);
            if (model == null) return false;
            float x0 = points.Min(p => p.x), x1 = points.Max(p => p.x), z0 = points.Min(p => p.z), z1 = points.Max(p => p.z);
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
            var size = LakeLooks.SizeOf(name);
            if (piece == LakePiece.Reeds)
            {
                // Une touffe tous les 3,5 m le long de la roselière, chacune sur son sol, un peu enfoncée (pas de pied qui flotte sur une pente).
                foreach (LakePlacement t in LakeLooks.ReedTufts(obstacle.Id, x0, z0, x1, z1))
                    LakePose(model, t.Id, (float)t.X, Ground((float)t.X, (float)t.Z, 1f) - 0.06f, (float)t.Z, (float)t.Yaw, Vector3.one * (float)t.Scale, (float)size.Long);
                _draped = true;
                return true;
            }
            GameObject look;
            if (piece == LakePiece.Cabin)
            {
                // Le porche (l'avant du modèle, +Z, dans sa longueur) vers le lac ; le modèle tient dans l'emprise, un peu élargi pour la remplir.
                float yaw = (float)LakeLooks.CabinYaw(x0, z0, x1, z1, _space.Obstacles);
                bool alongZ = Mathf.RoundToInt(yaw / 90f) % 2 == 0;   // 0 ou 180 : la longueur du modèle sur z
                var fit = LakeLooks.Fit(size.Long, size.Short, alongZ ? z1 - z0 : x1 - x0, alongZ ? x1 - x0 : z1 - z0);
                look = LakePose(model, obstacle.Id, cx, Ground(cx, cz, Mathf.Min(x1 - x0, z1 - z0) / 2f), cz, yaw, new Vector3((float)fit.Across, (float)fit.Up, (float)fit.Along), (float)size.Long);
            }
            else
            {
                // La ruine : sa longueur dans le grand côté de l'emprise, un demi-tour sur deux d'après son identifiant.
                bool alongX = x1 - x0 >= z1 - z0;
                var fit = LakeLooks.Fit(size.Long, size.Short, alongX ? x1 - x0 : z1 - z0, alongX ? z1 - z0 : x1 - x0);
                float yaw = (alongX ? 0f : 90f) + (StyleRules.Variant(obstacle.Id, 2) == 0 ? 0f : 180f);
                look = LakePose(model, obstacle.Id, cx, Ground(cx, cz, Mathf.Min(x1 - x0, z1 - z0) / 2f) - 0.04f, cz, yaw, new Vector3((float)fit.Along, (float)fit.Up, (float)fit.Across), (float)size.Long);
            }
            if (LakeLooks.Occludes(piece)) AddModelOccluders(look);
            _draped = true;
            return true;
        }

        /// <summary>
        /// Les pontons du lac et ce qui les entoure (<see cref="LakeLooks.Layout"/>), dans la fenêtre affichée : tabliers à
        /// <see cref="LakeLooks.DeckTop"/> au-dessus de la rive, pieux dans le lit ; barques à leur ligne d'eau, balancées
        /// (<see cref="BoatBob"/>) ; roseaux les pieds dans l'eau ; barques au sec et séchoirs sur le sol de la rive.
        /// </summary>
        private void LakeDecor()
        {
            if (_envers || _cave || _space == null) return;
            List<LakePlacement> placed = LakeLooks.Layout(_space.Obstacles, _roads);
            if (placed.Count == 0) return;
            float minX = Raw(_space.Min.X.Raw) - BourgMargin, maxX = Raw(_space.Max.X.Raw) + BourgMargin;
            float minZ = Raw(_space.Min.Z.Raw) - BourgMargin, maxZ = Raw(_space.Max.Z.Raw) + BourgMargin;
            // L'eau du jeu est sous le sol, entre ses berges ; sans elle (eau en prisme posé au sol), les pièces suivent le dessus du prisme.
            float water = _rivers.Count > 0 ? (float)StyleRules.WaterLevel : 0.12f;
            foreach (LakePlacement p in placed)
            {
                float x = (float)p.X, z = (float)p.Z;
                if (x < minX || x > maxX || z < minZ || z > maxZ) continue;   // hors de la fenêtre affichée
                string name = LakeLooks.ModelFor(p.Prop);
                GameObject model = CryptModel(LakeLooks.Folder, name);
                if (model == null) continue;   // pièce pas encore livrée : rien (il n'y avait rien avant)
                bool ashore = p.Prop == LakeProp.BoatAshore || p.Prop == LakeProp.NetRack;
                // Tabliers au-dessus d'une rive à 0 : le relief garde le sol à 0 au bord de l'eau (GroundRelief, « l'eau reste dans le creux »).
                float y = (float)LakeLooks.BaseHeight(p.Prop, water, ashore ? Ground(x, z, 1.2f) - 0.03f : 0f);
                GameObject look = LakePose(model, p.Id, x, y, z, (float)p.Yaw, Vector3.one * (float)p.Scale, (float)LakeLooks.SizeOf(name).Long);
                if (LakeLooks.Afloat(p.Prop)) look.AddComponent<BoatBob>().Begin(p.Id);
            }
        }

        /// <summary>
        /// Pose une copie de <paramref name="model"/> : remise à sa longueur <paramref name="length"/> (m) d'après ses bornes réelles (quelle
        /// que soit l'échelle d'import), grandie de <paramref name="scale"/> sur ses propres axes (avant le lacet : pas de cisaillement),
        /// tournée de <paramref name="yaw"/> degrés, son pied à la hauteur <paramref name="y"/> et le centre de ses bornes en
        /// (<paramref name="x"/>, <paramref name="z"/>). Sans collision.
        /// </summary>
        private GameObject LakePose(GameObject model, string id, float x, float y, float z, float yaw, Vector3 scale, float length)
        {
            var look = new GameObject(id + " (" + model.name + ")");
            var pose = new GameObject("pose");
            pose.transform.SetParent(look.transform, false);
            Object.Instantiate(model, pose.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            look.transform.SetParent(_root.transform, false);
            float k = 1f;
            if (length > 0f && StyleLook.VisibleBounds(look, out Bounds b) && Mathf.Max(b.size.x, b.size.z) > 0.01f) k = length / Mathf.Max(b.size.x, b.size.z);
            pose.transform.localScale = scale * k;
            look.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (StyleLook.VisibleBounds(look, out b))
                look.transform.position += new Vector3(x - b.center.x, y - b.min.y, z - b.center.z);
            return look;
        }
    }
}
