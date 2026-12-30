# GEOMETRY CRUSH

프랙탈 공간에서 크기를 바꿔 탄막을 피하고 대시로 경계를 부숴 적을 공격하는 로그라이크 액션 게임입니다.

**크래프톤 정글 게임랩 5기** | 2026년 4월~5월 | 3주 | 4인 개발 | Unity, C#

[플레이 영상 보기](https://www.youtube.com/watch?v=QRjuFyCWbss)

이전 주차의 게임잼 프로젝트를 선택해 3주 동안 개선했습니다. 기존 프로젝트에는 프랙탈 공간과 기본 전투 시스템이 구현돼 있었습니다. 저는 증강 시스템과 관련 UI를 구현하고 플레이 데이터를 수집했습니다. 이동 속도에 따라 대시로 벽을 부수지 못하는 문제도 수정했습니다.

이 저장소에는 팀 전체가 작성한 [게임 스크립트](Assets/1_Scripts)가 들어 있습니다. 씬과 리소스는 포함하지 않아 이 저장소만으로는 게임을 실행할 수 없습니다.

## 핵심 증강을 추가한 이유

처음에는 플레이어가 성장하는 느낌을 받을 수 있도록 능력치가 오르는 증강을 만들었습니다. 테스트에서 증강을 골라도 전투 방식은 그대로라는 피드백을 받았습니다. 그래서 어떤 증강을 골랐는지에 따라 전투 중에 신경 쓸 대상이 달라지도록 핵심 증강을 설계했습니다.

예를 들어 **민병대**를 선택하면 피해를 받지 않는 동안 이동 속도가 점점 빨라집니다. 한 번이라도 맞으면 추가 속도를 전부 잃기 때문에 공격을 이어 갈지 회피에 집중할지 판단해야 합니다.

### 민병대의 효과가 적용되는 과정

| 단계 | 구현 |
| --- | --- |
| 설정 | [MilitiaDefinition](Assets/1_Scripts/CoreAugment/Cores/MilitiaDefinition.cs)에 최대 추가 속도와 그 속도에 도달하기까지 걸리는 시간을 설정합니다. [CoreAugmentDefinition](Assets/1_Scripts/CoreAugment/CoreAugmentDefinition.cs)에서 이름과 설명 및 아이콘을 공통으로 관리합니다. |
| 선택 | [AugmentManager](Assets/1_Scripts/AugmentManager.cs)가 선택을 처리하면 [CoreAugmentRunner](Assets/1_Scripts/CoreAugment/CoreAugmentRunner.cs)가 해당 효과를 활성화합니다. |
| 전투 | [MilitiaCore](Assets/1_Scripts/CoreAugment/Cores/MilitiaCore.cs)는 피격 이벤트를 구독합니다. 매 프레임 목표 보너스와 현재 보너스의 차이만 이동 속도에 더하고 피격 시 보너스를 초기화합니다. |
| 해제 | 피격 이벤트 구독을 해제하고 민병대가 더한 속도만큼만 차감합니다. |

각 효과는 [ICoreAugment](Assets/1_Scripts/CoreAugment/ICoreAugment.cs)의 `Activate`, `OnUpdate`, `Deactivate`를 구현합니다. 러너는 활성화된 증강을 같은 방식으로 갱신하고 각 증강은 효과가 발동하는 조건과 상태를 직접 관리합니다.

## 플레이 테스트에서 바꾼 점

민병대를 고른 플레이어가 피격에 신경 쓰지 않고 공격에만 집중하는 모습을 봤습니다. 전투 중에 자신이 고른 증강의 효과를 떠올리기 어려울 수 있다고 생각해 팀에 UI 개선을 제안했습니다. 전투 화면에는 보유한 증강의 아이콘을 계속 표시하고 선택 화면에서는 [효과 설명](Assets/1_Scripts/AugmentInfo.cs)을 확인할 수 있게 했습니다.

[Debugger](Assets/1_Scripts/Debug/Debugger.cs)는 게임 내 이벤트를 구독해 스테이지별 피격과 사망 시점 및 클리어 시간을 Unity Analytics로 전송합니다. 증강을 고를 때는 선택지와 남은 체력도 함께 기록했습니다. 수집한 데이터로 스테이지 간 난이도가 역전된 구간을 확인하고 팀과 함께 난이도를 조정했습니다.

## 대시가 끝나는 순간 벽을 통과하던 문제

이동 속도가 빨라지면 대시 마지막 프레임에 벽을 지나고도 벽이 부서지지 않는 경우가 있었습니다. 이동을 처리하면서 대시 상태를 먼저 해제해 같은 프레임의 벽 파괴 판정이 건너뛰어졌습니다.

[PlayerController](Assets/1_Scripts/PlayerController.cs)에서 종료 조건을 충족하면 `dashEndPending`에 종료 예정 상태를 기록합니다. 마지막 이동 구간까지 `CheckDimensionalBreak()`로 판정한 뒤 대시 상태를 해제하도록 순서를 바꿨습니다.
