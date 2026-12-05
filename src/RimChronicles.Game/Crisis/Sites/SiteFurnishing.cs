using RimChronicles.Core.Crisis.Sites;
using RimWorld;
using Verse;

namespace RimChronicles.Game.Crisis.Sites;

/// <summary>
/// Finishes a stamped site (playtest 2026-12-05: "they don't have floor ... and need supplies (loot) that makes sense"):
/// floors in every room, and in the keep's yard; and the loot Core's <see cref="SiteLoot"/> gives each storeroom,
/// kitchen and armory, on its shelves. Main thread only.
/// </summary>
public static class SiteFurnishing
{
    /// <summary>Lays the power's room floor under every room piece, and with <paramref name="yard"/> the yard floor over
    /// the rest of the ring's inside.</summary>
    public static void Floors(Map map, SitePlan plan, IntVec3 origin, string power, bool yard)
    {
        var choir = power == Core.Powers.Power.Choir.Id;
        var room = Terrain(choir ? "SterileTile" : "TileGranite");
        var ground = Terrain(choir ? "MetalTile" : "FlagstoneGranite");
        var rooms = new HashSet<IntVec3>();
        foreach (var placement in plan.Pieces.Where(p => p.Has("Room")))
        {
            foreach (var cell in placement.Cells().Select(c => SiteStamper.At(origin, c)).Where(c => c.InBounds(map)))
            {
                rooms.Add(cell);
                if (room is not null)
                {
                    map.terrainGrid.SetTerrain(cell, room);
                }
            }
        }

        if (!yard || ground is null)
        {
            return;
        }

        foreach (var c in plan.Ring.Inset(1).Cells())
        {
            var cell = SiteStamper.At(origin, c);
            if (cell.InBounds(map) && !rooms.Contains(cell) && !plan.Grid.IsReserved(c))
            {
                map.terrainGrid.SetTerrain(cell, ground);
            }
        }
    }

    /// <summary>Paves Core's walkways (<see cref="SiteRings.Walkways"/>): from the gates to every door.</summary>
    public static void Walkways(Map map, RingedSitePlan plan, IntVec3 origin)
    {
        if (Terrain(plan.Archetype.Power == Core.Powers.Power.Choir.Id ? "Concrete" : "PavedTile") is not { } path)
        {
            return;
        }

        foreach (var cell in SiteRings.Walkways(plan).Select(c => SiteStamper.At(origin, c)).Where(c => c.InBounds(map)))
        {
            map.terrainGrid.SetTerrain(cell, path);
        }
    }

    /// <summary>Puts each loot room's things on its shelves (or its floor), scaled to <paramref name="budget"/>.</summary>
    public static int Loot(Map map, SitePlan plan, IntVec3 origin, string power, float budget)
    {
        var scale = SiteLoot.Scale(budget);
        var placed = 0;
        foreach (var placement in plan.Pieces)
        {
            var tag = new[] { SiteLoot.Storeroom, SiteLoot.Kitchen, SiteLoot.Armory }.FirstOrDefault(placement.Has);
            if (tag is null)
            {
                continue;
            }

            var cells = placement.Cells().Select(c => SiteStamper.At(origin, c)).Where(c => c.InBounds(map)).ToList();
            var shelves = cells.Where(c => c.GetFirstBuilding(map) is Building_Storage).ToList();
            var floor = cells.Where(c => c.Standable(map) && c.GetEdifice(map) is null).ToList();
            var spots = shelves.Count > 0 ? shelves : floor;
            if (spots.Count == 0)
            {
                continue;
            }

            var i = 0;
            foreach (var item in SiteLoot.For(power, tag))
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(item.Def) is not { } def)
                {
                    continue; // a DLC's item the player doesn't have
                }

                var count = SiteLoot.Count(item, scale, Rand.Value);
                while (count > 0)
                {
                    var thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                    thing.stackCount = Math.Min(count, def.stackLimit);
                    count -= thing.stackCount;
                    if (GenPlace.TryPlaceThing(thing, spots[i++ % spots.Count], map, ThingPlaceMode.Near))
                    {
                        placed++;
                    }
                }
            }
        }

        return placed;
    }

    private static TerrainDef? Terrain(string name) =>
        DefDatabase<TerrainDef>.GetNamedSilentFail(name) ?? DefDatabase<TerrainDef>.GetNamedSilentFail("Concrete");
}
