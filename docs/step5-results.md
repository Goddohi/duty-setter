# Step 5 — 생성 흐름, 달력 검토·수정, 확정

작업일: 2026-12-10. WPF worktree / 브랜치 `WPF`. 시작 시 깨끗한 작업 트리와 `c974b73`, `7ed6631`, `df7c4d4`를 확인했습니다. 기존 앱 PID 13732는 첫 빌드 전에 종료했습니다. 커밋·푸시는 하지 않았습니다.

## 구현과 사용

왼쪽 **근무표 만들기**에서 연월을 입력하고 **이 달 불러오기**를 누릅니다. 첫 달·전달 확정 없음·복원 불일치·모드 복귀 시 다음 차례/보류/패턴 위치를 확인하기 전에는 생성하지 않습니다. 패턴 없는 공정성에는 위치 입력이 없습니다. **근무표 만들기**는 초안을 자동 저장하며 **달력에서 검토·수정**으로 검토합니다. 날짜 버튼은 새 근무 입력, 실제 칸은 사람·유형 수정 또는 삭제를 엽니다. 두 격자에서 같은 편집기를 사용하고 변경 칸은 `Origin=Manual`입니다.

- GeneratePage, RosterPage, CalendarGrid, PersonDayGrid, CellEditorPopup, ViolationPanel, InfeasibleReportView, StartPositionForm, RosterViewModel을 기존 MainWindow에 연결했습니다.
- Design `d76ab6f`의 `docs/design/ui/` 토큰·달력/우측 수정 영역·경고/해결 흐름을 따랐습니다. 사용자 데이터가 들어가는 콤보의 실제 표시와 1280×800 렌더 결과를 확인했습니다. 검토용 디자인 도구막대는 넣지 않았습니다.
- 격자는 Table AutomationPeer와 실제 칸별 `yyyy-MM-dd_WorkerId_ShiftTypeId` AutomationId를 제공합니다. 휴무/빈칸은 `휴무`, 미배정은 `미배정` 대체 문자열입니다. 사람×날짜의 배정 없는 칸도 사람 ID를 포함하고 해당 사람을 편집기에 미리 선택합니다. 날짜 선택·키보드 방향키·Enter로 접근할 수 있습니다.
- 기본 시드는 `unchecked((int)FNV1a64(UTF8(yearMonth + ":" + settingsVersion)))`입니다. 숫자 편집/탐색 한도 UI는 없습니다. 다른 결과는 현재 저장 시드+1이고, 일반 재생성은 현재 월·설정 버전의 기본 시드를 사용합니다.
- 실제 Generator를 `Task.Run` + CancellationToken으로 실행하고 진행 막대·취소 버튼을 제공합니다. 기존 엔진의 취소 확인 간격을 사용합니다. 취소 결과는 저장하지 않고 이전 초안/확정본을 유지합니다. Step 1 BackgroundProbe를 제거하고 패키지 self-test도 실제 Generator 호출로 바꿨습니다.
- 초안/확정본의 재생성은 수동 칸을 포함한 전체 덮어쓰기를 확인합니다. 확정 해제는 영향 달을 경고합니다. 현재 설정 적용은 명시 확인 후 칸을 유지하고 스냅숏·평가를 갱신합니다. 확정본은 설정 변경으로 표시/보관 위반을 바꾸지 않습니다. 고정·부분 재생성 메뉴는 없습니다.
- 위반은 요약·날짜·칸·오른쪽 설명에서 확인합니다. 긴 목록은 처음 10건과 펼침 목록을 제공하며 선택한 사람의 경고를 먼저 보여 줍니다. 확인 대화상자 1회로 위반이 있어도 확정할 수 있습니다. 확정본의 보관 위반과 현재 경계·장부 기준 경고를 따로 표시합니다.
- 수동 수정 결과와 재평가 경고는 먼저 표시한 뒤 저장을 완료합니다. 저장 중에는 추가 편집/확정을 막습니다. 저장 실패 시 직전 초안/평가로 돌아가 실패를 표시하며, 직전 파일 보존과 재시도를 시험했습니다.

## 저장 호환성과 이력

