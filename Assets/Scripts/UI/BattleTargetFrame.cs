using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    /// <summary>One selection outline style, based on the original 3x3 board tile border.</summary>
    public static class BattleTargetFrame
    {
        // The original tile is (660 - two 5-unit gaps) / 3 wide, with a 2.5% border.
        public const float Thickness = (660f - 2f * 5f) / 3f * 0.025f;
        public static readonly Color Color = new(0.96f, 0.22f, 0.24f);

        public static void Apply(RectTransform frame)
        {
            Edge("Top", Vector2.up, Vector2.one, new Vector2(0, -Thickness), Vector2.zero);
            Edge("Bottom", Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, Thickness));
            Edge("Left", Vector2.zero, Vector2.up, Vector2.zero, new Vector2(Thickness, 0));
            Edge("Right", Vector2.right, Vector2.one, new Vector2(-Thickness, 0), Vector2.zero);

            void Edge(string name, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
            {
                var child = frame.Find(name);
                var image = child ? child.GetComponent<Image>()
                    : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                if (!child) image.rectTransform.SetParent(frame, false);
                image.rectTransform.anchorMin = min;
                image.rectTransform.anchorMax = max;
                image.rectTransform.offsetMin = offsetMin;
                image.rectTransform.offsetMax = offsetMax;
                image.color = Color;
                image.raycastTarget = false;
            }
        }
    }
}
