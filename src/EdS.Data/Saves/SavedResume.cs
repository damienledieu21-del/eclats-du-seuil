using System;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Saves
{
    /// <summary>
    /// Sous-lot V2.28 (PLAN_GRANDE_CARTE.md § 3, « reprise d'une partie » ; sauvegarde v19) : où la partie reprend dans la zone de la
    /// sauvegarde : le dernier point sûr approché (halte, voyage, entrée, arrivée par une porte), et le secteur de simulation qui le
    /// contient quand la zone a une région. Le <b>point sûr fait foi</b> : le secteur est recalculé des données à la reprise (un point sûr
    /// déplacé par les données, comme la place du Bourg au V2.30.1, emmène la reprise avec lui) ; il est écrit pour que l'hôte des secteurs
    /// sache lequel ouvrir.
    /// <para>V3.23.11 (sauvegarde v40, décision de Damien du 15 décembre 2026) : <see cref="Position"/> facultative, la place exacte et le
    /// sens du regard où le personnage reprend, dans la zone de la sauvegarde (<c>data.zone</c> : une zone du dehors ou un intérieur). Elle
    /// passe avant le point sûr si elle est franchissable au début de la session ; sinon la reprise se fait au point sûr, comme avant.</para>
    /// </summary>
    public sealed class SavedResume
    {
        /// <summary>Identifiant du point sûr dans la zone de la sauvegarde (« place_du_bourg »).</summary>
        public string SafePoint { get; }

        /// <summary>Secteur de simulation du point sûr (« s07_06 ») ; null pour une zone sans région (un intérieur).</summary>
        public string? Sector { get; }

        /// <summary>V3.23.11 (version 40) : place exacte et regard de la reprise ; null : au point sûr (comportement d'avant).</summary>
        public SavedResumePosition? Position { get; }

        /// <exception cref="ArgumentException">Identifiant de point sûr ou nom de secteur hors du format.</exception>
        public SavedResume(string safePoint, string? sector = null, SavedResumePosition? position = null)
        {
            if (!SaveValidator.IsSafePointId(safePoint)) throw new ArgumentException($"Point sûr « {safePoint} » hors du format.", nameof(safePoint));
            if (sector != null && !SaveValidator.IsSectorName(sector)) throw new ArgumentException($"Secteur « {sector} » mal nommé.", nameof(sector));
            SafePoint = safePoint;
            Sector = sector;
            Position = position;
        }

        /// <summary>V3.23.11 : la même reprise, à la place <paramref name="position"/> (null : au point sûr).</summary>
        public SavedResume WithPosition(SavedResumePosition? position) => new SavedResume(SafePoint, Sector, position);

        public override string ToString() => (Sector is null ? SafePoint : $"{SafePoint} ({Sector})") + (Position is null ? "" : " à " + Position);
    }

    /// <summary>
    /// V3.23.11 (sauvegarde v40) : place exacte de la reprise (<see cref="At"/>, centre de l'emprise du personnage, en mètres à virgule fixe,
    /// dans l'espace : ±<see cref="SpaceLimits.MaxCoordinateMeters"/> m) et sens du regard (<see cref="Facing"/>, composantes dans [−1, 1], pas
    /// toutes deux nulles ; le moteur le normalise, comme l'orientation d'une place de départ). La forme seule est vérifiée ici ; l'accord
    /// avec la zone (dans ses bornes, hors des obstacles, libre au début de la session) l'est à la reprise
    /// (<c>WorldSession.ResumeArrivalAt</c>), qui ramène au point sûr une place qui ne va pas.
    /// </summary>
    public sealed class SavedResumePosition : IEquatable<SavedResumePosition>
    {
        public GroundVector At { get; }

        public GroundVector Facing { get; }

        /// <exception cref="ArgumentOutOfRangeException">Place hors de l'espace, ou regard hors de [−1, 1] ou nul.</exception>
        public SavedResumePosition(GroundVector at, GroundVector facing)
        {
            if (!InSpace(at.X) || !InSpace(at.Z)) throw new ArgumentOutOfRangeException(nameof(at), $"Place hors de l'espace (±{SpaceLimits.MaxCoordinateMeters} m).");
            if (!IsFacingComponent(facing.X) || !IsFacingComponent(facing.Z) || (facing.X.Raw == 0 && facing.Z.Raw == 0))
                throw new ArgumentOutOfRangeException(nameof(facing), "Regard : composantes dans [−1, 1], pas toutes deux nulles.");
            At = at;
            Facing = facing;
        }

        /// <summary>Coordonnée dans l'espace (±4 096 m).</summary>
        public static bool InSpace(Fixed v) => v.Raw >= -SpaceLimits.MaxCoordinate.Raw && v.Raw <= SpaceLimits.MaxCoordinate.Raw;

        /// <summary>Composante d'un regard : dans [−1, 1].</summary>
        public static bool IsFacingComponent(Fixed v) => v.Raw >= -Fixed.Scale && v.Raw <= Fixed.Scale;

        /// <summary>
        /// Regard de <paramref name="from"/> vers <paramref name="to"/>, en virgule fixe exacte (la plus grande composante vaut ±1, l'autre la
        /// part qui va avec, tronquée vers zéro) ; null si les deux places sont la même.
        /// </summary>
        public static GroundVector? Toward(GroundVector from, GroundVector to)
        {
            long dx = checked(to.X.Raw - from.X.Raw), dz = checked(to.Z.Raw - from.Z.Raw);
            long m = Math.Max(Math.Abs(dx), Math.Abs(dz));
            if (m == 0) return null;
            return GroundVector.FromRaw(checked(dx * Fixed.Scale) / m, checked(dz * Fixed.Scale) / m);
        }

        public bool Equals(SavedResumePosition? other) => other != null && At.Equals(other.At) && Facing.Equals(other.Facing);

        public override bool Equals(object? obj) => Equals(obj as SavedResumePosition);

        public override int GetHashCode() => At.GetHashCode() * 31 + Facing.GetHashCode();

        public override string ToString() => $"({At.X} ; {At.Z}) regard ({Facing.X} ; {Facing.Z})";
    }
}
