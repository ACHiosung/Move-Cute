using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;

namespace MoveCute
{
    public enum ShopCardSlot { Rare, Uncommon, Up, Down, Left, Right }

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
        public IReadOnlyDictionary<ShopCardSlot, ShopOffer<CardData>> Cards { get; }
        public IReadOnlyList<ShopOffer<RelicData>> Relics { get; }

        internal BattleShop(ShopCatalog catalog, System.Random rng)
        {
            var remaining = catalog.cards
                .Where(item => item && item.rarity is Rarity.Common or Rarity.Uncommon or Rarity.Rare)
                .Distinct().ToList();
            var cards = new Dictionary<ShopCardSlot, ShopOffer<CardData>>();
            AddCard(ShopCardSlot.Rare, rng.Pick(remaining.Where(card => card.rarity == Rarity.Rare).ToList()));
            AddCard(ShopCardSlot.Uncommon, rng.Pick(remaining.Where(card => card.rarity == Rarity.Uncommon).ToList()));
            AddCard(ShopCardSlot.Up, PickDirection(Direction.Up));
            AddCard(ShopCardSlot.Down, PickDirection(Direction.Down));
            AddCard(ShopCardSlot.Left, PickDirection(Direction.Left));
            AddCard(ShopCardSlot.Right, PickDirection(Direction.Right));
            Cards = new ReadOnlyDictionary<ShopCardSlot, ShopOffer<CardData>>(cards);

            Relics = rng.Shuffled(catalog.relics.Where(item => item).Distinct()).Take(3)
                .Select(item => new ShopOffer<RelicData>(item, catalog.RelicPrice(item.rarity)))
                .ToList().AsReadOnly();

            void AddCard(ShopCardSlot slot, CardData card)
            {
                if (!card) return;
                cards.Add(slot, new ShopOffer<CardData>(card, catalog.CardPrice(card.rarity)));
                remaining.Remove(card);
            }

            CardData PickDirection(Direction direction)
            {
                // Draw the rarity first so a larger pool of a tier does not increase its chance.
                var tiers = remaining.Where(card => card.moves.Count > 0 && card.moves[0] == direction)
                    .GroupBy(card => card.rarity)
                    .Select(group => (Cards: group.ToList(), Weight: catalog.DirectionWeight(group.Key)))
                    .Where(tier => tier.Weight > 0).ToList();
                int total = tiers.Sum(tier => tier.Weight);
                if (total == 0) return null;

                // Missing tiers are excluded and the remaining weights keep their relative proportions.
                int roll = rng.Next(total);
                foreach (var (candidates, weight) in tiers)
                {
                    if (roll < weight) return rng.Pick(candidates);
                    roll -= weight;
                }
                return null;
            }
        }
    }

    public partial class BattleContext
    {
        public BattleShop Shop { get; private set; }

        public BattleShop PrepareShop(ShopCatalog fallbackCatalog = null)
        {
            var catalog = Config.shopCatalog ? Config.shopCatalog : fallbackCatalog;
            if (Shop == null && catalog) Shop = new BattleShop(catalog, Rng);
            return Shop;
        }

        public bool TryBuyShopOffer(ShopOffer<CardData> offer) =>
            TryBuyShopOffer(offer, Shop?.Cards.Values, item => Run.Deck.Add(item.CreateCard()));

        public bool TryBuyShopOffer(ShopOffer<RelicData> offer) =>
            TryBuyShopOffer(offer, Shop?.Relics, item =>
            {
                var relic = item.CreateRelic();
                relic.Bind(this);
                Run.Relics.Add(relic);
                if (CanAct) RefreshPlayable();
            });

        bool TryBuyShopOffer<T>(ShopOffer<T> offer, IEnumerable<ShopOffer<T>> stock, Action<T> receive)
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
