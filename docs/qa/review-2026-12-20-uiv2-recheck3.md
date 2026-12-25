# WPF UI v2 최종 재검토 · 2026-12-20

**커밋 보류. P1 0건, P2 3건, P3 1건.** 직전 P2 두 건의 원래 실패 경로는 해소됐다. 긴 교대 이름의 표시·저장과 화면·출력 간 동명이인 식별 문제는 남아 있다.

사용자의 후속 결정에 따라 숨은 행을 건너뛰는 이동 정책, 경계에서의 이동 금지 및 이에 종속된 시험 기대값은 판정에서 제외했다. 아래 줄 번호는 후속 작업 전 WPF `b99b70e` 기준 미커밋 변경과 대조한 `artifacts/ui-v2-recheck2-validation/` 사본 기준이다. 앱 경로는 `src/DutySetter.App/`, 시험 경로는 `tests/DutySetter.App.UiTests/` 기준이다.

## 커밋 전에 보완할 P2

### 1. 실제 저장된 긴 교대 이름도 근무 설정 카드에서 잘린다

- **영문 출처** — `HelpPopupTests.cs:105–115`가 기본 시험 창을 열고 `Step5Fixtures.cs:16–20`이 `Own()`을 불러온다. `tests/DutySetter.TestFixtures/RosterFixtures.cs:14,17–18,36–41`에서 이름에 `weekday`, `saturday`를 넣고 ID에는 별도 GUID를 넣는다. 캡처의 영문은 시험용 이름이다. 이 경로가 내부 ID를 노출한다는 증거는 없다.
- **실사용 범위** — `MainWindow.xaml.cs:51–55`, `Simple/SimpleSettingsMapper.cs:34–37,47–56`, `src/DutySetter.Domain/Rules/DisplayNames.cs:8–11`. 새 설정의 기본값은 ‘주간·저녁·야간·당직’이다. 기존 파일에서는 실제 유형 이름에서 정해진 요일 접두어를 제거한 값을 쓴다. 사용자가 저장한 긴 이름도 같은 카드로 들어간다.
- **잘림 원인** — `Simple/SimpleShiftsPage.cs:35,102–116`, `Simple/SimpleUi.cs:39–43`. 가로 StackPanel이 48 DIP 고정이며 색상선 3과 여백 5를 빼면 글자에 약 40 DIP만 남는다. 가로 패널 안의 텍스트는 이 폭으로 줄바꿈을 계산하지 않는다. 전체 이름 툴팁과 명시적인 말줄임도 없다. 캡처 끝의 점처럼 보이는 모양도 코드가 붙인 구분자가 아니다.
- **실패 예와 기대** — ‘평일 야간지원1’, ‘평일 야간지원2’를 저장한 뒤 근무 설정에 들어가면 둘을 식별하는 끝 글자가 가려질 수 있다. 이름 영역을 가변 폭 또는 별도 행으로 배치하고, 축약할 때는 전체 이름을 키보드·툴팁·접근성 이름으로 확인할 수 있게 한다. 시험 데이터만 한글 두 글자로 바꿔서는 이 문제가 검증되지 않는다.

### 2. 유효한 긴 교대 이름에 요일을 붙이면 다른 설정도 저장할 수 없다

- 근거 — `Simple/SimpleSettingsMapper.cs:41,53–56,88–97`, `Simple/SimpleShiftsPage.cs:135–138`, `ViewModels/SettingsViewModel.cs:87–95`, `src/DutySetter.Domain/Validation/SettingsValidator.cs:41–45`.
- 접두어 없이 50자인 평일 교대 이름은 저장 검증을 통과한다. 이 설정을 불러와 인원만 바꾸면 기존 ID를 재사용하면서도 이름 앞에 ‘평일 ’을 붙여 53자가 된다. 검증이 저장을 거부한다. 이미 접두어가 붙어 있는 이름도 요일을 더 많이 묶으면 같은 상한을 넘을 수 있다. 간단 화면에는 이름을 직접 고칠 입력칸이 없다.
- 기존 매핑에서 이어진 문제다. 저장 원본이 사라지는 경로는 확인되지 않았다. 기존 유형을 재사용할 때는 저장된 이름과 화면용 요일 표기를 분리하고 이름을 임의로 자르지 않아야 한다. 50자 이름으로 인원만 변경한 뒤 저장·재로드하는 시험이 필요하다.

### 3. 명단 순서를 바꾸면 화면과 출력에서 동명이인의 번호가 서로 바뀔 수 있다

