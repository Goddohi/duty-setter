# Step 4 — 저장소와 설정 화면 결과

작업일: 2026-12-10. WPF worktree/브랜치 `WPF`. 시작 시 깨끗한 작업 트리와 Step 3 커밋 `1b25d05`, `4e935ed`, `9ff2272`를 확인했습니다. 커밋·푸시는 하지 않았습니다.

## 구현과 사용 방법

기존 MainWindow를 실제 설정 앱으로 연결했습니다. 첫 실행 안내, Workers·ShiftTypes·DayClasses·Pattern·QueueEditor·Rules·SchedulePolicy·Holidays·DateExceptions·WorkRelations 11개 페이지를 사용할 수 있습니다. 화면의 **반영** 버튼으로 먼저 확인할 수 있으며, 위쪽 **변경 내용 저장**은 반영 전 입력도 검증·반영한 뒤 함께 저장합니다. 반영 전 입력을 버리고 이동하거나 닫으려면 확인이 필요합니다. 저장하지 않은 변경 내용과 저장 실패를 표시하고, 실패한 편집 내용은 남겨 다시 저장할 수 있습니다. 닫을 때 미저장 변경을 확인합니다.

```powershell
Set-Location '.'
dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release
```

기본 저장 위치는 `%LOCALAPPDATA%\DutySetter\configuration.json`입니다. 다른 폴더로 분리해 시험할 때는 실행 명령 끝에 `-- --data-dir "C:\근무표-시험"`을 추가합니다.

- 첫 실행: 명단 → 근무 종류 → 근무하는 날 → 순번 → 다음 차례의 5단계. 평일/토요일 기본 대기열 생성, 패턴+사람별 시작 단계/일차, 패턴 없는 공정성 분기를 제공합니다.
- 근무자: 이름·입퇴사일·여러 불가일·표시 순서·보관. 보관 확인에 순번/가능자/관계/보류 참조 제거 영향을 안내하고 과거 확정본은 수정하지 않습니다. 30명 상한과 동명이인 번호 표시를 제공합니다.
- 유형: 이름·짧은 표시·공평 Hours·실제 시작/종료·색상, 시각으로 Hours 미리 채움, 참조 중인 유형의 보관 차단, 짧은 표시 중복 안내를 제공합니다.
- 순번/패턴: 날짜 종류별 연결, 참여자 선택·순서 이동·다음 사람, 인원과 차례 정책, 단계 추가/수정/제거/이동, 사람별 위상을 편집합니다. `차례 잃음으로 저장하면 보류를 삭제한다`는 설명과 실제 live 시작 보류 정리를 연결했습니다.
- 규칙/방식: 기본 8개 규칙과 유형별 4개 하위 항목, 켬/끔·필수/권장·수치·가능자, 날짜 종류/유형별 수요, 4종 공평 기준과 허용치, 이월·조정·휴가 보정·여러 근무·주 시작을 편집합니다. 대기열 수요는 별도 중복 저장하지 않고 PeoplePerDay를 바꿉니다. 완전히 같은 유형별 항목의 중복을 차단합니다.
- 공휴일/예외/관계: 날짜별 단일 휴일·별칭·사용자 수정/삭제 표시 보존, 범위 밖 연도 안내, 근무/휴무 예외·선택 트랙·수요 0–30·삭제 시 상속, 같이/분리 두 사람·기간·강도를 편집합니다. 휴무 예외는 수요 입력을 비활성화하고 기존 수요도 버립니다.

## 저장 호환성과 실패 처리

**Step 2의 Domain 저장 레코드·필드·다형 구분자는 바꾸지 않았습니다.** 설정과 최초 시작 상태를 따로 커밋해 어긋나지 않도록, 이미 정의된 `RosterSnapshot(Settings, OpeningPositions, OpeningBaselines, Seed, History)`을 live 설정 파일의 원자 단위로 사용합니다. live 설정의 OpeningBaselines/History는 빈 값, Seed는 0이며 월별 초안·확정 자료는 별도 기존 레코드로 JsonStore에 저장할 수 있습니다. 실제 월별 생성/확정 흐름은 Step 5입니다.

JsonStore는 기존 모델을 System.Text.Json으로 저장합니다. 필드 이름은 camelCase로 기록하고 PascalCase도 읽습니다. 버전 값은 기존 Settings.SchemaVersion=1이며 Snapshot/Draft/Confirmed 안에서는 해당 Settings의 버전을 읽습니다. 새 레코드/envelope나 버전 2를 도입하지 않았습니다.

저장은 같은 폴더의 고유 임시 파일 → 직렬화 → FlushAsync → **FileStream.Flush(true)** → **File.Replace(temp,target,target.bak)** 순서입니다. 최초 파일은 File.Move로 생성합니다. 초기 구현은 교체 경로에만 공유/잠금 재시도가 있었으며 이 문서의 읽기 재시도 설명은 당시 실제 구현보다 넓었습니다. QA 수정 후에는 읽기와 쓰기 모두 최초 시도 뒤 100ms 간격으로 최대 5회 재시도합니다. 정상 재로드는 이전 일시 오류의 읽기 전용 상태를 해제합니다. 직렬화 예외·교체 실패·취소 시 원본/기존 백업을 보존하고 임시 파일을 정리합니다. 저장은 인스턴스별 SemaphoreSlim과 경로별 `.lock` 파일의 FileShare.None 잠금을 함께 사용합니다. 버전 확인부터 File.Replace/File.Move까지 같은 OS 파일 잠금을 유지해 이 프로토콜을 쓰는 다른 인스턴스·프로세스와 커밋 구간을 직렬화합니다. 잠금 파일은 잠금 이름 분열을 막기 위해 삭제하지 않고 핸들만 닫습니다.

