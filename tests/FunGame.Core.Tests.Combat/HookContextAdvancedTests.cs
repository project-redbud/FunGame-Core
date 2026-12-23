using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Combat;

public class HookContextAdvancedTests
{
    [Fact]
    public void DamageContext_NestedDepth_TracksCalculationAndApplicationNesting()
    {
        Duel calcDuel = new();
        TestSkill calcPassive = new TestSkill(SkillType.Passive) { Name = "CalcProbe" }.Grant(calcDuel.Actor, calcDuel.Queue);
        NestedDepthProbeEffect calcProbe = new(calcPassive, calcDuel.Queue, triggerOnCalculation: true);
        calcProbe.AddToCharacter(calcDuel.Actor);

        calcDuel.Physical(100, triggerEffects: true);

        Assert.Equal([("calc", 0), ("after", 1)], calcProbe.Observations);
        Assert.Equal(0, calcProbe.Contexts[0].NestedDepth);
        Assert.Equal(1, calcProbe.Contexts[1].NestedDepth);

        Duel applyDuel = new();
        TestSkill applyPassive = new TestSkill(SkillType.Passive) { Name = "ApplyProbe" }.Grant(applyDuel.Actor, applyDuel.Queue);
        NestedDepthProbeEffect applyProbe = new(applyPassive, applyDuel.Queue, triggerOnCalculation: false);
        applyProbe.AddToCharacter(applyDuel.Actor);

        applyDuel.Deal(100, triggerEffects: true);

        Assert.Equal([("after", 0), ("after", 1)], applyProbe.Observations);
        Assert.Equal(0, applyProbe.Contexts[0].NestedDepth);
        Assert.Equal(1, applyProbe.Contexts[1].NestedDepth);
    }

    [Fact]
    public void DamageContext_NestedDepth_TypeConversionStaysInSameSettlement()
    {
        Duel duel = new();
        TestSkill convertSkill = new TestSkill(SkillType.Skill) { Name = "Convert" }.Grant(duel.Actor, duel.Queue);
        new DamageTypeOverrideEffect(convertSkill, DamageType.Magical, MagicType.Bright).AddToCharacter(duel.Actor);
        TestSkill probeSkill = new TestSkill(SkillType.Passive) { Name = "NestedOnCalc" }.Grant(duel.Actor, duel.Queue);
        NestedAfterConvertProbeEffect probe = new(probeSkill, duel.Queue);
        probe.AddToCharacter(duel.Actor);
        DamageCalculationOptions? options = null;
        int count = 0;

        duel.Queue.CalculatePhysicalDamage(duel.Actor, duel.Enemy, false, 100, out _, ref count, ref options);

        Assert.Equal([0, 1], probe.Depths);
        Assert.Equal(0, probe.OuterContext!.NestedDepth);
        Assert.Equal(1, probe.NestedContext!.NestedDepth);
    }

