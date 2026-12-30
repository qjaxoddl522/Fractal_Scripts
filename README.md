# GEOMETRY CRUSH
프랙탈 공간에서 크기를 바꿔 탄막을 피하고 벽을 부숴 적을 공격하는 로그라이크 액션 게임

[플레이 영상](https://www.youtube.com/watch?v=QRjuFyCWbss)

## 🎮 프로젝트 소개
대시로 벽을 부수면 진행 방향으로 파편이 날아가 적을 공격합니다. 탄막을 피하다가도 적이 벽 너머에 보이면 어느 방향으로 벽을 뚫고 나갈지 정해야 합니다.

보스를 처치하면 전투 방식을 바꾸는 핵심 증강을 고를 수 있습니다. 스나이퍼를 고르면 파편이 좁게 퍼져 조준이 중요해지고 민병대를 고르면 피해를 입지 않는 동안 이동 속도가 점점 빨라집니다.

<a href="https://www.youtube.com/watch?v=QRjuFyCWbss"><img src="docs/images/gameplay.png" width="560" alt="탄막을 피해 이동하는 게임 화면. 클릭하면 플레이 영상으로 이동합니다."></a>

> 이 저장소에는 팀 전체가 작성한 [게임 스크립트](Assets/1_Scripts)를 공개했습니다. 씬과 프리팹 등 게임 리소스가 포함되어 있지 않아 단독으로 실행할 수 없습니다.

## ⏰ 개발 기간
* 26.04. ~ 26.05. (3주, 4인 개발)
* 크래프톤 정글 게임랩 5기

## ⚙️ 개발 환경
* Unity 6 (6000.3.9f1), C#, uGUI, TextMesh Pro
* Unity Analytics, GitHub

## 🙋 담당 업무
이전 주차의 게임잼 프로젝트를 선정해 3주간 개선하였다. 기존 프로젝트에는 프랙탈 공간과 기본 전투 시스템이 구현되어 있었다.

* 능력치 증강과 핵심 증강 시스템 설계 및 구현
* 보유한 증강과 효과를 확인할 수 있는 UI 개발
* 스테이지별 전투 기록과 증강 선택 데이터를 수집하는 기능 구현
* 이동 속도 증가 후 대시 마지막 프레임에 벽 파괴 판정이 누락되는 문제 수정

## 🦾 주요 로직 구성
### 핵심 증강의 선택과 실행
처음에는 플레이어가 성장하는 재미를 느낄 수 있도록 이동 속도나 파편 수를 늘려 주는 증강을 만들었다. 테스트에서 증강을 얻어도 전투 방식이 비슷하다는 피드백을 받았다. 어떤 증강을 고르느냐에 따라 공격할 때나 피할 때의 판단이 달라지도록 핵심 증강을 추가하였다.

![핵심 증강 선택부터 활성화, 갱신, 해제까지의 흐름과 민병대 및 스나이퍼의 구현 구조](docs/images/core-augment.png)

* `AugmentManager`는 보스 처치 후 후보를 뽑고 플레이어가 선택한 `CoreAugmentDefinition`을 `CoreAugmentRunner`에 전달한다.
* 다음 보스를 처치하고 새 증강을 골라도 이전 효과는 유지된다. `CoreAugmentRunner`는 선택한 타입에 맞는 구현체를 만들어 활성 목록에 추가하고 매 프레임 각 증강의 `OnUpdate`를 호출한다.
* **스나이퍼**는 획득할 때 파편 수와 발사 각도를 줄이고 공격력을 높인다. 전투 중에 매번 다시 계산할 필요가 없어 `OnUpdate`는 비워 두었다.
* **민병대**는 마지막으로 피해를 입은 뒤 흐른 시간에 따라 매 프레임 이동 속도를 높인다. 다른 증강으로 얻은 속도까지 사라지지 않도록 피격 시 민병대가 더한 값만 빼고 경과 시간을 초기화한다.

[선택 처리](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/AugmentManager.cs#L405-L438) / [활성 목록 관리](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/CoreAugment/CoreAugmentRunner.cs#L39-L101) / [공통 인터페이스](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/CoreAugment/ICoreAugment.cs#L6-L16) / [스나이퍼](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/CoreAugment/Cores/SniperCore.cs#L13-L53) / [민병대](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/CoreAugment/Cores/MilitiaCore.cs#L19-L72)

### 대시가 끝나는 순간 벽을 통과해도 파편이 나오지 않던 문제
이동 속도 증강을 얻은 뒤 간혹 대시로 벽을 통과해도 벽이 부서지지 않았다. 마지막 프레임에 대시 속도로 이동한 뒤 벽 파괴 여부를 확인하기 전에 이미 대시 상태를 해제하고 있었다.

* 이동 속도 증강을 얻어도 대시가 일찍 끝나지 않도록 게임 시작 시점의 이동 속도를 종료 기준으로 삼았다.
* 종료 조건을 만족하면 `dashEndPending`을 `true`로 설정하고 마지막 이동 구간의 벽 파괴 판정을 마친 뒤 대시 상태를 해제하였다.

맵과 충돌 처리를 단순화한 C# 테스트에서 대시 종료와 벽 통과가 같은 프레임에 일어나는 경우를 비교하였다.

| 호출한 함수 | 수정 전 | 수정 후 |
| --- | ---: | ---: |
| 벽 파괴 `BreakSpecificWall` | 0회 | 1회 |
| 파편 공격 생성 `SpawnAttackFan` | 0회 | 1회 |

[대시 종료 조건](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/PlayerController.cs#L348-L359) / [프레임 내 처리 순서](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/PlayerController.cs#L244-L263) / [벽 파괴 판정](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/PlayerController.cs#L667-L691) / [벽 파괴와 공격 생성](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/PlayerController.cs#L733-L751)

## 📊 플레이 테스트를 통한 개선
### 증강 선택과 스테이지별 전투 기록
어떤 증강을 골랐는지만 보면 다른 선택지가 무엇이었는지 알 수 없다. 선택한 증강과 함께 제시된 후보를 최대 3개까지 기록하고 당시 남은 체력도 Unity Analytics로 전송하였다.

스테이지별 평균 피격 횟수와 사망률을 비교해 보니 두 지표 모두 1-2 스테이지가 1-3보다 높았다. 팀과 함께 이 기록을 바탕으로 난이도를 조정하였다.

[증강 선택 기록](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/Debug/Debugger.cs#L205-L265) / [피격 및 사망 기록](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/Debug/Debugger.cs#L269-L324)

### 전투 중에도 선택한 증강을 떠올릴 수 있도록
핵심 증강을 추가한 뒤에도 플레이 방식이 크게 달라지지 않아 처음에는 효과가 약하다고 생각했다. 그런데 두 빌드의 플레이어별 첫 완주 기록을 비교해 보니 3스테이지 클리어 시간 중앙값은 153.7초에서 131.3초로 줄어 있었다.

테스트 중 민병대를 고른 플레이어가 적에게 맞아도 공격에만 집중하는 모습을 보았다. 전투에 집중하다 보면 자신이 고른 증강의 효과를 잊을 수 있다고 생각해 팀에 UI 개선을 제안하였다. 전투 중에는 보유한 증강 아이콘을 항상 표시하고 선택 화면에서는 각 아이콘 옆에 효과를 설명하는 툴팁을 띄웠다.

<img src="docs/images/sniper.png" width="54%" alt="스나이퍼의 파편 수와 발사 각도 및 공격력 변화 안내"> <img src="docs/images/militia.png" width="44%" alt="민병대의 피격 여부에 따른 이동 속도 변화 안내">

“선택한 증강에 따라 전투 스타일이 달라짐을 느꼈습니까?”라는 문항의 평균 점수는 5차 **3.6점**에서 6차 **4.4점**으로 올랐다. 각 회차에 8명이 응답하였다.

[보유 증강 표시](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/AugmentPanel.cs#L57-L112) / [효과 설명 표시](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/AugmentInfo.cs#L107-L154) / [클리어 시간 기록](https://github.com/qjaxoddl522/Fractal_Scripts/blob/8dfe5d57877fe3dce5ecf450f92cf3761d0b270a/Assets/1_Scripts/Debug/Debugger.cs#L146-L170)

## 💭 개발 회고
직접 플레이할 때는 민병대를 고르면 자연스럽게 적의 공격을 피하게 될 거라고 생각했다. 내가 만든 증강이라 어떤 행동을 해야 이득인지 이미 알고 있었다는 점을 다른 사람의 플레이를 보고서야 깨달았다.

증강 효과를 더 높이자는 팀원도 있었다. 나도 처음에는 같은 생각이었기에 어떤 기록과 장면을 보고 생각이 바뀌었는지 글로 정리해 보았다. 클리어 시간만으로는 플레이어가 증강을 의식하고 싸웠는지 알 수 없었다. 민병대를 고른 플레이어의 행동을 함께 설명하니 팀원들을 설득하기가 한결 수월했다.
