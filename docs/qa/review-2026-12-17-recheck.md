# 2026-12-17 WPF QA 재검토

**P1 0건, P2 8건, 커밋 보류.** 직전 12건의 실패 시나리오 중 11건은 해결, 1건은 부분 해결이다. 미결 8건은 기존 7번의 잔여 P2 1건과 이번에 추가로 확인한 P2 7건이다. 기본 구성에서 휴가자가 담당자로 출력되던 문제와 토요일 시간이 평일 시간으로 안내되던 문제는 모두 해결됐다.

## 기존 12건 판정

파일 경로와 줄 번호는 재검토 당시 WPF worktree 기준이다. 아래 번호는 원 검토서와 같다.

| 번호 | 기존 심각도 | 판정 | 수정 경로와 확인 근거 |
|---|---|---|---|
| 1. 다유형 사람별 표 | P2 | 해결 | 유형 수·남은 폭에 따라 날짜표에는 총계만 남기고 유형별 횟수를 부록으로 보낸다. 30종과 100종 A4 세로 PNG에 날짜표·범례·합계가 생성됐다. 시험의 유형 1–30은 1회, 이후 유형은 0회라는 기대값은 입력에서 독립적으로 고정했다. 부록을 낱장으로 읽을 때의 문제는 신규 15번이다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:255`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:15` |
| 2. 휴가자 표시·집계 | P1 | 해결 | 벽걸이형·달력형은 휴가를 분리해 이름 뒤에 ‘(휴가)’를 쓰고, 사람별 표는 ‘휴’로 표시한다. 근무자 횟수에는 `Shift`만 더한다. 세 양식의 PNG와 사람별 첫 행 ‘가하늘휴00’ 고정 단언을 확인했다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:55`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:62`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:70` |
| 3. 평일 3교대·토요일 2교대의 시간 | P1 | 해결 | 이 구성에서는 평일 주1·야1, 토요일 주2·야2가 실제 날짜 칸과 범례에 대응한다. 12월 1일과 5일, 평일 주간 07:00–15:00·야간 23:00–07:00, 토요일 주간 08:00–20:00·야간 20:00–08:00을 고정값으로 대조한다. 다른 허용 구성에서의 기호 문제는 신규 13·14번이다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:51`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:103` |
| 4. 성만 표시할 때의 충돌 | P2 | 해결 | 기본 후보와 대체 후보 모두 이미 쓴 약어인지 검사한다. 원 반례와 같은 구조의 세 이름에 대해 본문 ‘가수·가지·가현’과 범례의 전체 대응을 실제 PDF에서 고정 단언한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:25`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:31` |
| 5. 62건 미배정과 본문 겹침 | P2 | 해결 | 긴 미배정 내역을 별도 쪽으로 보낸다. PNG에서 1쪽은 사람별 표, 2·3쪽은 내역이다. 시험은 12월 1–31일 주·야 각각 1자리가 정확히 한 번씩 나타나는지 확인한다. 하루에 다수의 빈자리가 몰릴 때 본문 행 자체가 넘치는 경우는 신규 16번이다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:106`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:57` |
| 6. 물리 프린터의 비인쇄 여백 | P2 | 해결 | 선택한 장치의 여백을 전달하고, 가로·세로 중 더 작은 배율로 이미지를 축소해 인쇄 가능 영역 중앙에 놓는다. 비대칭 여백 72/54/36/90pt에서 네 가장자리와 종횡비를 검사한다. 판정 범위는 드라이버로 보내는 문서까지다. `src/DutySetter.App/Views/PrintOutputService.cs:50`, `src/DutySetter.Output/FixedDocumentRenderer.cs:53`, `tests/DutySetter.App.UiTests/PrintQaRegressionTests.cs:14` |
| 7. PDF 프린터 판별 | P2 | **부분** | 큐 표시 이름 의존은 제거됐다. Microsoft·Hancom 드라이버는 큐 이름을 바꿔도 직접 저장하며 이름에 ‘PDF’가 든 물리 큐도 정상 전송한다. 다만 `WritesPdf`는 드라이버 이름 두 개만 인정한다. 예를 들어 드라이버 이름이 `Adobe PDF Converter`이면 ‘인쇄’는 이미지 전송 경로로 들어가 앱이 준비한 검색 가능한 한글·내장 글꼴 PDF를 전달하지 않는다. 별도 ‘PDF로 저장’은 가능하다. 원 기대 동작을 충족하려면 그 밖의 PDF 대상도 인쇄 시 직접 저장을 선택할 수 있어야 한다. `src/DutySetter.App/Views/PrintOutputService.cs:14`, `src/DutySetter.App/Views/PrintOutputService.cs:49`, `tests/DutySetter.App.UiTests/PrintQaRegressionTests.cs:28`, `docs/pdf-redesign-results.md:77` |
| 8. 대체 글꼴에서 양식·이름 유지 | P2 | 해결 | 화면이 현재 `PdfPrintSettings`를 넘기고 대체 인쇄도 같은 구성기로 배치한다. ‘벽걸이형 + 성만’ 시험은 인쇄 문서의 ‘12월’, 약어 ‘가’, 범례 ‘가 = 가하늘’을 검사한다. 시험은 글꼴 누락 예외를 주입하며 실제 글꼴 미설치 장치의 출력 품질까지 검증하지는 않는다. `src/DutySetter.App/Views/PrintPreviewPanel.cs:88`, `src/DutySetter.App/Views/PrintOutputService.cs:52`, `tests/DutySetter.App.UiTests/PrintQaRegressionTests.cs:49` |
| 9. 월 중간 부족의 시작 차례 오진 | P2 | 해결 | 대상 큐가 앞선 날짜에 수요를 처리했거나 대상 날짜·교대에 수동 셀이 있으면 시작 차례 힌트를 생략한다. 1일 수동 및 2일 생성·수동 사례에서 ‘야간 1자리 부족’과 원인 힌트 없음이 각각 고정돼 있다. `src/DutySetter.App/Simple/RosterGuidance.cs:80`, `tests/DutySetter.App.UiTests/PolicyQaRecheckTests.cs:117` |
| 10. 월 경계 경고의 날짜 이동 | P2 | 해결 | 현재 달에 있는 셀을 먼저 선택하고 경고 본문에는 양쪽 날짜를 적는다. 12월 31일 야간과 1월 1일 주간의 겹침 시험은 1월 1일 포커스, A 선택, 두 날짜 문구를 확인한다. `src/DutySetter.App/Simple/SimpleRosterPage.cs:248`, `src/DutySetter.App/Simple/RosterNoticeFormatter.cs:30`, `tests/DutySetter.App.UiTests/CleanUsabilityTests.cs:68` |
| 11. 새 설정 안내 노출 | P2 | 해결 | 배너가 접이식 경고 목록 밖에 있다. 캡처와 시험에서 다시 만들기 버튼이 실제로 보이며, 전체 교체를 취소하면 기존 수동 칸이 보존된다. `src/DutySetter.App/Simple/SimpleRosterPage.cs:56`, `src/DutySetter.App/Simple/SimpleRosterPage.cs:161`, `tests/DutySetter.App.UiTests/CleanUsabilityTests.cs:47` |
| 12. 72조합 시험의 독립성 | P2 | 해결 | 최종 PDF의 요일·날짜·교대 기호와 사람 행 제목을 읽어 고정 배정표와 대조한다. 같은 날 주간·야간 담당자 교환, 사람별 행 제목 교환을 넣으면 기존 정답과의 비교가 실패해야 한다. 이 검증은 C# 시험이 담당한다. Python 검사의 72조합 범위는 용지·글꼴·PNG이며 이름 횟수 검사는 게시본 표본이다. `tests/DutySetter.App.UiTests/PdfMatrixTests.cs:60`, `tests/DutySetter.App.UiTests/PdfGoldenOracle.cs:34`, `tests/DutySetter.App.UiTests/PdfGoldenOracle.cs:46`, `tests/DutySetter.App.UiTests/PdfOracleMutationTests.cs:14`, `tests/tools/verify_pdf_redesign.py:49` |

## 추가로 확인한 P2

| 번호 | 실패 시나리오와 영향 | 기대 동작 및 코드 위치 |
|---|---|---|
| 13. 생성한 교대 기호가 기존 기호와 충돌 | 서로 시간이 다른 두 유형의 짧은 표시가 ‘주’이고 별도 유형의 짧은 표시가 ‘주1’이면 최종 기호는 ‘주1·주2·주1’이다. 같은 날 두 ‘주1’ 중 어느 교대를 맡았는지 사람별 표에서 구분할 수 없다. 미배정 내역도 같은 날짜·기호로 묶어 두 유형의 빈자리를 합친다. | 기호를 정할 때 전체 유형의 기존·생성 기호를 함께 확인하고, 미배정 집계는 유형 ID로 구분해야 한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:51`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:100` |
| 14. 단일 역할 벽걸이형에서 필요한 시간 기호가 사라짐 | ‘평일 당직’과 ‘토요일 당직’의 시간이 다르면 범례에 ‘당1·당2’가 생긴다. 그런데 날짜 종류 접두어를 뺀 역할 수는 1이므로 모든 날짜 칸에서 기호를 숨긴다. 토요일에 평일 당직을 적용한 날짜 예외는 담당자 이름만 보고 어느 시간을 따라야 하는지 식별할 수 없다. | 날짜에 적용되는 기호가 두 가지 이상이면 실제 칸에도 인쇄해야 한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:50`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:93`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:173` |
| 15. 100유형 횟수 부록의 다음 쪽에서 사람·유형 이름이 끊김 | 제공된 `artifacts/qa-2026-12-17/pdf/person-100-types/page-05.png` 첫 본문이 ‘형67 0회’로 시작한다. 앞쪽에서 잘린 유형명의 나머지와 횟수가 이어지고 현재 담당자의 이름은 없다. 다음 사람 ‘마민재’가 나오기 전까지 낱장으로는 누구의 집계인지 알 수 없다. | 사람·유형·횟수를 하나의 항목으로 유지하고 한 사람의 집계가 다음 쪽으로 넘어갈 때 이름을 반복한다. 기존 시험은 모든 쪽의 텍스트를 이어 붙여 이 경계를 놓친다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:264`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:310`, `tests/DutySetter.App.UiTests/PdfQaRegressionTests.cs:132` |
| 16. 미배정이 하루에 몰리면 사람별 표의 한 행이 용지보다 커짐 | 31일 달에 30명, 교대 3개, 교대별 수요 30자리, 한 날짜에 전원 필수 휴가인 초안을 생각할 수 있다. 사람별 ‘미배정’ 행의 하루 칸에는 최대 90개 기호를 슬래시로 연결한다. 3자 기호를 쓰면 A4 가로에서 줄 높이의 합이 본문보다 크다. 코드는 쪽당 최소 1행을 강제하고 그 행을 통째로 그려 쪽 아래로 넘어간다. 가장 큰 행 높이를 전원에게 적용해 일반 행까지 커진다. | 같은 유형의 미배정을 ‘기호 × 자리 수’로 요약하거나 한 행도 분할할 수 있어야 한다. 90자리를 보존하면서 모든 글자와 행이 본문 안에 들어가는지 확인한다. `src/DutySetter.Engine/Sequential/QueueExpander.cs:71`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:272`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:294` |
| 17. 허용된 긴 제목이 잘리거나 상태 표시와 겹침 | 한글 100자 제목은 유효하다. A4 세로의 벽걸이형은 부제와 확정 상태를 9pt 한 줄로 인쇄하고, 달력형·사람별도 10pt에서 축소를 멈춘 뒤 한 줄로 그린다. 제목이 용지 폭을 넘고 확정 상태 표시 영역까지 침범할 수 있다. | 긴 제목을 줄바꿈하고 머리글 높이에 반영해 제목 전체와 초안·확정 상태를 함께 읽을 수 있어야 한다. `src/DutySetter.Output/OutputModel.cs:52`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:113`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:116` |
| 18. 직접 등록한 긴 휴일 이름이 출력에서 유실 | A4 세로의 좁은 날짜 칸에 여러 줄이 필요한 휴일 이름을 넣으면, 벽걸이형·달력형은 줄바꿈 결과의 첫 줄만 인쇄한다. 나머지 이름은 다른 곳에도 표시되지 않아 앞부분이 같은 두 휴일을 구분할 수 없다. | 날짜 칸을 늘리거나 날짜에 대응하는 범례로 전체 이름을 보존한다. `src/DutySetter.App/Simple/SimpleHolidaysPage.cs:37`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:219` |
| 19. 긴 이름 한 건 때문에 달 전체가 7pt 아래로 축소 | A4 세로에 허용된 한글 50자 이름 하나를 전체 이름으로 출력하면 그 이름 전체를 날짜 칸의 한 줄에 넣도록 크기를 먼저 줄인다. 이후 최솟값도 이미 줄인 크기를 채택해 같은 달의 짧은 이름까지 약 1pt 수준으로 작아질 수 있다. | 최소 7pt에서 이름을 줄바꿈하고 필요한 경우 추가 쪽에 이어 인쇄한다. 일반 이름과 공동 자리의 구성원도 식별 가능해야 한다. `src/DutySetter.Domain/Validation/SettingsValidator.cs:29`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:183`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:191`; 계획 `docs/plans/duty-setter-plan.md:1001` (develop). |

## 검증 범위

재검토용 PDF PNG 17장, 기존 재설계의 미리보기·30명 A3 세로 사람별 표·A4 세로 벽걸이형 둘째 쪽 표본, 월 경계 경고와 설정 배너 캡처를 확인했다. 신규 15번은 제출된 PNG에서도 확인된다. 나머지 신규 시나리오는 코드 경로를 추적한 결과다.

기존 최종 TRX 5개의 통과 수 합계는 765건이다. 이번 재검토에서는 빌드, 시험 재실행, 실물 인쇄를 수행하지 않았다.
