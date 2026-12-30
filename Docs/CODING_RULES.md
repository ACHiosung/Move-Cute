# 전투 코드 규칙

여러 명이 각자 개발하기 위한 약속. 이 문서와 코드가 다르면 코드 기준으로 이 문서를 고친다.

## 1. 구조

```
BattleManager (씬 진입점, MonoBehaviour)
 ├─ RunState           런 전체 동안 유지
 └─ BattleContext      전투 1회의 모든 상태 + 계약 함수 + 사이클
     ├─ BattleEvents   유물·상태가 구독하는 이벤트 (await됨)
     ├─ IBattlePresenter  연출 (UI 담당 구현)
     └─ IPlayerInput      플레이어 선택 (UI 담당 구현)
```

- 게임 상태는 **`BattleContext`의 public 함수로만** 바꾼다. 효과·적·유물·장애물은 필드를 직접 수정하지 않는다.
- 효과는 **그 효과를 가진 쪽이 직접 발동한다.** 카드(`CardInstance.Play`)·타일(`TileEffect.Fire`)·유물(`Relic.Fire`)·적(`Enemy.OnTurnEnd`)·장애물(`Obstacle.OnDestroyed` / `OnLastTurnEnd`)이 `effects.ExecuteAll(ctx, src, target)`로 실행하고, `BattleContext`는 언제 발동할지(이동·턴 종료·파괴 등)만 알린다.
- 무작위는 `UnityEngine.Random` 대신 **`ctx.Rng`**(런 시드 RNG)를 쓴다 → 같은 시드면 같은 런이 재현된다. 보조 함수는 `ctx.Rng.Pick(list)` / `.Shuffled(list)` / `.Range(a, b)` (`Core/RandomExtensions.cs`). 시드 고정은 `BattleManager.seed`(0 = 무작위)
- `*Data`(ScriptableObject)는 원본이다. 런타임에 수정하지 않는다.
- ScriptableObject 클래스는 **이름이 같은 파일**에 둔다 (`RelicData` → `RelicData.cs`). 다르면 Unity가 스크립트를 못 찾아 에셋이 깨진다.

## 2. 담당과 소유 파일

자기 파일만 수정한다. 다른 사람 파일을 고쳐야 하면 먼저 담당자와 이야기한다.

| 담당 | 소유 파일 |
|---|---|
| 전투 흐름 | `Battle/BattleContext.cs`, `Battle/BattleContext.Input.cs`, `Battle/BattleEvents.cs`, `Battle/BattleManager.cs` |
| 효과/상태 | `Effects/*`, `Battle/BattleContext.Units.cs`, `Units/Units.cs` |
| 보드/이동 | `Board/*`, `Battle/BattleContext.Board.cs`, `Units/Obstacle.cs`, `Units/ObstacleData.cs` |
| 카드/덱 | `Cards/*`, `Battle/BattleContext.Cards.cs` |
| 적 | `Units/Enemy.cs`, `Units/EnemyData.cs`, `Enemies/*` (적별 파일) |
| UI/연출 | `Presentation/*` (IBattlePresenter·IPlayerInput 구현), `UI/*` |

- 씬(.unity)·프리팹은 머지가 거의 불가능하다. **테스트는 각자 자기 씬에서** 하고, 공용 씬은 한 사람만 수정한다.

## 3. 계약 변경

- `BattleContext`의 public 함수, `Effect.Execute`, `Enemy`의 virtual 함수, `IBattlePresenter`, `IPlayerInput`의 **이름·인자는 합의 없이 바꾸지 않는다.**
- 함수 **추가**는 담당자가 자유롭게 한다. 기존 함수의 내부 구현도 담당자 재량이다.

## 4. async 규칙

로직은 `Awaitable`(Unity 6 내장) 기반이다. **함수가 반환되면 그 결과(연출·연쇄 반응 포함)가 전부 끝난 상태**라는 것이 핵심 약속이다.

1. **ctx 함수는 반드시 `await`한다.** 빠뜨리면 컴파일 에러(CS4014)가 난다 (`Assets/csc.rsp`).
2. **`async void` 금지.** 예외: UI 버튼처럼 최상위에서 기다릴 곳이 없으면 `.Forget()`을 쓴다 (예외를 콘솔에 남겨 줌). 로직 코드 안에서는 `.Forget()`도 쓰지 않는다.
3. **같은 `Awaitable`을 두 번 await하지 않는다.** Unity가 객체를 재사용한다. 변수에 담아 두지 말고 바로 await한다.
4. **전투 종료 체크는 신경 쓰지 않는다.** 전투가 끝난 뒤의 ctx 상태 변경 함수는 아무것도 하지 않는다. 효과 목록은 `effects.ExecuteAll(ctx, src, target)`로 실행하면 종료 시 알아서 멈춘다.
5. **상태를 바꾸는 계약 함수는 전부 `Awaitable`을 반환한다.** 지금 기다릴 게 없어도 그렇게 둔다 (나중에 연출이 붙어도 시그니처가 안 바뀌게). 판정·계산만 하는 함수(`CanFullyMove`, `ModifyDamage`, 조회)는 동기.
6. **연출은 ctx만 호출한다.** 효과·적이 `Presenter`를 직접 부르지 않는다. 필요한 연출 시점이 있으면 ctx 함수에 추가해 달라고 요청한다.
7. **이벤트 구독은 `BattleEvents`의 `Add`로 한다.** 반응은 `Awaitable`을 반환하고, 등록 순서대로 하나씩 끝까지 기다린다.

