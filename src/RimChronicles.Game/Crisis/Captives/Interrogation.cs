using RimChronicles.Core.Crisis.Captives;
using RimWorld;
using Verse;
using Verse.AI;

namespace RimChronicles.Game.Crisis.Captives;

[DefOf]
public static class CaptiveDefs
{
    [MayRequireAnyOf("Ludeon.RimWorld.Royalty,Ludeon.RimWorld.Biotech")]
    public static PrisonerInteractionModeDef RimChronicles_Interrogate = null!;

    [MayRequireAnyOf("Ludeon.RimWorld.Royalty,Ludeon.RimWorld.Biotech")]
    public static JobDef RimChronicles_InterrogateJob = null!;

    [MayRequireAnyOf("Ludeon.RimWorld.Royalty,Ludeon.RimWorld.Biotech")]
    public static InteractionDef RimChronicles_InterrogateInteraction = null!;

    static CaptiveDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(CaptiveDefs));
}

/// <summary>
/// A warden interrogates a prisoner set to "interrogate for intel" (crisis C10, modelled on vanilla's identity
/// interrogation; an exclusive mode like recruit or convert since the playtest of 2026-12-05): when the prisoner is due
/// a warden visit, as for converting. Prisoners who know nothing, have told all they know, or are too badly hurt to
/// question are skipped with the reason (tech spec R21).
/// </summary>
public sealed class WorkGiver_RcInterrogate : WorkGiver_Warden
{
    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!ShouldTakeCareOfPrisoner(pawn, t, forced) || t is not Pawn prisoner || !prisoner.guest.IsInteractionEnabled(CaptiveDefs.RimChronicles_Interrogate))
        {
            return false;
        }

        if (CaptiveRules.NothingToTell(CaptiveOps.RankOf(prisoner), CaptiveOps.StateFor(CaptiveOps.PowerOf(prisoner))?.Captive(prisoner.ThingID)) is { } why)
        {
            JobFailReason.Is($"{prisoner.LabelShort} {why}");
            return false;
        }

        if (CaptiveRules.Broken(prisoner.guest.resistance, prisoner.guest.will)
            && CaptiveOps.UsefulIntel(CaptiveOps.PowerOf(prisoner) ?? Core.Powers.Power.Empire.Id).Count == 0)
        {
            JobFailReason.Is($"{prisoner.LabelShort} is broken, but knows nothing of use right now");
            return false;
        }

        if (prisoner.health.summaryHealth.SummaryHealthPercent < CaptiveRules.QuestionMinHealth)
        {
            JobFailReason.Is($"{prisoner.LabelShort} is too badly hurt to question");
            return false;
        }

        if (prisoner.InMentalState)
        {
            JobFailReason.Is("PawnIsInMentalState".Translate(prisoner));
            return false;
        }

        if (!prisoner.guest.ScheduledForInteraction)
        {
            JobFailReason.Is("PrisonerInteractedTooRecently".Translate());
            return false;
        }

        return base.HasJobOnThing(pawn, t, forced);
    }

    public override Job? JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (!ShouldTakeCareOfPrisoner(pawn, t, forced) || t is not Pawn prisoner)
        {
            return null;
        }

        return prisoner.guest.IsInteractionEnabled(CaptiveDefs.RimChronicles_Interrogate) && prisoner.guest.ScheduledForInteraction && prisoner.guest.IsPrisoner
            && (!prisoner.Downed || prisoner.InBed()) && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Talking) && pawn.CanReserve(t) && prisoner.Awake()
            ? JobMaker.MakeJob(CaptiveDefs.RimChronicles_InterrogateJob, t)
            : null;
    }
}

/// <summary>As vanilla's <c>JobDriver_InterrogatePrisoner</c>: one session, then the prisoner's visit is used up.</summary>
public sealed class JobDriver_RcInterrogate : JobDriver
{
    private Pawn Prisoner => (Pawn)job.targetA.Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        this.FailOnMentalState(TargetIndex.A);
        this.FailOnNotAwake(TargetIndex.A);
        this.FailOn(() => !Prisoner.IsPrisonerOfColony || !Prisoner.guest.PrisonerIsSecure);
        yield return Toils_Interpersonal.GotoPrisoner(pawn, Prisoner, CaptiveDefs.RimChronicles_Interrogate);
        yield return Toils_Interpersonal.WaitToBeAbleToInteract(pawn);
        yield return Toils_Interpersonal.GotoInteractablePosition(TargetIndex.A);
        var talk = ToilMaker.MakeToil("RimChronicles_Interrogate");
        talk.initAction = () =>
        {
            if (!pawn.interactions.TryInteractWith(Prisoner, CaptiveDefs.RimChronicles_InterrogateInteraction))
            {
                pawn.jobs.curDriver.ReadyForNextToil();
            }
        };
        talk.socialMode = RandomSocialMode.Off;
        talk.defaultCompleteMode = ToilCompleteMode.Delay;
        talk.defaultDuration = 700;
        talk.activeSkill = () => SkillDefOf.Social;
        yield return talk;
        yield return Toils_Interpersonal.SetLastInteractTime(TargetIndex.A);
    }
}

