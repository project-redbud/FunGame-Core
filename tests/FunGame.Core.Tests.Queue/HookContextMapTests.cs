using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Tests.Queue;

public class HookContextMapTests
{
    [Fact]
    public void DeathContext_CarriesDeathGridAndLastDamage()
    {
        BattleFixture fixture = new(mapMode: true);
        DeathContext? ctx = null;
        fixture.Queue.CharacterDeathEvent += c => { ctx = c; return true; };
        DamageCalculationOptions options = new(fixture.A);

        fixture.Queue.DamageToEnemy(fixture.A, fixture.D, fixture.D.MaxHP + 100, false, DamageType.Physical, MagicType.None, DamageResult.Normal, options);

        Assert.NotNull(ctx);
        Assert.Same(fixture.Queue.Map![4, 0], ctx.DeathGrid);
        Assert.NotNull(ctx.KillingBlow);
        Assert.Same(fixture.A, ctx.KillingBlow.Attacker);
        Assert.True(ctx.KillingBlow.ActualDamage > 0);
    }

    [Fact]
    public void ChainActionContext_CarriesRequestAndFrame()
    {
        BattleFixture f = new();
        Skill magic = f.NewSkill(SkillType.Magic, f.B);
        magic.MPCost = 10;
        ChainHookProbeEffect probe = new(f.NewSkill(SkillType.Passive, f.B));
        probe.AddToCharacter(f.B);

        f.DuringTurn(() => Assert.True(f.Queue.ConfirmChainAction(f.A, f.Submit(f.B, CharacterActionType.PreCastSkill, magic).Id).IsCasting));

        ActionContext chainStart = Assert.Single(probe.Starts);
        Assert.Equal(CharacterActionType.PreCastSkill, chainStart.ActionType);
        Assert.Same(magic, chainStart.Skill);
        Assert.Same(f.A, chainStart.TurnActor);
        Assert.Contains(f.D, chainStart.Targets);
        Assert.NotNull(chainStart.ChainActionRequestId);
        Assert.NotNull(chainStart.Frame);
        Assert.Equal(CharacterActionType.PreCastSkill, chainStart.Frame.ActionType);
        Assert.Same(magic, chainStart.Frame.Skill);
        Assert.Same(f.A, chainStart.Frame.TurnActor);
        Assert.Equal(chainStart.ChainActionRequestId, chainStart.Frame.ChainActionRequestId);
        Assert.Contains(f.D, chainStart.Frame.Targets);

        ActionContext chainTaken = Assert.Single(probe.Takens, c => c.ActionType == CharacterActionType.PreCastSkill);
        Assert.Same(magic, chainTaken.Skill);
        Assert.Same(f.A, chainTaken.TurnActor);
        Assert.Equal(chainStart.ChainActionRequestId, chainTaken.ChainActionRequestId);

        probe.Starts.Clear();
        probe.Takens.Clear();
        probe.Decisions.Clear();
        f.MakeNext(f.B);
        f.Run(f.B);

        ActionContext settleStart = Assert.Single(probe.Starts);
        Assert.Equal(CharacterActionType.CastSkill, settleStart.ActionType);
        Assert.Same(f.A, settleStart.TurnActor);
        Assert.Equal(chainStart.ChainActionRequestId, settleStart.ChainActionRequestId);
        Assert.NotNull(settleStart.Frame);
        Assert.Equal(CharacterActionType.CastSkill, settleStart.Frame.ActionType);
        Assert.Same(f.A, settleStart.Frame.TurnActor);

        ActionContext settlement = Assert.Single(probe.Takens, c => c.ActionType == CharacterActionType.CastSkill);
        Assert.Equal(CharacterActionType.CastSkill, settlement.ActionType);
        Assert.Same(magic, settlement.Skill);
        Assert.Same(f.A, settlement.TurnActor);
        Assert.Contains(f.D, settlement.Targets);
        Assert.Equal(chainStart.ChainActionRequestId, settlement.ChainActionRequestId);
        Assert.NotNull(settlement.Frame);
        Assert.Same(magic, settlement.Frame.Skill);
        Assert.Equal(chainStart.ChainActionRequestId, settlement.Frame.ChainActionRequestId);
    }

    private sealed class ChainHookProbeEffect(Skill skill) : Effect(skill)
    {
        public List<ActionContext> Starts { get; } = [];
        public List<ActionContext> Takens { get; } = [];
        public List<ActionContext> Decisions { get; } = [];

        public override void OnCharacterActionStart(ActionContext ctx) => Starts.Add(ctx);
        public override void OnCharacterActionTaken(ActionContext ctx) => Takens.Add(ctx);
        public override void OnCharacterDecisionCompleted(ActionContext ctx) => Decisions.Add(ctx);
    }
}
