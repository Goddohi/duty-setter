# 간단 UI 결과 — 2026-12-15 ~ 2026-12-16

> 이 문서는 작업별 누적 기록이다. 현재 동작·최종 검증은 마지막 「커밋 전 개인정보 검사」 절을 따른다. 초기 절의 DatePicker/같이·따로 UI, 엔진·모델 무변경 및 기존 같이 관계를 같은 날로 표시한다는 설명은 후속 요청으로 대체됐다. 현재 간단 화면의 같이는 모두 한 자리이며, 선택적 속성을 추가하되 schemaVersion 1·기존 파일 읽기 호환을 유지한다.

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

### 실제 자료 재현과 개인정보

`%LOCALAPPDATA%/DutySetter/configuration.json`과 기존 2026-12 초안을 메모리로만 읽었다. 실제 이름·식별자·날짜별 개인 배정은 저장소/시험/결과 문서에 복사하지 않았다. 진단 코드는 ignored `artifacts/private-diagnosis/`에 있으며 집계만 출력한다. 설정 파일의 전후 바이트 비교는 **sourceUnchanged=true**다. 기존 초안도 읽기만 했으며 자동 교체하지 않았다.

실제 자료는7명, 평일·토요일 당직1자리, 휴일 없음, 엄격 모드, 기존 같이1쌍의 **SharedSlot=false**였다. 기존 초안에는 **미배정6 / 수동 칸1 / 관계 위반1**이 있었고, 수동 칸은 짝의 한 사람만 배정돼 있었다(두 사람 실적1/0). 수정 전 동일 설정의 새 생성은 **미배정7 / 두 사람0/0**이었다. 기존 같이를 개인 차례로 전개한 뒤 엄격 정책이 관계 위반을 지우기 때문에7칸이 비었고, 저장 초안의 수동1칸이 그중 하나를 채워6칸이 된 원인이다.

수정 후 원본 설정을 변경하지 않고 같은 입력을 간단 생성 경로에 넣으면 **OK / 미배정0 / 위반0 / 두 사람 각5회**다. 설정 저장 시 같이 관계를 SharedSlot=true·필수로 올리고, 저장 전 생성에서도 같은 의미로 처리한다. 화면에 보이는 모든 같이 관계는 한 자리다. 기존 Separate 관계는 그대로 보존하며 화면에서만 숨긴다. 과거 확정 스냅숏을 바꾸지 않는다. 이전 방식의 초안에는 안내를 표시한다. **실제 기존 초안은 보존했으므로 사용자가 ‘다시 만들기’ 전체 교체를 확인해야 새 배정이 적용된다.**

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

검사는 사용자명/PC명, 일반 Windows 사용자 프로필 경로, DESKTOP 형태 PC명, 이메일 패턴과 실제 설정 내 명단7명의 이름/ID7개를 대조했다. 실제 설정은 메모리로만 읽었고 값이나 실제 명단을 저장소/시험/보고서에 복사하지 않았다. Unicode 이스케이프도 해석해 검사했고 원본 설정 전문의 포함 여부도 확인했다. 재검사 결과 **개인 경로0 / 사용자명0 / PC명0 / 이메일0 / 실제 명단 이름0 / 실제 명단 ID0 / 실제 설정 전문0**이다. 소스·시험·설치 파일에서 실제 값 대체가 필요한 항목은 없었다.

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
