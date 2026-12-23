using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.EffectResult;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class HookContextAdvancedQueueTests
{
    [Fact]
    public void MoveContext_CarriesOriginGrid()
    {
        BattleFixture fixture = new(mapMode: true);
        MoveContext? ctx = null;
        fixture.Queue.CharacterMoveEvent += captured => ctx = captured;
        Grid origin = fixture.Queue.Map![0, 0]!;
        Grid target = fixture.Queue.Map[1, 0]!;

        bool moved = fixture.Queue.CharacterMove(fixture.A, fixture.Points(fixture.A), target, origin);

        Assert.True(moved);
        Assert.NotNull(ctx);
        Assert.Same(origin, ctx.OriginGrid);
        Assert.Same(target, ctx.Target);
    }

    [Fact]
    public void SkillCastContext_ChainCast_CarriesChainOwnershipAndStages()
    {
        BattleFixture fixture = new();
        Skill magic = fixture.NewSkill(SkillType.Magic, fixture.B);
        magic.CastTime = 5;
        magic.MPCost = 10;
        Skill probeSkill = fixture.NewSkill(SkillType.Passive, fixture.B);
        ChainCastProbeEffect probe = new(probeSkill);
        magic.Effects.Add(probe);
        probe.AddToCharacter(fixture.B);
        SkillCastContext? preCastEvent = null;
        SkillCastContext? castEvent = null;
        fixture.Queue.CharacterPreCastSkillEvent += ctx => preCastEvent = ctx;
        fixture.Queue.CharacterCastSkillEvent += ctx => castEvent = ctx;
        Guid? requestId = null;

        fixture.DuringTurn(() =>
        {
            ChainActionRequest request = fixture.Submit(fixture.B, CharacterActionType.PreCastSkill, magic);
            requestId = request.Id;
            Assert.True(fixture.Queue.ConfirmChainAction(fixture.A, request.Id).IsCasting);
        });

        Assert.NotNull(preCastEvent);
        Assert.Equal(SkillCastStage.PreCast, preCastEvent.Stage);
        Assert.True(preCastEvent.IsChainCast);
        Assert.Same(fixture.A, preCastEvent.TurnActor);
        Assert.Equal(requestId, preCastEvent.ChainActionRequestId);
        Assert.Same(magic, preCastEvent.Skill);
        Assert.Equal(magic.RealCastTime, preCastEvent.RemainingCastTime!.Value, 3);
        AssertCastStage(probe, "OnSkillCasting", SkillCastStage.Casting, magic.RealCastTime, magic, fixture.A, true, requestId);
        AssertCastStage(probe, "AfterCharacterStartCasting", SkillCastStage.Casting, magic.RealCastTime, magic, fixture.A, true, requestId);

        probe.Entries.Clear();
        fixture.MakeNext(fixture.B);
        fixture.Run(fixture.B);

        Assert.NotNull(castEvent);
        Assert.Equal(SkillCastStage.OnCasted, castEvent.Stage);
        Assert.True(castEvent.IsChainCast);
        Assert.Same(fixture.A, castEvent.TurnActor);
        Assert.Equal(requestId, castEvent.ChainActionRequestId);
        Assert.Same(magic, castEvent.Skill);
        Assert.Null(castEvent.RemainingCastTime);
        AssertCastStage(probe, "BeforeSkillCasted", SkillCastStage.BeforeCasted, null, magic, fixture.A, true, requestId);
        AssertCastStage(probe, "OnSkillCasted", SkillCastStage.OnCasted, null, magic, fixture.A, true, requestId);
        AssertCastStage(probe, "AfterSkillCasted", SkillCastStage.AfterCasted, null, magic, fixture.A, true, requestId);
        AssertCastStage(probe, "AfterCharacterCastSkill", SkillCastStage.AfterCasted, null, magic, fixture.A, true, requestId);
    }

    [Fact]
    public void SkillCastContext_Interrupted_CarriesStageAndRemainingTime()
    {
        BattleFixture fixture = new();
        Skill magic = fixture.NewSkill(SkillType.Magic, fixture.B);
        magic.CastTime = 5;
        magic.MPCost = 10;
        Skill probeSkill = fixture.NewSkill(SkillType.Passive, fixture.B);
        SkillCastProbeEffect probe = new(probeSkill);
        probe.AddToCharacter(fixture.B);
        SkillCastContext? hostInterrupt = null;
        fixture.Queue.InterruptCastingEvent += ctx => hostInterrupt = ctx;
        fixture.Queue.AddCharacter(fixture.A, 10, false);
        fixture.Queue.AddCharacter(fixture.B, 0, false);
        GamingQueue.DecideActionEventHandler decide = ctx => CharacterActionType.PreCastSkill;
        GamingQueue.SelectSkillEventHandler select = ctx => magic;
        GamingQueue.SelectSkillTargetsEventHandler targets = ctx => [fixture.D];
        fixture.Queue.DecideActionEvent += decide;
        fixture.Queue.SelectSkillEvent += select;
        fixture.Queue.SelectSkillTargetsEvent += targets;
        try
        {
            fixture.Run(fixture.B);
        }
        finally
        {
            fixture.Queue.DecideActionEvent -= decide;
            fixture.Queue.SelectSkillEvent -= select;
            fixture.Queue.SelectSkillTargetsEvent -= targets;
        }
        probe.Entries.Clear();

        fixture.Queue.InterruptCasting(fixture.B, fixture.D);

        Assert.NotNull(hostInterrupt);
        Assert.Equal(SkillCastStage.Interrupted, hostInterrupt.Stage);
        Assert.Same(magic, hostInterrupt.Skill);
        Assert.True(hostInterrupt.RemainingCastTime.HasValue);
        Assert.True(hostInterrupt.RemainingCastTime.Value > 0);
        Assert.Equal(2, probe.Entries.Count);
        Assert.All(probe.Entries, entry =>
        {
            Assert.Equal(SkillCastStage.Interrupted, entry.Ctx.Stage);
            Assert.Equal(hostInterrupt.RemainingCastTime, entry.Ctx.RemainingCastTime);
            Assert.Same(magic, entry.Ctx.Skill);
            Assert.False(entry.Ctx.IsChainCast);
        });
    }

    private static void AssertCastStage(ChainCastProbeEffect probe, string hook, SkillCastStage stage, double? remaining, Skill skill, Character turnActor, bool isChainCast, Guid? requestId)
    {
        SkillCastContext ctx = Assert.Single(probe.Entries, entry => entry.Hook == hook).Ctx;
        Assert.Equal(stage, ctx.Stage);
        if (remaining.HasValue) Assert.Equal(remaining.Value, ctx.RemainingCastTime!.Value, 3);
        else Assert.Null(ctx.RemainingCastTime);
        Assert.Same(skill, ctx.Skill);
        Assert.Same(turnActor, ctx.TurnActor);
        Assert.Equal(isChainCast, ctx.IsChainCast);
        Assert.Equal(requestId, ctx.ChainActionRequestId);
    }
}

internal sealed class ChainCastProbeEffect(Skill skill) : Effect(skill)
{
    public List<(string Hook, SkillCastContext Ctx)> Entries { get; } = [];

    public override void OnSkillCasting(SkillCastContext ctx) => Entries.Add(("OnSkillCasting", ctx));
    public override void AfterCharacterStartCasting(SkillCastContext ctx) => Entries.Add(("AfterCharacterStartCasting", ctx));
    public override void BeforeSkillCasted(SkillCastContext ctx) => Entries.Add(("BeforeSkillCasted", ctx));
    public override void OnSkillCasted(SkillCastContext ctx) => Entries.Add(("OnSkillCasted", ctx));
    public override void AfterSkillCasted(SkillCastContext ctx) => Entries.Add(("AfterSkillCasted", ctx));
    public override void AfterCharacterCastSkill(SkillCastContext ctx) => Entries.Add(("AfterCharacterCastSkill", ctx));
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
