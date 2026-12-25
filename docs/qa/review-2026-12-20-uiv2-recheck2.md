# WPF UI v2 재재검토 · 2026-12-20

**커밋 보류. P1 0건, P2 2건.** 직전 6건은 해결 5건, 부분 해결 1건이다. 추가 요청의 연속 번호는 정상이다. 다만 오류로 펼친 행에 드롭하면 다른 사람 뒤로 이동할 수 있고, 이름 길이 오류가 있는 퇴사자는 저장 실패 후에도 숨겨져 있다.

## 남은 문제

### P2 · 오류로 펼친 행에 드롭하면 마지막 행이 대상으로 선택된다

- 근거 — `src/DutySetter.App/Simple/SimpleWorkersPage.cs:46,89–95,113–125,129–142,147–159`, `src/DutySetter.App/Simple/WorkerDropBehavior.cs:34–46,49–53`.
- 재현 조건 — 명단을 A·B·C·D·E로 두고 C의 퇴사일을 어제, 입사일을 오늘로 입력한다. 퇴사자 숨기기를 켜고 저장하면 날짜 오류로 C가 다시 펼쳐져 A1·B2·C3·D4·E5가 보인다. D의 손잡이를 끌어 C행 중앙에 놓는다.
- 코드에서 확인한 결과 — 번호는 화면에 보이는 행으로 계산하지만 드래그 대상에서는 퇴사일 조건에 해당하는 C를 제외한다. C 중앙은 B의 아래쪽과 D의 위쪽 10 DIP 허용 범위 어디에도 속하지 않는다. `Target()`은 일치하는 행이 없고 첫 행 위도 아니면 **마지막 E 뒤**를 반환한다. D와 E 사이에는 숨김 경계가 없어 이동이 허용된다. 그 결과 A·B·C·E·D가 되며 이 상태에서 오류를 고쳐 저장하면 D와 E의 순번까지 바뀐다. 같은 위치에서 D의 Alt+위는 C를 경계로 보고 이동을 막는다.
- 기대 — 펼친 C의 영역도 포인터 위치 판정에 포함한 후, 이동 불가 경계로 처리한다. C 위에서는 삽입선·이동·수정 상태 변화가 없어야 한다. 첫 행 위와 마지막 행 아래의 실제 여백만 처음·끝으로 처리한다.
- 회귀 시험 — 실제 행 좌표로 C 중앙에 드래그하여 이동과 저장 순서가 그대로인지 확인한다. `UiV2FeedbackTests.cs:84–102`의 직접 이동 호출은 좌표 판정을 거치지 않는다. `UiV2QaRecheckTests.cs:165–202`는 오류로 펼친 행에 드롭하지 않는다.

### P2 · 기존 9번 부분 해결 — 51자 이름은 숨은 행을 펼치지 않는다

- 근거 — `src/DutySetter.App/Simple/SimpleUi.cs:93`, `Simple/SimpleWorkersPage.cs:60,89–95,210–222`, `Simple/InputFeedback.cs:37–46`, `ViewModels/SettingsViewModel.cs:90–95`, `src/DutySetter.Domain/Validation/SettingsValidator.cs:12–16,27–30`.
- 재현 조건 — 퇴사일이 어제인 사람의 이름에 한글 51자를 붙여 넣고 숨기기를 켠 뒤 저장한다. 이름 입력에는 50자 상한이 없고 화면에서 직접 검사하는 조건은 공백뿐이다. 길이 초과는 뒤에서 저장 설정 검증이 거절하며 메시지만 전달한다. 이 경로는 행을 펼치는 `InputFeedback.Invalid`를 호출하지 않는다. 사용자가 숨김을 직접 풀어야 오류 칸을 찾을 수 있다.
- 기대 — 저장 검증과 같은 문자 수 기준으로 이름을 검사하거나 검증 결과를 해당 입력에 연결한다. 51자일 때 행을 펼치고 오류와 포커스를 표시한다. 50자로 고쳐 저장하면 다른 입력과 필터를 보존하고 다시 숨긴다.

## 직전 6건 재판정

경로는 별도 표시가 없으면 앱은 `src/DutySetter.App/`, 시험은 `tests/DutySetter.App.UiTests/` 기준이다.

