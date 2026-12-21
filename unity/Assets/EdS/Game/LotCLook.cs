using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Lot C (16 novembre 2026) : pose d'un modèle Tripo du lot C (<see cref="LotCModels"/>) : copie sans collision, tournée, à l'échelle
    /// voulue (les modèles sont à l'échelle réelle, en mètres), le bas de ses rendus posé à la hauteur demandée.
    /// </summary>
    public static class LotCLook
    {
        /// <summary>Copie du modèle <paramref name="code"/> sous <paramref name="parent"/>, ou null sans catalogue ou sans ce modèle.</summary>
        public static GameObject Place(Transform parent, string code, string id, Vector3 at, float yaw, float scale = 1f, float thinX = 1f, float thinZ = 1f)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            return Place(catalog != null ? catalog.LotCModel(code) : null, parent, code, id, at, yaw, scale, thinX, thinZ);
        }

        /// <summary>
        /// Sous-lot F4 : un modèle Tripo des fêtes (<see cref="FeastLooks"/>, « F01_D01 »), posé comme ceux du lot C (échelle réelle, avant
        /// vers +z, bas des rendus au sol, sans collision) ; null sans catalogue ou sans ce modèle.
        /// </summary>
        public static GameObject PlaceFeast(Transform parent, string code, string id, Vector3 at, float yaw)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            return Place(catalog != null ? catalog.FeastModel(code) : null, parent, code, id, at, yaw, 1f, 1f, 1f);
        }

        /// <summary>
        /// V3.24.10 : un modèle propre à un meuble de la maison (<see cref="HomeModels"/>, <c>Resources/Maison</c>), posé comme ceux du lot C
        /// (échelle réelle, avant vers +z, bas des rendus au sol, sans collision) ; null sans modèle.
        /// </summary>
        public static GameObject PlaceOwn(GameObject source, Transform parent, string name, string id, Vector3 at, float yaw) =>
            Place(source, parent, name, id, at, yaw, 1f, 1f, 1f);

        private static GameObject Place(GameObject source, Transform parent, string code, string id, Vector3 at, float yaw, float scale, float thinX, float thinZ)
        {
            if (source == null) return null;
            var look = new GameObject(id + " (" + code + ")");
            GameObject model = Object.Instantiate(source, look.transform, false);
            // Lot C (intérieurs) : petit côté aminci pour tenir dans l'obstacle du meuble (LotCModels.Fit), avant la rotation.
            if (thinX != 1f || thinZ != 1f) {
                Vector3 own = model.transform.localScale;
                model.transform.localScale = new Vector3(own.x * thinX, own.y, own.z * thinZ);
            }
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            look.transform.SetParent(parent, false);
            look.transform.localScale = Vector3.one * scale;
            look.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            look.transform.position = at;
            if (StyleLook.VisibleBounds(look, out Bounds b)) look.transform.position += new Vector3(at.x - b.center.x, at.y - b.min.y, at.z - b.center.z);
            return look;
        }

        /// <summary>
        /// Relecture de la PR #197 : « une seule variante » (<see cref="StyleLook.Prop"/>) pour un modèle du lot C : s'il a plusieurs rendus,
        /// un seul reste, tiré de <paramref name="id"/>. Un export Tripo n'a qu'un maillage : rien ne change alors.
        /// </summary>
        public static void OneVariant(GameObject look, string id)
        {
            Renderer[] renderers = look.GetComponentsInChildren<Renderer>();
            if (renderers.Length < 2) return;
            int keep = StyleRules.Variant(id ?? string.Empty, renderers.Length);
            for (int i = 0; i < renderers.Length; i++)
                if (i != keep) renderers[i].enabled = false;
        }
    }
}
