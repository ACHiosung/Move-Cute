using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public partial class BattleScreenUI
    {
        const int ShopCardWidth = 212, ShopCardHeight = 310;
        const int ShopRelicWidth = 156, ShopRelicHeight = 164;
        readonly Dictionary<GameObject, bool> shopHiddenRoots = new();
        readonly List<Action> refreshShopOffers = new();
        RectTransform shopPanel;
        CardInstance inspectedShopCard;
        RelicData inspectedShopRelic;
        bool ShopPanelOpen => shopPanel && shopPanel.gameObject.activeSelf;

        /// <summary>전투의 상점 상품을 진열한다. 진입 조건과 턴 소비는 호출하는 전투 흐름에서 처리한다.</summary>
        public bool ShowShopPanel() => ShowShopPanel(null);

        bool ShowShopPanel(ShopCatalog fallbackCatalog)
        {
            if (ctx == null || ctx.IsOver || pick != null || listPick != null ||
                rewardScreenActive || modal.gameObject.activeSelf || ShopPanelOpen) return false;
            var shop = ctx.PrepareShop(fallbackCatalog);
            if (shop == null) return false;

            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            ClearSelection();
            shopPanel = BuildShopPanel(shop);
            foreach (var root in new[]
            {
                board.transform.parent.gameObject, previewRoot.gameObject, playerMarker.gameObject,
                enemies.gameObject, hand.gameObject, energyButton.gameObject, endTurnButton.gameObject,
                drawButton.gameObject, discardButton.gameObject, trashButton.gameObject
            })
            {
                shopHiddenRoots.Add(root, root.activeSelf);
                root.SetActive(false);
            }
            RefreshBattleBuffs();
            RefreshShopPurchaseButtons();
            RestorePanel();
            return true;
        }

        RectTransform BuildShopPanel(BattleShop shop)
        {
            var panel = Box("ShopPanel", transform, 610, 114, 1230, 876, Color.Lerp(Panel, Pale, .5f));
            panel.raycastTarget = true;
            var root = panel.rectTransform;
            TextAt("Title", root, T("shop"), 22, 14, 540, 48, 36).alignment = TextAnchor.MiddleLeft;
            MakeButton("Close", root, T("shopClose"), 1018, 780, 182, 60)
                .onClick.AddListener(CloseShopPanel);

            AddCardSlot(ShopCardSlot.Rare, 22, 96);
            AddCardSlot(ShopCardSlot.Uncommon, 22, 410);
            AddCardSlot(ShopCardSlot.Up, 545, 96);
            AddCardSlot(ShopCardSlot.Down, 545, 410);
            AddCardSlot(ShopCardSlot.Left, 341, 253);
            AddCardSlot(ShopCardSlot.Right, 749, 253);

            TextAt("Relics", root, T("shopRelics"), 1040, 40, ShopRelicWidth, 38, 28);
            for (int i = 0; i < 3; i++)
            {
                var slot = Box($"Relic{i + 1}", root, 1040, 100 + i * 180, ShopRelicWidth, ShopRelicHeight, Color.clear).rectTransform;
                if (i < shop.Relics.Count) AddShopRelic(slot, shop.Relics[i]);
                else TextAt("Empty", slot, T("shopEmpty"), 8, 0, ShopRelicWidth - 16, ShopRelicHeight, 20);
            }
            return root;

            void AddCardSlot(ShopCardSlot category, float x, float y)
            {
                var slot = NewRect(category.ToString(), root, x, y, ShopCardWidth, ShopCardHeight);
                if (!shop.Cards.TryGetValue(category, out var offer))
                {
                    TextAt("Empty", slot, T("shopEmpty"), 8, 38, ShopCardWidth - 16, 242, 22);
                    return;
                }
                AddShopCard(slot, offer);
            }
        }

        void AddShopCard(RectTransform slot, ShopOffer<CardData> offer)
        {
            var card = offer.Item.CreateCard();
            var button = Instantiate(cardPrefab, slot, false);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -16);
            rect.sizeDelta = new Vector2(182, 244);
            button.gameObject.SetActive(true);
            CachedCard(button).Bind(card, value =>
            {
                inspectedShopCard = value;
                inspectedShopRelic = null;
                ShowCardDetails(value, null);
            },
                (owner, value) => BeginInfoHover(owner, () => ShowCardDetails(value, null)), owner => EndInfoHover(owner));
            RefreshCardView(button, card, showPlayability: false, showOriginalMoves: true);
            AddShopPurchaseButton(slot, offer, 266, ShopCardWidth,
                () => ctx.TryBuyShopOffer(offer));
        }

        void AddShopRelic(RectTransform slot, ShopOffer<RelicData> offer)
        {
            var item = offer.Item;
            var tile = slot.GetComponent<Image>();
            tile.raycastTarget = true;
            var productButton = slot.gameObject.AddComponent<Button>();
            productButton.targetGraphic = tile;
            productButton.onClick.AddListener(() =>
            {
                inspectedShopCard = null;
                inspectedShopRelic = item;
                ShowInformation(item.DisplayName, item.Description);
            });
            const float iconSize = 84f;
            var icon = Box("Icon", slot, (ShopRelicWidth - iconSize) / 2f, 10, iconSize, iconSize, Color.white);
            icon.sprite = item.icon;
            icon.preserveAspect = true;
            icon.enabled = item.icon != null;
            if (!item.icon) TextAt("IconFallback", slot, "◆", 0, 10, ShopRelicWidth, iconSize, 42);
            var pointer = slot.gameObject.AddComponent<BattleScreenPointer>();
            pointer.Enter = () => BeginInfoHover(slot, () => ShowInformation(item.DisplayName, item.Description));
            pointer.Exit = () => EndInfoHover(slot);
            AddShopPurchaseButton(slot, offer, 106, ShopRelicWidth, () =>
            {
                if (!ctx.TryBuyShopOffer(offer)) return false;
                ShowRelics();
                foreach (var card in cards.Keys) RefreshCard(card);
                return true;
            });
        }

        void AddShopPurchaseButton(RectTransform slot, ShopOffer offer, float top, float width, Func<bool> tryBuy)
        {
            var buyButton = MakeButton("Buy", slot, "", 12, top, width - 24, 44);
            buyButton.image.color = Pale;
            var label = buyButton.GetComponentInChildren<Text>();
            label.fontStyle = FontStyle.Bold;
            var visuals = slot.GetComponentsInChildren<Graphic>(true)
                .Select(graphic => (Graphic: graphic, Color: graphic.color, Material: graphic.material)).ToArray();
            refreshShopOffers.Add(() =>
            {
                bool available = CanBuyShopOffer(offer);
                buyButton.interactable = available;
                label.text = offer.Sold ? T("shopSoldOut") : $"{offer.Price}G";
                foreach (var (graphic, color, material) in visuals)
                {
                    float gray = color.grayscale;
                    graphic.color = available ? color : new Color(gray, gray, gray, color.a);
                    graphic.material = !available && grayscaleMaterial && graphic is Image image && image.sprite
                        ? grayscaleMaterial : material;
                }
                if (!available) label.color = new Color(.42f, .42f, .42f);
            });
            buyButton.onClick.AddListener(() =>
            {
                if (!ShopPanelOpen || !CanBuyShopOffer(offer)) return;
                if (tryBuy()) RefreshScreenHud();
                RefreshShopPurchaseButtons();
            });
        }

        bool CanBuyShopOffer(ShopOffer offer) => !ctx.IsOver && !offer.Sold && ctx.Run.Gold >= offer.Price;

        void RefreshShopPurchaseButtons()
        {
            foreach (var refresh in refreshShopOffers) refresh();
        }

        void CloseShopPanel()
        {
            if (!ShopPanelOpen) return;
            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            inspectedShopCard = null;
            inspectedShopRelic = null;
            if (modal.gameObject.activeSelf) CloseCardBrowser();
            var panel = shopPanel.gameObject;
            panel.SetActive(false);
            foreach (var view in panel.GetComponentsInChildren<BattleCardView>(true))
            {
                view.Unbind();
                cardViews.Remove(view.Button);
            }
            Destroy(panel);
            shopPanel = null;
            refreshShopOffers.Clear();
            foreach (var (root, wasActive) in shopHiddenRoots)
                root.SetActive(wasActive);
            shopHiddenRoots.Clear();
            HideKeywords();
            RefreshBattleBuffs();
            RestorePanel();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("MoveCute/UI/Preview Shop Panel (Play Mode)")]
        static void OpenShopPreview()
        {
            var manager = BattleManager.Instance;
            if (!Application.isPlaying || !manager || manager.presenter is not BattleScreenUI ui)
            {
                Debug.LogWarning("BattleUIScreen 씬을 플레이한 뒤 상점 미리보기를 열어 주세요.");
                return;
            }
            ui.PreviewShopPanel();
        }

        [ContextMenu("Preview Shop Panel (Play Mode)")]
        void PreviewShopPanel()
        {
            if (!Application.isPlaying || ctx == null || !M || !isActiveAndEnabled)
            {
                Debug.LogWarning("BattleUIScreen 씬을 플레이한 뒤 상점 미리보기를 열어 주세요.", this);
                return;
            }
            if (ShopPanelOpen) return;
            if (!M.CanInput || teleportMode || pick != null || listPick != null ||
                modal.gameObject.activeSelf || rewardScreenActive)
            {
                Debug.LogWarning("전투 중 카드를 낼 수 있는 상태에서 상점 미리보기를 열어 주세요. 대상 선택이나 열린 창은 Esc로 닫을 수 있습니다.", this);
                return;
            }

            var fallback = UnityEditor.AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/Data/ShopCatalog.asset");
            if (!ShowShopPanel(fallback))
                Debug.LogWarning("상점 카탈로그를 찾을 수 없습니다. BattleManager의 Shop Catalog 설정을 확인해 주세요.", this);
        }
#endif
    }
}
