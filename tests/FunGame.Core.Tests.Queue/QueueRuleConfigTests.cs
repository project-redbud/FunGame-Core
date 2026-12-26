using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.Framework;
using FunGame.Core.Model.Queue;

namespace FunGame.Core.Tests.Queue;

public class QueueRuleConfigTests
{
    [Fact]
    public void RespawnTimeFormula_UsesConfiguredValuesAndKillStreakAfterFirst()
    {
        Character character = NewCharacter("A", level: 10);
        ProbeQueue queue = new([]);
        EquilibriumConstant defaults = new();

        Assert.Equal(1.5, queue.ComputeRespawnTime(character, 0, 0, defaults), 3);
        Assert.Equal(1.5, queue.ComputeRespawnTime(character, 1, 0, defaults), 3);
        Assert.Equal(5.24, queue.ComputeRespawnTime(character, 3, 2, defaults), 3);
        Assert.Equal(30, queue.ComputeRespawnTime(character, 3, 1000, defaults), 3);

        EquilibriumConstant custom = new()
        {
            RespawnTimeMax = 100,
            RespawnTimeLevelFactor = 2,
            RespawnTimeTimesFactor = 3,
            RespawnTimeExtraPerKillStreak = 4
        };
        Assert.Equal(38, queue.ComputeRespawnTime(character, 4, 2, custom), 3);
    }

    [Fact]
    public void DeathCalculation_AppliesKillStreakPenaltyBeforeClearingVictimStreak()
    {
        Character killer = NewCharacter("Killer");
        Character target = NewCharacter("Target");
        Character firstVictim = NewCharacter("First");
        Character secondVictim = NewCharacter("Second");
        MixGamingQueue queue = new([killer, target, firstVictim, secondVictim], _ => { }, seed: 19)
        {
            GameplayEquilibriumConstant = new EquilibriumConstant()
        };

        queue.DeathCalculation(target, firstVictim);
        queue.DeathCalculation(target, secondVictim);
        Assert.Equal(2, queue.CharacterStatistics[target].Kills);

        queue.MaxRespawnTimes = -1;
        queue.DeathCalculation(killer, target);

        Assert.Equal(1.15, queue.RespawnCountdown[target], 3);
    }

    [Fact]
    public void InitCharacters_UsesConfiguredInitialRespawnTime()
    {
        Character dead = NewCharacter("Dead");
        dead.HP = 0;
        MixGamingQueue queue = new(_ => { }, seed: 19)
        {
            MaxRespawnTimes = -1,
            GameplayEquilibriumConstant = new EquilibriumConstant { InitialRespawnTime = 6.5 }
        };

        queue.InitCharacters([dead]);

        Assert.Equal(6.5, queue.RespawnCountdown[dead], 3);
    }

    [Fact]
    public void SetCharacterRespawn_UsesConfiguredHardnessTime()
    {
        Character killer = NewCharacter("Killer");
        Character victim = NewCharacter("Victim");
        MixGamingQueue queue = new([killer, victim], _ => { }, seed: 19)
        {
            MaxRespawnTimes = -1,
            GameplayEquilibriumConstant = new EquilibriumConstant { RespawnHardnessTime = 7 }
        };

        queue.DeathCalculation(killer, victim);
        queue.SetCharacterRespawn(victim);

        Assert.Equal(7, queue.HardnessTime[victim], 3);
        Assert.Equal(1, queue.RespawnTimes[victim]);
    }

    [Fact]
    public void KillReward_UsesConfiguredBaseCapsAssistSplitAndFirstBloodBonus()
    {
        Character killer = NewCharacter("Killer");
        Character victim = NewCharacter("Victim");
        Character assist = NewCharacter("Assist");
        EquilibriumConstant constant = new()
        {
            KillRewardBase = 100,
            KillRewardTotalMax = 150,
            AssistRewardMax = 40,
            FirstBloodBonus = 20,
            ShutdownRewardPerStreak = 10,
            TeammateKillPenalty = 30
        };
        MixGamingQueue queue = new([killer, victim, assist], _ => { }, seed: 19) { GameplayEquilibriumConstant = constant };
        queue.AssistDetails[killer][victim, 0] = 800;
        queue.AssistDetails[assist][victim, 0] = 800;

        queue.DeathCalculation(killer, victim);

        Assert.Equal(60, queue.EarnedMoney[killer]);
        Assert.Equal(60, killer.User.Inventory.Credits, 3);
        Assert.Equal(40, queue.EarnedMoney[assist]);
        Assert.Equal(40, assist.User.Inventory.Credits, 3);
        Assert.Equal(1, queue.CharacterStatistics[killer].Kills);
        Assert.Equal(1, queue.CharacterStatistics[killer].FirstKills);
        Assert.Single(queue.LastRound.Assists);
        Assert.Single(queue.LastRound.DeathContinuousKilling);
        Assert.Contains("获得 40", queue.LastRound.DeathContinuousKilling[0]);
        Assert.Contains("助攻", queue.LastRound.DeathContinuousKilling[0]);
        Assert.Single(queue.LastRound.ActorContinuousKilling);
        Assert.Contains("第一滴血", queue.LastRound.ActorContinuousKilling[0]);
        Assert.Contains("20", queue.LastRound.ActorContinuousKilling[0]);
    }

