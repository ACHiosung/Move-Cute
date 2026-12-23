using System.Collections.Generic;
using UnityEngine;

namespace MoveCute
{
    /// <summary>
    /// 전투 보상 후보 목록 (Assets/Resources/RewardCatalog.asset). 빌드에서는 에셋을 검색할 수 없어서 목록으로 들고 있는다.
    /// 카드·유물 에셋을 추가하거나 지우면 이 에셋의 [목록 채우기] 버튼을 다시 누른다 (RewardCatalogEditor).
    /// </summary>
    public class RewardCatalog : ScriptableObject
    {
        public const string ResourceName = "RewardCatalog";

        [Tooltip("카드 보상 후보. 기본(Basic) 희귀도와 _Test 폴더는 뺀다")]
        public List<CardData> cards = new();
        [Tooltip("유물 보상 후보. _Test 폴더는 뺀다")]
        public List<RelicData> relics = new();

        /// <summary>없으면 null.</summary>
        public static RewardCatalog Load() => Resources.Load<RewardCatalog>(ResourceName);
    }
}
