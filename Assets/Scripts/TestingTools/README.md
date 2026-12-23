# 테스트 도구 (TestingTools)

전투를 빠르게 시험해 보기 위한 개발용 도구. 게임 기능이 아니므로 출시 전에 통째로 지울 수 있게 모아 두었다.

## 쓰는 법

| 메뉴 | 하는 일 |
|---|---|
| MoveCute > Debug > Testing Tools | 순서대로 뽑기, 덱 프리셋 사용, 모든 유물 넣기(꺼진 상태), 보드 크기(자동/3x3/4x4/5x5), 에너지·턴·내 HP·적 사기 무한, 새 런 시작, 전투 다시 시작, 즉시 승리 |
| MoveCute > Debug > Deck Builder | 덱 프리셋 만들기·편집 (카드를 끌어 놓아 추가·순서 변경, 더블클릭 추가, ×N 묶음, −/+ 장수). 플레이 중엔 카드를 손패·뽑을 카드 맨 위에 바로 넣기 |

- 체크 상태는 이 PC의 EditorPrefs(`MoveCute.Test.*`)에 저장된다. 씬은 건드리지 않는다. 빌드에서는 모두 꺼져 있다.
- 무한 옵션은 플레이 중 바로 적용된다. 순서대로 뽑기·보드 크기는 다음 전투부터([전투 다시 시작]으로 지금 런 그대로 바로 볼 수 있다), 덱 프리셋·모든 유물 넣기는 새 런부터 적용된다.
- [전투 다시 시작]의 적은 이긴 전투 수(`RunState.BattlesWon`)로 정해지는 지금 차례의 적이다. 전투 도중 다시 시작하면 같은 적과, 이긴 뒤 보상 화면에서 다시 시작하면 다음 적과 싸운다. 화면의 전투 번호(N / 6)는 다시 시작해도 늘지 않는다.
- [즉시 승리]는 남은 적 사기를 모두 깎고 바로 이긴다. 보상 화면을 볼 때 쓴다. "모든 유물 넣기"를 켜 두면 이미 다 가진 것이라 유물 보상이 나오지 않는다.
- 덱 프리셋 에셋은 `Assets/Data/TestingTools/Decks`에 생긴다. 이름은 Project 창에서 바꾼다.

## 파일

| 위치 | 내용 |
|---|---|
| `Assets/Scripts/TestingTools/BattleTestOptions.cs` | 옵션 값, 새 런 때 덱·유물 바꾸기 (OnNewRun) |
| `Assets/Scripts/TestingTools/DeckPreset.cs` | 덱 프리셋 ScriptableObject |
| `Assets/Scripts/TestingTools/BattleContext.Testing.cs` | 테스트 전용 BattleContext 함수 (ApplyTestOptions, TestAddCardToHand, TestAddCardToDrawTop, TestWin) |
| `Assets/Scripts/TestingTools/Editor/TestingToolsWindow.cs` | Testing Tools 창, 옵션 저장·불러오기 (TestingToolsPrefs) |
| `Assets/Scripts/TestingTools/Editor/DeckBuilderWindow.cs` | Deck Builder 창 |
| `Assets/Data/TestingTools/` | 덱 프리셋 에셋 |

## 게임 코드에 넣은 줄 (모두 `// [TestingTools]` 표시)

각 줄은 **한 줄을 통째로 지우면 원래 코드로 돌아가도록** 넣었다.

| 파일 | 함수 | 하는 일 |
|---|---|---|
| `Battle/BattleContext.cs` | 생성자 | 보드 크기 고정 |
| `Battle/BattleContext.cs` | StartBattle | 순서대로 뽑기 (섞는 대신 뒤집기) |
| `Battle/BattleContext.cs` | Teleport | 에너지 무한 |
| `Battle/BattleContext.cs` | EndTurn | 턴 수 무한 |
| `Battle/BattleContext.Cards.cs` | SpendEnergy | 에너지 무한 |
| `Battle/BattleContext.Units.cs` | ChangeMorale, DealDamage | 적 사기 무한 |
| `Battle/BattleContext.Units.cs` | LosePlayerHp | 내 HP 무한 |
| `Battle/BattleManager.cs` | NewRun | 덱 프리셋·모든 유물 넣기 (OnNewRun) |
| `UI/BattleScreenUI.Layout.cs` | 남은 턴 표시 | 턴 수 무한일 때 ∞ (2줄) |

## 지우는 법

1. 폴더 두 개를 지운다: `Assets/Scripts/TestingTools`, `Assets/Data/TestingTools` (.meta 포함)
2. 게임 코드에서 `[TestingTools]`가 들어간 줄을 모두 지운다.
   ```bash
   grep -rn "\[TestingTools\]" Assets/Scripts
   ```
3. Unity에서 컴파일 에러가 없는지 확인한다.
4. (선택) 각 PC의 EditorPrefs에 `MoveCute.Test.*` 키가 남지만 쓰이지 않으므로 그대로 둬도 된다.
