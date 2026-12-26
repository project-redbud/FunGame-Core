using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Tests.Combat;

public class ExemptionRulesTests
{
    [Fact]
    public void EffectExemptionDefaults_FollowEquilibriumConstant()
    {
        EquilibriumConstant constant = new();
        Effect effect = new();

        Assert.False(effect.ExemptOnApply);
        Assert.Equal(constant.ExemptionDurationReduceMinPercent, effect.ExemptionDurationReduceMinPercent);
        Assert.Equal(constant.ExemptionDurationReduceMaxPercent, effect.ExemptionDurationReduceMaxPercent);
        Assert.Equal(constant.ExemptionTurnReduce, effect.ExemptionTurnReduce);
        Assert.Equal(5, effect.ExemptionDurationReduceMinPercent);
        Assert.Equal(20, effect.ExemptionDurationReduceMaxPercent);
        Assert.Equal(1, effect.ExemptionTurnReduce);
    }

    [Fact]
    public void CheckExemption_ReducesDurationUsingEffectOverrideAndRounds()
    {
        Duel duel = new();
        EmpowerExemption(duel.Enemy, PrimaryAttribute.STR);
        TestSkill skill = new(SkillType.Passive) { Level = 1 };
        TestDurationEffect effect = new(skill, PrimaryAttribute.STR)
        {
            Durative = true,
            Duration = 100.555,
            RemainDuration = 100.555,
            ExemptionDurationReduceMinPercent = 5,
            ExemptionDurationReduceMaxPercent = 5
        };

        bool exempted = duel.Queue.CheckExemption(duel.Enemy, duel.Actor, effect, false);

        Assert.True(exempted);
        Assert.Equal(95.53, effect.RemainDuration, 2);
    }

    [Fact]
    public void CheckExemption_DurationReductionFallsBackToDefaultRange()
    {
        Duel duel = new();
        EmpowerExemption(duel.Enemy, PrimaryAttribute.STR);
        TestDurationEffect effect = new(new TestSkill(SkillType.Passive) { Level = 1 }, PrimaryAttribute.STR)
        {
            Durative = true,
            Duration = 100,
            RemainDuration = 100
        };

        bool exempted = duel.Queue.CheckExemption(duel.Enemy, duel.Actor, effect, false);

        Assert.True(exempted);
        double reduced = 100 - effect.RemainDuration;
        Assert.InRange(reduced, 5, 20);
    }

    [Fact]
    public void CheckExemption_ReducesTurnsUsingEffectOverrideAndRemovesAtZero()
    {
        Duel duel = new();
        EmpowerExemption(duel.Enemy, PrimaryAttribute.AGI);
        TestSkill skill = new(SkillType.Passive) { Level = 1 };
        TestDurationEffect effect = new(skill, PrimaryAttribute.AGI)
        {
            Durative = false,
            DurationTurn = 4,
            RemainDurationTurn = 4,
            ExemptionTurnReduce = 2
        };
        TestDurationEffect expiring = new(skill, PrimaryAttribute.AGI)
        {
            Durative = false,
            DurationTurn = 1,
            RemainDurationTurn = 1,
            ExemptionTurnReduce = 1
        };
        duel.Enemy.Effects.Add(effect);
        duel.Enemy.Effects.Add(expiring);

        Assert.True(duel.Queue.CheckExemption(duel.Enemy, duel.Actor, effect, false));
        Assert.Equal(2, effect.RemainDurationTurn);
        Assert.True(duel.Queue.CheckExemption(duel.Enemy, duel.Actor, expiring, false));
        Assert.Equal(0, expiring.RemainDurationTurn);
        Assert.DoesNotContain(expiring, duel.Enemy.Effects);
        Assert.Equal(1, expiring.LostCount);
    }

    [Fact]
    public void Skill_ExemptOnApply_CancelsEachEffectSeparately()
    {
        Duel duel = new();
        EmpowerExemption(duel.Enemy, PrimaryAttribute.STR);
        TestSkill skill = new(SkillType.Skill) { Level = 1 };
        RecordingEffect exempted = new(skill, PrimaryAttribute.STR) { Id = 101, ExemptOnApply = true };
        RecordingEffect landed = new(skill, PrimaryAttribute.INT) { Id = 102, ExemptOnApply = true };
        RecordingEffect manual = new(skill, PrimaryAttribute.INT) { Id = 103 };
        skill.Effects.Add(exempted);
        skill.Effects.Add(landed);
        skill.Effects.Add(manual);

        skill.OnSkillCasted(duel.Queue, duel.Actor, [duel.Enemy], []);

        Assert.Empty(exempted.Seen);
        Assert.Equal(duel.Enemy, Assert.Single(landed.Seen));
        Assert.Equal(duel.Enemy, Assert.Single(manual.Seen));
    }

    [Fact]
    public void TurnStart_ExemptionUsesEffectConfigAndRemovesExpiredEffects()
    {
        TurnBattle battle = new();
        EmpowerExemption(battle.Caster, PrimaryAttribute.STR);
        TestSkill skill = new(SkillType.Passive) { Level = 1 };
        TestDurationEffect timed = new(skill, PrimaryAttribute.STR)
        {
            Durative = true,
            Duration = 50,
            RemainDuration = 50,
            ExemptDuration = true,
            ExemptionDurationReduceMinPercent = 10,
            ExemptionDurationReduceMaxPercent = 10
        };
        TestDurationEffect expiring = new(skill, PrimaryAttribute.STR)
        {
            Durative = false,
            DurationTurn = 1,
            RemainDurationTurn = 1,
            ExemptDuration = true,
            ExemptionTurnReduce = 1
        };
        battle.Caster.Effects.Add(timed);
        battle.Caster.Effects.Add(expiring);

        battle.ResolveTurn(battle.Caster);

        Assert.Equal(45, timed.RemainDuration, 3);
        Assert.DoesNotContain(expiring, battle.Caster.Effects);
        Assert.Equal(1, expiring.LostCount);
    }

    private static void EmpowerExemption(Character character, PrimaryAttribute attribute)
    {
        character.Level = 1;
        switch (attribute)
        {
            case PrimaryAttribute.STR:
                character.InitialSTR = 1000;
                break;
            case PrimaryAttribute.AGI:
                character.InitialAGI = 1000;
                break;
            case PrimaryAttribute.INT:
                character.InitialINT = 1000;
                break;
        }
    }

    private sealed class TestDurationEffect(Skill skill, PrimaryAttribute exemptionType) : Effect(skill)
    {
        public int LostCount { get; private set; }

        public override PrimaryAttribute ExemptionType
        {
            get => exemptionType;
            set { }
        }

        public override void OnEffectLost(HookContext ctx)
        {
            LostCount++;
        }
    }

    private sealed class RecordingEffect(Skill skill, PrimaryAttribute exemptionType) : Effect(skill)
    {
        public List<Character> Seen { get; } = [];

        public override PrimaryAttribute ExemptionType
        {
            get => exemptionType;
            set { }
        }

        public override void OnSkillCasted(SkillCastContext ctx)
        {
            Seen.AddRange(ctx.Targets);
        }
    }
}
