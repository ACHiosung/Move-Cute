using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MoveCute
{
    [CreateAssetMenu(menuName = "MoveCute/Obstacle/Basic", fileName = "Obstacle_")]
    public class ObstacleData : ScriptableObject
    {
        public string id;
        public string nameKey;
        [Tooltip("설명 문구 키 (obstacle.<id>.desc). 비워 두면 설명 없음")]
        public string descKey;
        public int hp = 5;
        public Sprite sprite;

        [Tooltip("폭탄이면 켠다. 폭탄 지정 카드·폭탄 유물이 이 값으로 폭탄을 찾는다")]
        public bool isBomb;

        [Tooltip("HP가 0이 되어 파괴될 때 (폭탄 폭발 등)")]
        [SerializeReference, SubclassPicker] public List<Effect> onDestroyed = new();

        [Tooltip("마지막 턴 종료 시 아직 남아 있으면 실행")]
        [SerializeReference, SubclassPicker] public List<Effect> onLastTurnEnd = new();

        [Tooltip("마지막 턴 종료 시 (onLastTurnEnd 다음에) 파괴한다. 파괴되므로 onDestroyed도 발동 (폭탄: 남아 있으면 터짐)")]
        public bool destroyOnLastTurnEnd;

        [Tooltip("마지막 턴 종료 시 처리 순서. 높을수록 먼저 (예술 폭탄 2, 연계 폭탄 1, 폭탄 0). 같으면 보드 위쪽 줄부터, 줄 안에서는 왼쪽부터")]
        public int lastTurnPriority;

        /// <summary>현재 언어의 이름. 다국어 표에 없으면 에셋 이름.</summary>
        public string DisplayName => Loc.Get(nameKey, name);

        /// <summary>
        /// 현재 언어의 설명. descKey가 비어 있으면 빈 문자열. {이름}은 이 에셋과 onDestroyed 효과의 같은 이름 필드 값으로 바뀐다 (폭탄: {damage}).
        /// 유물·버프로 바뀐 값이 아니라 에셋에 적힌 기본값이다.
        /// </summary>
        public string Description => string.IsNullOrEmpty(descKey) ? "" : Loc.Format(descKey, new object[] { this }.Concat(onDestroyed), "");

        [Tooltip("보드에 있는 동안 발동하는 모든 폭탄의 기본 피해에 더하는 값 (화약통 1). 여러 개면 합산")]
        public int bombDamageBonus;
    }
}