`Migrations/SchemaMigrator`에 현재 버전 1의 진입점을 두었습니다. 아직 출시 전 첫 형식이므로 가상의 이전 형식 변환을 만들지 않았습니다. 상위 버전은 역직렬화하지 않고 읽기 전용 안내와 편집/저장 비활성 상태로 열며, 다른 JsonStore 인스턴스에서 저장해도 덮어쓰지 못하도록 교체 직전에 다시 버전을 검사합니다. JSON 오류·불완전한 live 설정도 원본을 보존하고 읽기 전용으로 안내합니다.

## 디자인 적용과 화면 검증

Design worktree HEAD가 요청한 `d76ab6f488975988a659c4f248fc1cf2f3f6c2d7`임을 확인하고 `docs/design/ui/duty-setter-ui.html`, `design-tokens.md`를 읽었습니다. 1280×800 DIP 창, 176 DIP 탐색 열, 본문 스크롤, 맑은 고딕 14 DIP, 제목 24 DIP, 기본/표면/탐색/강조색, 인라인 오류, 키보드 초점, 저장 상태를 적용했습니다. 시안의 검토 도구막대·예시 배정·미정 정책 문구는 제품에 넣지 않았습니다. 시안의 미정 정책보다 확정 계획/QA 정책을 우선했습니다.

WPF 실제 컨트롤을 STA Dispatcher 위에서 생성해 입력/클릭/선택/저장/재로드를 시험했습니다. `SettingsControlsTests.RenderShellAndRepresentativePagesForDesignReview`가 실제 WPF 트리의 클라이언트 영역을 96 DPI로 렌더링합니다. 처음 안내, 명단, 순번, 방식, 규칙 PNG를 열어 배치와 한글 표시를 확인했습니다. 예시 한글 명단은 시험 데이터에만 있습니다.

- `artifacts/step4/screens/FirstRun.png`
- `artifacts/step4/screens/Workers.png`
- `artifacts/step4/screens/Queue.png`
- `artifacts/step4/screens/Policy.png`
- `artifacts/step4/screens/Rules.png`

Windows Computer Use는 스킬 절차대로 연결 재시도와 커널 재초기화까지 했으나 `Computer Use native pipe is unavailable ... os error 2`로 실패했습니다. 따라서 외부 OS 클릭/FlaUI 전체 경로·125% 실제 디스플레이·고대비의 수동 외관 검증은 수행했다고 주장하지 않습니다. 위 시험은 인프로세스의 실제 WPF 컨트롤 시험이며 OS 자동화와 구분합니다.

## AC / QA 배정 확인

| 기준 | 이번 Step 4에서 확인한 부분 |
|---|---|
| AC1 / T01·T32 | 실제 명단 컨트롤로 3명 추가·이름 변경·보관 명령 후 재로드 2명, 과거 확정 스냅숏 이름 불변. 30명 상한·보관자 제외·50/51자·중복 이름의 별도 ID |
| AC2 / T02·T32 | 20자 한글 유형·3자 표시·Hours 경계 0/0.25/0.5/24/24.5의 저장 거부/허용, 시각·색 필드와 참조 유형 보관 차단. 더 넓은 입력 경계는 기존 Domain 회귀 |
| AC3 / T14·T24 | 단계/시작 위상 저장·재로드, 실제 패턴 화면에서 모닝2→3일 수정, 인접 동일 단계 거부. 큐 명단 재정렬과 다음 **사람** 유지 |
| AC4–5 / T08·T21·T37 | 실제 정책 컨트롤로 이월/조정/보정/하루 여러 근무와 4종 공평 기준 변경, 모드 왕복 후 선택 보존. 8개 기본 규칙 및 4개 유형 하위 항목의 UI 강도 설정·저장. 두 모드의 생성 판정은 기존 Engine 96조합 회귀 |
| T04·T06·T31 | 휴일 추가/같은 날짜 병합·별칭·사용자 삭제 표시의 저장/내장 병합 재로드, 2029년 UI ‘휴일 정보 미포함’, 잠금·예외·취소·상위 schema·불완전 문서 보존 |
| T08·T19 | 대기열 수요 수정은 PeoplePerDay 단일 값과 동기화·재로드. 별도 날짜 종류/유형 수요 폼 제공 |
| AC21 / T38·T39 | 실제 예외 컨트롤로 근무 수요2 → 휴무 전환 시 수요 입력 비활성/제거 → 삭제 시 상속. 수요0 저장과 가동 트랙 없음 확인. 정확한 전개 값은 기존 Engine 회귀 |
| AC22 / T40·T41 | 초기 역전/동일일 시험은 ViewModel 직접 변경이었으므로 UI 기간 입력 검증으로 볼 수 없었습니다. QA 수정 후 QaStep4DefectTests에서 실제 WorkersPage DatePicker 입력→상단 저장→재로드로 동일일 12-03/03 허용, 12-03/02 거부를 검증합니다. 양 끝 포함과 야간/기간 배정은 기존 Domain·Engine 회귀 |
| AC23 / T42–T45 | 트랙별 LoseTurn/ReturnFirst 입력, 보류 포함 설정 저장·재로드·LoseTurn 저장 성공 시 live 보류 삭제. 실제 월별 확정/재시작 흐름은 계획 배정대로 Step 5 |
| AC24 / T46–T50 | 초기 관계 시험은 기본 추가 버튼과 모델 재로드를 확인했으며 기간·강도를 UI로 조작한 시험이 아니었습니다. QA 수정 후 QaStep4DefectTests에서 두 사람·같이/분리·기간 12-02–03·권장·끔을 실제 컨트롤로 변경→상단 저장→재로드하고 각 필드를 고정 값과 대조합니다. 새 관계 켬·필수 기본값은 별도 시험, 생성 판정은 기존 Engine 회귀 |
| T35 | 고정·부분 재생성·반일·가중치 등 미지원 편집 메뉴를 추가하지 않음. 기존 ModelRoundTripTests 회귀 유지 |

