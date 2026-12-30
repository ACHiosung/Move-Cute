using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MoveCute
{
    public abstract class ShopOffer
    {
        public int Price { get; }
        public bool Sold { get; internal set; }

        protected ShopOffer(int price) => Price = price;
    }

    public sealed class ShopOffer<T> : ShopOffer where T : ScriptableObject
    {
        public T Item { get; }

        internal ShopOffer(T item, int price) : base(price) => Item = item;
    }

    public sealed class BattleShop
    {
        public IReadOnlyList<ShopOffer<CardData>> Cards { get; }
        public IReadOnlyList<ShopOffer<RelicData>> Relics { get; }

        internal BattleShop(IReadOnlyList<(CardData Item, int Price)> cards,
            IReadOnlyList<(RelicData Item, int Price)> relics)
        {
            Cards = CreateOffers(cards);
            Relics = CreateOffers(relics);
        }

        static IReadOnlyList<ShopOffer<T>> CreateOffers<T>(IReadOnlyList<(T Item, int Price)> items)
            where T : ScriptableObject =>
            items.Where(entry => entry.Item != null && entry.Price >= 0)
                .Select(entry => new ShopOffer<T>(entry.Item, entry.Price)).ToList().AsReadOnly();
    }

    public partial class BattleContext
    {
        public BattleShop Shop { get; private set; }

        public BattleShop PrepareShop(IReadOnlyList<(CardData Item, int Price)> cards,
            IReadOnlyList<(RelicData Item, int Price)> relics) =>
            Shop ??= new BattleShop(cards, relics);

        public bool TryBuyShopOffer(ShopOffer<CardData> offer) =>
            TryBuyShopOffer(offer, Shop?.Cards, item => Run.Deck.Add(item.CreateCard()));

        public bool TryBuyShopOffer(ShopOffer<RelicData> offer) =>
            TryBuyShopOffer(offer, Shop?.Relics, item =>
            {
                var relic = item.CreateRelic();
                relic.Bind(this);
                Run.Relics.Add(relic);
                if (CanAct) RefreshPlayable();
            });

        bool TryBuyShopOffer<T>(ShopOffer<T> offer, IReadOnlyList<ShopOffer<T>> stock, Action<T> receive)
            where T : ScriptableObject
        {
            if (IsOver || offer == null || offer.Sold || stock == null ||
                !stock.Contains(offer) || Run.Gold < offer.Price) return false;

            receive(offer.Item);
            Run.Gold -= offer.Price;
            offer.Sold = true;
            return true;
        }
    }
}