**Step 2 Domain 저장 형태, schemaVersion 1, 라이브러리 버전은 바꾸지 않았습니다.** 기존 DraftRoster를 `drafts/yyyy-MM.json`, ConfirmedRoster를 `confirmed/yyyy-MM.json`에 JsonStore로 저장합니다. 확정 해제는 초안을 먼저 저장한 뒤 파일 잠금·상위 버전 검사·100ms×5 재시도가 있는 삭제 경로를 사용하고 원본 확정본을 `.bak`에 남깁니다.

RosterReview는 수동 칸을 재생성하지 않고 현재/스냅숏 설정, 과거 확정본의 당시 시각, 필요한 장기 이력으로 재평가하고 장부를 계산합니다. 전달 재확정/해제는 이후 확정본의 OpeningBaselines·Baselines·History 참조를 다시 계산합니다. 이후 달의 칸·당시 Settings·EndPositions·TurnEvents·RetainedViolations는 유지합니다. 이력 부족은 경계 검사 일부 안 됨으로 표시합니다. 후속 월별 저장 전체가 하나의 파일 트랜잭션은 아니며 중간 I/O 오류 시 완료하지 못한 재계산을 오류로 안내합니다.

## 시험 범위와 기대값

기대값은 develop 계획 §3·Step 5·§5와 QA 매트릭스 원문에서 가져왔습니다. 원문을 수정하지 않았습니다. `GenerateFlowTests`, `EditConfirmTests`의 신규 **28개**와 기존 설정 UI 49개를 함께 실행했습니다. STA에서 실제 WPF 컨트롤·선택/클릭 이벤트·저장 경로를 사용하며, 확인 대화상자의 응답은 주입한 콜백으로 검증합니다. 외부 OS 입력 도구로 MessageBox를 클릭한 시험은 아닙니다.

| AC / T ID | 확인한 내용 |
|---|---|
| AC6, T03/T05 | 28/29/30/31일 날짜 버튼, 월 밖 칸 0. F-OWN 26칸·평일/토요일 고정 배정·휴일 소비 0·다음 C/C |
| AC7 | F-4 위치 폼 경로, A 24회/B·C·D 23회, 12-31 B 모닝/A 휴무 |
| AC8, T21 | F-6 실제 생성 칸에서 총/주말/유형 편차≤1·시간≤8시간·필수 위반0. 고정 기본 시드 벡터·같은 입력 재생성·다른 결과+1·재시작 |
| AC9, T36 | 필요2/가능1·12-15 PROVEN과 10노드 BUDGET을 구별, 설정/초안 해결 버튼 |
| AC10, T23/T25/T27/T44/T45 | 최초 확인 전 생성 차단, 수동 말일 수정 후 다음 A 확인, 마지막 순서대로 다음 C로 모드 복귀, 보류 B/일반 다음 A 재시작·01-04 B/05 A. 퇴사/탈퇴/차례 잃음 세 경우 01-04 A·보류 제거 사유 |
| AC11, T27 | 두 격자 실제 사람·유형 수정→Manual→저장/재로드. AutomationPeer/AutomationId·빈 사람 칸 편집. 재생성 덮어쓰기 취소 시 원본 바이트 보존 |
| AC12, T17/T20/T49 | 중첩·하루 상한·기간 위반 수동 허용/경고, 동일 키 중복 차단. 같이 A/B+B/C에서 C 삭제 시 B/C 실제 B칸·양쪽 사람·12-02 경고, 복원 시 제거. F-30 실제 신규 위반/수요 부족의 렌더 시간 |
| AC13, T28/T29/T52 | 위반3건 확인1회·확정/재시작·이름/색/시각/규칙 변경 후 스냅숏 유지. 현재 설정 적용 전 불변/적용 후 칸 유지 재평가. 후속 확정의 칸/보관 위반 불변·장부 변경(A10/B12)·해제 취소/영향 달 안내 |
| T30 | 전달 나이트22–06의 당시 시각 사용·01-01 간격0/위반1. 11-30 이후 40일 휴무 규칙, 12월 확정 무근무를 건너 이력 탐색, 11월 없으면 이력 부족 |
| T04/T06/T31/T35/T36 | 범위 밖 휴일 배너·바로가기, 잘못된 월/미완성 설정 안내. 취소 시 기존 초안 바이트 불변. 파일 잠금 수정 실패/재시도. 고정·부분 재생성 메뉴 없음 |

