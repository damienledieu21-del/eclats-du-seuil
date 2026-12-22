using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>Ce que montre le champ de l'incendie (<see cref="FieldWatch"/>).</summary>
    public enum FieldSight
    {
        /// <summary>Rien : hors de la zone, ou hors saison sans champ brûlé.</summary>
        None = 0,

        /// <summary>Semé, tout le blé debout (la saison de l'incendie).</summary>
        Sown = 1,

        /// <summary>Le feu y est.</summary>
        Burning = 2,

        /// <summary>Le feu est éteint : ses traces restent jusqu'à la fin du jour du monde.</summary>
        Saved = 3,

        /// <summary>Le champ est perdu : tout noir, pendant les conséquences de l'événement.</summary>
        Black = 4,
    }

    /// <summary>
    /// Ce que montre le champ de l'incendie, image par image. Les questions qui coûtent (saison, conséquences) ne sont posées au monde que
    /// lorsque l'affichage le demande, et <b>toujours à l'image où le feu finit</b> (relecture indépendante de la PR #420 : un champ perdu
    /// redevenait du blé intact jusqu'à la question suivante, un quart de seconde plus tard). Affichage seulement.
    /// </summary>
    public sealed class FieldWatch
    {
        private WorldEventDefinition? _event;
        private bool _season, _aftermath, _wasLive;
        private long _runDay;
        private FieldFire? _carried;   // le feu pour lequel le héros portait un seau plein à l'image d'avant

        /// <summary>Le dernier feu vu, gardé jusqu'à la fin de son jour du monde (ses traces, le seau qu'on vient de jeter) ; null sinon.</summary>
        public FieldFire? Run { get; private set; }

        /// <summary>Le champ à dessiner, ou null (<see cref="FieldSight.None"/>).</summary>
        public WorldEventFire? Field { get; private set; }

        public FieldSight Sight { get; private set; }

        /// <summary>
        /// La case que le seau du joueur vient d'éteindre, à l'image où il est jeté ; -1 aux autres images, si l'eau n'a rien touché, ou si le
        /// seau a disparu avec son feu (porte, voyage). Revue Codex de la PR #420 : la cible du geste (<see cref="FieldFire.LastThrown"/>), pas
        /// la case éteinte la plus proche du héros, qui peut être une ancienne, ou celle d'un fermier.
        /// </summary>
        public int Thrown { get; private set; } = -1;

        /// <summary>
        /// Une image. <paramref name="outside"/> : le personnage est dehors, dans la zone de l'histoire ; <paramref name="query"/> : poser les
        /// questions qui coûtent.
        /// </summary>
        public FieldSight See(WorldSession world, bool outside, bool query)
        {
            FieldFire? live = outside ? world.FieldFireNow : null;
            long day = world.Zone.Time.Day;
            if (query || _wasLive && live is null)
            {
                _event = outside ? world.FireEvent : null;
                _season = _event != null && world.FireSeasonOn(_event, day);
                _aftermath = _event != null && live is null && world.Aftermath(_event.Id);
            }
            _wasLive = live != null;
            if (live != null)
            {
                Run = live;
                _runDay = day;
            }
            else if (day != _runDay) Run = null;
            Thrown = outside && _carried != null && ReferenceEquals(_carried, Run) && !Run!.Bucket ? Run.LastThrown : -1;
            _carried = live != null && live.Bucket ? live : null;
            Sight = !outside ? FieldSight.None
                : live != null ? FieldSight.Burning
                : Run?.Outcome == EventOutcome.Won ? FieldSight.Saved
                : _aftermath ? FieldSight.Black
                : _season ? FieldSight.Sown : FieldSight.None;
            Field = Sight == FieldSight.None ? null : Sight == FieldSight.Burning || Sight == FieldSight.Saved ? Run!.Field : _event?.Fire;
            return Sight;
        }
    }
}
