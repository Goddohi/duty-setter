# 간단 UI 결과 — 2026-12-15 ~ 2026-12-16

> 이 문서는 작업별 누적 기록이다. 현재 동작·최종 검증은 마지막 「배지·드롭·시작 기준 재검토」 절을 따른다. 초기 절의 DatePicker/같이·따로 UI, 엔진·모델 무변경 및 기존 같이 관계를 같은 날로 표시한다는 설명은 후속 요청으로 대체됐다. 현재 간단 화면의 같이는 모두 한 자리이며, 선택적 속성을 추가하되 schemaVersion 1·기존 파일 읽기 호환을 유지한다.

승인 기준: develop worktree `docs/design/simple/README.md`, Main/Holidays/Shifts/Roster.dc.html 및 사용자 후속 결정. WPF 브랜치에서 기존 미커밋 Step 6 위에 작업했다. 엔진·Domain Settings·JSON 스키마·라이브러리 버전은 변경하지 않았다. 커밋·푸시 없음.

## 동작

- 메뉴는 명단 / 휴일 관리 / 근무 설정 / 근무표 네 개뿐이다. 첫 실행 마법사와 패턴·순번·강도·세부 규칙 메뉴는 연결하지 않는다.
- 명단: 한 표에서 이름·DatePicker 입퇴사일, 상대와 기간의 같이/따로 추가·삭제. 관계는 켬/필수 고정. 삭제는 기존 보관 형태로 변환하며 과거 확정 스냅숏은 유지한다. 퇴사일 당일까지 근무 가능하다.
- 휴일: 내장 공휴일 자동 표시, 연도 이동, 휴일로/평일처럼 근무일로 추가, 공휴일 끄기. 내장 범위 밖 및 임시 자료는 안내한다. 기존 HolidayEntry/UserDeleted와 DateException만 사용한다.
- 근무 설정: 평일·토요일·휴일 카드에서 3교대/2교대/당직/없음과 시간·인원, 세 체크와 배정 방식. 신규 기본은 3/2/2교대·체크 세 개 켬·자동 조정이다. 3교대 07–15/15–23/23–07, 2교대 08–20/20–08, 당직 09–다음날09, 인원 각 1명. 기존 설정을 읽기만 해서는 덮어쓰지 않으며 근무 설정 저장 시 표시된 간단 값으로 변환한다.
- 근무표: 월 이동, 기본 달력/날짜×근무유형 목록, 칸 담당자 변경/빈칸, 실제 사람별 횟수, 취소·다시 만들기·엑셀·인쇄·확정/해제. 다시 만들기는 사용자 확인 후 수동 칸까지 전체 교체한다. Excel에는 기존 두 시트를 저장한다.

## 매핑

`SimpleSettingsMapper`는 별도 저장 파일 없이 Settings/RosterSnapshot으로 변환한다. 날짜 카드별 GUID 유형·Queue 트랙, 명단 순서 참여자, LoseTurn, Exact, 일요일 주 시작을 고정한다. 카드마다 시각이 달라 기존의 이름 중복 금지를 만족하도록 저장 이름에 평일/토요일/휴일을 붙이고 화면 목록에서는 이를 묶는다. 명단이 아직 없을 때의 인원은 기존 DailyStaffingParams에 두고 명단 추가 시 Queue로 옮긴다.

자동 조정은 기존 Fairness/AdjustmentEnabled, 엄격 순환은 Sequential/조정 끔으로 저장한다. 공평 체크는 기존 FairnessCriteria/Carry에 대응한다. 야간 다음 날 휴식은 필수 RestAfterShiftParams(1일)이다. 여러 트랙은 기존 모델 제약에 따라 AllowMultipleShiftsPerDay=true, MaxShiftsPerDay=2를 사용한다. 같은 사람에게 겹치는 근무를 넣지 않으며 인접한 비중첩 근무 2개까지는 기존 모델의 상한을 따른다.

`SimpleGenerationPolicy`는 App 계층에서 기존 Generator를 호출한다. 자동 조정은 우선 명단 순환 결과를 보고 충돌·미배정·공평 목표가 있으면 기존 자동 배치를 호출한다. 엄격 순환은 다른 사람으로 대체하지 않고 필수 휴식/관계에 어긋나는 칸을 Unfilled로 변환한 뒤 기존 평가기로 재평가한다. 이 결과 전체가 기존 원자적 저장 구간에 들어가며 중간 근무표를 저장하지 않는다. 저장 모델과 엔진 구현을 바꾸지 않았다. 첫 달의 순번은 명단과 고정 시작값을 사용하고, 과거 수동 수정으로 이월 확인이 필요하면 간단 확인 메시지를 띄운다.

## 변경 파일 구분

작업 시작 상태의 Step 6 diff와 파일 해시는 `artifacts/simple-ui/step6-before.patch`, `step6-before-files.json`에 보관했다.

### 이번 간단 UI에서 새로 추가

- `src/DutySetter.App/Simple/{SimpleSettingsMapper,SimpleGenerationPolicy,SimpleUi,SimpleWorkersPage,SimpleHolidaysPage,SimpleShiftsPage,SimpleRosterPage}.cs`
- `tests/DutySetter.App.UiTests/{SimpleUiTests,SimpleMappingTests}.cs`
- 이 결과 문서.

### Step 6 파일에 이어서 수정 / 기존 파일 변경

- `MainWindow.xaml[.cs]`, `App.xaml`: 네 메뉴·승인 색상·흰 카드·페이지 연결·미저장 입력 보호.
- `ViewModels/RosterViewModel.cs`: Step 6의 SaveOutputAsync를 유지하고 생성 호출에 App 정책 delegate를 추가. 엔진/저장 타입 변경 없음.
- `Views/OutputPage.xaml.cs`: 기존 인쇄 대화상자 경로를 새 근무표에서 호출할 수 있도록 공개.
- `SelfTest/OutputSelfTest.cs`: 제거한 출력 메뉴 대신 같은 OutputPage/렌더러를 직접 사용. Step 1 산출물 이름 유지.
- `README.md`: 네 메뉴 사용법으로 갱신. Step 6 빌드·설치·제한 안내는 보존.
- App.UiTests의 AppSession/SettingsFlow/SettingsControls/QaStep4Defect/QaStep4Recheck/GenerateFlow/EditConfirm/QaStep5Defect/OutputFlow: 제거된 화면 조작 시험을 새 화면 시험으로 교체. 저장·취소·재계산·관계 기간의 회귀 검증은 모델/API 또는 새 근무표 경로로 유지. 새 정책을 기존 고급 화면 시험의 기대값에 억지로 맞추지 않는다.
- develop worktree의 승인 README/Main.dc.html/Roster.dc.html/Shifts.dc.html: 사용자 후속 결정에 따른 퇴사일·재생성 문구와 두 배정 방식만 반영. 다른 시안 기대값은 바꾸지 않았다.

### 이전 미커밋 Step 6에서 유지

`DutySetter.sln`, installer, OutputModel/Layout/Pdf/Xlsx/FixedDocument 렌더러, OutputPage, SamplePage 제거, App.xaml.cs/PackagedSelfTest, 기존 RosterPage 출력 연결, Output.Tests 및 lock, PackageVerifier, collect_notices/verify_architecture/verify_xlsx, docs/step6-results.md. 공통 수정 파일은 위 절에 따로 적었다. 이후 관제 요청의 출력 QA 수정은 step6-results.md의 ‘QA 결함 수정’에 분리한다.

## 시험

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test tests/DutySetter.App.UiTests -c Release --filter 'FullyQualifiedName~Simple'
dotnet test tests/DutySetter.App.UiTests -c Release
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/full
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
~~~

간단 UI 1차 기준 전체 **476 통과 / 0 실패 / 0 건너뜀**(Domain164, Engine212, Storage20, App63, Output17). Release 경고0/오류0, locked restore·아키텍처·금지 API PASS. 새 화면/매핑 27건은 3/2/1/0 프리셋 고정값, 두 방식·시각·인원 재로드, 빈 명단→트랙 생성, 입퇴사/관계 기간, 휴일 전환, 미반영 입력·이동/닫기, 달력/목록·수동 수정·횟수·Excel/인쇄 명령·확정·월 이동, 높은 스키마 읽기 전용을 검증한다.

당시 App 시험은 63건이었지만, 교체한 시험을 모두 고급/제거 화면에만 해당한다고 분류한 것은 잘못이었다. 기본 시드 고정 벡터, T29 현재 설정 적용, T25 모드 복귀, T44 보류 누락 확인, Dispatcher/취소 및 수정 표시 시간 시험도 빠졌다. 이 누락을 인정하며 2026-12-16 재검토 절에 새 화면 경로 복원 결과를 기록한다. artifacts/simple-ui/replaced-ui-tests.json은 당시 제거 목록이며 복원 완료 목록으로 해석하지 않는다. Domain/Engine/Storage 시험은 삭제하지 않았다.

실제 WPF 렌더 4장: `artifacts/simple-ui/screens/{Workers,Holidays,Shifts,Roster}.png`. 표/카드·네 메뉴·달력과 횟수 표시를 확인했다. 현재 해상도에서 긴 자료는 세로 스크롤을 사용한다. 물리 프린터·실제 Excel·다른 DPI/깨끗한 PC 및 이전 Step 6 런타임/호스트 보안 DLL 제한은 해소됐다고 주장하지 않는다.

## 후속 출력 QA 포함 최종 확인

최종 전체 **486 통과 / 0 실패 / 0 건너뜀**(Domain164 / Engine212 / Storage20 / App67 / Output23), Release **경고0/오류0**, locked restore·아키텍처·금지 API·별도 프로세스 결정성·diff 검사 PASS. 전체 명령은 위 절과 같으며 최종 TRX는 `artifacts/simple-ui/final-verified/`다. 새 출력 QA 시험/수정 내역은 [step6-results.md](step6-results.md)의 ‘QA 결함 수정’에 별도로 적었다. 476/63은 간단 UI 1차 수치이고 486/67은 출력 QA까지 포함한 수치다.

Release self-test도 종료0, PDF/XPS 및 독립 Excel 고정값 검사 PASS. Dispatcher 최대40.5599ms/취소121.9908ms. 호스트 RaonSecure DLL 격리 미통과는 유지한다. 최신 SDK 다운로드·보안 프로그램 변경·네트워크 어댑터 변경·커밋/푸시는 하지 않았다.

최종 앱 **PID 32352**, 기본 사용자 데이터 경로로 실행 중이며 OS 창 제목은 `근무표`다. 시험 명단은 사용자 기본 파일에 쓰지 않았다. Windows UI 도구는 `@oai/sky` 모듈을 찾지 못해 추가 OS 자동화 확인은 하지 못했다. App 시험 67건(실제 WPF 컨트롤과 ViewModel 회귀 포함) 및 네 화면 렌더 검증과 이 제한을 구분한다.

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## QA 6건 재검토·중단 작업 재개 — 2026-12-16

이 절이 최신 결과다. 이전 476/486건과 PID32352는 당시 이력이다. PID32352는 빌드 전에 닫았고 이전 Step 6·간단 UI 미커밋 변경은 보존했다. 엔진/Domain/Storage 모델·스키마·SDK/라이브러리 고정 버전은 바꾸지 않았다. 커밋·푸시 없음.

| 건 | 재현 및 수정 | 최종 결과 |
|---|---|---|
| P1 명단 저장의 설정/전용 순번 파괴 | 이름·입퇴사만 편집했는데 A/C 전용 대기열에 B가 들어간 실패를 일반/간단 설정 양쪽에서 재현. Workers의 전체 Write 호출 제거. 명단 저장은 명단·기간·명시한 관계만 바꾸며 기존 참여자 순서/부분집합을 유지. 실제 새 인원만 추가하고 삭제는 기존 보관·참조 정리·다음 차례 후계자 규칙을 사용 | PASS. 이름/기간 외 Settings 전체(저장 버전 증가 제외), 규칙·이월·주 시작·휴가 보정·보류를 그대로 단언. A/C에 D 추가 시 A/C/D, C 삭제 시 A/D·다음 D 고정 |
| P1 기존 날짜 예외 재해석 | 토요일 특정 트랙·수요0 예외가 평일/빈 Demand로 바뀌는 실패 재현. 근무 설정 변환은 대응되는 기존 Queue/Shift ID를 재사용하고 DateExceptions 원형 보존. 예외가 참조하는 트랙/유형을 제거하는 변경은 저장 전 오류 안내 | PASS. 토요일 수요0과 Off 예외 JSON 동일, 해당 날 양수 수요 트랙 0. 휴일 화면에서 건드리지 않은 예외 보존. 새 ‘근무일로’만 해당 날짜 카드로 매핑하며 공휴일 체크 끄기는 별도의 평일 강제 의미 유지 |
| P2 화면 제거와 무관한 회귀 누락 / AC12 | 아래 6개 시험을 새 근무표로 복원. T29 적용 버튼과 읽기 전용 차례·보류 요약/확인 경로가 없어서 실패한 뒤 연결. 수정 표시도 269.57/280.25ms, 중단 직전 213.46ms 등 기준 미달 기록 유지. 저장 시 전체 칸 정렬이 바뀐 것을 모든 날짜 변경으로 판단한 원인을 수정 | PASS. 날짜별 칸을 순서가 아닌 중복 수를 보존한 내용으로 비교. 수정 안 된 버튼 재사용·바뀐 칸만 교체, 불필요한 작업 종료 전체 재렌더 제거. 경고는 수정 칸 관련 첫10건 우선, 나머지는 펼칠 때 생성하며 누락하지 않음 |
| P2 목록 구분 | 근무/휴일만 표시되어 날짜 카드 단언 실패. 적용된 트랙/날짜 예외의 카드를 읽어 표시 | PASS. 12-01 평일 / 12-05 토요일 / 12-25 휴일, 월요일12-07에 토요일 트랙 예외를 적용하면 토요일 |
| P2 사람×날짜 PDF 정답 공백 | 달력 PDF는 정답이고 사람별 PDF만 12-01 담당자를 바꾼 음성 사례가 검증기 종료0이라 실패 | PASS. page.json과 무관한 고정 담당자 사전을 사람 행×날짜 열에도 적용. 잘못된 사람별 PDF는 golden date 오류로 거부. 기본 F-OWN 및 복합 T52 두 형태 모두 양성 통과 |
| P2 24명 과밀 출력 검증 공백 | 기존 쪽수/초안만 확인한 시험에 고정 입력31일×24칸=744를 추가. 이 추가 검사는 구현 수정 전부터 통과했으며 제품 오류를 인위적으로 만들지 않음 | PASS. 실제 PDF 날짜31개·이름744개, 앞24명 각25회/나머지6명 각24회, 모든 실제 글자 경계·대체문자0·쪽수 대조. 실제4쪽 렌더도 확인 |

### 복원한 시험과 기준/실측

`RestoredSimpleFlowTests.cs`의 6건은 기존 화면을 되살린 것이 아니라 새 `SimpleRosterPage` 버튼/경고/확인 경로를 사용한다.

- T21: UTF-8 `2026-12:1` 기본 시드 **-22249576**, 다른 결과 **-22249575**, 재로드 값 고정.
- T29: 현재 설정 적용 전 당시 이름 유지, 버튼 적용 후 이름/불가일 재평가, 모든 기존 칸 JSON 동일.
- T25: 순서대로 12월→공정성 1월→순서대로 2월에서 마지막 순서대로의 **다음 C** 표시, 거부 시 생성 안 됨, 승인 후 02-01 C.
- T44: 보류 저장 누락 시 **B·2026-12-31** 표시/확인 요구. 승인 후 01-04 B 보류 이행, 01-05 A.
- Dispatcher/취소: 원문 **200ms 미만 / 1000ms 미만** 유지. 최종 전체 실행 **46.951ms / 34.015ms**, 취소 전후 저장 파일 동일.
- AC12 F-30: 실제486칸 WPF에서 **수정 경고 34.002ms / 결원 경고 25.037ms**, 각각 원문 **200ms 미만** 유지. 클릭 직전 최초 화면의 렌더를 마친 상태에서 클릭→평가→Dispatcher Render까지 측정하며 저장 시간을 임의로 기준에 맞추지 않는다. 다른 날짜와 같은 날짜의 수정하지 않은 버튼 객체도 동일함을 단언한다.

### 명령과 최종 수치

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/qa6-final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

최종 전체 **499 통과 / 0 실패 / 0 건너뜀**(Domain164 / Engine212 / Storage20 / App79 / Output24). locked restore PASS, Release **경고0/오류0**, 위 verify 5종·별도 PackageVerifier·diff 검사 PASS. 기존 486건에 App12건(명단/예외/표시6+복원6), Output 음성 사례1건을 추가했다. 원문 수치 기준을 낮추지 않았다.

실패 증거: `artifacts/simple-ui/recheck-red` 0통과/6실패, `restored-red` 2통과/4실패, `artifacts/step6/recheck-red` 2통과/1실패. 24명 강화는 당시에도 통과한 시험 공백이다. 성능 최적화 단계별 미달 기록도 artifacts에 보존했다. 최종 시험/실측은 `qa6-final`의 TRX를 따른다.

출력 실제 파일은 `artifacts/step6/qa-crowded24/`(PDF 및4쪽 PNG/contact.png), 기본/복합 시나리오 폴더에 있다. 새 Release self-test 종료0, 동일한 고정 출력 검사 PASS. self-test 추가 측정은 Dispatcher43.388ms/취소51.264ms이며 위 AC12/Dispatcher UI 회귀 측정과 구분한다.

이번 변경 파일: `App/Simple/{SimpleSettingsMapper,SimpleHolidaysPage,SimpleRosterPage}.cs`, `App.UiTests/{SimpleQaRecheckTests,RestoredSimpleFlowTests,SimpleUiTests}.cs`, `Output.Tests/{OutputTests,QaOutputTests}.cs`, `PackageVerifier/Program.cs`, 두 결과 문서. 기존 예외를 원형으로 유지할 수 없는 근무 방식 변경은 임의 변환 대신 안내 후 저장을 중단한다. 실제 Excel·물리 인쇄·최신 런타임·엄격 네이티브 격리 등 앞 절의 제한은 그대로다. 호스트 RaonSecure DLL을 허용한 진단 통과를 엄격 격리 합격으로 해석하지 않는다.

최종 Release 앱 **PID36352**, 기본 사용자 데이터 경로로 재실행했다. 실행 명령은 위 Release 앱 경로와 동일하다.

## QA 추가 2건·승인 시안 디자인 반영 — 2026-12-16

앞 절의 수치는 각 검증 시점의 기록이다. 이번 요청의 최종 검증은 `artifacts/simple-ui/design-match/final2/`의 TRX를 따른다. 기존 Step 6 및 간단 UI 미커밋 변경은 유지했으며 커밋·푸시는 하지 않았다.

### A. 실패 시험과 수정

- **P1 교대 ID 오매칭:** `SimpleIdentityTests.TwoToThreeKeepsNightIdentityAndItsException`의 일반 GUID/간단 GUID 두 경우 모두 수정 전 실패했다. 일반 GUID 사례는 야간의 약칭을 `N`으로 두어 이름 매칭도 검증한다. 2→3→2 전환에서 고정 야간 ID(`a1000000-0000-0000-0000-000000000002` 또는 `51a00001-0000-0000-0000-000000000000`), 트랙 ID, 12-02 수요 **0** 예외를 그대로 단언한다. 순차 fallback을 없애고 이름/약칭으로 매칭한다. 기존 ID를 미리 예약해 새 저녁 ID도 야간 ID와 충돌하지 않는다.
- **P2 이름 접두어 누적:** 일반 GUID의 `평일 평일 당직`에서 표시명 **당직**, 저장명 **평일 당직**, 동일 ID가 5회 저장 후에도 고정되는 시험을 먼저 실패시켰다. ID 종류와 무관하게 같은 날짜 종류 접두어를 제거하고 한 번만 붙인다.
- 인원 없는 초기 상태의 전환도 추가 점검했다. 주간/저녁/야간 인원 고정값 **1/2/3**이 **1/3/2**로 읽히는 시험 실패 후, 수요가 실제 보존한 유형 ID를 참조하도록 수정했다. 초기 화면도 이름으로 날짜 종류를 식별한다.
- 실패 증거: `design-match/red/` **0 통과·3 실패**, `red-zero-workers/` **3 통과·1 실패**. 최종 해당 회귀시험 **4 통과·0 실패**. 저장 모델·schemaVersion·라이브러리 버전 변경 없음.

