using System;
using System.Collections.Generic;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>Un PNJ à portée de parole, tel que le choix de l'interlocuteur le voit (<see cref="Interlocutors.Choose"/>).</summary>
    public readonly struct InterlocutorCandidate
    {
        public InterlocutorCandidate(string id, GroundVector at, bool withTroop, int questRank)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            At = at;
            WithTroop = withTroop;
            QuestRank = questRank;
        }

        /// <summary>Identifiant du PNJ (départage final, ordre ordinal).</summary>
        public string Id { get; }

        /// <summary>Sa place.</summary>
        public GroundVector At { get; }

        /// <summary>Il suit la troupe (Gaspard compagnon actif) : toujours à deux pas.</summary>
        public bool WithTroop { get; }

        /// <summary>
        /// Ce que la quête attend de lui : 0 = l'étape en cours de la quête montrée lui parle ; 1 = l'étape en cours d'une autre quête
        /// commencée lui parle ou lui livre ; 2 = rien.
        /// </summary>
        public int QuestRank { get; }
    }

    /// <summary>
    /// V3.23.16 (essai en jeu du 18 décembre 2026, sauvegarde d'essai « proces-capitaine » : le héros à 2,5 m du capitaine Bérenger, face à
    /// lui, mais F ouvrait le dialogue de Mâchefer dans sa cage, puis celui de Gaspard, qui suit la troupe et reste toujours le plus proche ;
    /// le capitaine n'a jamais pu être choisi) : à qui parle la touche F parmi les PNJ à portée. Avant : le plus proche. Maintenant, dans
    /// l'ordre :
    /// <list type="number">
    /// <item>un PNJ qui suit la troupe passe en dernier dès qu'un autre PNJ est à portée, sauf s'il est attendu par l'étape de la quête
    /// montrée (relecture indépendante de la PR #388 : un Gaspard attendu ne passe pas après n'importe quel PNJ ; il garde son rang de
    /// PNJ attendu : après le PNJ regardé, avant le plus proche) ;</item>
    /// <item>le PNJ que le héros regarde (dans le cône de <see cref="FacingArcDegrees"/>° devant lui) ;</item>
    /// <item>le PNJ que l'étape en cours de la quête montrée attend, puis celui qu'attend une autre quête commencée ;</item>
    /// <item>le plus proche ; à égalité, l'identifiant (ordre ordinal).</item>
    /// </list>
    /// Pur et déterministe : entiers seulement (virgule fixe), aucun état ; le même choix sert l'invite de la touche F et la touche elle-même.
    /// </summary>
    public static class Interlocutors
    {
        /// <summary>Ouverture (degrés) du cône devant le héros : 90°, soit 45° de chaque côté de son regard.</summary>
        public const int FacingArcDegrees = 90;

        /// <summary>
        /// L'interlocuteur choisi parmi <paramref name="candidates"/> (tous à portée de parole), vu de <paramref name="me"/> qui regarde vers
        /// <paramref name="facing"/> (null ou nul : aucun cône) ; null s'il n'y a personne.
        /// </summary>
        public static string? Choose(IReadOnlyList<InterlocutorCandidate> candidates, GroundVector me, GroundVector? facing)
        {
            if (candidates is null || candidates.Count == 0) return null;
            bool others = false;
            foreach (InterlocutorCandidate c in candidates) others |= !c.WithTroop;
            int best = -1;
            (int, int, int, long) bestKey = default;
            for (int i = 0; i < candidates.Count; i++)
            {
                InterlocutorCandidate c = candidates[i];
                (int, int, int, long) key = (others && c.WithTroop && c.QuestRank != 0 ? 1 : 0, Faces(me, facing, c.At) ? 0 : 1, c.QuestRank, Distance2(me, c.At));
                if (best < 0 || Less(key, c.Id, bestKey, candidates[best].Id)) (best, bestKey) = (i, key);
            }
            return candidates[best].Id;
        }

        /// <summary>Vrai si <paramref name="at"/> est dans le cône devant le héros (sur lui : vrai ; sans regard connu : faux).</summary>
        public static bool Faces(GroundVector me, GroundVector? facing, GroundVector at)
        {
            if (!(facing is GroundVector f) || (f.X.Raw == 0 && f.Z.Raw == 0)) return false;
            long vx = checked(at.X.Raw - me.X.Raw), vz = checked(at.Z.Raw - me.Z.Raw);
            return Angles.WithinArc(f.X.Raw, f.Z.Raw, vx, vz, FacingArcDegrees);
        }

        private static long Distance2(GroundVector a, GroundVector b)
        {
            long dx = checked(b.X.Raw - a.X.Raw), dz = checked(b.Z.Raw - a.Z.Raw);
            return checked(dx * dx + dz * dz);
        }

        private static bool Less((int, int, int, long) a, string aId, (int, int, int, long) b, string bId)
        {
            if (a.Item1 != b.Item1) return a.Item1 < b.Item1;
            if (a.Item2 != b.Item2) return a.Item2 < b.Item2;
            if (a.Item3 != b.Item3) return a.Item3 < b.Item3;
            if (a.Item4 != b.Item4) return a.Item4 < b.Item4;
            return string.CompareOrdinal(aId, bId) < 0;
        }
    }
}
