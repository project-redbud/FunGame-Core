using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Combat;

public class DamageDebugLogTests
{
    [Fact]
    public void BeforePercentageBonus_ConvertsCoefficientAndLogsRate()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "技能专精" }.Grant(actor, queue);
        new PercentageBeforeBonusEffect(skill, 0.12).AddToCharacter(actor);

        (double dealt, DamageCalculationOptions options) = Deal(actor, enemy, queue, 100);

        Assert.Equal(112d, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） + 12（技能专精：12%） = 112 点", StringComparison.Ordinal));
        DamageRecord record = options.GetDamageRecord(DamageType.Physical, DamageResult.Normal);
        Assert.Equal(12d, record.BeforeDamageBonus.Values.Sum(), 3);
    }

    [Fact]
    public void AfterPercentageBonus_ConvertsCoefficientAndLogsRate()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "折射" }.Grant(actor, queue);
        new PercentageAfterBonusEffect(skill, -0.18).AddToCharacter(actor);

        (double dealt, DamageCalculationOptions options) = Deal(actor, enemy, queue, 100);

        Assert.Equal(82d, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） - 18（折射：-18%） = 82 点", StringComparison.Ordinal));
        DamageRecord record = options.GetDamageRecord(DamageType.Physical, DamageResult.Normal);
        Assert.Equal(-18d, record.AfterDamageBonus.Values.Sum(), 3);
    }

    [Fact]
    public void NegativePercentageReduction_LogsSignedReductionRate()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        enemy.ExPDR = -0.3;

        (double dealt, _) = Deal(actor, enemy, queue, 100);

        Assert.Equal(130d, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） + 30（减伤：-30%） = 130 点", StringComparison.Ordinal));
    }

    [Fact]
    public void CriticalDamage_LogsFullMultiplier()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        actor.ExCritRate = 10;
        double multiplier = actor.CritDMG;

        (double dealt, _) = Deal(actor, enemy, queue, 100, calculateCritical: true);

        Assert.Equal(100 * multiplier, dealt, 3);
        string expected = $"100（基础） + {100 * (multiplier - 1):0.##}（暴击：{multiplier * 100:0.##}%） = {100 * multiplier:0.##} 点";
        Assert.Contains(lines, line => line.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void MagicEfficacy_LogsFullMultiplier()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        actor.InitialINT = 100;
        TestSkill skill = new TestSkill(SkillType.Magic) { Name = "奥术", MagicBottleneck = 50 }.Grant(actor, queue);

        (double dealt, _) = Deal(actor, enemy, queue, 100, magical: true, skill: skill);

        Assert.Equal(2d, skill.MagicEfficacy, 3);
        Assert.Equal(200d, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） + 100（魔法效能：200%） = 200 点", StringComparison.Ordinal));
    }

    [Fact]
    public void IsPercentageFlag_ResetsBetweenEffects()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        TestSkill percentSkill = new TestSkill(SkillType.Skill) { Name = "百分比" }.Grant(actor, queue);
        TestSkill flatSkill = new TestSkill(SkillType.Skill) { Name = "固定" }.Grant(actor, queue);
        new PercentageBeforeBonusEffect(percentSkill, 0.1) { Priority = 10 }.AddToCharacter(actor);
        new FlatBonusEffect(flatSkill, 50) { Priority = 1 }.AddToCharacter(actor);

        (double dealt, _) = Deal(actor, enemy, queue, 100);

        Assert.Equal(160d, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） + 10（百分比：10%） + 50（固定） = 160 点", StringComparison.Ordinal));
    }

    [Fact]
    public void LegacyFlatBonus_IsNotTreatedAsPercentage()
    {
        (Character actor, Character enemy, MixGamingQueue queue, List<string> lines) = NewDuel();
        TestSkill skill = new TestSkill(SkillType.Skill) { Name = "旧特效" }.Grant(actor, queue);
        new FlatBonusEffect(skill, 0.5).AddToCharacter(actor);

        (double dealt, _) = Deal(actor, enemy, queue, 100);

        Assert.Equal(100.5, dealt, 3);
        Assert.Contains(lines, line => line.Contains("100（基础） + 0.5（旧特效） = 100.5 点", StringComparison.Ordinal));
    }

    private static (Character Actor, Character Enemy, MixGamingQueue Queue, List<string> Lines) NewDuel()
    {
        Character actor = CombatHelper.NewCharacter("Actor");
        Character enemy = CombatHelper.NewCharacter("Enemy");
        List<string> lines = [];
        MixGamingQueue queue = new([actor, enemy], lines.Add, seed: CombatHelper.Seed) { IsDebug = true };
        queue.AddCharacter(actor, 0, false);
        queue.AddCharacter(enemy, 1, false);
        return (actor, enemy, queue, lines);
    }

    private static (double Dealt, DamageCalculationOptions Options) Deal(
        Character actor, Character enemy, MixGamingQueue queue, double expected,
        bool magical = false, MagicType magicType = MagicType.Bright, Skill? skill = null, bool calculateCritical = false)
    {
        double before = enemy.HP;
        DamageCalculationOptions options = new(actor)
        {
            CalculateEvade = false,
            CalculateCritical = calculateCritical,
            TriggerEffects = true,
            Skill = skill
        };
        DamageCalculationOptions? current = options;
        int changeCount = 0;
        double final;
        DamageResult result = magical
            ? queue.CalculateMagicalDamage(actor, enemy, false, magicType, expected, out final, ref changeCount, ref current)
            : queue.CalculatePhysicalDamage(actor, enemy, false, expected, out final, ref changeCount, ref current);
        queue.DamageToEnemy(actor, enemy, final, false, magical ? DamageType.Magical : DamageType.Physical, magicType, result, current);
        return (before - enemy.HP, current!);
    }

    private sealed class FlatBonusEffect(Skill skill, double bonus) : Effect(skill)
    {
        public override string Name => Skill.Name;

        public override double AlterExpectedDamageBeforeCalculation(DamageContext ctx) => bonus;
    }

    private sealed class PercentageBeforeBonusEffect(Skill skill, double coefficient) : Effect(skill)
    {
        public override string Name => Skill.Name;

        public override double AlterExpectedDamageBeforeCalculation(DamageContext ctx)
        {
            ctx.IsPercentage = true;
            return coefficient;
        }
    }

    private sealed class PercentageAfterBonusEffect(Skill skill, double coefficient) : Effect(skill)
    {
        public override string Name => Skill.Name;

        public override AlterActualDamageResult AlterActualDamageAfterCalculation(DamageContext ctx)
        {
            ctx.IsPercentage = true;
            return new() { DamageDelta = coefficient };
        }
    }
}