### B. 네 화면 디자인

`develop/docs/design/simple/README.md`와 Main/Holidays/Shifts/Roster.dc.html의 원문을 직접 읽어 치수·구조·색을 대조했다. 공용 `Styles/SimpleDesign.xaml` ResourceDictionary를 분리하고 버튼·입력칸·DatePicker·ComboBox·체크박스·DataGrid·카드·사이드 메뉴·관계 배지를 적용했다.

- 배경 #F4F5F7, 카드 #FFFFFF, 테두리 #D5D9E0/#E3E6EB, 본문 #1B1F27/#4A5160, 강조 #2447B8. 사이드바220px, 본문 여백40/32px, 카드 모서리12px, 입력6px, 버튼8px.
- 명단: 상단 우측 사람 추가, 표 헤더·행 구분선, 편집 가능한 굵은 이름, 날짜 입력, 같이/따로 둥근 배지, 삭제 아이콘. 기간/관계 편집 기능 유지.
- 휴일: 우측 연도 이동, 인라인 날짜 추가, 휴일로/근무일로 분할 선택, 공휴일/직접 추가/근무일 배지와 사용 체크.
- 근무 설정: 평일/토요일/휴일 세 카드, 교대 방식 분할 선택, 한 줄 시간·인원 입력, 필요 인원 합계, 기본 규칙과 배정 방식. 저장·생성 동작 유지.
- 근무표: 월 이동과 목록/달력 선택, 주/저/야 작은 색 태그+이름, 주말/휴일 바탕색, 사람별 횟수 막대, 출력/확정 동작. 기존 횟수 텍스트·AutomationId·편집 이벤트 및 변경 칸만 갱신하는 경로 유지. 전역 저장은 설정 화면 하단에 유지하고 근무표의 중복 상태 표시를 줄였다.

캡처는 `DesignMatchTests.FourApprovedScreensCapture`가 실제 표시된 WPF MainWindow를 1280×820 설정으로 렌더한 PNG이며 OS 전체 바탕화면 캡처는 아니다. `artifacts/simple-ui/design-match/{Workers,Holidays,Shifts,Roster}.png` 네 파일을 열어 확인했다. 시안의 예시 데이터와 실제 생성 결과는 구분하며 캡처용 자료를 사용자 저장 경로에 쓰지 않는다. HTML 브라우저 시각 대조는 도구 초기화의 `Module not found: @oai/cua/tinyskyAlt` 오류로 수행하지 못했다. HTML 원문과 WPF 렌더를 대조했으며 픽셀 단위 일치를 주장하지 않는다.

### 최종 명령·실제 결과

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/design-match/final2
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**, 전체 **504 통과 / 0 실패 / 0 건너뜀**(Domain164 / Engine212 / Storage20 / App84 / Output24). 기존499건에 고정 기대값 회귀4건·네 화면 렌더1건 추가. 기존 기능 시험·기준값 변경/삭제 없음. verify 5종, 기본/복합 출력 PackageVerifier, diff 검사 모두 PASS. stable hash 고정 벡터3개 및 기본/명시 시드 생성 bytes의 별도 프로세스 결정성 PASS.

현재 공용 스타일 적용 후에도 AC12 F30(486칸) **수정53.480ms / 결원42.221ms**, Dispatcher 최대 **76.212ms**, 취소 **3.276ms**. 기준 200ms/1000ms 유지. G1/G2 등 기존 엔진 품질 게이트와 물리 인쇄·실제 Excel·최신 런타임·호스트 보안 DLL 엄격 격리의 앞 절 제한은 이번 UI 작업으로 해소했다고 주장하지 않는다. SDK를 추가로 내려받지 않았다.

### 이번 변경 파일 (기존 Step 6와 구분)

- `src/DutySetter.App/Simple/SimpleSettingsMapper.cs` — A의 ID/이름 및 초기 수요 보존.
- `src/DutySetter.App/Styles/SimpleDesign.xaml`(신규), `App.xaml`, `MainWindow.xaml`, `MainWindow.xaml.cs`, `Simple/{SimpleUi,SimpleWorkersPage,SimpleHolidaysPage,SimpleShiftsPage,SimpleRosterPage}.cs` — B의 공용 스타일·배치.
- `tests/DutySetter.App.UiTests/{SimpleIdentityTests,DesignMatchTests}.cs`(신규), `docs/simple-ui-results.md` — 회귀/캡처 및 기록.

기존 Step 6 출력 모델·렌더러·설치 스크립트·README·출력 시험의 미커밋 변경은 이번 요청에서 수정하지 않았다. 최종 Release 앱 **PID34692**로 기본 사용자 데이터 경로에서 재실행했다.

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## QA 재검토 후속 — 첫 명단·Dirty·합계·근무표 높이 (2026-12-16)

이번 요청도 WPF 브랜치의 기존 미커밋 변경 위에서 진행했다. 새 `SimpleFollowupTests` 6건은 구현 수정 전 **0통과/6실패**(`artifacts/simple-ui/followup/red/`)를 확인한 뒤 수정했다. 기대 ID·날짜·인원·문구는 시험에 고정했으며 제품 계산으로 정답을 만들지 않았다.

| 항목 | 실패 재현 및 수정 | 최종 결과 |
|---|---|---|
| P1 첫 명단 추가 시 유형 뒤바뀜 | 명단 없는 2→3교대에서 저장된 주간/저녁/야간 ID는 **0/2/1**인데 최초 큐는 **0/1/2**로 만들어졌다. 최초 큐를 저장된 유형의 ID로 연결한다. 이름/약칭으로 실제 유형을 찾으며 인덱스로 새 ID를 추측하지 않는다. | 고정 GUID 51a00000/51a00002/51a00001 및 필요 인원 **1/2/3**을 큐에서 직접 단언. DayResolver의 실제 엔진 수요 입력과 SimpleGenerationPolicy를 거친 12-01 생성 칸의 유형별 수 **1/2/3**까지 PASS. |
| P2 초기 Dirty 및 모순 상태 | DatePicker 템플릿의 초기 날짜 문자열 표시를 사용자 입력으로 처리했다. 기존 선택 날짜와 같은 초기 포맷 이벤트는 무시하고, 값 변경·지우기·불완전/잘못된 입력은 변경으로 처리한다. 실제 미반영 입력이 생기면 이전 저장 성공 메시지도 저장 요청으로 바꾼다. | 실제 표시 창의 명단→휴일→근무 설정→명단 이동과 Dispatcher 초기 처리가 끝나도 Dirty/HasPendingInputs **false**, 상태 **이 PC에 저장됨**. 이름을 실제 수정하면 Dirty **true**이며 **저장했습니다** 문구가 남지 않음. |
| P2 합계 갱신 | 카드 합계를 최초 모델 값으로만 표시했다. 현재 인원 입력의 TextChanged에 연결해 합계를 즉시 다시 표시한다. 잘못된 인원은 합계를 –로 표시하고 기존 저장 검증을 유지한다. | 주간/저녁/야간 **1/1/1 → 2/1/1**, 저장/반영 없이 합계 **3명 → 4명** PASS. |
| 다듬기: 한 화면 배치 | 최초 외부 넘침은 12월 **30.83px**, 8월 **252.06px**. 화면 제목·월 동작·본문·사람별 횟수·경고를 영역으로 나누고, 달력 주 높이를 남은 영역에 맞춘다. 하단 중복 안내를 없애고 오른쪽 안내만 유지한다. | 1280×820의 **2026-12(5주)** 및 **2026-08(6주)** 모두 외부 페이지와 정상 달력 내부 ScrollableHeight **0**(허용 오차0.5px) PASS. 달력 실제 높이400px 초과도 검사. |

승인 `Roster.dc.html`의 제목은 월 h1이며 사람별 횟수는 별도 aside다. 이를 확인하고 명시적인 **근무표** 제목, 월 제목/동작, 달력 카드, 사람별 횟수 카드, 확인 영역을 구분했다. 경고는 개수와 펼침 영역을 두며 수동 편집 후에는 자동으로 펼쳐 즉시 확인할 수 있다. 다량 배정/30명 명단, 목록31행, 펼친 경고 등 길이가 가변인 데이터는 해당 내부 영역에서 스크롤하며 화면 바깥으로 숨기지 않는다. 정상 5·6주 달력의 스크롤 없음과 구분한다. 한 화면 시험의 첫 수정 단계에서 6주 달력 내부42.86px 넘침이 남아 실패했으며 기준을 낮추지 않고 칸/헤더 크기를 더 조정해 통과했다.

### 명령과 결과

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/followup/final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**, 전체 **510통과 / 0실패 / 0건너뜀**(Domain164 / Engine212 / Storage20 / App90 / Output24). 이전504건에 신규6건 추가. 기존 시험 및 200ms/1000ms 기준은 유지했다. tests/tools verify5종, 기본/복합 출력 PackageVerifier 및 diff 검사 PASS. 중간 UI/성능 회귀 묶음도 **34통과/0실패**였다.

전체 실행 실측: AC12 F30 수정 표시 **72.448ms**, 결원 표시 **50.403ms**, Dispatcher 최대 간격 **92.776ms**, 취소 **2.655ms**. 원본 TRX는 `artifacts/simple-ui/followup/final/`에 있다.

`DesignMatchTests`가 네 실제 WPF 화면을 다시 렌더했다. 갱신된 `artifacts/simple-ui/design-match/Workers.png`, `Holidays.png`, `Shifts.png`, `Roster.png`를 확인했다. 캡처 방식은 앞 절과 동일하며 원본 브라우저 렌더/OS 전체 화면 캡처로 주장하지 않는다.

이번 변경 파일: `Simple/{SimpleSettingsMapper,SimpleUi,SimpleShiftsPage,SimpleRosterPage}.cs`, `ViewModels/SettingsViewModel.cs`, `MainWindow.xaml.cs`, 신규 `tests/DutySetter.App.UiTests/SimpleFollowupTests.cs`, 이 문서. 저장 모델·schemaVersion·라이브러리 버전·엔진은 변경하지 않았다. 기존 Step 6 변경과 다른 작업자의 변경도 유지했다. 이번 세 결함과 정상5·6주 화면 배치는 모두 충족했으며, 앞 절의 물리 인쇄/실제 Excel/최신 런타임/호스트 보안 DLL 엄격 격리 등의 기존 제한은 이번 수정과 별개로 유지한다. 커밋·푸시하지 않았다.

결과 기록 후 최신 Release 앱을 기본 사용자 데이터 경로로 재실행했다(**PID38336**, 창 제목 근무표, 응답 정상).

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## QA P2 — 최초 명단의 시작 차례 입력 순서 일치 (2026-12-16)

`SimpleFollowupTests.InputOrderKeepsFixedFirstDayWorkers`에 **설정→명단 / 명단→설정** 두 순서와 필요 인원 **1/1/1 / 2/1/1**의 고정 정답 4개 사례를 먼저 추가했다. 설정 먼저 경로에서 저녁 담당자가 기대 B(또는 C) 대신 A여서 **2통과/2실패**를 확인했다(`artifacts/simple-ui/start-order/red/`).

기존 `AddingFirstRosterPreservesStoredRoleIdsThroughEngineInput`도 배정+미배정 합산을 제거하고, 2→3교대 전환 후 12-01의 실제 담당자를 **주간 A / 저녁 B·C / 야간 D·E·F**, 미배정 **0**으로 강화했다. 이 시험도 수정 전 저녁이 A·B여서 실패했다. 강화한 묶음은 **2통과/3실패**(`red-strengthened/`)였다. 기대값은 시험 원문에 고정했다.

최초 큐 생성 시 카드마다 offset을0부터 시작해 각 유형의 필요 인원만큼 증가시키고, 그 위치의 근무자를 QueueNext로 설정한 뒤 기존 CleanPositions로 정리한다. 명단이 먼저 존재하는 Write 경로와 같은 초기 분산 방식이다. 기존 저장 큐의 유효한 시작 차례는 보존하며, generic CleanPositions·엔진·저장 모델은 바꾸지 않았다.

회귀시험은 설정/시작 차례를 **저장·재로드한 뒤 실제 근무표 생성 버튼**을 누른다. 6명, 야간 휴식 끔, 엄격 모드에서 다음 고정값을 확인한다.

- 필요 인원1/1/1: 입력 순서와 무관하게 **12-01 A/B/C**, **12-02 B/C/D**, 두 날짜 모두 미배정0.
- 필요 인원2/1/1: 입력 순서와 무관하게 **12-01 주간 A·B / 저녁 C / 야간 D**, 미배정0.
- 기존 유형 ID0/2/1·필요 인원1/2/3 전환도 **12-01 A / B·C / D·E·F**, 미배정0.

수정 후 명단/유형 매핑 및 보존 회귀를 포함한 관련 시험은 **22통과/0실패**(`artifacts/simple-ui/start-order/green/`)였다. 이번 변경 파일은 `src/DutySetter.App/Simple/SimpleSettingsMapper.cs`, `tests/DutySetter.App.UiTests/SimpleFollowupTests.cs`, 이 결과 문서다. 이전 Step 6와 간단 UI 변경은 유지했으며 커밋·푸시는 하지 않았다.

### 최종 검증

~~~powershell
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/start-order/final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

Release **경고0/오류0**, 전체 **514통과 / 0실패 / 0건너뜀**(Domain164 / Engine212 / Storage20 / App94 / Output24). 이전510건에 입력 순서 회귀4건을 추가하고 기존1건을 담당자 고정값으로 강화했다. tests/tools verify5종, 기본/복합 출력 PackageVerifier, diff 검사 모두 PASS. 별도 프로세스의 기본/명시 시드 생성 bytes 결정성도 PASS.

전체 실행 실측: F30 수정 표시 **60.383ms**, 결원 표시 **51.289ms**, Dispatcher 최대 **87.490ms**, 취소 **33.674ms**. 기존200ms/1000ms 기준을 유지했다. 이번 P2는 충족했으며 이전 절의 출력·환경 게이트 제한은 그대로다. 저장 구조·SDK·라이브러리 버전을 변경하거나 기존 큐를 일괄 재배치하지 않았다.

최종 결과 기록 후 최신 Release 앱을 기본 사용자 데이터 경로로 재실행했다(**PID45588**, 창 제목 근무표, 응답 정상).

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 사용자 피드백 3건 — 날짜·앱 모달·공동 자리 (2026-12-16)

이번 요청의 최초 `ExperienceTests` 6건은 구현 전 **0통과/6실패**(`artifacts/simple-ui/experience/red/`)를 확인했다. 사용자명이나 실제 인명을 시험 자료에 넣지 않았으며 A/B/C/D 또는 가상A–F만 사용했다. 기존 Step 6 및 간단 UI의 미커밋 변경을 유지했고 커밋·푸시는 하지 않았다.

### 1. 자체 날짜 입력과 달력

입퇴사·관계 기간·휴일 입력을 `DateInput`으로 바꿨다. WPF DatePicker/Calendar를 사용하지 않는 TextBox+직접 그린 월 달력이다. 직접 입력 **2026-12-01 / 20261201** 두 형식을 허용하며 입퇴사 빈 값은 계속 근무다. 월 이전/다음, 오늘 테두리, 선택 날짜 강조, 오늘/지우기, Escape/Alt+↓, 둥근 흰 카드와 강조색을 제공한다. 초기 표시로 Dirty를 만들지 않는다.

고정 시험: 두 문자열 모두 입사일 **2026-12-01**로 저장되고 지우면 null. **2026-12 → 2027-01 → 2026-12**, 고정 오늘 **12-16** 표시·선택·지우기 PASS. **2026-02-30**은 저장·이동을 막고 직전 파일 bytes를 보존한다.

### 2. 앱 내 확인 모달

메뉴 이동의 미저장 확인은 제목 **저장하지 않은 변경 내용**, **저장하고 이동 / 저장 안 하고 이동 / 취소** 버튼을 쓰는 앱 내 모달로 바꿨다. 반투명 어두운 배경, 흰 둥근 카드, 강조 버튼과 키보드 포커스 순환을 적용했다. 저장 실패 시 이동하지 않는다. 버리기는 저장본을 재로드하므로 이미 반영된 미저장 모델 변경도 되돌린다. 재생성/확정 등 나머지 확인과 이전 보관 확인도 같은 모달을 사용하며 App 소스의 MessageBox.Show 호출은0이다.

시험은 실제 메뉴 클릭→모달 취소/저장/버리기, 무효 날짜 저장 실패, 일반 확인의 확인/취소를 모두 통과했다. 취소는 현재 화면/입력을 유지하고 저장은 저장 성공 후 이동하며, 버리기는 파일을 다시 쓰지 않는다.

### 3. 단독 / 같이 근무(둘이 한 자리)

새 화면은 기본 **단독 근무(혼자)**와 **같이 근무(둘이 한 자리)**만 제공한다. 단독은 상대/기간 입력을 숨기고 현재 같이 관계를 제거한다. 공동 배정은 상대·기간을 고르고 두 사람이 같은 날짜·유형·트랙의 한 자리를 채운다. 화면과 달력 출력에는 **가상A·가상B** 한 칸으로, 사람별 실적과 출력에는 각자1회로 기록한다. 칸 수정/삭제도 두 사람을 함께 처리한다.

호환을 위해 기존 `WorkRelationParams`에 선택적 **SharedSlot** 속성만 추가했다. 기본 false는 JSON에 쓰지 않으며 schemaVersion은 **1**을 유지한다. 새 UI의 공동 관계는 true로 저장하고, 과거 설정/확정본의 기존 같이 조건은 **같은 날 근무** 의미로 보존한다. 화면에서도 같은 날로 구분하고, 근무 방식을 명시적으로 다시 저장할 때 새 공동 자리로 바꾼다. 기존 따로(Separate) 관계는 원래 필드와 적용을 보존하며 UI에서만 숨긴다. 단독 선택도 숨긴 Separate 관계를 지우지 않는다. 기존 일반/분리 관계 Domain·Engine 시험은 그대로 통과했다.

엔진은 공동 자리 전체를 원자적으로 검사한다. 두 사람 모두 명단·입퇴사/불가일·중복/겹침·하루 상한·야간 휴식 등 필수 검사에 통과해야 배정하고, 한 사람이라도 막히면 둘 다 쓰지 않는다. 같은 기간에 한 사람이 서로 다른 공동 짝에 속하는 설정은 거부한다. 기존 패턴은 보존하며 새 공동 자리는 명단 순환 설정에서 사용하도록 안내한다.

고정 예시/실측 시험:

- A/B 공동, C/D 단독, 필요1자리: **12-01 A·B / 12-02 C / 12-03 D / 12-04 A·B**, 엄격·자동 모드 모두 동일. 첫4일 A와 B의 횟수는 **각2회**, 미배정0, 수요 위반0. 두 사람 차례를 소비해 바로 B의 별도 차례가 나오지 않는다.
- 공동 기간이12-01까지만이면12-01은 A/B 두 기록,12-04는 단독 한 기록이다.
- 12-01 야간 담당을 각각 **A 또는 B**로 고정하고12-02 공동 자리/야간 휴식1일을 적용하면, 두 경우 모두12-02 A/B 배정0·빈 자리1이다.
- 기존 모델이 지원하는 하루 상한 **2회**에서 A/B만 있는3교대는 두 사람 **각2회**, 세 번째 자리 **미배정1**이며 실제 상한 위반을 저장하지 않는다.
- UI는 A·B 버튼1개, B의 별도 버튼0개. 확정·재로드 후 SharedSlot=true/schemaVersion1 유지. 공동 칸을 C로 수정하면 A/B를 함께 바꾸고 C 단독1칸이 된다.
- 실제 PDF에 **A·B** 표시, 실제 xlsx 달력의 공동 이름 셀1개, 사람별 A/B 각 **mo** 1개를 대조했다(`artifacts/simple-ui/shared-output/shared-seat.pdf`, `.xlsx`).

