# TFT 게임 진행 알고리즘 프로토타입

Unity 6 / C#. 스킬을 제외하고 운영과 기본 공격 전투를 연결한 개발용 프로토타입입니다.

현재 규칙은 `PrototypeRules-1.1-items-traits-no-skills`이며 `OriginalVerified=false`입니다. 테스트용 기물 15종, 전투 효과가 연결된 특성 3종, 아이템 재료 5종·조합 15종, 생성형 적 편성 10라운드를 사용합니다. TFT 세트 13의 전체 챔피언·특성·아이템·30라운드를 구현한 상태는 아닙니다.

## Unity 실행

1. Unity Hub에서 이 폴더(`fake_tft`)를 Unity **6000.3.23f1**로 엽니다.
2. `Assets/Scenes/SampleScene.unity`를 열고 Play를 누릅니다.
3. 상점에서 기물을 구매한 뒤 대기석 기물 위에서 **좌클릭을 누른 채** 아래 네 줄의 육각 타일로 끌고 가 버튼을 놓습니다.
4. 같은 성급·종류 세 개는 자동 합성됩니다. 다른 기물 위에 드롭하면 서로 교환합니다. 영역 밖 드롭·Escape·포커스 상실은 취소됩니다.
5. `전투 시작`으로 전투를 시작합니다. 기본 공격과 이동 후 정산되고 다음 준비 단계로 넘어갑니다.
6. 기물을 드래그하면 오른쪽에 판매 영역과 판매가가 나타납니다. 그곳에 놓으면 판매합니다. 하단에서 새로고침·상점 잠금·경험치 구매를 사용할 수 있습니다.
7. 우측 상단 `설정`에서 일시 정지·배속·새 게임/시드·기록 보기를 사용할 수 있습니다.
8. 왼쪽 아이템 보관함의 재료를 **기물 위로 드래그**하면 장착합니다. 장착한 재료와 조합할 수 있으면 자동 완성됩니다. 보관함의 다른 재료 위에 놓아도 조합됩니다.
9. 기물당 최대 3개를 장착합니다. 판매하면 장비가 반환됩니다. 작은 장비 아이콘이나 보관함 아이템에 마우스를 올리면 효과를 확인할 수 있습니다.

화면은 검정 배경과 실제 육각 타일, 하단 대기석/상점, 좌측 특성으로 구성됩니다. 빈칸 문구·기물 ID·개발용 상시 로그는 필드에서 제거했습니다. 1600×1000 기준으로 화면 비율을 유지하며 크기를 조정하고, 좌표 판정에도 같은 변환을 사용합니다.

## 구현 범위

- 레벨별 가중치 상점, 잔여 복사본 추첨과 5칸 예약, 리롤 반환, 상점 잠금
- 구매·판매·연쇄 합성·보드/대기석 이동과 교환·경험치·레벨업
- 실패한 명령 전체 취소, 오래된 상태 버전/상점 ID 거절, 풀과 소유·위치 불변식
- Dictionary/HashSet에 의한 중복 없는 특성 인원 및 단계 계산
- 육각 좌표와 BFS, 사거리 내 빈칸 탐색, 타겟 유지와 재탐색, 이동 충돌 방지
- 기본 공격, 방어력, 성급/특성 능력치, 가상 시간과 안정적 최소 힙, 동시 피해 일괄 처리
- 준비 편성과 전투 복제 분리, 수입·이자·연속 승패·고정 골드 보상, 목숨·승패 종료
- 시드에 따른 재현, 상점/적 생성 난수 분리, 사건 로그와 검증 도구
- 인스턴스 단위 아이템 보관·조합·장착·판매 반환·합성 승계·재료 수량 보존
- 상징 특성 집계, 수호자 시작 보호막, 타격대 추가 피해, 사수 공속/거리 보너스
- 공격 중첩·임계값 보호막/강화·화상·반사·주기 효과·일시 강화 만료

스킬, 마나, 소환·변신, 원본 전체 콘텐츠 연결, 저장/리플레이, 최종 그래픽은 아직 구현하지 않았습니다. 현재 특성과 아이템 효과는 시험용 규칙이며 원본 전체 재현을 의미하지 않습니다. 범위와 수치는 `Documentation/아이템과_특성.md`에 정리했습니다.

