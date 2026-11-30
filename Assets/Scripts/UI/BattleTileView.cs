using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public sealed class BattleTileView : MonoBehaviour
    {
        [SerializeField] Image background;
        [SerializeField] Text label;
        [SerializeField] GameObject targetFrame;
        bool targetFrameStyled;

        // 다음 턴 예고 표시: 오른쪽 위의 작은 원 (흰 테두리 + 발동 조건 색). 처음 쓸 때 만든다.
        const float MarkSize = 0.14f, MarkMargin = 0.05f, MarkGap = 0.03f, MarkBorder = 0.18f;   // 타일 한 변 대비 비율, 테두리는 원 대비
        readonly List<Image> intentMarks = new();
        static Sprite circle;

        public void CaptureReferences()
        {
            background = GetComponent<Image>();
            label = GetComponentInChildren<Text>();
            targetFrame = transform.Find("TargetFrame").gameObject;
        }
        public void Render(Color color, string text)
        {
            if (background.color != color) background.color = color;
            if (label.text != text) label.text = text;
        }
        public void SetTarget(bool value)
        {
            if (!targetFrameStyled)
            {
                BattleTargetFrame.Apply((RectTransform)targetFrame.transform);
                targetFrameStyled = true;
            }
            if (targetFrame.activeSelf != value) targetFrame.SetActive(value);
        }

        /// <summary>다음 턴 예고 원. 색 하나당 원 하나를 오른쪽 위부터 왼쪽으로 늘어놓는다. 비우면 모두 숨긴다.</summary>
        public void SetIntentMarks(IReadOnlyList<Color> colors)
        {
            while (intentMarks.Count < colors.Count) intentMarks.Add(CreateMark(intentMarks.Count));
            for (int i = 0; i < intentMarks.Count; i++)
            {
                bool show = i < colors.Count;
                var mark = intentMarks[i];
                if (mark.transform.parent.gameObject.activeSelf != show) mark.transform.parent.gameObject.SetActive(show);
                if (show && mark.color != colors[i]) mark.color = colors[i];
            }
        }

        /// <summary>원 하나 = 흰 원(테두리) 안에 색 원. 반환값은 색을 칠할 안쪽 원.</summary>
        Image CreateMark(int index)
        {
            float right = 1f - MarkMargin - index * (MarkSize + MarkGap);
            var border = NewCircle("IntentMark", transform, Color.white);
            border.rectTransform.anchorMin = new Vector2(right - MarkSize, 1f - MarkMargin - MarkSize);
            border.rectTransform.anchorMax = new Vector2(right, 1f - MarkMargin);
            border.rectTransform.offsetMin = border.rectTransform.offsetMax = Vector2.zero;

            var dot = NewCircle("Dot", border.transform, Color.white);
            dot.rectTransform.anchorMin = Vector2.one * MarkBorder;
            dot.rectTransform.anchorMax = Vector2.one * (1f - MarkBorder);
            dot.rectTransform.offsetMin = dot.rectTransform.offsetMax = Vector2.zero;
            return dot;
        }

        static Image NewCircle(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = Circle;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>코드로 만든 흰 원 (가장자리 부드럽게). 색은 Image.color로 입힌다.</summary>
        static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "IntentCircle",
                };
                var pixels = new Color32[size * size];
                float center = (size - 1) / 2f, radius = size / 2f - 1f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                        byte alpha = (byte)(Mathf.Clamp01(radius - distance + 0.5f) * 255);
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                circle.name = "IntentCircle";
                return circle;
            }
        }
    }
}
