using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.3 : les bâtiments de l'atelier portent « EdS/Facade » (bords nets et détail de près, vitres, fenêtres du soir). Le matériau est fait en jouant, à
    /// partir de celui de la préparation (« Lit », même couleur et même relief cuits) : ni préparation à relancer, ni modèle à réimporter. Sans le shader, sans
    /// les images du bâtiment ou si elles sont mal importées, l'ancien matériau reste.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>Matériau modèle emporté par la construction (<c>EdsBuildShaders.FacadeName</c>).</summary>
        internal const string FacadeMaterialName = "EdsFacade";

        private readonly Dictionary<Material, Material> _facadeMaterials = new Dictionary<Material, Material>();

        /// <summary>Remplace les matériaux de <paramref name="model"/> (un bâtiment <paramref name="name"/> de l'atelier) par leur façade ; rien sans ses images.</summary>
        private void FacadeLook(GameObject model, string name)
        {
            if (model == null || !FacadeLooks.Has(name)) return;
            Texture2D mask = Resources.Load<Texture2D>(FacadeLooks.MaskOf(name)), matter = Resources.Load<Texture2D>(FacadeLooks.MatterOf(name)),
                detail = Resources.Load<Texture2D>(FacadeLooks.DetailPath);
            if (!Ready(mask) || !Ready(detail) || !Ready(matter) || matter.filterMode != FilterMode.Point || matter.height != 2 * matter.width) return;
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null || !source.HasProperty("_BaseMap") || source.GetTexture("_BaseMap") == null) continue;
                    if (!_facadeMaterials.TryGetValue(source, out Material facade) || facade == null)
                    {
                        facade = NewFacade(source, mask, matter, detail, name);
                        if (facade == null) return;
                        _facadeMaterials[source] = Own(facade);
                    }
                    shared[i] = facade;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        /// <summary>Une image des façades prête : importée comme des nombres, pas comme une couleur (<c>EdsFacadeTextures</c>).</summary>
        private static bool Ready(Texture2D image) => image != null && !image.isDataSRGB;

        private static Material NewFacade(Material source, Texture2D mask, Texture2D matter, Texture2D detail, string name)
        {
            Material template = Resources.Load<Material>(FacadeMaterialName);
            Shader shader = template != null ? template.shader : Shader.Find("EdS/Facade");
            if (shader == null || !shader.isSupported) return null;
            var facade = new Material(shader) { name = source.name + " (façade)" };
            facade.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BumpMap") && source.GetTexture("_BumpMap") != null) facade.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
            facade.SetColor("_BaseColor", StyleLook.BaseColor(source));
            if (source.HasProperty("_Smoothness")) facade.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
            facade.SetTexture("_Masque", mask);
            facade.SetTexture("_Matieres", matter);
            facade.SetTexture("_Detail", detail);
            facade.SetFloat("_Plancher", (float)FacadeLooks.FloorOf(name));
            return facade;
        }
    }
}
