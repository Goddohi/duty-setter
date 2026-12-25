# Step 6 — 출력과 설치본 완성

2026-12-14, WPF worktree/브랜치. 시작 기준 `a9b5d8d` / `16648f3`. 계획은 develop의 `docs/plans/duty-setter-plan.md` Step 6·§6·§7.2·§7.3, 기대값은 QA worktree의 `docs/qa/customization-matrix.md`를 사용했다. 디자인 기준은 Design `d76ab6f`의 11-output-calendar / 12-output-person-table이다. 계획·QA 원문의 기대값을 변경하지 않았다. 커밋·푸시는 하지 않았다.

## 변경 파일과 동작

| 파일 | 변경 |
|---|---|
| `src/DutySetter.Output/OutputModel.cs` | 확정/초안 스냅숏에서 출력 자료 구성, 제목 검증·기본값, 월별 색상, 짧은 표시/범례, 미배정/휴가/휴무 표시 |
| `src/DutySetter.Output/Layout/{PageLayouter,TextFitter}.cs` | PDFsharp 측정과 1% 폭 여유, 기준선 좌표 공유, 9→7pt, A4/A3·가로/세로, 주/사람 행 단위 분할과 반복 머리글, 프린터 최소 여백 |
| `src/DutySetter.Output/Pdf/{PdfRenderer,MalgunFontResolver}.cs` | 실제 다쪽 PDF, 맑은 고딕 내장·누락 안내, 색상/사각형/기준선 그리기 |
| `src/DutySetter.Output/{XlsxRenderer,FixedDocumentRenderer}.cs` | 두 Excel 시트, 주별 가변 행·60행 초과 주 단위 나누기, 사람별 복수근무 중립색; 동일 프리미티브의 WPF/XPS 출력 |
| `src/DutySetter.App/Views/OutputPage.xaml[.cs]` | 실제 미리보기, 제목·유형별 색상·용지·방향·형태, PDF/XLSX/XPS 저장, 인쇄 대화상자와 미리보기 인쇄 명령 연결 |
| `src/DutySetter.App/{MainWindow.xaml.cs,Views/RosterPage.xaml.cs,ViewModels/RosterViewModel.cs}` | 출력 이동, 미반영 입력 확인, 해당 월 Output 옵션만 저장. 확정 칸·스냅숏·보관 위반 보존 |
| `src/DutySetter.App/{App.xaml.cs,SelfTest/PackagedSelfTest.cs,SelfTest/OutputSelfTest.cs}` | 설치본 실제 F-OWN 생성→12-02 수동 수정→확정→현재 설정 변경→두 형태 출력; 시험 데이터를 사용자 설정과 분리 |
| `src/DutySetter.Output/SamplePage.cs` | 제거 |
| `tests/DutySetter.Output.Tests/` | 새 프로젝트, 출력 시험 17건, 잠금 파일 포함 |
| `tests/DutySetter.App.UiTests/OutputFlowTests.cs` | 실제 WPF 컨트롤·저장·내보내기·공유 인쇄 명령 시험 5건 |
| `tests/DutySetter.PackageVerifier/Program.cs`, `tests/tools/verify_xlsx.py` | 다쪽 PDF/XPS 모든 visible 문자·기준선 및 고정 F-OWN 기대값, 독립 openpyxl/pypdf 검사·PDF 렌더 |
| `DutySetter.sln`, `tests/tools/verify_architecture.py` | 출력 시험 등록·시험 프로젝트 참조 허용 목록 추가 |
| `installer/duty-setter.iss`, `tests/tools/collect_notices.py`, `README.md` | 제품 설치명/버전, 기존 AppId 호환·구 바로가기 정리, 실제 게시 런타임 라이선스 수집, 사용·설치·제한 문서 |

Domain 저장 형태와 schemaVersion 1, 라이브러리 고정 버전, `global.json`은 변경하지 않았다. SDK **10.0.101**만 사용했고 추가 SDK를 내려받지 않았다. PdfPig/openpyxl/FlaUI 등 개발 도구는 설치본에 넣지 않았다.

## 자동 시험과 충족 ID