## 소스와 확장

| 위치 | 역할 |
| --- | --- |
| `Assets/Scripts/Core/Definitions.cs` | 시험용 콘텐츠·규칙·난수. 원본 데이터 적재 계층으로 확장할 지점 |
| `Assets/Scripts/Core/GameState.cs` | 소유 기물·상점·세션 상태·시너지 집계 |
| `Assets/Scripts/Core/GameSession.cs` | 명령 계획/검증/일괄 반영, 운영과 정산 |
| `Assets/Scripts/Core/HexBoard.cs` | 육각 거리·인접·BFS 경로 복원 |
| `Assets/Scripts/Core/Combat.cs` | 전투 복제·타겟·최소 힙·기본 공격·충돌·종료 |
| `Assets/Scripts/Core/Items.cs`, `ItemCommands.cs` | 레시피·아이템 소유·조합·장착·불변식 |
| `Assets/Scripts/Core/UnitStats.cs`, `CombatEffects.cs` | 능력치 재계산·전투 수정자·보호막·아이템/특성 발동 |
| `Assets/Scripts/Runtime/PrototypeGame.cs` | Unity 입력·상태 표시. 게임 상태를 직접 변경하지 않음 |
| `Assets/Scripts/Runtime/FieldLayout.cs` | 육각 표시와 포인터 판정에 공통으로 쓰는 배치·화면 좌표 |
| `Assets/Scripts/Runtime/PlacementDrag.cs` | 집기·놓기·취소·판매의 상태와 명령 연결 |
| `Assets/Scripts/Runtime/ItemDrag.cs`, `ItemView.cs` | 아이템 드래그·보관함·장비 아이콘·조합 미리보기 |
| `Assets/Scripts/Editor/AlgorithmChecks.cs` | 의미 있는 경계·통합·분포 검증 |
| `Assets/Scripts/Editor/ItemTraitChecks.cs` | 아이템 수명·특성·전투 효과 검증 |
| `Assets/Scripts/Editor/PrototypeEditorTools.cs` | Unity 메뉴에서 검증 실행 |

Core는 `noEngineReferences` 어셈블리로 UnityEngine에 의존하지 않습니다. 후속 기능은 Core의 명령과 데이터 계층에 추가하고 화면은 결과를 표시하도록 유지합니다. 기획서의 설명은 설계 근거로 활용하되 실제 구현 차이와 실행 결과는 함께 확인해야 합니다.

## 검증

Unity 메뉴의 **TFT Prototype → Run Algorithm Checks**를 실행합니다. 결과는 `Documentation/algorithm-test-results.txt`에 기록됩니다. Unity 없이 순수 C# 로직만 검사하려면 `Tools/Run-AlgorithmChecks.ps1`을 사용합니다.

검증 통과는 프로젝트 시험 규칙의 정합성을 의미합니다. 원본 TFT와의 수치·행동 일치나 수동 UI 검증 완료를 의미하지 않습니다. 성능 결과는 실행 환경에 따라 달라집니다.

## 이후 제출물

| 제출 항목 | 현재 준비 상태 |
| --- | --- |
| 핵심 C# 소스 PPT | 실제 코드·역할·알고리즘·검증 자료의 연결을 `Documentation/제출준비.md`에 정리. 최종 PPT는 추후 작성 |
| 완료된 Scripts 폴더 | 실행·검증 코드가 모두 `Assets/Scripts` 아래에 있음. 현재는 알고리즘 프로토타입 단계 |
| Windows 빌드 | 사용자 요청에 따라 **생성하지 않음**. 빌드 자동화도 추가하지 않음 |
| AI 활용 기록 | `Documentation/AI_활용기록.md`에 실제 작업과 미수행 작업 구분 |

최종 제출 시에는 이 폴더의 `Assets`, `Packages`, `ProjectSettings`가 함께 필요합니다. Scripts만으로 Unity 프로젝트 전체가 복원되는 것은 아닙니다. Library/Logs는 재생성 가능한 작업 파일입니다.
