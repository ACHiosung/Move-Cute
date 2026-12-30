using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MoveCute
{
    public partial class BattleScreenUI
    {
        const int ShopCardWidth = 212, ShopCardHeight = 326;
        const int ShopRelicWidth = 156, ShopRelicHeight = 152;
        readonly Dictionary<GameObject, bool> shopHiddenRoots = new();
        readonly List<Action> refreshShopOffers = new();
        RectTransform shopPanel;
        CardInstance inspectedShopCard;
        GameObject shopConfirmation;
        Text shopConfirmationPrompt;
        Func<bool> pendingShopPurchase;
        bool ShopPanelOpen => shopPanel && shopPanel.gameObject.activeSelf;
        bool ShopConfirmationOpen => shopConfirmation && shopConfirmation.activeSelf;

        /// <summary>주어진 상품을 진열한다. 진입 조건과 턴 소비는 호출하는 전투 흐름에서 처리한다.</summary>
        public bool ShowShopPanel(IReadOnlyList<(CardData Item, int Price)> cardOffers,
            IReadOnlyList<(RelicData Item, int Price)> relicOffers)
        {
            if (ctx == null || ctx.IsOver || pick != null || listPick != null ||
                rewardScreenActive || modal.gameObject.activeSelf || ShopPanelOpen) return false;

            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            ClearSelection();
            shopPanel = BuildShopPanel(ctx.PrepareShop(cardOffers, relicOffers));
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
            var panel = Box("ShopPanel", transform, 610, 114, 1230, 876, Pale);
            panel.raycastTarget = true;
            var root = panel.rectTransform;
            TextAt("Title", root, T("shop"), 22, 14, 540, 48, 36).alignment = TextAnchor.MiddleLeft;
            MakeButton("Close", root, T("shopClose"), 1018, 780, 182, 60)
                .onClick.AddListener(CloseShopPanel);

            var remaining = shop.Cards.ToList();
            AddCardSlot("Rare", T("shopRare"), 22, 76, card => card.rarity == Rarity.Rare);
            AddCardSlot("Uncommon", T("shopUncommon"), 22, 426, card => card.rarity == Rarity.Uncommon);
            AddCardSlot("Up", "↑", 545, 76, card => StartsWith(card, Direction.Up));
            AddCardSlot("Down", "↓", 545, 426, card => StartsWith(card, Direction.Down));
            AddCardSlot("Left", "←", 293, 251, card => StartsWith(card, Direction.Left));
            AddCardSlot("Right", "→", 797, 251, card => StartsWith(card, Direction.Right));

            TextAt("Relics", root, T("shopRelics"), 1040, 40, ShopRelicWidth, 38, 28);
            var relicItems = shop.Relics.Take(3).ToArray();
            for (int i = 0; i < 3; i++)
            {
                var slot = Box($"Relic{i + 1}", root, 1040, 100 + i * 180, ShopRelicWidth, ShopRelicHeight, Panel).rectTransform;
                if (i < relicItems.Length) AddShopRelic(slot, relicItems[i]);
                else TextAt("Empty", slot, T("shopEmpty"), 8, 0, ShopRelicWidth - 16, ShopRelicHeight, 20);
            }
            return root;

            void AddCardSlot(string name, string label, float x, float y, Func<CardData, bool> matches)
            {
                var slot = Box(name, root, x, y, ShopCardWidth, ShopCardHeight, Panel).rectTransform;
                TextAt("Category", slot, label, 0, 4, ShopCardWidth, 30, 24);
                int index = remaining.FindIndex(offer => matches(offer.Item));
                if (index < 0)
                {
                    TextAt("Empty", slot, T("shopEmpty"), 8, 38, ShopCardWidth - 16, 242, 22);
                    return;
                }
                var offer = remaining[index];
                remaining.RemoveAll(candidate => candidate.Item == offer.Item);
                AddShopCard(slot, offer);
            }
        }

        static bool StartsWith(CardData item, Direction direction) =>
            item.moves.Count > 0 && item.moves[0] == direction;

        void AddShopCard(RectTransform slot, ShopOffer<CardData> offer)
        {
            var card = offer.Item.CreateCard();
            var button = Instantiate(cardPrefab, slot, false);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -38);
            rect.sizeDelta = new Vector2(182, 244);
            button.gameObject.SetActive(true);
            CachedCard(button).Bind(card, null,
                (owner, value) => BeginInfoHover(owner, () => ShowCard(value)), owner => EndInfoHover(owner));
            RefreshCardView(button, card, showPlayability: false);
            AddShopPurchaseControls(slot, button, offer, () => card.Data.DisplayName, 285, ShopCardWidth,
                () => ctx.TryBuyShopOffer(offer), () =>
                {
                    inspectedShopCard = card;
                    ShowCard(card);
                });
        }

        void AddShopRelic(RectTransform slot, ShopOffer<RelicData> offer)
        {
            var item = offer.Item;
            var tile = slot.GetComponent<Image>();
            tile.raycastTarget = true;
            var productButton = slot.gameObject.AddComponent<Button>();
            productButton.targetGraphic = tile;
            var icon = Box("Icon", slot, (ShopRelicWidth - 60) / 2f, 10, 60, 60, Color.white);
            icon.sprite = item.icon;
            icon.preserveAspect = true;
            icon.enabled = item.icon != null;
            TextAt("Name", slot, item.DisplayName, 8, 74, ShopRelicWidth - 16, 32, 23);
            var pointer = slot.gameObject.AddComponent<BattleScreenPointer>();
            pointer.Enter = () => BeginInfoHover(slot, () => ShowInformation(item.DisplayName, item.Description));
            pointer.Exit = () => EndInfoHover(slot);
            AddShopPurchaseControls(slot, productButton, offer, () => item.DisplayName, 113, ShopRelicWidth, () =>
            {
                if (!ctx.TryBuyShopOffer(offer)) return false;
                ShowRelics();
                foreach (var card in cards.Keys) RefreshCard(card);
                return true;
            });
        }

        void AddShopPurchaseControls(RectTransform slot, Button productButton, ShopOffer offer,
            Func<string> itemName, float top, float width, Func<bool> tryBuy, Action inspect = null)
        {
            var priceButton = MakeButton("Buy", slot, "", 12, top, width - 24, 32);
            priceButton.image.color = Pale;
            var label = priceButton.GetComponentInChildren<Text>();
            var visuals = slot.GetComponentsInChildren<Graphic>(true)
                .Select(graphic => (Graphic: graphic, Color: graphic.color, Material: graphic.material)).ToArray();
            refreshShopOffers.Add(() =>
            {
                bool available = CanBuyShopOffer(offer);
                productButton.interactable = priceButton.interactable = available;
                label.text = offer.Sold ? T("shopSoldOut") : $"{offer.Price} {T("gold")}";
                foreach (var (graphic, color, material) in visuals)
                {
                    float gray = color.grayscale;
                    graphic.color = available ? color : new Color(gray, gray, gray, color.a);
                    graphic.material = !available && grayscaleMaterial && graphic is Image image && image.sprite
                        ? grayscaleMaterial : material;
                }
                if (!available) label.color = new Color(.42f, .42f, .42f);
            });
            productButton.onClick.AddListener(OpenConfirmation);
            priceButton.onClick.AddListener(OpenConfirmation);

            void OpenConfirmation()
            {
                if (!ShopPanelOpen || ShopConfirmationOpen || !CanBuyShopOffer(offer)) return;
                inspect?.Invoke();
                ShowShopConfirmation(itemName(), tryBuy);
            }
        }

        bool CanBuyShopOffer(ShopOffer offer) => !ctx.IsOver && !offer.Sold && ctx.Run.Gold >= offer.Price;

        void RefreshShopPurchaseButtons()
        {
            foreach (var refresh in refreshShopOffers) refresh();
        }

        void ShowShopConfirmation(string itemName, Func<bool> tryBuy)
        {
            if (!shopConfirmation)
            {
                var backdrop = Box("ShopConfirmation", transform, 0, 0, 0, 0, new Color(Ink.r, Ink.g, Ink.b, .60f));
                backdrop.raycastTarget = true;
                Stretch(backdrop.rectTransform, 0, 0, 1, 1);
                shopConfirmation = backdrop.gameObject;

                var dialog = Box("Dialog", backdrop.transform, 0, 0, 570, 248, Pale).rectTransform;
                dialog.anchorMin = dialog.anchorMax = dialog.pivot = new Vector2(.5f, .5f);
                dialog.anchoredPosition = Vector2.zero;
                shopConfirmationPrompt = TextAt("Prompt", dialog, "", 28, 24, 514, 135, 32);
                MakeButton("No", dialog, T("shopNo"), 28, 176, 247, 48).onClick.AddListener(CancelShopPurchase);
                MakeButton("Yes", dialog, T("shopYes"), 295, 176, 247, 48).onClick.AddListener(ConfirmShopPurchase);
            }
            CloseKeyword();
            pendingShopPurchase = tryBuy;
            shopConfirmationPrompt.text = T("shopConfirm").Replace("{item}", itemName);
            shopConfirmation.transform.SetAsLastSibling();
            shopConfirmation.SetActive(true);
        }

        void ConfirmShopPurchase()
        {
            if (!ShopPanelOpen || !ShopConfirmationOpen) return;
            var buy = pendingShopPurchase;
            CancelShopPurchase();
            if (buy != null && buy()) RefreshScreenHud();
            RefreshShopPurchaseButtons();
        }

        void CancelShopPurchase()
        {
            pendingShopPurchase = null;
            if (shopConfirmation) shopConfirmation.SetActive(false);
        }

        void CloseShopPanel()
        {
            if (!ShopPanelOpen) return;
            CancelShopPurchase();
            hoveredInfoOwner = null;
            hoveredInfoDisplay = null;
            inspectedShopCard = null;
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
        [ContextMenu("Preview Shop Panel (Play Mode)")]
        void PreviewShopPanel()
        {
            if (!Application.isPlaying || ctx == null || !M.CanInput) return;
            var cards = new (CardData Item, int Price)[]
            {
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Hesitation/Card_MoveCute.asset"), 60),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Hesitation/Card_Primp.asset"), 45),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Basic/Card_Jump.asset"), 30),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Basic/Card_Sit.asset"), 30),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Basic/Card_Retreat.asset"), 30),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/Data/Cards/Basic/Card_Dash.asset"), 30)
            };
            var relics = new (RelicData Item, int Price)[]
            {
                (UnityEditor.AssetDatabase.LoadAssetAtPath<RelicData>("Assets/Data/Relics/Hesitation/Relic_RiceCake.asset"), 75),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<RelicData>("Assets/Data/Relics/Hesitation/Relic_Whip.asset"), 75),
                (UnityEditor.AssetDatabase.LoadAssetAtPath<RelicData>("Assets/Data/Relics/Bomb/Relic_BombMold.asset"), 75)
            };
            ShowShopPanel(cards, relics);
        }
#endif
    }
}
