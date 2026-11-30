using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveCute
{
    /// <summary>
    /// 적의 한 턴 행동(= 예고). 턴 N 시작에 Enemy.PlanIntent가 만들어 턴 N 동안 공개하고(Enemy.NextIntent),
    /// 턴 N+1 시작에 그대로 적용한다(Enemy.ActiveIntent: 타일 효과 배치, 턴 종료 행동은 턴 N+1이 끝날 때 실행).
    /// </summary>
    [Serializable]
    public class IntentData
    {
        [Tooltip("타일에 거는 효과")]
        public List<TilePlacement> tileEffects = new();

        [Tooltip("타일과 무관하게 턴 종료 시 실행 (묘비 배치, 즉시 피해 등)")]
        [SerializeReference, SubclassPicker] public List<Effect> turnEndActions = new();

        public IntentData AddTile(Vector2Int pos, TileTrigger trigger, params Effect[] effects)
        {
            tileEffects.Add(new TilePlacement { pos = pos, trigger = trigger, effects = new List<Effect>(effects) });
            return this;
        }

        public IntentData AddTurnEnd(params Effect[] effects)
        {
            turnEndActions.AddRange(effects);
            return this;
        }
    }

    [Serializable]
    public class TilePlacement
    {
        public Vector2Int pos;
        public TileTrigger trigger = TileTrigger.TurnEndStanding;
        [SerializeReference, SubclassPicker] public List<Effect> effects = new();
    }

    /// <summary>
    /// 전투 중인 적 한 명. 적은 보드 타일 위에 존재하지 않는다.
    /// 적마다 상속해서 PlanIntent(이번 턴에 뭘 할지)를 구현한다. 예: Enemies/GravekeeperData.cs
    /// </summary>
    public abstract class Enemy : Unit
    {
        public readonly EnemyData Data;
        public int MaxHp { get; internal set; }
        /// <summary>
        /// 이번 턴에 적용 중인 행동 = 지난 턴에 공개한 예고. 타일 효과는 이미 깔려 있고, 턴 종료 행동은 이번 턴이 끝날 때 실행된다.
        /// 첫 턴은 null (지난 턴 예고가 없음).
        /// </summary>
        public IntentData ActiveIntent { get; private set; }
        /// <summary>다음 턴 예고. 이번 턴 동안 공개되고(UI: 타일에 작은 원), 다음 턴 시작에 ActiveIntent가 된다. 마지막 턴이면 null.</summary>
        public IntentData NextIntent { get; private set; }

        protected Enemy(EnemyData data)
        {
            Data = data;
            Hp = MaxHp = data.startMorale;
        }

        public override string DisplayName => Data != null ? Data.DisplayName : "Enemy";

        /// <summary>
        /// 다음 턴 예고를 정한다. 턴 N 시작에 불려 턴 N 동안 공개되고, 턴 N+1에 적용된다 (ctx.Turn = N).
        /// 보드·플레이어·턴 수 등을 읽어 판단만 하고 상태는 바꾸지 않는다
        /// (타일 배치는 DeclareIntent, 실행은 타일 발동과 OnTurnEnd가 한다). 아무것도 안 하면 null.
        /// </summary>
        protected abstract IntentData PlanIntent(BattleContext ctx);

        /// <summary>전투 시작 시 한 번. 이벤트에 반응하는 적은 여기서 ctx.Events를 구독한다 (유물 Bind와 같음).</summary>
        public virtual void Bind(BattleContext ctx) { }

        /// <summary>
        /// 턴 시작: 지난 턴 타일 효과를 지우고, 지난 턴 예고(NextIntent)를 이번 턴 행동(ActiveIntent)으로 타일에 배치한 뒤,
        /// PlanIntent로 다음 턴 예고를 정한다. 마지막 턴에는 적용될 턴이 없으므로 예고하지 않는다.
        /// </summary>
        public virtual async Awaitable DeclareIntent(BattleContext ctx)
        {
            await ctx.RemoveTileEffects(this);
            ActiveIntent = NextIntent;
            NextIntent = null;
            if (ActiveIntent != null)
                foreach (var p in ActiveIntent.tileEffects)
                    await ctx.AddTileEffect(p.pos, new TileEffect(p.trigger, p.effects, this));

            if (!ctx.IsOver && !ctx.IsLastTurn) NextIntent = PlanIntent(ctx);
        }

        /// <summary>턴 종료: 이번 턴 행동의 타일 외 행동 실행.</summary>
        public virtual async Awaitable OnTurnEnd(BattleContext ctx)
        {
            if (ActiveIntent == null) return;
            await ActiveIntent.turnEndActions.ExecuteAll(ctx, new EffectSource(this), EffectTarget.None);
        }
    }
}
