using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveCute
{
    /// <summary>
    /// 이름만으로 장애물 에셋을 찾는 목록 (Assets/Resources/ObstacleCatalog.asset).
    /// 카드 키워드 설명처럼 보드에 장애물이 없어도 그 설명과 수치를 보여 줘야 하는 곳에서 쓴다.
    /// 키워드로 설명할 장애물을 새로 만들면 이 에셋의 목록에 넣는다.
    /// </summary>
    public class ObstacleCatalog : ScriptableObject
    {
        public List<ObstacleData> obstacles = new();

        static ObstacleCatalog loaded;

        /// <summary>id로 찾는다 (대소문자 무시: 키워드 ChainBomb = id chainbomb). 없으면 null.</summary>
        public static ObstacleData Find(string id)
        {
            if (loaded == null) loaded = Resources.Load<ObstacleCatalog>("ObstacleCatalog");
            return loaded == null ? null
                : loaded.obstacles.Find(o => o != null && string.Equals(o.id, id, StringComparison.OrdinalIgnoreCase));
        }
    }
}