| 항목 | 판정 | 근거와 확인 결과 |
| --- | --- | --- |
| P2-3 조건 변경 후 시작 차례 | 해결 | `ViewModels/RosterViewModel.cs:25,39,111–129`, `Simple/SimpleRosterPage.cs:170,270,339–340`. 현재 설정과 복구에 사용한 설정이 다르면 해당 월을 다시 읽는다. `UiV2QaRecheckTests.cs:17–45`에서 1명 초안을 유지하고 2명으로 설정을 저장한 다음, 초안 바이트 보존과 저장 C·권장 A·모달 A를 확인했다. |
| P2-5 재생성 후 편집기 | 해결 | `Simple/SimpleRosterPage.cs:249`에서 생성 성공 시에만 편집기를 닫는다. `UiV2QaRecheckTests.cs:51–105`에서 성공 후 담당자 A와 편집기 제거, 거절·취소·실패 시 원본 파일과 담당자 C·편집 선택 B 보존을 확인했다. |
| P2-6 열린 화면 고대비 | 해결 | `App.xaml.cs:54–72`, `Simple/SimpleUi.cs:12–29,64–68`, `Simple/SimpleRosterPage.cs:502–512`, `Styles/SimpleDesign.xaml:178–179`. 기존 브러시를 갱신하며 선택선은 선택 글자색을 쓴다. `UiV2QaRecheckTests.cs:112–156`에서 같은 화면을 유지한 채 모의 고대비 적용·복귀를 확인했다. |
| P2-9 숨은 행 오류 | **부분** | `Simple/SimpleWorkersPage.cs:89–95,115–125,210–222`, `Simple/InputFeedback.cs:37–46`. 날짜 역전·형식 오류는 행을 펼치고 오류 칸에 포커스를 준다. 수정 후 숨김과 다른 사람의 입력도 보존한다. `UiV2QaRecheckTests.cs:165–202` 통과. 이름 상한 오류는 위에 기술한 경로가 남았다. |
| 신규 P2 동명이인 상대 | 해결 | `Simple/SimpleWorkersPage.cs:97,161–172,191–196`, `Simple/WorkerLabels.cs:7–15`. 현재 입력한 이름으로 번호를 붙이고 상대 ID를 보존한다. `UiV2QaRecheckTests.cs:207–237`에서 B를 A 앞으로 옮긴 후에도 배지와 목록에 같은 (2)가 표시되고 C의 상대는 B다. |
| P3 PDF 줄 끝 기호 | 해결 | `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:214–223,257–260,319–327`. 두 이름은 세로선으로 묶고 마지막 사람 뒤에만 별도 자리의 쉼표를 붙인다. `PdfTypographyTests.cs:14–27,73–83`에서 이름 자체의 ‘·’와 쉼표를 보존한다. `PdfGoldenOracle.cs:61–107`은 출력 PDF의 글자와 세로선을 읽는다. 두 양식의 전후 PNG에서도 줄 끝 구분점이 사라졌다. |

## 추가 요청 — 표시 번호와 이동

| 상황 | 표시와 이동 판정 |
| --- | --- |
| A·B·C·D·E에서 어제 퇴사 C 숨김, D는 오늘 퇴사 | A1·B2·D3·E4다. 숨김을 끄면 A1·B2·C3·D4·E5다. 토글만으로 설정 원본, 참여 순서, 평일 다음 A와 토요일 다음 D가 바뀌지 않는다. |
| 숨김 상태에서 보이는 행 이동 | D3과 E4는 원래도 이웃이라 D의 Alt+아래와 D를 E 뒤로 드래그하는 동작은 같은 대상을 가리킨다. B2와 D3 사이에는 숨은 C가 있으므로 두 입력 모두 경계를 넘지 못한다. 화면 번호를 저장 인덱스로 오인하지 않는다. |
| 오류로 C를 임시 표시 | 보이는 순서대로 A1·B2·C3·D4·E5가 되고, 수정 후 다시 숨기면 A1·B2·D3·E4로 돌아간다. 중복·결번은 없다. 실제 드롭 대상 판정에는 위 P2가 남아 있다. |
| A를 B 뒤로 옮겨 저장·재로드 | B1·A2·D3·E4가 보인다. 저장 명단과 시험의 두 트랙은 B·A·C·D·E이며 다음 차례는 A와 D다. 필터를 끄면 현재 저장 순서대로 번호가 매겨진다. |

근거는 `Simple/SimpleWorkersPage.cs:113–159,210–221`, `Simple/SimpleSettingsMapper.cs:22–32,145`, `UiV2QaRecheckTests.cs:243–282`, `UiV2FeedbackTests.cs:57–106`이다. 표시 번호 시험은 토글 전후와 저장 파일을 고정값으로 비교한다. 오류로 펼치는 순간의 번호와 실제 포인터 드롭은 코드로 추적했다.

## 검증 범위

- WPF `b99b70e` 이후 작업 트리와 `artifacts/ui-v2-recheck-validation/`의 소스·시험 파일 297개 해시가 일치했다. 기존 TRX 5개의 통과 합계는 837건이다. Domain 164, Engine 218, Storage 20, App UI 410, Output 25다.
- 검증 사본의 Release DLL로 `UiV2QaRecheckTests`, `UiV2QaTests`, 긴 공동 이름 PDF 시험 및 `PdfTypographyTests`를 다시 실행했다. **37건 통과, 실패·건너뜀 0건**이다. 전체 빌드·837건 재실행과 실제 마우스 드롭은 하지 않았다. 두 P2는 코드 경로에서 확인했다.
- `artifacts/ui-v2-match/feedback-1220/recheck/`의 `Workers-VisibleNumbers-Comparison.png`, `Workers-HideRetired.png`, `SharedNames-PdfComparison.png`를 대조했다. 번호 캡처는 정상 숨김 상태이며 오류 행을 펼친 화면은 포함하지 않는다. WPF 파일과 기존 캡처는 수정하지 않았다.
