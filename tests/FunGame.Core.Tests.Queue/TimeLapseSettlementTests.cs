using FunGame.Core.Entity;
using FunGame.Core.Interface.Base;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class TimeLapseSettlementTests
{
    [Fact]
    public void TimeLapse_MapSettlementRunsOncePerElapsedPeriod()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        Character c = QueueTestHelper.NewCharacter("C");
        CountingMap template = new();
        MixGamingQueue queue = new([a, b, c], _ => { }, template, seed: QueueTestHelper.Seed);
        CountingMap map = Assert.IsType<CountingMap>(queue.Map);
        Effect gridEffect = new() { Durative = true, Duration = 10, RemainDuration = 10 };
        map[0, 0]!.Effects.Add(gridEffect);
        queue.AddCharacter(a, 2, false);
        queue.AddCharacter(b, 2, false);
        queue.AddCharacter(c, 2, false);

        double elapsed = queue.TimeLapse();

        Assert.Equal(2d, elapsed, 3);
        Assert.Equal(2d, queue.TotalTime, 3);
        Assert.Equal(1, map.BeforeCalls);
        Assert.Equal(1, map.AfterCalls);
        Assert.Equal(8d, gridEffect.RemainDuration, 3);
    }

    [Fact]
    public void TimeLapse_BeforeTimeElapsedAdjustsGlobalElapsedAndGridEffects()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        CountingMap template = new();
        MixGamingQueue queue = new([a], _ => { }, template, seed: QueueTestHelper.Seed);
        CountingMap map = Assert.IsType<CountingMap>(queue.Map);
        map.ForcedElapsed = 1.5;
        Effect gridEffect = new() { Durative = true, Duration = 10, RemainDuration = 10 };
        map[0, 0]!.Effects.Add(gridEffect);
        queue.AddCharacter(a, 4, false);

        double elapsed = queue.TimeLapse();

        Assert.Equal(1.5, elapsed, 3);
        Assert.Equal(1.5, queue.TotalTime, 3);
        Assert.Equal(2.5, queue.HardnessTime[a], 3);
        Assert.Equal(1.5, map.LastElapsed, 3);
        Assert.Equal(8.5, gridEffect.RemainDuration, 3);
    }

    [Fact]
    public void TimeLapse_RemovesShieldBindingsWhoseEffectsExpired()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        MixGamingQueue queue = QueueTestHelper.NewMix(a);
        Skill skill = new TestSkill(SkillType.Skill) { Level = 1 };
        TestEffect active = new(skill) { Durative = true, Duration = 100, RemainDuration = 100 };
        TestEffect expiring = new(skill) { Durative = true, Duration = 1, RemainDuration = 0.5 };
        a.Effects.Add(active);
        a.Effects.Add(expiring);
        a.Shield.AddShieldOfEffect(new ShieldOfEffect(active, 50, ShieldType.Physical));
        a.Shield.AddShieldOfEffect(new ShieldOfEffect(expiring, 30, ShieldType.Physical));
        queue.AddCharacter(a, 1, false);

        queue.TimeLapse();

        Assert.Contains(active, a.Effects);
        Assert.DoesNotContain(expiring, a.Effects);
        Assert.Contains(active, a.Shield.ShieldOfEffects.Keys);
        Assert.DoesNotContain(expiring, a.Shield.ShieldOfEffects.Keys);
        Assert.Equal(50d, a.Shield.TotalPhysical, 3);
    }

    [Fact]
    public void TimeLapse_SelfIterationDeathKeepsEliminatedMarker()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        Character c = QueueTestHelper.NewCharacter("C");
        a.Level = 1;
        b.Level = 1;
        c.Level = 1;
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b, c);
        b.Effects.Add(new TimeLapseCallbackEffect(new TestSkill(SkillType.Passive) { Level = 1 }, () =>
        {
            queue.DamageToEnemy(a, b, b.MaxHP + 100, false, DamageType.True, MagicType.None, DamageResult.Normal, new DamageCalculationOptions(a));
        }));
        queue.AddCharacter(a, 3, false);
        queue.AddCharacter(b, 2, false);
        queue.AddCharacter(c, 4, false);

        queue.TimeLapse();

        Assert.DoesNotContain(b, queue.Queue);
        Assert.Contains(b, queue.Eliminated);
        Assert.DoesNotContain(c, queue.Eliminated);
    }

    [Fact]
    public void TimeLapse_NewDeathDoesNotTickRespawnCountdownInSameElapsedPeriod()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        Character c = QueueTestHelper.NewCharacter("C");
        a.Level = 1;
        b.Level = 1;
        c.Level = 1;
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b, c);
        queue.MaxRespawnTimes = -1;
        queue.DeathCalculation(a, c);
        b.Effects.Add(new TimeLapseCallbackEffect(new TestSkill(SkillType.Passive) { Level = 1 }, () =>
        {
            queue.DamageToEnemy(a, b, b.MaxHP + 100, false, DamageType.True, MagicType.None, DamageResult.Normal, new DamageCalculationOptions(a));
        }));
        queue.AddCharacter(a, 5, false);
        queue.AddCharacter(b, 2, false);

        queue.TimeLapse();

        Assert.True(queue.RespawnCountdown.ContainsKey(b));
        Assert.Equal(0.15, queue.RespawnCountdown[b], 3);
        Assert.DoesNotContain(b, queue.Queue);
        Assert.Contains(b, queue.Eliminated);
        Assert.Contains(c, queue.Queue);
        Assert.DoesNotContain(c, queue.Eliminated);
    }

    private sealed class CountingMap : GameMap
    {
        public override string Name => "Counting";
        public override string Description => "";
        public override string Version => "1";
        public override string Author => "Tests";
        public override int Length => 2;
        public override int Width => 1;
        public override int Height => 1;
        public override float Size => 1;

        public double? ForcedElapsed { get; set; }

        public int BeforeCalls { get; private set; }

        public int AfterCalls { get; private set; }

        public double LastElapsed { get; private set; }

        public override GameMap InitGamingQueue(IGamingQueue queue)
        {
            CountingMap map = new();
            map.Load();
            return map;
        }

        protected override void BeforeTimeElapsed(ref double timeToReduce)
        {
            BeforeCalls++;
            if (ForcedElapsed.HasValue)
            {
                timeToReduce = ForcedElapsed.Value;
            }
        }

        protected override void AfterTimeElapsed(double timeToReduce)
        {
            AfterCalls++;
            LastElapsed = timeToReduce;
        }
    }

    private sealed class TestEffect(Skill skill) : Effect(skill);

    private sealed class TimeLapseCallbackEffect(Skill skill, Action callback) : Effect(skill)
    {
        public override void OnTimeElapsed(TimeLapseContext ctx) => callback();
    }
}
