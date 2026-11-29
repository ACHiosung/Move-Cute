using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public partial class BattleScreenUI
    {
        RectTransform boardTargetArea;
        readonly Vector3[] boardTargetCorners = new Vector3[4];

        bool PickingWholeBoard => ctx != null && ctx.CanAct && pick != null &&
            selectedCard != null && selectedCard.Data.target == TargetType.SelfTile &&
            pickable.Count == 1 && pickable.Contains(ctx.Player.Pos);

        bool TryConfirmBoardTarget()
        {
            if (!PickingWholeBoard) return false;
            // The wider hit area confirms use; SelfTile effects still receive the player's tile.
            Resolve(ctx.Player.Pos);
            return true;
        }

        void RefreshBoardTarget()
        {
            bool visible = PickingWholeBoard;
            if (visible)
            {
                if (!boardTargetArea) CreateBoardTargetArea();
                var root = (RectTransform)transform;
                var boardFrame = (RectTransform)board.transform.parent;
                boardFrame.GetWorldCorners(boardTargetCorners);
                var bottomLeft = root.InverseTransformPoint(boardTargetCorners[0]);
                var topRight = root.InverseTransformPoint(boardTargetCorners[2]);
                enemies.GetWorldCorners(boardTargetCorners);
                float enemyRight = root.InverseTransformPoint(boardTargetCorners[2]).x;
                float raisedCardTop = root.InverseTransformPoint(hand.TransformPoint(
                    new Vector3(0, hand.rect.yMax + BattleHandView.SelectionLift))).y;
                // Center the stroke in the remaining gap, then use the same spacing on every side.
                float centerPadding = Mathf.Max(0, (bottomLeft.y - raisedCardTop) * 0.5f);
                float padding = centerPadding + BattleTargetFrame.Thickness * 0.5f;
                boardTargetArea.position = root.TransformPoint(new Vector3(bottomLeft.x - padding, topRight.y + padding));
                boardTargetArea.sizeDelta = new Vector2(Mathf.Max(topRight.x, enemyRight) - bottomLeft.x + padding * 2,
                    topRight.y - bottomLeft.y + padding * 2);
            }
            if (boardTargetArea && boardTargetArea.gameObject.activeSelf != visible)
                boardTargetArea.gameObject.SetActive(visible);
        }

        void CreateBoardTargetArea()
        {
            var image = new GameObject("BoardTargetArea", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
            boardTargetArea = image.rectTransform;
            boardTargetArea.SetParent(transform, false);
            boardTargetArea.anchorMin = boardTargetArea.anchorMax = boardTargetArea.pivot = Vector2.up;
            // Browsers and keyword explanations remain above the confirmation area.
            boardTargetArea.SetSiblingIndex(modal.GetSiblingIndex());
            image.gameObject.AddComponent<BattleScreenPointer>().LeftClick = () => TryConfirmBoardTarget();
            BattleTargetFrame.Apply(boardTargetArea);
        }
    }
}