    [Fact]
    public void KillReward_UsesConfiguredLevelAndEconomyCompensation()
    {
        Character killer = NewCharacter("Killer", level: 1);
        Character victim = NewCharacter("Victim", level: 3);
        EquilibriumConstant constant = new()
        {
            KillRewardBase = 100,
            KillRewardTotalMax = 150,
            LevelDifferenceRewardPerLevel = 5,
            EarnedMoneyDifferenceRewardRate = 0.5,
            EarnedMoneyDifferenceRewardMax = 25,
            FirstBloodBonus = 20
        };
        MixGamingQueue queue = new([killer, victim], _ => { }, seed: 19) { GameplayEquilibriumConstant = constant };
        queue.EarnedMoney[victim] = 100;

        queue.DeathCalculation(killer, victim);

        Assert.Equal(155, queue.EarnedMoney[killer]);
        Assert.Equal(155, killer.User.Inventory.Credits, 3);
    }

    [Fact]
    public void ShutdownKill_UsesConfiguredBonusAndExposesAnnouncementContext()
    {
        Character killer = NewCharacter("Killer");
        Character victim = NewCharacter("Victim");
        ProbeQueue queue = new([killer, victim]);
        queue.GameplayEquilibriumConstant = new EquilibriumConstant
        {
            KillRewardBase = 100,
            FirstBloodBonus = 0,
            ShutdownRewardPerStreak = 10
        };
        queue.SetKillStreak(victim, 3);

        queue.DeathCalculation(killer, victim);

        KillAnnouncementContext context = Assert.Single(queue.KillContexts);
        Assert.True(context.IsShutdown);
        Assert.Equal(3, context.DeathContinuousKilling);
        Assert.Equal(140, context.Reward);
        Assert.Equal(140, queue.EarnedMoney[killer]);
        Assert.Contains("终结了", queue.LastRound.DeathContinuousKilling[0]);
        Assert.Contains("三杀", queue.LastRound.DeathContinuousKilling[0]);
        Assert.Contains("获得 140", queue.LastRound.DeathContinuousKilling[0]);
    }

    [Fact]
    public void KillAnnouncements_StreakCanBeSuppressedWithoutAffectingKillAndFirstBlood()
    {
        Character killer = NewCharacter("Killer");
        Character firstVictim = NewCharacter("First");
        Character secondVictim = NewCharacter("Second");
        ProbeQueue queue = new([killer, firstVictim, secondVictim]);
        queue.GameplayEquilibriumConstant = new EquilibriumConstant();
        queue.EmitStreak = false;

        queue.DeathCalculation(killer, firstVictim);
        queue.DeathCalculation(killer, secondVictim);

        Assert.Equal(2, queue.KillContexts.Count);
        Assert.Single(queue.FirstBloodContexts);
        KillStreakAnnouncementContext streak = Assert.Single(queue.StreakContexts);
        Assert.Equal(2, streak.Kills);
        Assert.Equal(2, queue.LastRound.DeathContinuousKilling.Count);
        Assert.Single(queue.LastRound.ActorContinuousKilling);
        Assert.Contains("第一滴血", queue.LastRound.ActorContinuousKilling[0]);
        Assert.Equal(2, queue.CharacterStatistics[killer].Kills);
        Assert.True(queue.EarnedMoney[killer] > 0);
    }