    [Fact]
    public void DamageContext_CarriesHitMetadataAndSettlementRecord()
    {
        Duel duel = new();
        TestSkill modifierSkill = new TestSkill(SkillType.Skill) { Name = "Modifiers" }.Grant(duel.Actor, duel.Queue);
        new FlatDamageBonusEffect(modifierSkill, 200).AddToCharacter(duel.Actor);
        new ActualDamageDeltaEffect(modifierSkill, -50).AddToCharacter(duel.Actor);
        TestSkill probeSkill = new TestSkill(SkillType.Passive) { Name = "RecordProbe" }.Grant(duel.Actor, duel.Queue);
        DamageRecordProbeEffect probe = new(probeSkill);
        probe.AddToCharacter(duel.Actor);
        DamageContext? eventCtx = null;
        duel.Queue.DamageToEnemyEvent += ctx => eventCtx = ctx;
        DamageCalculationOptions options = new(duel.Actor)
        {
            HitIndex = 1,
            HitCount = 3,
            TriggerEffects = true
        };

        duel.Queue.DamageToEnemy(duel.Actor, duel.Enemy, 100, false, DamageType.Physical, MagicType.None, DamageResult.Normal, options);

        DamageContext calculationCtx = Assert.IsType<DamageContext>(probe.CalculationStageCtx);
        Assert.Null(probe.CalculationRecord);
        Assert.Equal(1, calculationCtx.HitIndex);
        Assert.Equal(3, calculationCtx.HitCount);
        DamageContext applyCtx = Assert.IsType<DamageContext>(probe.ApplyStageCtx);
        Assert.Null(probe.ApplyRecord);
        Assert.Equal(1, applyCtx.HitIndex);
        Assert.Equal(3, applyCtx.HitCount);
        DamageContext afterCtx = Assert.IsType<DamageContext>(probe.AfterStageCtx);
        Assert.Same(calculationCtx, afterCtx);
        Assert.NotNull(afterCtx.Record);
        Assert.NotNull(probe.AfterRecord);
        DamageRecord record = afterCtx.Record!.Value;
        Assert.Equal(DamageType.Physical, record.DamageType);
        Assert.Equal(DamageResult.Normal, record.DamageResult);
        Assert.Equal(100d, record.ExpectedDamage, 3);
        Assert.Equal(50d, record.ActualDamage, 3);
        Assert.Equal(50d, record.FinalDamage, 3);
        Assert.Empty(record.BeforeDamageBonus);
        Assert.Contains(record.AfterDamageBonus.Values, value => Math.Abs(value + 50d) < 0.001);
        Assert.NotNull(eventCtx);
        Assert.Equal(1, eventCtx.HitIndex);
        Assert.Equal(3, eventCtx.HitCount);
        Assert.NotNull(eventCtx.Record);
        Assert.Equal(50d, eventCtx.Record!.Value.ActualDamage, 3);
    }

    [Fact]
    public void DamageContext_HitMetadata_DefaultsToNull()
    {
        Duel duel = new();
        DamageContext? ctx = null;
        duel.Queue.DamageToEnemyEvent += captured => ctx = captured;

        duel.Queue.DamageToEnemy(duel.Actor, duel.Enemy, 10, false);

        Assert.NotNull(ctx);
        Assert.Null(ctx.HitIndex);
        Assert.Null(ctx.HitCount);
        Assert.NotNull(ctx.Record);
    }

