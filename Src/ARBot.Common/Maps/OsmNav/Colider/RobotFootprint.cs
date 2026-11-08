using System;
using System.Collections.Generic;
using System.Linq;
namespace ARBot.Common.Maps.OsmNav.Colider;

/// <summary>
/// Rozměry obalu robota (kapsle): délka a poloměry vzadu/vpředu (mapovalo se na <c>Collider</c>,
/// ten je smazaný; dnes obal bere <see cref="ObstacleCollisionDetector"/>).
/// </summary>
public readonly record struct RobotFootprint(double Length, double RearRadius, double FrontRadius)
{
    /// <summary>Konzervativní boční poloměr obalu [m] (větší z konců).</summary>
    public double BoundingRadius => Math.Max(RearRadius, FrontRadius);
}
