# WPF 출력 QA 2차 재검토 · 2026-12-17

**P1 0건, 기존 8건 모두 해결, 커밋 가능.** 직전 검토서의 7번과 13~19번을 같은 실패 조건으로 대조했다. 새로 확인한 출력 표기·배치의 극단 사례 2건은 다음 단계로 이월한다. 아래 경로와 줄 번호는 WPF worktree 기준이다.

## 기존 8건 판정

| 번호 | 판정 | 수정 동작과 시험 근거 |
|---|---|---|
| 7. 미인식 PDF 드라이버 | 해결 | 인쇄 미리보기에서 사용자가 출력 방식을 PDF로 선택하면 준비된 PDF 바이트를 직접 저장한다. 자동 인식 대상 밖인 같은 드라이버에서 ‘프린터 인쇄’를 선택하면 장치로 전송한다. 시험은 Adobe PDF Converter를 설정하고 두 선택의 대화상자·스풀 호출 수를 각각 0·0과 1·1로 고정했다. 저장 파일에서 한글 이름과 내장 글꼴도 확인한다. `src/DutySetter.App/Views/PrintPreviewPanel.cs:48`, `src/DutySetter.App/Views/PrintPreviewPanel.cs:104`, `tests/DutySetter.App.UiTests/PrintQaRegressionTests.cs:14` |
| 13. 생성 기호와 기존 기호 충돌 | 해결 | 원래 기호를 모두 예약한 뒤 새 기호를 부여하고 미배정은 날짜·유형 ID별로 센다. 시험은 원래 ‘주1’을 유지하고 두 ‘주’가 ‘주2·주3’이 되며, 12월 2일에 주2와 주1이 각각 1자리라고 단언한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:46`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:134`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:32` |
| 14. 날짜 예외의 벽걸이형 시간 기호 | 해결 | 여러 유형이면 날짜 칸에 실제 적용된 기호를 표시한다. 시험은 토요일인 5일의 예외 배정을 ‘당1가하늘’, 12일을 ‘당2나도윤’으로 읽고 범례의 시작·종료 시간도 각각 09시·09시와 08시·08시로 고정했다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:76`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:223`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:59` |
| 15. 사람별 횟수 부록의 쪽 경계 | 해결 | 유형명·횟수를 한 항목으로 배치하고 이어지는 쪽에 담당자와 총계를 다시 적는다. 시험은 쪽마다 담당자를 새로 읽어 2명 × 100유형의 200항목을 중복 없이 대조한다. 가하늘의 1번과 나도윤의 100번만 1회, 나머지는 0회로 고정했다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:385`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:419`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:67` |
| 16. 하루 미배정 90자리 | 해결 | 미배정은 유형별로 묶고 각 행에 필요한 높이만 배정한다. 시험은 30명 표가 2쪽에 들어가고, 마지막 행에 ‘형01×30/형02×30/형03×30’, 합계 90, 날짜별 내역에 각 30자리가 남는지 확인한다. 용지 밖 글자도 검사한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:328`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:334`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:111` |
| 17. 100자 제목과 상태 겹침 | 해결 | 벽걸이형은 제목·상태를 함께 줄바꿈하고, 달력형과 사람별은 상태 너비를 확보한 뒤 제목 줄 수만큼 표를 내린다. 시험은 양식별 실제 PDF 각 쪽에서 입력 제목 전체와 상태를 찾고 줄 수와 글자 좌표를 검사한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:113`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:135` |
| 18. 긴 휴일 이름 유실 | 해결 | 칸에 다 들어가지 않는 이름에는 ‘휴일*’를 표시하고 하단이나 별도 쪽에 날짜와 전체 이름을 싣는다. 두 양식 시험은 앞부분이 같고 끝이 다른 이름을 각각 12월 5일과 12일에 대응시켜 PDF 본문과 대조한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:123`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:141`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:165` |
| 19. 긴 담당자명 때문에 월 전체 축소 | 해결 | 긴 이름을 날짜 칸 너비에 맞춰 나누고 필요하면 다음 쪽에 이어 쓴다. 시험은 50자 이름을 포함한 공동 자리의 두 이름과 구분점, 일반 담당자 이름을 PDF에서 읽는다. 이름 글자의 하한을 7pt로 고정하고 이어지는 쪽이 생기는 입력도 포함한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:194`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:237`, `tests/DutySetter.App.UiTests/PdfRecheckTests.cs:183` |

## 다음 단계로 이월하는 신규 P2

| 경우 | 실패 시나리오와 기대 동작 |
|---|---|
| 벽걸이형에서 한 쪽보다 긴 교대 범례 | 한글 50자 이름을 가진 100유형이 짧은 기호를 공유하면 기호·이름·시간을 이은 범례 전체가 부록의 단일 항목이 된다. 부록은 항목을 쓰기 전에 한 번만 쪽을 바꾸므로 항목 자체가 한 쪽보다 길면 끝부분이 용지 아래로 나간다. 교대별로 항목을 나눠 마지막 유형까지 읽을 수 있어야 한다. `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:128`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:139`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:392`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:399` |
| 사용자가 지정한 기호가 미배정 수량 표기와 같음 | ‘주’와 ‘주×2’는 함께 저장할 수 있는 서로 다른 기호다. 첫 유형 2자리가 빈 날과 둘째 유형 1자리가 빈 날 모두 사람별 표의 미배정 칸에는 ‘주×2’로 찍힌다. 날짜별 상세 내역과 합계는 정확하다. 칸 안에서도 원래 기호와 수량을 구분할 수 있어야 한다. `src/DutySetter.Domain/Validation/SettingsValidator.cs:36`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:50`, `src/DutySetter.Output/Pdf/PdfPrintComposer.cs:328` |

## 확인 범위

WPF 소스와 회귀 시험의 기대값을 읽고, `artifacts/qa-pdf-recheck/`의 기호 충돌, 날짜 예외, 100유형 부록, 90자리 미배정, 긴 제목 및 공동 자리 이어쓰기 PNG 표본을 대조했다. 위 8건의 핵심 정답은 시험 입력과 고정 문자열·수치·좌표 조건에서 온다. 최종 TRX 5개에는 합계 778건 통과, 실패 0건이 기록돼 있다. 빌드·시험 재실행 및 실물 프린터 출력은 이번 판정 범위에서 제외했다. 이월 2건은 코드 경로를 추적한 결과다.
