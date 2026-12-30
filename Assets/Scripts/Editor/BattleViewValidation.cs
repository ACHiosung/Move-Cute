using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MoveCute.UIEditor
{
    /// <summary>Editor-only behavioral checks without adding an assembly/package dependency to the game.</summary>
    public static class BattleViewValidation
    {
        [MenuItem("MoveCute/UI/Validate Board Target Area")]
        public static void ValidateBoardTargetArea()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BattleScreenSceneBuilder.PrefabPath);
            var instance = Object.Instantiate(source);
            var enemy = ScriptableObject.CreateInstance<GravekeeperData>();
            try
            {
                instance.GetComponent<Canvas>().enabled = false;
                instance.GetComponent<CanvasScaler>().enabled = false;
                var root = (RectTransform)instance.transform;
                root.localScale = Vector3.one;
                root.sizeDelta = new Vector2(1920, 1080);
                var ui = instance.GetComponent<BattleScreenUI>();
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                object Call(string method, params object[] args) => typeof(BattleScreenUI).GetMethod(method, flags).Invoke(ui, args);
                void Set(string field, object value) => typeof(BattleScreenUI).GetField(field, flags).SetValue(ui, value);
                T Field<T>(string field) => (T)typeof(BattleScreenUI).GetField(field, flags).GetValue(ui);
                Call("InitializeViews");
                enemy.startMorale = 26; enemy.prayMorale = 0; enemy.curseTiles = 0;
                var ctx = new BattleContext(new RunState(123), new BattleConfig(), new[] { enemy });
                ctx.StartBattle().GetAwaiter().GetResult();
                Set("ctx", ctx);
                var tile = Object.Instantiate(ui.tilePrefab, ui.board.transform);
                tile.gameObject.SetActive(true);
                Field<System.Collections.Generic.Dictionary<Vector2Int, Button>>("tiles").Add(ctx.Player.Pos, tile);
                Field<System.Collections.Generic.Dictionary<Button, BattleTileView>>("boardViews").Add(tile, tile.GetComponent<BattleTileView>());
                var enemyButton = Object.Instantiate(ui.enemyPrefab, ui.enemies);
                enemyButton.gameObject.SetActive(true);
                var enemyView = enemyButton.GetComponent<BattleEnemyView>();
                Field<System.Collections.Generic.Dictionary<Button, BattleEnemyView>>("unitViews").Add(enemyButton, enemyView);
                LayoutRebuilder.ForceRebuildLayoutImmediate(ui.enemies);
                var bar = (RectTransform)enemyButton.transform.Find("Bar");
                enemyView.SetStatuses(new[] { new Status(StatusIds.Hesitation, 1) });
                var hesitation = (RectTransform)enemyButton.transform.Find("Hesitation");
                float barRightX = root.InverseTransformPoint(bar.TransformPoint(new Vector3(bar.rect.xMax, 0))).x;
                float hesitationLeftX = root.InverseTransformPoint(hesitation.TransformPoint(new Vector3(hesitation.rect.xMin, 0))).x;

                foreach (string id in new[] { "counter", "chainbomb", "detonate" })
                {
                    string asset = id == "counter" ? "Basic/Card_Counter" : id == "chainbomb" ? "Bomb/Card_ChainBomb" : "Bomb/Card_Detonate";
                    var card = AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/" + asset + ".asset").CreateCard();
                    var cardButton = Object.Instantiate(ui.cardPrefab, ui.hand);
                    cardButton.gameObject.SetActive(true);
                    cardButton.GetComponent<BattleCardView>().Bind(card, null, null, null);
                    Field<System.Collections.Generic.Dictionary<CardInstance, Button>>("cards").Add(card, cardButton);
                    ui.handView.Add((RectTransform)cardButton.transform);
                    Set("selectedCard", card);
                    var pending = ui.PickTile(new[] { ctx.Player.Pos }, "test");
                    var area = Field<RectTransform>("boardTargetArea");
                    Check(area && area.gameObject.activeSelf, "All SelfTile cards, including chainbomb/detonate, must show the large confirmation area.");
                    Check(!tile.transform.Find("TargetFrame").gameObject.activeSelf,
                        "Wide targeting must replace the self-tile frame.");
                    var boardFrame = (RectTransform)ui.board.transform.parent;
                    var left = area.InverseTransformPoint(boardFrame.TransformPoint(boardFrame.rect.min));
                    var right = area.InverseTransformPoint(boardFrame.TransformPoint(boardFrame.rect.max));
                    Check(area.rect.Contains(left) && area.rect.Contains(right), "Confirmation area must surround the complete board.");
                    Check(area.GetSiblingIndex() < ui.modal.GetSiblingIndex(), "Card browsers must remain above the confirmation area.");
                    var bottomEdge = (RectTransform)area.Find("Bottom");
                    float borderY = root.InverseTransformPoint(bottomEdge.TransformPoint(bottomEdge.rect.center)).y;
                    float boardBottomY = root.InverseTransformPoint(boardFrame.TransformPoint(boardFrame.rect.min)).y;
                    var cardRect = (RectTransform)cardButton.transform;
                    float cardTopY = root.InverseTransformPoint(cardRect.TransformPoint(cardRect.rect.max)).y;
                    Check(Mathf.Abs(borderY - (boardBottomY + cardTopY) * 0.5f) < 0.01f,
                        "The bottom stroke must be centered between the board and the raised card's top edge.");
                    float padding = boardBottomY - borderY;
                    var leftEdge = (RectTransform)area.Find("Left");
                    var topEdge = (RectTransform)area.Find("Top");
                    var rightEdge = (RectTransform)area.Find("Right");
                    float boardLeftX = root.InverseTransformPoint(boardFrame.TransformPoint(boardFrame.rect.min)).x;
                    float boardTopY = root.InverseTransformPoint(boardFrame.TransformPoint(boardFrame.rect.max)).y;
                    Check(Mathf.Abs(boardLeftX - root.InverseTransformPoint(leftEdge.TransformPoint(leftEdge.rect.center)).x - padding) < 0.01f &&
                        Mathf.Abs(root.InverseTransformPoint(topEdge.TransformPoint(topEdge.rect.center)).y - boardTopY - padding) < 0.01f,
                        "The top, left and bottom strokes must use the same clearance.");
                    float borderX = root.InverseTransformPoint(rightEdge.TransformPoint(rightEdge.rect.center)).x;
                    float areaRightX = root.InverseTransformPoint(area.TransformPoint(area.rect.max)).x;
                    Check(Mathf.Abs(borderX - (barRightX + hesitationLeftX) * 0.5f) < 0.01f &&
                        borderX - BattleTargetFrame.Thickness * 0.5f > barRightX && areaRightX < hesitationLeftX,
                        "The right stroke and confirmation hit area must end in the gap before hesitation.");
                    enemyView.SetStatuses(Array.Empty<Status>());
                    Call("RefreshBoardTarget");
                    Check(Mathf.Abs(root.InverseTransformPoint(area.TransformPoint(area.rect.max)).x - areaRightX) < 0.01f,
                        "Hiding hesitation must keep the right edge in place.");
                    enemyView.SetStatuses(new[] { new Status(StatusIds.Hesitation, 1) });
                    Check(root.InverseTransformPoint(area.TransformPoint(area.rect.min)).y > cardTopY,
                        "The confirmation area must not overlap a raised card.");
                    foreach (var frame in new[] { area, (RectTransform)tile.transform.Find("TargetFrame"),
                        (RectTransform)cardButton.transform.Find("TargetFrame") })
                    {
                        Check(Mathf.Abs(((RectTransform)frame.Find("Top")).rect.height - BattleTargetFrame.Thickness) < 0.01f &&
                            Mathf.Abs(((RectTransform)frame.Find("Left")).rect.width - BattleTargetFrame.Thickness) < 0.01f,
                            "Board, tile and card target frames must share the original board-tile thickness.");
                    }
                    var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                    area.GetComponent<BattleScreenPointer>().OnPointerClick(pointer);
                    Check(pending.GetAwaiter().GetResult() == ctx.Player.Pos, "Confirmation must preserve SelfTile's original effect target.");
                    Check(!area.gameObject.activeSelf, "Confirmation must hide the large frame before effects begin.");
                }

                Set("selectedCard", AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Basic/Card_Counter.asset").CreateCard());
                typeof(BattleContext).GetProperty("Phase").SetValue(ctx, BattlePhase.Resolving);
                var effectPick = ui.PickTile(new[] { ctx.Player.Pos }, "effect selection");
                Check(!Field<RectTransform>("boardTargetArea").gameObject.activeSelf &&
                    tile.transform.Find("TargetFrame").gameObject.activeSelf,
                    "A tile choice during effect resolution must keep individual targeting.");
                Call("OnTileClick", ctx.Player.Pos);
                Check(effectPick.GetAwaiter().GetResult() == ctx.Player.Pos, "Effect selections must still resolve normally.");

                typeof(BattleContext).GetProperty("Phase").SetValue(ctx, BattlePhase.PlayerAction);
                var cancelled = ui.PickTile(new[] { ctx.Player.Pos }, "cancel");
                Call("Resolve", new object[] { null });
                Check(cancelled.GetAwaiter().GetResult() == null && !Field<RectTransform>("boardTargetArea").gameObject.activeSelf,
                    "Cancelling must clear the large confirmation frame.");
                enemyView.SetTarget(true);
                var enemyFrame = (RectTransform)enemyButton.transform.Find("Art/TargetFrame");
                Check(Mathf.Abs(((RectTransform)enemyFrame.Find("Top")).rect.height - BattleTargetFrame.Thickness) < 0.01f,
                    "Enemy targeting must use the same outline thickness as board, card and tile targeting.");
                Debug.Log("Board target validation passed: all SelfTile cards, hesitation exclusion, midpoint clearance, no raised-card overlap, uniform original thickness, effect selection and cancel.");
            }
            finally { Object.DestroyImmediate(instance); Object.DestroyImmediate(enemy); }
        }

        [MenuItem("MoveCute/UI/Validate Description Keywords")]
        public static void ValidateDescriptionKeywords()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var terms = new[] {
                new BattleKeywordDescription.Term("Bomb", "Bomb"),
                new BattleKeywordDescription.Term("Bomb", "Bombs"),
                new BattleKeywordDescription.Term("ChainBomb", "Chain Bombs"),
                new BattleKeywordDescription.Term("Lock", "Lock"),
                new BattleKeywordDescription.Term("Unlock", "unlocked"),
                new BattleKeywordDescription.Term("AutoLock", "자동 잠금"),
                new BattleKeywordDescription.Term("Lock", "잠금"),
                new BattleKeywordDescription.Term("Hesitation", "주저"),
            };
            var spans = new System.Collections.Generic.List<BattleKeywordDescription.Span>();
            string formatted = BattleKeywordDescription.Format("Chain Bombs, Bombs. Block unlocked. 자동 잠금과 주저를 부여합니다.", terms, spans);
            Check(formatted.Contains("<b>Chain Bombs</b>") && !formatted.Contains("Chain <b>Bombs</b>") &&
                formatted.Contains("Block <b>unlocked</b>") && formatted.Contains("<b>자동 잠금</b>과 <b>주저</b>를"),
                "Prefer complete keyword names, preserve Korean particles and avoid matching inside English words.");
            Check(spans.Count == 5, "Repeated and nested keyword names must each resolve exactly once.");

            var go = new GameObject("KeywordDescriptionValidation", typeof(RectTransform), typeof(Text));
            var font = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Arial" }, 23);
            try
            {
                var text = go.GetComponent<Text>();
                text.font = font;
                text.fontSize = 23;
                text.alignment = TextAnchor.UpperLeft;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                var rect = (RectTransform)go.transform;
                rect.sizeDelta = new Vector2(92, 1000);
                var links = go.AddComponent<BattleKeywordDescription>();
                foreach (string sample in new[] { "x Chain Bombs and Bombs.", "x\n자동 잠금과 주저를 부여합니다." })
                {
                    links.SetDescription(sample, terms);
                    BattleKeywordDescription.Format(sample, terms, spans);
                    using var mesh = new VertexHelper();
                    typeof(Text).GetMethod("OnPopulateMesh", System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null)
                        .Invoke(text, new object[] { mesh });
                    int originalVertices = mesh.currentVertCount;
                    links.ModifyMesh(mesh);
                    Check(mesh.currentVertCount > originalVertices, "Keyword text must include visible underline geometry.");
                    Vector2 hit = Vector2.zero;
                    foreach (var span in spans)
                    {
                        for (int i = span.Start; i < span.Start + span.Length; i++)
                        {
                            var first = UIVertex.simpleVert; var opposite = UIVertex.simpleVert;
                            mesh.PopulateUIVertex(ref first, i * 4);
                            mesh.PopulateUIVertex(ref opposite, i * 4 + 2);
                            hit = (first.position + opposite.position) * 0.5f;
                            Check(links.KeywordAt(hit) == span.Key, "Every glyph, including wrapped lines, must open its own keyword.");
                        }
                    }
                    int enters = 0, exits = 0;
                    links.KeywordEntered = _ => enters++;
                    links.KeywordExited = () => exits++;
                    var pointer = new PointerEventData(null) { position = rect.TransformPoint(hit) };
                    links.OnPointerMove(pointer);
                    links.OnPointerMove(pointer);
                    Check(enters == 1, "Moving within one keyword must not reopen its explanation.");
                    links.OnPointerExit(pointer);
                    Check(exits == 1, "Leaving a keyword must close its explanation.");
                    links.OnPointerMove(pointer);
                    links.SetDescription("No linked terms here.", terms);
                    Check(exits == 2 && links.KeywordAt(hit) == null, "Replacing the card must clear stale hover regions and explanations.");
                    Debug.Log("Description keyword mesh and hover passed: " + sample.Replace("\n", " / "));
                }
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(font); }
            ValidateKeywordAccess();
            Debug.Log("Description keyword validation passed.");
        }

        static void ValidateKeywordAccess()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BattleScreenSceneBuilder.PrefabPath);
            var instance = Object.Instantiate(source);
            var data = ScriptableObject.CreateInstance<CardData>();
            try
            {
                var ui = instance.GetComponent<BattleScreenUI>();
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                void Call(string method, params object[] args) => typeof(BattleScreenUI).GetMethod(method, flags).Invoke(ui, args);
                var terms = (System.Collections.Generic.List<BattleKeywordDescription.Term>)
                    typeof(BattleScreenUI).GetMethod("DescriptionKeywordTerms", flags).Invoke(ui, null);
                var spans = new System.Collections.Generic.List<BattleKeywordDescription.Span>();
                const string drawText = "Draw 1 card. 드로우. 카드를 1장 뽑습니다.";
                Check(BattleKeywordDescription.Format(drawText, terms, spans) == drawText && spans.Count == 0,
                    "Draw instructions must remain plain text without keyword hit regions.");
                Call("InitializeViews");
                Call("InitializeKeywords");

                var card = CardInstance.Create(data);
                card.Keywords.Add(new Keyword_Retain());
                var button = Object.Instantiate(ui.cardPrefab, ui.hand);
                button.gameObject.SetActive(true);
                var view = button.GetComponent<BattleCardView>();
                bool clicked = false;
                view.Bind(card, _ => clicked = true, null, null);
                view.Render(null, null, Color.white, Array.Empty<Direction>(), Array.Empty<Sprite>(), false, false);
                var icon = button.transform.Find("AddedKeyword");
                Check(icon && icon.gameObject.activeSelf && !icon.GetComponent<Image>().raycastTarget &&
                    !icon.GetComponentInChildren<Text>().raycastTarget && !icon.GetComponent<BattleScreenPointer>() &&
                    button.image.raycastTarget, "The added keyword must remain visible and pass pointer input to the card.");
                button.onClick.Invoke();
                Check(clicked, "The card must retain its click action.");

                Call("ShowCard", card);
                var links = ui.detailDescription.GetComponent<BattleKeywordDescription>();
                var detailKeyword = ui.detailDescription.transform.parent.Find("Keywords/Keyword").GetComponent<BattleScreenPointer>();
                var pointer = new PointerEventData(null);
                links.KeywordEntered("Lock");
                detailKeyword.OnPointerEnter(pointer);
                Check(!ui.keywordPanel.gameObject.activeSelf, "Previewing a card must not enable keyword explanations.");
                detailKeyword.OnPointerExit(pointer);

                typeof(BattleScreenUI).GetField("selectedCard", flags).SetValue(ui, card);
                links.KeywordEntered("Lock");
                Check(ui.keywordPanel.gameObject.activeSelf, "Selecting the card must enable inline keyword explanations.");
                links.KeywordExited();
                detailKeyword.OnPointerEnter(pointer);
                Check(ui.keywordPanel.gameObject.activeSelf, "Selecting the card must enable added keywords in the detail panel.");
                detailKeyword.OnPointerExit(pointer);

                ui.modal.gameObject.SetActive(true);
                detailKeyword.OnPointerEnter(pointer);
                Check(!ui.keywordPanel.gameObject.activeSelf, "The hand selection must not enable keywords in the browser.");
                detailKeyword.OnPointerExit(pointer);
                Call("InspectBrowserCard", card);
                detailKeyword.OnPointerEnter(pointer);
                Check(ui.keywordPanel.gameObject.activeSelf, "Clicking a browser card must enable keywords in its detail panel.");
                detailKeyword.OnPointerExit(pointer);
            }
            finally { Object.DestroyImmediate(instance); Object.DestroyImmediate(data); }
        }

        [MenuItem("MoveCute/UI/Validate Enemy Bounds")]
        public static void ValidateEnemyBounds()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BattleScreenSceneBuilder.PrefabPath);
            foreach (float width in new[] { 1920f, 2560f, 3440f })
            {
                var instance = Object.Instantiate(source);
                try
                {
                    instance.GetComponent<Canvas>().enabled = false;
                    instance.GetComponent<CanvasScaler>().enabled = false;
                    var root = (RectTransform)instance.transform;
                    root.sizeDelta = new Vector2(width, 1080);
                    // Initialization must also work before the canvas has a usable scale.
                    root.localScale = Vector3.zero;
                    var ui = instance.GetComponent<BattleScreenUI>();
                    typeof(BattleScreenUI).GetMethod("InitializeViews",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(ui, null);
                    root.localScale = Vector3.one;

                    var enemy = Object.Instantiate(ui.enemyPrefab, ui.enemies);
                    enemy.gameObject.SetActive(true);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(ui.enemies);
                    var boardFrame = (RectTransform)ui.board.transform.parent;
                    var background = (RectTransform)root.Find("Background");
                    var enemyRect = (RectTransform)enemy.transform;
                    float boardRight = boardFrame.TransformPoint(new Vector3(boardFrame.rect.xMax, 0, 0)).x;
                    float backgroundRight = background.TransformPoint(new Vector3(background.rect.xMax, 0, 0)).x;
                    float center = enemyRect.TransformPoint(enemyRect.rect.center).x;
                    Check(Mathf.Abs(center - (boardRight + backgroundRight) * 0.5f) < 0.1f,
                        $"Enemy must remain centered inside the background at canvas width {width}.");

                    var view = enemy.GetComponent<BattleEnemyView>();
                    view.SetStatuses(Array.Empty<Status>());
                    var hesitation = (RectTransform)enemy.transform.Find("Hesitation");
                    var painImmunity = (RectTransform)enemy.transform.Find("PainImmunity");
                    Check(!hesitation.gameObject.activeSelf, "Initial zero hesitation must be hidden.");
                    Check(!painImmunity.gameObject.activeSelf, "Inactive pain immunity must be hidden.");
                    view.SetStatuses(new[] { new Status(StatusIds.Hesitation, 1) });
                    Check(hesitation.gameObject.activeSelf, "Positive hesitation must be visible.");
                    float enemyLeft = enemyRect.TransformPoint(new Vector3(enemyRect.rect.xMin, 0, 0)).x;
                    float enemyRight = enemyRect.TransformPoint(new Vector3(enemyRect.rect.xMax, 0, 0)).x;
                    float hesitationRight = hesitation.TransformPoint(new Vector3(hesitation.rect.xMax, 0, 0)).x;
                    Check(enemyLeft >= boardRight && enemyRight <= backgroundRight && hesitationRight <= backgroundRight,
                        $"Enemy and hesitation must fit inside the background at canvas width {width}.");
                    Check(Mathf.Abs(enemyRect.TransformPoint(enemyRect.rect.center).x - center) < 0.1f,
                        "Showing hesitation must not move the enemy.");
                    view.SetStatuses(new[] { new Status(StatusIds.Hesitation, 1), new Status(StatusIds.PainImmunity, 1) });
                    Check(painImmunity.gameObject.activeSelf &&
                        painImmunity.TransformPoint(painImmunity.rect.min).y > hesitation.TransformPoint(hesitation.rect.max).y,
                        "Both status icons must be visible without overlapping.");
                    var bar = (RectTransform)enemy.transform.Find("Bar");
                    Check(painImmunity.TransformPoint(painImmunity.rect.min).x > bar.TransformPoint(bar.rect.max).x &&
                        painImmunity.TransformPoint(painImmunity.rect.max).x <= backgroundRight,
                        "Pain immunity must fit to the right of the morale bar, inside the background.");
                    view.SetStatuses(new[] { new Status(StatusIds.PainImmunity, 1) });
                    Check(!hesitation.gameObject.activeSelf && painImmunity.gameObject.activeSelf &&
                        Mathf.Abs(painImmunity.TransformPoint(painImmunity.rect.center).y - bar.TransformPoint(bar.rect.center).y) < 0.01f,
                        "Pain immunity alone must align with the morale bar.");
                    view.SetStatuses(new[] { new Status(StatusIds.Hesitation, 0) });
                    Check(!hesitation.gameObject.activeSelf, "Returning to zero must hide hesitation.");
                    Check(!painImmunity.gameObject.activeSelf, "Removing pain immunity must hide its icon.");
                    Debug.Log($"Enemy bounds passed: canvas={width}, center={center}, backgroundRight={backgroundRight}, hesitationRight={hesitationRight}");
                }
                finally { Object.DestroyImmediate(instance); }
            }
        }

        [MenuItem("MoveCute/UI/Validate Runtime Views")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            var root = new GameObject("ViewValidation", typeof(RectTransform));
            CardData data = null;
            GravekeeperData enemyData = null;
            try
            {
                var handRoot = Rect("Hand", root.transform, 870, 175);
                var hand = handRoot.gameObject.AddComponent<BattleHandView>();
                var first = Rect("First", handRoot, 1, 1);
                var hitArea = first.gameObject.AddComponent<Image>();
                hand.Add(first); hand.ApplyIfDirty();
                int initial = hand.LayoutPasses;
                for (int i = 0; i < 1000; i++) hand.ApplyIfDirty();
                Check(hand.LayoutPasses == initial, "Idle hand must not repeat layout.");
                hand.Select(first); hand.ApplyIfDirty();
                Check(hand.LayoutPasses == initial + 1 && first.anchoredPosition.y == 26, "Selection must invalidate layout once.");
                hand.Select(null);
                hand.ApplyIfDirty();
                Vector2 nearOriginalBottom = first.TransformPoint(new Vector2(first.rect.center.x, first.rect.yMin + 1));
                hand.Hover(first);
                hand.ApplyIfDirty();
                Check(first.anchoredPosition.y == 26 &&
                    RectTransformUtility.RectangleContainsScreenPoint(first, nearOriginalBottom, null, hitArea.raycastPadding),
                    "Hover must raise the card without losing the original lower hit area.");
                hand.Hover(null);
                hand.ApplyIfDirty();
                Check(first.anchoredPosition.y == 0 && hitArea.raycastPadding == Vector4.zero,
                    "Leaving hover must restore the resting card and hit area.");

                var source = AssetDatabase.LoadAssetAtPath<GameObject>(BattleScreenSceneBuilder.PrefabPath).GetComponent<BattleScreenUI>();
                var collection = Rect("Collection", root.transform, 600, 300).gameObject.AddComponent<BattleCardCollectionView>();
                data = ScriptableObject.CreateInstance<CardData>();
                var cards = new[] { CardInstance.Create(data), CardInstance.Create(data) };
                Action<Button, CardInstance> bind = (button, card) => button.GetComponent<BattleCardView>().Bind(card, null, null, null);
                collection.Render(cards, source.cardPrefab, bind);
                var slot = collection.transform.GetChild(0);
                collection.Render(cards, source.cardPrefab, bind);
                Check(collection.Capacity == 2 && collection.transform.GetChild(0) == slot, "Reopening must reuse card slots.");

                var scroll = Rect("Scroll", root.transform, 300, 200).gameObject.AddComponent<BattleCardScrollRect>();
                scroll.inertia = true;
                scroll.velocity = new Vector2(0, 900);
                scroll.OnScroll(new PointerEventData(null) { scrollDelta = Vector2.up });
                Check(scroll.velocity == Vector2.zero && scroll.inertia, "Wheel must clear old velocity while retaining drag inertia support.");

                var image = Rect("Image", root.transform, 100, 100).gameObject.AddComponent<Image>();
                image.color = new Color(.8f, .4f, .2f, .7f);
                var backdrop = root.AddComponent<BattleBackdropView>();
                backdrop.Enter(new[] { image.transform }, new[] { image.gameObject });
                Check(image.color == new Color(.8f, .4f, .2f, .7f), "Tint must not mutate the source color/alpha.");
                Check(image.canvasRenderer.GetColor().a == 1 && image.GetComponent<CanvasGroup>().alpha == 1, "Tint must not reduce opacity.");
                backdrop.Exit();
                Check(!backdrop.IsDimmed && image.GetComponent<CanvasGroup>().blocksRaycasts, "Exit must restore input.");

                var group = image.GetComponent<CanvasGroup>();
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                group.alpha = .7f; group.interactable = group.blocksRaycasts = false;
                var originalTint = new Color(.8f, .7f, .6f, .9f);
                image.canvasRenderer.SetColor(originalTint);
                backdrop.Enter(new[] { image.transform }, new[] { image.gameObject });
                Check(group.alpha == .7f && image.canvasRenderer.GetColor().a == originalTint.a, "Dimming must preserve existing opacity.");
                backdrop.Exit();
                Check(group.alpha == .7f && !group.interactable && !group.blocksRaycasts && image.canvasRenderer.GetColor() == originalTint,
                    "Backdrop must restore pre-existing tint and input locks.");

                enemyData = ScriptableObject.CreateInstance<GravekeeperData>();
                enemyData.startMorale = 10; enemyData.prayMorale = 0; enemyData.curseTiles = 0;
                var victory = BattleFixture(data, enemyData);
                var originalHand = new System.Collections.Generic.HashSet<CardInstance>(victory.Piles.Hand);
                victory.Events.TurnEnd.Add(() => victory.ChangeMorale(EffectSource.System, victory.Enemies[0], -100));
                victory.EndTurn().GetAwaiter().GetResult();
                Check(victory.Phase == BattlePhase.Won && originalHand.SetEquals(victory.Piles.Hand) && victory.Piles.Discard.Count == 0,
                    "End-turn victory must retain the real hand without discarding or reconstructing it.");
                Check(victory.Rewards != null && victory.Rewards.Gold == 10 && victory.Rewards.Healing == 2,
                    "Battle must generate rewards without a UI presenter.");

                var rebound = BattleFixture(data, enemyData);
                rebound.Events.TurnEnd.Add(async () =>
                {
                    await rebound.ChangeMorale(EffectSource.System, rebound.Enemies[0], -100);
                    await rebound.ChangeMorale(EffectSource.System, rebound.Enemies[0], 200);
                });
                rebound.EndTurn().GetAwaiter().GetResult();
                Check(!rebound.IsOver && rebound.Turn == 2 && rebound.Piles.Discard.Count == 6 && rebound.Piles.Hand.Count == 6,
                    "Finish all reactions before judging; continuing battles still discard and draw normally.");

                var limited = BattleFixture(data, enemyData, 1);
                var finalHand = new System.Collections.Generic.HashSet<CardInstance>(limited.Piles.Hand);
                limited.EndTurn().GetAwaiter().GetResult();
                Check(limited.IsOver && finalHand.SetEquals(limited.Piles.Hand) && limited.Piles.Discard.Count == 0,
                    "Turn-limit battle completion must not discard the final hand.");
                Debug.Log("UI validation passed: layouts/pools/scroll, exact backdrop restore, terminal hand, complete reactions, headless rewards.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (data) Object.DestroyImmediate(data);
                if (enemyData) Object.DestroyImmediate(enemyData);
            }
        }

        static BattleContext BattleFixture(CardData card, EnemyData enemy, int turnLimit = 3)
        {
            var run = new RunState(123);
            for (int i = 0; i < 12; i++) run.Deck.Add(CardInstance.Create(card));
            var battle = new BattleContext(run, new BattleConfig { turnLimit = turnLimit }, new[] { enemy });
            battle.StartBattle().GetAwaiter().GetResult();
            return battle;
        }

        [MenuItem("MoveCute/UI/Validate Enemy Statuses")]
        public static void ValidateEnemyStatuses()
        {
            var data = ScriptableObject.CreateInstance<GravekeeperData>();
            var whipData = ScriptableObject.CreateInstance<HesitationCountRelicData>();
            bool originalMoraleOption = BattleTestOptions.InfiniteEnemyMorale;
            bool originalHpOption = BattleTestOptions.InfinitePlayerHp;
            try
            {
                BattleTestOptions.InfiniteEnemyMorale = false;
                BattleTestOptions.InfinitePlayerHp = false;
                data.startMorale = 100;
                data.prayMorale = 0;
                data.curseTiles = 0;
                var run = new RunState(123);
                var whip = (HesitationCountRelic)whipData.CreateRelic();
                run.Relics.Add(whip);
                var ctx = new BattleContext(run, new BattleConfig { turnLimit = 5 }, new[] { data, data, data });
                ctx.StartBattle().GetAwaiter().GetResult();
                var first = ctx.Enemies[0];
                var second = ctx.Enemies[1];
                var third = ctx.Enemies[2];
                var immunity = new PainImmunityEffect();
                immunity.Execute(ctx, new EffectSource(first), EffectTarget.None).GetAwaiter().GetResult();
                immunity.Execute(ctx, new EffectSource(first), EffectTarget.None).GetAwaiter().GetResult();
                Check(ctx.GetStatusStacks(first, StatusIds.PainImmunity) == 1, "Pain immunity must not stack.");
                ctx.DealDamage(EffectSource.System, first, 5).GetAwaiter().GetResult();
                ctx.DealDamage(EffectSource.System, second, 5).GetAwaiter().GetResult();
                Check(first.Hp == 96 && second.Hp == 95, "Pain immunity must restore one morale per hit only to its holder.");
                immunity.Execute(ctx, new EffectSource(third), EffectTarget.None).GetAwaiter().GetResult();
                ctx.DealDamage(EffectSource.System, third, 100).GetAwaiter().GetResult();
                Check(third.Hp == 0, "Pain immunity must not restore depleted morale.");

                var tension = new TensionEffect { stacks = 2 };
                tension.Execute(ctx, new EffectSource(second), EffectTarget.None).GetAwaiter().GetResult();
                new TensionEffect().Execute(ctx, new EffectSource(second), EffectTarget.None).GetAwaiter().GetResult();
                ctx.AddStatus(EffectSource.System, ctx.Player, StatusIds.Demotivation, 1).GetAwaiter().GetResult();
                ctx.AddStatus(EffectSource.System, ctx.Player, StatusIds.HesitationBoost, 1).GetAwaiter().GetResult();
                Check(ctx.GetStatusStacks(ctx.Player, StatusIds.Tension) == 3 &&
                    ctx.GetStatusStacks(ctx.Player, StatusIds.Hesitation) == 0, "Tension stacks and activates at turn start.");
                ctx.Events.TurnEnd.Add(() => ctx.DealDamage(EffectSource.System, first, 5));
                ctx.EndTurn().GetAwaiter().GetResult();
                Check(first.Hp == 92 && second.Hp == 95 && ctx.GetStatusStacks(first, StatusIds.PainImmunity) == 0,
                    "Pain immunity must last through end-turn damage and then expire.");
                Check(ctx.GetStatusStacks(ctx.Player, StatusIds.Hesitation) == 3 &&
                    ctx.GetStatusStacks(first, StatusIds.Hesitation) == 3 &&
                    ctx.GetStatusStacks(second, StatusIds.Hesitation) == 3 &&
                    ctx.GetStatusStacks(third, StatusIds.Hesitation) == 0 && whip.Counter == 0,
                    "Tension applies once to the player and each remaining enemy without triggering player reactions.");
                Check(ctx.CalculateDamage(EffectSource.System, ctx.Player, 100) == 115 &&
                    ctx.CalculateDamage(EffectSource.System, first, 100) == 118,
                    "Hesitation increases player damage without the player's enemy-only boost.");
                ctx.DamagePlayer(EffectSource.System, 20).GetAwaiter().GetResult();
                Check(ctx.Player.Hp == run.MaxHp - 23, "Hesitation must affect actual player damage.");
                ctx.DealDamage(EffectSource.System, second, 100).GetAwaiter().GetResult();
                ctx.EndTurn().GetAwaiter().GetResult();
                Check(ctx.GetStatusStacks(ctx.Player, StatusIds.Tension) == 3 &&
                    ctx.GetStatusStacks(ctx.Player, StatusIds.Hesitation) == 6 &&
                    ctx.GetStatusStacks(first, StatusIds.Hesitation) == 6 &&
                    ctx.GetStatusStacks(second, StatusIds.Hesitation) == 3,
                    "Tension persists after its source has zero morale.");
                int before = first.Hp;
                ctx.AddStatus(EffectSource.System, first, StatusIds.Hesitation, 1).GetAwaiter().GetResult();
                Check(whip.Counter == 1 && first.Hp < before, "Other hesitation sources must still trigger player reactions.");
                ValidateEnemyStatusDisplay(ctx, first);
                Debug.Log("Enemy status validation passed: pain immunity, turn expiry, tension, player hesitation and existing reactions.");
            }
            finally
            {
                BattleTestOptions.InfiniteEnemyMorale = originalMoraleOption;
                BattleTestOptions.InfinitePlayerHp = originalHpOption;
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(whipData);
            }
        }

        static void ValidateEnemyStatusDisplay(BattleContext ctx, Enemy enemy)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(BattleScreenSceneBuilder.PrefabPath);
            var instance = Object.Instantiate(source);
            try
            {
                var ui = instance.GetComponent<BattleScreenUI>();
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(BattleScreenUI).GetMethod("InitializeViews", flags).Invoke(ui, null);
                typeof(BattleScreenUI).GetField("ctx", flags).SetValue(ui, ctx);
                typeof(BattleScreenUI).GetMethod("RefreshBattleBuffs", flags).Invoke(ui, null);
                var buffs = instance.transform.Find("BattleBuffs");
                Check(buffs.Find("Tension").gameObject.activeSelf &&
                    buffs.Find("Tension/Stacks").GetComponent<Text>().text == "3" &&
                    buffs.Find("Hesitation").gameObject.activeSelf &&
                    buffs.Find("Hesitation/Stacks").GetComponent<Text>().text == "6",
                    "Player tension and hesitation must show separate stack counts.");

                var button = Object.Instantiate(ui.enemyPrefab, ui.enemies);
                button.gameObject.SetActive(true);
                var view = button.GetComponent<BattleEnemyView>();
                var views = (System.Collections.Generic.Dictionary<Button, BattleEnemyView>)
                    typeof(BattleScreenUI).GetField("unitViews", flags).GetValue(ui);
                views.Add(button, view);
                typeof(BattleScreenUI).GetMethod("BindEnemy", flags).Invoke(ui, new object[] { button, enemy });
                ctx.AddStatus(EffectSource.System, enemy, StatusIds.PainImmunity, 1).GetAwaiter().GetResult();
                view.SetStatuses(enemy.Statuses);
                var painImmunity = button.transform.Find("PainImmunity");
                Check(painImmunity.gameObject.activeSelf, "Pain immunity must appear beside the enemy morale bar.");
                var pointer = new PointerEventData(null);
                var enemyHover = button.GetComponent<BattleScreenPointer>();
                var painHover = painImmunity.Find("Icon").GetComponent<BattleScreenPointer>();
                var hesitationHover = button.transform.Find("Hesitation/Icon").GetComponent<BattleScreenPointer>();
                painHover.OnPointerEnter(pointer);
                enemyHover.OnPointerEnter(pointer);
                Check(ui.detailName.text == EffectText.StatusName(StatusIds.PainImmunity) &&
                    !ui.helpText.text.Contains(EffectText.StatusName(StatusIds.Hesitation)),
                    "Entering a status icon from outside must show only that status.");
                painHover.OnPointerExit(pointer);
                Check(ui.detailName.text == enemy.DisplayName &&
                    !ui.helpText.text.Contains(EffectText.StatusName(StatusIds.PainImmunity)),
                    "Moving from the icon to the enemy must restore the enemy description.");
                hesitationHover.OnPointerEnter(pointer);
                Check(ui.detailName.text == EffectText.StatusName(StatusIds.Hesitation) && ui.helpText.text.Contains("42%"),
                    "The hesitation icon must show the boosted percentage.");
                hesitationHover.OnPointerExit(pointer);
                painHover.OnPointerEnter(pointer);
                ctx.RemoveStatus(enemy, StatusIds.PainImmunity).GetAwaiter().GetResult();
                view.SetStatuses(enemy.Statuses);
                Check(!painImmunity.gameObject.activeSelf && ui.detailName.text == enemy.DisplayName,
                    "Removing a hovered status must clear its icon and description.");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        static RectTransform Rect(string name, Transform parent, float width, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(width, height);
            return rt;
        }
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