공동 자리가 포함된 설정은 짝을 깨지 않는 순번 전개와 필수 조건 위반 시 후보 대체를 사용한다. 자동 모드는 가능한 다음 후보를 검사하며 일반 개인 단위 전역 공정성 탐색기를 짝에 그대로 적용하지 않는다. 공평 목표 미달은 평가 경고로 남기고 전역 최적해/불가능 증명은 보장하지 않는다. 기존 개인 단위 설정의 탐색 경로는 유지한다.

### 캡처

`artifacts/simple-ui/design-match/`의 **Workers/Holidays/Shifts/Roster.png**를 갱신했고, **DatePopup.png / DatePopupCard.png / UnsavedModal.png**를 추가했다. 모두 가상 이름이며 공동 자리 칸도 포함한다. 실제 WPF 컨트롤을 렌더한 클라이언트 이미지다. 날짜 팝업은 별도 Popup 시각 트리를 실제 렌더해 부모 화면과 합성했으며 OS 전체 화면 캡처로 주장하지 않는다. 파일을 열어 배경·문구·달력·모달·공동 이름 표시를 확인했다.

초기 캡처 실행1회는 시험 정리 단계가 새 닫기 모달에 응답하지 않아 중단됐다(`experience/captures/`,13건 완료 후 중단). 시험 정리 콜백을 고친 뒤 `visual-final/` **15통과/0실패**, 아래 전체 최종 실행도 정상 완료했다.

### 최종 검증 명령·결과

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/experience/final2
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**, 전체 **529통과 / 0실패 / 0건너뜀**(Domain164 / Engine212 / Storage20 / App108 / Output25). 이전514건에 App14건·출력1건 추가. 기존 분리 UI 생성 시험은 사용자 요구대로 새 공동 자리 생성·기간·재로드 시험으로 갱신했고, 기존 분리 도메인/엔진 시험과 숨긴 관계 보존 시험은 유지했다. tests/tools verify5종, 기본/복합 출력 PackageVerifier, diff 검사 모두 PASS. SDK/라이브러리 버전을 바꾸거나 추가 SDK를 내려받지 않았다.

최종 전체 실측: F30 수정 표시 **135.833ms**, 결원 표시 **74.085ms**, Dispatcher 최대 **87.928ms**, 취소 **54.510ms**. 기존200ms/1000ms 기준을 낮추지 않았다. 새 날짜/모달/공동 자리 요청은 위 사례로 충족했다. 물리 프린터·실제 Excel 앱·최신 런타임·호스트 보안 DLL 엄격 격리 등 앞 절의 환경 제한은 그대로다.

### 이번 변경 파일 (이전 Step 6와 구분)

- App: 신규 `Simple/DateInput.cs`, `Simple/AppModal.cs`; `Simple/{SimpleUi,SimpleWorkersPage,SimpleHolidaysPage,SimpleRosterPage,SimpleGenerationPolicy}.cs`; `MainWindow.xaml/.cs`; `ViewModels/{SettingsViewModel,RosterViewModel}.cs`; 이전 화면의 MessageBox를 대체한 `Views/WorkersPage.xaml.cs`.
- Domain: `Model/RuleConfig.cs`, 신규 `Rules/SharedSeats.cs`, `Rules/{StaffingRule,WorkRelationRule}.cs`, `Validation/SettingsValidator.cs`.
- Engine: `Generator.cs`, `Sequential/QueueExpander.cs`.
- Output: 기존 Step 6 `OutputModel.cs` 위에 공동 자리 표시/개인별 매핑 추가. 기존 PDF/Xlsx/FixedDocument 렌더러 자체는 이번 요청에서 바꾸지 않았다.
- 시험: 신규 `App.UiTests/ExperienceTests.cs`, `Output.Tests/SharedSeatOutputTests.cs`; `App.UiTests/{DesignMatchTests,SimpleUiTests,SimpleQaRecheckTests}.cs` 날짜 컨트롤/새 의미/가상 캡처 반영.
- 문서: `README.md` 사용법과 이 결과 문서. 설치 스크립트 등 기존 미커밋 Step 6 작업은 유지했다.

결과 기록 후 최신 Release 앱을 기본 사용자 데이터 경로로 재실행했다(**PID7932**, 창 제목 근무표, 응답 정상). 사용자 데이터는 시험 자료로 덮어쓰지 않았다.

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 공동 자리·일정 방식 재검토 — 2026-12-16

### 가상 공동 자리 재현

같이 근무의 한 사람만 배정되거나 빈자리가 남는다는 사용자 보고를 가상 명단으로 재현했다. `GroupingRecheckTests`는 가상 A–G와 A/C 한 쌍을 사용한다. 기존 같이 관계를 한 자리로 처리한 뒤 한 달 미배정 0자리와 A/C 각 5회를 확인했다.

설정 저장과 생성 모두 같이 관계를 필수 공동 자리로 처리한다. 기존 분리 관계는 저장하고 간단 화면에서 숨긴다. 이전 방식의 초안에는 안내를 표시하며, 사용자가 ‘다시 만들기’ 전체 교체를 확인하면 새 배정을 적용한다.

### 실패 시험과 수정

- `GroupingRecheckTests` 최초8사례는 구현 전 **0통과/8실패**였다. 가상 A~G·A/C 짝,12-01 A·C /12-02 B /12-03 D /12-04 E /12-05 A·C /12-07 F /12-08 G /12-09 A·C를 고정했다. 한 달 미배정0, A/C 각5회이며 구현 결과에서 기대값을 추출하지 않았다. 이후 저장 승격·예외 보존·그룹 선설정·실제 버튼 생성 시험을 보강해 App 신규12사례가 모두 통과했다.
- 공동 단위 복구: 원시 큐 A,B,C,D·짝 A/C는 **A·C→B→D**다.12-31 B칸을 수동 A·C로 수정하면1월 시작 제안은 **B**,1월1일 담당자도 **B**다. 개인 C 다음인 D로 건너뛰지 않는다.
- 경계/FIFO 신규5사례 중 보류 순서는 수정 전 **4통과/1실패**였다.12-01 C와 B가 불가이면 D를 배정하고 보류 C의 단위 인덱스는 **0**, B는 **1**이어야 한다. 기존 개인 C 인덱스2를 쓰던 오류를 단위 선두 A의 인덱스0으로 수정했다. 월 이월 후1월1일 A·C(C 보류 이행),1월2일 B(B 보류 이행),1월3일 A·C를 고정했다.
- 입퇴사/기간: C 입사12-02·퇴사12-05, 짝 기간도12-05까지면12-01 D /02 A·C /03 B /04 D /05 A·C /06 B /07 D /08 A이며 C는 기간 밖 배정0이다. 휴무12-02는 차례를 소비하지 않고12-01 A·C /03 B /04 D다. 성탄절에도 공통 순번이 이어져12-24 B /25 D /26 A·C다.12-31 A·C 다음 달1일 B /2일 D /3일 A·C를 검증했다.
- 별도 프로세스 시험에 Seed 미지정 공동 자리 `SHARED_BYTES`를 추가했다. 동일 고정 입력의 DraftRoster **12,514바이트**가 독립 .NET 프로세스2개에서 같았다. 기존 기본/지정 시드2경로도 그대로 검증했다.
- 부족 안내는 **‘12월 9일(수) 당직: 필요 1명, 배정 0명’**을 고정 단언한다. 사람이 보는 문구에서 GUID를 제거했고 내부 참조·AutomationId는 유지한다.
- 횟수 카드 제목은 스크롤 바깥에 고정했다. 캡처 검토에서 작은 창의 전체 가로 폭이 여전히 넘치는 것을 발견해,1100×640 가상 한글 명단 시험에 제목 우측이 실제 뷰포트 안이라는 단언을 추가했다. 수정 전 **제목 우측900.41 > 뷰포트784로 실패**했다. 근무표의 바깥 가로 스크롤을 끄고 실제 폭으로 Stretch하도록 고친 뒤 통과했다. 제목은 잘리거나 함께 스크롤하지 않으며 내용만 스크롤한다.1280×820의5주/6주 달력 무스크롤 시험도 통과했다.

### 일정 방식4개

근무 설정 상단에 초안 색·둥근 테두리의 라디오4개를 넣었다. 기본①각각 따로 /②평일 따로·토요일과 휴일 같이 /③평일과 토요일 같이·휴일 따로 /④전체 같이. 묶인 날은 **한 카드·공통 시간/인원·하나의 Queue 트랙/다음 차례**를 공유한다. 묶을 때 먼저 나온 카드의 설정과 시작 차례를 쓰며 화면에 안내한다. 명단을 나중에 추가해도 저장된 실제 유형 ID와 역할별 인원 간격을 유지한다.

schemaVersion은 **1**이다. 선택적 `ScheduleGrouping` 속성을 추가했고, 누락된 과거 파일은0(①)으로 읽으며 기본값0은 JSON에 쓰지 않는다. 전체 없음인 설정도 선택한 방식이 재로드 후 유지된다. 기존 트랙/유형/예외 모델을 그대로 사용한다. 그룹 변경 시 예외를 날짜 종류/역할로 연결하고 명시 수요0과 휴무를 보존한다. 대응을 명확히 결정할 수 없는 예외는 임의 변경 대신 저장을 거부하여 직전 저장본을 유지한다.

고정 UI 시험은 네 모드를 각각 저장/재로드하고 트랙 수 **3/2/2/1**과12월5·6·7일 담당자를 단언한다.④에서는 A/C 공동 가상7명 입력을 실제 라디오·저장·생성 버튼으로 처리해12-01 A·C /02 B /05 F /06 G /07 A·C, 월31일 미배정0, A/C 각6회를 확인했다.

원문 QA T49의 기존 일반 Together(같은 날)·Separate와 T52 F-OWN 출력 정답은 바꾸지 않았다. 이 호환 사례의 UI 시험/출력 self-test는 원래 Generic Generator와 저장 변환 없음 경로를 명시적으로 사용한다. 기존 고정 정답25/26칸과 날짜·담당자·출력 산출물 경로를 유지한다. 새 간단 화면 계약은 별도의 공동 자리 시험으로 검증하며, 과거 일반 관계 시험이 새 한 자리 동작을 검증한다고 주장하지 않는다.

### 캡처와 변경 파일

`artifacts/simple-ui/design-match/`의 Workers/Holidays/Shifts/Roster.png, DatePopup.png, DatePopupCard.png, UnsavedModal.png를 최종 전체 시험에서 갱신했다. **ScheduleGrouping1.png / ScheduleGrouping2.png / ScheduleGrouping.png(전체 같이)**와 **RosterSmall.png(1100×640)**를 추가했다. 모든 자료는 가상 이름이다. 실제 WPF 창/컨트롤 렌더 캡처이며, Popup은 별도 시각 트리의 실제 렌더를 합성했다. OS 전체 화면 캡처로 주장하지 않는다. 모드 선택·공통 카드·작은 창 제목을 이미지를 열어 확인했다.

이번 수정 파일(기존 미커밋 Step6 작업과 구분):

- App: `Simple/{SimpleSettingsMapper,SimpleGenerationPolicy,SimpleWorkersPage,SimpleShiftsPage,SimpleRosterPage}.cs`, `Styles/SimpleDesign.xaml`, `MainWindow.xaml.cs`, `ViewModels/SettingsViewModel.cs`, 기존 QA 출력 계약을 보존한 `SelfTest/OutputSelfTest.cs`.
- Domain/Engine: `Model/{Enums,Settings}.cs`, `Rules/{SharedSeats,StaffingRule}.cs`, 신규 `Rules/DisplayNames.cs`, `Validation/SettingsValidator.cs`, `Carry/QueueStateRecovery.cs`, `Sequential/QueueExpander.cs`.
- 시험: 신규 `App.UiTests/GroupingRecheckTests.cs`, 신규 `Engine.Tests/SharedQueueBoundaryTests.cs`, `App.UiTests/{DesignMatchTests,QaStep5DefectTests}.cs`, `tools/verify_engine_processes.py`.
- 문서: README.md와 이 문서. 기존 Step6 출력 렌더러·설치 변경은 되돌리거나 새 작업으로 집계하지 않았다. 실제 사용자 자료를 시험에 복사하지 않았고 커밋·푸시하지 않았다.

### 최종 명령·실측·제한

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/grouping/final2
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**. 전체 **546통과/0실패/0건너뜀**(Domain164 / Engine217 / Storage20 / App120 / Output25). TRX는 `artifacts/simple-ui/grouping/final2/`에 있다. 기존529건에 App12건·Engine5건 추가했다. 최종 전체 실행 실측은 Dispatcher 최대 **36.753ms**, 취소 **0.874ms**, F30 수정 표시 **143.846ms**, 결원 표시 **87.106ms**다.200ms/1000ms 기준을 낮추지 않았다.

architecture·banned_api·stable_hash_processes·engine_processes 모두 PASS. engine_processes의 DEFAULT/ENGINE/SHARED는 각각29,713/15,183/12,514바이트가 두 프로세스에서 일치했다. 기본/복합 출력 모두 PackageVerifier와 verify_xlsx PASS이며 달력·사람별 고정 담당자 정답을 유지했다. diff 검사 PASS(기존 LF→CRLF 안내는 빌드 경고가 아니다). SDK10.0.101/라이브러리 고정 버전은 변경하지 않았고 다운로드하지 않았다.

제한: 기존 수동 초안을 자동으로 재작성하지 않았다. 실제 파일 재현은 생성 결과와 파일 불변을 확인한 것이며 사용자의 실제 초안을 확정한 시험은 아니다. 물리 프린터·실제 Excel 앱 검증, 최신 런타임/호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 실패했던 엄격 격리 게이트는 이전 절의 제한을 유지하며 이번에 통과했다고 주장하지 않는다. 공동 자동 배치는 필수 조건을 지키는 단위 순환/후보 대체이며 전역 공평 최적해나 불가능 증명을 보장하지 않는다. 같은 기간에 한 사람이 여러 공동 짝에 걸리는 설정은 검증 오류로 안내한다.

최종 Release 앱을 기본 사용자 자료 경로로 재실행했다(**PID45208**, 창 제목 근무표, 응답 정상). 실제 설정/초안은 진단이나 가상 시험 자료로 덮어쓰지 않았다.

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 공동 보류 복원·묶음 분리 QA 재검토 — 2026-12-16

이번 QA P2 두 건은 제품 코드를 고치기 전에 가상 A/B/C/D와 고정 날짜/담당자/인덱스로 실패 시험을 추가했다. 원문 기대값이나 기존 시간 기준을 변경하지 않았다. 커밋·푸시하지 않았고 기존 미커밋 Step6/간단 UI 작업을 유지했다.

### 1. 삭제한 공동 보류 이행의 FIFO 복원

`SharedQueueBoundaryTests.DeletedSharedFulfillmentsRestoreLeaderIndexAndFifo`를 먼저 실행해 **0통과/1실패**를 확인했다(`artifacts/simple-ui/fifo-split/red-engine/`). 큐 A,B,C,D·짝 A/C에서12-01 B/C 불가 →12-01 D /12-02 A·C(C 이행) /12-03 B(B 이행)로 고정했다.12-02 공동 칸과12-03 B 이행 칸을 삭제해 복구하면, 둘의 첫 보류일은 모두 **12-01**, 순서는 **C→B**, 인덱스는 **0→1**이어야 한다. 수정 전 개인 C 인덱스2로 재구성하여 B가 먼저 나오는 실패였다.

`QueueStateRecovery.MatchFulfillments`에 당시 스냅숏 Settings를 전달하고, 각 Deferred 이벤트의 발생일에 유효한 공동 단위 선두를 찾아 인덱스를 복원했다. 현재 달의 관계나 개인 인덱스로 대체하지 않는다. 수정 후 시험은 **1통과/0실패**다(`green-engine/`). 복원한 시작값을 실제1월 엔진 입력에 넣어 **1월1일 A·C /1월2일 B**도 고정 단언했다. 기존에 대응 보류를 찾는 날짜 추적·월초 보류 처리와 확인 요청은 유지했다.

### 2. 묶음 분리 시 시작 차례 상속

`GroupingRecheckTests.SplittingSharedScheduleInheritsCForEveryNewQueue`는 전체 같이·당직1명·다음 차례C에서 실제 일정 방식 라디오를 눌러 ①각각 따로 /②토요일·휴일 같이 /③평일·토요일 같이로 바꾸고 상단 저장·재로드한다. 수정 전 **0통과/3실패**였다(`artifacts/simple-ui/fifo-split/red-ui/`). 원래 트랙을 처음 재사용한 큐만 C였고 새 큐는 A였다.

`SimpleSettingsMapper.Write`에서 유형/트랙 ID 재사용 대상과 시작 차례를 물려줄 원본 큐를 구분했다. 새 ID가 필요한 큐도 겹치는 날짜 종류와 같은 이름/역할의 원본 큐를 찾아 시작 차례를 상속한다. 따라서 전체 같이의 다음C가 분리된 평일·토요일·휴일 각각의 다음C로 이어진다. 기존 ID 예약/새 유형 역할 매칭과 각각 따로→같이의 선두 카드 우선 정책은 유지한다.

수정 후 **3통과/0실패**다(`green-ui/`). 세 모드 모두 모든 저장 큐의 시작값C와 재로드 후 실제 배정을 고정 단언했다.12-01은 C,12-05는 C이며,12-06은 각각 따로/평일·토요일 같이에서 **C**, 토요일·휴일 같이에서는 토요일 다음인 **D**다. 미배정0도 확인했다.

### 변경 파일·최종 검증

이번 변경은 제품2파일 `src/DutySetter.Engine/Carry/QueueStateRecovery.cs`, `src/DutySetter.App/Simple/SimpleSettingsMapper.cs`, 시험2파일 `tests/DutySetter.Engine.Tests/SharedQueueBoundaryTests.cs`, `tests/DutySetter.App.UiTests/GroupingRecheckTests.cs`와 이 문서다. 저장 모델·스키마·라이브러리 버전을 바꾸지 않았다. 실제 사용자 설정/초안은 시험에 쓰거나 덮어쓰지 않았다.

~~~powershell
dotnet test tests/DutySetter.Engine.Tests -c Release --filter FullyQualifiedName~DeletedSharedFulfillmentsRestoreLeaderIndexAndFifo --logger trx --results-directory artifacts/simple-ui/fifo-split/red-engine
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~SplittingSharedScheduleInheritsCForEveryNewQueue --logger trx --results-directory artifacts/simple-ui/fifo-split/red-ui
dotnet test tests/DutySetter.Engine.Tests -c Release --no-restore --filter FullyQualifiedName~DeletedSharedFulfillmentsRestoreLeaderIndexAndFifo --logger trx --results-directory artifacts/simple-ui/fifo-split/green-engine
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~SplittingSharedScheduleInheritsCForEveryNewQueue --logger trx --results-directory artifacts/simple-ui/fifo-split/green-ui
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/fifo-split/final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**. 전체 **550통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App123 / Output25). 신규4사례를 추가한 결과다. 최종 TRX는 `artifacts/simple-ui/fifo-split/final/`. tests/tools verify5종과 기본/복합 출력 PackageVerifier, diff 검사는 모두 PASS다. 별도 프로세스 DEFAULT/ENGINE/SHARED 바이트 비교도 일치했다.

최종 실측은 Dispatcher 최대 **83.609ms**, 취소 **70.439ms**, F30 수정 표시 **125.784ms**, 결원 표시 **80.161ms**다.200ms/1000ms 기준을 낮추지 않았다. 전체 시험의 DesignMatchTests가 기존 design-match 캡처도 다시 생성했다. 이번 두 QA 결함은 충족했다. 물리 프린터·실제 Excel 앱·호스트 보안 DLL 엄격 격리 등 앞 절의 환경 제한은 그대로이며 이번 통과로 주장하지 않는다.

