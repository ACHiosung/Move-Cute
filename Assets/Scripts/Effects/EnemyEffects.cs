using System;
using UnityEngine;

// 적 기믹 효과. 적 예고(IntentData의 타일 효과·턴 종료 행동)에 넣어 쓴다.
namespace MoveCute
{
    public static class EnemyEffectSource
    {
        /// <summary>
        /// 효과를 낸 적. 적이 직접 낸 효과(턴 종료 행동)면 그 적, 적 예고로 깔린 타일 효과면 그 타일 효과를 건 적.
        /// 적이 낸 효과가 아니면 null.
        /// </summary>
        public static Enemy Of(EffectSource src) => src.Owner switch
        {
            Enemy e => e,
            TileEffect te => te.Source as Enemy,
            _ => null,
        };
    }

    /// <summary>효과를 낸 적 자신에게 상태 부여 (무통증은 PainImmunityEffect를 쓴다). 적이 낸 효과가 아니면 대상 유닛, 없으면 무작위 적.</summary>
    [Serializable]
    public class AddStatusToSelfEffect : Effect
    {
        public string statusId = StatusIds.Hesitation;
        public int stacks = 1;

        public override async Awaitable Execute(BattleContext ctx, EffectSource src, EffectTarget target)
        {
            var unit = (Unit)EnemyEffectSource.Of(src) ?? target.Unit ?? ctx.GetRandomEnemy();
            if (unit != null) await ctx.AddStatus(src, unit, statusId, stacks);
        }
    }

    /// <summary>적의 사기를 배수로 만든다 (좀비: 2배). 소수점은 내림. 적이 낸 효과면 그 적, 아니면 대상 적, 없으면 무작위 적.</summary>
    [Serializable]
    public class MultiplyMoraleEffect : Effect
    {
        [Min(0)] public float multiplier = 2f;

        public override async Awaitable Execute(BattleContext ctx, EffectSource src, EffectTarget target)
        {
            var enemy = EnemyEffectSource.Of(src) ?? (target.Unit as Enemy) ?? ctx.GetRandomEnemy();
            if (enemy == null) return;
            await ctx.ChangeMorale(src, enemy, Increase(enemy.Hp));
        }

        /// <summary>지금 사기 hp에 이 효과가 더하는 양 (UI 미리보기도 쓴다).</summary>
        public int Increase(int hp) => (int)decimal.Floor(hp * (decimal)multiplier) - hp;
    }
}
