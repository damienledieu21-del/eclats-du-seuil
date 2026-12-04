using System;
using System.Collections.Generic;
using System.Reflection;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.03 (chargement par zone) : pendant « Construire le jeu pour ce PC », les familles lourdes du catalogue de style
    /// (<see cref="StyleShelves.Families"/>) sont rangées sur des étagères (<see cref="StyleShelf"/>, une par élément, dans
    /// <c>Assets/Style/Resources/EdsEtageres</c>) : le jeu construit ne les lit qu'au premier usage. Le catalogue d'origine n'est jamais
    /// modifié : il est mis de côté (hors des ressources) le temps de la construction, et une copie rangée prend sa place ; après la
    /// construction (réussie ou non), la copie et les étagères sont effacées et l'original remis. Si l'éditeur s'est fermé entre les deux,
    /// l'original est remis à l'ouverture suivante.
    /// </summary>
    [InitializeOnLoad]
    public static class EdsShelves
    {
        private const string Parking = EdsStyle.Root + "/CatalogueDeCote";
        private const string Parked = Parking + "/" + StyleCatalog.ResourceName + ".asset";
        private const string ShelfRoot = EdsStyle.CatalogFolder + "/" + StyleShelves.Folder;

        static EdsShelves()
        {
            EditorApplication.delayCall += () =>
            {
                // Relecture indépendante de la PR #320 : pas pendant une construction (un rechargement en cours de route remettrait tout).
                if (!BuildPipeline.isBuildingPlayer && AssetDatabase.LoadAssetAtPath<StyleCatalog>(Parked) != null)
                {
                    Debug.LogWarning("Catalogue : construction interrompue, catalogue d'origine remis.");
                    Restore();
                }
            };
        }

        /// <summary>Range les familles lourdes (copie du catalogue) ; rend le nombre d'étagères faites (0 sans catalogue).</summary>
        public static int Shelve()
        {
            StyleCatalog original = AssetDatabase.LoadAssetAtPath<StyleCatalog>(EdsStyle.CatalogPath);
            if (original == null || AssetDatabase.LoadAssetAtPath<StyleCatalog>(Parked) != null) return 0;
            StyleCatalog copy = UnityEngine.Object.Instantiate(original);
            copy.name = StyleCatalog.ResourceName;
            var names = new List<StyleCatalog.ShelfNameList>();
            var shelves = new List<(string Path, StyleShelf Shelf)>();
            foreach (string family in StyleShelves.Families)
            {
                FieldInfo field = typeof(StyleCatalog).GetField(family, BindingFlags.Public | BindingFlags.Instance);
                if (!(field?.GetValue(copy) is Array items)) continue;
                if (field.FieldType == typeof(GameObject[]))
                {
                    var list = new StyleCatalog.ShelfNameList { Family = family, Names = new string[items.Length] };
                    for (int i = 0; i < items.Length; i++)
                    {
                        if (!(items.GetValue(i) is GameObject model) || model == null) continue;
                        list.Names[i] = model.name;
                        shelves.Add((StyleShelves.Path(family, i), Make(new StyleShelf.Slot { Field = "Model", Values = new UnityEngine.Object[] { model } })));
                        items.SetValue(null, i);
                    }
                    names.Add(list);
                    continue;
                }
                for (int i = 0; i < items.Length; i++)
                {
                    object element = items.GetValue(i);
                    if (element == null) continue;
                    var slots = new List<StyleShelf.Slot>();
                    foreach (FieldInfo f in element.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        if (typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType))
                        {
                            var value = f.GetValue(element) as UnityEngine.Object;
                            if (value == null) continue;
                            slots.Add(new StyleShelf.Slot { Field = f.Name, Values = new[] { value } });
                            f.SetValue(element, null);
                        }
                        else if (f.FieldType.IsArray && typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType.GetElementType()))
                        {
                            var values = f.GetValue(element) as Array;
                            if (values == null || values.Length == 0) continue;
                            var objects = new UnityEngine.Object[values.Length];
                            for (int k = 0; k < values.Length; k++) objects[k] = values.GetValue(k) as UnityEngine.Object;
                            slots.Add(new StyleShelf.Slot { Field = f.Name, Array = true, Values = objects });
                            f.SetValue(element, Array.CreateInstance(f.FieldType.GetElementType(), 0));
                        }
                    }
                    if (slots.Count == 0) continue;
                    FieldInfo shelf = element.GetType().GetField("Shelf", BindingFlags.Public | BindingFlags.Instance);
                    if (shelf == null) throw new InvalidOperationException("Famille sans numéro d'étagère : " + family);
                    shelf.SetValue(element, i);
                    shelves.Add((StyleShelves.Path(family, i), Make(slots.ToArray())));
                }
            }
            copy.Shelved = names.ToArray();
            if (!AssetDatabase.IsValidFolder(Parking)) AssetDatabase.CreateFolder(EdsStyle.Root, "CatalogueDeCote");
            string moved = AssetDatabase.MoveAsset(EdsStyle.CatalogPath, Parked);
            if (!string.IsNullOrEmpty(moved)) throw new InvalidOperationException("Catalogue non mis de côté : " + moved);
            foreach (string family in StyleShelves.Families) Folder(ShelfRoot + "/" + family);   // dossiers d'abord (hors de l'édition groupée)
            AssetDatabase.StartAssetEditing();
            try
            {
                AssetDatabase.CreateAsset(copy, EdsStyle.CatalogPath);
                foreach ((string path, StyleShelf s) in shelves) AssetDatabase.CreateAsset(s, EdsStyle.CatalogFolder + "/" + path + ".asset");
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Catalogue : " + shelves.Count + " étagères pour la construction (" + string.Join(", ", StyleShelves.Families) + ").");
            return shelves.Count;
        }

        /// <summary>Efface la copie et les étagères, remet le catalogue d'origine (rien s'il n'a pas été mis de côté).</summary>
        public static void Restore()
        {
            if (AssetDatabase.LoadAssetAtPath<StyleCatalog>(Parked) == null) return;
            AssetDatabase.DeleteAsset(EdsStyle.CatalogPath);
            AssetDatabase.DeleteAsset(ShelfRoot);
            string moved = AssetDatabase.MoveAsset(Parked, EdsStyle.CatalogPath);
            if (!string.IsNullOrEmpty(moved)) Debug.LogError("Catalogue d'origine non remis (" + moved + ") : il est dans " + Parked + ".");
            else AssetDatabase.DeleteAsset(Parking);
            AssetDatabase.SaveAssets();
        }

        private static StyleShelf Make(params StyleShelf.Slot[] slots)
        {
            StyleShelf shelf = ScriptableObject.CreateInstance<StyleShelf>();
            shelf.Slots = slots;
            return shelf;
        }

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
