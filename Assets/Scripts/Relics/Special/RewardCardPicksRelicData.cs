using UnityEngine;

namespace MoveCute
{
    /// <summary>
    /// 팬레터: 카드 보상에서 최대 maxPicks장까지 고를 수 있다 (기본은 3장, BattleContext.BaseRewardCardPicks).
    /// 이벤트를 구독하지 않는다. BattleContext.RewardCardPicks가 켜진 이 유물을 찾아 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "MoveCute/Relic/Reward Card Picks", fileName = "Relic_RewardCardPicks")]
    public class RewardCardPicksRelicData : RelicData
    {
        [Tooltip("카드 보상에서 고를 수 있는 최대 장수. 설명문의 {maxPicks}")]
        [Min(0)] public int maxPicks = 4;

        public override Relic CreateRelic() => new RewardCardPicksRelic(this);
    }

    public class RewardCardPicksRelic : Relic
    {
        readonly RewardCardPicksRelicData data;

        public RewardCardPicksRelic(RewardCardPicksRelicData data) : base(data) { this.data = data; }

        public int MaxPicks => data.maxPicks;

        public override void Bind(BattleContext ctx) { }
    }
}
