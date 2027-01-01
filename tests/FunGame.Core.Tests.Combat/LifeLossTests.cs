using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Combat;

public class LifeLossTests
{
    [Fact]
    public void LifeLoss_ReducesHpAndReturnsActualAmount()
    {
        Duel duel = new();
        double startingHp = duel.Enemy.HP;

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100);

        Assert.Equal(100d, actual, 3);
        Assert.Equal(startingHp - 100, duel.Enemy.HP, 3);
        Assert.Equal(100d, duel.Queue.CharacterStatistics[duel.Actor].TotalTrueDamage, 3);
        Assert.Equal(100d, duel.Queue.CharacterStatistics[duel.Actor].TotalDamage, 3);
        Assert.Equal(100d, duel.Queue.CharacterStatistics[duel.Enemy].TotalTakenTrueDamage, 3);
        Assert.Equal(100d, duel.Queue.CharacterStatistics[duel.Enemy].TotalTakenDamage, 3);
        Assert.Equal(100d, duel.Queue.LastRound.Damages[duel.Enemy], 3);
        Assert.Contains(duel.Enemy, duel.Queue.Queue);
        Assert.False(duel.Queue.LastRound.HasKill);
    }

    [Fact]
    public void LifeLoss_ClampsToRemainingHp()
    {
        Duel duel = new();
        duel.Enemy.HP = 50;

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100);

        Assert.Equal(50d, actual, 3);
        Assert.Equal(0d, duel.Enemy.HP, 3);
    }

    [Fact]
    public void LifeLoss_CanKillFalseLeavesOneHp()
    {
        Duel duel = new();
        duel.Enemy.HP = 50;
        bool died = false;
        duel.Queue.CharacterDeathEvent += _ => { died = true; return true; };

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100, canKill: false);

        Assert.Equal(49d, actual, 3);
        Assert.Equal(1d, duel.Enemy.HP, 3);
        Assert.False(died);
        Assert.Contains(duel.Enemy, duel.Queue.Queue);
        Assert.False(duel.Queue.LastRound.HasKill);
        Assert.Equal(49d, duel.Queue.CharacterStatistics[duel.Actor].TotalTrueDamage, 3);
        Assert.Equal(49d, duel.Queue.CharacterStatistics[duel.Enemy].TotalTakenTrueDamage, 3);
    }

    [Fact]
    public void LifeLoss_CanKillFalseAtOneHpLeavesTargetUnchanged()
    {
        Duel duel = new();
        duel.Enemy.HP = 1;

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100, canKill: false);

        Assert.Equal(0d, actual, 3);
        Assert.Equal(1d, duel.Enemy.HP, 3);
        Assert.Equal(0d, duel.Queue.CharacterStatistics[duel.Enemy].TotalTakenTrueDamage, 3);
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-10d)]
    public void LifeLoss_NonPositiveLossIsIgnored(double loss)
    {
        Duel duel = new();
        double startingHp = duel.Enemy.HP;
        bool died = false;
        duel.Queue.CharacterDeathEvent += _ => { died = true; return true; };

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, loss);

        Assert.Equal(0d, actual, 3);
        Assert.Equal(startingHp, duel.Enemy.HP, 3);
        Assert.False(died);
    }

    [Fact]
    public void LifeLoss_DeadTargetIsIgnored()
    {
        Duel duel = new();
        duel.Enemy.HP = 0;

        Assert.Equal(0d, duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100), 3);
        Assert.Equal(0d, duel.Enemy.HP, 3);
    }

    [Fact]
    public void LifeLoss_TargetWaitingToRespawnIsIgnored()
    {
        Character a = CombatHelper.NewCharacter("A");
        Character b = CombatHelper.NewCharacter("B");
        MixGamingQueue queue = new([a, b], _ => { }, seed: CombatHelper.Seed);
        queue.MaxRespawnTimes = -1;
        queue.AddCharacter(a, 0, false);
        queue.AddCharacter(b, 1, false);

        double lethal = queue.LifeLossToTarget(a, b, b.MaxHP + 100);
        Assert.Equal(b.MaxHP, lethal, 3);
        Assert.True(queue.RespawnCountdown.ContainsKey(b));

        b.HP = 250;
        Assert.Equal(0d, queue.LifeLossToTarget(a, b, 100), 3);
        Assert.Equal(250d, b.HP, 3);
    }

    [Fact]
    public void LifeLoss_IgnoresShieldImmunityAndReduction()
    {
        Duel duel = new();
        duel.Enemy.Shield.Physical = 500;
        duel.Enemy.ImmuneType = ImmuneType.All;
        duel.Enemy.ExPDR = -1;
        duel.Enemy.FPDR = 500;
        double startingHp = duel.Enemy.HP;

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100);

        Assert.Equal(100d, actual, 3);
        Assert.Equal(startingHp - 100, duel.Enemy.HP, 3);
        Assert.Equal(500d, duel.Enemy.Shield.Physical, 3);
        Assert.Equal(ImmuneType.All, duel.Enemy.ImmuneType);
    }

    [Fact]
    public void LifeLoss_DoesNotTriggerDamageHooks()
    {
        Duel duel = new();
        TestSkill skill = new TestSkill(SkillType.Passive).Grant(duel.Actor, duel.Queue);
        DamageHookSpy spy = new(skill);
        spy.AddToCharacter(duel.Actor);
        bool eventRaised = false;
        duel.Queue.DamageToEnemyEvent += _ => eventRaised = true;

        duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100, skill: skill);

        Assert.False(spy.Triggered);
        Assert.False(eventRaised);
    }

    [Fact]
    public void LifeLoss_LethalRecordsKillingBlowAndSource()
    {
        Duel duel = new();
        duel.Enemy.HP = 50;
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "Execute" }.Grant(duel.Actor, duel.Queue);
        Item item = new() { Name = "Blade" };
        skill.Item = item;
        TestEffect effect = new(skill) { GamingQueue = duel.Queue };
        DeathContext? deathCtx = null;
        duel.Queue.CharacterDeathEvent += ctx => { deathCtx = ctx; return true; };

        double actual = effect.LifeLossToTarget(duel.Actor, duel.Enemy, 100);

        Assert.Equal(50d, actual, 3);
        Assert.Equal(0d, duel.Enemy.HP, 3);
        Assert.NotNull(deathCtx);
        KillingBlow killingBlow = Assert.IsType<KillingBlow>(deathCtx.KillingBlow);
        Assert.True(killingBlow.IsLifeLoss);
        Assert.Same(duel.Actor, killingBlow.Attacker);
        Assert.Same(skill, killingBlow.Skill);
        Assert.Same(item, killingBlow.Item);
        Assert.Same(effect, killingBlow.Effect);
        Assert.Equal(DamageType.True, killingBlow.DamageType);
        Assert.Equal(MagicType.None, killingBlow.MagicType);
        Assert.Equal(50d, killingBlow.ActualDamage, 3);
        Assert.False(killingBlow.IsNormalAttack);
        Assert.True(duel.Queue.LastRound.HasKill);
        Assert.Equal(1, duel.Queue.CharacterStatistics[duel.Actor].Kills);
        Assert.Equal(1, duel.Queue.CharacterStatistics[duel.Enemy].Deaths);
        Assert.DoesNotContain(duel.Enemy, duel.Queue.Queue);
        Assert.Contains(duel.Enemy, duel.Queue.Eliminated);
    }

    [Fact]
    public void LifeLoss_DirectQueueCallRecordsNoSourceEffect()
    {
        Duel duel = new();
        duel.Enemy.HP = 50;
        DeathContext? deathCtx = null;
        duel.Queue.CharacterDeathEvent += ctx => { deathCtx = ctx; return true; };

        duel.Queue.LifeLossToTarget(duel.Actor, duel.Enemy, 100);

        Assert.NotNull(deathCtx);
        KillingBlow killingBlow = Assert.IsType<KillingBlow>(deathCtx.KillingBlow);
        Assert.True(killingBlow.IsLifeLoss);
        Assert.Null(killingBlow.Effect);
        Assert.Null(killingBlow.Skill);
        Assert.Null(killingBlow.Item);
    }

    [Fact]
    public void LifeLoss_LethalSettlesAtProcessCharacterDeathBoundary()
    {
        Character a = CombatHelper.NewCharacter("A");
        Character b = CombatHelper.NewCharacter("B");
        MixGamingQueue queue = new([a, b], _ => { }, seed: CombatHelper.Seed);
        queue.AddCharacter(a, 2, false);
        queue.AddCharacter(b, 1, false);
        b.HP = 50;

        queue.LifeLossToTarget(a, b, 100);

        Assert.Equal(0d, b.HP, 3);
        Assert.DoesNotContain(b, queue.Queue);
        Assert.Contains(b, queue.Eliminated);
        Assert.True(queue.LastRound.HasKill);
        Assert.False(queue.GameOver);

        queue.TimeLapse();

        Assert.True(queue.GameOver);
    }

    [Fact]
    public void LifeLoss_SelfKillUsesSuicideBranch()
    {
        Duel duel = new();
        duel.Actor.HP = 50;
        DeathContext? deathCtx = null;
        duel.Queue.CharacterDeathEvent += ctx => { deathCtx = ctx; return true; };

        double actual = duel.Queue.LifeLossToTarget(duel.Actor, duel.Actor, 100);

        Assert.Equal(50d, actual, 3);
        Assert.Equal(0d, duel.Actor.HP, 3);
        Assert.Equal(0, duel.Queue.CharacterStatistics[duel.Actor].Kills);
        Assert.Equal(1, duel.Queue.CharacterStatistics[duel.Actor].Deaths);
        Assert.DoesNotContain(duel.Actor, duel.Queue.Queue);
        Assert.Contains(duel.Actor, duel.Queue.Eliminated);
        Assert.NotNull(deathCtx);
        KillingBlow killingBlow = Assert.IsType<KillingBlow>(deathCtx.KillingBlow);
        Assert.True(killingBlow.IsLifeLoss);
        Assert.Same(duel.Actor, killingBlow.Attacker);
    }

    private sealed class DamageHookSpy(Skill skill) : Effect(skill)
    {
        public bool Triggered { get; private set; }

        public override double AlterExpectedDamageBeforeCalculation(DamageContext ctx)
        {
            Triggered = true;
            return 0;
        }

        public override AlterActualDamageResult AlterActualDamageAfterCalculation(DamageContext ctx)
        {
            Triggered = true;
            return default;
        }

        public override OnApplyDamageResult OnApplyDamage(DamageContext ctx)
        {
            Triggered = true;
            return default;
        }

        public override void AfterDamageCalculation(DamageContext ctx) => Triggered = true;
    }
}
