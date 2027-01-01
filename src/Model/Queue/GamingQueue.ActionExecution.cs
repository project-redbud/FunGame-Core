using FunGame.Core.Entity;
using FunGame.Core.Library.Constant;
using FunGame.Core.Model.EffectContext;
using FunGame.Core.Model.Framework;

namespace FunGame.Core.Model.Queue
{
    public partial class GamingQueue
    {
        private void ExecuteNormalAttackEffects(Character actor, DecisionPoints dp, List<Character> targets, ref double hardness, ref bool checkProtected)
        {
            OnCharacterNormalAttackEvent(new NormalAttackContext(this, actor, dp) { Targets = targets });
            actor.NormalAttack.Attack(this, actor, null, targets);
            TriggerAfterCharacterNormalAttack(actor, new NormalAttackContext(this, actor, dp)
            {
                NormalAttack = actor.NormalAttack, Targets = targets
            });
            hardness += actor.NormalAttack.RealHardnessTime;
            HardnessContext ctx = new(this, actor)
            {
                BaseHardnessTime = hardness,
                IsCheckProtected = checkProtected,
                NormalAttack = actor.NormalAttack,
                IsNormalAttack = true
            };
            TriggerAlterHardnessTimeAfterNormalAttack(actor, ctx);
            hardness = ctx.BaseHardnessTime;
            checkProtected = ctx.IsCheckProtected;
        }

        private void ExecuteSkillEffects(Character actor, DecisionPoints dp, SkillTarget target, double cost, ref double hardness, ref bool checkProtected)
        {
            Skill skill = target.Skill;
            List<Character> targets = target.Targets;
            List<Grid> grids = target.TargetGrids;
            skill.BeforeSkillCasted(actor, targets, grids);
            bool magic = skill.SkillType == SkillType.Magic;
            if (magic) actor.MP -= cost;
            else actor.EP -= cost;
            hardness += skill.RealHardnessTime;
            skill.CurrentCD = skill.RealCD;
            if (skill.RealCD > 0)
            {
                skill.Enable = false;
            }
            string costText = $"{-cost:0.##} {(magic ? "MP" : "EP")}";
            LastRound.SkillsCost[skill] = costText;
            if (_currentAction != null)
            {
                _currentAction.Cost = costText;
                _currentAction.MPCost = magic ? cost : 0;
                _currentAction.EPCost = magic ? 0 : cost;
                _currentAction.SkillCD = skill.RealCD;
            }
            WriteLine($"{GetActionActorLabel(actor)}消耗了 {cost:0.##} 点{(magic ? "魔法值" : "能量")}，释放了 [ {skill.Name} ]！{skill.Slogan}");
            SkillCastContext castCtx = new(this, actor)
            {
                DP = dp,
                SkillTarget = target,
                Skill = skill,
                Targets = targets,
                Grids = grids,
                Cost = cost,
                Stage = SkillCastStage.OnCasted
            };
            FillSkillCastContext(castCtx, actor, skill);
            OnCharacterCastSkillEvent(castCtx);
            skill.OnSkillCasted(this, actor, targets, grids);
            skill.AfterSkillCasted(actor, targets, grids);
            TriggerAfterCharacterCastSkill(actor, skill, targets);
            HardnessContext ctx = new(this, actor) { Skill = skill, BaseHardnessTime = hardness, IsCheckProtected = checkProtected };
            TriggerAlterHardnessTimeAfterCastSkill(actor, ctx);
            hardness = ctx.BaseHardnessTime;
            checkProtected = ctx.IsCheckProtected;
        }

        private void ExecuteItemEffects(Item item, Character character, DecisionPoints dp, Skill skill, List<Character> targets, List<Grid> grids, double costMP, double costEP)
        {
            WriteLine($"{GetActionActorLabel(character)}使用了物品 [ {item.Name} ]！");
            item.ReduceTimesAndRemove();
            if (item.IsReduceTimesAfterUse && item.RemainUseTimes == 0)
            {
                character.Items.Remove(item);
            }
            OnCharacterUseItemEvent(CreateItemUseContext(character, dp, item, skill, targets, costMP, costEP, item.RemainUseTimes));

            skill.OnSkillCasting(this, character, targets, grids);

            TriggerAfterCharacterStartCasting(character, skill, targets);

            skill.BeforeSkillCasted(character, targets, grids);

            skill.CurrentCD = skill.RealCD;
            if (skill.RealCD > 0)
            {
                skill.Enable = false;
            }

            string line = GetActionActorLabel(character);
            List<string> costParts = [];
            if (costMP > 0)
            {
                character.MP -= costMP;
                costParts.Add($"{-costMP:0.##} MP");
                line += $"消耗了 {costMP:0.##} 点魔法值，";
            }

            if (costEP > 0)
            {
                character.EP -= costEP;
                costParts.Add($"{-costEP:0.##} EP");
                line += $"消耗了 {costEP:0.##} 点能量，";
            }

            string costText = string.Join(" / ", costParts);
            LastRound.ItemsCost[item] = costText;
            if (_currentAction != null)
            {
                _currentAction.Cost = costText;
                _currentAction.MPCost = costMP;
                _currentAction.EPCost = costEP;
            }

            line += $"释放了物品技能 [ {skill.Name} ]！{(skill.Slogan != "" ? skill.Slogan : "")}";
            WriteLine(line);

            SkillTarget skillTarget = new(skill, targets, grids);
            SkillCastContext itemCastCtx = new(this, character)
            {
                DP = dp,
                SkillTarget = skillTarget,
                Skill = skill,
                Item = item,
                Targets = targets,
                Grids = grids,
                MPCost = costMP,
                EPCost = costEP,
                Stage = SkillCastStage.OnCasted
            };
            FillSkillCastContext(itemCastCtx, character, skill);
            OnCharacterCastItemSkillEvent(itemCastCtx);

            skill.OnSkillCasted(this, character, targets, grids);

            skill.AfterSkillCasted(character, targets, grids);

            TriggerAfterCharacterCastSkill(character, skill, targets);

            TriggerAfterCharacterUseItem(character, dp, item, skill, targets, costMP, costEP);
        }
    }
}
