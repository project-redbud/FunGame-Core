using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Tests.Queue;

public class ChainActionLogTests
{
    [Fact]
    public void ConfirmChainAction_LogsConfirmationAndCoordinatedAttackOnce()
    {
        BattleFixture f = new();
        f.DuringTurn(() =>
        {
            ChainActionRequest request = f.Submit(f.B);
            Assert.True(f.Queue.ConfirmChainAction(f.A, request.Id).IsSuccess);
        });

        const string confirm = "[ A ] 已同意 [ B ] 的协同行动申请。";
        const string attack = "[ B ] 由 [ A ] 协调，对 [ D ] 发起了普通攻击！";
        Assert.Equal(1, f.Lines.Count(line => line == confirm));
        Assert.Equal(1, f.Lines.Count(line => line == attack));

        ActionRecord confirmation = f.Queue.LastRound.Actions.Single(a => a.ActionType == CharacterActionType.ChainAction);
        ActionRecord execution = f.Queue.LastRound.Actions.Single(a => a.Actor == f.B);
        Assert.Contains(confirm, confirmation.Messages);
        Assert.DoesNotContain(confirm, f.Queue.LastRound.OtherMessages);
        Assert.Same(f.A, execution.TurnActor);
        Assert.Equal(1, CountOccurrences(f.Queue.LastRound.ToString(), confirm));
    }

    [Fact]
    public void MainLoop_ConfirmedChainAction_LogsConfirmationAndAttackOnce()
    {
        BattleFixture f = new();
        f.Queue.TurnStartEvent += ctx => { f.Submit(f.B); return true; };
        int decisions = 0;
        f.Queue.DecideActionEvent += ctx => ++decisions == 1 ? CharacterActionType.ChainAction : CharacterActionType.EndTurn;
        f.Queue.SelectChainActionEvent += (_, pending) => pending.Single().Id;

        f.Run(f.A);

        const string confirm = "[ A ] 已同意 [ B ] 的协同行动申请。";
        const string attack = "[ B ] 由 [ A ] 协调，对 [ D ] 发起了普通攻击！";
        Assert.Equal(1, f.Lines.Count(line => line == confirm));
        Assert.Equal(1, f.Lines.Count(line => line == attack));
        ActionRecord confirmation = Assert.Single(f.Queue.LastRound.Actions, a => a.ActionType == CharacterActionType.ChainAction);
        Assert.True(confirmation.IsSuccess);
        Assert.Contains(confirm, confirmation.Messages);
        Assert.DoesNotContain(confirm, f.Queue.LastRound.OtherMessages);
        Assert.Equal(1, CountOccurrences(f.Queue.LastRound.ToString(), confirm));
    }

    [Fact]
    public void ConfirmChainAction_ValidationFailureLogsReasonToOutputAndArchive()
    {
        BattleFixture f = new();
        const string failure = "协作方决策点或配额不足。";
        const string expected = $"[ A ] 协同行动失败：{failure}";
        f.DuringTurn(() =>
        {
            ChainActionRequest request = f.Submit(f.B);
            f.Points(f.B).CurrentDecisionPoints = 0;

            ChainActionResult result = f.Queue.ConfirmChainAction(f.A, request.Id);

            Assert.False(result.IsSuccess);
            Assert.Equal(failure, result.FailReason);
            Assert.Contains(expected, f.Lines);
            Assert.Contains(expected, f.Queue.LastRound.OtherMessages);
        });
        Assert.Equal(1, f.Lines.Count(line => line == expected));
    }