빌드 전 실행 중이던 앱 PID45208을 정상 종료했고, 최종 결과 기록 후 Release 앱을 기본 사용자 저장 위치로 다시 실행했다(**PID27968**, 창 제목 근무표, 응답 정상).

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 일정 방식 4×4 전환 QA 재검토 — 2026-12-16

### 실패 시험과 수정

QA가 남긴 ③평일·토요일 같이/휴일 따로 →②평일 따로/토요일·휴일 같이의 차례 상속을 수정했다. `GroupingRecheckTests.AllScheduleTransitionsInheritFirstDayCardPointer`에 **4×4=16개 고정 기대값**을 제품 코드 수정 전에 추가했다. 가상 A/B/C/D만 사용하고, 실제 라디오 선택→상단 저장→새 SettingsViewModel 로드→평일/토요일/일요일/공휴일 큐 포인터를 대조한다. 기대값을 매핑 구현으로 계산하지 않는다.

표의 각 값은 **평일 / 토요일 / 휴일** 시작 차례다. 원본①은 B/C/D,②는 B/C/C,③은 C/C/D,④는 C/C/C로 준비했다. 일요일과 공휴일은 같은 휴일 차례를 각각 검사한다.

| 원본 → 대상 | ① 각각 따로 | ② 토요일·휴일 같이 | ③ 평일·토요일 같이 | ④ 전체 같이 |
|---|---|---|---|---|
| ① B/C/D | B/C/D | B/C/C | B/B/D | B/B/B |
| ② B/C/C | B/C/C | B/C/C | B/B/C | B/B/B |
| ③ C/C/D | C/C/D | C/C/C | C/C/D | C/C/C |
| ④ C/C/C | C/C/C | C/C/C | C/C/C | C/C/C |

수정 전 실행은 **15통과/1실패**(`artifacts/simple-ui/transitions/red/`)였다. 보고된③→②에서 토요일·휴일 큐가 기대C 대신 D를 상속했다. 앞서 사용하지 않은 ID를 우선 고르면서 아직 사용하지 않은 휴일 트랙이 차례 원본까지 되는 원인이었다.

`SimpleSettingsMapper.Write`의 ID 재사용 대상은 기존 미사용 후보 선택을 유지한다. 차례 상속 원본은 ID 사용 여부와 관계없이 **새 카드의 첫 날짜 종류(토요일·휴일 카드이면 토요일)**에 속한 원본 큐에서 같은 이름/역할로 별도 선택한다. 유효한 원본 포인터가 없을 때만 기존 필요 인원 간격 기본값을 사용한다.③→②에서 ID는 휴일 트랙을 재사용해도 시작 차례는 토요일이 속했던 공통 큐의 **C**다.

수정 후 고정 표16개와 기존 관련15개를 함께 실행해 **31통과/0실패**(`artifacts/simple-ui/transitions/green/`)했다. 기존 전체 묶음→분리 상속·별도 큐→묶음·기존 ID/예외 보존 시험도 유지한다. 이번 변경 파일은 제품 `src/DutySetter.App/Simple/SimpleSettingsMapper.cs`, 시험 `tests/DutySetter.App.UiTests/GroupingRecheckTests.cs`와 이 문서다. 기존 미커밋 변경을 되돌리지 않았고 저장 스키마·모델·라이브러리 버전을 바꾸지 않았다. 실제 사용자 저장 자료는 수정하지 않았다.

### 최종 검증·실측

~~~powershell
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~AllScheduleTransitionsInheritFirstDayCardPointer --logger trx --results-directory artifacts/simple-ui/transitions/red
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~GroupingRecheckTests --logger trx --results-directory artifacts/simple-ui/transitions/green
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/transitions/final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**. 전체 **566통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App139 / Output25). 기존550건에 고정 전환16건을 추가했다. TRX는 `artifacts/simple-ui/transitions/final/`에 있다. tests/tools verify5종, 기본/복합 출력 PackageVerifier와 diff 검사 모두 PASS다. 독립 .NET 프로세스2개의 DEFAULT/ENGINE/SHARED 생성 바이트도 일치했다.

최종 실측: F30 수정 표시 **132.934ms**, 결원 표시 **92.972ms**, Dispatcher 최대 **33.042ms**, 취소 **25.691ms**. 기존200ms/1000ms 기준을 유지했다. 전체 DesignMatchTests가 기존 가상 자료 캡처도 다시 생성했다. 보고된 P2와4×4 전환 검증은 충족했다. 기존 물리 프린터·실제 Excel 앱·호스트 보안 DLL 엄격 격리 제한은 이번에 재검증하거나 통과했다고 주장하지 않는다. 커밋·푸시하지 않았다.

빌드 전 기존 앱 PID27968을 정상 종료했고, 최종 Release 앱을 기본 사용자 자료 경로로 다시 실행했다(**PID12256**, 창 제목 근무표, 응답 정상).

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 커밋 전 개인정보 검사 — 2026-12-16

Git 관제 요청에 따라 현재 커밋 대상 전체를 `git ls-files -co --exclude-standard`로 열거했다. tracked/untracked 후보273경로 중 삭제된 파일1개를 제외한 **현존272파일**을 검사했다. src/tests/docs/installer와 저장소 루트의 설정/프로젝트 파일을 포함하며, Git에서 제외된 artifacts/bin/obj/publish와 Git 이력은 이번 커밋 대상 검사에 포함하지 않았다. 현존 파일은 모두 UTF-8로 검사 가능했고 미검사 바이너리는0이다.

지적된9줄을 포함해 **문서6개·27줄**에서 사용자 프로필 절대 경로13건, TRX 파일명의 사용자명/PC명14건을 제거했다. 실행 명령은 저장소 루트 기준 `./src/...` 또는 `.\src\...`로 바꾸고, 기존 TRX 경로는 개인정보가 든 자동 접두어 대신 `*_날짜...trx` 패턴으로 기록했다. 과거 시험 건수/날짜/정답은 유지한다.

변경 파일은 `docs/simple-ui-results.md`, `docs/step6-results.md`, `docs/step1-results.md`, `docs/step3-results.md`, `docs/step4-results.md`, `docs/step5-results.md`다. 이번 정리는 문서만 변경했으며 제품 코드·시험 기대값·사용자 저장 파일은 바꾸지 않았다.

검사는 사용자명·PC명, Windows 사용자 프로필 경로, 이메일 패턴, 명단 이름과 ID, 설정 전문을 대조했다. Unicode 이스케이프도 해석했다. 당시 검사 대상의 해당 패턴은 모두 일치 0건이었다.

검사용 임시 코드 `artifacts/privacy-audit.py`는 실제 개인정보 값을 담지 않는 환경 기반 검사이며 Git ignore 대상임을 확인했다. 재검사 명령은 `python artifacts/privacy-audit.py`다. 재검사 로그는 개인정보 원문 없이 일치 위치/분류와 집계만 출력한다.

전체 시험 재실행:

~~~powershell
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/privacy/final
python artifacts/privacy-audit.py
git diff --check
~~~

결과는 **566통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App139 / Output25)이다. 제품 코드가 바뀌지 않아 직전 검증된 Release 바이너리로 전체 시험을 다시 실행했다. 새 TRX는 Git ignore된 `artifacts/simple-ui/privacy/final/`에만 두고 자동 생성 파일명/본문의 호스트 정보를 커밋 문서에 복사하지 않았다. 문서 정리 후 개인정보 재검사와 diff 검사는 PASS다. 커밋·푸시는 하지 않았다.

전체 시험 후 Release 앱을 다시 실행했다(**PID43900**, 창 제목 근무표, 응답 정상). 저장소 루트에서 실행하는 명령:

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 사용자 사용성 피드백 8건 — 2026-12-16

승인 간단 시안의 흰 카드·둥근 모서리·강조 파랑과 기존 SimpleDesign 공용 스타일을 사용했다. 작업 시작 시 WPF 브랜치와 작업 트리를 확인했다. 아래 수정은 App 계층과 UI 시험/문서에 한정하며 기존 저장 모델·schemaVersion·엔진 이월 정책·SDK/라이브러리 버전을 바꾸지 않았다. 실제 이름·자료를 시험에 쓰지 않았고 커밋·푸시하지 않았다.

### 항목별 동작과 시험

1. **명단 순서**: ⋮⋮ 손잡이에 실제 WPF DragDrop 이동을 연결했다. 행 위/아래 절반에 따라 놓을 위치에 파란 표시선을 그리며 가장자리에서는 표를 자동 스크롤한다. 같은 행에 ↑/↓ 버튼, 손잡이의 Alt+위/아래 대안을 제공한다. 저장할 때 전용 큐의 참여자 부분집합을 유지하면서 새 명단 순서로만 정렬하고 현재 다음 차례 ID를 유지한다. A/B/C/D·다음C에서 A를 아래로 이동 → **B/A/C/D·다음C**, 실제12-01 C /02 D /03 B /04 A를 고정 단언했다. A/C/D 전용 큐에서 A를 C 뒤로 이동 → **C/A/D·다음C**이며 B를 큐에 넣지 않는 보강 시험도 통과했다.
2. **근무 방식 모달**: 하단 인라인 영역을 제거했다. 앱 내 모달에서 단독/같이, 상대, 기간을 고르고 저장/취소한다. 취소는 변경을 남기지 않으며 저장은 명단 편집에 반영하고 하단 변경 내용 저장으로 설정에 기록한다. 새 모달의 저장/취소, 공동 관계 기록, 기존 기간·입퇴사·보관 재로드 정답을 검증했다. 기존 인라인 시험은 모달 저장 버튼 경로로 바꾸되 날짜/기간/강도/보관 정답은 유지했다.
3. **30명 표 스크롤**: 명단 화면을 남은 높이를 채우는 레이아웃으로 바꾸고 표 본문만 ScrollViewer로 감쌌다. 화면 제목·사람 추가·표 머리글·하단 저장 영역은 고정이다. 가상30명으로 표 스크롤 끝에서도 머리글 좌표가 같고 페이지 전체 세로 넘침이 없으며 저장 버튼이 보이는지 검증했다.
4. **공휴일 이름**: 저장 원본을 변경하지 않는 표시 변환으로 ‘기독탄신일→성탄절’, ‘1월 1일/1월1일→신정’, ‘석가탄신일→부처님오신날’과 성탄절 대체공휴일 표기를 제공한다. 이미 저장한 공식명이 실제 휴일 화면에서 신정·성탄절로 보이는 시험을 통과했다. 부처님오신날 등 일반적인 기존 이름은 유지한다.
5. **일정 방식**: 기존 ScheduleMode_0~3 자동화 ID와4×4 전환 시험을 유지하면서 작은 한 줄 분할 선택 **모두 따로 / 주말 묶기 / 평일·토 묶기 / 모두 같이**로 줄였다. 선택한 방식 설명만 한 줄로 표시한다. 묶인 날은 평일·토요일 등 공통 카드 하나로 표시하며 기존 시간·인원·순번 매핑은 유지한다.
6. **규칙 설명·모달**: 세 체크박스 옆 ? 버튼을 누르면 초안 스타일 말풍선으로 짧은 설명과 가상 A/B 예시를 보여 준다. 규칙 설정 모달에 세 규칙의 켜기/끄기와 설명·예시, 자동 조정/엄격 순서 두 방식 설명을 모았다. 모달 취소는 원래 체크 상태를 유지하고 저장은 실제 규칙·배정 방식으로 반영·저장되는지 검증했다.
7. **토요일 목록 색**: 날짜에 실제 적용된 카드를 기준으로 목록 토요일 배경을 달력과 같은 **#F6F9FF**, 휴일은 **#FFF7F7**로 표시한다.12-05 토요일 /12-06 일요일의 실제 Grid 배경색을 고정 단언했다.
8. **확정 이력·시작 기준**: 엔진 `QueueStateRecovery`와 `RosterViewModel.OpenMonthAsync`를 먼저 확인했다. 바로 이전 달이 없으면 과거 마지막 확정본의 끝 차례를 선택하지 않고 설정의 시작 차례를 제안한다. 따라서10월 확정·11월 미확정·12월 화면의 실제 문구는 **‘11월이 아직 확정되지 않았습니다. 순번은 저장된 시작 차례 기준으로 정합니다. 마지막 확정은 10월입니다.’**이며11월로 이동 버튼을 시험했다. 최초 이력이 없으면 만들기 전 시작 기준 모달에서 교대·묶음별 첫 사람을 선택한다. 기존 RosterSnapshot.OpeningPositions/QueueNext를 설정의 원자적 저장 경로로 기록하고 생성에 사용한다. 모든 큐 C를 선택·저장·재로드한 값과12-01 담당C를 고정 단언했다. 취소는 근무표를 생성하지 않고 configuration.json 바이트를 유지한다. 초안이 생긴 뒤 첫 안내 배너를 숨겨6주 달력의 기존 무스크롤 기준을 유지했다.

### 실패 확인과 회귀 보완

제품 수정 전 `UsabilityFeedbackTests`의 최초8사례는 **0통과/8실패**였다(`artifacts/simple-ui/usability/red/`). 첫 시도는 다른 PID로 실행 중이던 앱의 DLL 잠금 때문에 빌드 단계에서 중단됐고, 해당 작업 위치 앱을 정상 종료한 뒤 기능 실패를 확인했다. 중간 구현의 문자열/멤버 이름 컴파일 오류도 수정했다. 신규8사례는 구현 후 모두 통과했다.

전체 UI 첫 회귀에서 구 인라인 저장 경로1건과6주 달력 넘침 **38.17px** 1건이 실패했다. 전자는 명시적 모달 저장 경로로 갱신했고 후자는 초안 생성 뒤 필요 없는 첫 안내를 숨기는 구현으로 고쳤다. 다음 회귀에서는 F30 수정 표시 **212.3069ms**가 기존200ms 기준을 넘었다. 횟수 카드의 행/막대를 전체 재생성하지 않고 유지하며 변경된 값만 갱신하도록 고쳤다. 기준을 낮추지 않았고 다음 UI 전체 실행은 **150통과/0실패**, 수정 표시116.617ms·결원52.967ms를 기록했다(`ui-all3/`). 기존 초기 위치 확인을 자동 수락하던 시험은 주입 가능한 선택 콜백을 명시하고, 새 모달 시험은 기본 UI 경로를 직접 사용한다.

### 캡처·변경 파일

`artifacts/simple-ui/design-match/`의 기본4화면과 기존 날짜/확인/공동 자리 캡처를 갱신했다. 요청한 상태는 **WorkersDrag.png / RelationModal.png / Workers30.png / ScheduleModes.png / RulesModal.png / SaturdayList.png / MissingPreviousMonth.png / InitialPositionsModal.png**다. 가상 이름과 시험용 저장 위치 표시만 사용한다. 이미지를 열어 표 머리글·저장 영역 고정, 위치 표시선, 카드 통합, 모달 내용, 토요일 배경·배너를 확인했다.

캡처는 실제 WPF 창/컨트롤을 RenderTargetBitmap으로 그린 클라이언트 이미지다. 드래그 캡처는 구현된 위치 표시 상태를 재현했고 이동 시험은 드롭과 공유하는 이동 함수를 호출했다. OS 마우스로 OLE 드래그를 끝까지 조작한 시험으로 주장하지 않는다. 기존 날짜 Popup 캡처의 실제 시각 트리 합성 방식도 유지한다.

변경 파일:

- App: `MainWindow.xaml.cs`, `Simple/{AppModal,SimpleWorkersPage,SimpleHolidaysPage,SimpleShiftsPage,SimpleRosterPage,SimpleSettingsMapper}.cs`, 신규 `Simple/InitialPositionsDialog.cs`, `Styles/SimpleDesign.xaml`, `ViewModels/RosterViewModel.cs`.
- 시험: 신규 `UsabilityFeedbackTests.cs`와 `UsabilityDesignMatchTests.cs`; 기존 `Step5Fixtures.cs`, `SimpleUiTests.cs`, `ExperienceTests.cs`, `GroupingRecheckTests.cs`, `QaStep5DefectTests.cs`, `DesignMatchTests.cs`의 모달/입력 경로와 가상 캡처 표시.
- 문서: README.md, 이 문서. 개인정보 재검사에서 개인 경로·실명·PC명·이메일·실제 명단 ID 일치0건을 확인했다.

최종 경계 보강:

- 확정 이력이 없으면 **저장된 초안이 있어도** 다시 만들기에서 시작 기준 모달을 연다. 이 경우를 추가했을 때 기존 구현은 모달을 건너뛰어0통과/1실패(`draft-baseline-red/`)였고, 조건을 보완한 뒤 취소 시 기존 초안 바이트 보존 시험이 통과했다(`draft-baseline-green/`). 이미 생성한 초안에는 작은 첫 확정 안내를 상태줄에 표시한다.
- 기존 근무 방식 모달을 변경 없이 저장하면 중복 관계 오류로 닫히지 않던 경우도 실패 시험을 확인했다(`relation-noop-red/`). 같은 값/이미 단독인 저장은 정상적으로 닫되 Dirty를 만들지 않도록 수정했다. 보강한 UsabilityFeedbackTests 전체는 **11통과/0실패**(`boundaries-green/`)였다.

초안 보유 경계를 추가한 뒤 전체 실행 `final2/`에서는 UI **150통과/1실패**였다. 기존 T21 시드 시험이 Window 없이 SimpleRosterPage를 만들어 초기 기준 모달의 소유 창이 없었던 시험 구성 문제였다. 다른 구 시험과 마찬가지로 시작 기준 선택 콜백을 명시해 기본 위치를 자동 수락하도록 연결했고, **저장 시드100→다시 만들기101, 월 입력,12월 파일 바이트 보존**의 원문 고정 단언은 바꾸지 않았다. 새 초기 모달 시험은 이 콜백을 사용하지 않고 실제 앱 모달을 조작한다.

### 최종 명령·결과

~~~powershell
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~UsabilityFeedbackTests --logger trx --results-directory artifacts/simple-ui/usability/red
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~UsabilityFeedbackTests --logger trx --results-directory artifacts/simple-ui/usability/boundaries-green
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/usability/final3
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario publish/win-x64
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
python artifacts/privacy-audit.py
git diff --check
~~~

locked restore PASS, Release **경고0/오류0**. 최종 전체 **578통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App151 / Output25). 기존566건에 App12건을 추가했다. 최종 TRX는 `artifacts/simple-ui/usability/final3/`다. 최종 실행에서 요청한8개 상태와 기존4화면/Popup/모달/공동 자리 캡처를 갱신했다.

최종 실측: 수정 표시 **110.270ms**, 결원 표시 **63.113ms**, Dispatcher 최대 **58.968ms**, 취소 **23.677ms**.200ms/1000ms 기준을 유지했다. tests/tools verify5종과 기본/복합 출력 PackageVerifier, diff 검사 모두 PASS다. 기본/지정 시드 및 공동 자리 생성 바이트가 독립 프로세스2개에서 일치했다.

당시 개인정보 검사는 커밋 대상 275개 파일을 대조했다. 사용자명·개인 경로·PC명·이메일·명단 이름과 ID·설정 전문 일치는 0건이었다.

이번8개 기능은 위 UI·저장·생성 사례로 충족했다. 드래그는 위치 표시와 실제 드롭에 연결된 이동 함수 시험까지 확인했으며, OS 마우스로 끌기 시작부터 놓기까지 수동 조작한 검증은 하지 않았다. 물리 프린터/실제 Excel 앱과 앞 절의 엄격 DLL 격리 환경 제한은 그대로이며 이번에 추가 통과했다고 주장하지 않는다. SDK/라이브러리 변경·다운로드, 커밋·푸시는 하지 않았다.

최신 Release 앱을 기본 사용자 저장 위치로 재실행했다(**PID44336**, 창 제목 근무표, 응답 정상). 저장소 루트에서 실행하는 명령:

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

## 1280×820 캡처 다듬기 — 2026-12-16

기존 기능·고정 기대값·시간 기준을 유지하고 다음 세 항목을 정리했다. 기존 미커밋 변경을 유지했으며 커밋·푸시하지 않았다.

