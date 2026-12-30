using System.Collections.Generic;
using UnityEngine;

namespace MoveCute
{
    [CreateAssetMenu(menuName = "MoveCute/Shop Catalog", fileName = "ShopCatalog")]
    public sealed class ShopCatalog : ScriptableObject
    {
        public List<CardData> cards = new();
        public List<RelicData> relics = new();

        [Header("방향 카드 희귀도 가중치")]
        [Range(0, 100)] public int rareWeight = 10;
        [Range(0, 100)] public int uncommonWeight = 30;
        [Range(0, 100)] public int commonWeight = 60;

        [Header("카드 가격")]
        [Min(0)] public int rarePrice = 20;
        [Min(0)] public int uncommonPrice = 15;
        [Min(0)] public int commonPrice = 10;

        [Header("유물 가격")]
        [Min(0)] public int rareRelicPrice = 30;
        [Min(0)] public int uncommonRelicPrice = 25;
        [Min(0)] public int commonRelicPrice = 20;

        internal int DirectionWeight(Rarity rarity) => Mathf.Clamp(rarity switch
        {
            Rarity.Rare => rareWeight,
            Rarity.Uncommon => uncommonWeight,
            Rarity.Common => commonWeight,
            _ => 0
        }, 0, 100);

        internal int CardPrice(Rarity rarity) => Mathf.Max(0, rarity switch
        {
            Rarity.Rare => rarePrice,
            Rarity.Uncommon => uncommonPrice,
            _ => commonPrice
        });

        internal int RelicPrice(Rarity rarity) => Mathf.Max(0, rarity switch
        {
            Rarity.Rare => rareRelicPrice,
            Rarity.Uncommon => uncommonRelicPrice,
            _ => commonRelicPrice
        });
    }
}
