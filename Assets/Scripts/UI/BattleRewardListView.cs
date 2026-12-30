using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    /// <summary>
    /// 전투 보상 목록. 위에서부터 유물(하나에 한 줄), 골드, HP 회복, 카드 순서로 보인다.
    /// 팬레터처럼 카드 보상에 영향을 주는 유물을 먼저 받도록 유물이 맨 위다.
    /// 네 줄이 넘으면 휠·드래그·스크롤바로 내려서 본다.
    /// </summary>
    public sealed class BattleRewardListView : MonoBehaviour
    {
        const float RowHeight = 105f, RowGap = 25f;
        const int VisibleRows = 4;
        /// <summary>아래에 줄이 더 있다는 것을 알 수 있게 다음 줄의 윗부분을 조금 보여 준다.</summary>
        const float ViewHeight = VisibleRows * RowHeight + 25f;
        [SerializeField] Button[] buttons;
        [SerializeField] Text[] labels;
        [SerializeField] RectTransform[] rows;
        readonly List<Button> relicButtons = new();
        RectTransform content;
        ScrollRect scroll;

        public void Configure(Button gold, Button healing, Button card)
        {
            buttons = new[] { gold, healing, card };
            labels = new Text[3]; rows = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                labels[i] = buttons[i].GetComponentInChildren<Text>();
                rows[i] = (RectTransform)buttons[i].transform;
            }
        }

        public void Render(BattleRewards state, string gold, string healing, string card)
        {
            for (int i = 0; i < relicButtons.Count; i++)
            {
                bool complete = i >= state.Relics.Count || state.IsRelicClaimed(state.Relics[i]);
                SetRow(relicButtons[i], relicButtons[i].GetComponentInChildren<Text>(true),
                    i < state.Relics.Count ? state.Relics[i].DisplayName : "", complete);
            }
            SetRow(buttons[0], labels[0], gold, state.GoldClaimed);
            SetRow(buttons[1], labels[1], healing, state.HealingClaimed);
            SetRow(buttons[2], labels[2], card, state.CardResolved);

            int row = 0;
            foreach (var button in relicButtons) Place(button, ref row);
            foreach (var button in buttons) Place(button, ref row);
            if (content == null) return;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(0f, row * RowHeight - RowGap));
        }

        public void ScrollToTop()
        {
            if (scroll == null) return;
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
        }

        void Place(Button button, ref int row)
        {
            if (!button.gameObject.activeSelf) return;
            var rect = (RectTransform)button.transform;
            var position = new Vector2(0f, -row++ * RowHeight);
            rect.DOKill();
            if (rect.anchoredPosition == position) return;
            rect.DOAnchorPos(position, .16f).SetUpdate(true).SetLink(button.gameObject);
        }

        static void SetRow(Button button, Text label, string text, bool complete)
        {
            if (label.text != text) label.text = text;
            if (button.gameObject.activeSelf == complete) button.gameObject.SetActive(!complete);
            button.interactable = !complete;
        }

        /// <summary>
        /// 유물 줄을 count개까지 만든다. 모자란 만큼만 카드 줄을 복제하고, 새 줄마다 bind(버튼, 번호)를 부른다.
        /// </summary>
        public void EnsureRelicRows(int count, Action<Button, int> bind)
        {
            while (relicButtons.Count < count)
            {
                var button = Instantiate(buttons[2], buttons[2].transform.parent);
                button.name = $"Relic{relicButtons.Count + 1}";
                button.onClick = new Button.ButtonClickedEvent();
                var label = button.GetComponentInChildren<Text>(true);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = label.fontSize;
                relicButtons.Add(button);
                bind(button, relicButtons.Count - 1);
            }
        }

        /// <summary>
        /// 줄들을 스크롤 영역 안으로 옮기고, 늘어난 높이만큼 패널을 늘리고 다음 전투 버튼을 내린다.
        /// 프리팹과 씬을 고치지 않으려고 실행할 때 한 번 만든다.
        /// </summary>
        public void BuildScroll(RectTransform nextButton)
        {
            if (scroll != null) return;
            var origin = rows[0].anchoredPosition;   // 첫 줄 자리
            float width = rows[0].rect.width;

            var viewport = Child("RewardRows", transform);
            viewport.anchoredPosition = origin;
            viewport.sizeDelta = new Vector2(width, ViewHeight);
            // 줄 사이 빈 곳에서도 휠과 드래그를 받는다
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Child("Content", viewport);
            content.sizeDelta = new Vector2(width, ViewHeight);
            foreach (var row in rows) row.SetParent(content, false);

            var track = Child("ScrollBar", transform);
            track.anchoredPosition = origin + new Vector2(width + 8f, 0f);
            track.sizeDelta = new Vector2(12f, ViewHeight);
            track.gameObject.AddComponent<Image>().color = new Color(0.61f, 0.76f, 0.94f);
            var handle = Child("Handle", track);
            handle.anchorMin = Vector2.zero;
            handle.anchorMax = Vector2.one;
            handle.sizeDelta = Vector2.zero;
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = new Color(0.10f, 0.16f, 0.23f);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handleImage;
            bar.direction = Scrollbar.Direction.BottomToTop;

            scroll = viewport.gameObject.AddComponent<BattleCardScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            float added = -origin.y + ViewHeight + 20f + nextButton.anchoredPosition.y;
            nextButton.anchoredPosition += Vector2.down * added;
            ((RectTransform)transform).sizeDelta += Vector2.up * added;
        }

        static RectTransform Child(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            return rect;
        }
    }
}
