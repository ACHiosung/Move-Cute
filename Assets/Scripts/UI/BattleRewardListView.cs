using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public sealed class BattleRewardListView : MonoBehaviour
    {
        const float RowHeight = 105f;
        [SerializeField] Button[] buttons;
        [SerializeField] Text[] labels;
        [SerializeField] RectTransform[] rows;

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

        public void Render(BattleRewards state, string gold, string healing, string card, string relics = "")
        {
            SetRow(0, gold, state.GoldClaimed);
            SetRow(1, healing, state.HealingClaimed);
            SetRow(2, card, state.CardResolved);
            if (buttons.Length > 3) SetRow(3, relics, state.RelicsClaimed);
            int row = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                if (!buttons[i].gameObject.activeSelf) continue;
                var position = new Vector2(30, -110 - row++ * RowHeight);
                if (rows[i].anchoredPosition == position) continue;
                rows[i].DOKill();
                rows[i].DOAnchorPos(position, .16f).SetUpdate(true).SetLink(buttons[i].gameObject);
            }
        }

        void SetRow(int i, string text, bool complete)
        {
            if (labels[i].text != text) labels[i].text = text;
            if (buttons[i].gameObject.activeSelf == complete) buttons[i].gameObject.SetActive(!complete);
            buttons[i].interactable = !complete;
        }

        /// <summary>
        /// 카드 줄을 복제해 유물 줄을 맨 아래에 만든다. 프리팹과 씬을 고치지 않으려고 실행할 때 한 번 만든다.
        /// 줄이 하나 늘어나는 만큼 패널을 늘리고 다음 전투 버튼을 내린다. 버튼에 입력을 연결하기 전에 부른다.
        /// </summary>
        public Button AddRelicRow(RectTransform nextButton)
        {
            var button = Instantiate(buttons[2], buttons[2].transform.parent);
            button.name = "Relics";
            var label = button.GetComponentInChildren<Text>(true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = label.fontSize;
            System.Array.Resize(ref buttons, 4);
            System.Array.Resize(ref labels, 4);
            System.Array.Resize(ref rows, 4);
            buttons[3] = button;
            labels[3] = label;
            rows[3] = (RectTransform)button.transform;
            ((RectTransform)transform).sizeDelta += Vector2.up * RowHeight;
            nextButton.anchoredPosition += Vector2.down * RowHeight;
            return button;
        }
    }
}
