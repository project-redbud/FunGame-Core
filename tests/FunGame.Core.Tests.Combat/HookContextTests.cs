using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Tests.Combat;

public class HookContextTests
{
    [Fact]
    public void DamageContext_CarriesSourceSkillAndSettlementState()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Magic) { Name = "Magic" }.Grant(duel.Actor, duel.Queue);
        HookCaptureEffect capture = AttachCapture(duel);
        DamageContext? eventCtx = null;
        duel.Queue.DamageToEnemyEvent += ctx => eventCtx = ctx;

        DamageCalculationOptions options = new(duel.Actor) { Skill = skill, TriggerEffects = true };
        duel.Queue.DamageToEnemy(duel.Actor, duel.Enemy, 100, false, DamageType.Magical, MagicType.None, DamageResult.Normal, options);

        DamageContext hookCtx = Assert.Single(capture.AfterDamages);
        Assert.Same(skill, hookCtx.SourceSkill);
        Assert.Null(hookCtx.SourceItem);
        Assert.Null(hookCtx.SourceEffect);
        Assert.True(hookCtx.IsMagicSkill);
        Assert.True(hookCtx.TriggerEffectsEnabled);
        Assert.False(hookCtx.IsNormalAttack);
        Assert.NotNull(eventCtx);
        Assert.Same(skill, eventCtx.SourceSkill);
        Assert.True(eventCtx.IsMagicSkill);
        Assert.True(eventCtx.TriggerEffectsEnabled);
    }

    [Fact]
    public void EffectDamageToEnemy_FillsSourceEffectAndItem()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "EffectDamage" }.Grant(duel.Actor, duel.Queue);
        Item item = new() { Name = "Item" };
        skill.Item = item;
        HookCaptureEffect capture = AttachCapture(duel);
        TestEffect effect = new(skill) { GamingQueue = duel.Queue };

        effect.DamageToEnemy(duel.Actor, duel.Enemy, DamageType.Physical, MagicType.None, 100);

        DamageContext ctx = Assert.Single(capture.AfterDamages);
        Assert.Same(skill, ctx.SourceSkill);
        Assert.Same(item, ctx.SourceItem);
        Assert.Same(effect, ctx.SourceEffect);
        Assert.False(ctx.IsMagicSkill);
    }

    [Fact]
    public void ShieldContext_CarriesDamageSource()
    {
        Duel duel = new();
        duel.Enemy.Shield.Physical = 500;
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "ShieldHit" }.Grant(duel.Actor, duel.Queue);
        HookCaptureEffect capture = AttachCapture(duel);
        DamageCalculationOptions options = new(duel.Actor) { Skill = skill, TriggerEffects = true };

        duel.Queue.DamageToEnemy(duel.Actor, duel.Enemy, 100, true, DamageType.Physical, MagicType.None, DamageResult.Normal, options);

        ShieldContext direct = Assert.Single(capture.BeforeShields);
        Assert.Same(skill, direct.SourceSkill);
        Assert.Null(direct.SourceItem);
        Assert.Null(direct.SourceEffect);
        Assert.True(direct.IsNormalAttack);

        capture.BeforeShields.Clear();
        duel.Enemy.Shield.Physical = 500;
        TestEffect effect = new(skill) { GamingQueue = duel.Queue };
        effect.DamageToEnemy(duel.Actor, duel.Enemy, DamageType.Physical, MagicType.None, 100);

        ShieldContext effectCtx = Assert.Single(capture.BeforeShields);
        Assert.Same(skill, effectCtx.SourceSkill);
        Assert.Same(effect, effectCtx.SourceEffect);
        Assert.False(effectCtx.IsNormalAttack);
    }

    [Fact]
    public void LifestealAndLifestealHeal_CarrySource()
    {
        Duel duel = new();
        duel.Actor.HP -= 300;
        duel.Actor.Lifesteal = .5;
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Drain" }.Grant(duel.Actor, duel.Queue);
        HookCaptureEffect capture = AttachCapture(duel);
        DamageCalculationOptions options = new(duel.Actor) { Skill = skill, TriggerEffects = true };

        duel.Queue.DamageToEnemy(duel.Actor, duel.Enemy, 100, false, DamageType.Magical, MagicType.Bright, DamageResult.Normal, options);

        LifestealContext lifesteal = Assert.Single(capture.BeforeLifesteals);
        Assert.Same(skill, lifesteal.SourceSkill);
        Assert.Null(lifesteal.SourceItem);
        Assert.Null(lifesteal.SourceEffect);
        Assert.False(lifesteal.IsNormalAttack);
        Assert.Equal(DamageType.Magical, lifesteal.DamageType);
        Assert.Equal(MagicType.Bright, lifesteal.MagicType);

        HealContext heal = Assert.Single(capture.BeforeHeals);
        Assert.Equal(HealSourceKind.Lifesteal, heal.SourceKind);
        Assert.Null(heal.SourceSkill);
        Assert.Null(heal.SourceItem);
        Assert.Null(heal.SourceEffect);
    }

    [Fact]
    public void HealToTarget_SkillHeal_CarriesSkillAndFrame()
    {
        Duel duel = new();
        duel.Actor.HP -= 100;
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Mend" }.Grant(duel.Actor, duel.Queue);
        HealContext? ctx = null;
        duel.Queue.HealToTargetEvent += c => ctx = c;

        duel.Queue.HealToTarget(duel.Actor, duel.Actor, 50, skill: skill);

        Assert.NotNull(ctx);
        Assert.Same(skill, ctx.SourceSkill);
        Assert.Null(ctx.SourceItem);
        Assert.Null(ctx.SourceEffect);
        Assert.Equal(HealSourceKind.Skill, ctx.SourceKind);
        Assert.NotNull(ctx.Frame);
        Assert.Equal(duel.Queue.TotalRound, ctx.Frame.Round);
        Assert.Equal(duel.Queue.TotalTime, ctx.Frame.TotalTime);
        Assert.Equal(CharacterActionType.None, ctx.Frame.ActionType);
    }

    [Fact]
    public void EffectHealToTarget_CarriesSourceEffect()
    {
        Duel duel = new();
        duel.Actor.HP -= 100;
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Regen" }.Grant(duel.Actor, duel.Queue);
        TestEffect effect = new(skill) { GamingQueue = duel.Queue };
        HealContext? ctx = null;
        duel.Queue.HealToTargetEvent += c => ctx = c;

        effect.HealToTarget(duel.Actor, duel.Actor, 30);

        Assert.NotNull(ctx);
        Assert.Same(effect, ctx.SourceEffect);
        Assert.Same(skill, ctx.SourceSkill);
        Assert.Equal(HealSourceKind.Skill, ctx.SourceKind);
    }

    [Fact]
    public void DeathContext_CarriesKillingBlowAndTime()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Execute" }.Grant(duel.Actor, duel.Queue);
        Item item = new() { Name = "Blade" };
        skill.Item = item;
        TestEffect effect = new(skill) { GamingQueue = duel.Queue };
        DeathContext? ctx = null;
        duel.Queue.CharacterDeathEvent += c => { ctx = c; return true; };

        effect.DamageToEnemy(duel.Actor, duel.Enemy, DamageType.Physical, MagicType.None, duel.Enemy.MaxHP + 100);

        Assert.NotNull(ctx);
        KillingBlow killingBlow = Assert.IsType<KillingBlow>(ctx.KillingBlow);
        Assert.Same(duel.Actor, killingBlow.Attacker);
        Assert.Same(skill, killingBlow.Skill);
        Assert.Same(item, killingBlow.Item);
        Assert.Same(effect, killingBlow.Effect);
        Assert.Equal(DamageType.Physical, killingBlow.DamageType);
        Assert.Equal(MagicType.None, killingBlow.MagicType);
        Assert.True(killingBlow.ActualDamage > 0);
        Assert.False(killingBlow.IsNormalAttack);
        Assert.Equal(duel.Queue.TotalTime, ctx.DeathTime);
        Assert.Null(ctx.DeathGrid);
    }

    [Fact]
    public void ActionContext_CarriesActionDetailsAndFrame()
    {
        TurnBattle battle = new();
        TestSkill skill = battle.NewSkill(SkillType.Skill, hardness: 5, castTime: 3, mpCost: 0, epCost: 0);
        HookCaptureEffect capture = new(skill);
        capture.AddToCharacter(battle.Caster);
        ActionContext? doNothing = null;
        battle.Queue.CharacterDoNothingEvent += ctx => doNothing = ctx;

        battle.TakeTurn(skill, CharacterActionType.PreCastSkill, battle.Enemy);

        ActionContext castStart = Assert.Single(capture.ActionStarts, c => c.ActionType == CharacterActionType.PreCastSkill);
        Assert.Equal(CharacterActionType.PreCastSkill, castStart.ActionType);
        Assert.Null(castStart.Skill);
        Assert.Empty(castStart.Targets);
        Assert.Same(battle.Caster, castStart.TurnActor);
        Assert.Equal(0, castStart.ActionIndex);
        Assert.NotNull(castStart.Frame);
        Assert.Equal(CharacterActionType.PreCastSkill, castStart.Frame.ActionType);
        Assert.Same(battle.Caster, castStart.Frame.TurnActor);
        Assert.Equal(battle.Queue.TotalRound, castStart.Frame.Round);

        ActionContext castTaken = Assert.Single(capture.ActionTakens, c => c.ActionType == CharacterActionType.PreCastSkill);
        Assert.Same(skill, castTaken.Skill);
        Assert.Contains(battle.Enemy, castTaken.Targets);
        Assert.Same(battle.Caster, castTaken.TurnActor);
        Assert.True(castTaken.ActionIndex >= 1);
        Assert.NotNull(castTaken.Frame);
        Assert.Equal(CharacterActionType.CastSkill, castTaken.Frame.ActionType);
        Assert.Same(skill, castTaken.Frame.Skill);
        Assert.Contains(battle.Enemy, castTaken.Frame.Targets);
        Assert.Equal(castTaken.ActionIndex, castTaken.Frame.ActionIndex);

        ActionContext decision = Assert.Single(capture.DecisionCompleteds);
        Assert.Equal(CharacterActionType.CastSkill, decision.ActionType);
        Assert.Same(skill, decision.Skill);
        Assert.Contains(battle.Enemy, decision.Targets);
        Assert.NotNull(decision.Frame);
        Assert.Equal(CharacterActionType.CastSkill, decision.Frame.ActionType);
        Assert.Same(skill, decision.Frame.Skill);

        Assert.NotNull(doNothing);
        Assert.Equal(CharacterActionType.EndTurn, doNothing.ActionType);
        Assert.Same(battle.Caster, doNothing.TurnActor);
        Assert.Null(doNothing.Skill);
        Assert.Empty(doNothing.Targets);
        Assert.NotNull(doNothing.Frame);
        Assert.Equal(CharacterActionType.EndTurn, doNothing.Frame.ActionType);
        Assert.Same(battle.Caster, doNothing.Frame.TurnActor);
    }

    private static HookCaptureEffect AttachCapture(Duel duel)
    {
        TestSkill passive = new TestSkill(SkillType.Passive) { Name = "Capture" }.Grant(duel.Actor, duel.Queue);
        HookCaptureEffect capture = new(passive);
        capture.AddToCharacter(duel.Actor);
        return capture;
    }
}

