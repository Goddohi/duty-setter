# WPF 명단 순서와 앞선 달 생성 QA 재검토

2026-12-20 · WPF `198fa09` 이후 미커밋 변경 · **P1 1건, 기존 4건 모두 해결, 커밋 보류**

직전 검토서의 네 가지 재현 조건은 모두 해결됐다. 커밋을 보류한 이유는 일정 방식 ③에서 ②로 전환할 때 토요일 근무 대상이 다른 사람들로 교체되는 신규 P1이다. 파일과 줄 번호는 WPF worktree 기준이다.

## 신규 P1 · 부분 참여 트랙의 묶음을 바꾸면 토요일 근무 대상과 다음 차례가 바뀐다

- **위치** — `src/DutySetter.App/Simple/SimpleSettingsMapper.cs:81`, `:85`, `:96`, `:101`. 화면의 상속 안내는 `src/DutySetter.App/Simple/SimpleShiftsPage.cs:32`, 기존 ③→② 기대값은 `docs/simple-ui-results.md:478`, `:483`에 있다.
- **재현 입력** — 명단 A·B·C·D, 당직 1자리, 두 카드 모두 같은 역할이다. ③ ‘평일·토 묶기’에서 평일·토요일 참여자는 A·C, 다음은 C로 둔다. 휴일 참여자는 B·D, 다음은 D로 둔다. ② ‘주말 묶기’로 바꾸고 저장한 뒤 다시 연다.
- **코드상 결과** — 새 평일 카드가 기존 평일·토요일 트랙 ID를 먼저 쓴다. 토요일·휴일 카드에서 ID를 재사용할 수 있는 `old`는 휴일 트랙이고, 첫 날짜인 토요일에 대응하는 `predecessor`는 평일·토요일 트랙이다. `old ?? predecessor`로 참여자를 고르므로 B·D만 남는다. C가 이 목록에 없어 다음 차례도 D로 바뀐다. 엄격 순환에서는 기존 토요일 비참여자가 근무하고 A·C는 선택할 수 없다.
- **기대 결과와 회귀 시험** — 첫 카드 상속 규칙에 따라 새 평일과 토요일·휴일 양쪽 모두 참여자 A·C, 다음 C여야 한다. ID 재사용과 참여자·차례 상속을 구분해야 한다. 저장·재로드 뒤 두 목록과 포인터, 첫 주말의 C→A 배정을 고정값으로 확인한다. `tests/DutySetter.App.UiTests/GroupingRecheckTests.cs:18`, `:21`, `:26`의 4×4 시험은 모든 트랙에 네 사람이 함께 참여하므로 C가 다른 트랙에서 탈락하는 경우를 잡지 못한다.

## 기존 4건 판정

| 번호 | 판정 | 코드와 시험 근거 |
|---|---|---|
| 1 · P1 앞선 달 초안 저장 시 후속 파일 교체 | 해결 | 미확정 월은 해당 초안만 저장한다. 기존 확정본을 해제하며 재생성할 때만 후속 장부를 다시 계산해 함께 저장한다. 생성 버튼은 열린 달보다 뒤의 확정 파일을 다시 읽지 않아 후속 파일 잠금도 피한다. 시험은 원래 월초 장부가 빈 1월, 12월 백업, 파일 바이트·시각·존재 여부, 다른 창의 확정 해제, 버튼 실행과 확정본 교체를 각각 확인한다. `src/DutySetter.App/ViewModels/RosterViewModel.cs:66`, `:99`, `:191`, `:194`, `tests/DutySetter.App.UiTests/December20QaTests.cs:20`, `:67`, `:97`, `:122` |
| 2 · P1 토요일 시각만 수정할 때 전용 트랙 소실 | 해결 | 같은 트랙의 기존 참여자를 활성 명단 순서로 추린다. 토요일 시작만 10시로 바꾼 뒤 기존 ID와 B·C·D, 다음 D를 재로드하고 12월 5·12·19·26일의 D·B·C·D를 고정값으로 대조한다. 위 신규 P1은 두 원본 트랙의 역할이 갈리는 일정 방식 전환에서 발생한다. `src/DutySetter.App/Simple/SimpleSettingsMapper.cs:96`, `:101`, `tests/DutySetter.App.UiTests/December20QaTests.cs:144`, `:160`, `:169` |
| 3 · P2 중간 삽입 안내 누락 | 해결 | 남은 기존 명단과 새 명단의 앞부분을 비교해 D 앞에 C를 넣은 경우를 구분한다. 시험은 입사일 입력, 중간 삽입과 끝 추가의 서로 다른 안내·버튼 문구, 전체 교체 취소 후 기존 칸 보존을 확인한다. `src/DutySetter.App/Simple/SimpleRosterPage.cs:191`, `:197`, `:203`, `tests/DutySetter.App.UiTests/December20QaTests.cs:177`, `:207`, `:214` |
| 4 · P2 앞선 달 시작 차례 재확인 안내 | 해결 | 설정 변경 후 11월을 열면 두 안내가 모두 시작 차례 확인 필요 여부를 반영한다. 9월과 12월 확정 조건에서 모달 권장 A, 사용자 선택 B의 저장·재로드와 11월 2일 배정, 같은 조건에서 모달 없이 C로 시작하는 경우를 고정했다. `src/DutySetter.App/Simple/SimpleRosterPage.cs:137`, `:142`, `:149`, `tests/DutySetter.App.UiTests/December20QaTests.cs:222`, `:239`, `:253`, `:261` |

## 신규 P2 · 다음 단계 이월

**열어 둔 달로 돌아오면 생성 버튼을 누르기 전까지 이전 안내가 남는다.** 9월과 12월을 확정하고 11월을 먼저 연 다음 근무 설정에서 교대 시각을 바꾸고 근무표 메뉴로 돌아온다. 같은 뷰 모델에 복구 결과가 있어 월을 다시 열지 않고 이전의 시작 차례 확인 여부로 안내를 그린다. 생성 버튼을 누르면 그때 조건을 다시 계산해 모달이 열린다. 설정을 저장하고 돌아온 시점부터 두 안내가 새 조건을 반영해야 한다. 기존 4번 시험은 설정 저장 뒤 11월을 명시적으로 연다. 이 항목은 커밋 판정에서 제외했다. `src/DutySetter.App/MainWindow.xaml.cs:77`, `src/DutySetter.App/Simple/SimpleRosterPage.cs:69`, `:86`, `src/DutySetter.App/ViewModels/RosterViewModel.cs:119`

## 검증 범위

새 회귀 시험 11건의 핵심 기대값은 명시한 사람·날짜·문구와 작업 전 파일 및 배정 상태다. `tests/DutySetter.App.UiTests/SelectedPolicyTests.cs:23`은 인원 변경 입력을 명단 화면과 같은 경로로 구성하며 기존 기대값을 유지했다. 제출된 `artifacts/roster-order-qa-validation/artifacts/december20-qa/final/`의 TRX 5개에는 총 793건 통과, 실패 0건이 기록돼 있다. 빌드와 시험은 재실행하지 않았다. 신규 두 건은 코드 경로를 추적한 결과다.
