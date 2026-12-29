using System.Linq;
using EdS.Data.Story;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.25.6 : l'avertissement de course héroïque avant une cérémonie (décision de Damien du 29 décembre 2026, 3 h 19).</summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Clé de ce que dit frère Anselme, sous « Je commence ? », pendant une course héroïque.</summary>
        public const string CeremonyRunText = "text.v3256.anselme.course";

        /// <summary>
        /// La réplique ouverte est celle qui propose de commencer une cérémonie (son entrée attend la condition <c>ceremony</c>), et une course héroïque
        /// est en cours : le joueur est prévenu, jamais empêché. Aucune réponse ne change, et le chrono continue.
        /// </summary>
        public bool CeremonyDuringRun => Dialogue is DialogueView d && World.HeroicRun != null
            && _story.Dialogue(_story.Npc(d.Npc).Dialogue).Entries.Any(e => e.Node == d.Node && e.Conditions.Any(c => c.Kind == ConditionKind.Ceremony));
    }
}