internal sealed class HookCaptureEffect(Skill skill) : Effect(skill)
{
    public List<ActionContext> ActionStarts { get; } = [];
    public List<ActionContext> ActionTakens { get; } = [];
    public List<ActionContext> DecisionCompleteds { get; } = [];
    public List<DamageContext> AfterDamages { get; } = [];
    public List<ShieldContext> BeforeShields { get; } = [];
    public List<LifestealContext> BeforeLifesteals { get; } = [];
    public List<HealContext> BeforeHeals { get; } = [];
    public List<DeathContext> AfterDeaths { get; } = [];

    public override void OnCharacterActionStart(ActionContext ctx) => ActionStarts.Add(ctx);
    public override void OnCharacterActionTaken(ActionContext ctx) => ActionTakens.Add(ctx);
    public override void OnCharacterDecisionCompleted(ActionContext ctx) => DecisionCompleteds.Add(ctx);
    public override void AfterDamageCalculation(DamageContext ctx) => AfterDamages.Add(ctx);
    public override BeforeShieldCalculationResult BeforeShieldCalculation(ShieldContext ctx)
    {
        BeforeShields.Add(ctx);
        return default;
    }
    public override BeforeLifestealResult BeforeLifesteal(LifestealContext ctx)
    {
        BeforeLifesteals.Add(ctx);
        return default;
    }
    public override BeforeHealToTargetResult BeforeHealToTarget(HealContext ctx)
    {
        BeforeHeals.Add(ctx);
        return default;
    }
    public override void AfterDeathCalculation(DeathContext ctx) => AfterDeaths.Add(ctx);
}
