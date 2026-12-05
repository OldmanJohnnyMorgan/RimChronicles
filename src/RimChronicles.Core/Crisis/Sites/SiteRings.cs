using RimChronicles.Core.Crisis.Pieces;

namespace RimChronicles.Core.Crisis.Sites;

/// <summary>
/// A site as a small Citadel (playtest 2026-12-05): two nested rings, each planned by <see cref="SitePlanner"/> as the
/// Citadel's are. The outer compound holds the yard's pieces (power, emplacements, barracks and, on a shielded site,
/// the shield piece); the keep in the hole it leaves holds the objective room and a barracks. Ring 0 is the compound,
/// ring 1 the keep, laid on a grid of the compound's size.
/// </summary>
public sealed class RingedSitePlan
{
    public required SiteArchetype Archetype { get; init; }
    public required IReadOnlyList<CitadelRing> Rings { get; init; }

    /// <summary>Whether the keep's objective is shielded while the compound's shield piece stands.</summary>
    public required bool Shielded { get; init; }

    public CitadelRing Outer => Rings[0];
    public CitadelRing Keep => Rings[1];

    public int Width => Outer.Plan.Grid.Width;
    public int Height => Outer.Plan.Grid.Height;

    /// <summary>The objective room, in the keep.</summary>
    public SitePlacement? Objective => Keep.Plan.Objective;

    /// <summary>The compound's shield pieces: while one stands, the keep's objective is shielded.</summary>
    public IEnumerable<SitePlacement> Shields => Outer.Plan.Pieces.Where(p => p.Has(SiteRings.ShieldTag));

    public bool Fallback => Rings.Any(r => r.Plan.Fallback);

    public float DefenderPoints => Rings.Sum(r => r.Plan.DefenderPoints);

    public int Gates => Outer.Plan.Gates.Count;

    public Side Entry => Outer.Plan.Entry;

    /// <summary>Both rings as one grid: each ring's cells where its plan has them (not the hole the compound leaves).</summary>
    public CellGrid Combined()
    {
        var grid = new CellGrid(Width, Height);
        foreach (var ring in Rings)
        {
            var g = ring.Plan.Grid;
            for (var x = 0; x < g.Width; x++)
            {
                for (var z = 0; z < g.Height; z++)
                {
                    var c = new Cell(x, z);
                    var at = ring.ToMap(c);
                    if (!g.IsReserved(c) && grid.InBounds(at))
                    {
                        grid[at] = g[c];
                        if (g.Conduit(c))
                        {
                            grid.SetConduit(at);
                        }
                    }
                }
            }
        }

        return grid;
    }
}

/// <summary>
/// Splits a site archetype into its two rings and plans them (playtest 2026-12-05: "a smaller version of how the
/// Citadel works for all location quests"). A site with a capability (relay, uplink, resonator, spire) or a holding's
/// garrison is shielded: its compound must hold a shield piece. The keep gets <see cref="KeepShare"/> of the budget.
/// </summary>
public static class SiteRings
{
    /// <summary>The keep's side: room for the objective room, a barracks and a power yard.</summary>
    public const int KeepSize = 32;

    /// <summary>The compound is the archetype's size grown by this, and at least <see cref="MinOuter"/>.</summary>
    public const int OuterGrowth = 20;

    public const int MinOuter = 64;

    public const int MaxOuter = 84;

    public const float KeepShare = 0.4f;

    /// <summary>The shield piece's tag: the Empire's shield relay, the Choir's shield resonator.</summary>
    public const string ShieldTag = "Shield";

    public static bool IsShielded(SiteArchetype a) => a.Capability is { Length: > 0 } || a.NeedsHolding;

    public static int OuterSize(int archetypeSize) => Math.Clamp(archetypeSize + OuterGrowth, MinOuter, MaxOuter);

    /// <summary>The compound: the archetype's gates, optional pieces and defenses; its required pieces but the barracks
    /// (its deepest piece is one), a mess hall and a kitchen, plus the shield piece on a shielded site.</summary>
    public static SiteArchetype Outer(SiteArchetype a, float budget)
    {
        var required = a.Required.Where(r => r.Tag != SiteTags.Barracks).ToList();
        required.Add(new PieceRequest(SiteLoot.MessHall)); // where the garrison eats and rests (playtest 2026-12-05)
        required.Add(new PieceRequest(SiteLoot.Kitchen));
        if (IsShielded(a))
        {
            required.Add(new PieceRequest(ShieldTag));
        }

        var share = budget * (1 - KeepShare);
        return a with
        {
            Name = a.Name + "Compound", Width = OuterSize(a.Width), Height = OuterSize(a.Height), ObjectiveTag = SiteTags.Barracks,
            Required = required, MinBudget = share, MaxBudget = share,
        };
    }

