namespace RimChronicles.Core.Crisis.Sites;

/// <summary>One kind of loot: a thing def and how many (before the site's scale; a weapon is never scaled).</summary>
public sealed record LootItem(string Def, int Min, int Max, bool Weapon = false);

/// <summary>
/// What a site's rooms hold (playtest 2026-12-05: "need supplies (loot) that makes sense"): the storeroom a power's
/// stores, the kitchen its food, the armory its spare guns. A bigger site holds more (<see cref="Scale"/>). Defs the
/// game doesn't have are skipped there.
/// </summary>
public static class SiteLoot
{
    public const string Storeroom = "Storeroom";
    public const string Kitchen = "Kitchen";
    public const string MessHall = "MessHall";
    public const string Armory = "Armory";

    private static readonly IReadOnlyList<LootItem> EmpireStores =
    [
        new("Silver", 150, 400), new("Gold", 10, 30), new("MedicineIndustrial", 4, 10), new("ComponentIndustrial", 4, 8),
        new("Plasteel", 20, 50), new("MealSurvivalPack", 6, 12),
    ];

    private static readonly IReadOnlyList<LootItem> ChoirStores =
    [
        new("Steel", 80, 200), new("Plasteel", 30, 80), new("ComponentIndustrial", 5, 10), new("ComponentSpacer", 1, 2),
        new("Chemfuel", 40, 100), new("MedicineIndustrial", 3, 8), new("SubcoreBasic", 1, 2),
    ];

    private static readonly IReadOnlyList<LootItem> EmpireKitchen = [new("MealSimple", 6, 15), new("RawRice", 30, 60)];

    private static readonly IReadOnlyList<LootItem> ChoirKitchen = [new("MealSimple", 6, 15), new("RawPotatoes", 30, 60)];

    private static readonly IReadOnlyList<LootItem> EmpireArms =
        [new("Gun_ChargeRifle", 1, 1, true), new("Gun_AssaultRifle", 0, 1, true), new("Gun_Revolver", 0, 1, true)];

    private static readonly IReadOnlyList<LootItem> ChoirArms =
        [new("Gun_HeavySMG", 1, 1, true), new("Gun_ChargeRifle", 0, 1, true), new("Gun_ChainShotgun", 0, 1, true)];

    /// <summary>The loot a room tagged <paramref name="room"/> holds on <paramref name="power"/>'s site; empty for other rooms.</summary>
    public static IReadOnlyList<LootItem> For(string power, string room)
    {
        var choir = power == Powers.Power.Choir.Id;
        return room switch
        {
            Storeroom => choir ? ChoirStores : EmpireStores,
            Kitchen => choir ? ChoirKitchen : EmpireKitchen,
            Armory => choir ? ChoirArms : EmpireArms,
            _ => [],
        };
    }

    /// <summary>How much a site of <paramref name="budget"/> holds against a middling one.</summary>
    public static float Scale(float budget) => Math.Clamp(budget / 2500f, 0.5f, 2f);

    /// <summary>How many of <paramref name="item"/> with <paramref name="roll"/> in [0, 1).</summary>
    public static int Count(LootItem item, float scale, double roll)
    {
        var n = item.Min + (int)Math.Floor(Math.Clamp(roll, 0, 0.999999) * (item.Max - item.Min + 1));
        return item.Weapon ? n : (int)Math.Round(n * scale);
    }
}
