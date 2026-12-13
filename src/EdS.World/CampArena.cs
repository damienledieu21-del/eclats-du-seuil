namespace EdS.World
{
    /// <summary>V3.22 : motif d'un refus de l'arène du camp (rien n'a changé).</summary>
    public enum ArenaRefusal
    {
        None = 0,

        /// <summary>Partie sans arène (données absentes), ou personnage hors de la zone de l'arène.</summary>
        NoArena = 1,

        /// <summary>Trop loin du maître de l'arène (ou personnage absent, tombé).</summary>
        TooFar = 2,

        /// <summary>L'arène n'ouvre pas encore ses épreuves (faits d'ouverture inconnus).</summary>
        Locked = 3,

        /// <summary>Épreuve inconnue.</summary>
        UnknownChallenge = 4,

        /// <summary>L'épreuve requise n'est pas encore réussie.</summary>
        NotOpened = 5,

        /// <summary>Une manche est déjà en cours.</summary>
        Running = 6,

        /// <summary>Aucune manche en cours.</summary>
        NotRunning = 7,

        /// <summary>Le personnage se bat déjà (une créature le menace).</summary>
        InCombat = 8,

        /// <summary>Pas assez d'or pour le droit d'entrée.</summary>
        NotEnoughMoney = 9,

        /// <summary>Aucune récompense due pour cette épreuve.</summary>
        NothingOwed = 10,

        /// <summary>Sac plein : la récompense ne tient pas (rien n'est donné).</summary>
        BagFull = 11,

        /// <summary>Bourse pleine : l'or de la récompense ne tient pas (rien n'est donné).</summary>
        PurseFull = 12,

        /// <summary>Plus assez de combattants possibles dans cette session (identités) : la manche ne tiendrait pas.</summary>
        NoRoom = 13,

        /// <summary>Carnet de l'arène plein (<see cref="EdS.Data.Saves.SavedArena.MaxChallenges"/> épreuves d'un autre catalogue).</summary>
        RecordFull = 14,
    }

    /// <summary>V3.22 : comment une manche s'est arrêtée sans victoire.</summary>
    public enum ArenaEnd
    {
        /// <summary>Abandonnée par le joueur.</summary>
        Abandoned = 0,

        /// <summary>Le personnage est tombé.</summary>
        Fallen = 1,

        /// <summary>Le temps imparti est passé.</summary>
        TimeOut = 2,

        /// <summary>Le personnage a quitté l'arène (porte, voyage).</summary>
        Left = 3,
    }

    /// <summary>V3.22 : sorte d'une annonce de l'arène du camp.</summary>
    public enum ArenaNoticeKind
    {
        /// <summary>La manche commence (droit d'entrée payé) ; la première vague arrive après la pause.</summary>
        Started = 0,

        /// <summary>Une vague est entrée (<see cref="ArenaNotice.Wave"/>, à partir de 1).</summary>
        WaveArrived = 1,

        /// <summary>Une vague est tombée (<see cref="ArenaNotice.Wave"/>).</summary>
        WaveCleared = 2,

        /// <summary>Victoire (<see cref="ArenaNotice.Ms"/> : temps ; <see cref="ArenaNotice.First"/> : première ; <see cref="ArenaNotice.Record"/> : meilleur temps battu).</summary>
        Victory = 3,

        /// <summary>Défaite (<see cref="ArenaNotice.End"/>).</summary>
        Defeat = 4,

        /// <summary>Récompense de la première victoire donnée.</summary>
        RewardGiven = 5,

        /// <summary>Récompense de la première victoire due : sac ou bourse pleins ; à réclamer au maître.</summary>
        RewardOwed = 6,

        /// <summary>Récompense d'une victoire suivante donnée (une par jour du monde).</summary>
        DailyReward = 7,

        /// <summary>Récompense d'une victoire suivante perdue : sac ou bourse pleins (rien n'est donné ; une autre victoire du jour la redonnera).</summary>
        DailyBlocked = 8,
    }

    /// <summary>V3.22 : une annonce de l'arène du camp (publiée au tick suivant).</summary>
    public sealed class ArenaNotice
    {
        public ArenaNoticeKind Kind { get; }
        public string Challenge { get; }
        public int Wave { get; }
        public long Ms { get; }
        public bool First { get; }
        public bool Record { get; }
        public ArenaEnd End { get; }

        internal ArenaNotice(ArenaNoticeKind kind, string challenge, int wave = 0, long ms = 0, bool first = false, bool record = false, ArenaEnd end = ArenaEnd.Abandoned)
        {
            Kind = kind;
            Challenge = challenge;
            Wave = wave;
            Ms = ms;
            First = first;
            Record = record;
            End = end;
        }
    }

    /// <summary>V3.22 : une manche en cours, telle que l'écran la montre.</summary>
    public sealed class ArenaRunView
    {
        public string Challenge { get; }

        /// <summary>Vague en cours ou à venir (à partir de 1).</summary>
        public int Wave { get; }

        public int Waves { get; }

        /// <summary>Combattants de la vague encore debout (ou à venir).</summary>
        public int Remaining { get; }

        public long ElapsedMs { get; }
        public long LimitMs { get; }

        /// <summary>Pause avant la vague (elle n'est pas encore entrée).</summary>
        public bool Pausing { get; }

        internal ArenaRunView(string challenge, int wave, int waves, int remaining, long elapsedMs, long limitMs, bool pausing)
        {
            Challenge = challenge;
            Wave = wave;
            Waves = waves;
            Remaining = remaining;
            ElapsedMs = elapsedMs;
            LimitMs = limitMs;
            Pausing = pausing;
        }
    }
}
