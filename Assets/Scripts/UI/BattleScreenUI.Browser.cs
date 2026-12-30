using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace MoveCute
{
    public partial class BattleScreenUI
    {
        IEnumerable<CardInstance> openPile;
        CardInstance inspectedBrowserCard;

        void ConfigureBrowserCloseButton(Button button)
        {
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-12f, -12f);
            rect.sizeDelta = new Vector2(50f, 50f);
            button.image.color = Color.clear;
            var label = button.GetComponentInChildren<Text>(true);
            label.text = "×";
            label.color = modalTitle.color;
            label.fontSize = 32;
            label.resizeTextForBestFit = false;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;

            if (rect.Find("Border") != null) return;
            Border(Vector2.zero, Vector2.right, new Vector2(0, 2));
            Border(Vector2.up, Vector2.one, new Vector2(0, 2));
            Border(Vector2.zero, Vector2.up, new Vector2(2, 0));
            Border(Vector2.right, Vector2.one, new Vector2(2, 0));

            void Border(Vector2 min, Vector2 max, Vector2 size)
            {
                var edge = new GameObject("Border", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                edge.rectTransform.SetParent(rect, false);
                edge.rectTransform.anchorMin = min;
                edge.rectTransform.anchorMax = max;
                edge.rectTransform.sizeDelta = size;
                edge.color = modalTitle.color;
                edge.raycastTarget = false;
            }
        }

        void OpenCards(string title, IEnumerable<CardInstance> pile, bool hideOrder = false)
        {
            if (modal.gameObject.activeSelf && ReferenceEquals(openPile, pile))
            {
                CloseCardBrowser();
                return;
            }

            // 대상 지정 중에도 더미를 볼 수 있다. 지정(빨간 테두리)과 선택한 카드는 그대로 두고 창만 연다.
            if (ctx == null || (!M.CanInput && !ShopPanelOpen && !rewardScreenActive && pick == null)) return;
            if (pick == null) ClearSelection();
            else CloseKeyword();
            inspectedBrowserCard = null;
            viewedCards = hideOrder ? pile.OrderBy(c => c.Data.id, System.StringComparer.Ordinal)
                .ThenBy(c => string.Join(",", c.Moves.Select(d => (int)d)), System.StringComparer.Ordinal)
                .ThenBy(c => string.Join(",", c.Keywords.Select(k => k.ToString()).OrderBy(n => n, System.StringComparer.Ordinal)), System.StringComparer.Ordinal)
                .ThenBy(c => c.Cost).ThenBy(c => c.IsGrayed).ToList() : pile.ToList();
            openPile = pile;
            modalTitle.text = title;
            modal.gameObject.SetActive(true);
            modal.SetAsLastSibling();
            RenderModal();
        }

        void CloseCardBrowser()
        {
            openPile = null;
            inspectedBrowserCard = null;
            CloseKeyword();
            modal.gameObject.SetActive(false);
            if (hoveredInfoOwner is Button owner && owner.transform.IsChildOf(modal)) EndInfoHover(owner);
            RestorePanel();
        }

        void RenderModal()
        {
            browserView.Render(viewedCards, cardPrefab, BindBrowserCard);
            var grid = modalContent.GetComponent<GridLayoutGroup>();
            int rows = (viewedCards.Count + grid.constraintCount - 1) / grid.constraintCount;
            float height = rows * grid.cellSize.y + Mathf.Max(0, rows - 1) * grid.spacing.y;
            modalContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(cardBrowserScroll.viewport.rect.height, height));
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(modalContent);
            cardBrowserScroll.StopMovement();
            cardBrowserScroll.verticalNormalizedPosition = 1;
        }


    }
}
#if UNITY_EDITOR

namespace MoveCute
{
    public partial class BattleScreenUI
    {
        public void ConfigureCardBrowserScroll()
        {
            if (cardBrowserScroll != null)
            {
                UpgradeScrollInput();
                return;
            }
            foreach (string name in new[] { "Previous", "Next" })
            {
                var old = modal.Find(name);
                if (old != null) DestroyImmediate(old.gameObject);
            }
            var viewport = Box("Viewport", modal, 35, 110, 980, 840, Color.clear).rectTransform;
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            modalContent.SetParent(viewport, false);
            modalContent.anchorMin = new Vector2(0, 1);
            modalContent.anchorMax = new Vector2(1, 1);
            modalContent.pivot = new Vector2(0, 1);
            modalContent.anchoredPosition = Vector2.zero;
            modalContent.sizeDelta = new Vector2(0, 840);
            cardBrowserScroll = viewport.gameObject.AddComponent<BattleCardScrollRect>();
            cardBrowserScroll.viewport = viewport;
            cardBrowserScroll.content = modalContent;
            cardBrowserScroll.horizontal = false;
            cardBrowserScroll.vertical = true;
            cardBrowserScroll.movementType = ScrollRect.MovementType.Clamped;
            cardBrowserScroll.scrollSensitivity = 55;
            cardBrowserScroll.inertia = true;
            var track = Box("ScrollBar", modal, 1022, 110, 14, 840, Panel);
            track.raycastTarget = true;
            var handle = RelativeBox("Handle", track.transform, 0, 0, 1, 1, Pale);
            handle.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            cardBrowserScroll.verticalScrollbar = bar;
            cardBrowserScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        void UpgradeScrollInput()
        {
            if (cardBrowserScroll is BattleCardScrollRect) return;
            var old = cardBrowserScroll;
            var host = old.gameObject;
            var viewport = old.viewport;
            var content = old.content;
            var scrollbar = old.verticalScrollbar;
            var sensitivity = old.scrollSensitivity;
            var inertia = old.inertia;
            var deceleration = old.decelerationRate;
            var movement = old.movementType;
            var visibility = old.verticalScrollbarVisibility;
            DestroyImmediate(old);
            cardBrowserScroll = host.AddComponent<BattleCardScrollRect>();
            cardBrowserScroll.viewport = viewport;
            cardBrowserScroll.content = content;
            cardBrowserScroll.verticalScrollbar = scrollbar;
            cardBrowserScroll.verticalScrollbarVisibility = visibility;
            cardBrowserScroll.scrollSensitivity = sensitivity;
            cardBrowserScroll.inertia = inertia;
            cardBrowserScroll.decelerationRate = deceleration;
            cardBrowserScroll.movementType = movement;
            cardBrowserScroll.horizontal = false;
            cardBrowserScroll.vertical = true;
        }

        public void AddPanelSupports()
        {
            if (transform.Find("PanelSupports") != null) return;
            var supports = NewRect("PanelSupports", transform, 0, 0, 1920, 1080);
            supports.SetSiblingIndex(1); // Above the backdrop, behind both panel images.
            var color = new Color(.30f, .48f, .66f);
            Box("LeftSupport", supports, 210, 0, 14, 320, color);
            Box("RightSupport", supports, 525, 0, 14, 320, color);
        }

        public void UpdateRewardControls()
        {
            var skip = rewardCardsPanel.transform.Find("Skip");
            if (skip != null) DestroyImmediate(skip.gameObject);
            ((RectTransform)rewardBackButton.transform).anchoredPosition = new Vector2(265, -450);
        }
    }
}

#endif
