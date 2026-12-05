using RimChronicles.Core.Crisis.Battle;
using RimChronicles.Core.Crisis.Pieces;

namespace RimChronicles.Core.Crisis;

/// <summary>
/// The scouts' route (playtest 2026-12-05): a probe's scouts circle the colony just outside its edge, looking for its
/// doors and traps, instead of assaulting it (an assault's orders sent them wandering, then trashing the first wall).
/// The ring's points sit <see cref="Margin"/> cells outside the colony's edge, so a door on the outer wall is in a
/// scout's sight (20 cells). Scouts start at the point nearest where they came in; even-numbered ones go one way round,
/// odd-numbered ones the other, and each moves on to the next point every <see cref="LegTicks"/>.
/// </summary>
public static class ScoutRoute
{
    public const int Points = 8;

    /// <summary>How far outside the colony's edge the ring runs.</summary>
    public const float Margin = 10f;

    public const float MinRadius = 18f;

    /// <summary>Kept this far in from the map's edge.</summary>
    public const int EdgeGap = 4;

    /// <summary>About 20 seconds at normal speed a leg: the six-hour probe goes round the ring about once and a half.</summary>
    public const int LegTicks = 1250;

    /// <summary>The ring's radius: the colony's edge (the 90th-percentile distance of its buildings from the centre, so a
    /// stray far-off building doesn't stretch it) plus <see cref="Margin"/>.</summary>
    public static float Radius(Cell centre, IReadOnlyCollection<Cell> buildings)
    {
        if (buildings.Count == 0)
        {
            return MinRadius;
        }

        var d = buildings.Select(b => BattleView.Dist(centre, b)).OrderBy(x => x).ToList();
        var edge = d[Math.Min(d.Count - 1, (int)(d.Count * 0.9f))];
        return Math.Max(MinRadius, edge + Margin);
    }

    /// <summary>The ring's points, clockwise from east, kept inside the map.</summary>
    public static IReadOnlyList<Cell> Ring(Cell centre, float radius, int width, int height)
    {
        var points = new List<Cell>(Points);
        for (var i = 0; i < Points; i++)
        {
            var angle = -2 * Math.PI * i / Points;
            var x = (int)Math.Round(centre.X + (radius * Math.Cos(angle)));
            var z = (int)Math.Round(centre.Z + (radius * Math.Sin(angle)));
            points.Add(new Cell(Math.Clamp(x, EdgeGap, width - 1 - EdgeGap), Math.Clamp(z, EdgeGap, height - 1 - EdgeGap)));
        }

        return points;
    }

    /// <summary>The ring point nearest <paramref name="entry"/>: where every scout starts.</summary>
    public static int Nearest(IReadOnlyList<Cell> ring, Cell entry)
    {
        var best = 0;
        for (var i = 1; i < ring.Count; i++)
        {
            if (BattleView.Dist(ring[i], entry) < BattleView.Dist(ring[best], entry))
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>Which ring point scout number <paramref name="scout"/> heads for, <paramref name="ticks"/> into the probe.</summary>
    public static int Leg(int scout, int ticks, int start, int points = Points)
    {
        var dir = scout % 2 == 0 ? 1 : -1;
        var step = Math.Max(0, ticks) / LegTicks;
        return (((start + (dir * step)) % points) + points) % points;
    }
}
