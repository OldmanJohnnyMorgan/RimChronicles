using RimChronicles.Core.Crisis.Pieces;
using RimChronicles.Core.Crisis.Sites;
using RimChronicles.Tests.TestSupport;
using Xunit.Abstractions;
using Power = RimChronicles.Core.Powers.Power;

namespace RimChronicles.Tests.Core;

/// <summary>Every site as a small Citadel (playtest 2026-12-05): a compound and a keep, the objective in the keep.</summary>
public class SiteRingTests(ITestOutputHelper output)
{
    public static TheoryData<string, string> Sites
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var power in new[] { Power.Empire.Id, Power.Choir.Id })
            {
                foreach (var a in SiteXml.Load(power))
                {
                    data.Add(power, a.Name);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void FiftySeeds_AtEveryBudget_EachSitePlansBothRingsCleanly(string power, string name)
    {
        var a = SiteXml.Get(name, power);
        var pieces = PieceXml.For(power);
        var failures = new List<string>();
        foreach (var points in new[] { a.MinBudget, (a.MinBudget + a.MaxBudget) / 2, a.MaxBudget })
        {
            for (long id = 1; id <= 50; id++)
            {
                var plan = SiteRings.Plan(a, pieces, points, id, out _);
                var problems = SiteRings.Problems(plan);
                if (plan.Fallback || problems.Count > 0)
                {
                    failures.Add($"{points} #{id}{(plan.Fallback ? " fallback" : "")}: {string.Join("; ", problems)}");
                }
            }
        }

        output.WriteLine(string.Join("\n", failures.Take(10)));
        Assert.True(failures.Count == 0, $"{failures.Count}/150 failed: {string.Join(" | ", failures.Take(5))}");
    }

    [Theory]
    [MemberData(nameof(Sites))]
    public void TheObjectiveIsInTheKeep_TheShieldInTheCompound_AndTheBudgetSplits(string power, string name)
    {
        var a = SiteXml.Get(name, power);
        var plan = SiteRings.Plan(a, PieceXml.For(power), a.MaxBudget, 7, out _);
        Assert.True(plan.Objective!.Has(a.ObjectiveTag));
        Assert.Contains(plan.Keep.Plan.Pieces, p => p.Has(SiteTags.Barracks));
        Assert.DoesNotContain(plan.Keep.Plan.Pieces, p => p.Has(SiteRings.ShieldTag));
        Assert.Equal(a.Capability is { Length: > 0 } || a.NeedsHolding, plan.Shielded);
        Assert.Equal(plan.Shielded, plan.Shields.Any());
        Assert.InRange(plan.Width, SiteRings.MinOuter, SiteRings.MaxOuter);
        Assert.Equal(a.MaxBudget * SiteRings.KeepShare, plan.Keep.Plan.Budget, 0.01f);
        Assert.Equal(a.MaxBudget * (1 - SiteRings.KeepShare), plan.Outer.Plan.Budget, 0.01f);
        Assert.True(plan.Keep.Plan.DefenderPoints > 0 && plan.Outer.Plan.DefenderPoints > 0, "each ring gets a garrison");
    }

    [Fact]
    public void OnlyTheSitesThatKnockSomethingOut_OrHoldATown_AreShielded()
    {
        var all = SiteXml.Load(Power.Empire.Id).Concat(SiteXml.Load(Power.Choir.Id)).ToList();
        Assert.Equal(["ClusterOutpost", "ForwardOutpost"], all.Where(a => !SiteRings.IsShielded(a)).Select(a => a.Name).Order().ToArray());
    }

    /// <summary>Playtest 2026-12-05: "they don't have floor, living room or kitchen, and need supplies (loot)".</summary>
    [Theory]
    [MemberData(nameof(Sites))]
    public void EverySite_HasAMessHallAndKitchen_AndItsStoresInTheKeep(string power, string name)
    {
        var a = SiteXml.Get(name, power);
        var plan = SiteRings.Plan(a, PieceXml.For(power), a.MinBudget, 3, out _);
        Assert.Contains(plan.Outer.Plan.Pieces, p => p.Has(SiteLoot.MessHall));
        Assert.Contains(plan.Outer.Plan.Pieces, p => p.Has(SiteLoot.Kitchen));
        Assert.Contains(plan.Keep.Plan.Pieces, p => p.Has(SiteLoot.Storeroom));
    }

    [Fact]
    public void Loot_FitsEachPower_AndGrowsWithTheSite()
    {
        foreach (var power in new[] { Power.Empire.Id, Power.Choir.Id })
        {
            Assert.NotEmpty(SiteLoot.For(power, SiteLoot.Storeroom));
            Assert.NotEmpty(SiteLoot.For(power, SiteLoot.Kitchen));
            Assert.Contains(SiteLoot.For(power, SiteLoot.Armory), i => i.Weapon && i.Min >= 1);
            Assert.Empty(SiteLoot.For(power, SiteLoot.MessHall));
        }

        Assert.Contains(SiteLoot.For(Power.Empire.Id, SiteLoot.Storeroom), i => i.Def == "Silver");
        Assert.Contains(SiteLoot.For(Power.Choir.Id, SiteLoot.Storeroom), i => i.Def == "SubcoreBasic"); // mechanitors' stores
        var silver = new LootItem("Silver", 150, 400);
        Assert.Equal(75, SiteLoot.Count(silver, SiteLoot.Scale(500), 0));
        Assert.Equal(800, SiteLoot.Count(silver, SiteLoot.Scale(9000), 0.999));
        Assert.Equal(1, SiteLoot.Count(new LootItem("Gun_ChargeRifle", 1, 1, true), SiteLoot.Scale(9000), 0.5)); // a gun isn't scaled
    }

    /// <summary>Playtest 2026-12-05: "can we put walk ways between the buildings?"</summary>
    [Theory]
    [MemberData(nameof(Sites))]
    public void Walkways_JoinEveryRoomDoor_AndTheKeepGate_ToAGate_OverOpenGround(string power, string name)
    {
        var a = SiteXml.Get(name, power);
        for (long id = 1; id <= 10; id++)
        {
            var plan = SiteRings.Plan(a, PieceXml.For(power), (a.MinBudget + a.MaxBudget) / 2, id, out _);
            var walk = SiteRings.Walkways(plan).ToHashSet();
            var grid = plan.Combined();
            Assert.All(walk, c => Assert.Equal(CellKind.Empty, grid[c]));

            // From the compound's gates, over walkway cells (and through doors and gates), every room door is reached.
            var gates = plan.Outer.Plan.Gates.Select(plan.Outer.ToMap).Concat(plan.Keep.Plan.Gates.Select(plan.Keep.ToMap)).ToHashSet();
            var reached = grid.Flood(plan.Outer.Plan.Gates.Select(plan.Outer.ToMap), c => walk.Contains(c) || gates.Contains(c));
            var doors = plan.Rings.SelectMany(r => r.Plan.Pieces.Where(p => p.Has("Room")).SelectMany(p => p.Cells().Select(r.ToMap)))
                .Where(c => grid[c] == CellKind.Door).ToList();
            Assert.NotEmpty(doors);
            Assert.All(doors, d => Assert.True(CellGrid.Neighbours.Any(n => grid.InBounds(new Cell(d.X + n.X, d.Z + n.Z)) && reached[d.X + n.X, d.Z + n.Z]),
                $"seed {id}: the door at {d} has no walkway"));
        }
    }

    /// <summary>Playtest 2026-12-05: "turrets on the outside of the base, on all 4 corners, a mix of sandbags and turrets".</summary>
    [Theory]
    [MemberData(nameof(Sites))]
    public void CornerNests_SitOutsideEachCorner_WithTheirSandbagsFacingOut(string power, string name)
    {
        var a = SiteXml.Get(name, power);
        var plan = SiteRings.Plan(a, PieceXml.For(power), a.MinBudget, 4, out _);
        var r = plan.Outer.Plan.Ring;
        var nests = SiteRings.CornerNests(plan);
        Assert.Equal(4, nests.Count);
        Assert.Equal(4, nests.Select(n => n.Rotation).Distinct().Count());
        foreach (var (min, rotation) in nests)
        {
            var box = new Rect(min.X, min.Z, SiteRings.CornerNestSize, SiteRings.CornerNestSize);
            var outsideX = box.X + box.W <= r.X - 1 || box.X >= r.X + r.W + 1;
            var outsideZ = box.Z + box.H <= r.Z - 1 || box.Z >= r.Z + r.H + 1;
            Assert.True(outsideX && outsideZ, $"{name}: the nest at {min} isn't off a corner");

            // The piece's sandbags are drawn north and east; turned, they face away from the compound.
            var faces = new[] { PieceRotation.Turn(Side.North, rotation), PieceRotation.Turn(Side.East, rotation) };
            var east = box.X > r.X;
            var north = box.Z > r.Z;
            Assert.Contains(east ? Side.East : Side.West, faces);
            Assert.Contains(north ? Side.North : Side.South, faces);
        }

        Assert.Contains(PieceXml.For(power), p => p.Meta.Tags.Contains("CornerNest"));
    }
}