    [Fact]
    public void KillAnnouncements_KillAndFirstBloodCanBeSuppressedWithoutChangingReward()
    {
        Character killer = NewCharacter("Killer");
        Character victim = NewCharacter("Victim");
        ProbeQueue queue = new([killer, victim]);
        queue.GameplayEquilibriumConstant = new EquilibriumConstant();
        queue.EmitKill = false;
        queue.EmitFirstBlood = false;

        queue.DeathCalculation(killer, victim);

        Assert.Single(queue.KillContexts);
        Assert.Single(queue.FirstBloodContexts);
        Assert.Empty(queue.LastRound.DeathContinuousKilling);
        Assert.Empty(queue.LastRound.ActorContinuousKilling);
        Assert.Equal(1, queue.CharacterStatistics[killer].Kills);
        Assert.True(queue.EarnedMoney[killer] > 0);
        Assert.True(killer.User.Inventory.Credits > 0);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 0)]
    [InlineData(50, 20)]
    public void TeammateKill_DeductsConfiguredPenaltyAndClampsCreditsAtZero(double initialCredits, double expectedCredits)
    {
        Character killer = NewCharacter("Killer", credits: initialCredits);
        Character victim = NewCharacter("Victim");
        ProbeQueue queue = new([killer, victim]);
        queue.GameplayEquilibriumConstant = new EquilibriumConstant { TeammateKillPenalty = 30 };
        queue.AddTeam("Team", [killer, victim]);

        queue.DeathCalculation(killer, victim);

        TeammateKillAnnouncementContext context = Assert.Single(queue.TeammateContexts);
        Assert.Equal(30, context.Penalty);
        Assert.Equal(-30, queue.EarnedMoney[killer]);
        Assert.Equal(expectedCredits, killer.User.Inventory.Credits, 3);
        Assert.Single(queue.LastRound.DeathContinuousKilling);
        Assert.Contains("扣除 30", queue.LastRound.DeathContinuousKilling[0]);
    }

    [Fact]
    public void TeammateKill_AnnouncementCanBeSuppressed()
    {
        Character killer = NewCharacter("Killer", credits: 50);
        Character victim = NewCharacter("Victim");
        ProbeQueue queue = new([killer, victim]);
        queue.GameplayEquilibriumConstant = new EquilibriumConstant { TeammateKillPenalty = 30 };
        queue.AddTeam("Team", [killer, victim]);
        queue.EmitTeammate = false;

        queue.DeathCalculation(killer, victim);

        Assert.Single(queue.TeammateContexts);
        Assert.Empty(queue.LastRound.DeathContinuousKilling);
        Assert.Equal(-30, queue.EarnedMoney[killer]);
        Assert.Equal(20, killer.User.Inventory.Credits, 3);
    }

    private static Character NewCharacter(string name, int level = 1, double credits = 0)
    {
        Character character = QueueTestHelper.NewCharacter(name, hp: 1000);
        character.Level = level;
        character.User = new User { Username = name };
        character.User.Inventory.Credits = credits;
        return character;
    }

    private sealed class ProbeQueue : TeamGamingQueue
    {
        public ProbeQueue(List<Character> characters) : base(characters, _ => { }, seed: 19) { }

        public List<KillAnnouncementContext> KillContexts { get; } = [];
        public List<KillStreakAnnouncementContext> StreakContexts { get; } = [];
        public List<FirstBloodAnnouncementContext> FirstBloodContexts { get; } = [];
        public List<TeammateKillAnnouncementContext> TeammateContexts { get; } = [];
        public bool EmitKill { get; set; } = true;
        public bool EmitStreak { get; set; } = true;
        public bool EmitFirstBlood { get; set; } = true;
        public bool EmitTeammate { get; set; } = true;

        public double ComputeRespawnTime(Character character, int killStreak, int times, EquilibriumConstant constant)
        {
            GameplayEquilibriumConstant = constant;
            _continuousKilling[character] = killStreak;
            _respawnTimes[character] = times;
            return GetRespawnTime(character, times);
        }

        public void SetKillStreak(Character character, int kills) => _continuousKilling[character] = kills;

        protected override void AnnounceKill(KillAnnouncementContext context)
        {
            KillContexts.Add(context);
            if (EmitKill) base.AnnounceKill(context);
        }

        protected override void AnnounceKillStreak(KillStreakAnnouncementContext context)
        {
            StreakContexts.Add(context);
            if (EmitStreak) base.AnnounceKillStreak(context);
        }

        protected override void AnnounceFirstBlood(FirstBloodAnnouncementContext context)
        {
            FirstBloodContexts.Add(context);
            if (EmitFirstBlood) base.AnnounceFirstBlood(context);
        }

        protected override void AnnounceTeammateKill(TeammateKillAnnouncementContext context)
        {
            TeammateContexts.Add(context);
            if (EmitTeammate) base.AnnounceTeammateKill(context);
        }
    }
}