AC1의 보관 대화상자 이후 명령은 자동 시험에서 직접 호출해 저장 효과를 검사합니다. 운영체제 대화상자 자체를 자동 클릭한 것으로 기록하지 않습니다. T24·T31·T35 등 같은 ID의 후속 Step 부분까지 완료했다는 의미는 아닙니다.

## 실행 중 수정한 문제

- 첫 컴파일에서 nullable 임시 파일 경로, 상속된 Name 멤버와 이름 충돌, 네임스페이스/IO using 누락, 미대기 Dispatcher 호출 경고를 수정했습니다. 최종 빌드는 경고를 오류로 처리한 상태에서 0개입니다.
- WPF ComboBox 초기 선택이 경로 설정 중 비어 관계 첫/둘째 사람이 null이 되는 UI 결함을 발견했습니다. ItemsSource/표시·값 경로를 먼저 설정하고 공개 Option 타입으로 바꾼 후 초기 선택을 지정하도록 고쳤습니다.
- 두 시험 입력을 바로잡았습니다. 동명이인 시험은 이름이 같은 사람에게 별도 GUID를 주도록 했고, 0수요 트랙은 QA T39대로 가동 트랙 자체가 없는 기대값으로 고정했습니다. 계획/QA를 바꾸지 않았습니다.
- 기존 XPS self-test는 같은 폴더에 다시 실행하면 XpsPackagingException이 발생했습니다. self-test 연결부에서 이전 XPS를 `.previous`로 보존한 뒤 새 산출물을 만들도록 수정했습니다. 제품 Output 소스는 변경하지 않았습니다.
- 기존 저장본의 JSON이 문법상 유효하지만 필드가 빠졌을 때 초기화 중 예외가 나지 않도록 live 설정 로드의 불완전 값 보호와 읽기 전용 안내를 추가했습니다.

## 재현 명령

```powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step4/release-final
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet publish src/DutySetter.App/DutySetter.App.csproj -c Release --no-restore -o artifacts/step4/publish

$step4Output = Join-Path (Get-Location) 'artifacts/step4/패키지-한글'
$step4Run = Start-Process -FilePath (Join-Path (Get-Location) 'artifacts/step4/publish/DutySetter.App.exe') -ArgumentList "--self-test --output `"$step4Output`"" -WindowStyle Hidden -PassThru -Wait
$step4Run.ExitCode
# 같은 명령을 다시 실행하면 이전 프로세스의 설정 파일을 먼저 읽습니다.
dotnet run --project tests/DutySetter.PackageVerifier -c Release -- artifacts/step4/패키지-한글
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step4/패키지-한글 artifacts/step4/publish
.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/step4/패키지-한글 artifacts/step4/publish --allow-host-modules
git diff --check
```

## 제한과 미확인

Step 5 생성·달력·수동 수정·확정·현재 설정 적용, Step 6 제품 출력 화면은 구현하지 않았습니다. 첫 설정의 다음 차례는 이번 설정 파일에 보관하며 향후 확정본의 다음 차례 확인과 결합하는 것은 Step 5입니다. 수동 인쇄/실제 Excel·설치 프로그램·서명·네트워크 공휴일 대조는 이번 범위에서 수행하지 않았습니다. 2028 내장 휴일의 잠정 정보는 변경하지 않았습니다.

`verify_xlsx.py`의 엄격 모듈 격리 검사는 호스트가 주입한 `C:\Program Files\RaonSecure\NxWeb\TENXWGuard64_148.dll` 때문에 **실패(종료1)** 했습니다. 시스템 보안 설정은 변경하지 않았습니다. 기존 `--allow-host-modules` 옵션으로 나머지 항목만 재검사하면 통과하지만 엄격 격리 합격으로 간주하지 않습니다. 이 환경 게이트는 남아 있습니다.

## 최종 실제 결과와 변경 파일

전체: **407 통과 / 0 실패 / 0 건너뜀**. Domain 164, Engine 210, Storage 11, WPF UI 22입니다.

- `artifacts/step4/release-final/최경태_DESKTOP-JOKP432_2026-12-10_01_53_59.trx`: 164 통과 / 0 실패 / 0 미실행.
- `artifacts/step4/release-final/최경태_DESKTOP-JOKP432_2026-12-10_01_54_00.trx`: 11 통과 / 0 실패 / 0 미실행.
- `artifacts/step4/release-final/최경태_DESKTOP-JOKP432_2026-12-10_01_54_00[1].trx`: 210 통과 / 0 실패 / 0 미실행.
- `artifacts/step4/release-final/최경태_DESKTOP-JOKP432_2026-12-10_01_54_01.trx`: 22 통과 / 0 실패 / 0 미실행.

| 최종 검증 | 실제 결과 |
|---|---|
| `restore --locked-mode` | 종료 0 |
| Release build | 경고 0 / 오류 0 |
| 전체 dotnet test | 407/407 통과 |
| architecture / banned API | PASS / PASS |
| stable hash processes | 실제 3벡터·프로세스2개 일치 PASS |
| engine processes | Seed 명시/생략, 15,183 / 29,713바이트·프로세스2개 일치 PASS |
| self-contained publish | 종료 0 |
| 패키징된 exe self-test | 종료 0, 별도 프로세스 재실행 후 이전 한글 설정 로드 확인 |
| PackageVerifier | PDF/XPS 12문자열·1쪽·맑은고딕·좌표±1pt PASS |
| verify_xlsx.py 엄격 모드 | 종료 1, 호스트 주입 DLL 격리 실패 |
| verify_xlsx.py --allow-host-modules | 종료 0, 나머지 출력·응답성 검사 통과(엄격 격리 아님) |
| diff --check | 종료 0, 공백 오류 없음 |

잠금 실측(처음 시도 뒤 100ms×5):

```text
LOCK share=Read retries=5 elapsedMs=546.400
LOCK share=None retries=5 elapsedMs=551.908
```

패키지 self-test: schemaVersion=1, 이름=`한글 설정 재시작`, `.bak`=True, 이전 프로세스 저장본 로드=True. Dispatcher 최대 간격 34.756ms, 취소 0.500ms입니다.

변경 파일 47개(생성된 산출물은 artifacts 아래 Git 제외):

```text
DutySetter.sln
README.md
docs/step4-results.md
src/DutySetter.App/App.xaml
src/DutySetter.App/App.xaml.cs
src/DutySetter.App/MainWindow.xaml
src/DutySetter.App/MainWindow.xaml.cs
src/DutySetter.App/SelfTest/PackagedSelfTest.cs
src/DutySetter.App/ViewModels/SettingsViewModel.cs
src/DutySetter.App/Views/DateExceptionsPage.xaml
src/DutySetter.App/Views/DateExceptionsPage.xaml.cs
src/DutySetter.App/Views/DayClassesPage.xaml
src/DutySetter.App/Views/DayClassesPage.xaml.cs
src/DutySetter.App/Views/FirstRunPage.xaml
src/DutySetter.App/Views/FirstRunPage.xaml.cs
src/DutySetter.App/Views/HolidaysPage.xaml
src/DutySetter.App/Views/HolidaysPage.xaml.cs
src/DutySetter.App/Views/PatternPage.xaml
src/DutySetter.App/Views/PatternPage.xaml.cs
src/DutySetter.App/Views/QueueEditor.xaml
src/DutySetter.App/Views/QueueEditor.xaml.cs
src/DutySetter.App/Views/RulesPage.xaml
src/DutySetter.App/Views/RulesPage.xaml.cs
src/DutySetter.App/Views/SchedulePolicyPage.xaml
src/DutySetter.App/Views/SchedulePolicyPage.xaml.cs
src/DutySetter.App/Views/SettingsPage.cs
src/DutySetter.App/Views/ShiftTypesPage.xaml
src/DutySetter.App/Views/ShiftTypesPage.xaml.cs
src/DutySetter.App/Views/TrackEditorPage.cs
src/DutySetter.App/Views/WorkRelationsPage.xaml
src/DutySetter.App/Views/WorkRelationsPage.xaml.cs
src/DutySetter.App/Views/WorkersPage.xaml
src/DutySetter.App/Views/WorkersPage.xaml.cs
src/DutySetter.Storage/JsonStore.cs
src/DutySetter.Storage/Migrations/SchemaMigrator.cs
tests/DutySetter.App.UiTests/AppSessionTests.cs
tests/DutySetter.App.UiTests/DutySetter.App.UiTests.csproj
tests/DutySetter.App.UiTests/GlobalUsings.cs
tests/DutySetter.App.UiTests/SettingsControlsTests.cs
tests/DutySetter.App.UiTests/SettingsFlowTests.cs
tests/DutySetter.App.UiTests/UiThread.cs
tests/DutySetter.App.UiTests/packages.lock.json
tests/DutySetter.Storage.Tests/DutySetter.Storage.Tests.csproj
tests/DutySetter.Storage.Tests/GlobalUsings.cs
tests/DutySetter.Storage.Tests/JsonStoreTests.cs
tests/DutySetter.Storage.Tests/packages.lock.json
tests/tools/verify_architecture.py
```


## QA 결함 수정

2026-12-10. 관제에서 전달한 8건을 실패 시험으로 먼저 재현한 뒤 수정했습니다. 시작 시 `WPF` 브랜치와 기존 Step 4 미커밋 변경을 확인·유지했습니다. 빌드 전에 요청한 PID 40664에 CloseMainWindow를 호출했고 프로세스 종료를 확인했습니다. Step 2 저장 레코드·필드·schemaVersion 1은 그대로이며 커밋·푸시는 하지 않았습니다.

기대값 출처는 계획 Step 4/§5.2의 규칙 기본값과 파일 저장 규약, QA 매트릭스 S12·S27·S46/U13, T24·T31·T40–T45·T46–T50입니다. 새 관계 켬/필수, 패턴 연속 상한 켬/6일/권장, 다음 C 제거 시 D, 정책을 **저장**해야 보류 삭제, 읽기/쓰기 100ms×5 및 상위 schema 보존을 리터럴 기대값으로 사용했습니다. 실제 생성 엔진이나 구현 출력을 기대값으로 삼지 않았습니다.

### 8건의 실패 재현과 수정

| 결함 | 수정 전 실패 시험/증거 | 수정 결과 |
|---|---|---|
| P1 버전 확인–교체 경쟁 | `QaStorageDefectTests.HigherVersionWriterCannotBeOverwrittenBetweenVersionReadAndReplace`: 버전1을 읽은 구버전 writer를 barrier로 멈춘 사이 다른 JsonStore가 schema2/settingsVersion99를 저장. 기존 writer가 이어서 schema1로 덮어써 기대2/실제1로 실패 | 경로별 안정된 `.lock` 파일을 `FileShare.None`으로 열고, 해당 핸들을 버전 확인부터 Replace/Move까지 유지. 인스턴스별 gate 외에 OS 파일 잠금으로 협력하는 인스턴스·프로세스를 직렬화. 반대 순서(상위 writer가 먼저 잠금 → 대기한 구버전 writer)는 잠금을 얻은 뒤 schema2를 다시 읽고 저장 거부. 경쟁 시험은 두 독립 인스턴스와 실제 파일 I/O를 사용 |
| P2 반영 시 보류 삭제 | `LoseTurnThenReturnFirstBeforeSavePreservesDeferredTurn`: ReturnFirst 저장본의 B 보류를 LoseTurn 반영→ReturnFirst 반영→저장하면 기존 코드에서 보류0/기대1 | 반영 중 정책 토글에서는 보류를 보존. Save가 최종 정책에 맞는 위치 복사본을 만들고 파일 커밋 성공 뒤에만 live Positions를 갱신. 최종 LoseTurn 저장은 삭제, 저장 실패·취소 시 live 보류는 남음. 기존 SettingsFlowTests의 반영 직후 기대값도 ‘1개 유지’로 고치고 저장/재로드 후 삭제를 단언 |
| P2 다음 사람 제거 시 첫 사람 선택 | `T24_ArchiveNextCChoosesOldSuccessorDNotFirstA`: A→B→C→D→E에서 C 보관 시 기대 D/기존 A | 이전 트랙의 순서에서 제거된 포인터 다음 생존자를 찾음. PutTrack의 오래된 다음 C 입력도 새 명단 밖이면 덮어쓰지 않음. QueueEditor의 실제 C 체크 해제 경로와 보관 경로 모두 저장·재로드 D 확인 |
| P2 읽기 재시도/읽기 전용 해제 | `TemporaryReadLockRetriesAndRecoversWithoutReadOnlyState`, `ExhaustedReadLockWaitsFiveIntervalsThenSuccessfulReloadClearsReadOnly`, `NormalReloadClearsEarlierFailureReadOnlyCache`: 기존 코드는 즉시 readOnly, 대기2ms, 정상 재로드 후 Save도 계속 거부 | 읽기 공유/잠금 오류도 100ms×5 재시도. 횟수 소진 때만 오류 안내/읽기 전용 상태. 정상 파일 또는 정상적인 파일 없음 로드 시 캐시 해제. 같은 인스턴스의 읽기/쓰기는 gate로 보호. 문서의 초기 읽기 재시도 과장을 본문에서 정정 |
| P2 주 시작 일·월만 제공 | `S12_AllWeekStartsSurviveUnrelatedPolicyApply`의 화–토 5개 이론 사례: 기대7선택/기존2선택, 기존 저장된 화–토 값 선택 불가 | 일–토 7개를 제공하고 선택값을 DayOfWeek로 그대로 해석. 화–토 각각 다른 정책 반영 후에도 값 유지 및 저장·재로드 확인 |
| P2 관계/패턴 기본값 | `S46_NewRelationDefaultsToEnabledRequired`: 기대 Required/기존 Recommended. `S27_WizardPatternEnablesSixDayRecommendedLimit`: 기대 enabled true/기존 false | 새 관계와 ‘새 관계’ 버튼은 켬·필수. 첫 실행의 패턴 선택 시 연속 상한을 켬·6일·권장으로 적용. 이미 패턴이 있는 설정을 다시 열어 기존 사용자 값을 덮어쓰지는 않음 |
| P2 반영 전 입력 소실/허위 저장 성공 | `UnappliedTextCountsAsDirtyAndNavigationCancelKeepsInput`, `CloseCancelProtectsUnappliedInput`, `HeaderSaveIncludesUnappliedWorkerInput`: 기존 Dirty=false·확인0회·저장 후 근무자0 | 현재 편집기가 TextBox/ComboBox/CheckBox/DatePicker와 순서·단계·수요 편집을 추적. Dirty에 미반영 입력 포함. MainWindow 이동/닫기는 확인, 취소하면 필드/페이지 유지. 상단 저장은 현재 폼을 먼저 검증·반영. 잘못된 입력은 Dirty를 유지하며 저장하지 않음. 첫 실행 단계 이동도 입력을 반영한 뒤 진행 |
| P2 AC22/24 UI 검증 과장 | 실제 WorkersPage 날짜 입력→상단 저장→재로드 시험에서 기존 코드는 입퇴사일 null, 실제 관계 사람/기간/강도/끔 입력→상단 저장→재로드는 관계0건으로 실패 | 실제 DatePicker에서 12-03/03 허용·12-03/02 거부를 확인. 관계는 B/C·분리·12-02–03·권장·끔을 실제 컨트롤로 조작한 후 재로드된 모든 필드를 고정값과 대조. 이전 VM 직접 변경 검사를 UI 입력 검증으로 기록한 AC 표를 본문에서 정정 |

T7 보강 중 패턴 단계 일수·기본 수요·예외 수요 하위 폼도 별도 반영 없이 저장하면 빠지는 것을 추가 실패 시험으로 재현했습니다(3 실패). 선택 단계 2→3일, 대기열 수요1→2명, 예외 수요2명 입력을 상단 저장에 포함하도록 수정했습니다. 폼을 새로 그린 뒤 이전 버튼 이벤트가 새 폼을 다시 Dirty로 만드는 것도 방지했습니다. 날짜 선택기의 잘못된 텍스트는 이전 값으로 저장 성공을 표시하지 않고 검증 오류로 막습니다.

페이지 이동·닫기 확인은 실제 MainWindow 경로에서 수행하되, 자동 시험은 확인 응답 함수를 주입해 취소/승인을 선택합니다. 실제 OS 대화상자를 외부 도구로 클릭했다고 주장하지 않습니다. 인프로세스 STA WPF 컨트롤 시험이라는 범위는 이전 제한과 같습니다.

### 재현 로그와 실행 명령

- `artifacts/step4/qa-fixes/red-storage`: 4개 시험 모두 실패. 상위 schema 덮어쓰기, 읽기 임시 잠금, 재시도 시간, 읽기 전용 캐시 결함을 제품 수정 전에 재현.
- `artifacts/step4/qa-fixes/red-ui`: 15개 시험 모두 실패. 보류/포인터/화–토/두 기본값/Dirty·이동·닫기·저장/입퇴사·관계 UI 경로를 제품 수정 전에 재현.
- `artifacts/step4/qa-fixes/red-nested-inputs`: 하위 폼 저장 3 실패, 기존 근무자 상단 저장 대조1 통과.
- `artifacts/step4/qa-fixes/green-storage`: 기본+최초 수정 회귀15 통과. 이후 반대 경쟁 순서 검사도 추가.
- `artifacts/step4/qa-fixes/ui-final`: 기존+수정 UI 시험42 통과.
- 중간 전체 실행의 C 제거 UI 시험은 평일이 아닌 토요일 행을 인덱스로 선택해 1건 실패했습니다. 시험 입력 대상을 평일 트랙 ID로 명시해 바로잡았으며 기대 D는 바꾸지 않았습니다.
- 날짜 검증 콜백을 추가할 때 람다의 `_` 매개변수와 `out _`가 충돌한 컴파일 오류(CS1503)를 수정했습니다. 최종 빌드/시험 결과에 해당 오류는 없습니다.

```powershell
dotnet test tests/DutySetter.Storage.Tests -c Release --filter FullyQualifiedName~QaStorageDefectTests --logger trx --results-directory artifacts/step4/qa-fixes/red-storage
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~QaStep4DefectTests --logger trx --results-directory artifacts/step4/qa-fixes/red-ui
dotnet test tests/DutySetter.App.UiTests -c Release --logger trx --results-directory artifacts/step4/qa-fixes/ui-final
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step4/qa-fixes/release-final
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
dotnet publish src/DutySetter.App/DutySetter.App.csproj -c Release --no-restore -o artifacts/step4/publish
```

`red-*`는 수정 전 증거 경로이며 현재 코드로 같은 필터를 실행하면 통과합니다. 경쟁 시험의 internal barrier는 버전 확인 직후를 멈추는 용도이며 버전 검사·OS 잠금·파일 교체를 대체하지 않습니다. 잠금 프로토콜을 무시하고 파일을 직접 쓰는 외부 프로그램까지 보호한다고 주장하지 않습니다.

### QA 수정 후 최종 검증

전체 **432 통과 / 0 실패 / 0 건너뜀** (Domain 164, Engine 210, Storage 16, WPF UI 42). 최종 실행 결과:

- `artifacts/step4/qa-fixes/release-final/최경태_DESKTOP-JOKP432_2026-12-10_02_29_03.trx`: 통과 16 / 실패 0 / 미실행 0.
- `artifacts/step4/qa-fixes/release-final/최경태_DESKTOP-JOKP432_2026-12-10_02_29_03[1].trx`: 통과 164 / 실패 0 / 미실행 0.
- `artifacts/step4/qa-fixes/release-final/최경태_DESKTOP-JOKP432_2026-12-10_02_29_03[2].trx`: 통과 210 / 실패 0 / 미실행 0.
- `artifacts/step4/qa-fixes/release-final/최경태_DESKTOP-JOKP432_2026-12-10_02_29_05.trx`: 통과 42 / 실패 0 / 미실행 0.

| 확인 | 결과 |
|---|---|
| locked restore | 종료 0 |
| Release build | 경고 0 / 오류 0 |
| architecture / banned API | PASS / PASS |
| stable hash processes | 2개 프로세스·3벡터 일치 PASS |
| engine processes | 명시/기본 시드 Draft 15,183 / 29,713바이트, 2개 프로세스 일치 PASS |
| self-contained publish / exe self-test | 종료 0 / 종료 0 |
| PackageVerifier | PDF/XPS 12문자열·1쪽·한글·좌표 PASS |
| verify_xlsx 엄격 모드 | 종료 1, 기존 호스트 주입 DLL 격리 실패 유지 |
| verify_xlsx --allow-host-modules | 종료 0, 나머지 검증 PASS. 엄격 격리 통과 아님 |
| diff check | 종료 0, 공백 오류 없음 |

최종 읽기/쓰기 잠금 실측:

```text
LOCK share=Read retries=5 elapsedMs=541.857
READ-EXHAUST retries=5 elapsedMs=543.072
LOCK share=None retries=5 elapsedMs=545.136
READ-RECOVER retries=2
```

패키지 응답성: Dispatcher 최대 39.128ms, 취소 0.504ms. 이전 프로세스의 한글 설정 재로드 self-test도 통과했습니다.

추가 실행한 패키지 검증 명령은 본문의 Step 4 명령과 같으며, self-test는 같은 한글 출력 폴더를 사용했습니다. 엄격 격리 실패 원인은 여전히 `C:\Program Files\RaonSecure\NxWeb\TENXWGuard64_148.dll`입니다. 보안 설정 변경이나 환경 게이트 기대값 변경은 하지 않았습니다. 외부 OS UI 자동화·실제 DPI의 수동 확인·Step 5/6 미구현 범위도 이전 제한 그대로입니다.

이번 QA 요청의 변경 파일:

```text
src/DutySetter.Storage/JsonStore.cs
src/DutySetter.Storage/AssemblyInfo.cs
src/DutySetter.App/ViewModels/SettingsViewModel.cs
src/DutySetter.App/ViewModels/ISettingsEditor.cs
src/DutySetter.App/MainWindow.xaml.cs
src/DutySetter.App/Views/SettingsPage.cs
src/DutySetter.App/Views/WorkersPage.xaml.cs
src/DutySetter.App/Views/ShiftTypesPage.xaml.cs
src/DutySetter.App/Views/DayClassesPage.xaml.cs
src/DutySetter.App/Views/TrackEditorPage.cs
src/DutySetter.App/Views/PatternPage.xaml.cs
src/DutySetter.App/Views/QueueEditor.xaml.cs
src/DutySetter.App/Views/RulesPage.xaml.cs
src/DutySetter.App/Views/SchedulePolicyPage.xaml.cs
src/DutySetter.App/Views/HolidaysPage.xaml.cs
src/DutySetter.App/Views/DateExceptionsPage.xaml.cs
src/DutySetter.App/Views/WorkRelationsPage.xaml.cs
src/DutySetter.App/Views/FirstRunPage.xaml.cs
tests/DutySetter.Storage.Tests/QaStorageDefectTests.cs
tests/DutySetter.App.UiTests/QaStep4DefectTests.cs
tests/DutySetter.App.UiTests/SettingsFlowTests.cs
README.md
docs/step4-results.md
```

앱 재실행 명령:

```powershell
dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release
```

최종 일반 실행 확인: 기존 PID 40664는 빌드 전에 종료했고, 수정 완료 후 PID **29604**로 `근무표 · 설정` 창을 다시 열었습니다(Responding=True). 커밋·푸시는 수행하지 않았습니다.

### QA 재확인 P2 3건 — 2026-12-10

시작 브랜치는 WPF, 기준 커밋은 `7ed6631`, `df7c4d4`이며 작업 트리는 깨끗했습니다. 기존 앱 PID 48024는 첫 빌드 전에 종료했습니다. 이번 변경은 아래 세 결함에 한정했고 Step 2 저장 모델·schemaVersion·패키지 버전은 바꾸지 않았습니다. 커밋·푸시는 하지 않았습니다.

먼저 `QaStep4RecheckTests`를 추가해 수정 전 **실패 5 / 통과 2 / 건너뜀 0**을 확인했습니다. 실패는 대기열 수요 단독 저장, 패턴 수요 단독 저장, 일반 패턴 최초 생성, 목록 변경 확인의 취소·승인 두 경우입니다. 혼합 편집과 명시적 규칙 반영 두 대조 사례는 수정 전에도 통과했습니다. 수정 후 같은 시험은 **통과 7 / 실패 0 / 건너뜀 0**입니다.

| 결함·원문 근거 | 수정과 확인 |
|---|---|
| 수요 편집이 규칙 기본 폼을 함께 저장. 계획 I-3/I-27, QA S21·T08의 대기열 수요 단일 원천과 S26 강도 | 규칙 폼 변경과 수요 변경을 따로 추적합니다. 상단 저장의 자동 반영은 실제 편집한 부분만 반영합니다. 대기열 1→2에서 PeoplePerDay=2, DAILY_STAFFING=끔·필수와 모든 기존 규칙 값이 재로드 후에도 동일함을 단언했습니다. 패턴 수요 저장도 강도·활성 보존을 확인했고, 규칙과 수요를 함께 편집하거나 명시적으로 규칙 반영 버튼을 누르는 동작도 확인했습니다. |
| 일반 PatternPage 최초 생성에 연속 상한 기본값 누락. 계획 §5.2, QA S27 | 최초 패턴 기본값을 ViewModel 공통 경로로 옮겨 FirstRun과 일반 PatternPage가 공유합니다. 일반 페이지에서 모닝2·미들2·나이트2·휴무2를 직접 입력해 최초 생성하고, 켬·6일·권장을 저장·재로드 후에도 확인했습니다. 페이지를 열기만 해서는 설정을 바꾸지 않습니다. |
| 동일 화면 항목 선택이 미반영 입력을 버림. 기존 이동·닫기 확인 계약, QA T01/T24의 근무자 식별 | 공통 목록 선택에도 화면 이동과 같은 확인 콜백을 사용합니다. A 이름 수정 후 B 선택 시 취소하면 A 선택·수정 입력을 유지하고, 승인하면 입력을 버리고 B를 엽니다. 두 경우 모두 확인 1회와 상단 저장·재로드 후 A/B 이름을 단언했습니다. |

기대값은 위 계획·QA 원문과 요청의 고정 값이며 제품 구현에서 기대값을 계산하지 않았습니다. UI 시험은 실제 WPF 컨트롤·선택 이벤트·상단 저장을 STA에서 실행합니다. 확인 응답은 주입한 콜백으로 시험하며 외부 OS 입력 자동화로 MessageBox를 클릭한 시험은 아닙니다. 이번 요청 3건의 미충족 항목은 없습니다.

실행 명령과 실제 결과:

```powershell
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~QaStep4RecheckTests --logger trx --results-directory artifacts/step4/qa-recheck/red
dotnet test tests/DutySetter.App.UiTests -c Release --filter FullyQualifiedName~QaStep4RecheckTests --logger trx --results-directory artifacts/step4/qa-recheck/green
dotnet test tests/DutySetter.App.UiTests -c Release --logger trx --results-directory artifacts/step4/qa-recheck/all-ui
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step4/qa-recheck/final
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
git diff --check
```

| 검증 | 실제 결과 |
|---|---|
| 새 시험 수정 전 / 수정 후 | 종료 1: 실패 5·통과 2 / 종료 0: 통과 7 |
| 전체 WPF UI 시험 | 통과 49 / 실패 0 / 건너뜀 0 |
| 전체 솔루션 시험 | **통과 439 / 실패 0 / 건너뜀 0**: Domain 164, Engine 210, Storage 16, UI 49 |
| locked restore / Release build | 종료 0 / 종료 0, 경고 0·오류 0 |
| architecture / banned API | PASS / PASS (Domain·Engine의 금지 API 음성 컴파일 시험 포함) |
| stable hash processes | 3개 벡터, 별도 2개 프로세스 일치 PASS |
| engine processes | 기본 시드 29,713바이트·명시 시드 15,183바이트, 각각 별도 2개 프로세스 일치 PASS |
| diff check | 종료 0 |

TRX 증거는 `artifacts/step4/qa-recheck/{red,green,all-ui,final}`에 있습니다. 최종 전체 시험 TRX는 `2026-12-10_02_44_43` 및 `2026-12-10_02_44_44` 접두 파일 4개입니다. 과거 절의 432개는 이전 수정 시점의 수치이며 이번 최종 수치는 439개입니다. 이번에는 패키징·PDF/xlsx 검증을 재실행하지 않았습니다. 앞 절의 외부 주입 DLL에 따른 엄격한 패키지 격리 실패 및 외부 OS UI 검증 제한은 해소됐다고 주장하지 않습니다.

최종 일반 앱 재실행: PID **22700**, 창 제목 `근무표 · 설정`, Responding=True를 확인했습니다. 실행 명령은 `dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release`입니다.

이번 변경 파일:

```text
src/DutySetter.App/MainWindow.xaml.cs
src/DutySetter.App/ViewModels/SettingsViewModel.cs
src/DutySetter.App/Views/FirstRunPage.xaml.cs
src/DutySetter.App/Views/RulesPage.xaml.cs
src/DutySetter.App/Views/SettingsPage.cs
tests/DutySetter.App.UiTests/QaStep4RecheckTests.cs
docs/step4-results.md
```