## 5. 자주 하는 작업

### 새 카드
카드 한 종류 = `CardData` 에셋 한 개. 예시: `Assets/Data/Cards/Basic/Card_Sit.asset` (앉기: ↓, 피해 5). 기본 덱은 씬의 `BattleManager.startingDeck`에 넣는다.

카드 에셋은 `Assets/Data/Cards` 아래 테마 폴더에 둔다: `Basic`(기본 이동) · `Bomb`(폭탄) · `Dash`(질주) · `Hesitation`(주저) · `Lock`(잠금) · `Neutral`(테마 키워드 없음) · `Trash`(휴지통) · `_Test`(테스트·예시용, 실제 덱에 넣지 않음). 맞는 폴더가 없으면 새 테마 폴더를 만든다. 키워드가 여러 테마에 걸치면 카드가 주로 하는 일로 고른다 (예: `PTSD`는 폭탄 키워드가 있지만 주저를 부여하므로 `Hesitation`).

1. Project 창 `Assets/Data/Cards/<테마>`에서 우클릭 → `Create > MoveCute > Card > Basic`. 파일 이름은 `Card_<Id>`.
2. 인스펙터 입력
   - `id`: 소문자 영문 (`sit`). `nameKey` = `card.<id>.name`, `descKey` = `card.<id>.desc`
   - `moves`: 이동 방향 (순서대로 한 칸씩). 카드에는 화살표로 표시되므로 설명문에 쓰지 않는다
   - `effects`: 드롭다운에서 효과 선택 후 값 입력. 모든 이동이 성공했을 때 발동한다
   - `target`: 카드를 낼 때 고르는 대상. 시트의 "적"은 `Unit`, "보드"는 `SelfTile`(내 칸) 또는 `OtherTile`(다른 칸)이다. `SelfTile`은 내 칸 하나만 후보로 띄우고 그 칸(플레이어 그림)을 눌러야 발동한다 (`BattleManager.ChooseTarget`). 카드는 누르자마자 발동하지 않으므로 `None`은 쓰지 않는다 (인스펙터에 경고가 뜬다, `Editor/CardDataEditor.cs`). `Unit`이면 `targetKinds`로 고를 수 있는 종류를 정한다 — 기본은 전부(적·장애물·폭탄), 하나만 고르면 그 종류만 (예: 폭탄만). 후보는 `CardInstance.TargetUnits`가 만든다. 장애물을 고른 카드의 피해 효과는 장애물에 들어가고, HP가 0이 되면 부서진다 (폭탄이면 터짐)
3. `Assets/Resources/Localization/Strings.csv`에 이름·설명 줄 추가
   ```
   card.sit.name,앉기,Sit
   card.sit.desc,적에게 피해를 {damage} 줍니다.,Deal {damage} damage to an enemy.
   ```
   - `{damage}`처럼 중괄호 안에 **효과의 필드 이름**을 쓰면 그 값이 들어간다. 숫자를 문장에 직접 쓰지 않는다 (값을 바꾸면 설명이 틀려짐)
   - 효과 안에 담긴 효과의 값은 점으로 잇는다: `{onBreak.damage}` (이름이 같으면 앞의 효과가 먼저 쓰인다)
   - 쉼표가 들어간 칸은 `"..."`로 감싼다. 엑셀로 저장할 때는 반드시 `CSV UTF-8(쉼표로 분리)` 형식으로 저장한다. 그냥 `CSV`로 저장하면 한글이 깨진다 (콘솔에 에러가 뜬다)
   - 표에 없는 키는 콘솔에 경고가 뜨고, 이름은 에셋 이름으로 대신 보인다
4. 코드에서는 `card.Data.DisplayName` / `card.Data.Description`으로 현재 언어 텍스트를 얻는다. 언어 전환은 메뉴 `MoveCute > Language`.

카드가 하는 일(이동·부가 효과)은 **`CardInstance.Play`**(`Cards/Cards.cs`)에 있다. `BattleContext.PlayCard`는 낼 수 있는지 확인 → 입력 잠금 → 에너지 지불 → 손패에서 빼기 → `Play`(질주면 재사용 횟수만큼 다시 호출) → 묘지/휴지통 보내기(마지막에 한 번) 순서로 진행한다. 사용 중인 카드는 어느 더미에도 없고 `ctx.PlayingCard`에만 있다.