    /// <summary>The keep: the objective room, a barracks and the storeroom, with a power yard when the objective room
    /// needs power (a ring's conduits don't cross into another).</summary>
    public static SiteArchetype Keep(SiteArchetype a, float budget, IReadOnlyList<PieceSource> pieces)
    {
        var required = new List<PieceRequest> { new(SiteTags.Barracks), new(SiteLoot.Storeroom) }; // the stores, behind the keep's walls
        if (pieces.Any(p => p.Meta.Tags.Contains(a.ObjectiveTag) && p.Meta.NeedsPower))
        {
            required.Add(new PieceRequest(SiteTags.Power));
        }

        var share = budget * KeepShare;
        return a with
        {
            Name = a.Name + "Keep", Width = KeepSize, Height = KeepSize, Required = required, Optional = [], Gates = 1,
            MinBudget = share, MaxBudget = share, PieceShare = 0.1f, OptionalChance = 0,
        };
    }

    /// <summary>Plans both rings for a site made with <paramref name="points"/>: the compound around a hole, the keep in
    /// it. Each ring tries its seeds and falls back on its own.</summary>
    public static RingedSitePlan Plan(SiteArchetype a, IReadOnlyList<PieceSource> pieces, float points, long siteId, out int attempts)
    {
        var budget = a.Budget(points);
        var outerArchetype = Outer(a, budget);
        var keepArchetype = Keep(a, budget, pieces);
        var keepAt = new Cell((outerArchetype.Width - KeepSize) / 2, (outerArchetype.Height - KeepSize) / 2);
        var hole = new Rect(keepAt.X, keepAt.Z, KeepSize, KeepSize);
        var outer = SitePlanner.PlanValid(outerArchetype, pieces, 0, siteId, out var outerAttempts, hole);
        var keep = SitePlanner.PlanValid(keepArchetype, pieces, 0, siteId, out var keepAttempts);
        attempts = Math.Max(outerAttempts, keepAttempts);
        return new RingedSitePlan
        {
            Archetype = a,
            Rings = [new CitadelRing(0, "compound", outer, new Cell(0, 0)), new CitadelRing(1, "keep", keep, keepAt)],
            Shielded = IsShielded(a),
        };
    }

    /// <summary>
    /// Walkways (playtest 2026-12-05: "can we put walk ways between the buildings?"): paths over open ground from the
    /// compound's gates to every piece's door and to the keep's gate, then inside the keep from its gate to its rooms,
    /// each joining the nearest path already laid, widened to three where the ground is free. Cells on the compound's
    /// grid; never on a wall, a building or inside a piece.
    /// </summary>
    public static IReadOnlyList<Cell> Walkways(RingedSitePlan plan)
    {
        var grid = plan.Combined();
        var taken = new HashSet<Cell>();
        var doors = new List<Cell>();
        foreach (var ring in plan.Rings)
        {
            foreach (var piece in ring.Plan.Pieces)
            {
                foreach (var c in piece.Cells())
                {
                    var at = ring.ToMap(c);
                    taken.Add(at);
                    if (grid.InBounds(at) && grid[at] == CellKind.Door && piece.Has("Room"))
                    {
                        doors.Add(at);
                    }
                }
            }
        }

        bool Open(Cell c) => grid.InBounds(c) && grid[c] == CellKind.Empty && !taken.Contains(c);
        var path = new HashSet<Cell>(plan.Outer.Plan.Gates.Select(plan.Outer.ToMap));
        var targets = plan.Keep.Plan.Gates.Select(plan.Keep.ToMap).Concat(doors).Distinct().ToList();
        while (targets.Count > 0)
        {
            // The target nearest the paths so far, joined by the shortest way over open ground.
            var best = (Target: (Cell?)null, Route: (List<Cell>?)null);
            foreach (var target in targets)
            {
                if (Route(grid, target, path, Open) is { } route && (best.Route is null || route.Count < best.Route.Count))
                {
                    best = (target, route);
                }
            }

            if (best.Target is not { } reached)
            {
                break; // the rest can't be reached over open ground (the validators would have said)
            }

            targets.Remove(reached);
            path.UnionWith(best.Route!);
        }

        var wide = new HashSet<Cell>(path.Where(Open));
        foreach (var c in path.ToList())
        {
            foreach (var d in CellGrid.Neighbours)
            {
                var n = new Cell(c.X + d.X, c.Z + d.Z);
                if (Open(n))
                {
                    wide.Add(n);
                }
            }
        }

        return wide.OrderBy(c => c.X).ThenBy(c => c.Z).ToList();
    }

