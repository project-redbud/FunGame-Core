using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class EnergyRecoveryTests
{
    [Fact]
    public void TimeLapse_RecoversEnergyAtEnergyRecoveryRate()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 2.5;
        character.EP = 10;
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 4, false);

        double elapsed = queue.TimeLapse();

        Assert.Equal(4d, elapsed, 3);
        Assert.Equal(20d, character.EP, 3);
    }

    [Fact]
    public void TimeLapse_ClampsEnergyRecoveryToMaxEP()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 5;
        character.EP = character.GameplayEquilibriumConstant.MaxEP - 3;
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 2, false);

        queue.TimeLapse();

        Assert.Equal(character.GameplayEquilibriumConstant.MaxEP, character.EP, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void TimeLapse_NonPositiveERDoesNotChangeEnergy(double er)
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = er;
        character.EP = 10;
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 3, false);

        queue.TimeLapse();

        Assert.Equal(10d, character.EP, 3);
    }

    [Fact]
    public void TimeLapse_HookCanOverrideEnergyRecovery()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 1;
        character.EP = 10;
        RecoveryProbeEffect effect = new(new TestSkill(SkillType.Passive) { Level = 1 })
        {
            Result = new BeforeApplyRecoveryResult { EROverride = 7.5 }
        };
        character.Effects.Add(effect);
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 2, false);

        queue.TimeLapse();

        Assert.Equal(17.5, character.EP, 3);
        Assert.Equal(2d, effect.SeenER, 3);
    }

    [Fact]
    public void TimeLapse_HookCanCancelEnergyRecovery()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 2;
        character.EP = 10;
        RecoveryProbeEffect effect = new(new TestSkill(SkillType.Passive) { Level = 1 })
        {
            Result = new BeforeApplyRecoveryResult { CancelRecovery = true }
        };
        character.Effects.Add(effect);
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 2, false);

        queue.TimeLapse();

        Assert.Equal(10d, character.EP, 3);
    }

    [Fact]
    public void TimeLapse_HookEnergyOverrideIsClampedToMaxEP()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 1;
        character.EP = 0;
        RecoveryProbeEffect effect = new(new TestSkill(SkillType.Passive) { Level = 1 })
        {
            Result = new BeforeApplyRecoveryResult { EROverride = 9999 }
        };
        character.Effects.Add(effect);
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 1, false);

        queue.TimeLapse();

        Assert.Equal(character.GameplayEquilibriumConstant.MaxEP, character.EP, 3);
    }

    [Fact]
    public void Checkpoint_RecordsEnergyRecoveryRate()
    {
        Character character = QueueTestHelper.NewCharacter("A");
        character.ER = 2.75;
        MixGamingQueue queue = QueueTestHelper.NewMix(character);
        queue.AddCharacter(character, 0, false);

        Assert.NotNull(queue.NextCharacter());

        CharacterStateSnapshot snapshot = Assert.Single(queue.LastRound.Checkpoint!);
        Assert.Equal(2.75, snapshot.ER, 3);
        Assert.Equal("2.75", snapshot.Attributes["能量回复"]);
    }

    private sealed class RecoveryProbeEffect(Skill skill) : Effect(skill)
    {
        public BeforeApplyRecoveryResult Result { get; init; }

        public double SeenER { get; private set; }

        public override BeforeApplyRecoveryResult BeforeApplyRecoveryAtTimeLapsing(TimeLapseContext ctx)
        {
            SeenER = ctx.ER;
            return Result;
        }
    }
}