| 기준 | 검증과 결과 |
|---|---|
| AC14 / T33 | 달력·사람×날짜, 제목/빈 제목 기본값/100자/줄바꿈 거부, 월별 색상·A4/A3·방향, 초안/확정 옵션 저장 및 재로드 통과 |
| AC15 | 실제 내보내기 버튼으로 두 형태 각각 PDF/XLSX/XPS 생성. 인쇄 버튼과 DocumentViewer 인쇄가 같은 앱 명령을 호출하는 시험 통과. 물리 인쇄는 아래 게이트와 별개 |
| AC16 / T34 | 30명×10자 사람별 표 A4 가로 1쪽, 2026-08 6주×6명 달력 1쪽, F-30 짧은 이름 달력 ≤2쪽, 24명 밀집 달력 주 단위 분할 통과. 모든 프리미티브/실제 PDF 경계 검사와 7pt 하한 통과 |
| T52 출력 일치 / T29 관련 스냅숏 | F-OWN 확정 26칸·12-25 배정 없음·12-02 이서연 수동 수정 고정값. 확정 후 현재 이름/색상을 변경해도 당시 이름·칸·보관 위반 유지. PDF/XPS 및 Excel의 고정 날짜별 이름/유형/색상·실제 빈 칸을 독립 검사 |

시험은 기대값을 생성 엔진 결과에서 계산하지 않는다. F-OWN 날짜별 담당자는 `verify_xlsx.py`의 명시한 사전과 대조한다. PackageVerifier는 공유 배치와 PDF/XPS 좌표를 대조하는 검사에 더해 별도의 F-OWN 고정 칸·이름 검사도 수행한다. XPS가 공백을 UnicodeString 대신 glyph advance로 저장하는 경우가 있어 문자열 대조에서 공백만 정규화하고, 모든 표시 문자와 시작점/기준선 ±1pt는 유지한다.

8개 용지/방향/형태 조합의 실제 PDF/XPS 총 12쪽 검사 통과. 30명·10자·하루18칸 밀집 자료의 쪽 수는 달력 A3가로 1 / A3세로 1 / A4가로 3 / A4세로 2, 사람별 A3가로 1 / A3세로 1 / A4가로 1 / A4세로 2다. 긴 이름 밀집 달력 3쪽과 짧은 이름 F-30 ≤2쪽 시험은 서로 다른 자료다. PNG 전체를 렌더하고 contact-sheet로 반복 머리글·잘림·분할을 확인했다.

### 실행 명령

저장소 루트에서 실행했다.

~~~powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step6/full-first
dotnet test DutySetter.sln -c Release --no-build --logger trx --results-directory artifacts/step6/full-final
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/step6/full-serial
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
git diff --check
dotnet publish src/DutySetter.App -c Release --no-restore -o publish/win-x64
python tests/tools/collect_notices.py
& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /Q installer/duty-setter.iss
~~~

- locked restore 통과, Release 빌드 **경고 0 / 오류 0**. 아키텍처/금지 API/별도 프로세스 해시·엔진 결정성 검사 통과. diff 공백 오류 없음(Git LF→CRLF 안내는 빌드 경고가 아니다).
- 첫 전체 실행: **512 통과 / 0 실패 / 0 건너뜀**. Domain 164, Engine 212, Storage 20, App.UiTests 99, Output 17.
- 화면 확인·여러 프로세스 부하와 겹친 `full-final` 재실행은 **511 통과 / 1 실패 / 0 건너뜀**이었다. 기존 Domain F30 평가 성능 시험이 **100.936ms**로 `<50ms` 기준을 넘었다. 기준과 엔진 코드를 변경하지 않았다. 직렬 전체 재실행 결과는 아래 최종 확인에 기록한다.
- UI 시험은 STA 실제 WPF 컨트롤 경로다. 외부 FlaUI 전체 자동화 시험으로 표현하지 않는다. 기존 규모 G1/G2 미달 및 20시드 전체 미측정은 Step 3 제한을 유지한다. 커버리지는 이번 작업에서 재수집하지 않았다.

### 설치본 출력 검사

