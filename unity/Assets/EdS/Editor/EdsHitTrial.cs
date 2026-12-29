using UnityEditor;

namespace EdS.Game.Editor
{
    /// <summary>V3.27.0 : chaque sorte de coup, à voir et à entendre sans combattre (<see cref="HitTrial"/>, mode Jeu ; affichage seul).</summary>
    public static class EdsHitTrial
    {
        [MenuItem("Éclats du Seuil/Essais/Impacts/Toutes les sortes, une par seconde", false, 340)]
        private static void All() => Say(HitTrial.All());

        [MenuItem("Éclats du Seuil/Essais/Impacts/Les sept matières, une par seconde", false, 341)]
        private static void Matters() => Say(HitTrial.AllMatters());

        [MenuItem("Éclats du Seuil/Essais/Impacts/Coup léger", false, 342)]
        private static void Light() => Say(HitTrial.Play("leger"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Coup lourd", false, 343)]
        private static void Heavy() => Say(HitTrial.Play("lourd"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Coup critique", false, 344)]
        private static void Critical() => Say(HitTrial.Play("critique"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Coup de grâce", false, 345)]
        private static void Lethal() => Say(HitTrial.Play("mortel"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Reçu de la droite", false, 346)]
        private static void FromRight() => Say(HitTrial.Receive("lourd", "droite"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Reçu dans le dos", false, 347)]
        private static void FromBehind() => Say(HitTrial.Receive("lourd", "derriere"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Gardé", false, 348)]
        private static void Blocked() => Say(HitTrial.Receive("bloque", "devant"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Garde brisée", false, 349)]
        private static void Broken() => Say(HitTrial.Receive("brise", "devant"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Parade parfaite", false, 350)]
        private static void Parried() => Say(HitTrial.Receive("parade", "devant"));

        [MenuItem("Éclats du Seuil/Essais/Impacts/Réglages du jeu", false, 351)]
        private static void Table() => Say(HitTrial.ResetAll() + "\n" + HitTrial.Names());

        private static void Say(string text) => UnityEngine.Debug.Log(text);
    }
}
