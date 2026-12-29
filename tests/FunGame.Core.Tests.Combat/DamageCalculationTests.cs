using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Tests.Combat;

public class DamageCalculationTests
{
    [Fact]
    public void Physical_DefenseReducesDamageAfterPenetration()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;

        (DamageResult result, double damage) = duel.Physical(1000);

        Assert.Equal(DamageResult.Normal, result);
        Assert.Equal(1000d * (1 - Reduction(duel, duel.Enemy.DEF)), damage, 3);
        Assert.True(damage < 1000);
    }

    [Fact]
    public void Physical_FullPenetrationRemovesDefenseReduction()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;
        duel.Actor.PhysicalPenetration = 1;

        (DamageResult result, double damage) = duel.Physical(1000);

        Assert.Equal(DamageResult.Normal, result);
        Assert.Equal(1000d, damage, 3);
    }

    [Fact]
    public void Physical_CriticalMultipliesPostReductionDamage()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;
        duel.Actor.ExCritRate = 10;

        (DamageResult result, double damage) = duel.Physical(1000, critical: true);

        Assert.Equal(DamageResult.Critical, result);
        double baseDamage = 1000d * (1 - Reduction(duel, duel.Enemy.DEF));
        Assert.Equal(baseDamage * duel.Actor.CritDMG, damage, 3);
    }

    [Fact]
    public void Physical_CriticalIsSkippedWhenCritRateIsZero()
    {
        Duel duel = new();
        duel.Actor.ExCritRate = -1;
        Assert.Equal(0d, duel.Actor.CritRate, 3);

        (DamageResult result, double _) = duel.Physical(100, critical: true);

        Assert.Equal(DamageResult.Normal, result);
    }

    [Fact]
    public void NormalAttack_CanBeEvaded()
    {
        Duel duel = new();
        duel.Enemy.ExEvadeRate = 10;

        (DamageResult result, double damage) = duel.Physical(100, isNormalAttack: true, evade: true);

        Assert.Equal(DamageResult.Evaded, result);
        Assert.Equal(0d, damage, 3);
    }

    [Fact]
    public void EvadeCheck_OnlyAppliesToNormalAttacks()
    {
        Duel duel = new();
        duel.Enemy.ExEvadeRate = 10;

        (DamageResult result, double damage) = duel.Physical(100, isNormalAttack: false, evade: true);

        Assert.Equal(DamageResult.Normal, result);
        Assert.True(damage > 0);
    }

    [Fact]
    public void EvadeCheck_CanBeIgnoredByEffect()
    {
        Duel duel = new();
        duel.Enemy.ExEvadeRate = 10;
        Skill skill = new TestSkill(SkillType.Passive).Grant(duel.Actor, duel.Queue);
        new EvadeIgnoreEffect(skill).AddToCharacter(duel.Actor);

        (DamageResult result, double damage) = duel.Physical(100, isNormalAttack: true, evade: true, triggerEffects: true);

        Assert.Equal(DamageResult.Normal, result);
        Assert.True(damage > 0);
    }

    [Fact]
    public void Magical_UsesResistanceOfTheGivenMagicType()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = .5;

        (DamageResult result, double damage) = duel.Magical(1000, MagicType.Bright);

        Assert.Equal(DamageResult.Normal, result);
        Assert.Equal(500d, damage, 3);
    }

    [Fact]
    public void Magical_OtherMagicTypesAreUnaffected()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = .5;

        (DamageResult _, double damage) = duel.Magical(1000, MagicType.Shadow);

        Assert.Equal(1000d, damage, 3);
    }

    [Fact]
    public void Magical_PenetrationReducesResistance()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = .5;
        duel.Actor.MagicalPenetration = .5;

        (DamageResult _, double damage) = duel.Magical(1000, MagicType.Bright);

        Assert.Equal(750d, damage, 3);
    }

    [Fact]
    public void EffectHooks_AddBonusBeforeReduction()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;
        Skill skill = new TestSkill(SkillType.Passive).Grant(duel.Actor, duel.Queue);
        new FlatDamageBonusEffect(skill, 200).AddToCharacter(duel.Actor);

        (DamageResult _, double withBonus) = duel.Physical(1000, triggerEffects: true);
        (DamageResult _, double withoutBonus) = duel.Physical(1000);

        double reduction = Reduction(duel, duel.Enemy.DEF);
        Assert.Equal(200d * (1 - reduction), withBonus - withoutBonus, 3);
    }

    [Fact]
    public void EffectHooks_CanRedirectPhysicalDamageIntoMagical()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;
        duel.Enemy.MDF[MagicType.Bright] = .25;
        Skill skill = new TestSkill(SkillType.Passive).Grant(duel.Actor, duel.Queue);
        new DamageTypeOverrideEffect(skill, DamageType.Magical, MagicType.Bright).AddToCharacter(duel.Actor);

        (DamageResult _, double damage) = duel.Physical(1000, triggerEffects: true);

        Assert.Equal(750d, damage, 3);
    }

    [Fact]
    public void EffectHooks_AreIgnoredWhenTriggerEffectsIsOff()
    {
        Duel duel = new();
        Skill skill = new TestSkill(SkillType.Passive).Grant(duel.Actor, duel.Queue);
        new FlatDamageBonusEffect(skill, 200).AddToCharacter(duel.Actor);

        (DamageResult _, double damage) = duel.Physical(1000);

        Assert.Equal(1000d, damage, 3);
    }

    [Fact]
    public void Physical_DEFPenetrationPercentageAndFlatReduceArmorBeforePdr()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 100;
        duel.Actor.DEFPenetrationPercentage = .5;
        duel.Actor.DEFPenetration = 20;

        (DamageResult result, double damage) = duel.Physical(1000);

        Assert.Equal(DamageResult.Normal, result);
        double effectiveDEF = 100 * (1 - .5) - 20;
        Assert.Equal(1000d * (1 - Reduction(duel, effectiveDEF)), damage, 3);
    }

    [Fact]
    public void Physical_DEFPenetrationClampsEffectiveArmorAtZero()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 10;
        duel.Actor.DEFPenetration = 100;

        (DamageResult _, double damage) = duel.Physical(1000);

        Assert.Equal(1000d, damage, 3);
    }

    [Fact]
    public void Physical_PenetrationPiercesPdrIncludingExPdr()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 240;
        duel.Enemy.ExPDR = .2;
        duel.Actor.PhysicalPenetration = .5;

        (DamageResult _, double damage) = duel.Physical(1000);

        Assert.Equal(650d, damage, 3);
    }

    [Fact]
    public void Physical_NegativeExPdrIncreasesDamage()
    {
        Duel duel = new();
        duel.Enemy.ExPDR = -.5;

        (DamageResult _, double damage) = duel.Physical(1000);

        Assert.Equal(1500d, damage, 3);
    }

    [Fact]
    public void Physical_FPDRIsAppliedAfterPercentageReductionAndFloorsAtZero()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 240;
        duel.Enemy.FPDR = 100;

        (DamageResult _, double damage) = duel.Physical(1000);
        Assert.Equal(400d, damage, 3);

        duel.Enemy.FPDR = 10000;
        (DamageResult _, double floored) = duel.Physical(1000);
        Assert.Equal(0d, floored, 3);
    }

    [Fact]
    public void Physical_NegativeFPDRIncreasesDamage()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 240;
        duel.Enemy.FPDR = -100;

        (DamageResult _, double damage) = duel.Physical(1000);

        Assert.Equal(600d, damage, 3);
    }

    [Fact]
    public void Physical_CriticalMultipliesPostFixedReductionDamage()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 240;
        duel.Enemy.FPDR = 100;
        duel.Actor.ExCritRate = 10;

        (DamageResult result, double damage) = duel.Physical(1000, critical: true);

        Assert.Equal(DamageResult.Critical, result);
        Assert.Equal((500d - 100) * duel.Actor.CritDMG, damage, 3);
    }

    [Fact]
    public void Magical_FMDRIsAppliedAfterResistanceReduction()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = .5;
        duel.Enemy.FMDR = 100;

        (DamageResult _, double damage) = duel.Magical(1000, MagicType.Bright);
        Assert.Equal(400d, damage, 3);

        duel.Enemy.FMDR = 10000;
        (DamageResult _, double floored) = duel.Magical(1000, MagicType.Bright);
        Assert.Equal(0d, floored, 3);
    }

    [Fact]
    public void Magical_NegativeFMDRIncreasesDamage()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = .5;
        duel.Enemy.FMDR = -100;

        (DamageResult _, double damage) = duel.Magical(1000, MagicType.Bright);

        Assert.Equal(600d, damage, 3);
    }

    [Fact]
    public void Magical_NegativeResistanceIncreasesDamage()
    {
        Duel duel = new();
        duel.Enemy.MDF[MagicType.Bright] = -.5;

        (DamageResult _, double damage) = duel.Magical(1000, MagicType.Bright);

        Assert.Equal(1500d, damage, 3);
    }

    [Fact]
    public void CalculateReductionDisabled_SkipsPercentageAndFixedReduction()
    {
        Duel duel = new();
        duel.Enemy.InitialDEF = 240;
        duel.Enemy.FPDR = 100;
        DamageCalculationOptions options = new(duel.Actor)
        {
            CalculateEvade = false,
            CalculateCritical = false,
            CalculateReduction = false
        };
        int changeCount = 0;
        DamageCalculationOptions? current = options;

        DamageResult result = duel.Queue.CalculatePhysicalDamage(duel.Actor, duel.Enemy, false, 1000, out double damage, ref changeCount, ref current);

        Assert.Equal(DamageResult.Normal, result);
        Assert.Equal(1000d, damage, 3);
    }

    private static double Reduction(Duel duel, double defense) => defense / (defense + duel.DefenseReductionFactor);
}