    [Fact]
    public void SkillCastContext_StagesAndMagicalRemainingCastTime()
    {
        TurnBattle battle = new();
        TestSkill warSkill = battle.NewSkill(SkillType.Skill, castTime: 3, mpCost: 0, epCost: 0);
        SkillCastProbeEffect probe = new(warSkill);
        warSkill.Effects.Add(probe);
        probe.AddToCharacter(battle.Caster);
        SkillCastContext? preCastEvent = null;
        SkillCastContext? castEvent = null;
        battle.Queue.CharacterPreCastSkillEvent += ctx => preCastEvent = ctx;
        battle.Queue.CharacterCastSkillEvent += ctx => castEvent = ctx;

        battle.TakeTurn(warSkill, CharacterActionType.PreCastSkill, battle.Enemy);

        Assert.NotNull(preCastEvent);
        Assert.Equal(SkillCastStage.PreCast, preCastEvent.Stage);
        Assert.Null(preCastEvent.RemainingCastTime);
        Assert.Same(warSkill, preCastEvent.Skill);
        Assert.Same(battle.Caster, preCastEvent.TurnActor);
        Assert.False(preCastEvent.IsChainCast);
        Assert.Null(preCastEvent.ChainActionRequestId);
        AssertStage(probe, "OnSkillCasting", SkillCastStage.Casting, null, warSkill, battle.Caster);
        AssertStage(probe, "AfterCharacterStartCasting", SkillCastStage.Casting, null, warSkill, battle.Caster);
        AssertStage(probe, "BeforeSkillCasted", SkillCastStage.BeforeCasted, null, warSkill, battle.Caster);
        AssertStage(probe, "OnSkillCasted", SkillCastStage.OnCasted, null, warSkill, battle.Caster);
        AssertStage(probe, "AfterSkillCasted", SkillCastStage.AfterCasted, null, warSkill, battle.Caster);
        AssertStage(probe, "AfterCharacterCastSkill", SkillCastStage.AfterCasted, null, warSkill, battle.Caster);
        Assert.NotNull(castEvent);
        Assert.Equal(SkillCastStage.OnCasted, castEvent.Stage);
        Assert.Null(castEvent.RemainingCastTime);
        Assert.Same(warSkill, castEvent.Skill);

        TurnBattle magicBattle = new();
        TestSkill magic = magicBattle.NewSkill(SkillType.Magic, castTime: 4, mpCost: 10, epCost: 0);
        SkillCastProbeEffect magicProbe = new(magic);
        magic.Effects.Add(magicProbe);
        magicProbe.AddToCharacter(magicBattle.Caster);
        SkillCastContext? magicPreCast = null;
        magicBattle.Queue.CharacterPreCastSkillEvent += ctx => magicPreCast = ctx;

        magicBattle.TakeTurn(magic, CharacterActionType.PreCastSkill, magicBattle.Enemy);

        Assert.NotNull(magicPreCast);
        Assert.Equal(SkillCastStage.PreCast, magicPreCast.Stage);
        Assert.Equal(magic.RealCastTime, magicPreCast.RemainingCastTime!.Value, 3);
        Assert.Equal(magic.RealCastTime, magicProbe.Entries.Single(e => e.Hook == "OnSkillCasting").Ctx.RemainingCastTime!.Value, 3);
        Assert.Equal(magic.RealCastTime, magicProbe.Entries.Single(e => e.Hook == "AfterCharacterStartCasting").Ctx.RemainingCastTime!.Value, 3);

        magicProbe.Entries.Clear();
        magicBattle.MakeNext(magicBattle.Caster);
        magicBattle.ResolveTurn(magicBattle.Caster);

        AssertStage(magicProbe, "BeforeSkillCasted", SkillCastStage.BeforeCasted, null, magic, magicBattle.Caster);
        AssertStage(magicProbe, "OnSkillCasted", SkillCastStage.OnCasted, null, magic, magicBattle.Caster);
        AssertStage(magicProbe, "AfterSkillCasted", SkillCastStage.AfterCasted, null, magic, magicBattle.Caster);
        AssertStage(magicProbe, "AfterCharacterCastSkill", SkillCastStage.AfterCasted, null, magic, magicBattle.Caster);
    }

    [Fact]
    public void SkillCastContext_Activate_UsesOutsideActivateStage()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Activate" }.Grant(duel.Actor, duel.Queue);
        SkillCastProbeEffect probe = new(skill);
        probe.AddToCharacter(duel.Actor);
        probe.Activate(duel.Actor, [duel.Enemy]);