T13–T16/T19/T22/T24/T26/T37/T42/T43 등 기존 엔진/Domain 배정 시험은 전체 시험으로 회귀 확인합니다. T52의 출력 일치는 Step 6 범위입니다.

## 최초 Step 5 실행 결과 (QA 수정 전)

당시 전체 시험은 **467 통과 / 0 실패 / 0 건너뜀**입니다. Domain 164, Engine 210, Storage 16, WPF UI 77(신규 28+기존 49)입니다. 이후 QA 수정의 최종 결과는 문서 끝 절에 기록합니다. 당시 증거는 `artifacts/step5/final-complete/`의 `2026-12-10_15_24_58`, `15_24_59`, `15_24_59[1]`, `15_25_00` TRX 4개입니다.

| 검증 | 실제 결과 |
|---|---|
| locked restore | 종료 0 |
| Release build | 종료 0, **경고 0 / 오류 0** |
| architecture / banned API | PASS / PASS. Domain·Engine의 금지 API 음성 컴파일 포함 |
| stable hash processes | 실제 해시 3개 벡터, 별도 2개 .NET 프로세스 일치 PASS |
| engine processes | 기본 시드 29,713 / 명시 시드 15,183바이트, 각각 별도 2개 프로세스 일치 PASS |
| 생성 중 UI Dispatcher | F-30 최대 **34.990ms**, 기준 <200ms PASS |
| 생성 취소 | **15.275ms**, 기준 <1초 PASS. 이전 초안 143,205바이트 불변 |
| F-30 신규 수동 위반 표시 | 실제 표시된 WPF 창에서 휴가·연속 위반 **81.103ms**, 수요 부족 **97.812ms**, 각각 <200ms PASS |
| publish / 패키지 exe self-test | 종료 0 / 종료 0. 실제 생성 496칸, UI thread2→worker8→UI2, 취소29.2681ms, Dispatcher 최대44.4468ms, previewLoaded=true |
| PackageVerifier | PDF/XPS 12문자열·1쪽·맑은 고딕·경계/기준선 PASS |
| diff check | 종료 0 |

수동 수정 표시 시험은 저장 완료 시간과 구분합니다. 위반이 없던 대상에게 실제 칸을 옮겨 새 휴가/연속 위반이 생기는 것을 확인하고 다음 렌더까지 측정합니다. 수요 부족도 실제 칸 삭제 후 다음 렌더까지 측정합니다. 이후 별도로 Busy 해제(저장 완료)를 기다리고 저장·재로드/오류 복구 시험을 수행합니다. 임계값은 원문 그대로 유지했습니다.

초기 구현은 수정마다 달력 전체를 재구성해 493.100ms로 실패했습니다. 날짜별 재사용·긴 경고 목록의 지연 생성으로 개선했으나 저장 완료까지 기다리던 중간 시험에서 209.685/227.853/330.713ms 실패도 관측했습니다. 최종 구현은 재평가 결과 표시와 파일 저장 완료를 분리했고 수정 대상의 오른쪽 경고를 우선 표시합니다. 처음 전체 실행에는 약 12시간의 경과 시간 공백도 기록되어 그 경과 값을 정상 성능 측정으로 쓰지 않았습니다. 이전 실패 증거는 `artifacts/step5/{first,third,performance,final,final-serial,preview-before-save}`에 남아 있습니다. 최종 PASS로 이 기록을 덮어쓰지 않았습니다.

실행 명령(작업 위치 WPF):

