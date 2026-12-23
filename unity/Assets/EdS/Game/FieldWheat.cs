using System.Collections.Generic;
using EdS.Data.Zones;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : la place du champ de l'incendie, où l'herbe et le blé du décor (<see cref="StyleGrass"/>) laissent
    /// la main au blé du champ (<see cref="FieldWheat"/>). Les paquets du décor se trient une fois quand elle change, jamais à chaque image.
    /// </summary>
    internal static class FieldMask
    {
        private static float _x0, _z0, _x1, _z1;

        internal static bool Active { get; private set; }

        /// <summary>Change à chaque pose ou retrait.</summary>
        internal static int Version { get; private set; }

        internal static void Set(float x0, float z0, float x1, float z1)
        {
            _x0 = x0;
            _z0 = z0;
            _x1 = x1;
            _z1 = z1;
            Active = true;
            Version++;
        }

        internal static void Clear()
        {
            if (!Active) return;
            Active = false;
            Version++;
        }

        private static readonly System.Collections.Generic.List<FloodCover> Floods = new System.Collections.Generic.List<FloodCover>();

        /// <summary>
        /// Essai du 23 décembre 2026 (« les fleurs et les brins d'herbe percent au milieu du lit ») : les crues montrées ; l'herbe, les roseaux et les
        /// plantes basses qu'elles noient ne sont plus dessinés, jusqu'à la décrue.
        /// </summary>
        internal static void Flood(FloodCover cover, bool on)
        {
            if (cover == null || on == Floods.Contains(cover)) return;
            if (on) Floods.Add(cover);
            else Floods.Remove(cover);
            Version++;
        }

        /// <summary>Quelque chose cache l'herbe (champ de l'incendie ou crue).</summary>
        internal static bool Any => Active || Floods.Count > 0;

        internal static bool Hides(float x, float z) => (Active && x >= _x0 && x < _x1 && z >= _z0 && z < _z1) || Drowned(x, z);

        /// <summary>Sous l'eau d'une crue (les plantes basses posées une à une).</summary>
        internal static bool Drowned(float x, float z)
        {
            for (int i = 0; i < Floods.Count; i++)
                if (Floods[i].Drowns(x, z)) return true;
            return false;
        }

        internal static bool Touches(float x, float z, float half)
        {
            if (Active && x + half >= _x0 && x - half < _x1 && z + half >= _z0 && z - half < _z1) return true;
            for (int i = 0; i < Floods.Count; i++)
                if (Floods[i].Touches(x, z, half)) return true;
            return false;
        }
    }

    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : le blé du champ de l'incendie : la touffe, les couleurs et les places des champs voisins
    /// (<see cref="MeteoLooks.Wheat"/>), dessinées par la carte graphique, un lot par case. L'allure d'une case (debout, roussie, en feu,
    /// calcinée, mouillée, fauchée) ne refait que ses matrices, au changement d'état seulement. Affichage seulement.
    /// </summary>
    internal sealed class FieldWheat
    {
        /// <summary>Touffes par dessin répété (comme <see cref="StyleGrass"/>).</summary>
        private const int Batch = 511;

        private sealed class Cell
        {
            public IReadOnlyList<(double X, double Z, double Yaw, double Scale)> Spots;
            public float[] Heights;
            public Matrix4x4[] Items = new Matrix4x4[0];
            public Vector3 Center;
            public Bounds Bounds;
            public FieldCellLook Look;
        }

        private readonly Mesh _mesh;
        private readonly Material[] _materials;
        private readonly float _distance;
        private readonly List<Cell> _cells = new List<Cell>();

        private FieldWheat(Mesh mesh, Material[] materials)
        {
            _mesh = mesh;
            _materials = materials;
            _distance = StyleGrass.CropDistance;
        }

        internal static Color Shade((double R, double G, double B) c) => new Color((float)c.R, (float)c.G, (float)c.B);

        /// <summary>Le blé du champ, toutes ses cases debout ; null sans matériau d'herbe au catalogue (le sol et le feu restent).</summary>
        internal static FieldWheat Create(WorldEventFire field, IReadOnlyList<StyleField> plots)
        {
            var materials = new Material[MeteoLooks.AllLooks.Count];
            foreach (FieldCellLook look in MeteoLooks.AllLooks)
            {
                var stems = MeteoLooks.Stems(look);
                Material m = StyleGrass.CropMaterial(Shade(stems.Root), Shade(stems.Tip));
                if (m == null) return null;
                materials[(int)look] = m;
            }
            var wheat = new FieldWheat(StyleGrass.CropClump(), materials);
            var spots = MeteoLooks.Wheat(field, plots, DeviceQuality.Scene.WheatStep);
            for (int i = 0; i < spots.Count; i++)
            {
                EdS.Domain.Space.GroundVector at = field.CenterOf(i);
                float x = at.X.Raw / 10000f, z = at.Z.Raw / 10000f, size = field.Cell.Raw / 10000f;
                var center = new Vector3(x, StyleWorld.StandHeight(x, z), z);
                var cell = new Cell
                {
                    Spots = spots[i], Heights = new float[spots[i].Count], Center = center,
                    Bounds = new Bounds(center + Vector3.up * 0.6f, new Vector3(size + 1.5f, 2.4f + size, size + 1.5f)),
                };
                for (int k = 0; k < cell.Heights.Length; k++) cell.Heights[k] = StyleWorld.StandHeight((float)spots[i][k].X, (float)spots[i][k].Z);
                wheat._cells.Add(cell);
                wheat.Show(i, FieldCellLook.Wheat, 0);
            }
            return wheat;
        }

        /// <summary>Change l'allure de la case <paramref name="index"/> (à un changement d'état ou de palier seulement).</summary>
        internal void Show(int index, FieldCellLook look, int stage)
        {
            Cell cell = _cells[index];
            cell.Look = look;
            double share = MeteoLooks.StemShare(look, stage);
            float size = 2f * (float)MeteoLooks.StemScale(look, stage);   // 2 : les touffes de l'herbe, deux fois plus hautes (CreateCrop)
            var items = new List<Matrix4x4>(cell.Spots.Count);
            for (int k = 0; k < cell.Spots.Count; k++)
            {
                if (!MeteoLooks.Keeps(k, share)) continue;
                (double x, double z, double yaw, double scale) = cell.Spots[k];
                items.Add(Matrix4x4.TRS(new Vector3((float)x, cell.Heights[k], (float)z), Quaternion.Euler(0f, (float)yaw, 0f), Vector3.one * (float)scale * size));
            }
            if (items.Count > Batch) items.RemoveRange(Batch, items.Count - Batch);   // un seul lot par case (171 touffes au plus serré)
            cell.Items = items.ToArray();
        }

        internal void Draw(Vector3 camera)
        {
            float max = (_distance + 8f) * (_distance + 8f);
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell cell = _cells[i];
                float dx = cell.Center.x - camera.x, dz = cell.Center.z - camera.z;
                if (cell.Items.Length == 0 || dx * dx + dz * dz > max) continue;
                var parameters = new RenderParams(_materials[(int)cell.Look]) { worldBounds = cell.Bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                Graphics.RenderMeshInstanced(parameters, _mesh, 0, cell.Items);
            }
        }

        internal void Destroy()
        {
            Object.Destroy(_mesh);
            foreach (Material m in _materials) Object.Destroy(m);
        }
    }
}
