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
    /// 카드를 누르면 빨간 테두리로 선택하고, 다시 누르면 해제한다. 카드 아래의 ✓는 고른 장수가 최대치(기본 3장, 팬레터 4장) 이하일 때만 켜지며 누르면 확정된다.
    /// 우클릭·ESC는 확정하지 않고 보상 목록으로 돌아간다. 다시 열면 고르던 카드가 그대로 선택되어 있다.
    /// </summary>
    public partial class BattleScreenUI
    {
        RectTransform rewardPicker;
        Text rewardPickerTitle;
        BattleCardCollectionView rewardPickerView;
        ScrollRect rewardPickerScroll;
        Button rewardPickerConfirm;
        Text rewardPickerCheck;
        const float RewardPickerConfirmHeight = 60f, RewardPickerMargin = 24f;
        /// <summary>고른 카드 (rewardDisplayCards 중에서, 고른 순서).</summary>
        readonly List<CardInstance> rewardPicks = new();
        readonly Dictionary<CardInstance, Button> rewardPickerButtons = new();

        bool RewardPickerOpen => rewardPicker != null && rewardPicker.gameObject.activeSelf;

        // ════════════ 유물 줄 ════════════

        /// <summary>유물 하나에 한 줄. 이름만 쓰고, 마우스를 올리면 왼쪽 패널에 이름과 설명을 보여 준다.</summary>
        void BindRewardRelicRow(Button button, int index)
        {
            button.onClick.AddListener(() => ClaimRelic(index).Forget());
            BindTooltip(button, () => RewardRelic(index)?.Description ?? "", () => RewardRelic(index)?.DisplayName ?? "");
        }

        RelicData RewardRelic(int index) =>
            ctx?.Rewards != null && index < ctx.Rewards.Relics.Count ? ctx.Rewards.Relics[index] : null;

        async Awaitable ClaimRelic(int index)
        {
            if (!rewardScreenActive) return;
            if (await ctx.ClaimRewardRelic(RewardRelic(index))) ShowRelics();   // 받은 유물을 왼쪽 유물 목록에 바로 표시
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
            int max = ctx.RewardCardPicks;
            bool valid = rewardPicks.Count <= max;
            rewardPickerTitle.text = string.Format(T("pickRewards"), max);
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

            // 닫기 버튼을 ✓ 버튼으로 바꿔 카드 아래 가운데에 둔다
            rewardPickerConfirm.name = "Confirm";
            var confirm = (RectTransform)rewardPickerConfirm.transform;
            confirm.anchorMin = confirm.anchorMax = confirm.pivot = new Vector2(0.5f, 0f);
            confirm.anchoredPosition = new Vector2(0f, RewardPickerMargin);
            confirm.sizeDelta = new Vector2(160f, RewardPickerConfirmHeight);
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

        /// <summary>
        /// 창을 카드 줄 수에 딱 맞게 줄이고(카드 아래에 ✓ 버튼 자리만 남김) 보드와 같은 높이의 가운데에 둔다.
        /// 원래 창의 카드 영역보다 커지면 그 높이까지만 늘리고 스크롤한다.
        /// </summary>
        void FitRewardPicker(int count)
        {
            var content = (RectTransform)rewardPickerView.transform;
            var grid = content.GetComponent<GridLayoutGroup>();
            if (grid != null && rewardPickerScroll != null)
            {
                int rows = (count + grid.constraintCount - 1) / grid.constraintCount;
                float cardsHeight = rows * grid.cellSize.y + Mathf.Max(0, rows - 1) * grid.spacing.y;
                var viewport = rewardPickerScroll.viewport;
                float visible = Mathf.Min(cardsHeight, cardBrowserScroll.viewport.rect.height);
                viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visible);
                if (rewardPickerScroll.verticalScrollbar != null)
                    ((RectTransform)rewardPickerScroll.verticalScrollbar.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, visible);
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, cardsHeight);

                float height = -viewport.anchoredPosition.y + visible + RewardPickerConfirmHeight + RewardPickerMargin * 2;
                rewardPicker.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                var boardFrame = (RectTransform)board.transform.parent;
                rewardPicker.anchoredPosition = new Vector2(modal.anchoredPosition.x,
                    boardFrame.anchoredPosition.y - boardFrame.rect.height * 0.5f + height * 0.5f);
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (rewardPickerScroll == null) return;
            rewardPickerScroll.StopMovement();
            rewardPickerScroll.verticalNormalizedPosition = 1;
        }
    }
}
