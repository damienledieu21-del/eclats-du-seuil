using System;
using System.Collections.Generic;
using System.Reflection;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.03 (chargement par zone) : une étagère du catalogue de style (<see cref="StyleShelves"/>) : les objets Unity (modèle, matériau,
    /// texture) d'un élément d'une famille, rangés à part dans le jeu construit par l'éditeur (<c>EdsShelves</c>) et lus au premier usage
    /// (<see cref="Fill"/>). Dans l'éditeur, le catalogue garde tout : rien n'est lu ici.
    /// </summary>
    public sealed class StyleShelf : ScriptableObject
    {
        /// <summary>Un champ de l'élément : son nom et ses valeurs (une seule hors tableau).</summary>
        [Serializable]
        public sealed class Slot
        {
            public string Field;
            public bool Array;
            public UnityEngine.Object[] Values = new UnityEngine.Object[0];
        }

        public Slot[] Slots = new Slot[0];

        /// <summary>Étagères déjà lues (ou absentes) : une seule lecture par élément.</summary>
        private static readonly HashSet<string> Read = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Lectures faites dans cette partie (journal).</summary>
        public static int Loads { get; private set; }

        /// <summary>
        /// Remplit l'élément <paramref name="element"/> (une classe du catalogue : <see cref="Wave5Look"/>, <see cref="BuildingLook"/>…) depuis
        /// son étagère <paramref name="index"/> de <paramref name="family"/>, une seule fois ; sans étagère (-1) : rien. Rend false si
        /// l'étagère manque (l'élément reste sans modèle, comme un modèle absent).
        /// </summary>
        public static bool Fill(object element, string family, int index)
        {
            if (element == null || index < 0) return true;
            string path = StyleShelves.Path(family, index);
            if (!Read.Add(path)) return true;
            StyleShelf shelf = Load(path);
            if (shelf == null) return false;
            foreach (Slot slot in shelf.Slots)
            {
                FieldInfo field = slot == null ? null : element.GetType().GetField(slot.Field ?? "", BindingFlags.Public | BindingFlags.Instance);
                if (field == null) continue;
                field.SetValue(element, slot.Array ? Typed(slot.Values, field.FieldType.GetElementType()) : (slot.Values.Length > 0 ? slot.Values[0] : null));
            }
            return true;
        }

        /// <summary>Le modèle <paramref name="index"/> d'une famille de modèles seuls (<c>GameObject[]</c> : lot C, fêtes…), lu au premier usage.</summary>
        public static GameObject Model(GameObject[] models, string family, int index)
        {
            if (models == null || index < 0 || index >= models.Length) return null;
            if (models[index] != null) return models[index];
            string path = StyleShelves.Path(family, index);
            if (!Read.Add(path)) return null;
            StyleShelf shelf = Load(path);
            GameObject model = shelf != null && shelf.Slots.Length > 0 && shelf.Slots[0] != null && shelf.Slots[0].Values.Length > 0
                ? shelf.Slots[0].Values[0] as GameObject : null;
            models[index] = model;
            return model;
        }

        private static StyleShelf Load(string path)
        {
            StyleShelf shelf = Resources.Load<StyleShelf>(path);
            Loads++;
            if (shelf == null) Debug.LogWarning("Catalogue : étagère absente (" + path + ") ; reconstruire le jeu.");
            return shelf;
        }

        private static object Typed(UnityEngine.Object[] values, Type element)
        {
            if (element == null) return null;
            System.Array array = System.Array.CreateInstance(element, values.Length);
            for (int i = 0; i < values.Length; i++)
                if (values[i] == null || element.IsInstanceOfType(values[i])) array.SetValue(values[i], i);
            return array;
        }

        /// <summary>Oublie les étagères lues (nouvelle lecture du catalogue).</summary>
        public static void Forget() => Read.Clear();
    }
}
