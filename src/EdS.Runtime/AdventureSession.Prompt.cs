using System;
using System.Collections.Generic;
using EdS.Data.Story;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026) : ce que l'interface montre de qui est à portée de parole. Lecture seule : le choix de la touche d'action
    /// (<see cref="NpcInReach"/>, <see cref="TroopNpcInReach"/>) ne change pas.
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>
        /// Où est le compagnon à qui la touche d'action parlerait maintenant (m), quête à voir avec lui ou non ; null si elle parlerait à un autre, ou à
        /// personne. Un compagnon qui se tait (<see cref="TroopSilenceText"/>) compte aussi : son explication suit la même règle.
        /// </summary>
        public (double X, double Z)? CompanionToTalk
        {
            get
            {
                Npc? near = NpcInReach;
                if (near != null && !World.NpcWithTroop(near)) return null;
                near ??= TroopNpcInReach;
                if (near != null) return Metres(World.NpcPosition(near));
                return TroopSilenceText != null && Me is GroundVector here ? Metres(here) : ((double, double)?)null;
            }
        }

        /// <summary>
        /// De qui montrer le nom et l'invite : à qui la touche d'action parlerait ; un compagnon qui n'est que le dernier recours de la touche
        /// (<see cref="TroopNpcInReach"/>), seulement si <paramref name="companion"/> (<see cref="CompanionPrompt.Shown"/>). Relecture indépendante de la
        /// PR #446 : celui qui a une quête à finir ou à donner prend la touche avant les portes : l'écran doit toujours le dire.
        /// </summary>
        public Npc? NpcToShow(bool companion)
        {
            Npc? near = NpcInReach;
            return near ?? (companion ? TroopNpcInReach : null);
        }

        /// <summary>À qui le héros parle, et où cette personne se tient (m), pour la pose du dialogue (<see cref="DialogueStance"/>) ; null sans dialogue.</summary>
        public (string Id, double X, double Z)? Interlocutor
        {
            get
            {
                if (!(Dialogue is DialogueView d)) return null;
                (double x, double z) = Metres(World.NpcPosition(_story.Npc(d.Npc)));
                return (d.Npc, x, z);
            }
        }

        /// <summary>Peut-on se tenir là, autour de (<paramref name="x"/>, <paramref name="z"/>), pendant un dialogue ? Relevé à l'ouverture du dialogue.</summary>
        public Func<double, double, bool> StandingRoom(double x, double z, string interlocutor)
        {
            var people = new List<(double X, double Z)>();
            foreach (Npc n in HereNpcs)
                if (n.Id != interlocutor) people.Add(Metres(World.NpcPosition(n)));
            return DialogueStance.FreeAround(Map, x, z, people);
        }

        private static (double X, double Z) Metres(GroundVector at) => (at.X.Raw / 10000.0, at.Z.Raw / 10000.0);
    }
}
