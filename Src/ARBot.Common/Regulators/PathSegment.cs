namespace ARBot.Common.Regulators
{
    /// <summary>
    /// Jeden úsek naplánované dráhy (mezi dvěma waypointy). Geometrie pro lokalizaci a řízení.
    /// Viz <c>doc/path-following.md</c>.
    /// </summary>
    public sealed class PathSegment
    {
        /// <summary>Počáteční bod úseku, X [m]. Soustava je táž jako u waypointů, ze kterých úsek
        /// vznikl (<see cref="RegulatorWayPoint.X"/>) — v runtime soustava lokální vrstvy
        /// (<c>localframe=</c>), ne nutně svět ENU.</summary>
        public double StartX;
        /// <summary>Počáteční bod úseku, Y [m]; soustava jako u <see cref="StartX"/>.</summary>
        public double StartY;
        /// <summary>Složka X jednotkového směrového vektoru úseku (od počátku ke konci).</summary>
        public double DirX;
        /// <summary>Složka Y jednotkového směrového vektoru úseku.</summary>
        public double DirY;
        /// <summary>Délka úseku [m].</summary>
        public double Length;
        /// <summary>Arc-length na počátku úseku (kumulativní od začátku trasy) [m].</summary>
        public double CumStart;
    }
}