#### 특수 카드 (이동·효과 순서가 기본과 다른 카드)
`CardInstance`를 상속한 `[Serializable]` 클래스를 `Cards/Behaviors/`에 만들고, 카드 에셋의 `behavior` 드롭다운에서 고른다. 에셋은 그대로 `Create > MoveCute > Card > Basic`으로 만든다 (`[CreateAssetMenu]` 필요 없음). 참고용 예시: **`Cards/Behaviors/ExampleComplicateCard.cs`** (이중 충격파: 이동 없이 충격파 2번) + 에셋 `Assets/Data/Cards/_Test/Card_ExampleComplicate.asset`.
- `Play` 재정의: 카드가 하는 일만 넣는다. 에너지 지불·묘지/휴지통 보내기는 `PlayCard`가 하므로 `Play`에서 하지 않는다 (질주면 `Play`가 재사용마다 다시 불린다)
- 흑백 판정을 바꾸려면 `CanPlayFully` 재정의 (기본은 전체 이동 가능 여부)
- `target`이 `OtherTile`일 때 고를 수 있는 칸을 좁히려면 `TargetTiles` 재정의 (기본은 플레이어 칸을 뺀 모든 칸). 예: `Cards/Behaviors/AnyDirectionStepCard.cs` (원하는 방향으로 한 칸 이동 — 인접한 빈 칸만 후보, 에셋 `Card_BombDefuse.asset`)
- 한 칸 이동할 칸은 `pos + dir.ToOffset()` 대신 **`ctx.StepTarget(pos, dir)`**로 구한다 (이동·흑백 판정·후보 칸·경로 미리보기 모두). 경계 이동(세계의 경계)이 켜져 있으면 보드 밖 대신 반대편 끝 칸을 돌려주고, 갈 수 있는지는 `Board.IsPassable`로 따로 본다. 경계를 넘은 한 칸도 그 방향 한 칸 이동으로 친다 (잠금 진행·Pass 효과 그대로, 연출은 `IBattlePresenter.PlayerWrapped`)
- 해금된 잠금 카드는 화살표대로 움직이지 않는다 (`MovePlayer`가 해금 카드가 출처인 이동을 막는다). 이동 자체가 효과인 잠금 카드는 플레이어를 출처로 이동한다. 예: `Cards/Behaviors/DistanceMoveCard.cs` (축지법: 원하는 방향으로 거리 N 이동, 재사용 때는 다시 고르고 취소 가능, 에셋 `Lock/Card_EarthShrink.asset`)
- public 필드는 에셋의 `behavior` 아래에서 조정하고, 설명문에 `{repeat}`, `{shockwave.damage}`처럼 쓸 수 있다
- 전투 중 상태 필드에는 `[NonSerialized]`를 붙인다. 카드 한 장마다 복사되므로 다른 카드와 공유되지 않는다. 단, 복사는 얕은 복사라 효과 같은 참조 필드는 공유된다 (효과에 상태를 두지 않는 규칙과 같음)
- 카드는 `new CardInstance`로 만들지 않고 `cardData.CreateCard()`로 만든다 (behavior 하위 클래스로 만들어진다)

### 새 효과
```csharp
[Serializable]
public class HealEffect : Effect
{
    public int amount = 3;

    public override async Awaitable Execute(BattleContext ctx, EffectSource src, EffectTarget target)
    {
        await ctx.SomeApi(src, amount);
    }
}
```
`[Serializable]` + 기본 생성자가 있으면 인스펙터 드롭다운(SubclassPicker)에 자동으로 나온다.

**효과는 비슷한 것끼리 한 파일에 모은다.** 드롭다운은 효과를 정의된 파일별로 묶어 보여 준다 (`BasicEffects ▸ DamageEffect`, `BombEffects ▸ BombExplosionEffect`). 파일에 효과가 하나뿐이면 묶지 않고 바로 보인다. 맨 위 검색창에 이름 일부를 쳐서 찾을 수도 있다.
- 기존 묶음에 맞으면 그 파일에 추가한다: `BasicEffects.cs`(피해·드로우·에너지·키워드 등 기본), `BombEffects.cs`(폭탄 폭발·설치·발동)
- 새 묶음이 필요하면 `<주제>Effects.cs` 파일을 만든다. 효과는 ScriptableObject가 아니라서 한 파일에 여러 개 있어도 된다
- 효과 클래스를 다른 파일로 옮겨도 에셋은 깨지지 않는다 (에셋은 네임스페이스+클래스 이름으로 저장). **대신 네임스페이스 `MoveCute`와 클래스 이름은 바꾸지 않는다.** 바꾸면 그 효과를 쓰던 에셋에서 효과가 사라진다
- 같은 드롭다운이 키워드(`CardKeyword`)와 특수 카드(`behavior`) 선택에도 쓰인다. 묶는 규칙은 같다

**참고용 예시: `Effects/ShockwaveEffect.cs`** (충격파). 새 효과는 이 파일을 복사해서 시작한다. 주석에 정리된 것:
- 숫자는 public 필드 → 인스펙터에서 조정, 설명문에 자동 반영
- 다른 효과를 담는 필드(`[SerializeReference, SubclassPicker] List<Effect>`)로 "무엇을 할지"를 기획자가 조합
- 대상 목록은 `ToList()`로 복사해 두고 돈다 (await하는 동안 원본이 바뀜)
- await 뒤에는 상황이 바뀌었을 수 있으니 다시 확인한다 (연쇄 폭발로 이미 부서진 장애물 등)
- **효과 필드에 전투 중 상태를 저장하지 않는다.** 효과 객체는 에셋에 하나뿐이라 모든 복사본·전투가 공유한다
- **피해량 계산에서 소수점이 나오면 항상 내림한다** (배율 1.5 × 피해 3 = 4.5 → 4)

### 새 유물
유물 에셋은 `Assets/Data/Relics` 아래 카드와 같은 테마 폴더에 둔다: `Bomb`(폭탄) · `Dash`(질주·재사용) · `Hesitation`(주저) · `Lock`(잠금) · `Neutral`(테마 키워드 없음 — HP·드로우·순간이동 등) · `Trash`(휴지통·삭제) · `_Test`(테스트·예시용, 실제로 장착하지 않음). 파일 이름은 `Relic_<Id>`.

