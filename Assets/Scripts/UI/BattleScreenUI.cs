using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MoveCute
{
    /// <summary>
    /// 전투 화면. 전투 상태 변경은 BattleContext의 공개 함수에 위임한다.
    /// 공용 임시 UI와 독립적으로 사용하며, 화면 구성은 Layout partial에 있다.
    /// </summary>
    public partial class BattleScreenUI : MonoBehaviour, IBattlePresenter, IPlayerInput
    {
        [Header("프리팹")]
        public Button tilePrefab;
        public Button cardPrefab;
        public Button enemyPrefab;

        [Header("배치")]
        public GridLayoutGroup board;
        public RectTransform hand;
        public RectTransform enemies;
        public RectTransform playerMarker;

        [Header("텍스트·버튼")]
        public Text hud;
        public Text log;
        public Text banner;
        public GameObject promptRoot;
        public Text prompt;
        public Button cancelButton;
        public Button endTurnButton;
        public GameObject resultPanel;
        public Text resultText;
        public Button nextBattleButton;
        public Button newRunButton;

        [Header("연출")]
        [Tooltip("연출 속도 배율. 클수록 빠름")]
        public float speed = 1f;

        static readonly Color TileBase = new(0.25f, 0.27f, 0.32f);
        static readonly Color CardBase = new(0.95f, 0.92f, 0.85f);
        static readonly Color EnemyBase = new(0.45f, 0.2f, 0.25f);
        static readonly Color Pickable = new(0.3f, 0.8f, 0.4f);
        static readonly Color Grayed = new(0.55f, 0.55f, 0.55f);
        static readonly Color ObstacleColor = new(0.5f, 0.38f, 0.25f);
        static readonly Key[] HandShortcutKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
            Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0
        };

        BattleManager M => BattleManager.Instance;
        BattleContext ctx;
        CardInstance energyPreviewCard;
        Vector2 playerMarkerSize, ghostMarkerSize;
        Vector4 playerRaycastPadding;
        readonly System.Random popupRandom = new();
        double? bombSequenceStart;

        readonly Dictionary<Vector2Int, Button> tiles = new();
        readonly Dictionary<CardInstance, Button> cards = new();
        readonly Dictionary<Enemy, Button> enemyViews = new();

        // 선택 대기 중인 요청. 후보를 클릭하면 Resolve로 완료된다.
        AwaitableCompletionSource<object> pick;
        HashSet<object> pickable;

        void Awake()
        {
            InitializeScreen();
            InitializeRewards();
            endTurnButton.onClick.AddListener(() =>
            {
                if (!M.CanInput) return;
                ctx.EndTurn().Forget();
            });
            cancelButton.onClick.AddListener(() => Resolve(null));
            nextBattleButton.onClick.AddListener(RequestNextBattle);
            newRunButton.onClick.AddListener(() => { M.NewRun(); M.StartBattle().Forget(); });
            promptRoot.SetActive(false);
            resultPanel.SetActive(false);
            banner.gameObject.SetActive(false);
            Loc.LanguageChanged += RefreshAll;
        }

        void Update()
        {
            if (ctx == null) return;
            var keyboard = Keyboard.current;
            if (Mouse.current?.rightButton.wasPressedThisFrame == true ||
                keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                Back();
                return;
            }
            if (keyboard == null || ShopPanelOpen || rewardScreenActive || modal.gameObject.activeSelf ||
                resultPanel.activeSelf || listPick != null) return;
            for (int i = 0; i < HandShortcutKeys.Length; i++)
            {
                if (!keyboard[HandShortcutKeys[i]].wasPressedThisFrame) continue;
                if (i >= ctx.Piles.Hand.Count) return;
                var card = ctx.Piles.Hand[i];
                if (selectedCard == card)
                {
                    CloseKeyword();
                    Back();
                    return;
                }
                if (pick != null && !pickable.Contains(card))
                {
                    if (selectedCard == null) return;
                    CloseKeyword();
                    Back();
                }
                OnCardClick(card);
                return;
            }
        }

        void OnDestroy() => Loc.LanguageChanged -= RefreshAll;

        float D(float seconds) => seconds / Mathf.Max(0.01f, speed);

        // ════════════ 클릭 ════════════

        void OnTileClick(Vector2Int pos)
        {
            if (TryConfirmBoardTarget()) return;
            if (ctx.Board.Get(pos).Occupant is Obstacle obstacle && TryPick(obstacle)) return;
            if (TryPick(pos)) return;
            if (teleportMode && M.CanInput && ctx.Board.IsPassable(pos) && pos != ctx.Player.Pos)
            {
                // 순간이동을 쓰면 중립 상태로: 후보 테두리·안내 문구·미리보기를 먼저 지운다 (실패해도 남지 않게)
                ClearSelection();
                RefreshTargets();
                ctx.Teleport(pos).Forget();
                return;
            }
            if (pick == null && !teleportMode && !modal.gameObject.activeSelf) { InspectTile(pos); return; }
            ClickAway();
        }

        void OnCardClick(CardInstance card)
        {
            if (TryPick(card)) return;
            if (pick != null && card == selectedCard) { CloseKeyword(); Back(); return; }   // 대상 지정 중인 카드를 다시 누르면 취소
            if (pick != null) return;   // 대상 지정 중에는 다른 카드를 눌러도 무시한다
            if (modal.gameObject.activeSelf || !M.CanInput) return;
            teleportMode = false;
            inspectedTile = null;
            selectedCard = card;
            ShowCard(card);
            Preview(card);
            PlaySelectedCard(card).Forget();
        }

        async Awaitable PlaySelectedCard(CardInstance card)
        {
            energyPreviewCard = card;
            RefreshEnergyStrip();
            try { await M.PlayCard(card); }
            finally
            {
                if (this && energyPreviewCard == card)
                {
                    energyPreviewCard = null;
                    RefreshEnergyStrip();
                }
            }
        }

        // ════════════ IPlayerInput ════════════

        public async Awaitable<Unit> PickUnit(IReadOnlyList<Unit> candidates, string message) =>
            (Unit)await Pick(candidates);

        public async Awaitable<Vector2Int?> PickTile(IReadOnlyList<Vector2Int> candidates, string message) =>
            await Pick(candidates.Cast<object>()) is Vector2Int v ? v : (Vector2Int?)null;

        public async Awaitable<CardInstance> PickCard(IReadOnlyList<CardInstance> candidates, string message) =>
            (CardInstance)await Pick(candidates);

        /// <summary>후보를 테두리로 표시하고 클릭 또는 취소를 기다린다.</summary>
        async Awaitable<object> Pick(IEnumerable<object> candidates)
        {
            var list = candidates.ToList();
            if (list.Count == 0) return null;

            Resolve(null);
            var source = new AwaitableCompletionSource<object>();
            pick = source;
            pickable = new HashSet<object>(list);
            RefreshTargets();
            return await source.Awaitable;
        }

        bool TryPick(object target)
        {
            if (pick == null || !pickable.Contains(target)) return false;
            Resolve(target);
            return true;
        }

        void Resolve(object result)
        {
            var source = pick;
            if (source == null) return;
            pick = null;   // 결과 처리 중에 새 요청이 올 수 있으므로 먼저 비운다
            pickable = null;
            promptRoot.SetActive(false);
            RefreshTargets();
            source.SetResult(result);
            if (result == null) ClearSelection();
        }

        // ════════════ IBattlePresenter: 사이클 ════════════

        public Awaitable BattleStarted(BattleContext c)
        {
            CloseShopPanel();
            ctx = c;
            HideKeywords();
            ResetRewardScreen();
            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            selectedCard = null;
            energyPreviewCard = null;
            teleportMode = false;
            modal.gameObject.SetActive(false);
            ClearPreview();
            Resolve(null);
            resultPanel.SetActive(false);
            Build();
            ShowRelics();
            return AwaitableUtil.Completed();
        }

        public Awaitable TurnStarted(int turn)
        {
            RefreshHud();
            return Banner($"{T("turn")} {turn}");
        }

        public Awaitable IntentDeclared(Enemy enemy)
        {
            RefreshEnemy(enemyViews[enemy], enemy);
            RefreshInspectedTileInfo();
            return Punch(ViewOf(enemy), 0.15f);
        }

        public async Awaitable BattleEnded(bool won)
        {
            RefreshAll();
            ClearSelection();
            if (won)
            {
                ShowRewardChest();
                return;
            }
            resultText.text = won ? $"{T("won")}  HP {ctx.Player.Hp}" : T("lost");
            nextBattleButton.gameObject.SetActive(won);
            resultPanel.SetActive(true);
            resultPanel.transform.localScale = Vector3.one * 0.8f;
            await resultPanel.transform.DOScale(1f, D(0.2f)).SetEase(Ease.OutBack).SetLink(resultPanel).ToAwaitable();
        }

        public Awaitable InputReady()
        {
            RefreshHud();
            foreach (var card in cards.Keys) RefreshCard(card);
            foreach (var entry in enemyViews) RefreshEnemy(entry.Value, entry.Key);
            ClearSelection();
            RefreshTargets();   // ClearSelection은 타일 테두리를 지우지 않으므로 행동이 끝날 때마다 다시 그린다
            if (tiles.TryGetValue(ctx.Player.Pos, out var t)) playerMarker.position = t.transform.position;
            return AwaitableUtil.Completed();
        }

        // ════════════ IBattlePresenter: 유닛 ════════════

        public Awaitable Damaged(Unit target, int amount)
        {
            RefreshUnit(target);
            if (target is Enemy enemy)
            {
                var artwork = unitViews[enemyViews[enemy]].ArtworkRect;
                EnemyDamagePopup(artwork, amount);
                return RecoilEnemy(artwork);
            }

            var view = target == ctx.Player ? playerMarker : ViewOf(target);
            Popup(view, $"-{amount}", Color.red);
            return Punch(view, 0.25f);
        }

        public Awaitable MoraleChanged(Enemy enemy, int amount)
        {
            RefreshUnit(enemy);
            if (amount > 0)
            {
                var artwork = unitViews[enemyViews[enemy]].ArtworkRect;
                var text = CreatePopup(SamplePopupPosition(artwork), $"+{amount} HP", Color.green);
                FloatPopup(text);
                return AwaitableUtil.Completed();
            }

            Popup(ViewOf(enemy), $"{T("morale")} {amount:+0;-0;0}", new Color(1f, 0.6f, 0.2f));
            return Punch(ViewOf(enemy), 0.2f);
        }

        public Awaitable StatusAdded(Unit target, string statusId, int stacks)
        {
            RefreshUnit(target);
            var subject = target switch
            {
                Enemy enemy => unitViews[enemyViews[enemy]].ArtworkRect,
                PlayerUnit => playerMarker,
                _ => ViewOf(target) as RectTransform,
            };
            if (subject) ShowStatusPopup(subject, EffectText.StatusName(statusId));
            return AwaitableUtil.Completed();
        }

        public Awaitable BuffGranted(Relic buff)
        {
            RefreshBattleBuffs();
            ShowStatusPopup(playerMarker, buff.Data.DisplayName);
            return AwaitableUtil.Completed();
        }

        public Awaitable StatusRemoved(Unit target, string statusId)
        {
            RefreshUnit(target);
            return AwaitableUtil.Completed();
        }

        public Awaitable PlayerHealed(int amount)
        {
            RefreshHud();
            Popup(playerMarker, $"HP +{amount}", Color.green);
            return AwaitableUtil.Completed();
        }

        // ════════════ IBattlePresenter: 보드 ════════════

        public Awaitable PlayerStepped(Vector2Int from, Vector2Int to) =>
            playerMarker.DOMove(tiles[to].transform.position, D(0.18f)).SetEase(Ease.OutQuad).SetLink(playerMarker.gameObject).ToAwaitable();

        /// <summary>경계를 넘는 한 칸 (세계의 경계): 가던 방향으로 반 칸 나가며 작아졌다가, 반대편 끝 반 칸 밖에서 들어오며 커진다.</summary>
        public Awaitable PlayerWrapped(Vector2Int from, Vector2Int to, Direction dir)
        {
            var half = TileStep(dir) * 0.5f;
            var start = tiles[from].transform.position;
            var end = tiles[to].transform.position;
            return DOTween.Sequence()
                .Append(playerMarker.DOMove(start + half, D(0.09f)).SetEase(Ease.InQuad))
                .Join(playerMarker.DOScale(0f, D(0.09f)))
                .AppendCallback(() => playerMarker.position = end - half)
                .Append(playerMarker.DOMove(end, D(0.09f)).SetEase(Ease.OutQuad))
                .Join(playerMarker.DOScale(1f, D(0.09f)))
                .SetLink(playerMarker.gameObject)
                .ToAwaitable();
        }

        public Awaitable PlayerTeleported(Vector2Int from, Vector2Int to, int hpCost)
        {
            RefreshHud();
            if (hpCost > 0) Popup(playerMarker, $"HP -{hpCost}", Color.red);
            return DOTween.Sequence()
                .Append(playerMarker.DOScale(0f, D(0.12f)))
                .AppendCallback(() => playerMarker.position = tiles[to].transform.position)
                .Append(playerMarker.DOScale(1f, D(0.12f)))
                .SetLink(playerMarker.gameObject)
                .ToAwaitable();
        }

        public Awaitable ObstaclePlaced(Obstacle obstacle)
        {
            RefreshTile(obstacle.Pos);
            return Punch(tiles[obstacle.Pos].transform, 0.25f);
        }

        public Awaitable ObstacleDestroyed(Obstacle obstacle)
        {
            RefreshTile(obstacle.Pos);
            Popup(tiles[obstacle.Pos].transform, T("destroyed"), Color.white);
            return Punch(tiles[obstacle.Pos].transform, 0.25f);
        }

        public Awaitable BombSequenceStarted()
        {
            bombSequenceStart = Time.unscaledTimeAsDouble;
            return AwaitableUtil.Completed();
        }

        public Awaitable BombSequenceFinished()
        {
            bombSequenceStart = null;
            return AwaitableUtil.Completed();
        }

        /// <summary>재배치: 두 칸을 다시 그리고 함께 튕긴다. 플레이어가 옮겨졌으면 순간이동처럼 줄었다가 새 칸에서 커진다.</summary>
        public Awaitable TilesSwapped(Vector2Int a, Vector2Int b)
        {
            RefreshTile(a);
            RefreshTile(b);
            var sequence = DOTween.Sequence();
            foreach (var pos in new[] { a, b })
            {
                var tile = tiles[pos].transform;
                tile.DOComplete();
                sequence.Insert(0, tile.DOPunchScale(Vector3.one * 0.15f, D(0.25f), 6));
            }
            if (ctx.Player.Pos == a || ctx.Player.Pos == b)
            {
                var to = tiles[ctx.Player.Pos].transform.position;
                sequence.Insert(0, playerMarker.DOScale(0f, D(0.12f)));
                sequence.InsertCallback(D(0.12f), () => playerMarker.position = to);
                sequence.Insert(D(0.12f), playerMarker.DOScale(1f, D(0.12f)));
            }
            return sequence.SetLink(playerMarker.gameObject).ToAwaitable();
        }

        public Awaitable TileEffectAdded(Vector2Int pos, TileEffect effect)
        {
            RefreshTile(pos);
            RefreshInspectedTileInfo();
            return Punch(tiles[pos].transform, 0.12f);
        }

        public Awaitable TileEffectRemoved(Vector2Int pos, TileEffect effect)
        {
            RefreshTile(pos);
            RefreshInspectedTileInfo();
            return AwaitableUtil.Completed();
        }

        public Awaitable TileTriggered(Vector2Int pos, TileEffect effect) => Punch(tiles[pos].transform, 0.2f);

        // ════════════ IBattlePresenter: 카드 ════════════

        public Awaitable CardDrawn(CardInstance card)
        {
            var view = AcquireHandCard();
            cards[card] = view;
            BindCard(view, card);
            RefreshCard(card);
            RefreshHud();
            RefreshHandLayout();
            view.transform.localScale = Vector3.zero;
            return view.transform.DOScale(1f, D(0.08f)).SetLink(view.gameObject).ToAwaitable();
        }

        /// <summary>손패에서 빼서 위로 띄우며 사라진다. 카드 효과는 이 연출이 끝난 뒤 시작된다.</summary>
        public Awaitable CardPlayed(CardInstance card, bool fullyMoved)
        {
            RefreshHud();
            if (!cards.Remove(card, out var view)) return AwaitableUtil.Completed();
            handView.Remove((RectTransform)view.transform);
            EndInfoHover(view);
            ClearSelection();

            view.transform.SetParent(transform, true);
            view.transform.SetAsLastSibling();
            var group = view.GetComponent<CanvasGroup>();
            if (!group) group = view.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            return DOTween.Sequence()
                .Append(view.transform.DOMoveY(view.transform.position.y + 120f, D(0.2f)))
                .Join(group.DOFade(0f, D(0.2f)))
                .OnComplete(() => ReleaseHandCard(view))
                .SetLink(view.gameObject)
                .ToAwaitable();
        }

        public Awaitable CardDiscarded(CardInstance card) => RemoveCard(card);
        public Awaitable CardTrashed(CardInstance card) => RemoveCard(card);

        public Awaitable CardChanged(CardInstance card)
        {
            RefreshCard(card);
            if (energyPreviewCard == card) RefreshEnergyStrip();
            if (inspectedCard == card) ShowCard(card);
            return AwaitableUtil.Completed();
        }

        public async Awaitable EnergyChanged(int energy)
        {
            // 즉시 발동하는 카드는 에너지 칸이 사라지기 전에 미리보기를 잠깐 보여준다.
            if (!ctx.CanAct && shownEnergy > energy && energyPreviewCard?.Data.target is TargetType.None)
                await Awaitable.WaitForSecondsAsync(0.18f);
            RefreshHud();
            bool empty = energy <= 0;
            if (empty != lastEmptyEnergy)
            {
                lastEmptyEnergy = empty;
                foreach (var card in cards.Keys) RefreshCard(card);
            }
        }

        Awaitable RemoveCard(CardInstance card)
        {
            bool hadView = cards.Remove(card, out var view);
            // 사용한 카드는 이미 손패 뷰에서 빠졌을 수 있지만 더미 수는 갱신한다.
            RefreshHud();
            if (!hadView) return AwaitableUtil.Completed();
            handView.Remove((RectTransform)view.transform);
            EndInfoHover(view);
            RefreshHandLayout();
            return view.transform.DOScale(0f, D(0.06f))
                .OnComplete(() => ReleaseHandCard(view))
                .SetLink(view.gameObject)
                .ToAwaitable();
        }

        // ════════════ 그리기 ════════════

        float TileSize(int boardSize) => (660f - (boardSize - 1) * board.spacing.x) / boardSize;

        /// <summary>전투 시작 시 보드·적 뷰를 새로 만든다.</summary>
        void Build()
        {
            Clear(board.transform);
            foreach (var view in cards.Values) ReleaseHandCard(view);
            handView.Clear();
            Clear(hand);
            Clear(enemies);
            tiles.Clear();
            cards.Clear();
            enemyViews.Clear();
            boardViews.Clear();
            unitViews.Clear();
            inspectedTile = null;

            int n = ctx.Board.Size;
            board.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            board.constraintCount = n;
            board.cellSize = Vector2.one * TileSize(n);
            float markerScale = board.cellSize.x / TileSize(3);
            playerMarker.sizeDelta = playerMarkerSize * markerScale;
            ghost.rectTransform.sizeDelta = ghostMarkerSize * markerScale;
            playerMarker.GetComponent<Image>().raycastPadding = playerRaycastPadding * markerScale;
            for (int y = n - 1; y >= 0; y--)   // 위쪽 행부터
                for (int x = 0; x < n; x++)
                {
                    var pos = new Vector2Int(x, y);
                    var view = Instantiate(tilePrefab, board.transform);
                    view.gameObject.SetActive(true);
                    view.onClick.AddListener(() => OnTileClick(pos));
                    tiles[pos] = view;
                    boardViews.Add(view, view.GetComponent<BattleTileView>());
                    BindTile(view, pos);
                }

            foreach (var e in ctx.Enemies)
            {
                var view = Instantiate(enemyPrefab, enemies);
                view.gameObject.SetActive(true);
                view.onClick.AddListener(() => { if (!TryPick(e)) ClickAway(); });
                enemyViews[e] = view;
                unitViews.Add(view, view.GetComponent<BattleEnemyView>());
                BindEnemy(view, e);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)board.transform);
            LayoutRebuilder.ForceRebuildLayoutImmediate(enemies);
            playerMarker.localScale = Vector3.one;
            playerMarker.position = tiles[ctx.Player.Pos].transform.position;
            lastEmptyEnergy = ctx.Energy <= 0;
            RefreshAll();
        }

        static void Clear(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);   // Destroy는 프레임 끝에 일어나므로 레이아웃에서 먼저 뺀다
                Destroy(child.gameObject);
            }
        }

        void RefreshAll()
        {
            if (ctx == null) return;
            RefreshHud();
            foreach (var pos in tiles.Keys) RefreshTile(pos);
            foreach (var card in cards.Keys) RefreshCard(card);
            foreach (var (enemy, view) in enemyViews)
            {
                RefreshEnemy(view, enemy);
            }
            endTurnButton.interactable = M.CanInput && !teleportMode && !modal.gameObject.activeSelf;
        }

        void RefreshHud()
        {
            RefreshScreenHud();
        }

        void RefreshTile(Vector2Int pos)
        {
            var view = tiles[pos];
            var tile = ctx.Board.Get(pos);
            var color = TileBase;
            if (tile.Effects.Count > 0) color = TriggerColor(tile.Effects[0].Trigger);
            if (tile.Occupant != null) color = ObstacleColor;
            SetFrame(view, !PickingWholeBoard && ((pickable != null && (pickable.Contains(pos) ||
                tile.Occupant != null && pickable.Contains(tile.Occupant))) ||
                teleportMode && ctx.Board.IsPassable(pos) && pos != ctx.Player.Pos));

            var lines = new List<string>();
            if (tile.Occupant != null) lines.Add($"{tile.Occupant} {tile.Occupant.Hp}");
            if (showTileEffectText)   // 지금은 꺼 둠 (인스펙터에서 켤 수 있음). 효과 설명은 타일을 눌러 왼쪽 패널에서 본다
                foreach (var te in tile.Effects)
                    lines.Add($"{TriggerName(te.Trigger)}\n{string.Join(" / ", te.Effects.Select(DescribeEffect))}");
            boardViews[view].Render(color, string.Join("\n", lines));
        }

        void RefreshCard(CardInstance card)
        {
            // 뽑기 더미·묘지의 카드도 해금될 수 있지만 손패 뷰는 없다.
            if (!cards.TryGetValue(card, out var view)) return;
            RefreshCardView(view, card);
        }

        // ════════════ 연출 헬퍼 ════════════

        T AccelerateBombTween<T>(T tween) where T : Tween
        {
            if (bombSequenceStart is not double start) return tween;

            void UpdateSpeed()
            {
                const float delay = 0.5f, rampDuration = 2f, initialSpeed = 1.5f, maxSpeed = initialSpeed * 4f;
                float elapsed = (float)(Time.unscaledTimeAsDouble - start);
                tween.timeScale = Mathf.Lerp(initialSpeed, maxSpeed, (elapsed - delay) / rampDuration);
            }

            UpdateSpeed();
            return tween.OnUpdate(UpdateSpeed);
        }

        Awaitable RecoilEnemy(RectTransform artwork)
        {
            const float distance = 40f;
            float startX = artwork.anchoredPosition.x;
            var recoil = DOTween.Sequence()
                .Append(artwork.DOAnchorPosX(startX + distance, D(0.1f)).SetEase(Ease.OutQuad))
                .AppendInterval(D(0.1f))
                .Append(artwork.DOAnchorPosX(startX, D(0.4f)).SetEase(Ease.InOutSine))
                .SetLink(artwork.gameObject);
            return AccelerateBombTween(recoil).ToAwaitable();
        }

        Awaitable Punch(Transform target, float seconds)
        {
            if (target == null) return AwaitableUtil.Completed();
            target.DOComplete();   // 이전 펀치가 남아 있으면 크기가 틀어지므로 먼저 끝낸다
            var punch = target.DOPunchScale(Vector3.one * 0.15f, D(seconds), 6).SetLink(target.gameObject);
            return AccelerateBombTween(punch).ToAwaitable();
        }

        Awaitable Banner(string message)
        {
            banner.text = message;
            banner.gameObject.SetActive(true);
            var c = banner.color;
            banner.color = new Color(c.r, c.g, c.b, 0f);
            return DOTween.Sequence()
                .Append(banner.DOFade(1f, D(0.15f)))
                .AppendInterval(D(0.35f))
                .Append(banner.DOFade(0f, D(0.15f)))
                .OnComplete(() => banner.gameObject.SetActive(false))
                .SetLink(banner.gameObject)
                .ToAwaitable();
        }

        /// <summary>떠오르는 숫자. 기다리지 않는다 — 숫자가 떠 있는 동안 다음 로직이 진행된다.</summary>
        void Popup(Transform at, string message, Color color)
        {
            if (at == null) return;
            FloatPopup(CreatePopup(at.position, message, color));
        }

        Text CreatePopup(Vector3 worldPosition, string message, Color color)
        {
            var go = new GameObject("Popup", typeof(RectTransform), typeof(Text));
            var text = go.GetComponent<Text>();
            var rect = text.rectTransform;
            rect.SetParent(transform, false);
            rect.position = worldPosition;
            rect.sizeDelta = new Vector2(300, 60);
            text.font = hud.font;
            text.fontSize = 34;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.text = message;
            text.raycastTarget = false;
            return text;
        }

        Sequence FloatPopup(Text text, float distance = 90f, float duration = 0.7f)
        {
            var rect = text.rectTransform;
            var popup = DOTween.Sequence()
                .Append(rect.DOLocalMoveY(rect.localPosition.y + distance, D(duration)))
                .Join(text.DOFade(0f, D(duration)).SetEase(Ease.InQuad))
                .OnComplete(() => Destroy(text.gameObject))
                .SetLink(text.gameObject);
            return AccelerateBombTween(popup);
        }

        void ShowStatusPopup(RectTransform subject, string name)
        {
            var text = CreatePopup(SamplePopupPosition(subject), name, Color.black);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(1f, -1f);
            outline.useGraphicAlpha = true;
            FloatPopup(text, distance: 40f, duration: 1f)
                .Join(outline.DOFade(0f, D(0.55f)).SetEase(Ease.Linear));
        }

        void EnemyDamagePopup(RectTransform artwork, int amount)
        {
            const float launchSpeed = 360f, gravity = 1250f, lifetime = 0.72f;
            const float angleDeviation = 12f, cutoff = 3f;
            var text = CreatePopup(SamplePopupPosition(artwork), $"-{amount} HP", Color.red);

            float angle;
            do { angle = SampleStandardNormalPair().x; }
            while (Mathf.Abs(angle) > cutoff);
            angle *= angleDeviation * Mathf.Deg2Rad;
            var velocity = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * launchSpeed;

            var rect = text.rectTransform;
            Vector3 origin = rect.localPosition;
            float apexTime = velocity.y / gravity;
            var popup = DOTween.Sequence()
                .Append(DOVirtual.Float(0f, lifetime, D(lifetime), elapsed =>
                {
                    rect.localPosition = origin + velocity * elapsed - Vector3.up * (0.5f * gravity * elapsed * elapsed);
                }).SetEase(Ease.Linear))
                .Insert(D(apexTime), text.DOFade(0f, D(lifetime - apexTime)).SetEase(Ease.InQuad))
                .OnComplete(() => Destroy(text.gameObject))
                .SetLink(text.gameObject);
            AccelerateBombTween(popup);
        }

        Vector3 SamplePopupPosition(RectTransform subject)
        {
            const float radiusFraction = 0.25f, cutoff = 3f;
            var bounds = subject.rect;
            Vector2 offset;
            do { offset = SampleStandardNormalPair(); }
            while (offset.sqrMagnitude > cutoff * cutoff);
            float radius = Mathf.Min(bounds.width, bounds.height) * radiusFraction;
            return subject.TransformPoint(bounds.center + offset * (radius / cutoff));
        }

        Vector2 SampleStandardNormalPair()
        {
            // Box–Muller transform using the UI's independent random stream.
            float magnitude = (float)System.Math.Sqrt(-2.0 * System.Math.Log(1.0 - popupRandom.NextDouble()));
            float direction = (float)(2.0 * System.Math.PI * popupRandom.NextDouble());
            return new Vector2(Mathf.Cos(direction), Mathf.Sin(direction)) * magnitude;
        }

        Transform ViewOf(Unit unit) => unit switch
        {
            Enemy e when enemyViews.TryGetValue(e, out var v) => v.transform,
            Obstacle o when tiles.TryGetValue(o.Pos, out var t) => t.transform,
            _ => null,
        };

        static void Paint(Button view, Color color) => view.image.color = color;
        static Text Label(Button view) => view.GetComponentInChildren<Text>();

        static string EffectName(Effect effect) => effect?.GetType().Name.Replace("Effect", "") ?? "-";

        static string TriggerName(TileTrigger t) => t switch
        {
            TileTrigger.Pass => T("pass"),
            TileTrigger.Arrive => T("arrive"),
            _ => T("turnEnd"),
        };

        static Color TriggerColor(TileTrigger t) => t switch
        {
            TileTrigger.Pass => new Color(0.8f, 0.7f, 0.2f),
            TileTrigger.Arrive => new Color(0.2f, 0.6f, 0.8f),
            _ => new Color(0.75f, 0.25f, 0.25f),
        };
    }
}