        (string Hook, SkillCastContext Ctx) entry = Assert.Single(probe.Entries);
        Assert.Equal("OnSkillCasted", entry.Hook);
        Assert.Equal(SkillCastStage.OutsideActivate, entry.Ctx.Stage);
        Assert.Same(skill, entry.Ctx.Skill);
        Assert.Null(entry.Ctx.RemainingCastTime);
        Assert.False(entry.Ctx.IsChainCast);
    }

    [Fact]
    public void HardnessContext_CarriesNormalAttackIdentity()
    {
        TurnBattle attackBattle = new();
        TestSkill attackPassive = attackBattle.NewSkill(SkillType.Passive);
        HardnessProbeEffect attackProbe = new(attackPassive);
        attackProbe.AddToCharacter(attackBattle.Caster);
        attackBattle.Queue.SelectNormalAttackTargetsEvent += ctx => [attackBattle.Enemy];

        attackBattle.TakeTurn(attackPassive, CharacterActionType.NormalAttack, attackBattle.Enemy);

        HardnessContext normal = Assert.Single(attackProbe.NormalAttackContexts);
        Assert.True(normal.IsNormalAttack);
        Assert.Same(attackBattle.Caster.NormalAttack, normal.NormalAttack);
        Assert.Null(normal.Skill);

        TurnBattle skillBattle = new();
        TestSkill skill = skillBattle.NewSkill(SkillType.Skill, mpCost: 0, epCost: 0);
        HardnessProbeEffect skillProbe = new(skill);
        skillProbe.AddToCharacter(skillBattle.Caster);

        skillBattle.TakeTurn(skill, CharacterActionType.PreCastSkill, skillBattle.Enemy);

        HardnessContext cast = Assert.Single(skillProbe.CastSkillContexts);
        Assert.False(cast.IsNormalAttack);
        Assert.Null(cast.NormalAttack);
        Assert.Same(skill, cast.Skill);
    }

    [Fact]
    public void SelectionContext_NormalAttack_CarriesDPAndFlag()
    {
        Duel duel = new();
        SelectionContext? selected = null;
        duel.Queue.SelectNormalAttackTargetsEvent += ctx =>
        {
            selected = ctx;
            return [duel.Enemy];
        };

        List<Character> targets = duel.Queue.SelectTargets(duel.Actor, duel.Actor.NormalAttack,
            [duel.Enemy], [duel.Actor], [duel.Enemy], [duel.Actor], []);

        Assert.Contains(duel.Enemy, targets);
        Assert.NotNull(selected);
        Assert.Same(duel.Queue.CharacterDecisionPoints[duel.Actor], selected.DP);
        Assert.True(selected.IsNormalAttack);
        Assert.Same(duel.Actor.NormalAttack, selected.NormalAttack);
        Assert.Null(selected.Item);
    }

    [Fact]
    public void ItemUseAndSelectionContexts_CarryCostsAndItemIdentity()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Item)
        {
            Name = "UseItem", Level = 1, HardnessTime = 5, MPCost = 30, EPCost = 10, CastTime = 0, CD = 0
        };
        Item item = new() { Name = "Item", IsReduceTimesAfterUse = true, IsRemoveAfterUse = true, RemainUseTimes = 2 };
        item.Skills.Active = skill;
        item.Character = duel.Actor;
        SelectionContext? selection = null;
        ItemUseContext? useEvent = null;
        duel.Queue.SelectSkillTargetsEvent += ctx =>
        {
            selection = ctx;
            return [duel.Enemy];
        };
        duel.Queue.CharacterUseItemEvent += ctx => useEvent = ctx;
        TestSkill probeSkill = new TestSkill(SkillType.Passive) { Name = "UseItemProbe" }.Grant(duel.Actor, duel.Queue);
        UseItemProbeEffect probe = new(probeSkill);
        probe.AddToCharacter(duel.Actor);
        DecisionPoints dp = duel.Queue.CharacterDecisionPoints[duel.Actor];

        bool used = duel.Queue.UseItem(item, duel.Actor, dp, [duel.Enemy], [duel.Actor], [], [duel.Enemy], [duel.Actor]);

        Assert.True(used);
        Assert.NotNull(selection);
        Assert.Same(item, selection.Item);
        Assert.Same(dp, selection.DP);
        Assert.False(selection.IsNormalAttack);
        Assert.Same(skill, selection.Skill);
        Assert.NotNull(useEvent);
        Assert.Equal(skill.RealMPCost, useEvent.MPCost, 3);
        Assert.Equal(skill.RealEPCost, useEvent.EPCost, 3);
        Assert.Equal(1, useEvent.RemainUseTimes);
        Assert.NotNull(probe.Context);
        Assert.Equal(skill.RealMPCost, probe.Context.MPCost, 3);
        Assert.Equal(skill.RealEPCost, probe.Context.EPCost, 3);
        Assert.Equal(1, probe.Context.RemainUseTimes);
        Assert.Equal(1, item.RemainUseTimes);
    }

    [Fact]
    public void DispelContext_CarriesSourceSkillAndEffect()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Dispel" }.Grant(duel.Actor, duel.Queue);
        TestSkill dummySkill = new TestSkill(SkillType.Passive) { Name = "Dummy" }.Grant(duel.Enemy, duel.Queue);
        TestEffect dummy = new(dummySkill) { GamingQueue = duel.Queue };
        dummy.AddToCharacter(duel.Enemy);
        DispelProbeEffect dispeller = new(skill) { DispelType = DispelType.Weak, GamingQueue = duel.Queue };

        dispeller.Dispel(duel.Actor, duel.Enemy, false);

        DispelContext ctx = Assert.IsType<DispelContext>(dispeller.Captured);
        Assert.Same(skill, ctx.SourceSkill);
        Assert.Same(dispeller, ctx.SourceEffect);
        Assert.Same(dispeller, ctx.DispellerEffect);
        Assert.Same(dummy, ctx.Effect);
    }

    [Fact]
    public void HealToTarget_RespawnWithoutSource_UsesRespawnKind()
    {
        Duel duel = new();
        duel.Enemy.HP = 0;
        HealContext? ctx = null;
        duel.Queue.HealToTargetEvent += captured => ctx = captured;

        duel.Queue.HealToTarget(duel.Actor, duel.Enemy, 100, canRespawn: true);

        Assert.NotNull(ctx);
        Assert.True(ctx.IsRespawn);
        Assert.Equal(HealSourceKind.Respawn, ctx.SourceKind);
        Assert.Null(ctx.SourceSkill);
        Assert.Null(ctx.SourceEffect);
    }

    private static void AssertStage(SkillCastProbeEffect probe, string hook, SkillCastStage stage, double? remaining, Skill skill, Character turnActor)
    {
        SkillCastContext ctx = Assert.Single(probe.Entries, entry => entry.Hook == hook).Ctx;
        Assert.Equal(stage, ctx.Stage);
        if (remaining.HasValue) Assert.Equal(remaining.Value, ctx.RemainingCastTime!.Value, 3);
        else Assert.Null(ctx.RemainingCastTime);
        Assert.Same(skill, ctx.Skill);
        Assert.Same(turnActor, ctx.TurnActor);
        Assert.False(ctx.IsChainCast);
        Assert.Null(ctx.ChainActionRequestId);
    }
}

