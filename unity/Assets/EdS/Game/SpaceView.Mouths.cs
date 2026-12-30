using System.Linq;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : « l'entrée de la mine est invisible ») : les bouches des dessous, vues de dehors (<see cref="CaveMouths"/> : places
    /// et formes, testées sans Unity). La mine, la grotte de la cascade et la crypte de l'abbaye ont la leur, faite par le code dans les matières du catalogue ;
    /// les entrées qui avaient déjà un modèle gagnent leur lanterne. Toutes s'allument avec celles du monde. Décor seulement : aucun obstacle, aucune porte
    /// ne bouge ; une bouche entre la caméra et le héros s'efface comme un rocher.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>La bouche qui se dessine à la place de l'obstacle <paramref name="id"/> (la palissade qui fermait la mine) ; jamais dans l'Envers, où l'on n'entre pas par là.</summary>
        private bool MouthCovers(string id)
        {
            CaveMouth mouth = _envers || _cave ? null : CaveMouths.Covering(id);
            return mouth != null && _doors.Any(d => d.Id == mouth.Door);
        }

        /// <summary>Pose les bouches et leurs lanternes ; avant le décor de nuit, qui allume les lanternes.</summary>
        private void MouthDecor()
        {
            if (_envers || _cave) return;
            float minX = Raw(_space.Min.X.Raw) - BourgMargin, maxX = Raw(_space.Max.X.Raw) + BourgMargin;
            float minZ = Raw(_space.Min.Z.Raw) - BourgMargin, maxZ = Raw(_space.Max.Z.Raw) + BourgMargin;
            foreach (MapDoor door in _doors)
            {
                CaveMouth mouth = CaveMouths.For(door.Id);
                if (mouth == null || door.X < minX || door.X > maxX || door.Z < minZ || door.Z > maxZ) continue;
                _lampSpots.Add(CaveMouths.Lantern(mouth, door.X, door.Z));
                if (mouth.Kind == MouthKind.Lantern) continue;
                (double sx, double sz) = mouth.Sill(door.X, door.Z);
                float x = (float)sx, z = (float)sz;
                var holder = new GameObject("Bouche (" + door.Id + ")");
                holder.transform.SetParent(_root.transform, false);
                holder.transform.position = new Vector3(x, StyleWorld.StandHeight(x, z), z);
                holder.transform.rotation = Quaternion.Euler(0f, (float)mouth.Yaw, 0f);
                Material rock = Stone(out float rockTile), stone = Built(StyleSurface.Stone, new Color(0.62f, 0.6f, 0.55f), out float stoneTile),
                    wood = Built(StyleSurface.Wood, new Color(0.42f, 0.3f, 0.2f), out float woodTile);
                MouthShapes shapes = CaveMouths.Build(mouth.Kind, rockTile, stoneTile, woodTile);
                MouthPart(holder, "roche", shapes.Rock, rock);
                MouthPart(holder, "pierre", shapes.Stone, stone);
                MouthPart(holder, "bois", shapes.Wood, wood);
                MouthPart(holder, "fer", shapes.Iron, Plain(new Color(0.13f, 0.12f, 0.11f)));
                MouthPart(holder, "noir", shapes.Dark, Plain(new Color(0.006f, 0.006f, 0.008f)));
                if (mouth.Kind == MouthKind.Hatch) continue;   // deux arceaux fins : rien à effacer
                AddModelOccluders(holder, true);
                if (mouth.Covers == null) continue;
                // La palissade arrêtait la caméra : ce qui la remplace aussi, sur la même emprise.
                EdS.Domain.Space.SpaceObstacle covered = _space.Obstacles.FirstOrDefault(o => o.Id == mouth.Covers);
                if (covered == null) continue;
                float ground = holder.transform.position.y;
                _cameraBoxes.Add(new CameraBox(Raw(covered.Points.Min(p => p.X.Raw)), ground, Raw(covered.Points.Min(p => p.Z.Raw)), Raw(covered.Points.Max(p => p.X.Raw)),
                    ground + 3.5f, Raw(covered.Points.Max(p => p.Z.Raw))));
            }
        }

        private void MouthPart(GameObject holder, string name, StyleMesh shape, Material material)
        {
            if (shape.Triangles.Count > 0) Shape(name, shape, material, holder.transform);
        }
    }
}
