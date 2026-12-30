using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MoveCute
{
    [System.Serializable]
    public sealed class BattleRewardPolicy
    {
        [Min(0)] public int gold = 10;
        [Tooltip("HP 회복 보상 = (전투 시작 사기 - 끝날 때 사기)의 이 비율(%), 소수점 내림. 최대 HP를 넘으면 최대 HP도 늘어남")]
        [Min(0)] public int healingPercentOfMorale = 10;
        [Tooltip("이긴 전투마다 주는 유물 수. 하나씩 따로 받으며, 이미 가진 유물은 나오지 않는다")]
        [Min(0)] public int relicCount = 2;
        [Tooltip("켜면 후보 목록(RewardCatalog)에서 10장을 보여 주고 0~3장을 고른다. 끄면 예전 방식: cardPool에서 3장 중 1장")]
        public bool pickFromTen = true;
        [Tooltip("pickFromTen을 껐을 때만 쓴다. Empty uses the run deck's card types. A configured pool is independent of the UI.")]
        public List<CardData> cardPool = new();
    }

    public sealed class BattleRewards
    {
        public int Gold { get; }
        public int Healing { get; }
        public IReadOnlyList<CardData> Cards { get; }
        /// <summary>10장 중에서 여러 장을 골라 한 번에 확정하는 방식인지 (ClaimRewardCards). 예전 방식(3장 중 1장)은 false.</summary>
        public bool PicksMany { get; }
        /// <summary>하나씩 받는 유물. 서로 겹치지 않는다. 줄 유물이 없으면 비어 있다.</summary>
        public IReadOnlyList<RelicData> Relics { get; }
        public bool GoldClaimed { get; internal set; }
        public bool HealingClaimed { get; internal set; }
        public bool CardResolved { get; internal set; }
        internal readonly HashSet<RelicData> ClaimedRelics = new();
        public bool IsRelicClaimed(RelicData relic) => ClaimedRelics.Contains(relic);
        public bool RelicsClaimed => ClaimedRelics.Count >= Relics.Count;
        public bool Closed { get; internal set; }
        public bool HasRemaining => !GoldClaimed || !HealingClaimed || !CardResolved || !RelicsClaimed;

        internal BattleRewards(int gold, int healing, List<CardData> cards, bool picksMany, List<RelicData> relics)
        {
            Gold = Mathf.Max(0, gold);
            Healing = Mathf.Max(0, healing);
            Cards = cards.AsReadOnly();
            PicksMany = picksMany;
            Relics = relics.AsReadOnly();
            // 줄 것이 없는 항목은 이미 받은 것으로 둔다. 보상 목록은 받은 항목을 숨기므로 "HP 회복 +0" 같은 줄이 나오지 않는다
            HealingClaimed = Healing == 0;
            CardResolved = cards.Count == 0;
        }
    }

    public partial class BattleContext
    {
        public BattleRewards Rewards { get; private set; }
        bool CanClaimReward => Phase == BattlePhase.Won && Rewards != null && !Rewards.Closed;

        Awaitable PrepareConfiguredRewards()
        {
            var policy = Config.rewards ?? new BattleRewardPolicy();
            int healing = MoraleReduced * policy.healingPercentOfMorale / 100;
            var catalog = RewardCatalog.Load();
            if (catalog == null)
                Debug.LogWarning("보상 후보 목록(Resources/RewardCatalog)이 없습니다. 유물 없이 예전 카드 보상을 씁니다. 메뉴 MoveCute > Rewards > 후보 목록 채우기");
            var relics = catalog != null ? DrawRewardRelics(catalog.relics, policy.relicCount) : new List<RelicData>();
            if (policy.pickFromTen && catalog != null)
            {
                if (Phase == BattlePhase.Won && Rewards == null)
                    Rewards = new BattleRewards(policy.gold, RewardHealingWithRelics(healing),
                        DrawRewardCards(catalog.cards, BattleNumber), true, relics);
                return AwaitableUtil.Completed();
            }
            IEnumerable<CardData> pool = policy.cardPool != null && policy.cardPool.Count > 0
                ? policy.cardPool : Run.Deck.Select(card => card.Data);
            return PrepareRewards(pool, policy.gold, healing, relics);
        }

        // 유물 없는 기존 계약 함수. 이름과 인자는 그대로 둔다
        public Awaitable PrepareRewards(IEnumerable<CardData> pool, int gold = 10, int healing = 2) =>
            PrepareRewards(pool, gold, healing, new List<RelicData>());

        // Generated once per battle. Reopening the chest never rerolls candidates.
        Awaitable PrepareRewards(IEnumerable<CardData> pool, int gold, int healing, List<RelicData> relics)
        {
            if (Phase == BattlePhase.Won && Rewards == null)
            {
                var candidates = pool.Where(c => c != null).Distinct().ToList();
                Rng.Shuffle(candidates);
                Rewards = new BattleRewards(gold, RewardHealingWithRelics(healing), candidates.Take(3).ToList(), false, relics);
            }
            return AwaitableUtil.Completed();
        }

        /// <summary>회복 보상에 켜진 유물의 증가 %를 더해 곱한다 (수상한 송곳니 +10%). 소수점 내림.</summary>
        int RewardHealingWithRelics(int healing)
        {
            int percent = Run.Relics.Where(r => r.Enabled).OfType<RewardHealingBonusRelic>().Sum(r => r.Percent);
            if (percent <= 0 || healing <= 0) return healing;
            int boosted = (int)decimal.Floor(healing * (1m + percent / 100m));
            Log($"회복 보상 {healing} → {boosted} (유물 +{percent}%)");
            return boosted;
        }

        public Awaitable<bool> ClaimRewardGold()
        {
            if (!CanClaimReward || Rewards.GoldClaimed) return AwaitableUtil.FromResult(false);
            Rewards.GoldClaimed = true;
            Run.Gold += Rewards.Gold;
            return AwaitableUtil.FromResult(true);
        }

        /// <summary>
        /// 이긴 전투가 끝난 뒤 런 HP 회복 (자가수리키트 등 유물). 최대 HP를 넘지 않는다.
        /// 전투가 끝난 뒤(BattleEnd 이벤트)에 부르는 함수라 IsOver여도 동작한다. 진 전투에서는 아무것도 하지 않는다.
        /// </summary>
        public async Awaitable HealAfterBattle(EffectSource src, int amount)
        {
            if (Phase != BattlePhase.Won || amount <= 0) return;
            int before = Run.Hp;
            Run.Hp = Mathf.Min(Run.MaxHp, Run.Hp + amount);
            Player.Hp = Run.Hp;
            int healed = Run.Hp - before;
            Log($"{src}: HP {healed} 회복 (HP {Run.Hp})");
            if (healed > 0) await Presenter.PlayerHealed(healed);
        }

        public Awaitable<bool> ClaimRewardHealing()
        {
            if (!CanClaimReward || Rewards.HealingClaimed) return AwaitableUtil.FromResult(false);
            Rewards.HealingClaimed = true;
            // 최대 HP를 넘는 만큼은 최대 HP도 함께 늘어난다 (HP 49/50 + 2 -> 51/51)
            Run.Hp += Rewards.Healing;
            Run.MaxHp = Mathf.Max(Run.MaxHp, Run.Hp);
            Player.Hp = Run.Hp;
            Player.MaxHp = Run.MaxHp;
            return AwaitableUtil.FromResult(true);
        }

        public Awaitable<bool> ClaimRewardCard(CardData card)
        {
            if (!CanClaimReward || Rewards.CardResolved || !Rewards.Cards.Contains(card))
                return AwaitableUtil.FromResult(false);
            Rewards.CardResolved = true;
            Run.Deck.Add(CardInstance.Create(card));
            return AwaitableUtil.FromResult(true);
        }

        public Awaitable<bool> SkipRewardCard()
        {
            if (!CanClaimReward || Rewards.CardResolved) return AwaitableUtil.FromResult(false);
            Rewards.CardResolved = true;
            return AwaitableUtil.FromResult(true);
        }

        public Awaitable CloseRewards()
        {
            if (CanClaimReward) Rewards.Closed = true;
            return AwaitableUtil.Completed();
        }

        // ════════════════════ 카드 10장 중 0~3장 · 유물 ════════════════════

        /// <summary>카드 보상 10장에서 고를 수 있는 기본 최대 장수.</summary>
        public const int BaseRewardCardPicks = 3;

        /// <summary>
        /// 지금 고를 수 있는 최대 장수. 켜진 팬레터(RewardCardPicksRelic)가 있으면 그 값까지 늘어난다.
        /// 그때그때 계산하므로 보상으로 받은 팬레터도 아직 확정하지 않은 카드 보상에 바로 적용된다.
        /// </summary>
        public int RewardCardPicks => Mathf.Max(BaseRewardCardPicks,
            Run.Relics.Where(r => r.Enabled).OfType<RewardCardPicksRelic>().Select(r => r.MaxPicks).DefaultIfEmpty(0).Max());

        /// <summary>
        /// 카드 보상 10장의 자리별 희귀도 (기획서 15장). 1번째: 1·3번째 전투는 고급, 그 밖에는 희귀. 2~4번째: 고급. 5~10번째: 일반.
        /// </summary>
        static IEnumerable<Rarity> RewardCardRarities(int battleNumber)
        {
            yield return battleNumber is 1 or 3 ? Rarity.Uncommon : Rarity.Rare;
            for (int i = 0; i < 3; i++) yield return Rarity.Uncommon;
            for (int i = 0; i < 6; i++) yield return Rarity.Common;
        }

        /// <summary>
        /// 자리별 희귀도에 맞춰 겹치지 않게 뽑는다. 기본 카드는 나오지 않는다.
        /// 그 희귀도의 카드가 모자라면 낮은 희귀도부터, 그것도 없으면 높은 희귀도로 채운다.
        /// </summary>
        List<CardData> DrawRewardCards(IEnumerable<CardData> pool, int battleNumber)
        {
            var left = pool.Where(card => card != null && card.rarity != Rarity.Basic).Distinct().ToList();
            var drawn = new List<CardData>();
            foreach (var rarity in RewardCardRarities(battleNumber))
            {
                if (left.Count == 0) break;
                var best = left.Select(card => card.rarity).Distinct()
                    .OrderBy(r => r <= rarity ? rarity - r : 100 + (r - rarity)).First();
                if (best != rarity) Debug.LogWarning($"카드 보상: {rarity} 카드가 모자라 {best}(으)로 채웁니다.");
                var card = Rng.Pick(left.Where(c => c.rarity == best).ToList());
                left.Remove(card);
                drawn.Add(card);
            }
            return drawn;
        }

        /// <summary>아직 가지지 않은 유물에서 count개까지 무작위로 뽑는다 (희귀도 구분 없음).</summary>
        List<RelicData> DrawRewardRelics(IEnumerable<RelicData> pool, int count)
        {
            var owned = new HashSet<RelicData>(Run.Relics.Select(relic => relic.Data));
            var candidates = pool.Where(relic => relic != null && !owned.Contains(relic)).Distinct().ToList();
            Rng.Shuffle(candidates);
            return candidates.Take(count).ToList();
        }

        /// <summary>고른 카드(0~RewardCardPicks장)를 덱에 넣고 카드 보상을 끝낸다. 후보에 없거나 겹치거나 너무 많으면 false.</summary>
        public Awaitable<bool> ClaimRewardCards(IReadOnlyList<CardData> picks)
        {
            if (!CanClaimReward || Rewards.CardResolved || picks == null || !Rewards.PicksMany || picks.Count > RewardCardPicks
                || picks.Distinct().Count() != picks.Count || picks.Any(card => !Rewards.Cards.Contains(card)))
                return AwaitableUtil.FromResult(false);
            Rewards.CardResolved = true;
            foreach (var card in picks) Run.Deck.Add(CardInstance.Create(card));
            return AwaitableUtil.FromResult(true);
        }

        /// <summary>유물 보상 하나를 받는다. 다음 전투부터 Bind되어 발동한다. 후보가 아니거나 이미 받았으면 false.</summary>
        public Awaitable<bool> ClaimRewardRelic(RelicData relic)
        {
            if (!CanClaimReward || !Rewards.Relics.Contains(relic) || !Rewards.ClaimedRelics.Add(relic))
                return AwaitableUtil.FromResult(false);
            Run.Relics.Add(relic.CreateRelic());
            return AwaitableUtil.FromResult(true);
        }
    }
}
