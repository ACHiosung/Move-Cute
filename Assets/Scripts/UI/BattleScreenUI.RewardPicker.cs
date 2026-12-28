using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    /// <summary>
    /// 카드 보상 고르기 창 (10장 중 0~3장)과 유물 보상 줄.
    ///
    /// 덱/더미 보기 창(modal)을 처음 쓸 때 한 번 복제해서 쓴다 (BattleScreenUI.CardListPicker와 같은 방식). 프리팹과 씬은 고치지 않는다.
    /// 카드를 누르면 빨간 테두리로 선택하고, 다시 누르면 해제한다. ✓는 고른 장수가 최대치 이하일 때만 켜지며 누르면 확정된다.
    /// 우클릭·ESC는 확정하지 않고 보상 목록으로 돌아간다. 다시 열면 고르던 카드가 그대로 선택되어 있다.
    /// </summary>
    public partial class BattleScreenUI
    {
        Button rewardRelicButton;
        RectTransform rewardPicker;
        Text rewardPickerTitle;
        BattleCardCollectionView rewardPickerView;
        ScrollRect rewardPickerScroll;
        Button rewardPickerConfirm;
        Text rewardPickerCheck;
        /// <summary>고른 카드 (rewardDisplayCards 중에서, 고른 순서).</summary>
        readonly List<CardInstance> rewardPicks = new();
        readonly Dictionary<CardInstance, Button> rewardPickerButtons = new();

        bool RewardPickerOpen => rewardPicker != null && rewardPicker.gameObject.activeSelf;

        // ════════════ 유물 줄 ════════════

        void InitializeRewardRelics()
        {
            rewardRelicButton = rewardListView.AddRelicRow((RectTransform)rewardNextButton.transform);
            rewardRelicButton.onClick.AddListener(() => ClaimRelics().Forget());
            BindTooltip(rewardRelicButton, () => string.Join("\n\n",
                ctx.Rewards.Relics.Select(relic => $"{relic.DisplayName}\n{relic.Description}")), () => T("relicReward"));
        }

        string RewardRelicLabel(BattleRewards rewards) =>
            $"{T("relicReward")}\n{string.Join(", ", rewards.Relics.Select(relic => relic.DisplayName))}";

        async Awaitable ClaimRelics()
        {
            if (!rewardScreenActive) return;
            if (await ctx.ClaimRewardRelics()) ShowRelics();   // 받은 유물을 왼쪽 유물 목록에 바로 표시
            RefreshRewardList();
        }

        // ════════════ 카드 고르기 창 ════════════

        /// <summary>창을 연다. 덱/더미 보기 창이 없어 만들 수 없으면 false.</summary>
        bool OpenRewardPicker()
        {
            if (!EnsureRewardPicker()) return false;
            rewardPicker.anchoredPosition = modal.anchoredPosition;   // 유물 수에 따라 원래 창의 위치가 바뀐다
            rewardPicker.gameObject.SetActive(true);
            rewardPicker.SetAsLastSibling();
            rewardPickerButtons.Clear();
            rewardPickerView.Render(rewardDisplayCards, cardPrefab, BindRewardPickerCard);
            FitRewardPicker(rewardDisplayCards.Count);
            RefreshRewardPicker();
            return true;
        }

        void CloseRewardPicker()
        {
            if (!RewardPickerOpen) return;
            CloseKeyword();
            rewardPicker.gameObject.SetActive(false);
            if (hoveredInfoOwner is Button owner && owner.transform.IsChildOf(rewardPicker)) EndInfoHover(owner);
        }

        void BindRewardPickerCard(Button button, CardInstance card)
        {
            rewardPickerButtons[card] = button;
            CachedCard(button).Bind(card, ToggleRewardPick, OnCardEntered, OnCardExited);
            RefreshCardView(button, card, showPlayability: false);
        }

        /// <summary>최대치보다 많이 골라도 막지 않는다. 대신 ✓가 꺼진다 (기획서 15장).</summary>
        void ToggleRewardPick(CardInstance card)
        {
            if (!rewardPicks.Remove(card)) rewardPicks.Add(card);
            RefreshRewardPicker();
        }

        void RefreshRewardPicker()
        {
            foreach (var entry in rewardPickerButtons) CachedCard(entry.Value).SetTarget(rewardPicks.Contains(entry.Key));
            int max = ctx.Rewards.MaxCardPicks;
            bool valid = rewardPicks.Count <= max;
            rewardPickerTitle.text = $"{string.Format(T("pickRewards"), max)}  ({rewardPicks.Count} / {max})";
            rewardPickerConfirm.interactable = valid;
            rewardPickerConfirm.image.color = valid ? Accent : new Color(0.45f, 0.45f, 0.45f);
            rewardPickerCheck.color = valid ? Color.white : new Color(0.7f, 0.7f, 0.7f);
        }

        async Awaitable ConfirmRewardPicks()
        {
            if (!rewardScreenActive || rewardTransitioning || !RewardPickerOpen) return;
            if (!await ctx.ClaimRewardCards(rewardPicks.Select(card => card.Data).ToList())) return;
            rewardPicks.Clear();
            OpenRewardList();
        }

        bool EnsureRewardPicker()
        {
            if (rewardPicker != null) return true;
            if (modal == null || modalContent == null) return false;

            var copy = Instantiate(modal.gameObject, modal.parent, false);
            copy.name = "RewardCardPicker";
            copy.SetActive(false);
            var root = (RectTransform)copy.transform;
            rewardPickerTitle = InCopy(modalTitle, root);
            rewardPickerScroll = InCopy(cardBrowserScroll, root);
            rewardPickerConfirm = InCopy(closeBrowserButton, root);
            var content = InCopy(modalContent, root);
            rewardPickerView = content != null ? content.GetComponent<BattleCardCollectionView>() : null;
            if (rewardPickerTitle == null || rewardPickerConfirm == null || rewardPickerView == null)
            {
                Destroy(copy);
                return false;
            }

            // 원래 창에 그려져 있던 카드 슬롯까지 복제되므로 비운다. 슬롯은 Render가 새로 만든다.
            foreach (Transform child in content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }

            // 닫기 버튼 자리를 ✓ 버튼으로 쓴다
            rewardPickerConfirm.name = "Confirm";
            ((RectTransform)rewardPickerConfirm.transform).sizeDelta = new Vector2(110f, 50f);
            rewardPickerCheck = rewardPickerConfirm.GetComponentInChildren<Text>(true);
            rewardPickerCheck.text = "✓";
            rewardPickerConfirm.onClick.AddListener(() => ConfirmRewardPicks().Forget());
            rewardPicker = root;
            return true;
        }

        /// <summary>원래 창(modal) 안의 컴포넌트에 대응하는 복제본 쪽 컴포넌트. 없으면 null.</summary>
        TPart InCopy<TPart>(TPart original, RectTransform copyRoot) where TPart : Component
        {
            if (original == null) return null;
            var path = new Stack<string>();
            for (var t = original.transform; t != modal; t = t.parent)
            {
                if (t == null) return null;   // 원래 창 밖의 컴포넌트
                path.Push(t.name);
            }
            var found = path.Count == 0 ? copyRoot : copyRoot.Find(string.Join("/", path));
            return found != null ? found.GetComponent<TPart>() : null;
        }

        /// <summary>카드 수에 맞춰 스크롤 영역 높이를 맞춘다 (원래 창의 RenderModal과 같은 계산).</summary>
        void FitRewardPicker(int count)
        {
            var content = (RectTransform)rewardPickerView.transform;
            var grid = content.GetComponent<GridLayoutGroup>();
            if (grid != null && rewardPickerScroll != null)
            {
                int rows = (count + grid.constraintCount - 1) / grid.constraintCount;
                float height = rows * grid.cellSize.y + Mathf.Max(0, rows - 1) * grid.spacing.y;
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(rewardPickerScroll.viewport.rect.height, height));
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (rewardPickerScroll == null) return;
            rewardPickerScroll.StopMovement();
            rewardPickerScroll.verticalNormalizedPosition = 1;
        }
    }
}