~~~powershell
$installed = "$env:LOCALAPPDATA/Programs/근무표"
$out = Join-Path (Get-Location) 'artifacts/step6/재설치본-한글'
$p = Start-Process "$installed/DutySetter.App.exe" -ArgumentList "--self-test --output `"$out`"" -WindowStyle Hidden -Wait -PassThru
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- $out
.venv/Scripts/python tests/tools/verify_xlsx.py $out $installed
.venv/Scripts/python tests/tools/verify_xlsx.py $out $installed --allow-host-modules
~~~

self-test 종료 0, 두 형태 PDF/XPS 1쪽씩·한글·날짜·유형·모든 기준선 ±1pt 통과. 독립 Excel 파싱/내장 PDF 글꼴·색상 통과. 실제 30명 생성 probe 496칸, UI→worker→UI 왕복 확인, 재설치본 **Dispatcher 최대 40.0913ms / 취소 43.9113ms**. 첫 업그레이드 설치본은 42.3033ms / 55.9003ms였다.

Step 1 산출물 이름 `한글-근무표.pdf`, `한글-근무표.xlsx`, `한글-미리보기.xps`, `wpf-preview.png`, `page.json`, `observations.json` 유지. 사람별 PDF/XLSX/XPS·page JSON과 output-model/confirmed JSON을 추가했다. 증거는 `artifacts/step6/{scenario,output-cases,설치본-한글,재설치본-한글}/`에 있고 Git에서는 제외된다.

## §7.2·§7.3 게이트 결과와 제한

| 게이트 | 실제 결과 |
|---|---|
| PDF/XPS/Excel 자동 검사 | PASS. PdfPig·XPS XML·openpyxl·pypdf의 독립 검사. 맑은 고딕 내장/대체문자 0/쪽 영역/문자·좌표·색상 확인 |
| GATE-PDF-VIEW | PASS. 설치본의 두 PDF를 pypdfium2 PNG 및 Microsoft Edge PDF 뷰어에서 직접 확인. F-OWN 각각 1쪽, 한글·범례·음영·색상 정상 |
| GATE-DPI | 현재 호스트 배율에서 실제 설치 앱의 달력 및 출력 두 형태를 확인. 1280×800 기본 창에서 주간 칸·선택 컨트롤은 표시되고 내용 아래쪽은 세로 스크롤로 접근한다. 다른 배율/모니터 조합은 미시험 |
| GATE-PRINT | **미수행**. 선택 프린터 ticket/capabilities 기반 최소 10mm 배치와 공유 명령은 구현/자동 시험. 실제 Samsung 시험 인쇄는 계획 §1.2 사용 허락 미확정. 인쇄 작업은 보내지 않았다 |
| GATE-EXCEL | **미수행**. 호스트에 실제 Excel 없음. 지정 PC에서 두 시트의 실제 인쇄 미리보기 확인 필요. openpyxl 통과를 이 게이트 통과로 바꾸지 않는다 |
| 게시·설치 | PASS. 자체 포함 win-x64 및 Inno 생성, 현재 계정 관리자 승격 없이 설치/시작 메뉴/실행 확인. AppId는 Step 1과 동일 |
| 크기 | 게시 파일 448개 **159,724,083 bytes**, 새 설치 폴더 450개 **164,249,318 bytes**(uninstaller 포함), 설치 exe **49,371,792 bytes**. 기존 Step 1 경로의 업그레이드 직후는 450개 164,517,167 bytes였다. Step 1 크기 추정을 임의로 맞추지 않았다 |
| 런타임 최신 패치 | **미충족**. 실제 게시/실행 런타임 **10.0.1**. 2026-12-14 Microsoft [공식 릴리스 메타데이터](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json)의 최신 10.0.x는 **10.0.16**(2026-12-08). SDK 유지·추가 다운로드 금지 요청에 따라 10.0.101을 유지했다. 최신 런타임을 포함한 재게시가 별도 필요 |
| 자체 포함·GATE-MODULE | 관리 어셈블리/.NET은 설치 폴더 안 PASS. **엄격 네이티브 격리 FAIL(종료 1)**: `C:/Program Files/RaonSecure/NxWeb/TENXWGuard64_148.dll`. `--allow-host-modules` 종료 0은 진단 결과일 뿐 격리 합격이 아니다. 보안 프로그램 변경 없음 |
| 한글 경로·기능 스모크 | PASS. 한글 사용자명/설치 경로/출력 경로에서 실제 설정→생성→수정→확정→미리보기/PDF/XLSX/XPS. 물리 인쇄는 위 제한 |
| 데이터·재설치·제거 | 업그레이드/덮어쓰기 재설치/제거/재설치 종료 0. 독립 시험 자료 루트의 **13파일 전체 해시 동일**, 재로드·출력 성공. 기본 사용자 데이터 루트는 시험 전 비어 있었으므로 그 위치의 기존 데이터 유지 실측은 주장하지 않는다. 제거 후 앱 시작 메뉴 바로가기 **0개**. 새 설치 후 한글 바로가기 등록 |
| 설치 경로 | 기존 업그레이드는 `Programs/근무표-Step1` 및 기존 그룹 재사용. 제거 후 새 설치는 `Programs/근무표`, 시작 메뉴 `근무표/근무표.lnk` |
| GATE-CLEAN | **미수행**. 현재 한글 사용자 계정만 사용. 타인 배포 전 새 계정/SDK 없는 깨끗한 PC 필요 |
| 오프라인 | **미수행**. 네트워크 어댑터를 끈 상태의 스모크는 수행하지 않았다. 앱 네트워크 호출 미사용을 이 게이트의 실측으로 대신하지 않는다 |
| 미서명/SmartScreen | 미서명, 로컬 생성 installer의 조용한 설치에서는 차단 관측 없음. 인터넷 출처 표시가 있는 다운로드 파일의 SmartScreen 경고 경로는 미시험. 진행 방법/해시 확인을 README에 문서화 |

설치 exe SHA256: `7FD732E2FE921EFBF9945CCF2C1446A4924CEABCB3ED59A612E90B771F088DDA`.

초기 글꼴 누락 시험은 PDF 외 경로가 함께 차단되는 결함을 구분하지 못했다. 형식별 보강 결과는 아래 ‘QA 결함 수정’ 절을 따른다. 대체 글꼴 물리 인쇄, 실제 Excel 재계산/인쇄, 호스트 보안 DLL 없는 환경은 자동 산출물 검사로 보장하지 않는다. PRINT/EXCEL 미통과 상태를 출시 완료로 표현하지 않는다.

## 최종 확인

최종 `full-serial` 전체 시험은 **512 통과 / 0 실패 / 0 건너뜀**, 종료 0이다(Domain 164 / Engine 212 / Storage 20 / App.UiTests 99 / Output 17). F30 평가는 **6.834ms**였다. 앞선 동시 부하 실행의 성능 실패 기록은 삭제하지 않았다.

같은 실행의 기존 규모 측정은 G1 seed0 **23,724.306ms / pass=False / 권장 공평 위반 1**, G2 seed0 **41,623.022ms / pass=False / 권장 공평 위반 1**, G5 seed0 **4,346.626ms / pass=True / 권장 공평 위반 5**였다. 모두 필수 위반 0. 이들은 계획 §7.5의 기록 대상이며 전체 단위 시험 통과를 G1/G2 규모 목표 달성으로 표현하지 않는다.

초기 **AC14–16, T33·T34·T52 출력 일치 충족** 판정은 당시 자동 시험 범위에 한정되며 완전한 충족 주장으로 사용하지 않는다. QA가 50자 이름·형식별 글꼴 누락·배치 실패·날짜별 담당자·복합 스냅숏/F-MULTI 시험 공백을 발견했다. 수정 후 범위는 아래 절에 별도로 기록한다. PRINT/EXCEL, 최신 런타임, 엄격 네이티브 격리, 오프라인/깨끗한 PC의 제한은 위 표 그대로다.

최종 설치 앱을 기본 사용자 데이터 경로로 실행해 두었다: **PID 38312**, 처음 시작하기 화면. 스모크 자료는 별도 artifacts 루트에 남으며 사용자의 기본 명단에 시험 이름을 넣지 않았다. 앱 실행·한글 저장 경로 표시를 실제 창에서 확인했다.

설치 앱 실행 명령:

~~~powershell
& "$env:LOCALAPPDATA\Programs\근무표\DutySetter.App.exe"
~~~

## QA 결함 수정 — 2026-12-15

간단 UI 완료 후 관제의 출력 P2 5건을 재현·수정했다. 아래는 현재 소스의 결과이며 위의 12-14 설치 크기·해시·PID는 당시 이력이다. 이번에는 간단 UI를 포함한 **Release 앱**을 검증·실행했고 기존 설치 프로그램의 재설치 완료로 표현하지 않는다.

### 먼저 작성한 시험과 실제 수정

| QA | 실패/공백 증거 | 수정·검증 |
|---|---|---|
| 1. 사람별 Excel 긴 이름 | `P2_Name50WithNoAssignmentsStillHasFiveLinesOfRowHeight`: 50자 한글 이름·이번 달 배정 없는 사람의 행이 18pt라 고정 하한 64pt 단언 실패 | 이름 열의 9pt 줄바꿈 높이도 날짜 칸과 함께 최댓값으로 계산. 이름 50자 유지·최소 5줄/64pt 통과. PDF와 동일하게 이름을 누락하지 않는다 |
| 2. 글꼴 누락 범위 | Excel 저장과 인쇄용 배치/XPS 시험이 FileNotFoundException으로 실패. PDF 누락 차단/직전 파일 보존 시험은 기존에도 통과 | TextFitter는 파일이 있으면 기존 PDFsharp 측정을 유지하고, 없으면 WPF 글꼴 대체 측정. PDF만 별도 EnsureAvailable로 차단. Excel 저장 / 인쇄 배치+XPS / PDF 오류+직전 파일 유지의 형식별 시험 통과 |
| 3. 배치 실패 상태 혼합 | `P2_LayoutFailureCannotMixNewModelWithPreviousPages`: 새 제목의 배치 실패 후 미반영 플래그가 false여서 실패 | 배치·FixedDocument 생성·옵션 저장 성공 후 Model/Pages/Preview를 함께 교체한다. 실패 시 세 객체는 직전 일관된 상태이고 미반영 입력은 남는다. 재시도 실패 중 PDF 파일도 직전 내용 유지. 새 근무표는 출력 모델을 동작마다 새로 캡처해 캐시를 재사용하지 않는다. 월 변경 후 인쇄 모델과 Excel 잠금 실패 보존, 출력 중 이동/닫기 차단까지 시험 |
| 4. 제품 배치를 기대값으로 사용 | `T52_VerifierRejectsWrongDec1EvenWhenNamesAndPageManifestAgree`: 잘못된 12-01 담당자와 동일한 page.json을 넣어도 검증기 종료0이라 실패. 복합 입력 시험도 최초에는 기존 단순 사례 26칸을 내서 고정25칸 단언 실패 | page.json은 PDF/XPS 기하 일치에만 사용. 담당자는 검증기의 독립 고정 날짜 사전과 PDF의 실제 날짜 뒤 이름을 대조. Excel도 별도 고정 사전 사용. 예외/기간/관계/보류 복합 입력 및 결원·휴무 음영 검사 추가. 잘못된 12-01은 `golden date` 오류로 거부 |
| 5. AC16/T34 시험 공백 | F-MULTI 추가 시험에서 첫 날짜 열의 여러 사람을 한 사람으로 집계한 초기 시험 필터 오류를 바로잡았다. 올바른 고정 시험은 **구현 수정 전에도 통과**했다. 제품 결함을 만들거나 원문을 바꾸어 실패를 유도하지 않았다 | 원문 F-MULTI 3명·매일 오픈2/마감2·31일·124슬롯을 명시 구성. 한 사람의 12-01 오/마가 서로 다른 두 기준선이며 두 형태 A4 가로 각1쪽, 실제 PDF1쪽, Excel 오/마를 단언. 기존 과밀 사례 시험만으로 이 기준을 충족했다고 표현하지 않는다 |

글꼴 부재는 시험용 없는 글꼴 경로를 주입해 재현했다. 호스트 Windows 글꼴은 제거하지 않았다. 대체 XPS 생성 가능성을 확인했으며 실제 글꼴 없는 별도 PC의 물리 인쇄를 수행한 것은 아니다. 인쇄 가능 영역 시험과 실제 프린터 인쇄 게이트도 구분한다.

### 복합 T52의 고정 입력과 기대값

F-OWN에서 C=이서연 입사일 12-03, 12-24 Off 예외, A/B 같이 근무 기간 12-01 당일, 평일 ReturnFirst·월초 B의 보류(2026-11-30, 순번1)를 넣었다. 생성 후 12-02를 C로 수동 수정하고 12-03을 미배정으로 바꿔 확정한다. 현재 이름/색상 변경·저장·재로드 후 출력한다. 확정 스냅숏의 기간·예외·관계·보류·12-01 Fulfilled 이벤트와 보관된 입사일 위반을 직접 단언한다.

고정 예: **12-01 박지훈 / 12-02 이서연 / 12-03 미배정 / 12-04 이서연 / 12-24 근무 없음 / 12-31 정하늘**. 주말 담당자는 기존 F-OWN D/E/A/B이며 총 **25칸(근무24+미배정1)**이다. 전체 고정 날짜 사전은 `PackageVerifier/Program.cs`, `verify_xlsx.py`에 각각 직접 적었다. 생성 결과나 OutputModel에서 기대 담당자를 계산하지 않는다. PDF 날짜별 이름·결원과 두 Excel 시트의 이름·유형·실제 빈 칸·음영을 독립 검증했다. 복합 출력 시험 자체에 전월 재확정을 추가했다고 주장하지 않으며 그 경로는 기존 별도 장부/재계산 회귀 시험으로 유지한다.

산출물: `artifacts/step6/qa-t52-extended/`의 두 형태 PDF/XPS/XLSX·확정 JSON·렌더 PNG, `artifacts/step6/qa-fmulti/F-MULTI.{pdf,xlsx}` 및 preview-1.png. PDF 렌더 이미지를 확인해 12-03 미배정, 12-24 휴무, 두 줄 표시와 한글을 확인했다.

### 실행과 결과

~~~powershell
dotnet test tests/DutySetter.Output.Tests -c Release --filter FullyQualifiedName~QaOutputTests --logger trx --results-directory artifacts/step6/qa-red-output
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~QaOutputAtomicTests --logger trx --results-directory artifacts/step6/qa-red-ui
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~T52_ExceptionEmploymentRelationDeferred --logger trx --results-directory artifacts/step6/qa-red-integration
dotnet test tests/DutySetter.Output.Tests -c Release --filter FullyQualifiedName~AC16_T34_FMulti --logger trx --results-directory artifacts/step6/qa-fmulti-before-fix
dotnet build tests/DutySetter.PackageVerifier -c Release --no-restore
dotnet test tests/DutySetter.Output.Tests -c Release --filter FullyQualifiedName~QaOutputTests --logger trx --results-directory artifacts/step6/qa-green-output
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~QaOutputAtomicTests --logger trx --results-directory artifacts/step6/qa-green-ui
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended publish/win-x64
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore
dotnet test DutySetter.sln -c Release --no-build -m:1 --logger trx --results-directory artifacts/simple-ui/final-verified
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
git diff --check
~~~

- 수정 전 Output QA 시험: **1통과/5실패**(그중 F-MULTI 최초 실패는 시험의 행 범위 오류). F-MULTI 범위를 바로잡아 제품 수정 전 **1통과** 별도 기록. 수정 전 상태 혼합 UI **1통과/1실패**, 복합 입력 **0통과/1실패**.
- 수정 후 Output QA **6통과/0실패**, 상태 혼합·새 출력 월/파일·복합 입력 **3통과/0실패**. 이후 출력 중 이동/닫기 보호 시험1건도 추가해 최종 App 시험에 포함했다.
- 최종 전체 **486통과/0실패/0건너뜀**: Domain164 / Engine212 / Storage20 / App67 / Output23. Release **경고0/오류0**, locked restore·아키텍처·금지 API·별도 프로세스 결정성·diff 검사 PASS.
- 복합 출력 PackageVerifier 및 독립 verify_xlsx PASS. 기본 F-OWN Release self-test 종료0 및 독립 검사 PASS. 최신 self-test Dispatcher 최대 **40.5599ms**, 취소 **121.9908ms**.
- 엄격 호스트 모듈 격리·물리 인쇄·실제 Excel·최신 런타임·오프라인/깨끗한 PC의 기존 제한은 그대로다. `--allow-host-modules`를 사용한 진단 통과는 엄격 모듈 격리 합격이 아니다.

QA 변경 파일: `Output/{XlsxRenderer,Layout/TextFitter,Pdf/PdfRenderer}.cs`, `App/Views/OutputPage.xaml.cs`, `App/SelfTest/OutputSelfTest.cs`, `App/Simple/SimpleRosterPage.cs`와 `MainWindow.xaml.cs`의 출력 중 이동/닫기 보호, `Output.Tests/{QaOutputTests,OutputTests}.cs`, `App.UiTests/QaOutputAtomicTests.cs`, `PackageVerifier/Program.cs`, `tools/verify_xlsx.py`, README 및 이 문서. 새로운 모델 필드나 스키마 변경은 없다.

최종 실행은 설치 폴더의 이전 빌드 대신 간단 UI+QA 수정이 포함된 Release 앱 **PID 32352**다. 현재 OS 창 제목 `근무표`를 확인했다. 네 화면은 WPF 실제 컨트롤 시험·렌더로 확인했으며 외부 Windows UI 도구는 초기화 시 `Module not found: @oai/sky`로 실패해 추가 OS 자동화 확인을 수행하지 못했다.

~~~powershell
& ".\src\DutySetter.App\bin\Release\net10.0-windows\win-x64\DutySetter.App.exe"
~~~

### QA 재검토 추가 — 2026-12-16

사람×날짜 PDF의 고정 정답 검사를 추가했다. 이전 검증기는 달력만 날짜별 정답과 대조해, 달력은 정상이고 사람별만 12-01 담당자가 잘못된 음성 사례를 허용했다(종료0, 신규 시험 실패). 이제 사람 이름 행과 31일 날짜 열의 실제 PDF 글자를 고정 담당자 사전의 평/토/빈칸과 모두 대조한다. 위치는 출력 계약의10mm 여백·30mm 이름 열과 실제 용지 폭을 사용하며 page.json에서 정답이나 셀 내용을 가져오지 않는다. 확장 T52의 미배정 행도 고정 검사한다. 두 음성 사례(달력만/사람별만 오류)는 거부되고 기본/복합 양성 산출물은 둘 다 통과했다.

24명 과밀 사례는 실제 2026-08 PDF를 만들고 **31일×24칸=744 이름**, 앞24명 각25회/나머지6명 각24회, 날짜31개, 실제 모든 글자 경계와 대체문자0을 검사한다. 이 보강 시험은 기존 구현에서도 통과해 시험 공백으로 기록한다. 산출물 `artifacts/step6/qa-crowded24/24명-과밀.pdf`는4쪽이며 모든 쪽을 PNG로 렌더해 확인했다.

명단·예외 보존, 누락 회귀 복원, 목록 구분 및 AC12 최적화를 포함한 QA6건 상세는 [simple-ui-results.md](simple-ui-results.md)의 최신 재검토 절을 따른다. 전체 **499통과/0실패/0건너뜀**, Release 경고0/오류0, locked restore, verify_architecture/banned_api/stable_hash_processes/engine_processes/xlsx 및 PackageVerifier PASS. 명령·실패 기록·실측·변경 파일도 해당 절에 기록했다. 물리 인쇄·실제 Excel·최신 런타임/호스트 보안 DLL 격리 등의 기존 제한은 유지한다.

앱은 최신 Release **PID36352**로 다시 실행했다. 커밋/푸시 및 SDK 추가 다운로드는 하지 않았다.