- **단순한 유물** (시점 + 효과): 코드 없이 `Create > MoveCute > Relic > Basic` 에셋에서 `trigger`와 `effects`만 고른다.
  - `trigger`: 전투 시작 · 턴 시작 · 턴 종료 · 카드 사용 · 플레이어 이동 · 마지막 턴 종료 · 카드 재사용 · 카드 삭제(휴지통으로 감) · 카드 해금
  - 카드 시점(사용·재사용·삭제·해금)은 그 카드를 효과 대상(`target.Card`)으로 넘긴다. 예: 칭찬 스티커 = 해금 + `MoveTargetCardEffect`(버린 더미에 있으면 뽑을 더미 맨 위로)
- **N번마다 발동하는 유물**은 `Create > MoveCute > Relic > Counting`(`CountingRelicData`)에서 `trigger`와 `threshold`를 고른다 (코드 없음). 예: 캐스트 퍼즐(해금 2번마다 1장), 독수리 깃털(재사용 5번마다 에너지 1)
- **조건·누적 상태가 필요한 유물**: `RelicData`와 `Relic`을 함께 상속해 `Relics/Special/`에 둔다. 참고용 예시: **`Relics/Special/PedometerRelicData.cs`** (만보기: 한 턴에 N칸 이동하면 발동)
  - `RelicData` 하위 클래스는 ScriptableObject라서 **파일 하나에 하나**, 파일 이름 = 클래스 이름 (`XxxRelicData.cs`). 같은 파일에 짝이 되는 `XxxRelic`을 함께 둔다
  - `RelicData` 하위 클래스: 조정할 숫자 필드 + `CreateRelic()` 재정의. 메뉴는 `[CreateAssetMenu(menuName = "MoveCute/Relic/<이름>")]`로 `Relic` 아래에 둔다
  - `Relic` 하위 클래스: `Bind`에서 `ctx.Events` 구독, 상태 보관. Relic은 런 내내 유지되므로 전투마다 초기화할 값은 `Bind`에서 초기화
  - 발동 시 할 일은 에셋의 `effects`를 `Fire(ctx)`로 실행 → 기획자가 조정 가능
