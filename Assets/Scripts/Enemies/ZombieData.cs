using System.Collections.Generic;
using UnityEngine;

namespace MoveCute
{
    /// <summary>
    /// 적1. 좀비 (기획: 개발 기획 문서 13. 적 컨셉 > 적 목록). 시작 사기 90, 제한 턴 5.
    /// 기획표의 턴N 패턴을 턴N 시작에 바로 타일 효과로 깐다 (턴5 패턴까지 적용된 뒤 정산).
    /// 패턴 (3x3 기준 기획. 줄 수는 보드 가장자리에서 센다):
    ///   턴1  빨강(턴 종료 시 그 칸에 있으면)  왼쪽 1줄   적이 무통증을 얻습니다
    ///   턴2  빨강                          왼쪽 2줄   적이 무통증을 얻습니다
    ///   턴3  빨강                          모든 칸    적의 사기가 2배가 됩니다
    ///   턴4  파랑(그 칸에서 멈추면)          오른쪽 1줄 피해를 5 받습니다
    ///   턴5  파랑                          오른쪽 2줄 피해를 5 받습니다
    /// 5턴이 넘게 이어지면 (테스트 도구 턴 무한 등) 턴1 패턴부터 반복한다.
    /// 무통증: 기획은 "피해를 받을 때마다 사기를 1 회복합니다. 턴이 끝날 때 사라집니다." 상태(버프) 동작은 효과/상태 담당이 구현한다.
    /// 그 전까지는 이름만 붙고 아무 효과가 없다 (사라지지도 않음). 구현되면 PainlessStatusId 대신 StatusIds의 상수를 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "MoveCute/Enemy/Zombie", fileName = "Enemy_Zombie")]
    public class ZombieData : EnemyData
    {
        [Header("턴1·2: 무통증 (빨강)")]
        [Tooltip("얻는 무통증 수치 (무통증 동작은 효과/상태 담당 구현 대기)")]
        [Min(1)] public int painlessStacks = 1;

        [Header("턴3: 사기 배수 (빨강, 모든 칸)")]
        [Min(0)] public float moraleMultiplier = 2f;

        [Header("턴4·5: 피해 (파랑)")]
        [Tooltip("그 칸에서 멈추면 플레이어가 받는 피해")]
        public int damage = 5;

        [Header("칸 범위 (보드 가장자리부터 센 줄 수)")]
        [Min(1)] public int narrowColumns = 1;
        [Min(1)] public int wideColumns = 2;

        void Reset()
        {
            id = "zombie";
            nameKey = "enemy.zombie.name";
            startMorale = 90;
            turnLimit = 5;
        }

        public override Enemy CreateEnemy() => new Zombie(this);
    }

    public class Zombie : Enemy
    {
        /// <summary>패턴 길이 (턴). 넘으면 처음부터 반복.</summary>
        public const int PatternLength = 5;

        /// <summary>무통증 상태 ID. 상태 동작은 아직 없다 (효과/상태 담당 구현 대기, 클래스 설명 참고).</summary>
        const string PainlessStatusId = "Painless";

        readonly ZombieData data;

        public Zombie(ZombieData data) : base(data) { this.data = data; }

        protected override IntentData PlanIntent(BattleContext ctx)
        {
            var intent = new IntentData();
            int size = ctx.Board.Size;
            var painless = new AddStatusToSelfEffect { statusId = PainlessStatusId, stacks = data.painlessStacks };
            var hit = new DamagePlayerEffect { amount = data.damage };

            switch ((ctx.Turn - 1) % PatternLength + 1)
            {
                case 1: AddColumns(intent, ctx, Left(data.narrowColumns), TileTrigger.TurnEndStanding, painless); break;
                case 2: AddColumns(intent, ctx, Left(data.wideColumns), TileTrigger.TurnEndStanding, painless); break;
                case 3: AddColumns(intent, ctx, Left(size), TileTrigger.TurnEndStanding, new MultiplyMoraleEffect { multiplier = data.moraleMultiplier }); break;
                case 4: AddColumns(intent, ctx, Right(data.narrowColumns, size), TileTrigger.Arrive, hit); break;
                case 5: AddColumns(intent, ctx, Right(data.wideColumns, size), TileTrigger.Arrive, hit); break;
            }
            return intent;
        }

        /// <summary>왼쪽에서 count줄의 x 범위 [from, to).</summary>
        static (int from, int to) Left(int count) => (0, count);

        /// <summary>오른쪽에서 count줄의 x 범위 [from, to).</summary>
        static (int from, int to) Right(int count, int size) => (size - count, size);

        /// <summary>x 범위 안의 모든 칸(위아래 전부)에 타일 효과를 건다. 보드 밖은 건너뛴다.</summary>
        static void AddColumns(IntentData intent, BattleContext ctx, (int from, int to) columns, TileTrigger trigger, Effect effect)
        {
            foreach (var pos in ColumnTiles(ctx.Board, columns.from, columns.to))
                intent.AddTile(pos, trigger, effect);
        }

        static IEnumerable<Vector2Int> ColumnTiles(Board board, int fromX, int toX)
        {
            for (int x = Mathf.Max(0, fromX); x < Mathf.Min(board.Size, toX); x++)
                for (int y = 0; y < board.Size; y++)
                    yield return new Vector2Int(x, y);
        }
    }
}