internal sealed class NestedDepthProbeEffect(Skill skill, GamingQueue queue, bool triggerOnCalculation) : Effect(skill)
{
    public List<(string Hook, int Depth)> Observations { get; } = [];
    public List<DamageContext> Contexts { get; } = [];
    private bool _triggered;

    public override AlterDamageTypeResult AlterDamageTypeBeforeCalculation(DamageContext ctx)
    {
        Observations.Add(("calc", ctx.NestedDepth));
        Contexts.Add(ctx);
        if (triggerOnCalculation && !_triggered)
        {
            _triggered = true;
            queue.DamageToEnemy(ctx.Trigger!, ctx.Enemy!, 1, false, options: new DamageCalculationOptions(ctx.Trigger!));
        }
        return default;
    }

    public override void AfterDamageCalculation(DamageContext ctx)
    {
        Observations.Add(("after", ctx.NestedDepth));
        Contexts.Add(ctx);
        if (!triggerOnCalculation && !_triggered)
        {
            _triggered = true;
            queue.DamageToEnemy(ctx.Trigger!, ctx.Enemy!, 1, false, options: new DamageCalculationOptions(ctx.Trigger!));
        }
    }
}

internal sealed class DamageRecordProbeEffect(Skill skill) : Effect(skill)
{
    public DamageContext? CalculationStageCtx { get; private set; }
    public DamageContext? ApplyStageCtx { get; private set; }
    public DamageContext? AfterStageCtx { get; private set; }
    public DamageRecord? CalculationRecord { get; private set; }
    public DamageRecord? ApplyRecord { get; private set; }
    public DamageRecord? AfterRecord { get; private set; }