- 트리거 `LastTurnEnd`는 제한 턴의 마지막 턴이 끝날 때, 장애물의 마지막 턴 처리(폭탄 폭발) **직전**에 발동한다. 여기서 놓은 폭탄도 같이 터진다 (예: `Assets/Data/Relics/Bomb/Relic_LastTurnChainBomb.asset`)
- 효과를 실행하지 않고 다른 효과가 찾아 읽는 유물도 있다: `Relics/Special/BombDamageRelicData.cs` (폭탄 기본 피해 +`bonus`, `BombExplosionEffect`가 `ctx.Run.Relics`에서 찾는다), `Relics/Special/FreeTeleportRelicData.cs` (제트팩: `ctx.TeleportHpCost`가 0), `Relics/Special/RewardHealingBonusRelicData.cs` (수상한 송곳니: 회복 보상 +%, 내림)
- 누적 수치가 있는 유물은 `ICountingRelic`(`Counter`/`Threshold`)을 구현한다. 전투 화면은 아이콘 오른쪽 아래에 `DisplayValue`를 보여 준다 (기본은 쌓인 수, `CountingRelicData.showRemaining`이면 발동까지 남은 수). 디버그 창(`MoveCute > Debug > Relic Toggle`)에도 보인다. 예: 채찍(`HesitationCountRelicData`), `CountingRelicData`
- 한 번 쓰고 끝나는 유물은 `Relic.Spent`를 재정의한다. 전투 화면이 아이콘을 흑백으로 그린다. 예: 기계 심장(`LethalGuardRelic.Used`)
- 플레이어가 잃는 HP를 바꾸는 유물은 `IPlayerHpLossModifier`(합·곱), 죽음을 버티는 유물은 `IPlayerLethalGuard`를 구현한다. 계산 순서는 [7. 피해 계산 공식](#7-피해-계산-공식). 예: 두꺼운 패딩(`HpLossReductionRelicData`), 기계 심장(`LethalGuardRelicData`)
- 카드 효과만 한 번 더 내려면 `ctx.ReplayCardEffects(src, card, target)` (에너지·더미 이동·재사용 이벤트 없음, 카드 이동 막힘). 예: 이온 음료(`ReplayAfterReusesRelicData`, `CardResolved` 이벤트 = 재사용까지 모두 끝난 직후)
- 전투에서 이긴 뒤 HP를 회복하는 유물은 `BattleEnd` 이벤트에서 `ctx.HealAfterBattle(src, amount)`를 쓴다 (전투가 끝난 뒤에도 동작). 예: `Relics/Special/BattleEndHealRelicData.cs` (자가수리키트)
- 비용 없는 순간이동은 `ctx.TeleportFree(src, pos)` (에너지·HP·턴당 순간이동 횟수를 쓰지 않음, 도착은 보통 순간이동과 같이 `PlayerMoved` + Arrive). 칸을 고르게 하려면 효과 `TeleportToChosenTileEffect` (지금 칸도 후보, 취소하면 그대로). 예: 빙고판 `Neutral/Relic_BingoBoard.asset` = 전투 시작 + 이 효과 → 첫 턴 적 예고 전에 시작 칸을 고른다
- 장착은 씬의 `BattleManager.relics`. 이름·설명 키는 `relic.<id>.name` / `relic.<id>.desc`이고, 설명문에는 유물 에셋의 필드(`{steps}`)와 effects 안 필드(`{count}`)를 쓸 수 있다.

### 새 버프 (카드가 거는 "이번 전투 동안" 효과)
버프 = **이번 전투에만 붙는 유물 + 수치**. 버프 정의는 유물 에셋(`RelicData`와 하위 클래스)을 그대로 쓰고 `Assets/Data/Buffs`에 둔다. 파일 이름은 `Buff_<Id>`, 이름·설명 키는 `buff.<id>.name` / `buff.<id>.desc`.

- 카드에서는 `GrantBuffEffect`(`buff`, `stacks`, `stackable`)로 건다 → `ctx.GrantBuff`. 처음이면 버프를 만들어 `Bind`(이벤트 구독)하고, 이미 있으면 `stackable`일 때만 수치(`Relic.Stacks`)를 더한다. 걸린 버프는 `ctx.Buffs`에 있다
- **수치가 0이 되면 버프가 사라진다** (기본). 수치는 직접 바꾸지 말고 `ctx.AddBuffStacks`로 바꾼다 → 0이면 `ctx.RemoveBuff`. 0이어도 남아야 하는 버프만 `Relic.RemoveAtZeroStacks`를 false로 재정의한다. 수치가 줄지 않는 버프는 전투가 끝날 때 사라진다
- 사라진 버프는 `Enabled`가 꺼진다 (이벤트 구독은 남음). 그래서 하위 클래스의 반응도 유물처럼 `Enabled`부터 확인한다
- **"이번 전투 동안 ~할 때마다 ~"**는 코드 없이 유물처럼 `trigger` + `effects`로 만든다. 예: `Buff_FruitOfEffort` (노력의 결실 = 카드 해금 시점 + `MoveTargetCardEffect` 뽑을 더미 → 손패)
- 수치를 쓰거나 조건이 있는 버프는 유물처럼 하위 클래스를 만든다. 예: `Relics/Special/CounterBuffData.cs` (카운터: `EnemyActsOnPlayerTile` 이벤트 = 턴 종료 때 적 예고가 내 칸에서 발동하기 직전, 수치 = 쌓인 카운터 수, 반격 한 번에 수치를 모두 써서 피해 × 수치를 주고 사라짐)
- 카드 설명문에서 버프 에셋의 값은 점으로 이어 쓴다: `{buff.damage}`
- 규칙(이동 판정·피해 계산)을 바꾸는 버프는 이벤트로는 안 된다 — 인터페이스를 구현하고, 계산하는 쪽이 `ctx.Modifiers<인터페이스>()`(켜진 런 유물 + 버프)로 묻게 한다. 예: `Relics/Special/WorldsEdgeBuffData.cs` (세계의 경계: `IEdgeWrapRule` 경계 이동 + `IDealtDamageModifier` 카드 피해 감소, `Bind`는 비워 둠)
- 기존 MOVE CUTE·의욕 상실·꽃단장은 아직 상태(`Status`) 방식이다. 플레이어 버프는 아직 전투 화면에 표시되지 않는다

### 새 적
적은 **코드로 만든다.** 적 한 종류 = `Enemies/` 아래 파일 하나. 참고용 예시: **`Enemies/GravekeeperData.cs`** (묘지기) + 에셋 `Assets/Data/Enemies/Enemy_Gravekeeper.asset`.

한 파일에 두 클래스를 만든다:
- `XxxData : EnemyData` — 기획자가 조정할 숫자·참조(피해량, 장애물 에셋 등)를 필드로 둔다. `CreateEnemy()`에서 아래 클래스를 돌려준다. **파일 이름은 이 클래스 이름과 같아야 한다**
- `Xxx : Enemy` — 전투 중 행동. 필수는 `PlanIntent` 하나

```csharp
protected override IntentData PlanIntent(BattleContext ctx)
{
    var intent = new IntentData();
    intent.AddTile(ctx.Player.Pos, TileTrigger.TurnEndStanding, new GainMoraleEffect { amount = data.prayMorale });
    if (ctx.Turn % 2 == 1) intent.AddTurnEnd(new PlaceObstacleEffect { obstacle = data.tombstone });
    return intent;
}
```
- `PlanIntent`는 턴 시작에 **이번 턴 행동**을 정한다. 타일 효과는 바로 그 턴에 타일에 깔리고(타일을 누르면 왼쪽 패널에 설명, 빈 곳 클릭·우클릭·ESC로 닫힘), 턴 종료 행동은 그 턴이 끝날 때 실행된다(`Enemy.CurrentIntent`). 보드·플레이어 위치·사기·턴 수를 읽어 판단만 하고 상태는 바꾸지 않는다. 타일 배치·UI 공개·턴 종료 실행은 `Enemy` 기본 구현이 한다
- 예고 설명문은 `Effects/EffectText.cs`가 `Strings.csv`에서 만든다: 발동 조건 `trigger.<이름 소문자>.desc`, 효과 `effect.<효과 이름에서 Effect를 뺀 소문자>.desc`({필드}에 효과 값), 상태를 얻는 효과 `status.<id>.gain`, 상태 용어 설명 `status.<id>.desc`. 새 적 효과를 만들면 이 줄도 추가한다 (없으면 클래스 이름이 보인다)
- 좌표를 박아 두지 말고 `ctx.Board`, `ctx.Player.Pos`에서 계산한다 (보드 크기가 막마다 다르다). 보드 좌표는 (0,0)이 왼쪽 아래, y가 위로 증가
- 타일 `trigger`: `Pass` 지나갈 때(도착 포함) / `Arrive` 이동이 끝나 도착할 때 / `TurnEndStanding` 그 칸에 서 있는 채로 턴이 끝날 때. 기획 문서의 색으로는 노랑 = `Pass`, 파랑(멈췄다면) = `Arrive`, 빨강 = `TurnEndStanding`. `Arrive`는 질주 재사용 사이에도 발동하고, 카드 부가 효과보다 먼저 발동한다
- 턴마다 정해진 칸에 패턴을 거는 적의 예시: **`Enemies/ZombieData.cs`** (좀비: 턴 번호로 패턴을 고르고, 줄 수는 보드 가장자리에서 센다)
- 적 예고에 넣는 효과는 `Effects/EnemyEffects.cs`에 모은다. "적이 ~을 얻습니다"처럼 효과를 낸 적 자신이 대상이면 `EnemyEffectSource.Of(src)`로 찾는다 (타일 효과로 발동해도 그 타일을 건 적이 나온다). 예: `PainImmunityEffect`(무통증, `BasicEffects.cs`), `AddStatusToSelfEffect`(그 밖의 상태), `MultiplyMoraleEffect`(사기 2배)
- 예고와 별개로 전투 상황에 반응하려면 `Bind`에서 `ctx.Events`를 구독한다 (예: `ctx.Events.ObstacleDestroyed.Add(o => ...)`. 유물 `Relics/Special/PedometerRelicData.cs`의 Bind와 같은 방식)
- 예고로 표현이 안 되는 행동은 `DeclareIntent` / `OnTurnEnd`를 재정의한다. 단, 플레이어가 미리 볼 수 있게 가능하면 예고(`IntentData`)에 담는다
- 효과가 부족하면 [새 효과](#새-효과)를 만든다

에셋 만들기: `Assets/Data/Enemies`에서 우클릭 → `Create > MoveCute > Enemy > (적 이름)`. 파일 이름은 `Enemy_<Id>`. `id`는 소문자 영문, `nameKey` = `enemy.<id>.name`, `startMorale`은 시작 사기 (카드 피해로 깎고, 제한 턴이 끝나면 남은 사기만큼 플레이어가 피해를 입는다), `turnLimit`은 이 적과의 제한 턴 (0 = 씬의 기본값). `Strings.csv`에 이름 줄을 추가하고, 전투에 넣는 곳은 씬의 `BattleManager.enemy`.

### 새 장애물
장애물 한 종류 = `ObstacleData` 에셋 한 개. 예시:
- `Assets/Data/Obstacles/Obstacle_Tombstone.asset` (묘비: 효과 없이 칸만 막는 가장 단순한 형태)
- `Assets/Data/Obstacles/Obstacle_Bomb.asset` (폭탄: HP가 0이 되거나 마지막 턴이 끝나면 파괴되고, 파괴될 때 효과가 나간다)
- `Assets/Data/Obstacles/Obstacle_ChainBomb.asset` (연계 폭탄: 폭탄과 같고, 남은 다른 장애물 하나마다 피해를 한 번 더 준다. `lastTurnPriority` 1이라 폭탄보다 먼저 터진다)
- `Assets/Data/Obstacles/Obstacle_ArtBomb.asset` (예술 폭탄: 폭탄과 같고, 남은 다른 장애물 하나마다 피해량이 1.5배씩 곱해진다. `lastTurnPriority` 2라 가장 먼저 터진다)

폭탄은 `isBomb`을 켜고, `onDestroyed`에 `BombExplosionEffect`(`Effects/BombEffects.cs`)를 넣는다. 일반·연계·예술 폭탄이 모두 이 효과 하나를 쓴다.
- 기본 피해 = `damage` + 장착한 폭탄 피해 유물(`Relics/Special/BombDamageRelicData.cs`)의 `bonus` 합
- `hitPerOtherObstacle`: 켜면 남은 다른 장애물 하나마다 한 번 더 (연계)
- `multiplierPerOtherObstacle`: 남은 다른 장애물 하나마다 곱하는 값 (예술 1.5). 유물 보너스를 더한 뒤 곱하고, 소수점은 내림
- "남은 다른 장애물"은 폭발 순간 보드에 있는 장애물이다. 자신과 앞서 터진 폭탄은 이미 빠져 있다
- 거리는 이동 기준이다 (상하좌우 한 칸 = 1, 대각선 = 2, `Board.Distance`). 폭탄 관련 효과: `PlaceObstacleInRangeEffect` (거리 N 이내 빈 칸을 골라 설치, 취소하면 생략), `DetonateBombsInRangeEffect` (거리 N 이내 폭탄 모두 발동, 마지막 턴과 같은 순서 `Obstacle.InExplosionOrder`), `OnLastTurnEndEffect` (안의 효과를 이번 전투의 마지막 턴 종료 때 실행하도록 예약)
- 폭탄 카드에는 분류 키워드 `Keyword_Bomb`(연계 폭탄 카드는 `Keyword_ChainBomb`도)을 붙인다. 동작은 없고 툴팁 설명과 "폭탄 카드" 조건에 쓴다

1. Project 창 `Assets/Data/Obstacles`에서 우클릭 → `Create > MoveCute > Obstacle > Basic`. 파일 이름은 `Obstacle_<Id>`.
2. 인스펙터 입력
   - `id`: 소문자 영문 (`bomb`). `nameKey` = `obstacle.<id>.name`, `descKey` = `obstacle.<id>.desc` (비워 두면 설명 없음. 문구의 `{damage}`는 `onDestroyed` 효과의 값). 카드 키워드로도 설명할 장애물이면 `Assets/Resources/ObstacleCatalog.asset`에 넣는다
   - `hp`: 이 값만큼 피해를 받으면 부서진다
   - `isBomb`: 폭탄이면 켠다 (폭탄 지정 카드·폭탄 유물이 이 값으로 찾는다)
   - `onDestroyed`: 부서질 때 실행할 효과. 효과의 대상 타일은 장애물이 있던 칸이다
   - `onLastTurnEnd`: 제한 턴의 마지막 턴이 끝났을 때 아직 남아 있으면 실행할 효과
   - `destroyOnLastTurnEnd`: 켜면 마지막 턴이 끝날 때(`onLastTurnEnd` 다음) 파괴된다. 파괴이므로 `onDestroyed`가 발동하고 칸에서 사라진다 (폭탄). 앞의 폭발로 이미 부서진 장애물은 건너뛴다
   - `lastTurnPriority`: 마지막 턴 종료 시 처리 순서. 높을수록 먼저 (예술 폭탄 2, 연계 폭탄 1, 폭탄·묘비 0). 같으면 보드 읽는 순서 — 위쪽 줄부터, 줄 안에서는 왼쪽부터 (3x3 넘패드 기준 7 8 9 4 5 6 1 2 3, `Board.ReadingOrderKey`). 보드 크기가 바뀌어도 같은 규칙
3. `Strings.csv`에 이름 줄 추가
   ```
   obstacle.bomb.name,폭탄,Bomb
   ```
4. 장애물은 `PlaceObstacleEffect`로 놓는다.
   - 적: 적 코드에서 `PlaceObstacleEffect`로 놓고, 적 Data 에셋의 장애물 필드에 이 에셋을 끌어다 놓는다 (묘지기의 `tombstone`)
   - 카드: 이동하며 떠난 칸마다 남기려면 `behavior`에서 `ObstacleTrailCard`(`Cards/Behaviors/ObstacleTrailCard.cs`)를 고르고 `obstacle`에 에셋을 넣는다 (`Assets/Data/Cards/Bomb/Card_CatchMe.asset` 나 잡아봐라: ← 이동 + 질주, 떠난 칸마다 폭탄). 이동 후 플레이어 주변에서 고른 칸에 놓으려면 `effects`에 `PlaceObstacleInRangeEffect`를 넣는다 (`Card_Bomb.asset`: → 후 거리 1 / `Card_ChainBomb.asset`: →↓ 후 거리 2). 이동 전에 아무 칸이나 고르게 하려면 `target`을 `OtherTile`로 하고 `effects`에 `PlaceObstacleEffect`를 넣는다
   - 이동 중 칸마다 무언가 하려면 `ctx.MovePlayerAlong(src, moves, onStep)`의 `onStep(떠난 칸, 도착한 칸)`을 쓴다

   장애물은 칸을 막고, `ShockwaveEffect` 같은 효과로 피해를 줘서 부순다. 폭탄의 폭발은 대상 유닛이 없으면 무작위 적에게 피해를 준다.

   두 칸의 내용물(장애물·플레이어)을 맞바꾸려면 `ctx.SwapTiles(src, a, b)`를 쓴다 (재배치, 효과 `SwapTileContentsEffect`). 타일 효과는 칸에 남고, 플레이어가 옮겨져도 이동으로 치지 않는다 (잠금 진행·`PlayerMoved`·Pass 없이 도착 칸의 Arrive만). 연출은 `IBattlePresenter.TilesSwapped`.

### 효과 도중 플레이어 선택
```csharp
var card = await ctx.ChooseCard(ctx.Piles.Hand.ToList(), "버릴 카드 선택");
if (card == null) return;   // 취소 또는 후보 없음
await ctx.DiscardCard(card);
```
예시: `Effects/BasicEffects.cs`의 `DiscardChosenCardEffect`.

### 연출 (UI 담당)
`IBattlePresenter`를 구현한 MonoBehaviour를 만들어 `BattleManager.presenter`에 넣는다. 필요한 함수만 구현하면 되고 나머지는 즉시 끝난다.
- 애니메이션이 끝날 때 완료되는 `Awaitable`을 반환하면 로직이 그만큼 기다린다 (`AwaitableCompletionSource` 활용).
- **메서드는 public이고 시그니처가 정확히 같아야 한다.** 다르면 경고 없이 기본 구현이 쓰인다.
- 호출 시점에 상태는 이미 바뀌어 있다. ctx를 읽어서 그리기만 하고, ctx의 상태 변경 함수는 부르지 않는다.

### 연출에서 DOTween 쓰기

DOTween(`Assets/Plugins/Demigiant`)이 설치되어 있다. 트윈을 `.ToAwaitable()`로 바꿔 반환하면 로직이 트윈이 끝날 때까지 기다린다 (`Presentation/TweenAwaitable.cs`).

```csharp
public Awaitable Damaged(Unit target, int amount) =>
    ViewOf(target).DOPunchScale(Vector3.one * 0.2f, 0.25f).ToAwaitable();

public async Awaitable PlayerStepped(Vector2Int from, Vector2Int to)
{
    await playerMarker.DOMove(TilePos(to), 0.15f).ToAwaitable();
    await tileOf[to].DOPunchScale(Vector3.one * 0.1f, 0.1f).ToAwaitable();   // 순서대로
}
```

- 여러 트윈을 동시에 돌리고 전부 기다리려면 `DOTween.Sequence()`에 `Join`으로 묶어서 시퀀스 하나를 `ToAwaitable()` 한다.
- 트윈이 `Kill`되어도 완료로 처리되므로 로직이 멈춰 버리지 않는다. 대신 **`SetLoops(-1)` 같은 무한 트윈은 반환하지 않는다** (영원히 기다리게 됨).
- 뷰 오브젝트가 파괴될 수 있으면 `SetLink(gameObject)`를 붙인다 (파괴 시 Kill → 완료).
- 연출이 없는 함수는 구현하지 않으면 된다 (기본 구현 = 즉시 완료).

## 6. UI 없이 테스트

- `BattleContext`를 presenter·input 없이 만들면 연출은 즉시 끝나고(`NullBattlePresenter`), 선택은 첫 후보로 자동 결정된다(`AutoPlayerInput`). 이 상태에서는 전투 전체가 한 프레임에 끝까지 돈다.
- `BattleManager`의 OnGUI 디버그 패널은 `DebugPlayerInput`을 써서 선택을 버튼으로 받는다.

## 7. 피해 계산 공식

```
최종 피해 = 내림( (기본 피해 + 합연산) × 공격 측 곱 × 피격 측 곱 )
```

1. **합연산**: 기본 피해에 고정 보너스를 더한다 (폭탄 피해 유물 +n 등).
2. **공격 측 곱연산**: 공격하는 쪽 배율 (예술 폭탄 1.5^k 등). 유물·버프가 주는 배율은 `IDealtDamageModifier`로 만들고 `BattleContext.DealtDamageMultiplier`가 곱한다 (세계의 경계: 카드 피해 ×0.8, 어떤 피해에 적용할지는 구현이 `src`·`target`으로 정함).
3. **피격 측 곱연산**: 맞는 쪽 상태 (주저 등). 여러 개면 서로 곱한다. `BattleContext.TakenDamageMultiplier`.
4. **내림은 마지막에 한 번만** 한다. `BattleContext.CalculateDamage`.

- 효과에서 소수점을 직접 버리지 않는다. 1·2단계는 `Damage`(`Effects/Damage.cs`)에 담아 `ctx.DealDamage(src, unit, damage)`로 넘긴다.
  ```csharp
  var damage = new Damage(baseDamage).Add(bonus).Multiply(1.5m);
  await ctx.DealDamage(src, unit, damage);
  ```
- 정수 피해만 주는 효과는 지금처럼 `ctx.DealDamage(src, unit, 6)`을 써도 같은 공식을 거친다.
- 계산은 `decimal`로 한다. `float`/`double`은 20 × 1.15 = 22.999…처럼 내림에서 1이 빠질 수 있다.
- **플레이어가 잃는 HP**는 위 공식 다음에 `BattleContext.LosePlayerHp`를 한 번 더 지난다. 피해(`DamagePlayer`)와 순간이동 비용이 모두 이 길을 쓴다.
  1. 유물의 합과 곱(`IPlayerHpLossModifier`)을 따로 모아 `(양 + 합) × 곱`. 장착 순서와 무관하다. 곱으로 바뀐 양은 소수점을 버린다 (두꺼운 패딩 10%: 15 → 감소 1.5를 버려 1 → 14)
  2. 그래도 HP가 0 이하가 되면 버티기 유물(`IPlayerLethalGuard`, 기계 심장)에 마지막으로 묻는다
- 적의 주저 배율 = 1 + 수치 × 5% × (1 + 주저 효과 증가%). 주저 효과 증가% = 플레이어의 주저 효과 증가 버프 수치 × 20 + `HesitationEffectBonusPercent`. 플레이어의 주저 배율 = 1 + 수치 × 5%. 둘 다 턴이 지나도 줄지 않는다. 수치는 `HesitationPercentPerStack`, `HesitationBoostPercentPerStack` 상수에서 조정한다. 상태 ID는 `StatusIds.Hesitation`이다.
- 무통증(`PainImmunityEffect`)은 적에게 부여하는 비중첩 상태다. 피해 후 사기가 남아 있으면 1 회복하고, 턴 종료 반응이 모두 끝나면 제거한다.
- 긴장감(`TensionEffect`)은 플레이어에게 부여하는 중첩 상태다. 턴 시작마다 플레이어와 사기가 남은 적에게 각각 긴장감 수치만큼 주저를 부여한다. 긴장감에 의한 주저는 의욕 상실과 채찍을 발동하지 않으며 전투 동안 지속한다.
