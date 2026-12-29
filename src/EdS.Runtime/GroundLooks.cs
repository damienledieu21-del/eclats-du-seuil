using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.26.5 : règles du sol « EdS/Sol » sans Unity : quelle machine le prend, et ses réglages (<see cref="GroundSettings"/>).</summary>
    public static class GroundLooks
    {
        /// <summary>Le shader, et le matériau qui l'emporte dans le jeu construit.</summary>
        public const string ShaderName = "EdS/Sol", MaterialName = "EdsSol";

        /// <summary>Le nouveau sol, sur ordinateur seulement ; le téléphone garde l'ancien (terrain d'URP, pavés posés, nappe de neige).</summary>
        public static bool Wanted(DeviceTier tier) => tier != DeviceTier.Phone;

        /// <summary>Part des touffes et des cailloux de bord posée (une sur deux là où l'herbe est allégée).</summary>
        public static int SpotStep(double grass) => grass >= 0.99 ? 1 : 2;
    }

    /// <summary>
    /// V3.26.5 : les réglages du sol lus par les shaders, remplaçables par leur nom en direct dans l'éditeur (<c>SolTuning</c>), comme
    /// <see cref="FacadeSettings"/>. Une valeur jamais essayée garde celle du jeu.
    /// </summary>
    public sealed class GroundSettings
    {
        /// <summary>
        /// « herbe.taches » : taches sèches et sombres du pré ; « herbe.r », « herbe.v », « herbe.b » : teinte de l'herbe, sol et touffes ; « bords » : bords
        /// irréguliers ; « usure » : chemins usés et mousse ; « relief » ; « flaques » ; « neige.relief », « neige.traces », « neige.murs » ; « paves.clarte » ;
        /// « mouille » : sol mouillé (0 à 1) à la place du temps qu'il fait.
        /// </summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "herbe.taches", "herbe.r", "herbe.v", "herbe.b", "bords", "usure", "relief", "flaques", "neige.relief", "neige.traces", "neige.murs", "paves.clarte", "mouille",
        };

        private static readonly double[] Most = { 2, 3, 3, 3, 2, 2, 3, 1.4, 3, 2, 3, 3, 1 };

        private readonly double?[] _values = new double?[13];

        /// <summary>Remplace une valeur (ramenée dans ses bornes) ; faux, et rien ne change, pour un nom inconnu ou un nombre invalide.</summary>
        public bool Set(string? name, double value)
        {
            int i = IndexOf(name);
            if (i < 0 || double.IsNaN(value) || double.IsInfinity(value)) return false;
            _values[i] = Math.Max(0, Math.Min(Most[i], value));
            return true;
        }

        /// <summary>Revient à la valeur du jeu ; faux pour un nom inconnu.</summary>
        public bool Reset(string? name)
        {
            int i = IndexOf(name);
            if (i < 0) return false;
            _values[i] = null;
            return true;
        }

        public void Clear() => Array.Clear(_values, 0, _values.Length);

        /// <summary>La valeur essayée, ou celle du jeu.</summary>
        public double Of(int index, double game) => _values[index] ?? game;

        private static int IndexOf(string? name)
        {
            for (int i = 0; i < Names.Count; i++)
                if (Names[i] == name) return i;
            return -1;
        }
    }
}