- 근거 — `Simple/WorkerLabels.cs:7–15`, `Simple/SimpleWorkersPage.cs:162,221`, `Simple/SimpleRosterPage.cs:254–256,487–500,629`, `src/DutySetter.Output/OutputModel.cs:25–29,42`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:37–46,87,259`, `src/DutySetter.Output/XlsxRenderer.cs:55,73`.
- `UiV2QaRecheckTests.cs:267–292`의 동명이인 A·B에서 A는 (1), B는 (2)다. B를 A 앞으로 옮겨도 화면은 ID 기준으로 B를 (2)로 유지한다. 그 명단으로 새 초안을 만들면 출력은 전체 명단의 표시 순서에 1을 더하므로 첫 번째 B가 (1), 두 번째 A가 (2)가 된다. 화면에서 (2)로 확인한 사람이 인쇄물에서는 (1)이 된다.
- 같은 초안의 근무 칸·통계·인쇄 미리보기·PDF·엑셀에서 근무자별 구분 번호를 일치시켜야 한다. 기존 시험의 재정렬 사례를 출력까지 이어서 같은 날짜의 동일 근무자에 같은 번호가 붙는지 고정값으로 확인한다.

## P3 · 인쇄 작업 이름은 기본 제목인 경우에만 요청 형식과 일치한다

`src/DutySetter.Output/OutputModel.cs:25–26,46,50–58`, `Views/PrintPreviewPanel.cs:118,169–174`, `Views/PrintOutputService.cs:71–83`, `PrintBrandingTests.cs:51–77`. 기본 2026년 12월은 ‘2026년 12월 근무표’로 전달된다. 저장된 출력 제목이 ‘지원팀 당직표’라면 인쇄 대기열에도 그 제목을 전달한다. 현재 시험은 기본 제목과 준비된 페이지 수만 확인한다. 인쇄 작업 이름을 항상 ‘YYYY년 M월 근무표’로 맞추려면 문서에 인쇄되는 사용자 지정 제목은 유지하고 대기열 이름만 대상 연월로 만들어야 한다. 실제 프린터 대기열을 조작하지 않았다.

## 직전 P2 재판정

| 항목 | 판정 | 근거 |
| --- | --- | --- |
| 오류로 펼친 행 중앙에 놓으면 마지막 행으로 잘못 이동 | 해결 | `Simple/SimpleWorkersPage.cs:47`, `Simple/WorkerDropBehavior.cs:35–48,50–63`. 화면에 펼친 행도 좌표 계산에 포함하며 실제 마지막 행 아래만 마지막 위치로 처리한다. `InteractionRecheckTests.cs:28–92`에서 WPF가 배치한 C행 중앙 좌표를 사용한다. 이 판정은 잘못된 마지막 행 선택에만 해당한다. |
| 51자 이름 오류가 숨은 행을 펼치지 않음 | 해결 | `Simple/SimpleWorkersPage.cs:90–96,215–218`, `Simple/InputFeedback.cs:37–46`, `src/DutySetter.Domain/Validation/SettingsValidator.cs:7–15,38`. 입력과 저장에서 50자 기준을 공유한다. `UiV2QaRecheckTests.cs:207–256`은 행·오류·포커스, 설정 원본 및 다른 입력 보존, 여러 코드 단위로 된 글자를 포함한 50자 저장과 필터 복귀를 확인한다. |

## 도움말·실행 파일·아이콘

- **공용 도움말 통과** — `Simple/HelpHint.cs:13–59`, `Simple/SimpleShiftsPage.cs:46,57–58`, `Styles/SimpleDesign.xaml:369–374`. 네 아이콘이 열린 팝업을 하나로 관리한다. 최대 폭 320 DIP 안에서 줄바꿈하며 아래·위 후보를 순서대로 제공한다. 마우스 이탈, 포커스 이탈, Esc, 화면 전환 시 닫는다. `HelpPopupTests.cs:17–95`는 문장 고정값과 측정 높이, 동시 열림 개수, 우하단 작업 영역 안쪽 배치를 검사한다. `artifacts/ui-v2-match/feedback-1220/tooltips/`의 네 도움말 PNG와 `NearScreenEdge.png`에서 한 번에 하나씩 문장 전체가 보인다. 근무 설정 카드의 이름 잘림은 팝업과 별개다.
- **실행 파일 표시 이름 통과** — `DutySetter.App.csproj:1`, `PrintBrandingTests.cs:14–21`. 통합 검증 게시본 `artifacts/combined-feedback/gates/publish/DutySetter.App.exe`의 파일 설명과 제품명은 둘 다 ‘근무표’다. 실행 파일명과 어셈블리 식별자는 그대로다.
- **앱 소유 창·아이콘 통과** — `App.xaml:3–4`, `MainWindow.xaml:1`, `Simple/AppModal.cs:62`, `Views/PrintPreviewPanel.cs:38`, `PrintBrandingTests.cs:23–49`. Design의 `docs/design/app-icon/app.ico`와 WPF의 `Assets/app.ico` 해시가 같다. 게시 실행 파일에서 16·20·24·32·48·64·128·256px의 여덟 아이콘 이미지 바이트도 모두 확인했다. 앱의 독립 WPF 창은 MainWindow 하나이며, 확인·편집 모달과 미리보기는 같은 아이콘 리소스를 사용한다. Windows가 관리하는 인쇄·파일 선택 대화상자와 작업 표시줄 캐시는 확인 대상에서 구분했다.

## 검증 범위

- 검토 시작 시 WPF 작업 트리와 검증 사본의 소스·시험 301개 파일 해시가 일치했다. `artifacts/combined-feedback/verified/`의 TRX 5개에서 164+218+20+420+25로 **847건 통과, 실패 0건**을 확인했다.
- 기존 캡처를 보존하기 위해 검증 사본의 Release 시험 출력을 임시 폴더로 복사해 UI v2 QA·피드백·드롭·PDF 서체·표시 이름·도움말 **55건을 직접 재실행했고 모두 통과**했다. 이 집계는 후속 이동 정책 변경 전의 실행 기록이다. 이동 금지 단언을 새 요구의 합격 근거로 사용하지 않았다. 전체 빌드·847건을 다시 돌리지는 않았다.
- 장문 교대 표시·저장, 동명이인 출력, 사용자 지정 작업 이름은 코드와 기존 캡처·시험 경로를 대조한 결과다. WPF 소스·시험·기존 캡처를 변경하지 않았다. `docs/simple-ui-results.md:931–933`의 호스트 보안 DLL로 인한 엄격 모듈 격리 실패는 기존 출시 제한으로 남아 있다.