1. **명단**: 머리글과 행이 같은 열 너비를 사용하도록 맞추고,132px 날짜 입력과 좌우 여백을150px 열 안에 넣었다. 이름 입력은 열에 맞춰 늘어나며 가로 스크롤을 제거했다. 기본 순서 칸에는 ⋮⋮와 순번 숫자만 보이고, 행을 가리키거나 선택/키보드 포커스를 주면 작은 ↑/↓ 버튼을 표시한다. 순서 변경 뒤 숫자도 갱신한다. 이름 칸/손잡이 등 행에서 Alt+↑/↓ 이동을 지원하고 날짜 직접 입력의 Alt+↓ 달력 기능은 유지한다.
2. **근무 설정**: 일정 방식 전용 카드를 없애고 제목 아래 설명 줄 오른쪽에 자동 너비의 작은 분할 선택을 넣었다. 왼쪽에는 선택한 항목의 한 줄 회색 설명, 자세한 설명은 툴팁으로 제공한다.3/2/2교대에서도 기본 규칙 카드가 페이지 스크롤 없이 들어온다. 체크박스 바로 옆 ?는 **16×16px 원형 회색 테두리**로 줄였다. 기존 일정 방식4×4 전환·규칙 저장/취소 시험은 그대로 유지했다.
3. **첫 기준 모달**: 제목을 **첫 근무표 시작 기준**으로 통일하고 중복 부제를 지웠다. 설명은 **교대·묶음별로 처음 근무할 사람을 선택하세요.** 한 줄만 남겼다. 저장/취소와 기존 시작 위치 기록 방식은 유지한다.

### 검증 환경과 실제 결과

작업 위치 앱 PID44336이 닫기 요청 후에도 종료되지 않았다. 기존 입력을 임의로 버리지 않도록 저장/버림/직접 정리 선택을 요청했고 아직 응답을 받지 못했다. Windows 앱 상태 확인을 시도했으나 Computer Use의 필수 `@oai/sky` 모듈이 없어 현재 확인창 종류를 읽지 못했다. 따라서 실행 앱의 입력 내용을 저장/폐기하거나 강제로 종료하지 않았다.