    /// <summary>The shortest way from <paramref name="from"/> to a cell of <paramref name="network"/> over open cells
    /// (the ends may be doors or gates), or null.</summary>
    private static List<Cell>? Route(CellGrid grid, Cell from, HashSet<Cell> network, Func<Cell, bool> open)
    {
        var back = new Dictionary<Cell, Cell> { [from] = from };
        var queue = new Queue<Cell>([from]);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            foreach (var d in CellGrid.Neighbours)
            {
                var n = new Cell(c.X + d.X, c.Z + d.Z);
                if (back.ContainsKey(n) || !grid.InBounds(n))
                {
                    continue;
                }

                if (network.Contains(n))
                {
                    var route = new List<Cell> { n };
                    for (var at = c; at != from; at = back[at])
                    {
                        route.Add(at);
                    }

                    route.Add(from);
                    return route;
                }

                if (open(n))
                {
                    back[n] = c;
                    queue.Enqueue(n);
                }
            }
        }

        return null;
    }

    /// <summary>A corner nest's side (playtest 2026-12-05: "turrets on the outside of the base, on all 4 corners").</summary>
    public const int CornerNestSize = 5;

    /// <summary>Open ground between a corner nest and the compound's wall.</summary>
    public const int CornerNestGap = 2;

    /// <summary>
    /// The four corner nests, outside the compound's wall, diagonal from its corners: each nest's south-west cell on the
    /// compound's grid (outside it, so it can be negative) and its turn. The piece is drawn for the north-east corner
    /// (sandbags north and east), so turning it a quarter clockwise serves the south-east, and so on round.
    /// </summary>
    public static IReadOnlyList<(Cell Min, Side Rotation)> CornerNests(RingedSitePlan plan)
    {
        var r = plan.Outer.Plan.Ring;
        int west = r.X - CornerNestGap - CornerNestSize, south = r.Z - CornerNestGap - CornerNestSize;
        int east = r.X + r.W + CornerNestGap, north = r.Z + r.H + CornerNestGap;
        return
        [
            (new Cell(east, north), Side.North),
            (new Cell(east, south), Side.East),
            (new Cell(west, south), Side.South),
            (new Cell(west, north), Side.West),
        ];
    }

    /// <summary>Each ring's validators, then over both: the keep sits in the compound's hole, the objective room is
    /// reachable from the map edge through both rings' gates, and a shielded site has its shield piece, reachable too
    /// (fairness rule 8).</summary>
    public static IReadOnlyList<string> Problems(RingedSitePlan plan)
    {
        var problems = plan.Rings.SelectMany(r => SiteValidator.Problems(r.Plan).Select(p => $"{r.Name}: {p}")).ToList();
        var hole = plan.Outer.Plan.Hole;
        if (hole is not { } h || h.X != plan.Keep.At.X || h.Z != plan.Keep.At.Z || h.W != plan.Keep.Plan.Grid.Width || h.H != plan.Keep.Plan.Grid.Height)
        {
            problems.Add("the keep doesn't sit in the hole the compound leaves");
        }

        var grid = plan.Combined();
        var reached = grid.Flood(grid.Border(), c => grid[c] != CellKind.Wall);
        bool Reached(CitadelRing ring, SitePlacement piece) =>
            piece.Cells().Select(ring.ToMap).Any(c => grid[c] != CellKind.Wall && reached[c.X, c.Z]);

        if (plan.Objective is not { } objective || !objective.Has(plan.Archetype.ObjectiveTag))
        {
            problems.Add($"the keep has no objective room ({plan.Archetype.ObjectiveTag})");
        }
        else if (!Reached(plan.Keep, objective))
        {
            problems.Add("the objective room can't be reached from the map edge");
        }

        if (plan.Shielded && !plan.Shields.Any())
        {
            problems.Add("a shielded site has no shield piece");
        }

        foreach (var shield in plan.Shields.Where(s => !Reached(plan.Outer, s)))
        {
            problems.Add($"the shield piece at {shield.Min} can't be reached from the map edge");
        }

        return problems;
    }
}
