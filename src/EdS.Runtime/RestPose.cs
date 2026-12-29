using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.25.7 : une pose calme tirée d'une animation des bibliothèques : ce qu'elle garde de sa source, et les valeurs qu'elle impose.</summary>
    public sealed class RestRecipe
    {
        internal RestRecipe(string name, string source, IReadOnlyDictionary<string, double> values)
        {
            Name = name;
            Source = source;
            Values = values;
        }

        /// <summary>Nom du clip fabriqué par « Préparer l'essai de style ».</summary>
        public string Name { get; }

        /// <summary>Animation d'où il vient (sa respiration reste).</summary>
        public string Source { get; }

        /// <summary>Muscle Humanoid (nom de sa courbe) → valeur voulue au premier instant.</summary>
        public IReadOnlyDictionary<string, double> Values { get; }
    }

    /// <summary>
    /// V3.25.7 (essai du 29 décembre 2026 : mariés, invités et passants « prêts au combat », jambes écartées et poings serrés) : l'attente calme des
    /// gens du monde. Méthode et valeurs mises au point dans l'éditeur sur les deux corps : chaque courbe de l'attente d'origine est décalée
    /// d'un bloc jusqu'à la valeur voulue, sans réimporter la bibliothèque. Sans ces clips (style pas encore préparé), l'attente d'avant. Sans Unity.
    /// </summary>
    public static class RestPose
    {
        public const string Fight = "Idle", Folded = "Look_FoldArms";

        /// <summary>Debout, calme ; la même, le poids sur une hanche ; les bras croisés, jambes calmes.</summary>
        public const string Calm = "Idle_Calm", Hip = "Idle_Calm_Hip", Arms = "Idle_Calm_Fold";

        public static IReadOnlyList<RestRecipe> Recipes { get; } = Make();

        private static IReadOnlyList<RestRecipe> Make()
        {
            var legs = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                // L'orientation d'origine du corps, sans la torsion de la garde.
                ["RootQ.x"] = 0, ["RootQ.y"] = 1, ["RootQ.z"] = 0, ["RootQ.w"] = 0,
                ["Left Upper Leg Front-Back"] = 0.58, ["Right Upper Leg Front-Back"] = 0.60, ["Left Upper Leg In-Out"] = 0, ["Right Upper Leg In-Out"] = 0.02,
                ["Left Upper Leg Twist In-Out"] = 0.05, ["Right Upper Leg Twist In-Out"] = 0.08, ["Left Lower Leg Stretch"] = 0.97, ["Right Lower Leg Stretch"] = 0.95,
                ["Left Lower Leg Twist In-Out"] = 0, ["Right Lower Leg Twist In-Out"] = 0, ["Left Foot Up-Down"] = 0, ["Right Foot Up-Down"] = 0,
                ["Left Foot Twist In-Out"] = -0.05, ["Right Foot Twist In-Out"] = -0.05,
            };
            var calm = new Dictionary<string, double>(legs, StringComparer.Ordinal)
            {
                ["Chest Front-Back"] = 0, ["UpperChest Front-Back"] = -0.05, ["Neck Nod Down-Up"] = 0.05, ["Head Nod Down-Up"] = 0, ["Head Turn Left-Right"] = 0,
            };
            foreach (string side in new[] { "Left", "Right" })
            {
                calm[side + " Shoulder Down-Up"] = -0.12;
                calm[side + " Shoulder Front-Back"] = 0;
                calm[side + " Arm Down-Up"] = -0.62;
                calm[side + " Arm Front-Back"] = 0.28;
                calm[side + " Arm Twist In-Out"] = 0.05;
                calm[side + " Forearm Stretch"] = side == "Left" ? 0.86 : 0.84;
                calm[side + " Hand In-Out"] = 0;
                // Les doigts, « encore un peu crispés à l'essai » : ouverts de 0,15 de plus que les valeurs essayées.
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                {
                    string hand = side + "Hand." + finger + ".";
                    bool thumb = finger == "Thumb";
                    calm[hand + "1 Stretched"] = 0.35;
                    calm[hand + "2 Stretched"] = thumb ? 0.35 : 0.2;
                    calm[hand + "3 Stretched"] = thumb ? 0.35 : 0.2;
                    calm[hand + "Spread"] = -0.1;
                }
            }
            var hip = new Dictionary<string, double>(calm, StringComparer.Ordinal)
            {
                // Le poids à gauche : le genou droit se plie un peu, le buste revient au-dessus du pied d'appui, un bras plus près du corps.
                ["Right Upper Leg Front-Back"] = 0.64, ["Right Lower Leg Stretch"] = 0.88, ["Right Upper Leg In-Out"] = -0.04, ["Right Foot Twist In-Out"] = -0.14,
                ["Spine Left-Right"] = 0.05, ["Chest Left-Right"] = -0.04, ["Left Arm Front-Back"] = 0.22, ["Right Arm Down-Up"] = -0.66, ["Head Turn Left-Right"] = 0.06,
            };
            return new[] { new RestRecipe(Calm, Fight, calm), new RestRecipe(Hip, Fight, hip), new RestRecipe(Arms, Folded, legs) };
        }

        /// <summary>Courbe laissée de côté : les buts des pieds et des mains de la pose d'origine y ramèneraient les membres.</summary>
        public static bool Skips(string property) => property != null && (property.StartsWith("LeftFootT", StringComparison.Ordinal) || property.StartsWith("LeftFootQ", StringComparison.Ordinal)
            || property.StartsWith("RightFootT", StringComparison.Ordinal) || property.StartsWith("RightFootQ", StringComparison.Ordinal) || property.StartsWith("LeftHandT", StringComparison.Ordinal)
            || property.StartsWith("LeftHandQ", StringComparison.Ordinal) || property.StartsWith("RightHandT", StringComparison.Ordinal) || property.StartsWith("RightHandQ", StringComparison.Ordinal));

        /// <summary>De combien décaler toutes les clés de la courbe <paramref name="property"/>, qui vaut <paramref name="first"/> au premier instant.</summary>
        public static double Shift(RestRecipe recipe, string property, double first) =>
            (recipe ?? throw new ArgumentNullException(nameof(recipe))).Values.TryGetValue(property ?? string.Empty, out double wanted) ? wanted - first : 0;

        /// <summary>Un clip fabriqué ici : sans but de pied, l'IK des pieds doit rester éteinte pour lui (les jambes partiraient).</summary>
        public static bool IsCalm(string? clip) => clip == Calm || clip == Hip || clip == Arms;

        /// <summary>
        /// Qui attend calmement : tout le monde sauf ceux dont c'est le métier d'être prêts (gardes, sentinelles, bandits). Un garde invité à la noce
        /// (<paramref name="guest"/>) n'est pas en faction.
        /// </summary>
        public static bool Relaxed(HumanOutfit? outfit, bool guest) =>
            guest || !(outfit == HumanOutfit.Guard || outfit == HumanOutfit.Sentinel || outfit == HumanOutfit.Bandit);

        /// <summary>
        /// Les attentes d'un corps calme, l'ordinaire d'abord (la sienne, selon <paramref name="seed"/> : des voisins ne se tiennent pas pareil), puis les
        /// bras croisés de temps en temps ; null si les clips calmes ne sont pas préparés : ses attentes d'avant.
        /// </summary>
        public static List<string>? Idles(IReadOnlyList<string> clips, uint seed)
        {
            if (clips is null) throw new ArgumentNullException(nameof(clips));
            bool Has(string name)
            {
                for (int i = 0; i < clips.Count; i++) if (clips[i] == name) return true;
                return false;
            }
            if (!Has(Calm)) return null;
            var idles = new List<string> { Has(Hip) && seed % 5 < 2 ? Hip : Calm };
            if (Has(Arms)) idles.Add(Arms);
            return idles;
        }

        /// <summary>L'animation <paramref name="clip"/> choisie pour l'activité d'un villageois, ou sa version calme si elle est prête.</summary>
        public static string? Settle(IReadOnlyList<string> clips, string? clip, uint seed)
        {
            if (clip != Fight && clip != Folded) return clip;
            List<string>? idles = Idles(clips, seed);
            if (idles is null) return clip;
            return clip == Fight ? idles[0] : idles.Count > 1 ? idles[1] : clip;
        }
    }

    /// <summary>
    /// V3.25.7 : le héros et ses compagnons baissent la garde au village. Un combat les remet en garde tout de suite ; le calme ne revient qu'après
    /// quelques secondes (aucun va-et-vient au bord d'un combat). L'animation fait le fondu.
    /// </summary>
    public sealed class PeaceWatch
    {
        public const double QuietSeconds = 4;

        private double _quiet;

        public bool Peaceful { get; private set; }

        /// <param name="village">Dans un village ou un bourg, ou à la cérémonie.</param>
        /// <param name="fighting">Un ennemi engagé, la garde levée.</param>
        public bool Update(bool village, bool fighting, double deltaTime)
        {
            if (!village || fighting) _quiet = 0;
            else if (deltaTime > 0) _quiet = Math.Min(QuietSeconds, _quiet + deltaTime);
            return Peaceful = village && !fighting && _quiet >= QuietSeconds;
        }

        /// <summary>Partie ouverte au village : calmes dès la première image.</summary>
        public void Start(bool village) => _quiet = village ? QuietSeconds : 0;
    }
}