    public override AlterActualDamageResult AlterActualDamageAfterCalculation(DamageContext ctx)
    {
        CalculationStageCtx = ctx;
        CalculationRecord = ctx.Record;
        return default;
    }

    public override OnApplyDamageResult OnApplyDamage(DamageContext ctx)
    {
        ApplyStageCtx = ctx;
        ApplyRecord = ctx.Record;
        return default;
    }

    public override void AfterDamageCalculation(DamageContext ctx)
    {
        AfterStageCtx = ctx;
        AfterRecord = ctx.Record;
    }
}

internal sealed class SkillCastProbeEffect(Skill skill) : Effect(skill)
{
    public List<(string Hook, SkillCastContext Ctx)> Entries { get; } = [];

    public override void OnSkillCasting(SkillCastContext ctx) => Entries.Add(("OnSkillCasting", ctx));
    public override void AfterCharacterStartCasting(SkillCastContext ctx) => Entries.Add(("AfterCharacterStartCasting", ctx));
    public override void BeforeSkillCasted(SkillCastContext ctx) => Entries.Add(("BeforeSkillCasted", ctx));
    public override void OnSkillCasted(SkillCastContext ctx) => Entries.Add(("OnSkillCasted", ctx));
    public override void AfterSkillCasted(SkillCastContext ctx) => Entries.Add(("AfterSkillCasted", ctx));
    public override void AfterCharacterCastSkill(SkillCastContext ctx) => Entries.Add(("AfterCharacterCastSkill", ctx));
    public override BeforeSkillCastWillBeInterruptedResult BeforeSkillCastWillBeInterrupted(SkillCastContext ctx)
    {
        Entries.Add(("BeforeSkillCastWillBeInterrupted", ctx));
        return default;
    }
    public override void OnSkillCastInterrupted(SkillCastContext ctx) => Entries.Add(("OnSkillCastInterrupted", ctx));
}

internal sealed class HardnessProbeEffect(Skill skill) : Effect(skill)
{
    public List<HardnessContext> NormalAttackContexts { get; } = [];
    public List<HardnessContext> CastSkillContexts { get; } = [];

    public override AlterHardnessTimeResult AlterHardnessTimeAfterNormalAttack(HardnessContext ctx)
    {
        NormalAttackContexts.Add(ctx);
        return default;
    }

    public override AlterHardnessTimeResult AlterHardnessTimeAfterCastSkill(HardnessContext ctx)
    {
        CastSkillContexts.Add(ctx);
        return default;
    }
}

internal sealed class UseItemProbeEffect(Skill skill) : Effect(skill)
{
    public ItemUseContext? Context { get; private set; }

    public override void AfterCharacterUseItem(ItemUseContext ctx) => Context = ctx;
}

internal sealed class DispelProbeEffect(Skill skill) : Effect(skill)
{
    public DispelContext? Captured { get; private set; }

    public override void OnDispellingEffect(DispelContext ctx) => Captured = ctx;
}

internal sealed class NestedAfterConvertProbeEffect(Skill skill, GamingQueue queue) : Effect(skill)
{
    public List<int> Depths { get; } = [];
    public DamageContext? OuterContext { get; private set; }
    public DamageContext? NestedContext { get; private set; }
    private bool _triggered;

    public override double AlterExpectedDamageBeforeCalculation(DamageContext ctx)
    {
        Depths.Add(ctx.NestedDepth);
        if (_triggered)
        {
            NestedContext ??= ctx;
            return 0;
        }
        _triggered = true;
        OuterContext = ctx;
        DamageCalculationOptions? nestedOptions = new(ctx.Trigger!) { TriggerEffects = true };
        int changeCount = 0;
        queue.CalculatePhysicalDamage(ctx.Trigger!, ctx.Enemy!, false, 1, out _, ref changeCount, ref nestedOptions);
        return 0;
    }
}