원래 출력 폴더의 DLL 잠금 때문에 기본 위치 빌드는 중단됐다. Compile 타깃만 단독 호출한 시도도 WPF 생성 타깃이 빠져 실패했고 완전한 빌드로 대체했다. 현재 커밋 대상 파일만 ignored **artifacts/compact-validation/**에 복사해 실행 앱과 분리하여 검증했다. 원본과 검증 사본의 src/tests **259파일 SHA-256 일치**를 확인했으며 manifest는 `artifacts/compact-source-manifest.json`이다. 실제 사용자 설정 파일이나 ignored 실행 산출물은 소스 복사에 포함하지 않았다.

검증 폴더에서 실행한 명령:

~~~powershell
Push-Location .\artifacts\compact-validation
dotnet restore --locked-mode
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~CompactLayoutTests --logger trx --results-directory artifacts/simple-ui/compact/layout
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/compact/final
Pop-Location
python artifacts/privacy-audit.py
git diff --check
~~~

동일 소스 검증본의 locked restore PASS, Release **경고0/오류0**. 신규 레이아웃3사례 PASS: 날짜 입력의 우측/여백이 열 경계를 넘지 않음, 기본 이동 버튼 숨김과 포커스 시 표시·순번, 일정 선택의 제목 아래 배치·16px 아이콘·규칙 카드 뷰포트 내 배치, 모달의 단일 제목·설명. 기존 기능 시험의 정답이나 기준값은 바꾸지 않았다.

전체 **581통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App154 / Output25). 기존578건에 레이아웃3건을 추가했다. 최종 실측은 수정 표시 **120.986ms**, 결원 표시 **55.516ms**, Dispatcher 최대 **43.058ms**, 취소 **62.834ms**다.200ms/1000ms 기준을 유지한다. TRX를 원래 `artifacts/simple-ui/compact/final/`에도 복사했다.

### 캡처·변경 파일·남은 작업

검증본의 실제 WPF 캡처를 원래 `artifacts/simple-ui/design-match/`로 모았다. Workers.png·Workers30.png·WorkersDrag.png, Shifts.png·ScheduleModes.png·RulesModal.png, InitialPositionsModal.png와 기존 캡처를 갱신했다. Workers/Shifts/InitialPositionsModal 이미지를 직접 열어 날짜 열 정렬·가로 스크롤 없음·기본 손잡이/숫자, 제목 설명 줄 오른쪽의 선택·규칙 카드 전체 표시·작은 원형 ?, 단일 모달 제목을 확인했다. 모두 가상 이름과 시험용 저장 위치를 표시한다.

이번 변경은 `SimpleWorkersPage.cs`, `SimpleShiftsPage.cs`, `InitialPositionsDialog.cs`, `Styles/SimpleDesign.xaml`, 신규 `tests/DutySetter.App.UiTests/CompactLayoutTests.cs`와 이 문서다. 개인정보 재검사는 현존276파일·일치0건, diff 검사도 PASS다.

**앱 교체·재실행은 아직 대기 중이다.** 현재 실행 중인 PID44336은 직전 버전이며 이번 화면 변경을 아직 포함하지 않는다. 기존 입력을 저장할지 버릴지 사용자 선택 후 원래 위치의 Release를 다시 빌드하고 새 앱을 실행해야 한다. 이 제한을 완료 또는 재실행 성공으로 기록하지 않는다.

## 배지·드롭·시작 기준 재검토 — 2026-12-16

사용자 요청1~4와 QA P2를 구현하고,5번은 분석·제안만 수행했다. 원래 실행 중인 앱에는 닫기/강제 종료를 요청하지 않았다. 별도 `artifacts/interaction-validation/`에서 검증했다. 기존 미커밋 작업을 유지했고 커밋·푸시하지 않았다.

### 변경과 실패 시험

제품 수정 전 신규 InteractionRecheckTests14사례는 **2통과/12실패**였다(`interaction/red/`). 통과한 기존 동작은 회귀 사례로 유지했다. 수정 후14건 통과했고, 용량 반례와 동률 FIFO 보강까지 포함한 최종 신규16사례도 전체 회귀에 포함했다.

- **행 전체 드롭**: 입력·날짜 내부 TextBox·배지 및 템플릿 자식까지 AllowDrop을 허용한다. 뷰포트의 Preview와 버블링 DragOver/Drop에서 이미 처리된 이벤트도 받아 입력 컨트롤 위의 금지 커서/드롭 무시 원인을 처리한다. 자식이 Handled=true로 표시한 이름/날짜/배지 Drop을 실제 라우팅해 A를 C뒤로 옮긴 **B/C/A/D**를 고정 단언했다. 위/아래 끝은60ms 타이머로 마우스를 더 움직이지 않아도 스크롤하며, 놓기·취소·화면 이탈 시 중지한다. 위/아래 각각 자동 스크롤 시험을 통과했다.
- **근무 방식 배지**: 한 행에 단독 근무 ▾ 또는 같이 · 상대 ▾ 하나만 표시한다. 같은 배지를 눌러 모달을 연다. 종류 드롭다운을 단독/같이 라디오2개로 바꾸고 같이일 때만 상대·기간을 표시한다. 별도 근무 방식 버튼·× 삭제·배지 클릭 삭제 안내를 제거했다. 단독 저장으로 관계를 해제한다. 저장/취소·기간·기존 숨긴 분리 관계 보존 시험은 유지했다.
- **규칙 인라인**: 규칙 설정 버튼/모달과 근무표 만들기 버튼을 제거했다. 세 체크와 배정 방식은 화면에서 바로 수정·저장·재로드한다. ?는 문구 바로 옆 **14px, 무테 연회색 원형**이며 마우스를 올리거나 키보드 포커스를 주면 디자인 툴팁을 연다. 클릭 동작은 없다. 기존16px 레이아웃 단언은 이번 승인값14px로 바꿨으며 시간/기능 정답 기준은 유지했다.
- **야간 설명 QA P2**: ‘연속 야간 뒤 하루 쉬기’로 표시한다. ‘화·수 연속 야간은 가능하며 수요일 야간이 마지막이면 목요일은 쉼’ 예시로 기존 ShiftSpecificRules의 구간 후 휴식을 정확히 설명한다. 엔진 규칙 자체는 바꾸지 않았다.
- **쉬운 다음 차례 안내**: ‘보류 없음’을 없애고 ‘다음 차례: B부터’만 표시한다. 빠진 차례가 있을 때만 ‘지난달 빠진 차례1건: B (2026-12-02) — 먼저 배정합니다.’를 추가한다. 차례 잃음 정책의 남은 항목에는 먼저 배정한다고 약속하지 않고 확인 필요로 표시한다. 모두 같이의 ‘평일·토요일·휴일 당직’은 ‘당직’으로 줄인다. 화면/확인 모달/상태 문구에 적용했으며 실제 이월 날짜와 인원 단언을 유지했다.
- **저장 시작 기준 QA P2**: 확인 필요 여부와 저장 시작 기준 적용을 분리했다. 직전 대응 큐가 없거나 새 큐이면 저장한 C를 사용하고, 유효한 대응 큐이면 기존 이월을 보존한다. 자동/엄격×직전 이력 없음/다른 큐 이력 있음 **4조합**에서 저장C·복구C·1월1일C를 고정 단언했다.
- **공동 자리+빠진 차례 재정렬**: A/C 공동의 명단을 B/C/A/D로 바꿔도 다음C를 유지한다. 다른 날짜의 D/B 이행은1월1일D /2일B /3일A·C /4일D다. 같은 날짜의 C(원래 인덱스0)/B(1) 이행은 새 명단의 B선두에 영향받지 않고 **1월1일A·C /2일B /3일A·C /4일D**다. 원래 날짜·인덱스·FIFO를 저장/재로드 후 그대로 검증했다.

### 5번 분석

별도 [2027년 1월 생성 사례](january-2027-analysis.md)는 주간·저녁 중복 배정과 야간 미배정에 관한 사용자 보고를 가상 데이터로 재현한다. 가상 A–G 중 한 쌍이 자리를 공유하면 6단위다. 3교대가 각각 2자리를 요구하는 예에서는 하루 한 교대 제한을 적용할 때 여유 단위가 없다. 가상 고정표의 월간 평가와 엄격 순번의 미배정 회귀는 해당 문서에 기록했다.

대응 큐가 없는 경우 저장된 시작 기준을 복구하는 QA 수정은 두 배정 모드를 검증했다. 사전 용량 안내, 하루 상한, 조건 변경 시 시작 기준 선택, 미배정 문구에 관한 이후 변경은 다음 절에 기록했다.

### 검증·캡처·앱 유지

~~~powershell
# artifacts/interaction-validation 에 현재 커밋 대상 소스만 복사한 뒤 실행
dotnet restore --locked-mode
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~InteractionRecheckTests --logger trx --results-directory artifacts/simple-ui/interaction/red
dotnet test tests/DutySetter.App.UiTests -c Release --no-restore --filter FullyQualifiedName~InteractionRecheckTests --logger trx --results-directory artifacts/simple-ui/interaction/green
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/interaction/final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/scenario
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
../../.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario ../../publish/win-x64
../../.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended ../../publish/win-x64
# 원래 작업 폴더에서 실행
python artifacts/privacy-audit.py
git diff --check
~~~

locked restore PASS, 동일 소스 검증본의 Release **경고0/오류0**. 전체 **597통과/0실패/0건너뜀**(Domain164 / Engine218 / Storage20 / App170 / Output25). 기존581건에16건 추가. 원본/검증 사본의 src/tests **261파일 SHA-256 일치**. manifest는 `artifacts/interaction-source-manifest.json`. TRX는 원래 `artifacts/simple-ui/interaction/final/`에도 복사했다. tests/tools verify5종·기본/복합 출력 PackageVerifier·diff 검사 PASS.

최종 실측: 수정 표시 **80.293ms**, 결원 표시 **41.425ms**, Dispatcher 최대 **35.582ms**, 취소 **29.239ms**.200ms/1000ms 기준을 유지한다. 개인정보 검사는 이름/개인 경로/PC명/이메일/실제 명단 이름·ID 일치0건이며 미검사 바이너리0이다.

기본4화면, 배지/라디오 모달, 인라인 규칙과 **RuleHelpHover.png**를 `artifacts/simple-ui/design-match/`에서 갱신하고 이미지를 열어 확인했다. 제거한 규칙 모달의 오래된 RulesModal.png도 제거했다. 기존 Popup처럼 툴팁 이미지는 실제 WPF Popup 시각 트리를 렌더해 부모 클라이언트 이미지에 합성했다. 실제 OS 마우스 OLE 드래그의 끝까지 수동 조작은 미확인이며, 이번에는 자식 입력의 처리된 라우팅 이벤트와 연속 가장자리 스크롤까지 검증했다.

제품 변경은 신규 `Simple/WorkerDropBehavior.cs`, `SimpleWorkersPage.cs`, `SimpleShiftsPage.cs`, `SimpleRosterPage.cs`, `Styles/SimpleDesign.xaml`, `ViewModels/RosterViewModel.cs`. 시험은 신규 InteractionRecheckTests와 기존 단독/같이·규칙·캡처·용어 시험의 UI 경로 갱신이다. README와 이 문서·분석 문서를 갱신했다. 저장 모델·패키지/SDK 버전·야간 규칙·하루 상한·실제 사용자 데이터는 바꾸지 않았다.

원래 앱 PID44336은 사용 중이므로 유지했다. 사용자 종료 후에만 원래 위치에서 경고를 오류로 취급해 빌드하고 앱을 다시 실행하는 **로컬 대기 프로세스 PID28660**을 등록했다. 검증 시점의 제품 소스 해시가 달라지면 재실행하지 않는다. 다른 앱 인스턴스를 강제로 닫지 않는다. 상태는 `artifacts/app-relaunch/status.json`, 현재 **waiting_for_user_to_close**다. 이는 재실행 완료가 아니라 조건부 대기 상태이며 실제 새 PID는 상태 파일에 기록된다. 대기 도구는 ignored artifacts 안에만 두고 조용한 창으로 실행했다.

## 하루 상한·조건 변경 확인·미배정 안내 및 추가 입력 피드백 (2026-12-17)

### 이번 변경

- 새 설정은 한 사람 하루 1교대가 기본이다. 기본 규칙에서 1교대/2교대를 선택하며, 예전 파일의 두 필드는 관련 없는 저장으로 바꾸지 않는다. 예전 3교대 이상 값도 기존값으로 표시한다. 스키마 호환을 위해 1교대는 `AllowMultipleShiftsPerDay=false, MaxShiftsPerDay=2`로 저장한다(끔일 때 실제 상한은 1). 저장 모델·스키마 버전은 그대로다.
- 하루 1교대에서도 시각이 겹치지 않는 서로 다른 교대 큐를 저장할 수 있다. 동일 유형 중복·겹치는 시각에 대한 기존 검증은 유지한다. 기존 사용자 정의 시간 시험은 기존 저장본의 2교대 허용 값을 명시했다. 고정 기대 시간·인원·200ms 기준은 바꾸지 않았다.
- 이전 확정본과 교대 유형/시각·필요 인원·날 묶음·참여자/입퇴사·공동 자리가 대응하지 않으면 생성 전 시작 기준 모달을 연다. 이름 변경과 명단 순서 변경만으로는 대응을 끊지 않는다. 연결되는 큐의 차례는 유지하고, 변경된 큐에 공동 자리 단위 권장값을 제시한다. A/C 공동 자리의 고정 예는 각1자리일 때 A/B/D, 각2자리일 때 A/D/F다(아래 QA 재검토에서 필요 자리 수 반영을 수정). 사용자가 선택한 F는 저장·재로드·생성 입력에서 F로 유지된다. 두 배정 모드를 시험했다.
- 미배정은 해결된 수요와 실제 배정된 공동 자리 수를 대조한다. 빈칸 레코드를 지워도 부족 수는 유지된다. 야간 62자리/31일 예를 그대로 단언하며, 규칙 부족 판정 31건을 더해 93건으로 안내하지 않는다. 원인 힌트는 일치하는 시작 차례나 날짜별 실제 용량 조건이 확인될 때만 표시한다.
- 수정 평가와 안내 계산은 작업 스레드에서 수행한다. 바뀐 칸·경고는 UI에 먼저 반영하고 저장 실패 때는 이전 초안으로 복원한다. 경고 버튼도 재사용해 전체 경고 목록을 매번 다시 만들지 않는다.
- 근무 방식 라디오는 투명한 행 히트 영역과 채운 동그라미 배경을 사용한다. 동그라미/문구/행 끝의 실제 히트 대상을 찾아 마우스 입력 이벤트를 전달하고 선택을 단언했다. 위/아래·좌/우 및 스페이스 입력도 지원한다.
- 공휴일 체크를 풀어도 체크박스 문구는 휴일, 배지는 공휴일이다. 날짜·이름만 연회색으로 표시한다. 저장 의미는 평일 근무 예외로 유지한다. 직접 추가한 날짜에만 명단과 같은 휴지통 버튼을 제공하며 삭제 후 휴일/예외의 재로드 결과를 검사한다.

### 변경 파일 (이전 Step 6 변경과 구분)

이번 추가분은 `MainWindow.xaml.cs`, `SimpleSettingsMapper.cs`, `SimpleShiftsPage.cs`, `SimpleStartPolicy.cs`(신규), `InitialPositionsDialog.cs`, `RosterGuidance.cs`(신규), `SimpleRosterPage.cs`, `SimpleWorkersPage.cs`, `SimpleHolidaysPage.cs`, `Styles/SimpleDesign.xaml`, `RosterViewModel.cs`, Domain `Validation/SettingsValidator.cs`, `README.md`다. 시험은 `SelectedPolicyTests.cs`, `InputPolishTests.cs`(신규), `SimpleUiTests.cs`, `QaStep5DefectTests.cs`, `RestoredSimpleFlowTests.cs`다. 수동 수정/확정 시험은 페이지 작업이 실제 완료될 때까지 기다리도록 보강했으며 기대 담당자·위반 수는 유지했다. 출력 렌더러·설치본·Step 6 기능은 이번 추가분에 포함하지 않는다.

### 실패 우선·검증 기록

추가 시험의 최초 실행은 20건 중 실패19/통과1이었다. 여기에는 하루 상한과 기존 교대 큐 검증 충돌로 설정 입력 단계에서 실패한 사례도 포함한다. 저장 범위는 기존 2–10 계약을 유지하도록 입력 예를 바로잡았다. 후속 기존 3교대 값 보존 사례를 포함한 새 시험은 21건이다. 중간 전체 시험에서는 F30 미배정 표시가 236–298ms로 실패하여 완료로 처리하지 않았다. 계산과 UI 반영을 개선한 뒤 추가/성능 집중 22건이 통과했다(수정94.711ms, 미배정41.738ms). 최종 전체 결과는 아래에 기록한다.

검증은 실행 중인 사용자 앱을 닫지 않기 위해 `artifacts/policy-validation`에 커밋 대상 소스/시험을 복사해 수행한다. 원래 작업 폴더에서 시도한 빌드는 실행 중 앱의 DLL 잠금으로 실패했으며 통과로 세지 않는다. 최종 소스 해시 대조·빌드·시험·검증 스크립트는 별도 폴더 기준이다.

```powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore -warnaserror
dotnet build tests/DutySetter.PackageVerifier -c Release --no-restore -warnaserror
dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1 --logger "trx;LogFilePrefix=final" --results-directory artifacts/simple-ui/policy/completed
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
```

### 가상 회귀 시험·캡처·남은 범위

`SelectedPolicyTests`는 가상 명단에서 하루 한 교대를 고르면 같은 날 중복 배정이 생기지 않는지 확인했다. 공동 자리 단위 권장값의 첫날 미배정 0자리는 아래 QA 재검토에서 별도로 검증했다.

`artifacts/simple-ui/design-match/`의 4개 기본 화면과 `RelationCircleSelected.png`, `HolidaysUnchecked.png`, `HolidaysUserTrash.png`, `ChangedConditionsModal.png`를 갱신한다. 가상 데이터의 실제 WPF 레이아웃을 RenderTargetBitmap으로 캡처한다. 라디오 시험은 WPF 히트 테스트/라우팅 입력 검증이며 물리 마우스·OS UIA 시험으로 과장하지 않는다. 공휴일 해제/삭제 캡처는 해당 행이 보이도록 스크롤한 상태다.

조건이 대응하지 않는 이전 확정본이 계속 남아 있으면 다시 만들기에서도 시작 기준을 재확인한다. 확인한 조건에 새 확정본이 대응할 때 기존 이월 경로로 돌아간다. 추가 스키마나 확인 완료 플래그를 만들지 않았다.
추가 표시 개선 이후에도 전체 시험에서 251–257ms 재발을 확인했다. 공동 자리 관계가 없는 설정의 용량 계산에서 불필요한 공동 자리 확장 경로를 제거한 뒤 전체 UI191건이 통과했다. 해당 실행 실측은 수정61.278ms·미배정38.045ms, Dispatcher32.502ms·취소1.470ms다. 제품/시험265개 파일은 별도 검증 폴더와 SHA-256이 일치한다. 개인정보 검사283개 파일에서 실제 이름/ID·개인 경로·PC명·이메일·설정 전문 일치0건이었다.
### 최종 게이트 결과

- Locked restore 성공, Release `-warnaserror` 빌드 **경고0/오류0**. 같은 소스/시험265개 파일을 대조한 별도 검증 폴더에서 수행했다.
- 전체 `dotnet test` **618통과/0실패/0건너뜀**: Domain164, Engine218, Storage20, App UI191, Output25. 최종 TRX는 `artifacts/simple-ui/policy/accepted/`에 있다. 새 요청 시험21건도 이 전체 수에 포함된다.
- 최종 전체 실행 실측: F30 평가3.549ms, 수정 표시77.136ms, 미배정 표시39.702ms, Dispatcher 최대39.846ms, 취소23.401ms. 기준200ms/1초는 그대로다.
- `verify_architecture.py`, `verify_stable_hash_processes.py`, `verify_engine_processes.py`, `verify_banned_api.py` 모두 통과. 기본 시드·명시 시드·공동 자리의 실제 생성 바이트가 별도 프로세스2개에서 일치한다. 금지 API4종은 Domain/Engine 각각 RS0030으로 거부된다.
- `verify_xlsx.py`는 F-OWN/확장 통합 사례의 달력·사람별 양쪽 모두 통과. PackageVerifier도 두 사례의 PDF/XPS 경계·문자열·날짜별 고정 담당자 검사를 통과했다. 설치본 엄격 격리 게이트를 새로 통과했다고 주장하지 않으며 Step6에 기록한 호스트 DLL 제한은 그대로다.

추가 실행 명령(별도 검증 폴더 기준):

```powershell
../../.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/scenario ../../publish/win-x64
../../.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended ../../publish/win-x64
tests/DutySetter.PackageVerifier/bin/Release/net10.0-windows/DutySetter.PackageVerifier.exe artifacts/step6/scenario
tests/DutySetter.PackageVerifier/bin/Release/net10.0-windows/DutySetter.PackageVerifier.exe artifacts/step6/qa-t52-extended
```

앱은 사용자가 실행 중인 인스턴스를 유지했다. 조건부 재실행 도구 PID37524가 사용자가 닫기를 기다린다. 상태 파일 `artifacts/app-relaunch/status.json`은 **waiting_for_user_to_close**이며 현재 앱 PID36804다. 사용자가 닫으면 검증 당시 제품 소스 해시를 대조하고 원래 Release 앱을 빌드한 뒤 실행한다. 아직 새 버전 재실행이 끝났다는 뜻은 아니다. 소스가 변경되면 안전하게 중단한다. 커밋·푸시는 하지 않았다.
## QA P2 재검토: 수요 단위 시작 기준·현재 수요·원인 힌트 (2026-12-17)

### 세 건의 수정과 고정 반례

1. 시작 기준 추천은 각 교대의 필요 자리 수만큼 공동 단위를 예약한다. A/C 공동·단독 B,D,E,F,G에서 1자리씩은 A/B/D, 2자리씩은 **A/D/F**다. 후자는 첫날 주간 A·C+B, 저녁 D+E, 야간 F+G, 미배정0으로 고정 단언했다. 수요2/1/1은 A/D/E다. 변경하지 않은 큐는 표시 순서와 무관하게 먼저 전체 필요 단위를 예약하므로, 앞/뒤의 기존 F와 A를 유지하고 가운데만 바꿀 때 F/D/A다. 4단위로 6자리가 필요한 반례는 A/D/A·미배정2이며 인원이 부족한 상황을 추천만으로 해결했다고 주장하지 않는다.
2. 부족 안내는 스냅숏 설정의 DayResolver가 내놓는 **현재 양의 수요**만 기준으로 한다. 과거 Unfilled 행을 수요로 추가하던 fallback을 제거했다. 휴무·모든 수요0·날 종류 근무 끔·트랙 제거의 네 반례는 오래된 빈칸이 남아도 부족0이다. 한 유형만0이면 나머지 두 유형의 부족2는 유지된다. 현재 수요1/2의 실제 빈칸 레코드가 전혀 없는 반례도 각각 부족3/6으로 계산한다.
3. 중복 시작 포인터만으로 원인을 안내하지 않는다. 실제 미배정 교대의 시작 공동 단위가 앞 교대와 같고, 그 단위가 앞 교대에 실제 배정되어 하루 상한을 소진했는지 검사한다. 그날의 해당 단위 배정을 제거한 가정에서 대상 교대 후보가 구조/필수 규칙을 통과하는지도 확인한다. 관련 없는 두 큐의 중복, 시작자가 실제로 안 쓰임, 2교대 상한까지 아직 여유가 있음, 유형상 불가, 별도 휴식 제약, 자동 조정, 먼저 배정할 이전 차례가 있는 경우는 원인 힌트가 없다. 실제 소진한 경우만 날짜·대상 교대와 함께 안내한다. A/C와 C 포인터도 동일 공동 단위로 비교한다.

용량 안내는 해당 큐 참여자·입퇴사/보관·필수 불가일·필수 유형별 가능자 교집합을 반영한다. 공동 자리의 두 사람 모두 자격이 있어야 한 단위로 센다. 유형별 자리와 단위를 이분 매칭하여, 가능자 합집합3이어도 두 교대가 A 한 사람만 가능하면 최대2자리로 안내한다. 7명 중 큐 참여자가 A/B/C뿐이면3단위, A/C 중 C가 필수 불가일이면 공동 단위를 제외하고6자리 중 최대5자리로 고정 검증했다. 꺼진 가능자 규칙과 권장 가능자 규칙은 필수 용량을 줄이지 않는다.

### 파일과 실패 우선 결과

제품은 `SimpleStartPolicy.cs`, `RosterGuidance.cs`, 신규 `SimpleDutyEligibility.cs`만 수정했다. 저장 모델·엔진 배정 전략·스키마는 바꾸지 않았다. `PolicyQaRecheckTests.cs`에 가상 A–G의 새 시험26건을 추가했다. `SelectedPolicyTests.cs`의 수요2자리 추천 기대값을 고정 A/D/F로 정정하고 원인 안내 문구도 실제 소진 원인으로 고정했다. README와 이 결과 문서를 갱신했다.

구현 전 새 시험26건과 관련 기존7건을 실행해 **24실패/9통과**를 확인했다(`artifacts/simple-ui/policy-qa/red/red.trx`). 수정 후 새26건·기존 SelectedPolicy16건·F30 표시 성능1건, 총 **43통과/0실패**다(`green/green.trx`). 집중 실측은 수정139.078ms·미배정74.664ms로 기존200ms 기준을 유지한다. 최종 전체/게이트 결과는 아래에 별도 기록한다.

### 안내의 한계

참여 순번·유형별 가능자 기준 용량은 정적 기회 상한이다. 모든 시간·휴식·공평·기간 간 제약을 푼 전역 해나 불가능 증명이 아니다. 시작 차례 원인은 엄격 모드에서 실제 상한 소진이 확인된 경우만 다룬다. 자동 모드, 필요한 이전 달 셀을 스냅숏 메타데이터만으로 확인할 수 없는 경계, 필수 전역 공평 조건 등에서는 추측을 피하기 위해 원인 안내를 생략한다. 추천은 각 큐에 처음 수요가 있는 날짜 기준이며 모든 이후 날짜까지 완성을 보장하지 않는다.
### 최종 검증 (P2 세 건)

동일한 제품/시험267개 파일의 SHA-256을 대조한 `artifacts/policy-validation`에서 수행했다. `restore --locked-mode` 성공, Release `-warnaserror` 빌드 **경고0/오류0**, 전체 **644통과/0실패/0건너뜀**(Domain164·Engine218·Storage20·App UI217·Output25)이다. TRX는 `artifacts/simple-ui/policy-qa/final/`, 실패 우선/집중 결과와 검증 로그도 같은 상위 폴더에 있다.

최종 실측: F30 평가1.960ms, 수정130.976ms·미배정65.659ms, Dispatcher 최대87.195ms·취소60.172ms. 기준을 완화하지 않았다. architecture/stable_hash_processes/engine_processes/banned_api/xlsx 검증이 모두 통과했다. PDF/XPS PackageVerifier도 F-OWN/확장 통합 출력 양쪽을 통과했다. 실행 명령은 앞 절과 같고 결과 경로만 `artifacts/simple-ui/policy-qa/`로 분리했다. 원래 앱이 파일을 사용 중이므로 원본 앱은 강제 종료하지 않았다. 커밋·푸시는 하지 않았다.

개인정보 검사285개 대상에서 실제 이름/ID·개인 경로·PC명·이메일·설정 전문 일치0건이다. 캡처의 변경 조건 모달도 필요2자리 추천 A/D/F로 갱신했다. 이전 재실행 대기는 소스 수정 전 중지했으며, 이어서 받은 PDF/사용성 요청을 완료한 최종 소스로 다시 등록한다. P2 세 건의 검증 완료와 새 버전 앱 재실행 완료를 혼동하지 않는다.

## 인쇄·근무표 안내·모달 위치 재확인

- 명단의 순서 화살표는 해당 행에 마우스가 올라갔을 때 표시한다. 키보드 Alt+위/아래로도 순서를 바꿀 수 있고 근무 방식 배지에 둥근 파란 포커스 테두리를 적용했다.
- 확인할 항목은 종류별 왼쪽 목록으로 표시한다. 근무 횟수 경고에는 가상 이름과 횟수를 직접 표시하고, 날짜 항목을 누르면 그 날짜로 이동한다. 날짜 이동을 추가하면서 목록 행의 자동화 ID가 덮여 토요일/휴일 배경 시험이 실패했다. 기존 ID를 보존하면서 날짜 이동을 등록하도록 수정해 기존 색상 단언을 그대로 통과했다.
- 설정을 바꾼 뒤에는 **새 설정으로 다시 만들기**를 표시한다. 수동 수정도 교체한다는 확인을 받으며 취소하면 이전 칸을 유지한다. 부족 안내는 현재 수요와 실제 미배정 자리 수를 한 번씩 집계한다.
- 사이드 메뉴의 저장 문구와 고정 상태/저장 위치 표시를 제거했다. 저장 메시지는 3초 토스트에 표시하고 내보내기 완료 토스트에서 파일을 열 수 있다.
- 편집과 확인 모달은 공통 카드의 윗변을 고정한다. 같이 근무 입력이 열릴 때 카드는 아래로 늘어난다. 라디오 히트 영역 클릭 전후와 다시 접은 뒤의 제목·라디오 화면 좌표를 비교했다. 수정 전 열리는 순간 모두 37픽셀 위로 이동했고 수정 후 차이는 0픽셀이다. 캡처는 `artifacts/simple-ui/design-match/RelationModalAnchored.png`에 있다.

위치·토요일 행·미리보기와 인쇄 이미지 동등성 시험을 함께 실행해 수정 전 3실패를 확인했다. 수정 후 관련 UI 시험은 9통과다. 최종 전체 **738통과·0실패·0건너뜀**, Release **경고 0·오류 0**, 잠금 복원 성공이다. 기존 F30 평가 2.140ms, 수정 표시 152.552ms, 미배정 표시 86.163ms, Dispatcher 최대 65.643ms, 취소 1.524ms로 기준을 유지했다. 최종 검증 명령과 빈 PDF·3양식 출력 결과, 설치 검증 제한은 [인쇄 미리보기와 PDF 개편](pdf-redesign-results.md)에 기록했다.

사용자가 실행 중이던 앱을 닫은 뒤 검증한 소스로 Release 앱을 다시 빌드해 실행했다. 제품·시험 281개 파일을 검증 폴더와 해시로 대조했다. 커밋과 푸시는 하지 않았다.

## 12월 17일 QA 재검토

이미 진행된 교대의 월초 차례나 수동 삭제에 부족 원인 힌트를 붙이지 않는다. 전월과 겹치는 근무 경고는 현재 월의 관련 칸을 열고, 설정 변경 안내는 경고 목록을 펼치지 않아도 보인다. 전체 12건의 출력·화면 검증은 [인쇄 미리보기와 PDF 개편](pdf-redesign-results.md#12월-17일-qa-재검토)에 기록했다.

## 명단 순번 정렬과 이전 달 생성

- 간단 화면에서 설정을 저장하면 각 대기열의 참여자를 명단 표시 순서대로 정렬한다. 근무 기간은 날짜별 배정 가능 여부에만 쓰인다. 일부 인원만 참여하는 대기열의 기존 참여 범위, 공동 근무 관계, 남아 있는 다음 차례 사람을 유지한다. 예전에 순서가 어긋난 설정도 다음 **변경 내용 저장**에서 바로잡는다.
- 이전 순서로 만든 초안은 **명단 순서가 바뀌었습니다**와 **새 순서로 다시 만들기**를 표시한다. 기존 초안은 사용자가 전체 교체를 확인할 때까지 유지한다.
- 이미 확정된 달보다 앞선 초안을 만들 때는 더 이른 확정본에서 이어갈 수 있는 차례를 사용한다. 이어갈 확정본을 찾지 못하면 저장된 시작 차례를 사용한다. 이후 확정본의 기존 배정은 그대로 유지한다. 앞선 달을 확정하면 이후 확정본의 경계·장부 이월 기준을 다시 계산한다. 안내는 이 동작에 맞춰 표시한다.

회귀 시험은 가상 인원으로만 작성했다. 새로 들어온 근무 기간이 있는 사람의 위치, 기존 저장 자료 복구와 부분 대기열·공동 근무·다음 차례 보존, 초안 재생성 확인, 이전 달 생성과 이후 확정 배정 보존을 확인했다. 수정 전 4실패를 확인했고 수정 후 같은 회귀 시험은 4통과다.

원본과 제품·시험 파일 해시가 일치하는 `artifacts/roster-order-validation/`에서 `dotnet restore DutySetter.sln --locked-mode`, `dotnet build DutySetter.sln -c Release --no-restore -warnaserror`, `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`을 실행했다. Release 경고·오류 0건, 전체 782통과·0실패·0건너뜀이다. 구성별 통과 수는 Domain 164, Engine 218, Storage 20, App UI 355, Output 25다. 시험 로그는 해당 폴더 아래 `artifacts/roster-order/`에 있다.

`tests/tools/`의 아키텍처, 안정 해시·배정의 별도 프로세스 결정성, 금지 API, PDF와 XLSX 출력 검증을 실행했다. PDF 72개와 페이지 PNG 77개가 통과했고 PackageVerifier의 기본·확장 사례도 통과했다. 새 게시본 self-test는 종료 코드 0, Dispatcher 최대 43.310ms, 취소 179.575ms였다. XLSX 독립 검사는 통과했다. 게시본의 엄격 모듈 격리 검사는 기존 호스트 보안 DLL 때문에 실패했고, 호스트 모듈 허용 실행에서 출력과 백그라운드 왕복을 확인했다.

## 12월 20일 QA 재검토

| 번호 | 수정과 검증 |
| --- | --- |
| 1 · P1 | 미확정 월 생성·재생성은 해당 초안만 저장한다. 후속 확정본과 기존 백업의 바이트·수정 시각·존재 여부를 확인했다. 열린 근무표에서 후속 파일이 잠긴 상태로 생성하고, 생성 도중 다른 창에서 해제한 확정본이 다시 생기지 않는지도 확인했다. 확정본을 해제하며 재생성할 때는 별도 시험에서 후속 장부 재계산과 배정 보존을 확인했다. |
| 2 · P1 | 기존 교대 설정을 바꿀 때는 해당 대기열의 참여자를 유지한다. 가상 토요일 전용 대기열은 시간 변경 후 재로드하면 B·C·D, 다음 차례 D로 저장된다. 엄격 모드 12월 토요일 담당은 D·B·C·D다. 명단에 새 사람을 추가하는 별도 경로는 기존처럼 참여자 정보를 갱신한다. |
| 3 · P2 | 새 사람을 기존 두 사람 사이에 옮겨 저장하면 이전 초안에 **명단 순서가 바뀌었습니다**와 **새 순서로 다시 만들기**를 표시한다. 재생성을 취소하면 초안이 유지된다. 끝에 행만 추가한 비교 사례에는 일반 설정 변경 안내를 표시한다. |
| 4 · P2 | 앞선 달 안내와 직전 달 미확정 안내는 교대 조건이 달라 시작 차례 선택이 필요하면 그 사실을 표시한다. 가상 단일 대기열에서 모달의 권장 A, 사용자 선택 B의 저장·재로드·첫날 배정, 조건이 같을 때 모달 없이 저장된 C의 적용을 대조했다. |

`December20QaTests.cs`의 회귀 시험은 구현 전에 7건 실패·3건 통과였다. 실제 버튼에서 후속 파일 잠금이 읽기 단계에도 영향을 주는 사례를 추가해 수정 전에 1건 더 실패를 확인했다. 기존 `SelectedPolicyTests.cs`의 인원 변경 입력은 화면이 사용하는 명단 매핑 경로로 바꿨고 고정 기대값은 유지했다.

수정 후 새 회귀 시험 11건과 관련 시험을 포함한 집중 실행에서 80건이 통과했다. 원본과 제품·시험 파일 289개의 해시를 대조해 일치한 `artifacts/roster-order-qa-validation/`에서 `dotnet restore DutySetter.sln --locked-mode`, `dotnet build DutySetter.sln -c Release --no-restore -warnaserror`, `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`을 실행했다. Release 경고·오류 0건, 전체 793통과·0실패·0건너뜀이다. 구성별로 Domain 164, Engine 218, Storage 20, App UI 366, Output 25다. 시험 로그는 검증 폴더 아래 `artifacts/december20-qa/`에 있다.

`verify_architecture.py`, `verify_stable_hash_processes.py`, `verify_engine_processes.py`, `verify_banned_api.py`, `verify_pdf_redesign.py`와 기본·확장 PackageVerifier를 통과했다. PDF 72개와 페이지 PNG 77개를 검증했다. `verify_xlsx.py`에서 게시본의 엄격 모듈 격리는 기존 호스트 보안 DLL 때문에 종료 코드 1이었다. 호스트 모듈 허용 실행과 확장 사례의 독립 출력 검사는 각각 통과했다. 새 게시본 self-test 종료 코드 0, Dispatcher 최대 42.052ms, 취소 65.102ms다.

## Design UI v2 적용

- `UiV2Tokens.xaml`과 `SimpleDesign.xaml`에 맑은 고딕 타이포그래피, 배경·구획선·의미색, 간격·모서리·그림자와 버튼·입력·분할 선택을 정리했다. `UiGlyph`는 글리프별로 Segoe Fluent Icons를 먼저 확인하고 Segoe MDL2 Assets로 대체한다. 두 글꼴에 모두 없는 경우 버튼에는 읽을 수 있는 동작명을 표시한다.
- 명단·휴일 관리·근무 설정·근무표에 아이콘 탐색과 공용 버튼을 적용했다. 근무표에는 작업 그룹, 미확정/확정 배지, 설정 변경·이월 안내, 다음 차례, 빈 상태, 고정 표 머리와 근무 횟수 패널을 적용했다. 사용자 조작과 저장·배정·재생성 순서는 유지했다. 합계·토요일 색·메뉴·배지의 표시 단언은 UI v2 표현에 맞춰 갱신하고 기존 동작·시간 기준은 유지했다.
- 설정·시작 기준·다시 만들기 확인과 인쇄 미리보기에 공용 모달 표면을 적용했다. 입력 영역이 늘어나는 모달은 기존 상단 고정을 유지한다. 토스트는 기존 3초 자동 닫힘을 유지하며 닫기와 파일 열기를 지원한다. 인쇄 미리보기는 기존 PDF 바이트의 실제 래스터 페이지를 렌더링한다.

### 1280×820 비교

`artifacts/ui-v2-match/`의 나란히 비교한 PNG 11개는 왼쪽 Design HTML, 오른쪽 실제 WPF 클라이언트 영역이다. 명단, 휴일 관리, 근무 설정, 근무표, 목록, 빈 달, 지난달 미확정, 확정, 다시 만들기, 시작 기준, 인쇄 미리보기를 비교했다. 비교에서 알림의 두 줄과 다음 차례 카드의 표시 조건, 목록 교대 표식, 입력 화살표, 토스트와 저장 영역의 간격을 다시 맞췄다. 앱 캡처는 가상 자료를 사용한다. 예시의 이름과 배정, HTML 속 인쇄 그림과 앱의 실제 PDF는 각각 다를 수 있다. Windows 10 실기 및 125%·150% 배율의 시각 검증 범위는 별도로 남아 있다.

### 최종 검증과 실행

- `dotnet restore DutySetter.sln --locked-mode`와 `dotnet build DutySetter.sln -c Release --no-restore -warnaserror`를 검증 폴더와 작업 트리 양쪽에서 실행했다. Release 경고·오류 0건이다. `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **797통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 370, Output 25다. 결과는 `artifacts/ui-v2-validation/artifacts/ui-v2-match/`에 있다.
- F30 평가는 2.691ms, 칸 수정 표시 99.195ms, 미배정 표시 52.525ms였다. UI 시험의 Dispatcher 최대 간격은 32.711ms, 취소는 0.438ms였다. 기존 시간 기준을 유지했다.
- `verify_architecture.py`, `verify_stable_hash_processes.py`, `verify_engine_processes.py`, `verify_banned_api.py`, `verify_pdf_redesign.py`와 PackageVerifier 기본·확장 사례를 통과했다. PDF 72개와 페이지 PNG 77개를 검증했다. `verify_xlsx.py`의 출력 검사는 통과했고, 게시본 엄격 모듈 격리는 기존 호스트 보안 DLL로 실패해 호스트 모듈 허용 모드에서도 실행했다. 게시본 self-test 종료 코드 0, Dispatcher 최대 45.279ms, 취소 138.480ms다.
- 이전 앱이 닫힌 것을 확인하고 작업 트리에서 다시 빌드한 Release 앱을 실행해 창이 열린 것을 확인했다. 커밋과 푸시는 하지 않았다.

## 12월 20일 UI v2 사용자 피드백

- 선택 메뉴의 강조 막대와 둥근 테두리를 사이드바 안쪽에 배치했다. 1280×820 기본 배율, 1100×700에서 125%, 1440×900에서 150%를 WPF 렌더링 배율로 검사했다. 실제 모니터의 Windows 배율을 바꾸는 시험은 별도로 실행하지 않았다.
- 명단의 ‘퇴사자 숨기기’는 오늘보다 앞선 퇴사일만 적용한다. 화면 표시 상태는 별도 환경설정 파일에 저장한다. 숨긴 행을 가로질러 드래그하거나 Alt+화살표로 옮기지 못하게 하고, 현재 다음 차례와 공동 근무 상대 표시는 유지한다.
- 달력과 목록에서는 공동 자리의 이름을 한 줄씩 표시한다. 공간에 맞춰 11 DIP까지 줄이고, 더 긴 이름은 말줄임과 전체 이름 툴팁을 사용한다. 벽걸이·달력 PDF는 두 이름을 줄로 나누어 인쇄하고, 긴 이름은 축소하거나 줄바꿈한다. 미리보기는 해당 PDF를 렌더링한다.
- 가상 데이터 회귀 시험은 수정 전 8건 실패·2건 통과, 수정 후 10건 통과였다. 비교 PNG 10장과 모음은 ‘artifacts/ui-v2-match/feedback-1220/’에 있다.
- 이 단계의 잠금 복원과 Release 빌드가 통과했다. 전체 시험은 807통과·0실패·0건너뜀이었다. 아키텍처, 금지 API, 별도 프로세스 결정성, PDF 72개·PNG 77개, 기본·확장 PackageVerifier와 독립 XLSX 검사를 통과했다. 게시본 self-test의 Dispatcher 최대 간격은 43.416ms, 취소는 210.273ms였다. 엄격 모듈 격리는 호스트 보안 DLL로 실패했고 호스트 모듈 허용 진단을 통과했다.

## 12월 20일 UI v2 QA 보완

| 번호 | 반영 내용 |
| --- | --- |
| P2-1 | 초안이 없어도 저장 복구 오류와 재시도 버튼을 표시한다. 잠금 해제 후 재시도하면 처음 요청한 달을 다시 연다. 명단이나 교대가 없는 빈 달은 해당 메뉴로 연결한다. |
| P2-2 | 현재 교대 버튼을 다시 눌러도 시간·인원과 수정 상태를 유지한다. 다른 교대를 선택하면 새 버튼으로 포커스가 이동해 방향키를 계속 쓸 수 있다. |
| P2-3 | 복구 카드에서 저장한 차례와 이번 권장 시작을 각각 표시한다. 실제 생성은 시작 기준 모달에서 선택한 값을 사용한다. |
| P2-4 | 동명이인의 화면 이름에 ID를 드러내지 않는 구분 번호를 붙인다. 시작 기준, 담당자 선택, 근무 칸과 접근성 이름, 툴팁, 횟수 카드에서 같은 사람을 구분한다. |
| P2-5 | 달력·목록을 바꿔도 열린 담당자 편집과 선택을 유지한다. 저장이나 취소는 해당 근무 칸으로, 미리보기 닫기는 인쇄 버튼으로 포커스를 돌려준다. |
| P2-6 | 고대비 전환을 실행 중 반영한다. 드롭다운 선택은 시스템 강조색·강조 글자색과 체크 표시를 사용하며, 날짜 입력의 바깥 테두리에서 키보드 포커스를 표시한다. |
| P2-7 | 그달 수요나 배정에 쓰인 교대만 목록에 표시한다. 긴 약자는 폭을 확보하고, 많은 열은 가로로 이동할 수 있다. 근무 칸 접근성 이름은 날짜·교대·담당자를 읽는다. |
| P2-8 | 창 초기 크기를 해당 모니터 작업 영역에 맞춘다. 작은 창에서는 툴바를 두 줄로 배치하고 횟수 카드를 표 아래에서 스크롤해 볼 수 있다. 좁은 명단 표 안에서 필요한 때만 가로로 이동한다. |
| P2-9 | 날짜·시각·인원 입력이 저장을 막으면 첫 오류 칸으로 포커스를 옮긴다. 토스트를 닫아도 수정 안내는 입력을 바로잡을 때까지 남는다. |
| P3-10 | 아이콘 글꼴에 해당 글리프가 없을 때 날짜 선택·삭제 등 좁은 아이콘 자리에 한 글자 기호를 표시하고 전체 접근성 이름은 유지한다. |
| P3-11 | 휴일 종류와 인쇄 방향의 자동화 ID는 보이는 선택 그룹을 가리킨다. 첫 근무표 안내 ID도 보이는 안내에 붙였다. 휴일 선택, 인쇄 방향 전환, PDF 72조합을 실제 컨트롤 경로에서 검사한다. |
| P3-12 | 날짜 입력 힌트를 용도별로 표시한다. 지난달 미확정 배너의 본문은 시작 차례와 마지막 확정 월만 설명한다. |
| P3-13 | Esc는 먼저 자식 선택 목록을 닫는다. 다시 누르면 모달 또는 인쇄 미리보기를 닫는다. |

- 가상 자료를 쓴 QA 회귀 시험은 수정 전 18건 모두 실패했다. 수정 후에는 사용자 피드백 10건을 포함해 집중 시험 28건이 통과했다. 밝은·어두운 고대비는 고정 테스트 팔레트로 전환해 검사했다. 작은 창은 1092×576, 910×474 DIP에서 툴바·통계·명단 조작부에 접근했다. 사용 중인 Windows의 시스템 테마 및 실제 모니터 배율은 변경하지 않았다.

### 최종 검증

- `dotnet restore DutySetter.sln --locked-mode`를 작업 트리와 검증 사본에서 통과했다. 검증 사본에서 `dotnet build DutySetter.sln -c Release --no-restore -warnaserror`는 경고·오류 0건, `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **825통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 398, Output 25다. 시험 결과는 `artifacts/ui-v2-qa-validation/artifacts/ui-v2-qa/verified/`에 있다.
- 기존 기대값도 다시 검증했다. 경고 클릭은 날짜에 포커스를 두고 담당자 편집을 연다. 교대를 실제로 전환할 때의 기본값은 기존 고정값과 일치한다. F30 칸 수정 표시는 93.961ms, 미배정 표시는 53.160ms였다. UI 시험의 Dispatcher 최대 간격은 35.873ms, 취소는 55.379ms였다.
- 아키텍처, 금지 API, 별도 프로세스 해시·생성 결정성, 기본·확장 PackageVerifier 및 PDF 72개·페이지 PNG 77개를 검증했다. 게시본 self-test는 종료 코드 0, Dispatcher 최대 40.715ms, 취소 44.371ms였다. `verify_xlsx.py`의 기본·확장 독립 출력 검사는 통과했다. 게시본의 엄격 모듈 격리는 호스트 보안 DLL 때문에 종료 코드 1이었다. `--allow-host-modules` 진단을 통과했다.
- 검증 사본과 작업 트리의 소스·시험 파일 해시가 일치했다. 사용자가 열어 둔 앱이 닫히면 검증한 소스로 Release를 빌드하고 실행하도록 대기 중인 재실행 도우미를 확인했다.

## 12월 20일 UI v2 QA 재검토와 명단 표시 번호

| 항목 | 반영 내용 |
| --- | --- |
| P2-3 시작 차례 | 기존 초안을 유지한 채 변경된 근무 설정을 저장하고 근무표로 돌아오면, 현재 설정으로 시작 차례 검토를 갱신한다. 저장한 차례와 권장 시작은 다시 만들기 전에 함께 표시한다. |
| P2-5 편집 상태 | 같은 달 재생성이 저장되면 이전 칸의 편집기를 닫는다. 보기 전환, 재생성 거절·취소·실패에서는 열어 둔 편집과 선택을 유지한다. |
| P2-6 고대비 | 이미 열린 화면의 배경과 글자색이 함께 바뀐다. 메뉴 선택선에는 선택 배경과 대비되는 시스템 선택 글자색을 쓴다. 화면을 새로 열지 않고 모의 시스템 팔레트로 전환과 복귀를 확인했다. |
| P2-9 숨은 행 오류 | 저장을 막는 퇴사자 행을 임시로 펼치고 오류 칸에 포커스를 둔다. 숨김 설정과 다른 행의 입력을 유지하며 정상 저장 후 필터를 다시 적용한다. |
| 신규 P2 동명이인 상대 | 편집 중인 현재 이름을 기준으로 공동 근무 상대 선택과 저장 후 배지에 같은 식별 번호를 표시한다. 명단 순서 변경 뒤에도 같은 사람을 식별한다. |
| P3 PDF 줄 끝 기호 | 벽걸이·달력 PDF에서 공동 자리의 두 이름을 줄로 나눌 때 끝에 붙던 가운뎃점을 제거했다. 공동 자리는 세로선으로 이어 표시한다. 다른 자리 사이 쉼표와 이름 자체의 가운뎃점은 유지한다. |
| 추가 요청 명단 표시 번호 | 퇴사자 숨기기를 켜면 보이는 행에만 1부터 연속으로 표시한다. 끄면 원래 번호가 돌아온다. 저장 순서, 숨긴 행의 위치, 트랙 순번과 다음 차례는 유지한다. |

- 가상 자료로 작성한 재검토 집중 시험은 수정 전 13건 중 10건이 실패했다. 재생성 거절·취소·실패는 기존 기대대로 편집 상태를 유지했다. 추가 표시 번호 시험은 수정 전 1·2·4·5가 보여 실패했다. 실패 결과는 각각 `artifacts/ui-v2-recheck-validation/artifacts/uiv2-recheck/red/`와 `artifacts/retired-numbering-red/artifacts/retired-numbering/red/`에 있다.
- PDF 시험은 실제 출력의 글자와 세로선을 읽어 날짜·교대·담당자와 공동 자리를 판별한다. 벽걸이·달력 샘플의 두 이름, 세로선, 별도 자리의 쉼표와 이름에 포함된 기호를 확인했다. PDF와 미리보기 캡처는 `artifacts/ui-v2-match/feedback-1220/recheck/`에 있다.
- 추가 번호는 명단의 실제 인덱스와 별도로 표시하며, 오류 확인을 위해 임시로 펼친 퇴사자도 보이는 행의 번호에 포함한다. 전후 캡처는 `artifacts/ui-v2-match/feedback-1220/recheck/Workers-VisibleNumbers-Comparison.png`에 있다.
- 비증분 Release 빌드 후 추가 번호·QA 재검토·긴 이름 PDF·성능을 묶은 집중 시험 16건이 통과했다. F30 수정 표시 155.104ms, 미배정 표시 85.002ms, Dispatcher 최대 간격 125.078ms, 취소 73.619ms였다. 기존 시간 기준을 유지했다.

### 재검토 최종 검증

- `dotnet restore DutySetter.sln --locked-mode`와 `dotnet build DutySetter.sln -c Release --no-restore --no-incremental -warnaserror`가 통과했다. Release 경고·오류는 0건이다. `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **837통과·0실패·0건너뜀**이었다. Domain 164, Engine 218, Storage 20, App UI 410, Output 25다. 결과는 `artifacts/ui-v2-recheck-validation/artifacts/uiv2-recheck/verified/`에 보관했다.
- 전체 시험에서 F30 수정 표시는 128.171ms, 미배정 표시는 55.831ms였다. Dispatcher 최대 간격은 49.473ms, 취소는 93.153ms였다. 이전 전체 실행에서 늦어진 UI 경로는 근무 칸과 교대 배지에 동적 리소스를 직접 연결하고, 칸 수정 때 월 전체 교대 열을 다시 계산하지 않도록 정리했다. 시간 기준과 변경되지 않은 칸의 재사용 단언을 유지했다.
- `verify_architecture.py`, `verify_banned_api.py`, `verify_stable_hash_processes.py`, `verify_engine_processes.py`, `verify_pdf_redesign.py` 및 기본·확장 PackageVerifier가 통과했다. PDF 72개와 페이지 PNG 77개를 확인했다. 게시본 self-test는 종료 코드 0, Dispatcher 최대 간격 36.450ms, 취소 11.685ms였다. `verify_xlsx.py`의 기본·확장 출력 검사는 통과했다. 호스트 보안 DLL로 엄격 모듈 격리는 종료 코드 1이었고, 호스트 모듈 허용 진단은 통과했다.
- 작업 트리와 검증 사본의 소스·시험 파일 297개 해시가 일치했다. 작업 트리 잠금 복원도 통과했다. 기존 앱이 열려 있어, 창이 닫힌 뒤 검증한 소스로 Release를 빌드하고 실행하도록 재실행 도우미의 대기 상태를 확인했다.

## 12월 20일 UI v2 QA 재재검토

- **오류로 열린 퇴사자 행의 드롭** — 포인터는 화면에 나타난 모든 행의 실제 범위에서 대상을 찾는다. 오류를 고치도록 펼친 퇴사자 행은 위치 판정에 포함하지만 이동 경계는 그대로 적용한다. 목록의 실제 위아래 여백만 첫 행과 마지막 행에 연결한다. 회귀 시험은 WPF 레이아웃에서 C행 중앙 좌표를 구하고, D를 그 좌표에 드래그했을 때 표시선과 이동 효과가 생기지 않는지 검사한다. 수정 이벤트와 저장된 명단·트랙 순서·다음 차례도 확인한다.
- **숨긴 퇴사자의 51자 이름** — 명단 입력과 저장 검증이 한 줄 이름과 최대 글자 수 규칙을 공유한다. 길이 오류가 있는 행을 펼쳐 이름 칸에 오류를 표시하고 포커스를 둔다. 저장이 거절된 동안 설정 원본과 다른 입력을 보존한다. 여러 코드 단위로 구성된 글자를 포함해 화면상 50자로 고쳐 저장하면 기존 필터가 다시 적용된다.
- 가상 자료를 쓴 수정 전 회귀 시험 2건은 모두 실패했다. 결과는 `artifacts/ui-v2-recheck2-validation/artifacts/uiv2-recheck2/red/`에 있다.

### 기본 규칙 도움말과 인쇄 표시 이름

- 기본 규칙 카드의 부모 도구 설명을 제거했다. 야간 휴식, 전체 횟수, 휴일 횟수, 하루 근무 제한의 ? 아이콘 4개가 하나의 WPF Popup 동작을 쓴다. 최대 폭은 320 DIP이며 12×8 DIP 패딩과 줄바꿈을 유지한다. 아래쪽 공간이 부족하면 위쪽 후보를 사용한다. 명단과 휴일 관리에는 현재 별도 ? 아이콘이 없다.
- 수정 전 도움말 회귀 시험 5건이 모두 실패했다. 수정 후 각 아이콘의 팝업 하나, 문장 전체 높이, 화면 가장자리 위쪽 배치와 화면을 떠날 때 닫힘을 확인했다. 캡처 5장은 `artifacts/ui-v2-match/feedback-1220/tooltips/`에 있다.
- 어셈블리 제목·제품명과 실행 파일의 표시 메타데이터를 ‘근무표’로 설정했다. 기본 2026년 12월 인쇄 요청은 ‘2026년 12월 근무표’와 준비된 PDF의 페이지 수로 전달하는 것을 자동 시험에서 확인했다. Design의 ICO를 실행 파일과 창에 적용하고, 앱 안의 모달과 인쇄 미리보기 헤더에도 같은 리소스를 표시한다.
- Microsoft의 Windows 인쇄 경로는 HWND로 여는 대화상자와 미리보기·인쇄 페이지를 제공하는 문서 원본이 필요하다. WPF FixedDocument를 바로 연결하는 API가 문서화돼 있지 않아 WinUI 인쇄 어댑터 또는 네이티브 문서 원본의 구현과 설치본 검증이 필요하다. 배포본은 현재 앱 미리보기의 PDF 페이지를 인쇄 경로에서 사용하고 Windows 대화상자를 프린터 선택에 사용한다. 로컬 자동화에서 시스템 대화상자 자체를 포착하지 못했다.

### 통합 최종 검증

- 잠금 복원과 비증분 Release 빌드를 통과했다. 빌드 경고·오류는 0건이었다. 전체 시험은 **847통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 420, Output 25다. F30 수정 표시는 120.931ms, 미배정 표시는 170.897ms, Dispatcher 최대 간격은 54.184ms, 취소는 28.358ms였다. 결과는 `artifacts/ui-v2-recheck2-validation/artifacts/combined-feedback/verified/`에 있다.
- 아키텍처·금지 API·별도 프로세스 결정성, 기본·확장 PackageVerifier, PDF 72개·페이지 PNG 77개, XLSX 기본·확장 검사를 통과했다. 게시본 self-test의 종료 코드는 0이었다. 호스트 보안 DLL 때문에 엄격 모듈 격리는 종료 코드 1이었다. 호스트 모듈 허용 진단은 통과했다.
- 게시한 실행 파일의 표시 설명과 제품명이 ‘근무표’이며, 앱과 Design의 ICO가 일치하는 것을 확인했다. 작업 트리와 검증 사본의 소스·시험 파일 301개 해시가 일치했다. 사용 중이던 창이 닫힌 뒤 이 소스로 Release를 다시 빌드하고 실행했다.

## 숨긴 행 이동, 긴 이름 및 월별 차례

- 퇴사자 숨기기를 켜도 버튼과 Alt+↑/↓는 바로 옆에 보이는 행과 순서를 바꾼다. 드롭은 보이는 행 사이에서 가장 가까운 저장 위치를 선택한다. 다른 사람끼리의 상대 순서, 연속 표시 번호, 트랙의 다음 차례를 유지한다. 오류로 펼친 행도 드롭할 수 있다. 새 이동 정책이 위 QA 재재검토의 이전 경계 정책을 대체한다.
- 근무 설정 카드는 이름에 가변 폭을 배정한다. 길어서 축약된 이름은 키보드 포커스, 툴팁, 접근성 이름으로 확인할 수 있다. 수요를 변경하거나 날 종류를 묶을 때 기존 교대 ID와 50자 저장 이름을 보존한다. 빈 명단으로 묶음을 분리한 뒤 첫 근무자를 추가해도 각 큐에 별도 ID가 부여된다.
- 동명이인 번호는 명단 순서와 독립적인 ID 순서를 쓴다. 같은 초안의 달력 칸·통계·인쇄 미리보기, PDF와 엑셀에서 동일 번호를 확인했다.
- 첫 시작과 다음 차례 선택은 월초·월말을 포함한 재직 기간을 기준으로 한다. 월 중간에 입사하거나 퇴사하는 사람은 해당 날짜를 표시한다. 대상 월에 근무할 수 없는 포인터는 큐에서 다음 사람을 계산해 안내와 생성에 함께 적용한다. 자동으로 건너뛴 값만으로 설정 파일을 변경하지 않는다.
- 이어가기 모달과 상단 카드의 [변경]은 같은 선택기를 연다. 교대별 기본 차례, 직접 지정, 되돌리기와 지난달 빠진 차례의 이유를 보여 준다. 선택값은 이번 생성의 스냅샷에 적용되고, 확정 후 다음 달로 이어진다. 취소했을 때와 다음 달을 만들 때 기존 설정과 이전 확정본을 바이트 단위로 확인했다.

### 최종 검증

- 수정 전 명단 이동 8건, 긴 이름·동명이인 4건, 월별 차례 3건이 실패했다. 50자 이름으로 나눈 큐의 ID 충돌과 퇴사자의 공동 근무 짝을 기본 차례로 고르는 사례도 각각 실패를 확인한 뒤 수정했다. 수정 전 TRX는 `artifacts/visible-reorder-validation/artifacts/visible-reorder/red/`에 있다.
- 잠금 복원과 비증분 Release 빌드가 통과했다. 빌드 경고·오류는 0건이다. 전체 시험 **864통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 437, Output 25다. F30 수정 표시 101.319ms, 미배정 표시 59.284ms, Dispatcher 최대 간격 51.883ms, 취소 58.177ms였다. 전체 TRX는 `artifacts/visible-reorder-validation/artifacts/visible-reorder/final/`에 있다.
- 아키텍처·금지 API·별도 프로세스 해시 및 생성 결정성, 기본·확장 PackageVerifier, PDF 72개·페이지 PNG 77개, 게시본 self-test가 통과했다. 게시본 Dispatcher 최대 간격은 39.978ms, 취소는 19.881ms다. 엑셀 기본·확장 출력 검사와 호스트 모듈 허용 진단은 통과했다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll`로 종료 코드 1이었다.
- 작업 트리와 검증 사본의 소스·시험 304개 파일 해시를 대조했다. 작업 트리 잠금 복원 후 같은 소스로 최신 Release를 빌드했고 앱 창이 열린 것을 확인했다.

## 월별 근무 횟수와 UI v2 QA 4차

- **월별 근무 횟수** — 재직 기간과 대상 월이 겹치는 사람과 실제 배정이 있는 사람을 센다. 날짜 경계는 당일을 포함한다. 대상 월 밖 근무자의 마지막 배정을 지우거나 다시 넣으면 패널 행과 인원수가 즉시 바뀐다. 이름 옆에 월중 입·퇴사 날짜를 표시하고, PDF·엑셀 사람별 출력과 PDF 달력의 횟수 요약에도 같은 기준을 쓴다. 휴가만 있는 기록은 달력에 표시하고 횟수는 올리지 않는다.
- **QA 1 교대 후보** — 수요가 있는 날짜마다 재직 기간, 필수 휴가·인원 제한, 공동 자리의 두 사람을 확인한다. 첫 배정에 들어갈 수 없는 후보는 처음 가능한 날짜와 그 교대의 실제 첫 배정 기준을 안내한다. 대상자가 없는 교대에는 이름을 제시하지 않는다. 기존 복귀 우선 순번의 휴가 누락 기록은 순번 전개에서 유지한다.
- **QA 2 자동 조정** — 가능하면 선택한 첫 배정을 탐색과 후속 조정에서 지킨다. 여러 선택이 서로 맞지 않으면 가능한 선택을 우선 시도하고 바뀐 실제 시작자를 안내한다. 확정 후 다음 차례는 자동 배치가 완료된 실제 근무에서 구한다.
- **QA 3 일회성 변경** — 초안과 교대 조건이 바뀐 상태에서 상단 [변경]을 열어도 이어가기 선택기를 사용한다. 되돌리기가 가능하며 덮어쓰기를 취소한 뒤 설정·초안·이전 확정 파일의 바이트가 일치했다.
- **QA 4 초안과 기본 차례** — 카드에 이번 초안의 첫 담당자와 다시 만들 때의 기본 차례를 따로 표시한다.
- **QA 5 긴 공유 교대 이름** — 묶음을 분리한 뒤 한 교대의 시간을 바꾸면 그 교대에 유효한 별도 이름·ID를 할당한다. 나머지 교대의 50자 원래 이름과 시간, 수정한 큐의 ID와 날짜 예외 수요를 보존한다.
- 수정 전 월별 집계 시험 4건과 QA 4차 시험 5건의 실패를 재현했다. 이후 두 성능 회귀에서 395.400ms(편집 표시), 264.662ms(Dispatcher)가 관측됐다. 저장본이 같은 경우 달력 컨트롤을 재사용하고, 접힌 경고의 컨트롤은 펼칠 때 만든다. 날짜별 셀 비교는 날짜 인덱스를 한 번 작성해 처리한다. 기존 시간 한계와 변경하지 않은 칸의 재사용 단언을 유지했다.

### 최종 검증

- 집중 회귀 42건 통과. `dotnet restore DutySetter.sln --locked-mode`와 `dotnet build DutySetter.sln -c Release --no-restore --no-incremental -warnaserror` 통과, Release 경고·오류 0건. 전체 `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **875통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 448, Output 25다.
- 전체 시험에서 F30 수정 표시 149.435ms, 미배정 표시 69.619ms, Dispatcher 최대 간격 37.145ms, 취소 64.145ms였다. TRX는 `artifacts/monthly-roster-validation/artifacts/monthly-roster/`에 있다.
- 아키텍처, 금지 API, 별도 프로세스 해시·엔진 결정성, 기본·확장 PackageVerifier, PDF 72개·페이지 PNG 77개 및 게시본 self-test가 통과했다. 게시본 Dispatcher 최대 간격은 37.404ms, 취소는 43.303ms다. 확장 XLSX·사람별 PDF는 기존 이름과 날짜별 담당자 정답에 더해 입사일 표기도 고정값으로 확인했다. 엄격 격리는 호스트의 `TENXWGuard64_148.dll` 때문에 종료 코드 1이었으며, 호스트 모듈 허용 진단과 기본·확장 출력 검사는 통과했다.
- 검증 사본과 작업 트리의 소스·시험 파일 306개 해시가 일치했다. 작업 트리 잠금 복원 후 같은 소스로 최신 Release를 빌드하고 앱 창이 열린 것을 확인했다.

## UI v2 QA 5차

- **P2-1 휴가 복귀 우선** — 월별 미리보기는 당일 배정 가능한 사람을 보여 주고, 생성은 원래 순번에서 출발해 자격 있는 휴가자의 보류를 기록한다. 필수 가능자 목록이 없거나, 전원을 포함하거나, 일부만 포함해도 해당 교대에 자격이 있는 사람의 휴가 보류는 동일하다. 자격에서 제외된 사람은 배정하거나 새 보류에 넣지 않는다. 가상 A의 보류·이행 기록과 월말 확정 후 1월 첫 평일 A, 그다음 일반 차례 C를 확인했다.
- **P2-2 권장 시작** — 수요가 있어도 가능자가 없는 날을 건너뛰어 해당 교대의 첫 배정 가능일에서 권장값을 고른다. 월 전체에 후보가 없으면 카드와 두 선택기에 시작자 이름을 표시하지 않는다. 과거 초안의 실제 담당자는 그대로 표시한다.
- **P2-3 다시 만들기 기본값** — 조건 변경 뒤 카드, [변경], [새 설정으로 다시 만들기]가 같은 월별 권장값을 사용한다. 기존 초안의 시작 C와 설정에 저장한 C를 보존하면서, 두 선택기의 기본값과 카드에 A가 표시되는 것을 확인했다.
- 가상 자료로 만든 수정 전 시험 11건 중 9건이 실패했다. 수정 전후 결과는 `artifacts/qa5-validation/artifacts/qa5/`에 있다.
- 잠금 복원 및 비증분 Release 빌드 통과, 경고·오류 0건. 집중 시험 76건 통과. 전체 `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **886통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 459, Output 25다. 수정 표시 106.500ms, 미배정 표시 71.192ms, Dispatcher 최대 간격 31.017ms, 취소 4.693ms였다.
- 아키텍처, 금지 API, 별도 프로세스 결정성, 기본·확장 PackageVerifier, PDF 72개·페이지 PNG 77개, 기본·확장 엑셀/PDF 검사와 게시본 self-test가 통과했다. 게시본 Dispatcher 최대 간격은 41.280ms, 취소 37.935ms다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었다. 호스트 모듈 허용 진단은 통과했다.
- 작업 트리 잠금 복원을 통과했고, 검증 사본과 소스·시험 파일 307개 해시가 일치했다. 기존 앱 창이 닫힌 뒤 검증한 소스로 최신 Release를 빌드하고 실행하도록 재실행 대기를 확인했다.

## UI v2 QA 6차

- 조건 변경 카드에서 설정에 저장한 C와, C의 퇴사로 순서상 이어지는 D, 이번 권장 시작 A를 각각 표시한다. 건너뛴 사유를 카드 갱신 기준에 포함했다. [변경]과 [새 설정으로 다시 만들기] 선택기에도 같은 사유를 표시하며, 후보 목록에는 C를 넣지 않는다. 두 선택기에서 기본값 A와 취소 시 설정·초안 파일 보존을 확인했다.
- 수정 전 카드와 두 선택기 회귀 시험 3건이 모두 실패했다. 수정 후 관련 시험 58건이 통과했다. 수정 전후 TRX는 `artifacts/qa6-validation/artifacts/qa6/`에 있다.
- 잠금 복원과 비증분 Release 빌드가 통과했다. 경고·오류 0건, 전체 시험 **889통과·0실패·0건너뜀**이다. F30 수정 표시 114.343ms, 미배정 표시 65.920ms, Dispatcher 최대 간격 29.951ms, 취소 1.645ms였다.
- 아키텍처, 금지 API, 두 별도 프로세스 결정성, 기본·확장 PackageVerifier, PDF 72개·페이지 PNG 77개, 게시본 self-test와 엑셀 출력 검사를 통과했다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었다. 호스트 모듈 허용 진단은 통과했다.
- 소스·시험 308개 파일의 해시가 검증 사본과 일치했다. 기존 앱 창을 닫으면 자동 재실행하는 대기 작업의 검증 목록을 QA 6차 소스로 갱신했다.

## UI v2.1

- 공용 리소스에서 사이드바, 버튼, 분할 선택, 입력과 드롭다운, 카드, 표와 상태 배지를 색면 중심으로 바꿨다. 명단은 행 호버·선택·드래그 상태를 면으로 표시한다. 고대비에서는 시스템 색과 테두리가 나타난다.
- 달력의 격자, 칸 배치, 주말과 휴일의 배경색을 유지했다. 선택한 날짜와 자리에 연한 파란 면을 표시하고 호버는 더 옅게 처리한다. 포커스 링은 WPF 키보드 포커스 표시를 사용한다.
- 버튼 누름은 0.97배로 110ms, 복귀는 150ms다. 팝업 진입은 종류별로 140–190ms, 모달은 진입 240ms와 퇴장 200ms를 적용했다. 시스템 애니메이션 감소 설정과 고대비에서는 전환을 즉시 처리한다. 시안의 WPF 대체 방식에 따라 모달 배경에는 블러 대신 단일 딤을 적용했다. 제목은 WPF 기본 자간을 사용하고 숫자는 고정폭 정렬을 지정했다.
- 휴일 관리는 제목, 날짜 추가, 하단 안내·저장을 고정하고 목록만 스크롤한다. 좁은 창에서는 날짜 추가 버튼 줄이 아래로 내려간다. 명단은 열을 줄여 표 안의 세로 스크롤만 쓰고, 근무 설정은 좁은 창에서 카드를 세로로 배치해 바깥 세로 스크롤 하나로 접근한다.
- 스크롤 회귀 시험은 800×420, 1280×820, 1100×700의 125% 배율을 확인한다. 추가 달력 시험은 선택 면, 기존 격자, 토요일·일요일의 색 복원을 고정값과 대조한다. 고대비 날짜 포커스는 기존의 밝은·어두운 팔레트 시험을 유지했다.
- `artifacts/ui-v2.1-match/`에 가상 자료로 렌더한 1280×820 비교 PNG 6장과 달력 선택 및 인쇄 미리보기 캡처 2장을 저장했다. 휴일 목록만 스크롤하는 배치와 달력 격자를 유지한 차이를 시안과 나란히 확인했다.
- `dotnet restore DutySetter.sln --locked-mode`와 `dotnet build DutySetter.sln -c Release --no-restore --no-incremental -warnaserror`가 통과했다. Release 경고·오류 0건이다. `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **893통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 466, Output 25건이다. TRX는 `artifacts/ui-v21-validation/artifacts/ui-v21/final-green/`에 있다.
- 아키텍처, 금지 API, 별도 프로세스 해시·엔진 결정성, 게시본 self-test, 기본·확장 PackageVerifier, PDF 72개와 페이지 PNG 77개, XLSX 출력 검사를 통과했다. 게시본 Dispatcher 최대 간격은 38.976ms, 취소는 77.628ms였다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었다. 호스트 모듈을 허용한 진단은 통과했다.
- 작업 트리와 검증 사본의 소스·시험 파일 310개 해시가 일치했다. 기존 앱을 닫으면 최신 Release를 빌드하고 실행하도록 재실행 대기를 확인했다.

### 공용 스크롤바

- 스크롤 가능한 축에 16 DIP 공간을 예약한다. 콘텐츠와 스크롤바 사이 8 DIP를 비우고, 막대는 평상시 5 DIP, 막대 위에 마우스를 올리면 8 DIP로 표시한다. 스크롤 영역을 가리키거나 스크롤하면 150ms에 걸쳐 선명해진다. 평상시에는 옅게 표시하고, 스크롤할 내용이 없으면 막대를 숨긴 채 공간을 유지한다.
- 명단·휴일·근무표와 근무 횟수·모달·드롭다운이 같은 스타일을 사용한다. 고대비에서는 Windows 기본 스크롤바를 사용하고, 시스템 애니메이션 감소 설정에서는 밝기가 즉시 바뀐다. 인쇄 미리보기의 쪽 맞춤은 예약 공간을 뺀 뷰포트를 기준으로 계산한다.
- 회귀 시험에서 명단 100%와 휴일 관리 125% 배율에서 마지막 삭제 버튼과 막대 사이 최소 8px, 내용이 늘거나 줄어도 뷰포트 폭 유지, 키보드·휠·손잡이 드래그 스크롤, 고대비 전환을 확인했다.
- 잠금 복원과 비증분 Release 빌드가 통과했다. 경고·오류 0건, 집중 시험 66건, 전체 시험 **897통과·0실패·0건너뜀**이다. TRX는 `artifacts/scroll-chrome-validation/artifacts/scroll-chrome/final/`에 있다. 기존 1280×820 비교 및 확인 PNG 8장도 갱신했다.
- 아키텍처, 금지 API, 별도 프로세스 결정성, 게시본 self-test, 기본·확장 PDF와 XLSX 검사가 통과했다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었다. 호스트 모듈 허용 진단은 통과했다. 검증 사본과 소스·시험 파일 313개의 해시가 일치했고 최신 Release 재실행 대기를 갱신했다.

### UI v2.1 QA와 거터 피드백

- **P1-1** — 다른 날짜나 칸을 선택하면 기존 편집을 닫는다. 저장과 빈칸 처리는 현재 편집기, 칸, 초안이 일치할 때만 실행한다. 마우스와 Space 각각으로 6일에 이동한 뒤 이전 5일 편집기의 두 명령을 요청했다. 재로드한 5일·6일의 담당자와 원본 파일 바이트가 유지됐다. 같은 날 다른 교대를 선택하는 경우에도 새 교대만 수정할 수 있다.
- **P2-1** — 선택 칸에 붙는 편집 팝오버를 횟수 패널과 분리했다. 1280×820 일반 창에서 편집 중 횟수 네 행의 공간을 확인했다. 작은 창에서는 횟수 패널을 아래로 배치할 수 있도록 했다. 1100×700, 1080×620, 880×560, 800×420 일반 창에서도 횟수 목록과 편집 취소에 접근할 수 있다.
- **P2-2** — 최소 높이에서 휴일 화면의 제목·추가 카드·표 머리글 여백을 줄였다. 800×420 일반 창에서 첫 추가 휴일을 체크 해제하고 끝까지 스크롤해 마지막 추가 휴일을 삭제한 뒤 저장 값을 확인했다.
- **P2-3** — 고대비에서는 강조 날짜의 담당자와 날짜가 모두 강조 면의 시스템 전경색을 사용한다. 교대 배지와 미배정 칸은 각각 자기 배경에 맞춘 색을 유지한다. 밝은·어두운 팔레트에서 선택한 교대와 같은 날의 다른 교대 이름까지 확인했다.
- **P3** — 도움말의 키보드 전용 포커스 링과 명단 드래그의 `이동 중`, `앞에 놓기`, `뒤에 놓기`를 추가했다. 다음 차례 카드 요약은 기존 안내와 이유 표시를 재구성해야 하고, 모션 조정은 팝업 대기·키보드 전환을 함께 검증해야 하므로 보류했다.
- **거터** — 명단·휴일 표 머리글의 회색 면을 둥근 모서리까지 채웠다. 본문 거터는 카드의 흰 면을 사용한다. 막대와 내용 사이 8 DIP는 유지하고 카드 가장자리와 4 DIP를 더 띄웠다. 스크롤 유무에 관계없이 오른쪽 픽셀의 색과 모서리를 대조했다. 명단 두 상태, 휴일, 횟수 패널, 모달, 드롭다운의 캡처 6장을 `artifacts/ui-v2.1-match/gutter/`에 저장했다.
- 잠금 복원과 비증분 Release 빌드가 통과했다. 경고·오류 0건, 전체 시험 **916통과·0실패·0건너뜀**이다. TRX는 `artifacts/uiv21-qa-validation/artifacts/uiv21-qa/final/`에 있다.
- 아키텍처, 금지 API, 별도 프로세스 결정성, 기본·확장 PackageVerifier, 게시본 self-test, PDF 72개와 페이지 PNG 77개, XLSX 출력 검사가 통과했다. 엄격 모듈 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었다. 호스트 모듈을 허용한 진단은 통과했다. 소스·시험 파일 315개의 검증 사본 해시를 확인했고 최신 Release 재실행 대기를 갱신했다.
