using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class ActionQueueTests
{
    [Fact]
    public void InitActionQueue_OrdersBySpeedDescending()
    {
        Character fast = QueueTestHelper.NewCharacter("fast", spd: 300);
        Character normal = QueueTestHelper.NewCharacter("normal", spd: 200);
        Character slow = QueueTestHelper.NewCharacter("slow", spd: 100);
        Character slower = QueueTestHelper.NewCharacter("slower", spd: 50);

        MixGamingQueue queue = QueueTestHelper.NewMix(fast, normal, slow, slower);
        Assert.Empty(queue.Queue);

        queue.InitActionQueue();

        Assert.Equal(new[] { fast, normal, slow, slower }, queue.Queue);
        Assert.Equal(0d, queue.HardnessTime[fast], 3);
        Assert.Equal(.1, queue.HardnessTime[normal], 3);
        Assert.Equal(.2, queue.HardnessTime[slow], 3);
        Assert.Equal(.3, queue.HardnessTime[slower], 3);
    }

    [Fact]
    public void InitActionQueue_SameSeedProducesSameOrder()
    {
        static string[] Order()
        {
            MixGamingQueue queue = QueueTestHelper.NewMix([.. QueueTestHelper.NewCharacters("A", "B", "C", "D")]);
            queue.InitActionQueue();
            return [.. queue.Queue.Select(c => c.Name)];
        }

        Assert.Equal(Order(), Order());
    }

    [Fact]
    public void InitCharacters_SameSeedDerivesSameCharacterGuids()
    {
        static (Guid[] Guids, MixGamingQueue Queue) Create(int seed)
        {
            List<Character> characters = QueueTestHelper.NewCharacters("A", "B", "C", "D");
            MixGamingQueue queue = new(characters, _ => { }, seed: seed);
            return ([.. characters.Select(c => c.Guid)], queue);
        }

        (Guid[] firstGuids, MixGamingQueue firstQueue) = Create(20261114);
        (Guid[] secondGuids, MixGamingQueue secondQueue) = Create(20261114);

        Assert.Equal<IEnumerable<Guid>>(firstGuids, secondGuids);
        Assert.Equal(4, firstGuids.Distinct().Count());
        Assert.All(firstGuids, guid => Assert.True(firstQueue.Original.ContainsKey(guid)));
        Assert.All(secondGuids, guid => Assert.True(secondQueue.Original.ContainsKey(guid)));
    }

    [Fact]
    public void InitCharacters_DifferentSeedDerivesDifferentCharacterGuids()
    {
        List<Character> firstCharacters = QueueTestHelper.NewCharacters("A", "B", "C", "D");
        List<Character> secondCharacters = QueueTestHelper.NewCharacters("A", "B", "C", "D");
        MixGamingQueue first = new(firstCharacters, _ => { }, seed: 20261114);
        MixGamingQueue second = new(secondCharacters, _ => { }, seed: 20261115);

        for (int index = 0; index < firstCharacters.Count; index++)
            Assert.NotEqual(firstCharacters[index].Guid, secondCharacters[index].Guid);
    }

    [Fact]
    public void InitCharacters_WithoutGuidRegenerationPreservesGuidAndConsumesOrdinal()
    {
        List<Character> generatedCharacters = QueueTestHelper.NewCharacters("A", "B");
        MixGamingQueue generated = new(generatedCharacters, _ => { }, seed: QueueTestHelper.Seed);
        Guid[] generatedGuids = [.. generatedCharacters.Select(c => c.Guid)];

        List<Character> preservedCharacters = QueueTestHelper.NewCharacters("C", "D");
        for (int index = 0; index < preservedCharacters.Count; index++) preservedCharacters[index].Guid = generatedGuids[index];
        MixGamingQueue preserved = new(_ => { }, seed: QueueTestHelper.Seed);
        preserved.InitCharacters(preservedCharacters, regenerateGuids: false);

        Assert.Equal<IEnumerable<Guid>>(generatedGuids, preservedCharacters.Select(c => c.Guid));
        Guid nextGenerated = generated.AllocateCharacterGuid();
        Guid nextPreserved = preserved.AllocateCharacterGuid();
        Assert.Equal(nextGenerated, nextPreserved);
        Assert.DoesNotContain(nextGenerated, generatedGuids);
    }

    [Fact]
    public void AllocateCharacterGuid_SameSeedProducesFixedSequence()
    {
        static Guid[] Allocate(int seed)
        {
            MixGamingQueue queue = new(_ => { }, seed: seed);
            return [queue.AllocateCharacterGuid(), queue.AllocateCharacterGuid(), queue.AllocateCharacterGuid()];
        }

        Guid[] first = Allocate(QueueTestHelper.Seed);
        Guid[] second = Allocate(QueueTestHelper.Seed);

        Assert.Equal<IEnumerable<Guid>>(first, second);
        Assert.Equal(3, first.Distinct().Count());
        // 固定跨进程派生结果，防止改用带进程随机化的哈希或随机源
        Assert.Equal(Guid.Parse("77ebb48a-b334-15f9-dcd0-f5edc545aecf"), first[0]);
    }

    [Fact]
    public void AddCharacter_AssignsDeterministicIdentityToRuntimeCharacter()
    {
        static Guid AddRuntimeCharacter()
        {
            List<Character> characters = QueueTestHelper.NewCharacters("A", "B");
            MixGamingQueue queue = new(characters, _ => { }, seed: QueueTestHelper.Seed);
            Character runtime = QueueTestHelper.NewCharacter("runtime");
            queue.AddCharacter(runtime, 1, false);
            Assert.True(queue.HardnessTime.ContainsKey(runtime));
            Assert.DoesNotContain(runtime.Guid, characters.Select(c => c.Guid));
            return runtime.Guid;
        }

        Assert.Equal(AddRuntimeCharacter(), AddRuntimeCharacter());
    }

    [Fact]
    public void SetCharacterCurrentGrid_AssignsDeterministicIdentityBeforeMapInsertion()
    {
        static Guid PlaceRuntimeCharacter()
        {
            BattleFixture fixture = new(mapMode: true);
            Character runtime = QueueTestHelper.NewCharacter("runtime");
            Grid target = fixture.Queue.Map![3, 0]!;
            fixture.Queue.Map.SetCharacterCurrentGrid(runtime, target);
            Assert.Same(target, fixture.Queue.Map.GetCharacterCurrentGrid(runtime));
            Assert.DoesNotContain(runtime.Guid, fixture.Queue.AllCharacters.Select(c => c.Guid));
            return runtime.Guid;
        }

        Assert.Equal(PlaceRuntimeCharacter(), PlaceRuntimeCharacter());
    }

    [Fact]
    public void AssignCharacterIdentity_BindsOnceAndConsumesNextOrdinal()
    {
        MixGamingQueue queue = new(_ => { }, seed: QueueTestHelper.Seed);
        Character first = QueueTestHelper.NewCharacter("A");
        Guid firstGuid = queue.AssignCharacterIdentity(first);
        Assert.Equal(firstGuid, first.Guid);
        Assert.Equal(firstGuid, queue.AssignCharacterIdentity(first));

        Character second = QueueTestHelper.NewCharacter("B");
        Guid secondGuid = queue.AssignCharacterIdentity(second);
        Assert.Equal(secondGuid, second.Guid);
        Assert.NotEqual(firstGuid, secondGuid);
    }

    [Fact]
    public void InitActionQueue_SkipsDeadCharacters()
    {
        Character alive = QueueTestHelper.NewCharacter("alive", spd: 200);
        Character dead = QueueTestHelper.NewCharacter("dead", spd: 300);
        dead.HP = 0;

        MixGamingQueue queue = QueueTestHelper.NewMix(alive, dead);
        queue.InitActionQueue();

        Assert.Equal(new[] { alive }, queue.Queue);
    }

    [Fact]
    public void AddCharacter_InsertsBeforeGreaterHardness()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b);

        queue.AddCharacter(a, 1, false);
        queue.AddCharacter(b, .5, false);

        Assert.Equal(new[] { b, a }, queue.Queue);
    }

    [Fact]
    public void AddCharacter_ResolvesHardnessConflictWithEpsilon()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b);

        queue.AddCharacter(a, 1, false);
        queue.AddCharacter(b, 1, false);

        Assert.Equal(new[] { a, b }, queue.Queue);
        Assert.Equal(1d, queue.HardnessTime[a], 3);
        Assert.Equal(1.01, queue.HardnessTime[b], 3);
    }

    [Fact]
    public void AddCharacter_MovesExistingCharacterInsteadOfDuplicating()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        MixGamingQueue queue = QueueTestHelper.NewMix(a);

        queue.AddCharacter(a, 1, false);
        queue.AddCharacter(a, .2, false);

        Assert.Single(queue.Queue);
        Assert.Equal(.2, queue.HardnessTime[a], 3);
        Assert.Equal(a.GameplayEquilibriumConstant.InitialDecisionPoints, queue.CharacterDecisionPoints[a].CurrentDecisionPoints);
    }

    [Fact]
    public void UseQueueProtected_DefaultsToDisabled()
    {
        MixGamingQueue queue = QueueTestHelper.NewMix(QueueTestHelper.NewCharacter("A"));

        Assert.False(queue.UseQueueProtected);
        Assert.Equal(0, queue.MaxCutQueueTimes);
    }

    [Fact]
    public void RemoveCharacterFromQueue_AcceptsMultipleCharacters()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        Character c = QueueTestHelper.NewCharacter("C");
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b, c);
        queue.AddCharacter(a, 0, false);
        queue.AddCharacter(b, 1, false);
        queue.AddCharacter(c, 2, false);

        queue.RemoveCharacterFromQueue(a, b);

        Assert.Equal(new[] { c }, queue.Queue);
        Assert.False(queue.HardnessTime.ContainsKey(a));
        Assert.True(queue.HardnessTime.ContainsKey(c));
    }

    [Fact]
    public void ClearQueue_EmptiesQueueAndHardness()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        MixGamingQueue queue = QueueTestHelper.NewMix(a);
        queue.AddCharacter(a, 0, false);

        queue.ClearQueue();

        Assert.Empty(queue.Queue);
        Assert.Empty(queue.HardnessTime);
        Assert.Null(queue.NextCharacter());
        Assert.Equal(0d, queue.TimeLapse(), 3);
    }

    [Fact]
    public void NextCharacter_AdvancesTimeUntilHeadIsReady()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        MixGamingQueue queue = QueueTestHelper.NewMix(a);
        queue.AddCharacter(a, 3, false);

        Character? actor = queue.NextCharacter();

        Assert.Equal(a.Guid, actor!.Guid);
        Assert.Equal(3d, queue.TotalTime, 3);
        Assert.Equal(1, queue.TotalRound);
        Assert.Empty(queue.Queue);
    }

    [Fact]
    public void NextCharacter_ArchivesPreviousRoundOnNewTurn()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character b = QueueTestHelper.NewCharacter("B");
        MixGamingQueue queue = QueueTestHelper.NewMix(a, b);
        queue.AddCharacter(a, 0, false);
        queue.AddCharacter(b, 1, false);

        queue.NextCharacter();
        Character? second = queue.NextCharacter();

        Assert.Equal(b.Guid, second!.Guid);
        Assert.Equal(2, queue.TotalRound);
        RoundRecord archived = Assert.Single(queue.Rounds);
        Assert.Equal(1, archived.Round);
        Assert.Equal(a.Guid, archived.Actor.Guid);
        Assert.Equal(queue.Seed, archived.Seed);
    }

    [Fact]
    public void ChangeCharacterHardnessTime_AppliesAbsoluteAndPercentageValue()
    {
        Character a = QueueTestHelper.NewCharacter("A");
        Character outsider = QueueTestHelper.NewCharacter("outsider");
        MixGamingQueue queue = QueueTestHelper.NewMix(a, outsider);
        queue.AddCharacter(a, 2, false);

        queue.ChangeCharacterHardnessTime(a, -1, false, false);
        Assert.Equal(1d, queue.HardnessTime[a], 3);

        queue.ChangeCharacterHardnessTime(a, -.5, true, false);
        Assert.Equal(.5, queue.HardnessTime[a], 3);

        queue.ChangeCharacterHardnessTime(a, -100, false, false);
        Assert.Equal(0d, queue.HardnessTime[a], 3);

        queue.ChangeCharacterHardnessTime(outsider, -1, false, false);
        Assert.False(queue.HardnessTime.ContainsKey(outsider));
    }

    [Fact]
    public void SetCharactersToAIControl_TogglesControlFlag()
    {
        BattleFixture f = new();

        f.Queue.SetCharactersToAIControl(false, false, [f.A]);
        Assert.True(f.Queue.IsCharacterInAIControlling(f.A));
        Assert.False(f.Queue.IsCharacterInAIControlling(f.B));

        f.Queue.SetCharactersToAIControl(false, true, [f.A]);
        Assert.False(f.Queue.IsCharacterInAIControlling(f.A));
    }

    [Fact]
    public void ProcessTurn_ReturnsFalseWhileGameIsRunning()
    {
        BattleFixture f = new();
        f.Queue.DecideActionEvent += ctx => CharacterActionType.EndTurn;

        Character actor = f.Queue.NextCharacter()!;

        Assert.False(f.Queue.ProcessTurn(actor));
        Assert.False(f.Queue.GameOver);
    }

    [Fact]
    public void ProcessTurn_RejectsNestedTurnProcessing()
    {
        BattleFixture f = new();
        f.Queue.TurnStartEvent += ctx =>
        {
            Assert.Throws<InvalidOperationException>(() => f.Queue.ProcessTurn(f.A));
            return true;
        };
        f.Queue.DecideActionEvent += ctx => CharacterActionType.EndTurn;

        f.Run(f.A);
    }

    [Fact]
    public void TurnStartEvent_CanTakeOverTheWholeTurn()
    {
        BattleFixture f = new();
        int decided = 0;
        f.Queue.TurnStartEvent += ctx => false;
        f.Queue.DecideActionEvent += ctx => { decided++; return CharacterActionType.EndTurn; };

        f.Run(f.A);

        Assert.Equal(0, decided);
        Assert.Empty(f.Queue.LastRound.Actions);
    }
}
