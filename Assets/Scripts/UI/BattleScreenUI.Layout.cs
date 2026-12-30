using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public partial class BattleScreenUI
    {
        [Header("교체 가능한 전투 화면 이미지 / 표시")]
        public Font screenFont;
        public Image hpFill;
        public Text hpText, energyText, turnsText, drawText, discardText;
        public Text endTurnLabel;
        public RectTransform energyCells, previewRoot, modal, modalContent;
        public Image energyCellTemplate;
        public Button energyButton;
        public Text detailName, detailMeta, detailMoves, detailDescription, helpText, keywordText;
        public Image detailArt;
        [Tooltip("타일 위에 타일 효과 글자(턴 종료 / 무통증 +1 등)를 쓸지. 지금은 끔: 설명은 타일을 눌러 왼쪽 패널에서 본다. 장애물 이름·HP와 타일 색은 그대로")]
        public bool showTileEffectText;
        public RectTransform keywordPanel;
        public Text modalTitle;
        public ScrollRect cardBrowserScroll;
        public Image ghost;
        [Tooltip("Left, Up, Right, Down")]
        public Sprite[] directionIcons = new Sprite[4];
        [Tooltip("Sit, Jump, Retreat, Dash — UI-only placeholder artwork")]
        public Sprite[] basicCardArt = new Sprite[4];
        public Material grayscaleMaterial;
        [Tooltip("Optional future enemy-specific descriptions, matched by EnemyData.id")]
        public string[] enemyDescriptionIds = Array.Empty<string>();
        [TextArea] public string[] enemyDescriptions = Array.Empty<string>();

        CardInstance selectedCard, inspectedCard;
        RectTransform keywordButtonsRoot, keywordPanelConnector;
        BattleKeywordDescription keywordDescription;
        readonly List<Button> keywordButtons = new();
        const int KeywordsPerRow = 3;
        const float KeywordInset = 25f, KeywordBottom = 16f, KeywordHeight = 30f, KeywordGap = 6f;
        const float KeywordPanelWidth = 300f, KeywordPanelGap = 24f, KeywordPanelPadding = 12f;
        string openKeyword;
        bool keywordPinned;
        object hoveredInfoOwner;
        Action hoveredInfoDisplay;
        /// <summary>눌러서 설명을 띄워 둔 칸 (InspectTile). 선택 해제(ClearSelection)·카드 선택 시 비운다.</summary>
        Vector2Int? inspectedTile;
        bool teleportMode;
        List<CardInstance> viewedCards;
        static Dictionary<string, string[]> words;
        static readonly Color Ink = new(0.10f, 0.16f, 0.23f);
        static readonly Color Panel = new(0.61f, 0.76f, 0.94f);
        static readonly Color Pale = new(0.87f, 0.92f, 0.98f);
        static readonly Color Accent = new(0.96f, 0.22f, 0.24f);

        static string T(string key)
        {
            if (words == null)
            {
                words = new Dictionary<string, string[]>();
                var asset = Resources.Load<TextAsset>("UI/BattleScreenText");
                if (asset != null)
                    foreach (var line in asset.text.Split('\n'))
                    {
                        var parts = line.TrimEnd('\r').Split('|');
                        if (parts.Length >= 3) words[parts[0]] = new[] { parts[1], parts[2] };
                    }
            }
            return words.TryGetValue(key, out var text) ? text[Loc.Language == "en" ? 1 : 0].Replace("\\n", "\n") : key;
        }

        void InitializeScreen()
        {
            InitializeViews();
            var fonts = Font.GetOSInstalledFontNames();
            var preferred = new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" };
            var installed = preferred.FirstOrDefault(f => fonts.Contains(f));
            if (installed != null)
            {
                screenFont = Font.CreateDynamicFontFromOSFont(installed, 24);
                foreach (var label in GetComponentsInChildren<Text>(true)) label.font = screenFont;
            }
            deckButton.onClick.AddListener(() => OpenCards(T("deck"), M.Run.Deck));
            drawButton.onClick.AddListener(() => OpenCards(T("draw"), ctx.Piles.Draw, true));
            discardButton.onClick.AddListener(() => OpenCards(T("discard"), ctx.Piles.Discard));
            trashButton.onClick.AddListener(() =>
            {
                if (ctx != null) OpenCards(T("trash"), ctx.Piles.Trash);
            });
            closeBrowserButton.onClick.AddListener(CloseCardBrowser);
            detailPanelRoot.GetComponent<Image>().raycastTarget = true;
            var detailPointer = detailPanelRoot.gameObject.AddComponent<BattleScreenPointer>();
            detailPointer.LeftClick = CancelFromDetails;
            InitializeKeywords();
            backgroundObject.AddComponent<BattleScreenPointer>().LeftClick = ClickAway;
            var playerImage = playerMarker.GetComponent<Image>();
            playerImage.raycastTarget = true;
            playerMarkerSize = playerMarker.sizeDelta;
            ghostMarkerSize = ghost.rectTransform.sizeDelta;
            playerRaycastPadding = playerImage.raycastPadding;
            // 플레이어 그림이 내 칸을 덮고 있으므로, 내 칸을 고르는 중이면(SelfTile 카드) 그 칸을 고른 것으로 처리한다.
            // 그 밖에는 빈 곳 클릭과 같다 (대상 지정 중이면 지정을 유지)
            playerMarker.gameObject.AddComponent<BattleScreenPointer>().LeftClick = () =>
            {
                if (ctx == null || !TryPick(ctx.Player.Pos)) ClickAway();
            };
            BindTooltip(energyButton, () => $"{T("energyHelp")}\nHP −{ctx?.TeleportHpCost}", () => T("energy"));
            BindTooltip(endTurnButton, () => T("turnHelp"), () => T("turnEnd"));
            BindTooltip(drawButton, () => T("drawHelp"), () => T("draw"));
            BindTooltip(discardButton, () => T("discardHelp"), () => T("discard"));
            BindTooltip(trashButton, () => T("trashHelp"), () => T("trash"));
            BindTooltip(deckButton, () => T("deckHelp"), () => T("deck"));
            energyButton.GetComponent<BattleScreenPointer>().Hold = BeginTeleport;
            cancelButton.onClick.AddListener(Back);
            endTurnButton.onClick.AddListener(ClickAway);
            ShowHelp();
        }

        void LateUpdate()
        {
            if (ctx == null) return;
            endTurnButton.interactable = M.CanInput && !teleportMode && !modal.gameObject.activeSelf;
            if (teleportMode && !M.CanInput) { teleportMode = false; RefreshTargets(); }
            RefreshRelicStates();
        }

        void BeginTeleport()
        {
            if (pick != null) return;   // 대상 지정 중에는 순간이동을 시작하지 않는다
            if (!M.CanInput || ctx.Energy <= 0 || modal.gameObject.activeSelf) return;
            ClearSelection();
            teleportMode = true;
            prompt.text = $"{T("teleport")} · HP −{ctx.TeleportHpCost}";
            promptRoot.SetActive(true);
            RefreshTargets();
        }

        void CancelFromDetails()
        {
            if (openKeyword != null || modal.gameObject.activeSelf || pick != null || selectedCard != null || teleportMode)
                ClickAway();
        }

        void Back()
        {
            if (openKeyword != null) { CloseKeyword(); return; }
            if (rewardScreenActive) { RewardBack(); return; }
            if (modal.gameObject.activeSelf) { CloseCardBrowser(); return; }
            if (ShopPanelOpen) { CloseShopPanel(); return; }
            if (pick != null) Resolve(null);
            ClearSelection();
            RefreshTargets();
        }

        void ClearSelection()
        {
            CloseKeyword();
            selectedCard = null;
            inspectedTile = null;
            energyPreviewCard = null;
            RefreshEnergyStrip();
            teleportMode = false;
            ClearPreview();
            if (pick == null) promptRoot.SetActive(false);
            RestorePanel();
            RefreshHandLayout();
            foreach (var entry in cards) SetFrame(entry.Value, false);
        }

        void ShowHelp()
        {
            inspectedCard = null;
            detailName.text = T("inspectTitle");
            detailMeta.text = "";
            detailMoves.text = "";
            detailDescription.text = "";
            detailArt.gameObject.SetActive(false);
            HideKeywords();
            helpText.gameObject.SetActive(true);
            mouseIcon.SetActive(true);
            helpText.text = T("help").Replace("\\n", "\n");
        }

        void BeginInfoHover(object owner, Action display)
        {
            hoveredInfoOwner = owner;
            hoveredInfoDisplay = display;
            if (openKeyword == null) display();
        }

        void EndInfoHover(object owner)
        {
            if (!ReferenceEquals(hoveredInfoOwner, owner)) return;
            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            RestorePanel();
        }

        void RestorePanel()
        {
            if (openKeyword != null) return;
            if (hoveredInfoDisplay != null) hoveredInfoDisplay();
            else ShowDefaultPanel();
        }

        /// <summary>
        /// 마우스를 올린 것이 없을 때의 패널. 위에서부터 먼저 맞는 것 하나만 보인다.
        /// 무엇을 먼저 보일지 바꿀 때는 이 순서만 고친다.
        /// </summary>
        void ShowDefaultPanel()
        {
            if (modal.gameObject.activeSelf && inspectedBrowserCard != null) ShowCard(inspectedBrowserCard);
            else if (ShopPanelOpen)
            {
                if (inspectedShopCard != null) ShowCardDetails(inspectedShopCard, null);
                else if (inspectedShopRelic != null) ShowInformation(inspectedShopRelic.DisplayName, inspectedShopRelic.Description);
                else ShowInformation(T("shop"), T("shopHelp"));
            }
            else if (selectedCard != null) ShowCard(selectedCard);
            else if (ShowInspectedTile()) { }
            else if (rewardScreenActive) ShowInformation(T("rewards"), T("rewardHelp"));
            else ShowHelp();
        }

        /// <summary>눌러 둔 칸의 설명을 다시 띄운다. 칸에 보여 줄 게 없어졌으면(전투 끝 등) 눌러 둔 칸을 비우고 false.</summary>
        bool ShowInspectedTile()
        {
            if (!inspectedTile.HasValue) return false;
            if (ShowTileInfo(inspectedTile.Value)) return true;
            inspectedTile = null;
            return false;
        }

        void ShowInformation(string title, string description)
        {
            inspectedCard = null;
            detailName.text = title;
            detailMeta.text = detailMoves.text = "";
            detailDescription.text = "";
            detailArt.gameObject.SetActive(false);
            helpText.gameObject.SetActive(true);
            helpText.text = description;
            HideKeywords();
            mouseIcon.SetActive(false);
        }

        void ShowCard(CardInstance card) => ShowCardDetails(card, MoveDisplayContext);

        void ShowCardDetails(CardInstance card, BattleContext displayContext)
        {
            if (inspectedCard != card) CloseKeyword();
            inspectedCard = card;
            helpText.gameObject.SetActive(false);
            mouseIcon.SetActive(false);
            detailArt.gameObject.SetActive(true);
            detailArt.sprite = ArtFor(card);
            detailArt.color = detailArt.sprite != null ? Color.white : new Color(0.37f, 0.57f, 0.76f);
            detailName.text = card.Data.DisplayName;
            detailMeta.text = "";
            detailMoves.supportRichText = true;
            detailMoves.fontStyle = FontStyle.Bold;
            detailMoves.text = CardMoveDisplay.FormatArrows(card, displayContext);
            detailMoves.gameObject.SetActive(!card.IsUnlocked && card.Moves.Count > 0);
            detailMoves.alignment = TextAnchor.MiddleCenter;
            var artRect = detailArt.rectTransform;
            detailMoves.rectTransform.pivot = new Vector2(0, 0.5f);
            detailMoves.rectTransform.position = artRect.TransformPoint(
                new Vector3(artRect.rect.xMax + 9f, artRect.rect.center.y));
            string description = card.Data.Description;
            CardMoveDisplay.GetRange(card, displayContext, out _, out int moveCount);
            if (card.IsLocked && moveCount < card.Moves.Count)
                description += "\n" + T("IgnoredMovesDesc");
            keywordDescription.SetDescription(description, DescriptionKeywordTerms());
            RefreshKeywords(card);
        }

        List<BattleKeywordDescription.Term> DescriptionKeywordTerms()
        {
            var terms = new List<BattleKeywordDescription.Term>();
            foreach (string key in new[] { "AutoLock", "ChainBomb", "ArtBomb", "GunpowderKeg", "Hesitation",
                "Unlock", "Lock", "Delete", "Dash", "Retain", "Free", "Bomb", "Trash", "Reuse" })
                terms.Add(new BattleKeywordDescription.Term(key, T(key)));
            if (Loc.Language == "en")
            {
                terms.Add(new BattleKeywordDescription.Term("Lock", "locked"));
                terms.Add(new BattleKeywordDescription.Term("Unlock", "unlocked"));
                terms.Add(new BattleKeywordDescription.Term("Bomb", "bombs"));
                terms.Add(new BattleKeywordDescription.Term("ChainBomb", "chain bombs"));
                terms.Add(new BattleKeywordDescription.Term("ArtBomb", "art bombs"));
            }
            return terms;
        }

        void InitializeKeywords()
        {
            keywordDescription = detailDescription.GetComponent<BattleKeywordDescription>();
            if (!keywordDescription) keywordDescription = detailDescription.gameObject.AddComponent<BattleKeywordDescription>();
            keywordDescription.KeywordEntered = key => ShowKeyword(key, pin: false);
            keywordDescription.KeywordExited = CloseHoveredKeyword;
            keywordDescription.KeywordClicked = key =>
            {
                if (key == null) CancelFromDetails();
                else ShowKeyword(key, pin: true);
            };
            var detail = (RectTransform)detailPanelRoot;
            keywordButtonsRoot = new GameObject("Keywords", typeof(RectTransform)).GetComponent<RectTransform>();
            keywordButtonsRoot.SetParent(detail, false);
            keywordButtonsRoot.anchorMin = Vector2.zero;
            keywordButtonsRoot.anchorMax = Vector2.right;
            keywordButtonsRoot.offsetMin = new Vector2(KeywordInset, KeywordBottom);
            keywordButtonsRoot.offsetMax = new Vector2(-KeywordInset, KeywordBottom + KeywordHeight);
            keywordPanel.anchorMin = keywordPanel.anchorMax = keywordPanel.pivot = Vector2.up;
            keywordPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, KeywordPanelWidth);
            detailDescription.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 214);
            var panelImage = keywordPanel.GetComponent<Image>();
            panelImage.raycastTarget = true;
            panelImage.color = detail.GetComponent<Image>().color;
            var support = panelSupports != null ? panelSupports.GetComponentInChildren<Image>(true) : null;
            var connector = new GameObject("PanelConnector", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var connectorRect = keywordPanelConnector = connector.rectTransform;
            connectorRect.SetParent(keywordPanel, false);
            connectorRect.anchorMin = connectorRect.anchorMax = Vector2.up;
            connectorRect.pivot = new Vector2(1, 0.5f);
            connectorRect.anchoredPosition = Vector2.zero;
            connectorRect.sizeDelta = new Vector2(KeywordPanelGap, support ? support.rectTransform.rect.width : 14f);
            connector.color = support ? support.color : new Color(0.3f, 0.48f, 0.66f);
            connector.raycastTarget = false;
            keywordText.alignment = TextAnchor.UpperLeft;
            keywordText.resizeTextForBestFit = false;
            keywordText.horizontalOverflow = HorizontalWrapMode.Wrap;
            keywordText.verticalOverflow = VerticalWrapMode.Overflow;
            var textRect = keywordText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.one * KeywordPanelPadding;
            textRect.offsetMax = -textRect.offsetMin;
        }

        void RefreshKeywords(CardInstance card)
        {
            var keys = BattleCardView.AddedKeywordKeys(card);
            float buttonWidth = (keywordButtonsRoot.rect.width - (KeywordsPerRow - 1) * KeywordGap) / KeywordsPerRow;
            for (int i = 0; i < keys.Count; i++)
            {
                if (i == keywordButtons.Count) keywordButtons.Add(CreateKeywordButton());
                var button = keywordButtons[i];
                string key = keys[i];
                var label = button.GetComponentInChildren<Text>(true);
                label.text = T(key);
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(buttonWidth, KeywordHeight);
                var pointer = button.GetComponent<BattleScreenPointer>();
                pointer.Enter = () => ShowKeyword(key, pin: false);
                pointer.Exit = CloseHoveredKeyword;
                pointer.LeftClick = () => ShowKeyword(key, pin: true);
                int row = i / KeywordsPerRow;
                int rowEnd = Mathf.Min(keys.Count, (row + 1) * KeywordsPerRow);
                rect.anchoredPosition = new Vector2(
                    -(rowEnd - i - 1) * (buttonWidth + KeywordGap), row * (KeywordHeight + KeywordGap));
                button.gameObject.SetActive(true);
            }
            int rowCount = (keys.Count + KeywordsPerRow - 1) / KeywordsPerRow;
            float extraHeight = Mathf.Max(0, rowCount - 1) * (KeywordHeight + KeywordGap);
            detailDescription.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 214 - extraHeight);
            for (int i = keys.Count; i < keywordButtons.Count; i++)
                keywordButtons[i].gameObject.SetActive(false);
            keywordButtonsRoot.gameObject.SetActive(keys.Count > 0);
            if (openKeyword != null)
            {
                keywordText.text = T(openKeyword + "Desc");
                PositionKeywordPanel();
            }
        }

        Button CreateKeywordButton()
        {
            var image = new GameObject("Keyword", typeof(RectTransform), typeof(Image), typeof(Button))
                .GetComponent<Image>();
            var rect = image.rectTransform;
            rect.SetParent(keywordButtonsRoot, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.right;
            image.color = Pale;
            var button = image.GetComponent<Button>();
            button.targetGraphic = image;
            button.gameObject.AddComponent<BattleScreenPointer>();
            var label = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(button.transform, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.offsetMin = new Vector2(5, 0);
            label.rectTransform.offsetMax = new Vector2(-5, 0);
            label.font = screenFont;
            label.fontSize = 22;
            label.fontStyle = FontStyle.Normal;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 22;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Ink;
            label.raycastTarget = false;
            return button;
        }

        void PositionKeywordPanel()
        {
            keywordPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, KeywordPanelWidth);
            float height = Mathf.Ceil(Mathf.Max(keywordText.fontSize, keywordText.preferredHeight)
                + 2 * KeywordPanelPadding);
            keywordPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            var settings = keywordText.GetGenerationSettings(new Vector2(KeywordPanelWidth - 2 * KeywordPanelPadding, 0));
            float lineHeight = keywordText.cachedTextGeneratorForLayout.GetPreferredHeight("Ag", settings) / keywordText.pixelsPerUnit;
            float singleLinePanelHeight = Mathf.Ceil(Mathf.Max(keywordText.fontSize, lineHeight) + 2 * KeywordPanelPadding);
            keywordPanelConnector.anchoredPosition = new Vector2(0, -singleLinePanelHeight * 0.5f);
            var detail = (RectTransform)detailPanelRoot;
            keywordPanel.position = detail.TransformPoint(
                new Vector3(detail.rect.xMax + KeywordPanelGap, detail.rect.yMax));
        }

        void ShowKeyword(string key, bool pin)
        {
            if (keywordPinned && !pin) return;
            var clickedCard = modal.gameObject.activeSelf ? inspectedBrowserCard
                : ShopPanelOpen ? inspectedShopCard : selectedCard;
            if (clickedCard == null || inspectedCard != clickedCard) return;
            openKeyword = key;
            keywordPinned = pin;
            keywordText.text = T(key + "Desc");
            keywordPanel.gameObject.SetActive(true);
            PositionKeywordPanel();
            keywordPanel.SetAsLastSibling();
        }

        void CloseHoveredKeyword()
        {
            if (!keywordPinned) CloseKeyword();
        }

        void CloseKeyword()
        {
            openKeyword = null;
            keywordPinned = false;
            keywordPanel.gameObject.SetActive(false);
        }

        void HideKeywords()
        {
            CloseKeyword();
            if (keywordButtonsRoot != null) keywordButtonsRoot.gameObject.SetActive(false);
        }

        void BindTile(Button button, Vector2Int pos)
        {
            var pointer = button.GetComponent<BattleScreenPointer>();
            if (!pointer) pointer = button.gameObject.AddComponent<BattleScreenPointer>();
            pointer.Enter = () =>
            {
                if (teleportMode)
                {
                    ghost.gameObject.SetActive(ctx.Board.IsPassable(pos) && pos != ctx.Player.Pos);
                    ghost.rectTransform.position = button.transform.position;
                }
            };
            pointer.Exit = () => { if (teleportMode) ghost.gameObject.SetActive(false); };
        }

        /// <summary>
        /// 타일 클릭 (대상 지정·순간이동 중이 아닐 때): 그 칸의 타일 효과 설명을 왼쪽 패널에 띄운다.
        /// 같은 칸을 다시 누르거나, 보여 줄 게 없는 칸이면 닫는다. 빈 곳 클릭·우클릭·ESC로도 닫힌다 (ClearSelection).
        /// </summary>
        void InspectTile(Vector2Int pos)
        {
            if (inspectedTile == pos) { ClickAway(); return; }
            inspectedTile = pos;
            if (!ShowTileInfo(pos)) ClickAway();
        }

        /// <summary>
        /// 칸 설명: 이번 턴에 걸린 타일 효과를 "발동 조건(색) + 효과" 문장으로, 끝에 상태 용어 설명.
        /// 보여 줄 게 없으면 false.
        /// </summary>
        bool ShowTileInfo(Vector2Int pos)
        {
            if (ctx == null || ctx.IsOver) return false;
            var tile = ctx.Board.Get(pos);
            if (tile.Effects.Count == 0) return false;

            var text = new StringBuilder();
            var glossary = new List<string>();
            foreach (var te in tile.Effects)
            {
                if (text.Length > 0) text.Append("\n\n");
                text.Append($"<color=#{ColorUtility.ToHtmlStringRGB(TriggerColor(te.Trigger))}>{EffectText.Trigger(te.Trigger)}</color>");
                text.Append($"\n{EffectText.Describe(te.Effects)}");
                foreach (var line in te.Effects.Select(EffectText.StatusGlossary))
                    if (line != null && !glossary.Contains(line)) glossary.Add(line);
            }
            foreach (var line in glossary) text.Append($"\n\n{line}");

            ShowInformation(T("intent"), text.ToString());
            return true;
        }

        /// <summary>눌러 둔 칸의 타일 효과가 바뀌면 설명을 다시 그린다 (턴 시작 등).</summary>
        void RefreshInspectedTileInfo()
        {
            if (inspectedTile.HasValue && hoveredInfoDisplay == null) RestorePanel();
        }

        void BindEnemy(Button button, Enemy enemy)
        {
            var view = unitViews[button];
            view.SetArtwork(enemy.Data.sprite);
            BindTooltip(button, () => ShowEnemyInfo(enemy, view.HoveredStatusId));
            view.StatusHoverChanged += () => RefreshEnemyInfoHover(button);
        }

        void RefreshEnemyInfoHover(Button button)
        {
            if (ReferenceEquals(hoveredInfoOwner, button) && openKeyword == null) hoveredInfoDisplay?.Invoke();
        }

        void ShowEnemyInfo(Enemy enemy, string statusId)
        {
            if (statusId != null)
            {
                int stacks = ctx.GetStatusStacks(enemy, statusId);
                if (stacks > 0)
                {
                    string description = T("PainImmunityBuffDesc");
                    if (statusId == StatusIds.Hesitation)
                    {
                        decimal percent = (ctx.HesitationMultiplier(stacks) - 1m) * 100m;
                        description = T("HesitationBuffDesc").Replace("{percent}", percent.ToString("0.##"));
                    }
                    ShowInformation(EffectText.StatusName(statusId), description);
                    return;
                }
            }

            int index = Array.IndexOf(enemyDescriptionIds, enemy.Data.id);
            ShowInformation(enemy.DisplayName, index >= 0 && index < enemyDescriptions.Length
                ? enemyDescriptions[index] : T("enemyHelp"));
        }

        Sprite ArtFor(CardInstance card)
        {
            if (card.Data.art != null) return card.Data.art;
            int index = card.Data.id switch { "sit" => 0, "jump" => 1, "retreat" => 2, "dash" => 3, _ => -1 };
            return index >= 0 && index < basicCardArt.Length ? basicCardArt[index] : null;
        }

        void BindTooltip(Button button, Func<string> content, Func<string> title) =>
            BindTooltip(button, () => ShowInformation(title(), content()));

        void BindTooltip(Button button, Action showInfo)
        {
            var relay = button.GetComponent<BattleScreenPointer>();
            if (!relay) relay = button.gameObject.AddComponent<BattleScreenPointer>();
            relay.Enter = () => BeginInfoHover(button, showInfo);
            relay.Exit = () => EndInfoHover(button);
        }



        int? shownGold, shownHp, shownMaxHp, shownEnergy, shownMaxEnergy, shownTurns, shownTurnLimit, shownDraw, shownDiscard, shownTrash, shownCurrentBattle;
        string hudLanguage;
        float shownHpWidth = -1;

        void RefreshScreenHud()
        {
            RefreshBattleBuffs();
            if (shownCurrentBattle != ctx.BattleNumber)
            {
                shownCurrentBattle = ctx.BattleNumber;
                currentBattleText.text = $"{ctx.BattleNumber} / 6";
            }
            bool languageChanged = hudLanguage != Loc.Language;
            hudLanguage = Loc.Language;
            if (shownGold != ctx.Run.Gold)
            {
                shownGold = ctx.Run.Gold;
                if (goldBalance) goldBalance.text = ctx.Run.Gold.ToString();
            }
            float hpWidth = hpText.rectTransform.rect.width;
            if (shownHp != ctx.Player.Hp || shownMaxHp != ctx.Player.MaxHp || shownHpWidth != hpWidth)
            {
                shownHp = ctx.Player.Hp; shownMaxHp = ctx.Player.MaxHp; shownHpWidth = hpWidth;
                hpText.text = $"HP  {ctx.Player.Hp} / {ctx.Player.MaxHp}";
                hpFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    hpWidth * Mathf.Clamp01((float)ctx.Player.Hp / Mathf.Max(1, ctx.Player.MaxHp)));
            }
            if (shownEnergy != ctx.Energy || shownMaxEnergy != ctx.MaxEnergy || languageChanged)
            {
                shownEnergy = ctx.Energy; shownMaxEnergy = ctx.MaxEnergy;
                energyText.text = $"{T("energy")}  {ctx.Energy}/{ctx.MaxEnergy}";
            }
            RefreshEnergyStrip();
            if (languageChanged) endTurnLabel.text = T("turnEnd");
            // 첫 턴 전(Turn 0, 빙고판으로 시작 칸을 고르는 동안)에도 제한 턴을 넘겨 보이지 않게 자른다
            int turns = ctx.IsOver ? 0 : Mathf.Clamp(ctx.TurnLimit - ctx.Turn + 1, 0, ctx.TurnLimit);
            if (BattleTestOptions.InfiniteTurns) turns = -1;   // [TestingTools] 턴 수 무한
            if (shownTurns != turns || shownTurnLimit != ctx.TurnLimit)
            {
                shownTurns = turns; shownTurnLimit = ctx.TurnLimit;
                turnsText.text = $"{turns} / {ctx.TurnLimit}";
            }
            if (turns < 0) turnsText.text = "∞";   // [TestingTools] 턴 수 무한
            if (shownDraw != ctx.Piles.Draw.Count || languageChanged)
            {
                shownDraw = ctx.Piles.Draw.Count;
                drawText.text = $"{T("draw")}\n{ctx.Piles.Draw.Count}";
            }
            if (shownDiscard != ctx.Piles.Discard.Count || languageChanged)
            {
                shownDiscard = ctx.Piles.Discard.Count;
                discardText.text = $"{T("discard")}\n{ctx.Piles.Discard.Count}";
            }
            if (shownTrash != ctx.Piles.Trash.Count || languageChanged)
            {
                shownTrash = ctx.Piles.Trash.Count;
                trashText.text = $"{T("trash")}\n{ctx.Piles.Trash.Count}";
            }
        }

        void RefreshEnergyStrip()
        {
            if (ctx == null) return;
            int cost = ctx.CanAct && energyPreviewCard != null && !energyPreviewCard.IsLocked && cards.ContainsKey(energyPreviewCard)
                ? energyPreviewCard.PlayCost(ctx) : 0;
            int pending = cost <= ctx.Energy ? cost : 0;
            energyStrip.Render(energyCellTemplate, ctx.Energy, Mathf.Max(ctx.MaxEnergy, ctx.Energy), pending);
        }

        BattleContext MoveDisplayContext => !rewardScreenActive && ctx != null && !ctx.IsOver ? ctx : null;

        void RefreshCardView(Button view, CardInstance card, bool showPlayability = true, bool showOriginalMoves = false)
        {
            bool gray = showPlayability && !rewardScreenActive &&
                (card.IsGrayed || card.IsLocked || ctx != null && ctx.Energy < card.PlayCost(ctx));
            var displayContext = showOriginalMoves ? null : MoveDisplayContext;
            CardMoveDisplay.GetRange(card, displayContext, out int start, out int count);
            int matched = displayContext?.GetMatchedLockMoveCount(card) ?? 0;
            bool showFreeFrame = card.Has<Keyword_Free>() || card.IsUnlocked;
            CachedCard(view).Render(ArtFor(card), gray ? grayscaleMaterial : null,
                gray ? Grayed : CardBase, CardMoveDisplay.VisibleMoves(card), directionIcons,
                selectedCard == card || pickable != null && pickable.Contains(card), showFreeFrame, start, count, matched);
        }

        void RefreshEnemy(Button button, Enemy enemy)
        {
            var view = unitViews[button];
            int bonus = 0;
            foreach (var tileEffect in ctx.Board.Get(ctx.Player.Pos).Effects)
                if (tileEffect.Trigger == TileTrigger.TurnEndStanding && tileEffect.Source == enemy)
                    foreach (var effect in tileEffect.Effects)
                        if (effect is GainMoraleEffect gain) bonus += gain.amount;
                        else if (effect is MultiplyMoraleEffect multiply) bonus += multiply.Increase(enemy.Hp + bonus);
            view.SetMorale(enemy.Hp, bonus, enemy.MaxHp);
            view.SetStatuses(enemy.Statuses);
            view.SetTarget(pickable != null && pickable.Contains(enemy));
        }

        static string DescribeEffect(Effect effect) => effect switch
        {
            GainMoraleEffect e => $"{T("morale")} +{e.amount}",
            DamageEffect e => $"{T("damage")} {e.damage}",
            DamagePlayerEffect e => $"HP −{e.amount}",
            PlaceObstacleEffect e => $"{T("place")} {e.obstacle?.DisplayName}",
            GainEnergyEffect e => $"{T("energy")} +{e.amount}",
            DrawCardsEffect e => $"{T("draw")} +{e.count}",
            AddStatusEffect e => $"{e.statusId} +{e.stacks}",
            AddStatusToSelfEffect e => $"{Loc.Get($"status.{e.statusId.ToLowerInvariant()}.name", e.statusId)} +{e.stacks}",
            MultiplyMoraleEffect e => $"{T("morale")} ×{e.multiplier}",
            PainImmunityEffect => Loc.Get("status.painimmunity.name"),
            TensionEffect e => $"{Loc.Get("status.tension.name")} +{e.stacks}",
            _ => effect?.GetType().Name.Replace("Effect", "") ?? ""
        };

        void SetFrame(Button button, bool visible)
        {
            if (cardViews.TryGetValue(button, out var card)) card.SetTarget(visible);
            else if (boardViews.TryGetValue(button, out var tile)) tile.SetTarget(visible);
            else if (unitViews.TryGetValue(button, out var enemy)) enemy.SetTarget(visible);
        }

        void ClearPreview()
        {
            previewView.Clear();
            ghost.gameObject.SetActive(false);
        }

        void Preview(CardInstance card)
        {
            ClearPreview();
            if (card.IsUnlocked) return;
            var pos = ctx.Player.Pos;
            foreach (var direction in card.Moves)
            {
                var next = ctx.StepTarget(pos, direction);   // 경계 이동이 켜져 있으면 반대편 끝 칸
                if (!ctx.Board.IsPassable(next)) break;
                AddPathSegment(pos, next, direction);
                pos = next;
            }
            ghost.gameObject.SetActive(pos != ctx.Player.Pos);
            ghost.rectTransform.position = tiles[pos].transform.position;
            ghost.transform.SetAsFirstSibling();
        }

        /// <summary>경로 한 칸. 경계를 넘는 칸은 보드를 가로지르지 않게, 나가는 반 칸과 반대편에서 들어오는 반 칸으로 나눠 그린다.</summary>
        void AddPathSegment(Vector2Int from, Vector2Int to, Direction direction)
        {
            Vector3 a = tiles[from].transform.position, b = tiles[to].transform.position;
            if (to == from + direction.ToOffset())
            {
                previewView.AddSegment(a, b);
                return;
            }
            var half = TileStep(direction) * 0.5f;
            previewView.AddSegment(a, a + half);
            previewView.AddSegment(b - half, b);
        }

        /// <summary>direction 방향으로 한 칸 갈 때의 화면 위치 차이 (보드 칸 간격).</summary>
        Vector3 TileStep(Direction direction)
        {
            var origin = tiles[Vector2Int.zero].transform.position;
            var right = tiles[Vector2Int.right].transform.position - origin;
            var up = tiles[Vector2Int.up].transform.position - origin;
            return direction switch
            {
                Direction.Left => -right,
                Direction.Up => up,
                Direction.Right => right,
                _ => -up,
            };
        }

        /// <summary>
        /// 빈 곳·버튼 등 후보가 아닌 곳을 왼쪽 클릭했을 때. 대상 지정 중이면 지정을 유지하고 키워드 창만 닫는다.
        /// 대상 지정 취소는 우클릭·ESC·취소 버튼(Back)으로만 한다.
        /// </summary>
        void ClickAway()
        {
            if (pick != null)
            {
                CloseKeyword();
                return;
            }
            Back();
        }
    }
}