/// <summary>One session (Core's <see cref="CaptiveRules.Session"/>): the warden's fists leave a few bruises, it wears down
/// resistance and will, and with luck the captive gives up one of their power's intel items.</summary>
public sealed class InteractionWorker_RcInterrogate : InteractionWorker
{
    public override void Interacted(Pawn initiator, Pawn recipient, List<RulePackDef> extraSentencePacks, out string? letterText, out string? letterLabel,
        out LetterDef? letterDef, out LookTargets? lookTargets)
    {
        letterText = null;
        letterLabel = null;
        letterDef = null;
        lookTargets = null;
        if (CaptiveOps.Record(recipient) is not { } record)
        {
            return;
        }

        var rank = record.Rank;
        var power = CaptiveOps.PowerOf(recipient) ?? Core.Powers.Power.Empire.Id;
        Beat(initiator, recipient);
        if (recipient.guest is not { } guest)
        {
            return;
        }

        var result = CaptiveRules.Session(rank, record, CaptiveOps.UsefulIntel(power), initiator.GetStatValue(StatDefOf.SocialImpact), Rand.Value, Rand.Value,
            guest.resistance, guest.will, initiator.GetStatValue(StatDefOf.NegotiationAbility));
        guest.resistance = Math.Max(0, guest.resistance - result.ResistanceLoss);
        guest.will = Math.Max(0, guest.will - result.WillLoss);

        if (CaptiveRules.Broken(guest.resistance, guest.will) && (result.ResistanceLoss > 0 || result.WillLoss > 0))
        {
            Messages.Message($"{recipient.LabelShort} is broken: no resistance or will left. From now on, the questioning can make them talk.",
                recipient, MessageTypeDefOf.PositiveEvent);
        }

        if (result.Intel is { } intel)
        {
            CaptiveOps.Learn(intel, $"{initiator.LabelShort} got {recipient.LabelShort}, {CaptiveOps.Who(power, rank)}, to talk.", new LookTargets(recipient));
        }
    }

    /// <summary>A few blows with the fists: blunt bruises on the body and limbs, never the brain, eyes, ears or nose, and
    /// none once the captive is below <see cref="CaptiveRules.QuestionMinHealth"/>.</summary>
    private static void Beat(Pawn warden, Pawn captive)
    {
        if (captive.Dead || captive.health.summaryHealth.SummaryHealthPercent < CaptiveRules.QuestionMinHealth)
        {
            return;
        }

        var parts = captive.health.hediffSet.GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Outside)
            .Where(p => p.def.tags is not { } tags || !tags.Any(t => t == BodyPartTagDefOf.ConsciousnessSource || t == BodyPartTagDefOf.SightSource
                || t == BodyPartTagDefOf.HearingSource || t == BodyPartTagDefOf.BreathingSource))
            .ToList();
        for (var i = CaptiveRules.Blows(Rand.Value); i > 0 && parts.Count > 0 && !captive.Dead; i--)
        {
            captive.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(CaptiveRules.BlowMin, CaptiveRules.BlowMax), instigator: warden,
                hitPart: parts.RandomElement(), instigatorGuilty: false, spawnFilth: false));
        }
    }
}

/// <summary>Reading an Imperial dispatch from a site's records room gives one intel item, of any kind.</summary>
public sealed class CompUseEffect_ReadRecords : CompUseEffect
{
    public override void DoEffect(Pawn usedBy)
    {
        base.DoEffect(usedBy);
        var all = IntelDef.For(Core.Powers.Power.Empire.Id).Where(i => i.Effect != IntelEffect.CitadelPlans || Rand.Chance(0.25f)).ToList();
        if (CaptiveRules.WeightedPick(all, Rand.Value) is { } intel)
        {
            CaptiveOps.Learn(intel, $"{usedBy.LabelShort} read an Imperial dispatch.", new LookTargets(usedBy));
        }
    }
}