```powershell
dotnet test tests/DutySetter.App.UiTests -c Release --filter 'FullyQualifiedName~GenerateFlowTests|FullyQualifiedName~EditConfirmTests' --logger trx --results-directory artifacts/step5/first
dotnet test tests/DutySetter.App.UiTests -c Release --logger trx --results-directory artifacts/step5/ui-final
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step5/final
dotnet test DutySetter.sln -c Release -m:1 --logger trx --results-directory artifacts/step5/final-serial
dotnet test tests/DutySetter.App.UiTests -c Release --filter 'FullyQualifiedName~AC12_F30ManualWarnings|FullyQualifiedName~FailedManualSave' --logger trx --results-directory artifacts/step5/preview-before-save2
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step5/final-complete
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
dotnet publish src/DutySetter.App/DutySetter.App.csproj -c Release --no-restore -o artifacts/step5/publish
$step5Output = Join-Path (Get-Location) 'artifacts/step5/패키지-한글'
$step5Probe = Start-Process -FilePath (Join-Path (Get-Location) 'artifacts/step5/publish/DutySetter.App.exe') -ArgumentList "--self-test --output `"$step5Output`"" -WindowStyle Hidden -PassThru -Wait
$step5Probe.ExitCode
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step5/패키지-한글
git diff --check
```

`first`의 최초 컴파일은 시험 입력의 WorkRelationParams 인수 순서를 수정해야 했습니다. 첫 실행은 15 통과/6 실패였으며, QA 원문에 맞춰 테스트 입력에 필수 휴가 규칙·1월 1일 내장 휴일을 포함하고 시드 벡터의 입력 버전을 고정했습니다. 관계의 실제 배정 칸과 양쪽 WorkerIds를 구별해 단언했습니다. 원문 기대값이나 제품 계산을 기대값 생성기로 바꾸지 않았습니다. 이후 21개 초기 시험 통과, 보강 후 UI 77개 통과를 거쳐 위 최종 전체 결과를 얻었습니다.

## 미충족·제한

- **기존 엔진의 F-30 목표는 여전히 미달입니다.** 최종 회귀의 G1 seed0은 11,903.063ms, OK_WITH_WARNINGS, 필수 위반0·공평 위반1로 측정됐습니다. AC6/8의 F-30 5초·공평 목표를 충족했다고 주장하지 않습니다. G2도 26,504.625ms·공평 위반1입니다. 계획 §8의 이월된 측정 항목이며 Step 5에서 탐색 엔진·게이트 기대값은 바꾸지 않았습니다. G5 seed0은 2,186.005ms, 계획상 통과로 기록됐습니다. 이 측정 게이트를 포함한 dotnet test 종료 0과 목표 미달을 구별합니다.
- 최초 보고의 통과 수치는 당시 존재한 시험 범위입니다. 당시 T49 UI 시험은 같이 관계의 12-02 수동 수정만 확인했으며, 분리 관계와 기간 밖 수정까지 완료했다고 볼 수 없었습니다. 아래 QA 결함 수정 절에서 두 관계·기간 안팎의 신규 UI 검증을 별도로 기록합니다. T52 출력 일치, 실제 인쇄/출력 화면·설치본 완성은 Step 6 범위입니다. 당시 PackageVerifier는 기존 self-test 출력 회귀 확인이며 `verify_xlsx.py`와 외부 주입 DLL의 엄격한 패키지 격리 게이트를 해결한 것은 아닙니다.
- 외부 FlaUI/OS 입력 경로, 고대비·모든 DPI/키보드 조합을 종합 검증한 것은 아닙니다. 실제 WPF 컨트롤·AutomationPeer와 렌더 시험을 수행했습니다. 렌더 증거: `artifacts/step5/calendar-review.png`.
- 최초 구현은 월별 원자 저장만 제공했고 후속 실패의 영속 복구 경로가 없었습니다. QA 수정 후 재생성은 복구 저널로 초안·확정본 삭제·후속 저장을 함께 복원합니다. 확정·해제는 현재 달 커밋과 재계산 요청을 함께 저장하고 후속 실패 시 요청을 유지해 재시작/재시도로 완료합니다. 운영체제 전원 장애까지 실제로 발생시킨 시험은 수행하지 않았습니다.

## 변경 파일

```text
src/DutySetter.App/MainWindow.xaml
src/DutySetter.App/MainWindow.xaml.cs
src/DutySetter.App/ViewModels/SettingsViewModel.cs
src/DutySetter.App/ViewModels/RosterViewModel.cs
src/DutySetter.App/Controls/RosterGridBase.cs
src/DutySetter.App/Controls/CalendarGrid.cs
src/DutySetter.App/Controls/PersonDayGrid.cs
src/DutySetter.App/Controls/CellEditorPopup.xaml
src/DutySetter.App/Controls/CellEditorPopup.xaml.cs
src/DutySetter.App/Views/FlowUi.cs
src/DutySetter.App/Views/GeneratePage.xaml
src/DutySetter.App/Views/GeneratePage.xaml.cs
src/DutySetter.App/Views/RosterPage.xaml
src/DutySetter.App/Views/RosterPage.xaml.cs
src/DutySetter.App/Views/StartPositionForm.xaml
src/DutySetter.App/Views/StartPositionForm.xaml.cs
src/DutySetter.App/Views/ViolationPanel.xaml
src/DutySetter.App/Views/ViolationPanel.xaml.cs
src/DutySetter.App/Views/InfeasibleReportView.xaml
src/DutySetter.App/Views/InfeasibleReportView.xaml.cs
src/DutySetter.App/SelfTest/PackagedSelfTest.cs
src/DutySetter.Engine/RosterReview.cs
src/DutySetter.Engine/BackgroundProbe.cs (삭제)
src/DutySetter.Storage/JsonStore.cs
tests/DutySetter.App.UiTests/Step5Fixtures.cs
tests/DutySetter.App.UiTests/GenerateFlowTests.cs
tests/DutySetter.App.UiTests/EditConfirmTests.cs
docs/step5-results.md
```

실행 명령:

```powershell
Set-Location '.'
dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release
```

최종 일반 앱은 PID **45912**로 다시 실행했습니다. 창 제목 `근무표 · 설정`, Responding=True를 확인했으며 저장된 설정이 있으면 근무표 만들기 화면으로 시작합니다. 커밋·푸시는 하지 않았습니다.

## QA 결함 수정

2026-12-10. WPF 브랜치에서 앞선 Step 5 미커밋 변경을 보존하고 진행했습니다. PID 45912는 첫 빌드 전에 종료했습니다. 계획/QA 원문, Step 2 Domain 레코드·schemaVersion·패키지 버전은 바꾸지 않았습니다.

먼저 QaStep5DefectTests와 기존 EditConfirmTests의 T44 누락 사례를 작성했습니다. 수정 전 재현 실행은 **8 실패 / 7 통과 / 건너뜀 0**입니다. 7개 T49 대조 사례는 기존 동작에서도 통과했고, 문서의 검증 공백을 채우는 시험입니다. 후속 저장 중 취소 시험은 시작 위치를 명시 확인해 실제 저장 구간에 들어가도록 보강한 뒤 별도 red-following 실행에서 **1 실패**(기대 CANCELLED, 실제 OK_WITH_WARNINGS)를 확인했습니다. 실패를 통과로 바꾸기 위해 계획·QA 기대값을 수정하지 않았습니다.

| QA 결함·원문 근거 | 수정·검증 |
|---|---|
| P1 교체/삭제 실패와 저장 중 취소. 계획 Step 5, QA T31/T36의 직전 데이터 보존·취소 저장 금지 | JsonStore.SaveBatchAsync가 초안 교체·확정본 삭제·후속 월 저장의 원본과 .bak 바이트를 유지하는 영속 복구 저널을 먼저 저장합니다. 삭제 실패·취소 시 복원하고, 프로세스 중단으로 남은 저널은 다음 열기 전에 복구합니다. 동일 CancellationToken을 생성·후속 계산·모든 저장/삭제·최종 커밋 경계에 전달합니다. 삭제 잠금 오류와 삭제 대기 중 취소, 후속 저장 대기 중 취소에서 원본 파일 바이트 불변을 확인했습니다. 복구 자체가 실패하면 기록을 남기고 복구 필요를 표시하며 보존 완료로 안내하지 않습니다. |
| P2 수동 삭제가 차례 불일치에 잡히지 않음. QA T27 및 이번 삭제 사례 | 남아 있는 Manual 칸만 보던 검사에 재생 기대 칸의 누락 비교를 추가했습니다. F-OWN 12-31 B 삭제 후 실제 마지막 12-30 A에 따른 다음 B를 제시하고 확인 전 생성하지 않습니다. 보류 이행 칸 삭제도 확인을 요구하며 삭제된 이행의 보류 후보를 확인 목록에 제시합니다. 확정본의 보관 칸을 자동 변경하지 않습니다. |
| P2 후속 재계산 실패의 영속 상태·재시도 없음. QA T28/T52/U12 | 현재 달 확정/해제와 maintenance/recalculate.json 요청을 함께 저장합니다. 후속 실패 시 재계산 필요 표시와 복구·후속 재계산 재시도 버튼을 남깁니다. 재시작은 요청을 처리한 뒤 월을 평가하며 실패하면 Evaluation을 비워 오래된 OpeningBaselines를 현재 평가로 제시하지 않습니다. 자동 복구·잠금 유지 중 재시작→해제 후 UI 재시도·확정 해제 후 재시도 모두 확인했습니다. 후속 칸/보관 위반은 동일하고 재확정 후 1월 OpeningBaselines A=5/B=7을 고정 단언합니다. |
| P2 저장 보류 누락을 자동 채택. QA T44의 당시 입력 재생+확인 | QueueDeferred의 트랙 키 누락을 확인 사유로 추가했습니다. 재생 제안은 일반 다음 A·보류 B(12-31, index1)이며 확인 전 생성은 차단합니다. EditConfirmTests의 기존 재시작 사례에 저장 보류를 실제로 제거하는 단계를 추가했습니다. 엔진의 기존 자동 채택 시험도 QA 원문대로 재생+확인 요청으로 바로잡고, 명시 확인한 입력으로 01-04 B·보류 이행을 검증했습니다. |
| P2 다른 결과 버튼이 입력 월 무시. 계획 Step 5, QA S35/T21 | 일반 생성과 다른 결과 버튼이 같은 월 입력 처리 함수를 사용합니다. 실제 다른 결과 버튼에서 2027-01 입력·해당 달 저장 시드100→101·12월 파일 바이트 불변을 확인했습니다. 기존 기본 시드 벡터/재생성/+1 시험도 실제 Generate/DifferentResult 버튼 경로로 바꿨습니다. |
| P2 T49 완료 범위 과장. QA T49 | 최초 보고의 한정된 검증 범위를 본문에 정정했습니다. 신규 UI 시험은 같이/분리 각각 12-01·02·03·04, 총8개입니다. 같이 A/B+B/C에서 C 삭제, 분리 A/B+B/C의 A/C 배정에서 A→B 수정 경로를 실제 격자/편집기/확정/재로드로 실행합니다. 기간 밖 위반0·기간 양 끝 ruleId BC의 위반1, 날짜·양쪽 사람·실제 칸·보관 위반을 고정 단언합니다. 기존 구현이 이 대조 사례를 통과했으므로 관계 판정 코드를 임의로 변경하지 않았습니다. |

원문 기대값과 별개로 저장 장치 보존 시험의 기대값은 작업 직전 파일의 실제 바이트입니다. BatchRecoveryTests 4개는 실제 파일 공유 잠금 실패의 원본/.bak 복원, 중단 저널을 새 Store에서 복구, 상위 schema 덮어쓰기 금지, 신규 초안까지 되돌리는 삭제 구간 취소를 검증합니다. 저널 복구는 잔여 저널을 구성한 재시작 모의 시험이며 실제 전원 장애 시험은 아닙니다. 복구 저널과 재계산 요청은 Storage 운영 메타데이터이며 Domain 저장 형태를 수정한 것이 아닙니다.

### 최종 결과

전체 **488 통과 / 0 실패 / 0 건너뜀**입니다. Domain 164, Engine 210, Storage 20, WPF UI 94. 신규 시험은 UI 17개와 Storage 4개이고 기존 T44·시드 시험도 보강했습니다. 결함 재현 및 보강 필터는 UI 18개·Storage 4개 통과입니다.

| 확인 | 실제 결과 |
|---|---|
| locked restore | 종료 0 |
| Release build | 종료 0, 경고 0 / 오류 0 |
| 전체 dotnet test | 종료 0, 488 통과 / 실패0 / 건너뜀0 |
| architecture / banned API | PASS / PASS |
| stable hash processes | 3벡터·별도2개 프로세스 일치 PASS |
| engine processes | 기본29,713 / 명시15,183바이트, 각각 별도2개 프로세스 일치 PASS |
| F-30 신규 위반 / 수요 부족 렌더 | 73.167ms / 68.460ms, 각각 <200ms |
| F-30 Dispatcher 최대 / 생성 취소 | 37.945ms / 15.806ms, 각각 <200ms / <1초 |
| diff check | 종료 0 |

최종 TRX: artifacts/step5/qa-fixes/final/의 2026-12-10_15_57_00(Domain), 15_57_01(Storage), 15_57_01[1](Engine), 15_57_04(UI) 파일 4개입니다. 첫 전체 회귀 full-first는 기존 T44 시험의 잘못된 자동 채택 기대 때문에 Engine 209통과/1실패였고 다른 프로젝트는 모두 통과했습니다. 그 시험을 원문의 확인 계약으로 수정한 뒤 전체를 다시 통과시켰습니다.

실행 명령:

~~~powershell
dotnet test tests/DutySetter.App.UiTests -c Release --filter 'FullyQualifiedName~QaStep5DefectTests|FullyQualifiedName~T44_T45_DeferredStateSurvives' --logger trx --results-directory artifacts/step5/qa-fixes/red
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~T31_CancelDuringFollowingSave --logger trx --results-directory artifacts/step5/qa-fixes/red-following
dotnet test tests/DutySetter.App.UiTests -c Release --filter 'FullyQualifiedName~QaStep5DefectTests|FullyQualifiedName~T44_T45_DeferredStateSurvives' --logger trx --results-directory artifacts/step5/qa-fixes/expanded-ui
dotnet test tests/DutySetter.Storage.Tests -c Release --filter FullyQualifiedName~BatchRecoveryTests --logger trx --results-directory artifacts/step5/qa-fixes/storage
dotnet test tests/DutySetter.Engine.Tests -c Release --filter FullyQualifiedName~T44_MissingDeferredState --logger trx --results-directory artifacts/step5/qa-fixes/t44-engine
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~T21_SeedDefaultAndDifferentResult --logger trx --results-directory artifacts/step5/qa-fixes/seed-buttons
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step5/qa-fixes/final
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
git diff --check
~~~

이번 QA 수정에서 변경한 파일:

~~~text
src/DutySetter.Storage/JsonStore.cs
src/DutySetter.Storage/JsonStore.Batch.cs
src/DutySetter.Engine/Carry/QueueStateRecovery.cs
src/DutySetter.App/ViewModels/RosterViewModel.cs
src/DutySetter.App/Views/GeneratePage.xaml.cs
src/DutySetter.App/Views/RosterPage.xaml.cs
tests/DutySetter.Storage.Tests/BatchRecoveryTests.cs
tests/DutySetter.Engine.Tests/PositionRecoveryTests.cs
tests/DutySetter.App.UiTests/QaStep5DefectTests.cs
tests/DutySetter.App.UiTests/EditConfirmTests.cs
tests/DutySetter.App.UiTests/GenerateFlowTests.cs
docs/step5-results.md
~~~

이번 QA 6건의 미충족 항목은 없습니다. 기존 F-30 G1/G2 공평·시간 목표 미달은 별개로 유지되며 이번 최종 회귀에서 G1 11,890.965ms/공평 위반1, G2 25,216.801ms/공평 위반1입니다. 게이트 기대값·탐색 엔진을 변경하지 않았습니다. 패키징/PDF/xlsx·외부 OS 입력·실제 전원 장애 검증은 이번 요청에서 재실행하지 않았습니다. 커밋·푸시는 하지 않았습니다.

QA 수정 후 일반 앱을 PID **27548**로 재실행했습니다. 창 제목 `근무표 · 설정`, Responding=True를 확인했습니다. 실행 명령은 `dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release`입니다.

### QA 재확인 — 삭제된 이행과 보류의 정확한 짝 복원

2026-12-10. 기존 WPF 미커밋 변경을 보존했습니다. 앱 PID 27548은 첫 빌드 전에 종료했습니다. 이번 변경은 QueueStateRecovery.cs, 신규 DeferredFulfillmentRecoveryTests.cs, 이 문서에 한정합니다. Domain 저장 형태·schemaVersion·패키지 버전·계획·QA 원문을 변경하지 않았습니다.

실패 시험을 먼저 작성했습니다. 수정 전 **2 실패 / 0 통과**, 수정 후 같은 시험 **2 통과 / 0 실패**입니다.

- 월초 보류가 있는 경로: B의 11-30 보류를 12-01에 이행하고, B를 12-08 새로 보류한 뒤 12-09 이행한 칸을 삭제합니다. 수정 전에는 이미 소비한 11-30 보류가 복원됐습니다.
- 월초 보류가 없는 경로: B를 12-01 보류→12-02 이행한 뒤 12-08 새로 보류→12-09 이행한 칸을 삭제합니다. 수정 전에는 최초 Deferred 이벤트인 12-01이 복원됐습니다.
- 두 입력 모두 C는 12-07 보류 후 월말까지 불가입니다. 기대값은 이번 QA 재확인 예와 QA S45/U09/T43–T44의 FIFO 계약에 따라 **C(12-07, index2) → B(12-08, index1)**로 고정했습니다. 날짜·당시 순서·목록 순서를 직접 단언하며 구현으로 기대값을 계산하지 않습니다. 명시 확인한 복원 제안을 다음 달 생성 입력으로 전달했을 때도 **01-04 C → 01-05 B**, 두 칸 모두 보류 이행임을 고정 단언합니다.

복원은 월초 보류를 초기 상태로 삼고, 당시 스냅숏을 재생한 처리 이력의 Deferred/Fulfilled/Removed를 날짜·같은 날짜의 발생 순서대로 적용합니다. Fulfilled마다 실제로 소비한 DeferredTurn을 날짜·근무자 키에 연결하고, 삭제된 이행 칸에 대응하는 값만 복원합니다. 따라서 먼저 소비한 월초 보류나 최초 보류 이벤트를 다시 선택하지 않습니다. 대응값이 없으면 날짜를 임의로 만들지 않고 확인 사유를 남깁니다. 기존 차례·보류 확인 전 생성 차단은 유지합니다.

재현/통과 증거: artifacts/step5/qa-fifo/red 및 green의 TRX. 최초 시험 컴파일에서 xUnit2031 분석기 지적(Assert.Single의 필터 overload)을 수정한 뒤, 제품 코드를 고치기 전에 두 날짜 불일치 실패를 확인했습니다.

최종 전체 **490 통과 / 0 실패 / 0 건너뜀**: Domain 164, Engine 212, Storage 20, WPF UI 94. 최종 증거는 artifacts/step5/qa-fifo/final의 2026-12-10_16_09_33, 16_09_34, 16_09_34[1], 16_09_38 TRX 4개입니다.

| 검증 | 실제 결과 |
|---|---|
| locked restore | 종료 0 |
| Release build | 경고 0 / 오류 0, 종료 0 |
| architecture / banned API | PASS / PASS |
| stable hash processes | 3벡터·별도2개 프로세스 일치 PASS |
| engine processes | 기본29,713 / 명시15,183바이트, 각각 별도2개 프로세스 일치 PASS |
| F-30 신규 위반 / 수요 부족 표시 | 44.110ms / 55.043ms |
| F-30 Dispatcher 최대 / 취소 | 34.596ms / 92.802ms |
| diff check | 종료 0 |

실행 명령:

~~~powershell
dotnet test tests/DutySetter.Engine.Tests -c Release --filter FullyQualifiedName~DeferredFulfillmentRecoveryTests --logger trx --results-directory artifacts/step5/qa-fifo/red
dotnet test tests/DutySetter.Engine.Tests -c Release --filter FullyQualifiedName~DeferredFulfillmentRecoveryTests --logger trx --results-directory artifacts/step5/qa-fifo/green
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step5/qa-fifo/final
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
git diff --check
~~~

이번 P2의 미충족 항목은 없습니다. 기존 F-30 목표 제한은 유지됩니다(G1 11,686.241ms·공평 위반1, G2 26,806.765ms·공평 위반1). 패키징·출력·외부 OS UI 시험은 이번 한정 수정에서 재실행하지 않았습니다. 커밋·푸시는 하지 않았습니다.

수정 후 앱을 PID **42116**으로 재실행했습니다. `근무표 · 설정`, Responding=True를 확인했습니다.