    [Fact]
    public void MainLoop_UnselectedChainAction_LogsFailure()
    {
        BattleFixture f = new();
        f.Queue.TurnStartEvent += ctx => { f.Submit(f.B); return true; };
        int decisions = 0;
        f.Queue.DecideActionEvent += ctx => ++decisions == 1 ? CharacterActionType.ChainAction : CharacterActionType.EndTurn;

        f.Run(f.A);

        const string failure = "没有选择可执行的协同行动申请。";
        const string expected = $"[ A ] 协同行动失败：{failure}";
        Assert.Contains(expected, f.Lines);
        Assert.Contains(expected, f.Queue.LastRound.OtherMessages);
        ActionRecord action = Assert.Single(f.Queue.LastRound.Actions, a => a.ActionType == CharacterActionType.ChainAction);
        Assert.False(action.IsSuccess);
        Assert.Equal(failure, action.FailReason);
    }

    [Fact]
    public void ChainSkillExecution_LogIncludesCoordinator()
    {
        BattleFixture f = new();
        Skill skill = f.NewSkill(SkillType.Skill, f.B);
        f.DuringTurn(() =>
        {
            ChainActionRequest request = f.Submit(f.B, CharacterActionType.CastSkill, skill);
            Assert.True(f.Queue.ConfirmChainAction(f.A, request.Id).IsSuccess);
        });

        Assert.Contains("[ B ] 由 [ A ] 协调，消耗了 0 点能量，释放了 [ Skill ]！", f.Lines);
        ActionRecord execution = f.Queue.LastRound.Actions.Single(a => a.Actor == f.B);
        Assert.Equal(CharacterActionType.CastSkill, execution.ActionType);
        Assert.Same(f.A, execution.TurnActor);
    }

    [Fact]
    public void ChainItemExecution_LogIncludesCoordinator()
    {
        BattleFixture f = new();
        Skill skill = f.NewSkill(SkillType.Item, f.B);
        Item item = new() { Name = "药剂", RemainUseTimes = 1, IsReduceTimesAfterUse = true };
        item.Skills.Active = skill;
        f.B.Items.Add(item);
        f.DuringTurn(() =>
        {
            ChainActionRequest? request = f.Queue.SubmitChainAction(f.A, f.B, CharacterActionType.UseItem, [f.D], out string reason, item: item);
            Assert.True(request != null, reason);
            Assert.True(f.Queue.ConfirmChainAction(f.A, request.Id).IsSuccess);
        });

        Assert.Contains("[ B ] 由 [ A ] 协调，使用了物品 [ 药剂 ]！", f.Lines);
        Assert.Contains("[ B ] 由 [ A ] 协调，释放了物品技能 [ Item ]！", f.Lines);
    }

    [Fact]
    public void ChainMagicRelease_LogIncludesCoordinator()
    {
        BattleFixture f = new();
        Skill magic = f.NewSkill(SkillType.Magic, f.B);
        f.DuringTurn(() =>
        {
            ChainActionRequest request = f.Submit(f.B, CharacterActionType.PreCastSkill, magic);
            Assert.True(f.Queue.ConfirmChainAction(f.A, request.Id).IsCasting);
        });
        f.Lines.Clear();

        f.MakeNext(f.B);
        f.Run(f.B);

        Assert.Contains("[ B ] 由 [ A ] 协调，消耗了 0 点魔法值，释放了 [ Magic ]！", f.Lines);
    }

    [Fact]
    public void AiTurn_AutoChain_LogsConfirmationAndExecution()
    {
        BattleFixture f = new(continuous: true);
        f.Queue.SetCharactersToAIControl(false, false, [f.A, f.B, f.C]);

        f.Run(f.A);

        Assert.Contains("[ A ] 已同意 [ B ] 的协同行动申请。", f.Lines);
        Assert.Contains("[ A ] 已同意 [ C ] 的协同行动申请。", f.Lines);
        Assert.Contains(f.Lines, line => line.StartsWith("[ B ] 由 [ A ] 协调，", StringComparison.Ordinal));
        Assert.Equal(
            f.Queue.LastRound.Actions.Count(a => a.ActionType == CharacterActionType.ChainAction),
            f.Lines.Count(line => line.StartsWith("[ A ] 已同意 ", StringComparison.Ordinal)));
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0, index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}
