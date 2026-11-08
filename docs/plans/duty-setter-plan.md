# duty-setter 작업 계획 (4차, 사용자 추가 요구 반영)

- 상태: `pending approval`
- 작성일: 2026-11-08, 4차 수정 2026-11-09 / 반복: 4 (3차는 Architect SOUND, Critic APPROVED. 4차 추가분은 Critic APPROVED, Architect 재검토는 거치지 않음)
- 요구사항 출처: `.omc/specs/deep-interview-duty-setter.md`
- 대상 브랜치: `develop` (현재 저장소에는 `AGENTS.md`만 있음)
- 모드: RALPLAN-DR short

**이 PC에서 확인한 환경:** .NET SDK `9.0.308`, `10.0.101` / WindowsDesktop 런타임 `10.0.1` / `dotnet new wpf` 템플릿 있음 / Python `3.14.4`, pip 있음(`openpyxl` 미설치) / Windows 11 Home, i5-13400F, 16코어 논리, 16 GB / `C:\Windows\Fonts\malgun.ttf`(13.5 MB, `EmbeddingRights=Editable`), `malgunbd.ttf` 있음 / 프린터 `Samsung CLX-6240 Series PS`, `Samsung CLX-6200 Series PS`, `Microsoft Print to PDF`, `Hancom PDF` 등록 / **Excel, LibreOffice, Inno Setup 없음**.

이 문서의 경로는 `AGENTS.md`와 `.omc/` 외에는 모두 **생성 예정(to-be-created)** 이다. 승인 전에는 구현하지 않는다.

---

## 1. Requirements Summary

윈도우 PC에서 담당자 1명이 쓰는 설치형 월별 근무표 프로그램이다. 서버와 로그인이 없고 데이터는 해당 PC에 저장한다. 제작 기술은 WPF(.NET), 근무표 하나의 최대 인원은 30명이다.

| 구성요소 | 내용 | AC |
|---|---|---|
| 입력·규칙 관리 | 근무자, 사용자 정의 근무 유형(이름·시간·색상), 배정 패턴, 규칙별 사용 여부와 필수/권장 | 1–5 |
| 스케줄 자동 생성 | "순서대로 배치" 또는 "공정성 자동 배치", 필수 불가 시 원인·날짜 안내, 이월 방식 선택 | 6–10 |
| 생성 후 검토·수정 | 달력에서 칸 수정, 위반 즉시 경고, 경고가 있어도 확정, 확정본이 이월 기준 | 11–13 |
| 양식 출력 | 달력형(기본)·사람×날짜 표, 제목·색상 변경, 인쇄·엑셀·PDF, 한글 정상, 한 달 전체 출력 | 14–16 |
| 날짜 종류·다음 날 보호 | 평일·토요일·일요일·공휴일별 근무 여부와 순번, 통합 공휴일 목록, 금지 근무 순서와 최소 휴식 시간 | 17–20 |

설계 원칙: 근무 방식은 프로그램이 정하지 않고 사용자가 설정에서 고른다.

**실제 사용 구성:** 지금은 사용자 본인의 직장에서 쓴다. 하루 단위 사람 순번으로, 평일 순번과 토요일 순번이 따로 돌고 공휴일은 근무하지 않는다. 두 순번은 독립이라 같은 사람이 금요일과 토요일에 연달아 근무할 수 있다(픽스처 F-OWN, 7.4절). 범용 설정 가능성은 원칙대로 유지하되 검증 강도는 이 용도에 맞춘다(7.5절).

**범위 제외(스펙 Non-Goals):** 팀원 로그인·팀원 직접 휴가 입력·온라인 공유 / 파트·부서를 나누어 한 번에 짜는 기능 / 여러 조직용 서비스형 배포와 계정 관리 / 기존 외부 양식 파일에 채워 넣는 기능. 서버가 없다는 제약에 따라 자동 업데이트와 실행 중 네트워크 호출도 넣지 않는다.

### 1.1 이 계획이 정한 해석

스펙이 확정하지 않아 이 계획이 정한 동작이다. 사용자 결정 사항이 아니다.

| ID | 해석 |
|---|---|
| I-1 | **패턴 형식**의 단계에는 시스템 단계 `휴무`를 둔다. 하루 단위 사람 순번은 패턴이 아니라 **대기열 형식**으로 표현한다(I-26). |
| I-2 | "나이트 등 근무별 별도 규칙"은 4종이다: 근무별 연속 상한, 근무 후 휴무 N일, 다음 날 금지 근무, 근무 가능 근무자 지정. 항목마다 `ruleId`를 갖고 개별로 켜고 끈다. **"근무 후 휴무 N일"은 해당 근무 구간이 끝난 다음 날부터 N일을 센다.** 같은 근무가 이어지는 동안에는 적용되지 않는다. |
| I-3 | `DAILY_STAFFING`이 꺼져 있을 때 공정성 배치의 수요는 그 날짜 분류의 트랙에 포함된 근무 유형별 1명이다. 패턴이 비어 있으면 모든 근무 유형 하루 1명이다. |
| I-4 | 공평 누적의 시작은 `CarryMode=EQUALIZE`를 선택한 뒤 처음 확정한 달이다. `ledgerStartMonth`로 저장한다. 이월 방식을 바꿔 다시 `EQUALIZE`로 오면 그 시점부터 다시 센다. |
| I-5 | 새 근무자의 누적값은 지표별로 현재 재직자의 최솟값에서 시작한다. 삭제된 근무자는 누적·목표 계산에서 뺀다. |
| I-6 | 확정 해제를 허용한다. 다음 달 확정본이 있으면 경고하고, 재확정 시 이후 확정본의 기준값(`baselines`)만 다시 계산한다. 이후 달의 칸은 바꾸지 않는다. |
| I-7 | 휴가로 쉬어도 패턴 위치는 달력대로 전진해 순환이 밀리지 않는다. |
| I-8 | 공정성 배치인데 `FAIRNESS`가 꺼져 있거나 켠 공평 기준이 0개이면 `CONFIG_INVALID`로 막고 설정 위치를 안내한다. |
| I-9 | `EQUALIZE`와 `CONTINUE`는 둘 다 순환 위치를 전달에서 이어 간다. 차이는 `EQUALIZE`만 근무일수 차이를 다음 달에 보정한다는 점이다. |
| I-10 | 하루 여러 근무를 켠 경우 `EQUALIZE`의 근무일수 장부는 배정 칸 수로 센다. 합계가 수요로 정해져 목표를 정수로 계산할 수 있기 때문이다. 기본값(하루 1근무)에서는 칸 수와 날짜 수가 같다. |
| I-11 | 휴가로 빠진 일수의 다음 달 보정 여부는 설정 `CorrectLeaveDaysNextMonth`로 고른다(사용자 결정). 기본은 끔이며 휴가 규칙 기본 끔과 일관된다. 끔일 때의 계산은 5.6절이다. |
| I-12 | 공정성 배치에서 `휴무` 단계의 길이는 평가하지 않는다. 쉬는 날 수는 수요가 결정하기 때문이다(5.4절). |
| I-13 | 필수 규칙을 못 지켜도 미완성 초안을 함께 돌려주어 달력 수정으로 이어 갈 수 있다. |
| I-14 | 조정을 켠 경우 근무자 교체 칸은 `Origin=Adjusted`로 남긴다. 순서·연속 일수 평가에서 제외하고 위치 복원에서는 와일드카드로 쓴다. |
| I-15 | 별도 규칙 `DAY_TRACK`을 두지 않고 평일·토요일 별도 배치는 패턴 트랙에 흡수한다. |
| I-16 | 기본값은 스케줄 기준 순서대로(순환배치), `AdjustmentEnabled` 끔, `UNAVAILABLE` 끔이다(사용자 결정). 기본 상태의 결과는 패턴과 같다. 조정을 켜면 휴가 대체나 `EQUALIZE` 보정으로 일부 칸이 달라질 수 있다. |
| I-17 | `ShortLabel`은 최대 3자이다. 약 8 mm 칸에 7pt로 잘림 없이 들어가는 길이다. |
| I-18 | 맑은 고딕 파일이 없는 PC에서는 PDF 저장을 막고 안내한다. |
| I-19 | 재직 근무자 30명을 넘는 31번째 추가는 `WorkersPage`에서 막고 안내한다. `Archived` 근무자는 30명에 세지 않는다. |
| I-20 | 트랙이 없으면 패턴 규칙은 비활성이고 시작 위치도 요구하지 않는다(5.2절). 순서대로 배치는 트랙이 필요하므로 첫 실행은 트랙과 시작 위치를 만드는 안내 단계로 이어진다. 안내에서 "패턴 없이 공정성 자동 배치"를 고를 수도 있다. |
| I-21 | 조정을 켠 순서대로 배치의 `EQUALIZE` 보정은 순환 순서를 유지하고 일부 칸의 담당자만 옮긴다(5.3절). 조정을 끄면 차이는 경고로만 표시한다. |
| I-22 | 날짜 종류 근무 기본값은 평일·토요일 근무, 일요일·공휴일 근무 안 함이다. 일요일은 사용자가 말하지 않아 근무 안 함으로 가정했다(1.2절). |
| I-23 | 금지 순서는 달력상 바로 다음 날에만 적용하고, 최소 휴식 시간은 실제 종료·시작 시각의 간격으로 계산한다. 정확히 최소 시간이면 통과이다. |
| I-24 | `SHIFT_SPECIFIC` 항목과 `MIN_REST_HOURS`의 기본 지정은 권장이다. 조정 끔 순환배치에서 경고만 남기고 막히지 않게 하기 위함이다. |
| I-26 | 트랙의 순환 형식은 두 가지이고 설정에서 고른다. **대기열**(순서 있는 근무자 목록, 트랙당 "다음 차례" 포인터 하나, 기본)과 **패턴**(근무자별 모닝3→나이트2→휴무 순환)이다. |
| I-27 | 대기열의 하루 인원은 트랙별 `PeoplePerDay`이고 기본 1명이다. N명이면 다음 N명을 차례로 뽑는다. 기본 1명은 사용자 말에서 추정한 값이다(1.2절). |
| I-28 | 휴가 규칙을 켠 대기열에서 다음 차례인 사람이 불가일이면(필수) 건너뛰고 다음 가능한 사람이 맡는다. 건너뛴 사람은 그 차례를 잃고, 포인터는 실제로 맡은 사람의 다음으로 간다. 권장이면 그대로 배정하고 경고한다. 꺼짐이면 그대로 배정한다. 이번 달 차이는 `EQUALIZE`와 휴가 보정 설정이 다룬다. |
| I-29 | 대기열 설정에서는 `MAX_CONSECUTIVE_WORK`, 금지 순서, `MIN_REST_HOURS`가 기본 꺼짐이다. 규칙은 켜면 트랙을 가리지 않고 근무자 전체에 적용한다. 금요일+토요일 연속 근무를 기본으로 허용하되, 사용자가 원하면 켜서 경고받을 수 있다. 트랙 범위 지정 기능은 두지 않는다. |
| I-30 | 대기열에 사람을 추가하면 목록 맨 뒤에 넣고 담당자가 옮길 수 있다. 포인터는 위치가 아니라 `WorkerId`를 가리키므로 순서를 바꿔도 "다음 차례인 사람"은 유지된다. 포인터가 가리키는 사람을 빼면 목록상 그다음 사람으로 옮긴다. |
| I-25 | 첫 실행의 `FAIRNESS`는 꺼짐이다. 순서대로 배치에서 매달 경고가 나오는 것을 피하고, 공정성 자동 배치로 바꾸면 4종을 켠 상태로 켜진다. |

### 1.2 승인 때 사용자에게 물을 것

1. **일요일:** 말씀하지 않아 근무 안 함으로 가정했습니다(F-OWN, I-22). 일요일에도 근무합니까?
2. **순번 하루 인원:** 평일·토요일 각각 하루 1명으로 가정했습니다(I-27). 맞습니까? 2명 이상도 지원합니다.
3. **`GATE-EXCEL` 수행 환경:** 이 PC에 Excel이 없습니다. 실제 Excel로 열어 볼 PC를 지정해 주세요.
4. **`GATE-PRINT` 프린터:** 등록된 `Samsung CLX-6240 Series PS`로 시험 인쇄해도 됩니까?

---

## 2. RALPLAN-DR 요약 (short)

### Principles
1. **설정 우선:** 근무 유형·규칙·기준을 코드에 고정하지 않는다. 소스에 특정 근무 이름 분기 0건.
2. **순수 엔진:** `DutySetter.Domain`, `DutySetter.Engine`은 `net10.0` 클래스 라이브러리로, WPF·파일·시계·전역 난수에 의존하지 않는다. 같은 입력이면 같은 출력이다.
3. **판정의 최종 권한은 `Evaluate` 하나:** 확정 결과 검사, 수정 경고, 상태 결정은 모두 `Evaluate`를 쓴다. 생성 중의 빠른 거름은 `CanAssign`(시간순 부분 배정)과 `CheckMove`(월 중간 변경)가 하고, 이들과 `Evaluate`의 일치는 속성 테스트로 보장한다(5.2절).
4. **정직한 실패:** 증명, 전수 확인, 한도 초과, 패턴 충돌을 구분해 보여 준다.
5. **출력 배치 공유:** 인쇄와 PDF는 한 경로가 아니다. 그 대신 쪽 배치 계산은 한 곳에서 하고 그리기만 나눈다.

### Decision Drivers (상위 3)
1. 프린터·PDF·엑셀에서 한글이 깨지지 않고 한 달 전체가 잘리지 않을 것 (AC 15, 16)
2. 필수 규칙 불가 시 원인 규칙과 날짜를 설명할 것 (AC 9)
3. 1인 사용 설치형을 개발자 1인 규모로 만들고 검증할 수 있을 것

### 옵션 A: 기술 스택

| | **A1. WPF (.NET 10) — 사용자 선택** | A2. Electron + React + TS | A3. Tauri 2 + React + TS |
|---|---|---|---|
| 인쇄·PDF | 인쇄는 `FixedDocument`, PDF는 별도 라이브러리. **두 경로** | 같은 Chromium 렌더러로 처리 | 인쇄는 쉽고, PDF 무대화 저장은 Rust 코드 필요 |
| 엔진 시험 | xUnit으로 UI 없이 실행 | Vitest로 UI 없이 실행 | Vitest로 UI 없이 실행 |
| 장점 | 네이티브 인쇄 API, SDK 설치됨, 앱 메모리 적음 | 인쇄·PDF 일치가 쉬움 | 설치본 작음 |
| 단점 | 출력 그리기 2벌, 달력 컨트롤 직접 구현, 화면 자동화 시험의 안정성 낮음 | 설치본 큼, 메모리 사용 많음 | Rust 미설치, WebView2 의존 |

**결정: A1.** 1차 계획은 A2를 권고했으나 **사용자가 Electron 권고 대신 WPF를 선택했다.** 그 대가는 **인쇄와 PDF가 더 이상 한 경로가 아니라는 점**이다. 대응은 6.1절의 공유 배치 모델과 두 출력의 문자열·좌표 대조 시험이다.

| 항목 | 결정 | 라이선스·근거 |
|---|---|---|
| 대상 | `net10.0` / `net10.0-windows`, win-x64. .NET 10은 LTS, 지원 종료 2028-11-14 | Microsoft 지원 정책 페이지 확인 |
| 런타임 배포 | self-contained, 폴더 게시, 트리밍 없음(SDK가 WPF 트리밍을 비활성화) | 설치본 약 60–100 MB 추정, Step 1에서 실측 |
| SDK | `global.json`에 10.0 고정. 설치된 `10.0.101`은 런타임 `10.0.1` 기반이고 최신 패치는 `10.0.14`이므로, **릴리스 빌드 전 최신 10.0 SDK로 갱신** | self-contained는 빌드 시 패치 수준이 고정됨 |
| 달력·표 화면 | WPF `Grid` 기반 사용자 정의 컨트롤, MVVM(`CommunityToolkit.Mvvm`, MIT) | |
| 인쇄 | `FixedDocument` + `FixedPage`(6.1절 프리미티브를 그림), `DocumentViewer` 미리보기(내장 인쇄 명령은 앱 인쇄 명령으로 교체), `PrintDialog.PrintDocument`. 인쇄용 배치는 대화상자가 닫힌 뒤 선택된 용지로 계산 | `FlowDocument`는 칸 고정 배치가 어려워 제외 |
| PDF | `PDFsharp` **`[6.2.4]` 정확히 고정**, `XGraphics`로 같은 프리미티브를 그림, `IFontResolver`가 `malgun.ttf` 바이트 제공, 부분 내장 | 6.2.4는 NuGet상 MIT. **NuGet의 6.5.0은 `AGPL-3.0-only`로 표시**되는데 공식 사이트·GitHub은 MIT라고 안내하여 불일치함. 올리지 않는다 |
| 엑셀 | `ClosedXML` 0.105.1 | MIT |
| 설치 | Inno Setup 6, `PrivilegesRequired=lowest`, 한국어 화면(언어 파일 포함 여부 Step 1 확인) | 상업 용도 허용 라이선스. 미설치이므로 개발 PC에 설치 |
| 한글 글꼴 | 화면·인쇄·PDF·엑셀 모두 맑은 고딕. **글꼴 파일을 재배포하지 않고** `C:\Windows\Fonts`를 사용. 파일이 없으면 PDF 저장을 막고 안내 | `EmbeddingRights=Editable`로 PDF 내장 가능 |
| 저장 | `System.Text.Json` + JSON 파일(`%LocalAppData%\DutySetter`) | 30명·12개월 1 MB 미만 예상, 네이티브 모듈 없음 |
| 시험 | xUnit, FsCheck, `PdfPig`(Apache-2.0), `FlaUI.UIA3` 5.0.0(라이선스 Step 1 확인), `openpyxl`(venv) | |

제외한 PDF·엑셀 라이브러리:
- `EPPlus` 8은 상업 조직 사용 시 유료(개발자당) 라이선스가 필요하다. 사용 조직의 성격을 모르므로 제외한다.
- `QuestPDF` Community는 연매출 USD 1,000,000 미만 조건이고 공공기관·상장사는 제외된다. 사용 직장이 미확인이라 제외한다.
- `Microsoft Print to PDF` 경유는 파일명 무대화 지정이 안정적이지 않아 기본 경로에서 제외한다.
- Step 1에서 `PDFsharp` 한글이 실패하면 QuestPDF로 전환하기 전에 사용자에게 라이선스 조건을 묻는다.

설치 도구 대안: MSIX는 서명 없이는 설치가 막혀 제외, WiX는 작성 비용이 더 커 제외.

### 옵션 B: 공정성 자동 배치 해법

"순서대로 배치"는 패턴 전개이므로 대상이 아니다(5.3절).

| | **B1. 자체 사전검사 + 백트래킹 + 지역 탐색** | B2. Google OR-Tools CP-SAT | B3. 탐욕 배정 |
|---|---|---|---|
| 패키지 | 의존성 없음 | `Google.OrTools` 9.15.6755, Apache-2.0, win-x64 네이티브, net8 호환 | 없음 |
| 불가능 증명 | 사전검사와 작은 문제의 전수 탐색만 가능 | 시간 한도 안에서 완전, `PROVEN` 범위가 더 넓음 | 불가 |
| 원인 찾기 | 규칙 제거 재시도(5.8절) | 규칙 제거 재시도, assumptions 코어까지 활용 가능. **B1보다 불리하지 않다** | 불가 |
| 규칙 구현 | `Evaluate`에 더해 `CanAssign`·`CheckMove`를 규칙마다 작성 | `Evaluate`에 더해 규칙 9종의 제약 인코딩 작성. 작성 분량은 B1과 비슷함 | `CanAssign` 재사용 |
| 재현성 | 횟수 한도로 결정적 | `max_deterministic_time`과 단일 워커 등 설정 필요 | 결정적 |
| 위험 | 큰 필수 조합에서 못 찾을 수 있음, 조정 부담 | 네이티브 DLL 크기와 저사양 PC 동작 미확인 | AC 9 미충족 |

**권고: B1, B2를 폴백으로.** B1은 규칙 인코딩을 줄여 주지 않는다. 결정 이유는 두 가지다. B2는 win-x64 네이티브 의존을 배포에 추가하고, 재현성에 필요한 단일 워커 설정에서의 성능이 이 문제 규모로 입증되지 않았다. 해의 품질과 증명 능력은 B2가 더 낫다는 점을 인정하고 아래 조건을 **측정으로 판정**한다. B3는 AC 9 미충족으로 탈락이다.

**공정성 게이트(Step 3 끝에서 판정). 기본 사용은 탐색이 없는 순서대로 배치이므로 G3·G4 실패만 조치 대상이다. G1·G2·G5는 1회 측정해 PR에 기록하고 실패는 규모 제한으로 남긴다(7.5절). B2는 G3·G4 실패, 또는 사용자가 G1·G5 규모의 공정성 배치를 실제로 필요로 할 때 구현한다.**

| ID | 픽스처 | 합격 기준 |
|---|---|---|
| G1 | F-30 | 시드 20개 모두에서 AC 8의 F-30 목표(총 ≤ 1, 주말·공휴일 ≤ 1, 유형별 ≤ 1, 시간 ≤ 10시간) 전부 달성, 필수 위반 0, 각 5초 이내 |
| G2 | F-HARD | 시드 20개 모두 필수 위반 0, 각 20초 이내. 위치 전개를 초기해로 쓰므로 탐색 능력의 증거로 삼지 않고 초기해 경로의 회귀 확인으로만 쓴다 |
| G3 | F-REST | 전수 확인 또는 솔버 증명(`EXHAUSTED` 또는 `PROVEN`), 1초 이내. `Trace`가 있으면 정체 날짜 `2026-12-03` |
| G4 | F-6 | 시드 20개 모두 AC 8 수치 달성 |
| G5 | F-TIGHT | 초기해 사용 끔, 시드 20개 모두 필수 위반 0, 각 20초 이내. **탐색 능력의 주 판정 기준** |

**진행 순서와 시간 제한(Step 3):** 공유 부분(`Evaluate`, `Precheck`, 장부, `Diagnoser`)과 기본 백트래커를 먼저 만들고, 게이트 시험을 바로 돌린 뒤, 그다음에 조정한다. B1 조정은 **작업일 2일**로 제한한다.

**G3·G4에서 B1과 B2가 모두 실패하면:** 실측값을 사용자에게 보고하고 결정을 받을 때까지 공정성 자동 배치의 출시를 보류한다. G1·G2·G5 미달은 `BUDGET` 표시와 PR의 남은 제한 사항으로 기록하며 순서대로 배치의 출시를 막지 않는다. 게이트 수치를 임의로 낮추지 않는다.

교체 범위(정확히): `IFairnessSolver`의 새 구현과 규칙 9종의 CP-SAT 인코딩을 `DutySetter.Engine.CpSat`에 추가한다. `Evaluate`, `Diagnoser`, 위치 복원, 장부, 출력, UI는 바뀌지 않는다. 다만 설치본 크기와 패키징은 다시 검증해야 한다.

---

## 3. Acceptance Criteria

### 픽스처

| ID | 내용 |
|---|---|
| F-4 | 2026-12(31일, 12-01 화). 근무자 A·B·C·D. 패턴 모닝2→미드2→나이트2→휴무2(주기 8). 시작 위치 A=모닝 1일차(위상 0), B=미드 1일차(2), C=나이트 1일차(4), D=휴무 1일차(6). 조정 끔, `CONTINUE`, 규칙 전부 끔(행에서 지정한 것만 켬). |
| F-6 | 2026-12. 근무자 W1–W6(표시 순서). 오픈 8시간, 마감 6시간, 각 하루 1명(`DAILY_STAFFING` 필수, Exact). 공휴일 12-25. 주말·공휴일 9일. 슬롯 62. |
| F-6P | F-6에 패턴 오픈2→마감2→휴무8(주기 12), 시작 위상 W1..W6 = 0,2,4,6,8,10. |
| F-REST | 2026-12. 3명. 모닝 1·나이트 1 매일(필수, Exact). 나이트 후 휴무 2일(필수), 나이트 연속 상한 1일(필수). |
| F-TIGHT | 2026-12. 12명. 모닝·미드·나이트 각 3명(하루 9명, 필수, Exact). `UNAVAILABLE`·연속 상한 6일·나이트 후 휴무 2일 필수. 패턴 규칙 끔, 초기해 사용 끔, 시작 위치 없음. 심어 둔 해: 모닝2→미드2→나이트2→휴무2, 3명씩 위상 0,2,4,6. 불가일은 그 해의 휴무일 전부(근무자별 7일 또는 8일, 합계 93일). 매일 가용 인원이 정확히 9명이고 7일 창 수용량 여유가 0이다. 위 수치는 스크립트로 검증했다. |
| F-MULTI | 2026-12. 3명. 오픈·마감 각 2명(필수, Exact). `AllowMultipleShiftsPerDay=true`, `MaxShiftsPerDay=2`. 패턴 없음. 슬롯 124. |
| F-OWN | **실제 사용 구성(대기열).** 2026-12(공휴일 12-25), 2027-01(공휴일 01-01). 기본값(순서대로, 조정 끔, `UNAVAILABLE` 끔, `CONTINUE`, 대기열 규칙 기본 꺼짐). 평일·토요일 근무, 일요일·공휴일 근무 안 함. 근무 유형 평일당직, 토요일당직(각 8시간). 평일 대기열 A→B→C→D→E, 다음 차례 A. 토요일 대기열 A→B→C→D→E, 다음 차례 D. 하루 1명. 인원·명단은 가정값이며, 사용자의 실제 값은 앱에서 입력한다. |
| F-PAT | **패턴 형식 날짜 종류 시험.** 2026-12(공휴일 12-25), 2027-01(공휴일 01-01). 기본값(순서대로, 조정 끔, `UNAVAILABLE` 끔, `CONTINUE`). 평일·토요일 근무, 일요일·공휴일 근무 안 함. 근무자 A·B·C·D. 평일 순번 모닝5→미드5→나이트5→휴무5, 시작 A=모닝 1일차(위상 0), B=미드 1일차(5), C=나이트 1일차(10), D=휴무 1일차(15). 토요일 순번 토근무1→휴무3, A→B→C→D 차례(위상 0,3,2,1). 시각 모닝 06:00–14:00, 미드 14:00–22:00, 나이트 22:00–06:00, 토근무 09:00–18:00. |
| F-NM | 2026-12. 근무자 A. 패턴 나이트1→모닝1(위상 0). 나이트 22:00–06:00, 모닝 06:00–14:00. |
| F-NMF | 2026-12. 3명. 나이트 1·모닝 1 매일(필수, Exact), 패턴 없음, 시각은 F-NM과 같음. 해가 있음(3명 순환으로 d일 나이트 W(d), 모닝 W(d+1)). |
| F-HARD | 2026-12. 12명. 모닝·미드·나이트 각 3명(필수, Exact). 패턴 모닝2→미드2→나이트2→휴무2, 위상은 3명씩 0,2,4,6(해가 존재함이 보장됨). `PATTERN_ORDER`·`PATTERN_RUN_LENGTH`·연속 상한 6일·나이트 후 휴무 2일 모두 필수. 공평 기준 4종 권장. |
| F-30 | 2026-12. 30명. 모닝 8시간·미드 8시간·나이트 10시간. 평일(22일) 모닝 8·미드 6·나이트 4, 주말·공휴일(9일) 모닝 4·미드 3·나이트 3. 슬롯 486. 근무자 i(0–29)의 불가일은 12월 `(i mod 31)+1`일과 `((i+7) mod 31)+1`일. `UNAVAILABLE`·연속 상한 6일·나이트 후 휴무 1일 필수. 패턴 규칙 끔. |

**규칙 기준선:** 픽스처와 행에 적힌 규칙만 켠다. 나머지는 끈다. F-OWN과 F-PAT는 기본값을 쓴다. 이 둘을 뺀 픽스처는 네 날짜 종류를 모두 근무로 두고 트랙 하나를 쓴다(행에서 달리 정한 경우 제외). 공정성 모드는 켠 공평 기준이 필요하므로(I-8), F-6·F-REST·F-TIGHT·F-MULTI와 AC 9의 공정성 입력은 행에서 달리 정하지 않으면 `FAIRNESS` 권장·공평 기준 4종 켬을 공통으로 쓴다. AC 9의 첫 입력은 `DAILY_STAFFING`·`UNAVAILABLE` 필수, 둘째 입력은 `DAILY_STAFFING`·`MAX_CONSECUTIVE_WORK` 필수이다.

성능 기준 PC는 개발 PC이며, 저사양 판단은 프로세스를 1코어에 고정해 측정한다.

### 입력·규칙 관리

1. 근무자 3명 추가, 1명 이름 수정, 1명 삭제 후 앱을 재시작하면 2명이 수정된 이름으로 남는다(`AppSessionTests`). 그 사이 삭제된 근무자가 있는 확정 근무표는 스냅숏 이름으로 표시된다. 재직 30명에서 31번째 추가는 막히고 안내가 나오며, `Archived` 근무자는 30명에 세지 않는다.
2. 설정 A(오픈·마감)와 B(모닝·미드·나이트), 한글 20자 이름, 시간(0.5 단위, 0 초과 24 이하), 색상, 짧은 표시(최대 3자)가 저장·재시작 후 복원된다. 소스에 해당 이름 분기 0건.
3. 패턴 설정의 효과(재시작 후 설정 유지 포함):

| 설정 | 픽스처·모드 | 기대 결과 |
|---|---|---|
| 순서·연속 일수 | F-4 순서대로 | AC 7의 값 |
| 단계 연속 일수를 3일로 변경 | F-4의 모닝을 3일로(주기 9), 순서대로 | A는 12-01–03 모닝, 12-04–05 미드 |
| 평일·토요일 별도 트랙 | 평일 트랙 오픈1→휴무1(A 위상 0), 토요일 트랙 마감1→휴무1(A 위상 0), 일요일·공휴일 근무 끔, 2026-12, 공휴일 12-25, 순서대로 | A는 12-01(화) 오픈, 12-02 휴무, 12-03 오픈, 12-04 휴무, 12-05(토) 마감, 12-07(월) 오픈, 12-12(토) 휴무. 일요일과 12-25 배정 0 |
| 나이트 후 휴무 3일(필수) | F-4 순서대로 | `PATTERN_CONFLICT`, 해당 `ruleId` 위반 총 14건(A 3, B 4, C 4, D 3), A 첫 위반 12-09 |
| 같은 규칙 권장 | F-4 순서대로 | `OK_WITH_WARNINGS`, 14건, 칸 내용은 필수일 때와 같음 |
| 같은 규칙 꺼짐 또는 휴무 2일 | F-4 순서대로 | `OK`, 0건 |

4. 토글 4개:

| 토글 | 픽스처·모드 | 켬 기대 | 끔 기대 |
|---|---|---|---|
| `DAILY_STAFFING`(권장, Exact) | F-4 모닝 필요 2명·미드 1명·나이트 1명, 순서대로 | 부족 날짜 31일 위반, `OK_WITH_WARNINGS` | 0건, `OK` |
| `FAIRNESS`(권장, 총 횟수 허용 0) | F-4 순서대로 | 총 횟수 편차 1 위반 1건 | 0건, `OK` |
| `UNAVAILABLE`(필수) | F-4 + A의 12-03 휴가, 순서대로 | A 12-03 `LeaveBlank`, 해당 규칙 위반 0 | A 12-03 미드 유지 |
| `MAX_CONSECUTIVE_WORK`(권장, 5일) | F-4 순서대로 | 13건(A 4, B·C·D 각 3), A 첫 날짜 12-06 | 0건, `OK` |

5. 필수/권장 차이(규칙 9종 각각 동일 형식의 `RuleSeverityMatrixTests`):

| 규칙 | 픽스처·모드 | 필수 기대 | 권장 기대 |
|---|---|---|---|
| `DAILY_STAFFING` | F-4 모닝 필요 2, 순서대로 | `PATTERN_CONFLICT` | `OK_WITH_WARNINGS` |
| `FAIRNESS` | F-6 총 횟수 허용 0, 공정성 | `INFEASIBLE`, `PROVEN`(62÷6 나머지 있음) | `OK_WITH_WARNINGS` |
| `UNAVAILABLE` | F-4 + 휴가, 순서대로, `DAILY_STAFFING` 필수 | 칸 `LeaveBlank`, 필요 인원 충돌로 `PATTERN_CONFLICT` | 근무 유지, 위반 1건 |
| `MAX_CONSECUTIVE_WORK` | F-4 상한 5, 순서대로 | `PATTERN_CONFLICT` | `OK_WITH_WARNINGS` |
| `PATTERN_ORDER` | F-6P 공정성 | 위반 0 | 표시 건수 = `Evaluate` 건수 |
| `PATTERN_RUN_LENGTH` | F-6P 공정성 | 위반 0 | 표시 건수 = `Evaluate` 건수 |
| `SHIFT_SPECIFIC` | F-4 나이트 후 휴무 3일, 순서대로 | `PATTERN_CONFLICT` 14건 | `OK_WITH_WARNINGS` 14건 |
| `MIN_REST_HOURS` | F-NM 최소 11시간, 순서대로 | `PATTERN_CONFLICT` 15건 | `OK_WITH_WARNINGS` 15건 |
| `DAY_BALANCE` | F-4 `EQUALIZE`, 조정 끔, 12월 확정 후 2027-01, 순서대로, 누적 허용 1 | `PATTERN_CONFLICT`, 누적 48·46·46·46로 위반 1건 | `OK_WITH_WARNINGS`, 위반 1건 |

### 스케줄 자동 생성

6. 2026-02(28일), 2028-02(29일), 2026-04(30일), 2026-12(31일)에서 결과가 해당 월의 모든 날짜를 포함하고 다른 달은 0건이다. F-30 5초 이내.

   첫 실행, 기본 경로, 조정 경로, 하루 근무 수:

| 입력 | 모드 | 기대 결과 |
|---|---|---|
| 첫 실행 기본값 | 순서대로(기본) | 안내가 근무자 → 근무 유형 → 날짜 종류 → 순번(기본 대기열)·다음 차례 순서로 진행. 미완료 단계가 있으면 생성 버튼에 빠진 단계 이름과 바로가기 표시 |
| 안내로 F-OWN 입력 완료 | 순서대로(기본) | 생성 활성, 결과는 7.4절 값, `OK` |
| 안내에서 "패턴 없이 공정성 자동 배치" 선택, 근무자 3명, 근무 유형 2개(각 8시간), 2026-12 | 공정성 | 시작 위치 입력 없음, 근무하는 날짜 종류의 날마다 유형별 1명, `FAIRNESS` 4종 켬, `OK` |
| F-4 + A의 12-03 휴가, 기본값(휴가 끔, 조정 끔) | 순서대로 | A 12-03 미드 유지, `OK` |
| F-4 + A의 12-03 휴가, `UNAVAILABLE`·`DAILY_STAFFING` 필수, 조정 켬(비기본) | 순서대로 | A `LeaveBlank`, C가 미드 `Shift` `Origin=Adjusted`(그날 유일한 휴무자), `OK` |
| 위와 같고 C도 12-03 휴가(비기본) | 순서대로 | 12-03 미드 `Unfilled`, `DAILY_STAFFING` 위반, `PATTERN_CONFLICT` |
| 설정에서 트랙을 모두 지움 | 순서대로 | 생성 영역에 패턴 설정 바로가기. 엔진 호출 시 `CONFIG_INVALID` |
| 근무하는 날짜 종류가 어느 트랙에도 없음 | 순서대로 | 해당 날짜 종류를 안내하고 `CONFIG_INVALID` |
| F-6 (`AllowMultipleShiftsPerDay=false`) | 공정성 | 모든 (날짜, 근무자)의 `Shift` 칸 ≤ 1 |
| F-MULTI에서 허용 끔 | 공정성 | `INFEASIBLE` `PROVEN`, `2026-12-01`, 수요 4 > 수용 3 |
| F-MULTI | 공정성 | 모든 (날짜, 근무자) ≤ 2, 총 근무 횟수 최대−최소 ≤ 1 |
| F-6 초안에서 W1의 12-10에 둘째 근무를 수동 추가(허용 끔) | 수정 | 칸과 규칙 경고가 나오고, 확인 후 확정 가능 |
7. F-4 순서대로: A는 12-01·02 모닝, 03·04 미드, 05·06 나이트, 07·08 휴무, 09·10 모닝. 12-31은 A 휴무, B 모닝, C 미드, D 나이트. 월 근무 일수 A 24, B·C·D 23. 패턴과 다른 칸 0개.
8. F-6 공정성, 4개 기준 켬, `CONTINUE`: 총 근무 최대−최소 ≤ 1, 주말·공휴일 ≤ 1, 유형별 ≤ 1, 시간 ≤ 8시간. 기준을 하나씩 끈 4개 경우에도 생성되고 끈 기준은 목적에 들어가지 않는다.
   - F-6P 패턴 필수: 패턴 위반 0, 필요 인원 위반 0, 첫 근무 구간은 시작 위상과 이어짐, 총 근무 편차 ≤ 4(고정 위상 전개의 구조적 편차가 4이므로 상한).
   - F-6P 패턴 권장: 공평 수치는 위 기준을 만족하고, 어긴 건마다 규칙명·날짜가 표시되며 건수가 `Evaluate`와 일치한다.
   - F-30: 총 ≤ 1, 주말·공휴일 ≤ 1, 유형별 ≤ 1, 시간 ≤ 10시간, 필수 위반 0, 5초 이내, 1코어 고정 시 15초 이내.
9. 필수 불가 보고:

| 입력 | 모드 | 상태·등급 | 규칙 | 날짜·내용 |
|---|---|---|---|---|
| 3명, 모닝·나이트 각 1명, 12-15에 2명 휴가 | 공정성 | `INFEASIBLE` `PROVEN` | `DAILY_STAFFING`+휴가 사실 | `2026-12-15`, "필요 2명, 가능 1명" |
| 5명, 매일 5명, 연속 상한 5일 필수 | 공정성 | `INFEASIBLE` `PROVEN` | `MAX_CONSECUTIVE_WORK` | 첫 창 `2026-12-01`–`12-06`, 수요 30 > 수용 25 |
| F-REST | 공정성 | `INFEASIBLE`, `EXHAUSTED` 또는 솔버 증명 `PROVEN` | 나이트 후 휴무의 `ruleId`와 나이트 연속 상한의 `ruleId` | 둘 중 어느 하나를 빼도 해결되므로 둘 다 안내. 필요 인원(`DAILY_STAFFING`)은 근무 현실을 나타내는 입력이므로 완화 제안에서 제외한다. `Trace`가 있으면 탐색 정체일 `2026-12-03`(원인으로 표기하지 않음) |
| F-30 + 백트래킹 한도 10 노드 | 공정성 | `INFEASIBLE` `BUDGET` | 제외 사유 상위 규칙 | "불가능이 증명된 것은 아님" 표시 |
| F-4 + A 12-03 휴가, 조정 끔, 인원 필수 | 순서대로 | `PATTERN_CONFLICT` | `DAILY_STAFFING` | `2026-12-03`, 미드 1명 부족 |
| F-6 `FAIRNESS` 필수, 근무 시간 기준만 켬, 허용 1시간(시간이 모두 짝수이므로 전원 동일해야 하나 434÷6은 정수가 아님) | 공정성 | `INFEASIBLE` `BUDGET` | `FAIRNESS` | 월 범위, 최대·최소 근무자와 수치 |

    실패 보고는 F-30 규모에서 15초 이내이며, 휴가 사실에 대해서는 "규칙을 끄세요" 안내가 0건이다.

10. 이월 방식(모두 `CarryForwardTests`):
    - **첫 달:** 순서대로, 또는 공정성이면서 패턴 규칙이 하나라도 켜진 경우에만 시작 위치 입력 전 생성이 막힌다. 패턴 규칙이 꺼진 공정성은 입력 없이 생성된다.
    - **`CONTINUE` + 순서대로:** F-4 12월 확정 후 2027-01-01은 A 휴무 2일차, B 모닝 2일차, C 미드 2일차, D 나이트 2일차. 1월 일수는 A 24, B·C·D 23이고 보정 없음(누적 48, 46, 46, 46).
    - **`CONTINUE` + 12-31 휴가:** F-4에서 B의 12-31 휴가(`LeaveBlank`, 모닝 예정)를 포함해 확정하면 2027-01-01 B는 모닝 2일차이다. 저장 위치를 지운 경우에도 위상 대조로 같은 답이 나온다. `ambiguous`는 저장 위치가 없을 때만 해당한다. 저장 위치가 없고 마지막 주기 전체가 휴가이면 `ambiguous`가 되어 입력 폼이 뜬다. 저장 위치가 있으면 전부 와일드카드여도 그 값을 채택한다.
    - **`EQUALIZE` + 순서대로(조정 켬, F-4 연속 확정):**

| 월 | 일수 | 패턴 그대로 A·B·C·D | 보정 후 A·B·C·D | 누적 A·B·C·D |
|---|---|---|---|---|
| 2026-12 | 31 | 24, 23, 23, 23 | 24, 23, 23, 23 | 24, 23, 23, 23 |
| 2027-01 | 31 | 24, 23, 23, 23 | 22, 24, 24, 23 | 46, 47, 47, 46 |
| 2027-02 | 28 | 20, 22, 22, 20 | 22, 20, 20, 22 | 68, 67, 67, 68 |
| 2027-03 | 31 | 23, 23, 23, 24 | 23, 24, 24, 22 | 91, 91, 91, 90 |
| 2027-04 | 30 | 23, 22, 22, 23 | 22, 22, 22, 24 | 113, 113, 113, 114 |
| 2027-05 | 31 | 24, 23, 23, 23 | 24, 24, 23, 22 | 137, 137, 136, 136 |

      각 달 필요 인원 위반 0, 패턴과 다른 칸은 옮긴 쌍의 칸뿐, 누적 최대−최소 ≤ 1. 조정 끔이면 패턴 그대로이고 차이는 `DAY_BALANCE` 경고로만 표시된다.
    - **`EQUALIZE` + 공정성(F-6 연속 확정):**

| 월 | 슬롯 | W1–W6 목표·실제 일수 | 누적 |
|---|---|---|---|
| 2026-12 | 62 | 11, 11, 10, 10, 10, 10 | 11, 11, 10, 10, 10, 10 |
| 2027-01 | 62 | 9, 9, 11, 11, 11, 11 | 20, 20, 21, 21, 21, 21 |
| 2027-02 | 56 | 10, 10, 9, 9, 9, 9 | 30, 30, 30, 30, 30, 30 |
| 2027-03 | 62 | 11, 11, 10, 10, 10, 10 | 41, 41, 40, 40, 40, 40 |
| 2027-04 | 60 | 9, 9, 11, 11, 10, 10 | 50, 50, 51, 51, 50, 50 |
| 2027-05 | 62 | 11, 11, 9, 9, 11, 11 | 61, 61, 60, 60, 61, 61 |

    - **조정이 필수 규칙을 깨지 않음(F-4 12월 확정 후 2027-01, `EQUALIZE`, 조정 켬, 순서대로):**

| 필수 규칙 | 기대 이동 | 2027-01 A·B·C·D | 필수 위반 | 비고 |
|---|---|---|---|---|
| 나이트 후 휴무 2일 + 연속 상한 6일 | 0건 | 24, 23, 23, 23 | 0 | 휴무일이 모두 휴무 규칙 안이라 옮길 칸이 없음. 누적 48·46·46·46으로 `DAY_BALANCE` 권장 경고 1건 |
| 나이트 후 휴무 1일 + 연속 상한 7일 | 2건(B 01-31 나이트, C 01-29 미드) | 22, 24, 24, 23 | 0 | |
| 첫째 행에 더해 A 12-03 휴가, 2026-12 생성, `DAILY_STAFFING` 필수 | 대체 0건 | | 휴무·연속 위반 0 | C는 나이트 뒤 휴무 기간이라 대체 불가. 12-03 미드 `Unfilled`, 필요 인원 위반만 있어 `PATTERN_CONFLICT` |

    - **휴가 보정 설정(I-11, F-6 `EQUALIZE`, `UNAVAILABLE` 필수, W6의 12월 전일 휴가, 2026-12 실제 일수 W1–W6 = 13, 13, 12, 12, 12, 0):**

| `CorrectLeaveDaysNextMonth` | W6 12월 크레딧 | 2027-01 목표 W1–W6 | 장부 누적 W1–W6 | 실제 누적 W1–W6 |
|---|---|---|---|---|
| 켬 | 없음 | 7, 7, 9, 9, 9, 21 | 20, 20, 21, 21, 21, 21 | 20, 20, 21, 21, 21, 21 |
| 끔(기본) | 10 | 9, 9, 11, 10, 10, 13 | 22, 22, 23, 22, 22, 23 | 22, 22, 23, 22, 22, 13 |

    - **F-OWN `CONTINUE` 두 대기열 이어 가기:** 12월 확정 후 2027-01의 평일 첫 근무는 01-04 C, 토요일 첫 근무는 01-02 C. 값은 7.4절.
    - **대기열 첫 달:** 다음 차례를 트랙별로 한 명 고르면 생성된다(첫 사람으로 미리 채움). 근무자별 위치 입력은 없다.
    - **대기열 변경(F-OWN 12월 확정 후):**

| 변경 | 기대 |
|---|---|
| 평일 목록에 F 추가(맨 뒤) | 01-04 C 그대로, 입력 요구 없음 |
| 평일 순서를 C→A→B→D→E로 변경 | 다음 차례 C 유지, 01-05 A |
| 다음 차례인 C를 평일 목록에서 제거 | 다음 차례 D, 01-04 D, 안내 표시 |
| 12-31(말일) 담당을 B에서 E로 수동 수정 후 확정 | 저장 포인터와 불일치, 폼에 E의 다음인 A를 채워 담당자 확인 후 생성 |

    - **대기열 `EQUALIZE`(F-OWN, 12월 일수 A 6, B 6, C 4, D 5, E 5, 2027-01 패턴 그대로 각 5):** 조정 켬이면 목표 4, 4, 7, 5, 5, 같은 대기열 안에서 칸 2개 이동, 누적 10, 10, 11, 10, 10, 포인터는 그대로. 조정 끔이면 배정 변경 없이 누적 11, 11, 9, 10, 10으로 `DAY_BALANCE` 권장 경고 1건.
    - 장부(`baselines`)는 재시작 후 유지되고, 확정 해제 후 재확정하면 이후 달 기준이 다시 계산된다.

### 생성 후 검토·수정

11. 달력형과 사람×날짜 표에서 각각 칸의 근무자와 근무 유형을 바꾸면 저장되고 재시작 후 유지된다. 수정 칸은 `Origin=Manual`이다.
12. 불가일 배정, 연속 상한 초과, 필요 인원 부족 수정 각 1건 후 F-30에서 200 ms 이내에 칸 표시와 규칙명이 나타난다. 부족은 해당 날짜의 그 근무 유형 슬롯(`Violation.Cells`)에 표시된다. 꺼진 규칙은 경고 없음. 되돌리면 경고가 사라진다.
13. 위반 3건이 남은 근무표를 확인 대화상자 1회로 확정한다. 재시작 후 `confirmed`와 위반 표시가 유지되고, 이후 설정·이름·색상을 바꿔도 확정본 표시와 보관 위반은 변하지 않으며, 다음 달 이월이 수정본을 기준으로 시작한다.

### 양식 출력

14. 기본은 달력형이고 사람×날짜 표로 전환된다. `OutputPage`에서 제목과 색상을 바꾸면 미리보기·XPS·PDF·엑셀에 반영되고 재시작 후 유지된다(PDF는 색상 연산자 또는 렌더 픽셀, 엑셀은 셀 fill).
15. 두 형태 각각 인쇄, `.xlsx`, `.pdf`가 된다. XPS 파일, PDF, xlsx 총 6개 산출물을 자동 검사하고, 저장 경로에 한글이 있어도 성공한다.
16. 다음을 만족한다.

| 입력 | 형식 | 기대 |
|---|---|---|
| 한글 10자 이름 30명, 31일, 사람×날짜 | PDF·인쇄 | A4 가로 1쪽, 모든 이름·날짜 포함, `�` 0개 |
| 2026-08(6주), 칸당 6명 | 달력형 PDF·인쇄 | A4 가로 1쪽 |
| F-30 평일 18명, 3자 이름 | 달력형 PDF·인쇄 | 2쪽 이하, 누락 0 |
| 칸당 24명, 10자 이름 | 달력형 PDF·인쇄 | 글꼴 7pt까지 축소 후 주 단위로 다음 쪽, 누락 0, 잘린 프리미티브 0 |
| 20자 근무 유형, 짧은 표시 3자 | 사람×날짜 | 칸에는 짧은 표시, 범례에 전체 이름 |
| F-MULTI | 사람×날짜 | 칸에 짧은 표시 2줄, A4 가로 1쪽, 지표는 칸 수 기준 |
| 위 입력 | 엑셀 | 맑은 고딕, 사람×날짜는 `fitToWidth=1`·`fitToHeight=1`, 달력은 6.2절 규칙, 값 누락 0 |

### 날짜 종류와 다음 날 보호

17. 날짜 종류별 근무 여부(기준: F-OWN 2026-12). 근무하지 않는 종류는 배정 0이고 포인터가 전진하지 않는다.

| 변경 | 기대 |
|---|---|
| 기본(F-OWN) | 일요일·12-25 배정 0, 평일 대기열 22회 전진, 토요일 대기열 4회 전진 |
| 평일 근무 끔 | 평일 배정 0, 토요일 결과는 기본과 같음, 평일 다음 차례 A 유지 |
| 토요일 근무 끔 | 토요일 배정 0, 평일 결과는 기본과 같음, 토요일 다음 차례 D 유지 |
| 일요일 근무 켬, 일요일을 토요일 대기열에 포함 | 12-05 D, 12-06 E, 12-12 A, 12-13 B, 12-19 C, 12-20 D, 12-26 E, 12-27 A, 다음 차례 B |
| 공휴일 근무 켬, 공휴일을 평일 대기열에 포함 | 12-24 C, 12-25 D, 12-28 E, 12-31 C, 평일 23회 전진, 다음 차례 D |

18. 평일과 토요일 순번(F-OWN): 평일 12-01 A, 12-02 B, 12-03 C, 12-04 D, 12-07 E. 토요일 12-05 D, 12-12 E, 12-19 A, 12-26 B. 금요일 공휴일 12-25는 평일 포인터를 전진시키지 않아 12-24 C 다음은 12-28 D이다. 토요일은 평일 포인터를, 평일은 토요일 포인터를 전진시키지 않는다. 패턴 형식도 같은 규칙이다(F-PAT: 토근무 12-05 A, 12-12 B, 12-19 C, 12-26 D).
19. 회사 공휴일 추가(F-OWN + `HolidaysPage`에서 2026-12-24 추가): 12-24 배정 0, 평일 21회 전진, 12-23 B 다음은 12-28 C, 12-29 D, 12-30 E, 12-31 A, 다음 차례 B. 토요일 12-26은 B 그대로. 공휴일은 목록 하나이며 별도 날짜 종류를 만들지 않는다. 삭제하면 원래 결과로 돌아간다.
20. 금지 순서와 최소 휴식 시간:

| 입력 | 지정 | 기대 |
|---|---|---|
| F-PAT + 금지 순서 나이트→토근무 | 권장(기본 지정) | 순번 유지, B의 12-12 토근무 칸 경고 1건, `OK_WITH_WARNINGS` |
| F-PAT + `MIN_REST_HOURS` 11시간 | 권장(기본 지정) | 순번 유지, B 12-12 위반 1건, 간격 3시간 표시, `OK_WITH_WARNINGS` |
| 두 규칙을 함께 켬 | 권장 | 같은 칸에 `ruleId`가 다른 경고 2건 |
| F-PAT 2027-01(`CONTINUE`), 두 규칙 권장 | 권장 | 규칙별 2건: B 01-09, D 01-23 |
| F-PAT 두 규칙 꺼짐 | 꺼짐 | 위반 0, `OK` |
| F-NM, 금지 순서 나이트→모닝 | 필수 / 권장 / 꺼짐 | `PATTERN_CONFLICT` 15건(12-02부터 짝수일) / `OK_WITH_WARNINGS` 15건 / `OK` 0건. 칸 내용은 모두 같음 |
| F-NM, `MIN_REST_HOURS` 11시간 | 권장 | 15건, 간격 0시간(자정 넘긴 종료 처리 확인) |
| F-NM 2027-01, 12월 확정 있음 | 권장 | 16건, 첫 위반 `2027-01-01`(월 경계) |
| F-NM 2027-01, 확정 없음, 01-01이 모닝이 되도록 위치 지정 | 권장 | 15건, `2027-01-01` 위반 없음 |
| 미드 14:00–22:00 다음 날 모닝 06:00, 최소 8시간 / 9시간 | 권장 | 간격 8시간. 위반 0 / 위반 1 |
| F-NMF + 금지 순서 나이트→모닝 필수 + `MIN_REST_HOURS` 11시간 필수 | 필수, 공정성 | 두 규칙 위반 0 |
| `MIN_REST_HOURS` 켬, 사용 중인 근무 유형에 시각 없음 | | `CONFIG_INVALID`, 해당 유형 안내 |

    **대기열의 금요일+토요일 연속 근무(F-OWN):**

| 입력 | 기대 |
|---|---|
| 기본 설정, D가 12-04(금)과 12-05(토)에 근무 | 두 날 모두 D 배정, 위반·경고 0, `OK` |
| 기본 설정, 2027-01 B가 01-29(금)과 01-30(토)에 근무 | 위반·경고 0, `OK` |
| `MAX_CONSECUTIVE_WORK` 1일 권장을 사용자가 켬 | 배정 동일, D 12-05 위반 1건, `OK_WITH_WARNINGS` |
| 금지 순서 평일당직→토요일당직 권장을 사용자가 켬 | 배정 동일, D 12-05 경고 1건, `OK_WITH_WARNINGS` |
| `UNAVAILABLE` 필수, B의 12-02 휴가 | 12-02 C, 12-03 D, 12-04 E, 12-31 C, 평일 다음 차례 D, B 5일(I-28) |
| `PeoplePerDay=2` | 12-01 A·B, 12-02 C·D, 12-03 E·A, 토요일 12-05 D·E, 평일 다음 차례 E, 토요일 다음 차례 B |
| 대기열 1명뿐이고 그 사람이 12-02 휴가(`UNAVAILABLE` 필수) | 12-02 `Unfilled`, 포인터 그대로, `PATTERN_CONFLICT` |
| 근무자 수보다 큰 `PeoplePerDay` | `CONFIG_INVALID` |

---

## 4. Implementation Steps

모든 경로는 **[생성 예정]** 이다.

### Step 1. 골격과 고위험 증명
- 파일: `DutySetter.sln`, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.gitignore`, `src/DutySetter.Domain/DutySetter.Domain.csproj`, `src/DutySetter.Engine/DutySetter.Engine.csproj`, `src/DutySetter.Output/DutySetter.Output.csproj`, `src/DutySetter.Storage/DutySetter.Storage.csproj`, `src/DutySetter.App/DutySetter.App.csproj`, `src/DutySetter.App/App.xaml`, `src/DutySetter.App/MainWindow.xaml`, `src/DutySetter.App/SelfTest/PackagedSelfTest.cs`, `src/DutySetter.Output/Pdf/MalgunFontResolver.cs`, `installer/duty-setter.iss`, `tests/tools/requirements.txt`, `tests/tools/verify_xlsx.py`, `THIRD-PARTY-NOTICES.md`
- `.gitignore`에 `bin/`, `obj/`, `publish/`, `.venv/`, `.omc/`. `.omc/` 기존 파일은 건드리지 않는다.
- `Domain`·`Engine`에 `Microsoft.CodeAnalysis.BannedApiAnalyzers`를 적용해 `DateTime.Now`, `DateTime.UtcNow`, `Random`, `System.IO.File`을 금지한다. 프로젝트 참조 허용 목록을 아키텍처 시험으로 고정한다.
- **완료 기준(모두 설치본에서):** 설치된 앱은 `--self-test` 실행 시 **산출물만 기록**하고, 검증은 설치본 밖의 시험 도구가 한다. 따라서 `PdfPig`, `openpyxl` 등 시험 의존성은 설치본에 들어가지 않는다.
  1. 한글 샘플 표 `FixedDocument` 미리보기와 XPS 저장
  2. `PDFsharp`로 한글 PDF 저장(외부에서 `PdfPig`로 문자열 일치 및 글꼴 내장 확인)
  3. `ClosedXML`로 `.xlsx` 저장(외부에서 `openpyxl`로 값·글꼴 확인)
  4. 임시 생성 작업(`Task.Run`, 취소 포함)을 돌리는 동안 Dispatcher 하트비트 최대 간격 200 ms 미만
  - 한글 경로 설치·실행, 로드 모듈이 설치 폴더 안에 있음을 확인, 설치본 크기 기록. 게시된 패키지별 라이선스를 nuspec에서 확인하고 `THIRD-PARTY-NOTICES.md`에 기록.

### Step 2. 도메인 모델과 규칙
- 파일: `src/DutySetter.Domain/Model/*.cs`(`Settings`, `Worker`, `ShiftType`, `PatternTrack`, `RosterCell`, `ConfirmedRoster`, `StartPositions`, `FairnessBaseline`), `Calendar/DayClassifier.cs`, `Holidays/holidays-kr.json`, `Holidays/HolidayCatalog.cs`, `Rules/IRule.cs`, `Rules/EvaluationContext.cs`, `Rules/StaffingRule.cs`, `Rules/FairnessRule.cs`, `Rules/UnavailableRule.cs`, `Rules/MaxConsecutiveRule.cs`, `Rules/PatternOrderRule.cs`, `Rules/PatternRunLengthRule.cs`, `Rules/ShiftSpecificRules.cs`, `Rules/DayBalanceRule.cs`, `Rules/MinRestHoursRule.cs`, `Rules/RosterEvaluator.cs`, `Metrics/FairnessMetrics.cs`, `Validation/SettingsValidator.cs`, `Defaults/DefaultSettings.cs`
- 시험: `tests/DutySetter.Domain.Tests/`, 픽스처 `tests/DutySetter.TestFixtures/`
- **완료 기준:** 규칙별 `Evaluate`와 `CanAssign` 단위 시험, 5.2절 속성 시험 FsCheck 500건, 윤년, 주 시작일, 하루 여러 근무 지표 통과. `RosterEvaluator` 1회 F-30 50 ms 이내.

### Step 3. 생성 엔진
- 파일: `src/DutySetter.Engine/Generator.cs`, `Ports/IFairnessSolver.cs`, `Sequential/SequentialExpander.cs`, `Sequential/QueueExpander.cs`, `Sequential/Adjuster.cs`, `Carry/PositionRecovery.cs`, `Carry/BalanceLedger.cs`, `Diagnosis/Precheck.cs`, `Fairness/BacktrackingSolver.cs`, `Fairness/LocalSearch.cs`, `Fairness/Objective.cs`, `Fairness/ObjectiveState.cs`, `Diagnosis/Diagnoser.cs`, `Prng.cs`
- 시험: `tests/DutySetter.Engine.Tests/`(`SequentialTests`, `CarryForwardTests`, `PositionRecoveryTests`, `FairnessTests`, `InfeasibleTests`, `RuleSeverityMatrixTests`, `DeterminismTests`, `PerformanceTests`, `SolverGateTests`, `QueueTests`, `DayClassTests`, `RestRuleTests`, `OwnUseTests`)
- 순서: 공유 부분과 기본 백트래커 → 게이트 G1–G5 1차 실행 → 조정(작업일 2일 제한) → 최종 판정.
- **완료 기준:** AC 3–10의 엔진 수준 시험 통과, 게이트 G1–G5 결과 기록(G3·G4 실패 시에만 `DutySetter.Engine.CpSat` 구현 후 재판정), WPF 없이 `dotnet test`로 실행.

### Step 4. 저장소와 설정 화면
- 파일: `src/DutySetter.Storage/JsonStore.cs`, `Migrations/SchemaMigrator.cs`, `src/DutySetter.App/ViewModels/*`, `Views/FirstRunPage.xaml`, `Views/WorkersPage.xaml`, `Views/ShiftTypesPage.xaml`, `Views/DayClassesPage.xaml`, `Views/PatternPage.xaml`, `Views/QueueEditor.xaml`, `Views/RulesPage.xaml`, `Views/SchedulePolicyPage.xaml`, `Views/HolidaysPage.xaml`
- 시험: `tests/DutySetter.Storage.Tests/`, `tests/DutySetter.App.UiTests/AppSessionTests.cs`, `SettingsFlowTests.cs`
- 저장: 임시 파일 `FileStream.Flush(true)` 후 `File.Replace`, 잠금 시 100 ms 간격 5회 재시도, 직전본 `.bak`. `schemaVersion` 1과 마이그레이션 진입점을 둔다. 더 높은 버전 파일은 읽기 전용으로 안내한다.
- 첫 실행 안내(`FirstRunPage`): 근무자 → 근무 유형(시각 입력 가능) → 날짜 종류(기본 평일·토요일 근무) → 순번 만들기(기본 대기열: 평일 목록, 토요일 목록) → 다음 차례 고르기 순서로 진행한다. 패턴 형식을 고르면 근무자별 시작 위치를 입력한다. 대기열 규칙 기본값(I-29)은 여기서 정해진다. "패턴 없이 공정성 자동 배치" 분기를 제공한다.
- **완료 기준:** AC 1–5 UI 시험 통과. 저장 중 예외·잠금 시험에서 직전 데이터 보존. 한글 경로 저장·재시작 통과.

### Step 5. 생성 흐름, 달력 검토·수정, 확정
- 파일: `src/DutySetter.App/Views/GeneratePage.xaml`, `Views/RosterPage.xaml`, `Controls/CalendarGrid.cs`, `Controls/PersonDayGrid.cs`, `Controls/CellEditorPopup.xaml`, `Views/ViolationPanel.xaml`, `Views/InfeasibleReportView.xaml`, `Views/StartPositionForm.xaml`, `ViewModels/RosterViewModel.cs`
- 시드 기본값은 `yearMonth`와 `settingsVersion`의 안정 해시이고, "다른 결과로 다시 생성"은 저장된 시드에 1을 더한다. 생성은 `Task.Run`, `CancellationToken`(1024 노드마다 확인), 진행 표시와 취소 버튼을 갖는다. 취소 결과는 저장하지 않는다.
- 초안·확정본 덮어쓰기 확인, 확정 해제 경고.
- 사용자 정의 격자 `CalendarGrid`, `PersonDayGrid`에 `AutomationPeer`와 칸별 `AutomationId`(`날짜_근무자_유형`)를 구현해 FlaUI가 칸을 찾을 수 있게 한다.
- 시험: `tests/DutySetter.App.UiTests/GenerateFlowTests.cs`, `EditConfirmTests.cs`
- **완료 기준:** AC 6–13 화면 시험 통과. 생성 중 Dispatcher 간격 200 ms 미만, 취소 1초 이내.

### Step 6. 출력과 설치본 완성
- 파일: `src/DutySetter.Output/OutputModel.cs`, `Layout/PageLayouter.cs`, `Layout/TextFitter.cs`, `Pdf/PdfRenderer.cs`, `Excel/ExcelWriter.cs`, `src/DutySetter.App/Printing/FixedDocumentRenderer.cs`, `Views/OutputPage.xaml`, `README.md`
- 시험: `tests/DutySetter.Output.Tests/`, `tests/DutySetter.App.UiTests/OutputFlowTests.cs`, `tests/tools/verify_xlsx.py`
- **완료 기준:** AC 14–16 자동 시험 통과, 7.2·7.3절 게이트 결과를 PR에 기록.

| AC | Step | 주요 검증 |
|---|---|---|
| 1–5 | 2, 3, 4 | Domain·Engine 시험, `SettingsFlowTests` |
| 6–10 | 3, 5 | Engine 시험, `GenerateFlowTests` |
| 11–13 | 2, 5 | `EditConfirmTests` |
| 14–16 | 1, 6 | Output 시험, `verify_xlsx.py`, 게이트 |
| 17–20 | 2, 3, 4 | `DayClassTests`, `RestRuleTests`, `QueueTests`, `OwnUseTests` |

---

## 5. 생성 엔진 설계

### 5.1 타입과 경계

ID는 모두 영구 GUID 문자열이다. 이름 변경은 ID에 영향을 주지 않는다.

```csharp
record Worker(string Id, string Name, int DisplayOrder, bool Archived,
              IReadOnlySet<DateOnly> UnavailableDates);
record ShiftType(string Id, string Name, string ShortLabel, decimal Hours,
                 TimeOnly? Start, TimeOnly? End, // End <= Start 이면 다음 날 종료
                 string Color, bool Archived);
record DayClassConfig(DayClass Class, bool Working); // 순번 그룹은 PatternTrack.DayClasses
record HolidayEntry(DateOnly Date, string Name, HolidaySource Source); // Statutory | User
record PatternStep(string? ShiftTypeId /* null = 휴무 */, int Days);
record PatternTrack(string Id, IReadOnlySet<DayClass> DayClasses,
                    TrackForm Form,                       // Queue(기본) | Pattern
                    IReadOnlyList<PatternStep> Steps,     // Pattern 전용
                    IReadOnlyList<string> QueueWorkerIds, // Queue 전용, 순서 있음
                    string? QueueShiftTypeId, int PeoplePerDay); // Queue 전용, 기본 1

record RuleConfig(string RuleId, RuleKind Kind, bool Enabled,
                  Severity Severity, RuleParams Params);

record Settings(
  int SchemaVersion, int SettingsVersion, int PatternVersion,
  IReadOnlyList<Worker> Workers, IReadOnlyList<ShiftType> ShiftTypes,
  IReadOnlyList<PatternTrack> Tracks, IReadOnlyList<RuleConfig> Rules,
  ScheduleMode Mode,                   // Sequential | Fairness
  CarryMode Carry,                     // Equalize | Continue
  FairnessCriteria Fairness,           // 4종의 켬·허용치
  bool AdjustmentEnabled,              // 기본 false
  bool CorrectLeaveDaysNextMonth,      // 기본 false
  IReadOnlyList<DayClassConfig> DayClasses,
  IReadOnlyList<HolidayEntry> Holidays, // 법정·회사 통합 목록
  bool AllowMultipleShiftsPerDay, int MaxShiftsPerDay, // 기본 false, 2
  StaffingMode Staffing,               // Exact | Minimum, 기본 Exact
  DayOfWeek WeekStart,                 // 기본 Sunday
  OutputDefaults Output);

enum CellState { Shift, PatternOff, LeaveBlank, Unfilled }
enum CellOrigin { Generated, Adjusted, Manual }

record RosterCell(DateOnly Date, string? WorkerId, string? ShiftTypeId,
                  string? TrackId, CellState State, CellOrigin Origin);
// CellChange: 칸 하나의 변경 전후. RosterMove: 한 이동을 이루는 CellChange 목록
record CellRef(DateOnly Date, string? WorkerId, string? ShiftTypeId, int? SlotIndex);

// StartPositions: 트랙별 근무자 위치
record TrackPosition(int StepIndex, int DayInStep);
record StartPositions(IReadOnlyDictionary<string /*workerId*/,
                      IReadOnlyDictionary<string /*trackId*/, TrackPosition>> Map, // Pattern 트랙
                      IReadOnlyDictionary<string /*trackId*/, string /*다음 차례 workerId*/> QueueNext); // Queue 트랙

record FairnessBaseline(string WorkerId, int TotalShifts, int WorkDays,
                        int WeekendHoliday, IReadOnlyDictionary<string,int> PerShift,
                        decimal Hours, int LeaveCredit /* 누적 */);

record ConfirmedRoster(
  string YearMonth, IReadOnlyList<RosterCell> Cells, RosterSnapshot Snapshot,
  StartPositions EndPositions, IReadOnlyList<FairnessBaseline> Baselines,
  string? LedgerStartMonth, IReadOnlyList<Violation> RetainedViolations,
  OutputOptions Output);

record RosterSnapshot(IReadOnlyList<ShiftType> ShiftTypes, IReadOnlyList<Worker> Workers,
  int PatternVersion, IReadOnlyList<PatternTrack> Tracks,
  IReadOnlyList<DateOnly> Holidays, IReadOnlyList<DayClassConfig> DayClasses,
  IReadOnlyList<RuleConfig> Rules, CarryMode Carry);
```

칸 상태:

| 상태 | `WorkerId` | `ShiftTypeId` | 뜻 |
|---|---|---|---|
| `Shift` | 있음 | 있음 | 근무. `(날짜, 근무자, 근무유형)`이 유일 키이므로 하루 여러 근무가 처음부터 표현된다. `PatternOff`는 `(날짜, 근무자, 트랙)`이 키이다. |
| `PatternOff` | 있음 | 없음 | 패턴·배치상 휴무 |
| `LeaveBlank` | 있음 | 예정 근무(있으면) | 휴가로 비운 칸. 평가·복원에서 와일드카드 |
| `Unfilled` | 없음 | 있음 | 수요를 채우지 못한 슬롯 |

`TrackId`: 생성기는 그 칸을 만든 트랙을 넣고, 트랙이 없으면 `null`이다. 수동으로 새로 만든 칸은 날짜 분류와 근무 유형으로 트랙이 하나로 정해질 때만 넣고, 아니면 `null`이며 패턴 평가에서 제외한다.

**하루 여러 근무에서 트랙이 겹칠 때:** 같은 날 어떤 트랙에서는 근무, 다른 트랙에서는 휴무이면 `Shift` 칸과 `PatternOff` 칸이 함께 존재한다. 그날 그 근무자는 **근무한 날**이고, 달력·출력은 `Shift`만 표시한다. 패턴 규칙은 트랙별로 자기 `TrackId`의 칸만 본다. `MAX_CONSECUTIVE_WORK`는 칸이 아니라 **날짜**(`Shift`가 1개 이상인 날)를 센다.

삭제·이름 변경: 근무자와 근무 유형의 삭제는 `Archived=true`이다. 패턴 단계나 필요 인원에서 참조 중인 근무 유형은 참조 목록을 보여 주고 삭제를 막는다. 미확정 초안의 해당 칸은 `Unfilled`로 바꾸고 안내한다. 이름·색상 변경은 앞으로의 근무표에만 영향을 주고, 확정본은 스냅숏을 사용한다.

평가·생성 경계:

```csharp
record EvaluationContext(string YearMonth, Settings Settings,
  IReadOnlySet<DateOnly> Holidays, StartPositions? StartPositions,
  IReadOnlyList<ConfirmedRoster> History, IReadOnlyList<FairnessBaseline> Ledger);

interface IRule {
  string RuleId { get; } RuleKind Kind { get; }
  IEnumerable<Violation> Evaluate(RosterView roster, EvaluationContext ctx);
  Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx); // 백트래킹 전용(시간순)
  ViolationDelta CheckMove(RosterView roster, RosterMove move, EvaluationContext ctx); // Adjuster·지역 탐색 전용(월 중간 변경)
}

interface IFairnessSolver {
  SolveOutcome Solve(SolveRequest req, CancellationToken ct);
}
record SolveRequest(EvaluationContext Ctx, Demand Demand,
  IReadOnlySet<string> ActiveRuleIds, Quotas? Quotas, SearchBudget Budget, int Seed);
// SolveOutcome.Kind: Found | ProvenInfeasible | Exhausted | BudgetExceeded | Cancelled
// SolveOutcome.Trace: 선택 사항(정체 날짜, 제외 사유 집계)

GenerateResult Generate(GenerateInput input, IFairnessSolver solver, CancellationToken ct);
// Status: OK | OK_WITH_WARNINGS | PATTERN_CONFLICT | INFEASIBLE | CONFIG_INVALID | CANCELLED

record Violation(string RuleId, RuleKind Kind, Severity Severity,
  IReadOnlyList<DateOnly> Dates, IReadOnlyList<string> WorkerIds,
  IReadOnlyList<CellRef> Cells, string MessageKo);
// 부족 위반은 WorkerId=null, ShiftTypeId·SlotIndex가 있는 CellRef로 표시 위치를 가진다.
record InfeasibilityReport(Confidence Confidence, IReadOnlyList<string> RuleIds,
  IReadOnlyList<DateOnly> Dates, IReadOnlyList<string> WorkerIds,
  Evidence Evidence, DateOnly? StalledDate, string MessageKo);
// Confidence: PROVEN | EXHAUSTED | BUDGET | PATTERN_CONFLICT
```

패턴은 트랙 묶음이다. 날짜 분류는 평일·토요일·일요일·공휴일이며 공휴일이 요일보다 우선한다. 공휴일은 법정·회사 구분 없는 목록 하나(`Settings.Holidays`, 내장값 + 사용자 추가·삭제)이다. 트랙 위치는 그 트랙에 속하고 **근무하는 날짜 종류의 날에만** 전진한다. `Working=false`인 종류는 수요·배정이 없다. 순서대로 배치에서 근무하는 종류가 어느 트랙에도 없으면 `CONFIG_INVALID`이다. 시각은 선택 입력이고, 입력 시 `Hours`를 시각 차이로 미리 채우되 수정할 수 있어 공평 기준의 시간 합계는 계속 `Hours`를 쓴다. 한 날짜 분류가 트랙 2개에 속하면 하루 여러 근무가 꺼져 있을 때 `CONFIG_INVALID`이다. 별도 규칙 `DAY_TRACK`은 두지 않는다. 트랙 분리는 패턴 설정의 일부이고, 준수 여부는 트랙별로 `PATTERN_ORDER`·`PATTERN_RUN_LENGTH`가 평가한다.

### 5.2 규칙 표

`CanAssign` 규약: 시간순 부분 배정에서 "어떻게 완성해도 위반"일 때만 거부한다. 속성 시험은 다음을 검증한다.
- 위반 없는 완성 근무표를 시간순으로 재생하면 어떤 시점에도 거부가 나오지 않는다(거짓 거부 0).
- 지역 규칙(`UNAVAILABLE`, `MAX_CONSECUTIVE_WORK`, `SHIFT_SPECIFIC`)은 거부와 해당 칸의 `Evaluate` 위반이 일치한다.
- 전역 규칙(`DAILY_STAFFING` 부족, `FAIRNESS`, `DAY_BALANCE`)은 완성 시점의 `Evaluate`만 판정 권한을 갖는다.

`CanAssign`은 이후 날짜를 볼 수 없으므로 월 중간을 바꾸는 호출자는 쓰지 못한다. Adjuster와 지역 탐색은 전체 근무표를 보는 `CheckMove`를 쓴다. `CheckMove`는 이동으로 달라지는 위반 수를 `ruleId`별 증감(`ViolationDelta`)으로 돌려주며, 지역 규칙은 영향받는 근무자의 앞뒤 구간(전달 기록 포함)만 다시 본다.

속성 시험: 임의의 근무표와 임의의 월 중간 이동 1,000건에서, `CheckMove`의 `ruleId`별 증감이 `Evaluate(이동 후) − Evaluate(이동 전)`과 같아야 한다.

**트랙이 없을 때:** `PATTERN_ORDER`와 `PATTERN_RUN_LENGTH`는 켜져 있어도 비활성이다(위반 0, 목적 제외). 시작 위치를 요구하지 않고 수요는 I-3을 따른다. 순서대로 배치는 트랙이 필요하므로 화면은 첫 실행 안내와 패턴 설정 바로가기로 유도하고, 엔진은 `CONFIG_INVALID`를 돌려준다.

| 규칙 | 순서대로·필수 | 순서대로·권장 | 공정성·필수 | 공정성·권장 |
|---|---|---|---|---|
| `DAILY_STAFFING` (Exact/Minimum) | 생성: 패턴 유지. 평가: 부족·초과 위반. 상태: 위반 시 `PATTERN_CONFLICT` | 생성 동일. 평가 동일. 상태: `OK_WITH_WARNINGS` | 생성: 슬롯 필수 충족. 평가 동일. 상태: 미충족 시 `INFEASIBLE` | 생성: 부족 허용, 목적 L3. `Unfilled`로 표시. 상태: `OK_WITH_WARNINGS` |
| `FAIRNESS` | 생성: 영향 없음. 평가: 편차 > 허용치. 상태: `PATTERN_CONFLICT` | 생성 없음. 평가 동일. 상태: `OK_WITH_WARNINGS` | 생성: 목적 L1. 평가 동일. 상태: `INFEASIBLE`(등급 5.8절) | 생성: 목적 L2·L4. 상태: `OK_WITH_WARNINGS` |
| `UNAVAILABLE` | 생성: 배정 안 함, `LeaveBlank`(조정 켬이면 대체 시도). 평가: 배정 존재 시 위반. 상태: 이 규칙 자체로는 충돌 없음 | 생성: 조정 켬이면 대체 시도, 실패 시 유지. 평가 동일. 상태: `OK_WITH_WARNINGS` | 생성: 후보 제외. 평가 동일. 상태: 불가 시 `INFEASIBLE` | 생성: 비용 후보. 상태: `OK_WITH_WARNINGS` |
| `MAX_CONSECUTIVE_WORK` | 생성: 패턴 유지. 평가: 초과 구간별 1건, 날짜는 N+1번째 날. 상태: `PATTERN_CONFLICT` | 동일, `OK_WITH_WARNINGS` | 생성: `CanAssign` 거부. 상태: `INFEASIBLE` | 생성: 목적 L3 |
| `PATTERN_ORDER` | 생성: 전개로 자동 충족. 평가: `Adjusted` 제외. 상태: 수동 수정 평가에서만 발생 | 동일 | 5.4절 평가. 생성: 구간 이동만 허용. 상태: `INFEASIBLE` | 목적 L3 |
| `PATTERN_RUN_LENGTH` | 위와 동일 | 동일 | 5.4절 평가. 구간 보존 이동. 상태: `INFEASIBLE` | 목적 L3 |
| `SHIFT_SPECIFIC` (항목별 `ruleId`) | 생성: 패턴 유지. 평가: 항목별 위반. 상태: `PATTERN_CONFLICT` | 동일, `OK_WITH_WARNINGS` | 생성: `CanAssign` 거부. 상태: `INFEASIBLE` | 목적 L3 |
| `MIN_REST_HOURS` (단일 `ruleId`) | 생성: 패턴 유지. 평가: 근무 간 간격 < 최소 시간. 상태: `PATTERN_CONFLICT` | 동일, `OK_WITH_WARNINGS` | 생성: `CanAssign` 거부. 상태: 불가 시 `INFEASIBLE` | 생성: 목적 L3 |
| `DAY_BALANCE` (`EQUALIZE`에서만 활성) | 생성: 조정 켬이면 칸 이동으로 목표에 맞춤. 평가: 누적 최대−최소 > 허용치. 상태: `PATTERN_CONFLICT` | 동일, `OK_WITH_WARNINGS` | 생성: 쿼터 강제, 목적 L1. 상태: `INFEASIBLE` | 생성: 쿼터를 목적 L2에 포함 |

**다음 날 보호 두 규칙:** 금지 순서는 `SHIFT_SPECIFIC`의 "다음 날 금지 근무" 항목(항목별 `ruleId`)이고 최소 휴식은 `MIN_REST_HOURS`이다. 각각 따로 켜고 필수/권장을 정한다.

| | 금지 순서 | `MIN_REST_HOURS` |
|---|---|---|
| `Evaluate` | 달력상 인접한 두 날의 (앞 근무, 뒤 근무)가 금지 쌍이면 뒤 칸에 위반 1건 | 근무자의 `Shift` 칸을 시작 시각 순으로 놓고 앞 칸의 종료 시각(`End <= Start`면 다음 날)에서 뒤 칸의 시작까지가 최소 미만이면 뒤 칸에 위반 1건. 같은 날 여러 근무도 포함 |
| `CanAssign` | 전날 칸(또는 전달 말일)과 후보 비교 | 직전 `Shift` 칸의 종료와 후보 시작 비교 |
| `CheckMove` | 바뀐 칸의 전날·다음 날 쌍만 재계산 | 해당 근무자의 바뀐 칸 앞뒤 인접 쌍만 재계산 |
| 월 경계 | 전달 확정본 말일 칸과 스냅숏 근무 유형으로 평가. 확정본이 없으면 평가하지 않음 | 동일. 스냅숏의 시각을 사용 |
| 근무하지 않는 날 | 인접한 달력일만 보므로 사이에 쉬는 날이 있으면 해당 없음 | 시각 간격으로 판정 |

**조정 끔 순서대로 배치의 기본 동작(AC 20):** 위반이 있어도 순번을 바꾸지 않고 해당 칸을 경고한다. 기본 지정이 권장이므로 상태는 `OK_WITH_WARNINGS`이고 담당자가 달력에서 고친다.

**대기열 트랙에서의 규칙(패턴 표와 다른 점만):**

| 규칙 | 순서대로 배치 | 공정성 자동 배치 |
|---|---|---|
| `PATTERN_ORDER`, `PATTERN_RUN_LENGTH` | 대기열 트랙에는 비활성 | 비활성 |
| `UNAVAILABLE` | 필수: 건너뛰고 다음 사람, 평가 위반 0. 전원 불가면 `Unfilled`, `PATTERN_CONFLICT`. 권장: 그대로 배정·경고. 꺼짐: 그대로 배정 | 패턴과 같음. 후보는 목록 구성원 |
| `DAILY_STAFFING` | 기본 꺼짐. 하루 인원은 `PeoplePerDay`가 정함. 켜면 그 값과 다를 때 위반 | 켜면 그 값이 수요, 끄면 `PeoplePerDay`가 수요 |
| `MAX_CONSECUTIVE_WORK`, 금지 순서, `MIN_REST_HOURS` | 대기열 기본 꺼짐(I-29). 켜면 표와 같음(순번 유지, 경고) | 켜면 표와 같음 |
| `DAY_BALANCE` | 조정 켬이면 같은 대기열 구성원 중 그날 근무 없는 사람에게 칸 이동 | 패턴과 같음 |

공정성 자동 배치에서 대기열 트랙은 순서·포인터를 쓰지 않고 구성원 목록과 `PeoplePerDay`, 근무 유형만 쓴다. 시작 입력이 없다.

**꺼짐(모든 규칙·두 모드 공통):** 생성에 영향 없음, `Evaluate`에서 제외, 수정 경고 없음, 상태에 영향 없음.

**구조 제약 `MAX_SHIFTS_PER_DAY`(규칙 아님):** 설정 `AllowMultipleShiftsPerDay`/`MaxShiftsPerDay`로 정한다. 생성은 항상 지키고, 수동 수정으로 어기면 경고 후 확정을 허용한다.

**기본값:**

| 규칙 | 첫 실행 상태 | 지정 |
|---|---|---|
| `DAILY_STAFFING` | **꺼짐**(값이 없으므로). 켤 때 트랙이 덮는 날짜 분류의 유형별 1명을 값으로 채움 | 필수, Exact |
| `FAIRNESS` | 꺼짐(공정성 자동 배치로 바꾸면 4종 켬) | 권장 |
| `UNAVAILABLE` | **꺼짐** | 필수(켤 때) |
| `MAX_CONSECUTIVE_WORK` | 대기열 설정은 꺼짐, 패턴 형식을 고르면 켬(6일) | 권장 |
| `PATTERN_ORDER`, `PATTERN_RUN_LENGTH` | 켬 | 권장 |
| `SHIFT_SPECIFIC` | 항목 추가 시 켬 | **권장** |
| `MIN_REST_HOURS` | 꺼짐(켜면 11시간을 미리 채움) | **권장** |
| `DAY_BALANCE` | `EQUALIZE` 선택 시 활성, 허용 1 | 권장 |
| 조정 | **끔** | |
| 휴가 보정 | 끔 | |
| 이월 | `CONTINUE` | |
| 스케줄 기준 | **순서대로(순환배치)** | |
| 순번 형식 | **대기열**, 하루 1명 | |
| 날짜 종류 | 평일·토요일 근무, 일요일·공휴일 근무 안 함 | |

기본 상태에서는 `UNAVAILABLE`과 `DAILY_STAFFING`이 꺼져 있고 다음 날 보호 규칙은 권장이므로 순서대로 배치가 막히지 않는다. 휴가 규칙이나 필요 인원을 켠 뒤의 `LeaveBlank`와 그에 따른 충돌은 조정을 켜거나 달력에서 고친다.

### 5.3 순서대로 배치와 조정

**대기열 형식(`QueueExpander`, 기본):** 트랙마다 포인터에서 시작해, 그 트랙에 속하고 근무하는 날짜 종류의 날을 오름차순으로 돌며 다음 `PeoplePerDay`명을 배정한다(`Shift`, `TrackId`). 배정된 사람의 다음으로 포인터를 옮긴다. 일요일·공휴일 등 근무하지 않는 날은 건너뛰고 전진하지 않는다. 다른 트랙의 배정은 보지 않으므로 금요일과 토요일 연속 배정이 그대로 나올 수 있다. 하루 배정되지 않은 구성원에게는 칸을 만들지 않는다. 아래 번호 절차는 패턴 형식이고, 4번 평가는 두 형식에 공통이다.

**패턴 형식:**

1. 근무자별 트랙 위치를 정한다(5.6절).
2. 날짜 순으로 위치의 단계를 배정하고 위치를 전진한다(I-7). 불가일은 `UNAVAILABLE` 지정에 따라 처리한다.
3. **조정(`AdjustmentEnabled`) 켬일 때만** 다음을 수행한다. 끔이면 패턴 그대로이고 차이는 표시만 한다. 공정성 배치에는 항상 배정 조정이 있으므로 이 설정은 비활성으로 표시한다.
   - **결원 보충:** `LeaveBlank`로 빈 근무 칸을 `PatternOff`이면서 `CheckMove`로 필수 위반이 늘지 않는 근무자로 채운다. 누적 근무 수가 적은 순, 동률은 표시 순서이다. 후보가 없으면 `Unfilled`.
   - **`EQUALIZE` 보정:** 5.6절의 쿼터와 실제 일수를 비교해, 초과 근무자의 칸을 부족 근무자에게 옮긴다. 초과자가 근무이고 부족자가 `PatternOff`인 날을 늦은 날짜부터 찾고, `CheckMove`로 필수 위반이 늘지 않는 칸만 옮긴다. 옮길 칸이 없으면 차이는 장부에 남는다. 옮긴 칸은 `Origin=Adjusted`이다. 그날의 필요 인원은 변하지 않는다.
4. `Evaluate`로 평가한다. 필수 위반이 있으면 `PATTERN_CONFLICT`, 권장만 있으면 `OK_WITH_WARNINGS`이다.

**순서대로의 실패 문구:** "설정한 패턴을 그대로 적용하면 필수 규칙 N건이 어긋납니다. 불가능이 증명된 것은 아니며, 달력에서 고치거나 조정을 켜거나 공정성 자동 배치로 바꿀 수 있습니다." 이 경우 `PROVEN`은 절대 쓰지 않는다.

### 5.4 공정성 배치와 패턴

트랙이 하나도 없으면 아래 "패턴 규칙 모두 꺼짐" 열과 같게 동작한다.

**시작 위치와 이월(항목 A):**

| | 패턴 규칙 모두 꺼짐 | 패턴 규칙 하나 이상 켬 |
|---|---|---|
| 시작 위치 입력 요구 | 없음 | 전달 확정본이 없을 때 필요. 가상 직전 기록으로 쓰며, 첫 근무 구간이 이어져야 함 |
| 전달에서 이어지는 것 | 없음 (`EQUALIZE`면 장부만) | 전달 확정 칸(또는 가상 기록)을 포함해 경계 구간을 평가 |

**`PATTERN_ORDER`가 평가하는 것:** 근무자·트랙별로 그 트랙 날짜의 칸을 시간순으로 놓고 `LeaveBlank`, `Adjusted`, `Unfilled`, `PatternOff`(휴무)를 건너뛴 **근무 구간 열**을 만든다. 인접한 두 구간의 근무 유형이 패턴상 휴무를 제외한 "다음 단계"이어야 한다.

**`PATTERN_RUN_LENGTH`가 평가하는 것:** 각 근무 구간의 길이가 해당 단계 `Days`와 같아야 한다. 같은 유형이 여러 단계에 나오면 그중 하나와 같으면 통과한다. 월 끝에서 잘린 구간은 짧아도 통과하고, 월 시작 구간은 직전 기록과 합쳐 판정하며 직전 기록이 없으면 짧아도 통과한다. 휴무 길이는 평가하지 않는다(I-12).

**해법:**
1. **사전검사 `Precheck`:** `IFairnessSolver` **위쪽**에서 `Solve` 호출 전에 실행하므로 어떤 해법을 쓰든 동일하다. 탐색 없이 불가능을 증명한다.
   - 날짜별 이분 매칭(슬롯↔근무 가능자, `MaxShiftsPerDay` 반영). 실패 시 날짜·유형·필요·가능 수.
   - 연속 상한 K의 미끄럼 창: 모든 K+1일 창에서 수요 합 ≤ Σ min(K, 창 안 가용일). 첫 실패 창 보고.
   - 필수 공평 허용치가 비둘기집 원리에 어긋나는 경우(허용 0인데 슬롯이 인원으로 나누어떨어지지 않음).
   - 쿼터 합·패턴 구조 모순.
2. **백트래킹:** 날짜 순, 같은 날에는 후보 적은 슬롯 먼저. 필수 `CanAssign` 통과 후보를 목적 증가가 작은 순으로 시도하고, 동률은 시드 PRNG로 정한다.
3. **지역 탐색:** 사전순 목적을 줄인다(5.5절). 이동 후보는 `CheckMove`로 판정한다. 비악화 이동을 받아들여 평탄면을 건넌다. 이동은 같은 날 두 근무자 교환, 쉬는 근무자로 치환이다. 패턴 규칙이 필수이면 위 이동 대신 **구간 보존 이동**(같은 날짜 범위의 근무 구간 전체를 두 근무자가 맞바꿈)만 쓴다. 두 패턴 규칙이 모두 필수이고 시작 위치가 있으면 위치 전개를 초기해 후보로 쓴다.
4. `Evaluate`로 최종 평가한다.

**결정성:** 사전(`Dictionary`, `HashSet`)의 열거 순서에 의존하지 않는다. 근무자는 `DisplayOrder`, 날짜는 오름차순, 근무 유형은 정의 순서, `ruleId`는 서수 비교로 **명시 정렬**해 순회한다. 문자열 해시는 프로세스마다 달라지므로 시드 계산에는 고정 해시를 쓴다.

탐색 한도는 횟수로 정한다. 초기값은 백트래킹 200,000 노드, 지역 탐색 20,000회, 진단 규칙당 50,000 노드이며 G1–G5 측정으로 조정한다. AC의 시간 기준은 조정 대상이 아니다.

### 5.5 공평 기준과 목적

| 기준 | 근무자별 지표 | 합격 판정 | 기본 허용치 |
|---|---|---|---|
| 총 근무 횟수 | `Shift` 칸 수 | 최대−최소 | 1 |
| 주말·공휴일 횟수 | 토·일·공휴일 `Shift` 칸 수 | 최대−최소 | 1 |
| 근무 유형별 횟수 | 유형별 칸 수 | 유형별 최대−최소의 최댓값 | 1 |
| 근무 시간 합계 | 칸 시간 합 | 최대−최소 | 가장 긴 근무 유형의 시간 |

휴무·`LeaveBlank`·`Unfilled`는 세지 않는다. `Continue`는 해당 월만 계산하고, `EQUALIZE`는 `ledgerStartMonth`부터의 누적값으로 계산한다.

**사전순 목적 튜플(작을수록 좋음):**
- L1: 필수 위반 수 + 필수 공평 허용치 초과량
- L2: 권장 공평 허용치 초과량(시간은 평균 근무 시간으로 나눠 정규화) + `DAY_BALANCE` 초과량(권장 시)
- L3: 권장 규칙 위반 수
- L4: 켠 기준의 잔여 편차

합격 판정은 최대−최소로 한다. 그러나 탐색 중에는 최대−최소가 평탄하므로 L2·L4 비교에 **제곱 편차 Σ(지표−평균)²** 를 대리 지표로 쓴다.

**증분 계산(`ObjectiveState`):** 근무자별 지표, 기준별 합과 제곱합, 값별 인원 히스토그램(최대·최소 유지), `ruleId`별 위반 수를 들고 있다가 이동을 적용할 때 영향받는 근무자 값과 `ViolationDelta`만 반영한다. 시험: 임의의 이동 K개 적용 후 상태가 전체 재계산과 같아야 한다.

### 5.6 이월 (사용자 결정 반영)

"매월 일수를 똑같게 배정"(`EQUALIZE`)은 **이번 달에 생긴 근무일수 차이를 다음 달에 보정해 시간이 지나며 맞추는 방식**이다.

| 방식 | 순환 위치 | 근무일수 차이 |
|---|---|---|
| `CONTINUE` | 전달에서 이어 감 | 보정 없음, 표시만 |
| `EQUALIZE` | 전달에서 이어 감 | 다음 달에 보정 |

**장부와 쿼터(정수 계산):**
1. 재직자 n명의 누적 근무일수 c_w를 저장된 `FairnessBaseline`에서 읽는다(시작 달은 0).
2. 이번 달 슬롯 합을 S라 하고 전체 합 T = Σc_w + S를 구한다.
3. 목표 누적 = ⌊T/n⌋이고 나머지 r명만 +1을 받는다. +1은 c_w가 작은 근무자부터, 동률은 `DisplayOrder` 순서로 준다.
4. 쿼터 q_w = 목표 누적 − c_w. 음수이거나 가용일을 넘는 근무자는 q_w를 그 경계값(0 또는 가용일)으로 고정하고, 나머지 근무자와 남은 슬롯으로 2–3번을 반복한다. 남은 차이는 장부에 남아 다음 달로 간다.
5. 순서대로 배치에서 S는 패턴 전개의 근무 칸 합이다.
6. 공정성 배치에서는 쿼터가 `DAY_BALANCE`의 지정에 따라 필수 제약 또는 목적으로 들어간다.
7. **휴가 보정 설정:** `FairnessBaseline`에는 실제 근무일수와 휴가 크레딧을 따로 저장한다. 크레딧 = min(그 달 휴가일 수, max(0, 가용일 상한을 적용하지 않은 쿼터 − 실제 근무일수))이다. 위 c_w는 `CorrectLeaveDaysNextMonth`가 끔이면 실제 근무일수 + 누적 크레딧, 켬이면 실제 근무일수이다. 끔이면 휴가로 빠진 만큼은 다음 달에 더 배정되지 않고, 대신 근무한 사람의 초과분만 보정 대상이 된다. 두 값을 모두 저장하므로 설정을 바꿔도 다시 계산할 수 있다.

월 길이에 무관하게 같은 계산을 쓰므로 30일 달과 2월 뒤에도 누적 최대−최소가 1 이하로 유지된다(AC 10 표). 확정본마다 `Baselines`(장부)를 저장하므로 수동 수정도 다음 달 목표에 반영된다.

**위치 복원(`PositionRecovery`):** 칸에서 복원하되 저장값을 우선 활용한다.
1. 확정본의 `EndPositions`를 사전값으로 읽는다.
2. 그 위치가 말하는 마지막 주기 칸을 실제 칸과 비교한다. `LeaveBlank`와 `Adjusted`는 와일드카드이다. 모두 일치하면 사전값을 채택한다(전부 와일드카드인 경우 포함).
3. 저장 위치가 없거나 불일치하면 마지막 한 주기를 패턴의 모든 위상과 대조한다. 와일드카드 규칙은 같다.
   - 하나만 맞으면 그 위상을 쓴다.
   - 여러 개 맞으면 `ambiguous`로 표시한다.
   - 하나도 안 맞으면 `unmatched`로 표시하고 일치 칸이 가장 많은 위상을 추정값으로 제시한다.
4. `ambiguous`/`unmatched`, `PatternVersion` 변경, 근무자 추가·제거가 있으면 시작 위치 폼에서 담당자가 확인하기 전까지 생성하지 않는다. 변경이 없는 근무자의 값은 미리 채운다.

**대기열의 이월:** `EndPositions.QueueNext`에 트랙별 다음 차례 `WorkerId`를 저장한다. 첫 달(또는 바로 전달 확정본이 없는 달)은 트랙별로 "다음 차례" 한 명을 고른다. 전달 확정본이 있으면 저장 포인터를 사전값으로 읽고 트랙의 마지막 근무일 담당자의 다음 사람과 비교한다. `Adjusted` 칸과 불일치가 없으면 채택한다. 수동 수정으로 다르면 수정된 담당자의 다음 사람(AC 13)을 폼에 채워 담당자가 확인하게 한다. 저장 포인터가 없어도 같은 계산으로 복원된다. 대기열은 근무자 추가·제거·순서 변경이 복원 실패 사유가 아니다(I-30). `EQUALIZE`의 장부는 트랙을 합산한 근무자별 일수이고 칸 이동은 같은 대기열 안에서만 하며 포인터는 움직이지 않는다.

**시작 위치 입력이 필요한 경우(패턴 형식):** 트랙이 있고, 순서대로 또는 패턴 규칙이 켜진 공정성에서, 바로 전달의 확정본이 없을 때(첫 달, 건너뛴 달) 또는 위 4번에 해당할 때이다.

**월 경계:** 연속 상한, 근무 후 휴무, 다음 날 금지, 패턴 규칙은 전달 확정본을 함께 평가한다. 전달 확정본이 없으면 그 달 안에서만 평가한다.

### 5.7 수동 수정 평가

칸을 수정하면 `RosterEvaluator`를 전체 재실행한다(F-30 50 ms 이내라면 증분 평가를 만들지 않는다). 수정 칸은 `Origin=Manual`로 일반 평가 대상이다. 위반은 칸 강조와 위반 목록에 같은 `Violation.Cells`를 쓴다.

### 5.8 불가능 보고

`Precheck`와 `Diagnoser`는 `IFairnessSolver` **위쪽**에 있어 해법이 바뀌어도 그대로 동작한다. `Trace`는 선택 사항이며 없으면 정체 날짜를 표시하지 않는다. 솔버가 불가능을 증명하면(`ProvenInfeasible`) 등급은 `PROVEN`이다.

| 등급 | 뜻 | 화면 문구 |
|---|---|---|
| `PROVEN` | 사전검사로 증명 | "이 설정으로는 불가능합니다." |
| `EXHAUSTED` | 탐색 공간을 모두 확인 | "가능한 배치가 없습니다." |
| `BUDGET` | 한도 안에서 못 찾음 | "탐색 한도 안에서 찾지 못했습니다. 불가능이 증명된 것은 아닙니다." |
| `PATTERN_CONFLICT` | 순서대로 배치 전개 결과의 충돌 | 5.3절 문구 |

순서:
1. 사전검사 결과가 있으면 날짜·근거 수치와 함께 그대로 보고한다.
2. 탐색 실패 시 `Trace`의 **탐색이 멈춘 날짜**(`StalledDate`)와 제외 사유 집계를 보고한다. 화면에는 "여기까지 진행하다 멈춤"으로 표시하고 원인으로 단정하지 않는다.
3. 켜진 필수 규칙을 `ruleId`별로 하나씩 뺀 `ActiveRuleIds`로 `Solve`를 다시 호출한다(규칙당 한도 적용). 해가 나오면 "이 규칙을 권장으로 바꾸거나 값을 조정하면 해결됩니다"로 안내한다. **`UNAVAILABLE`은 사실 입력이므로 대상에서 뺀다.**
4. 필수 공평 실패의 등급: 비둘기집 사전검사로 잡히면 `PROVEN`, 그 외에는 지역 탐색이 불완전하므로 항상 `BUDGET`이다. `EXHAUSTED`는 쓰지 않는다. 날짜는 월 전체 범위, 근거는 최대·최소 근무자와 수치이다.
5. `Status=CANCELLED`면 보고서 없이 이전 초안을 유지한다.

---

## 6. 출력 설계와 Open Items

### 6.1 인쇄·PDF 공유 배치

**대기열 형식의 표시:** 달력형은 근무하는 날 칸에 담당자 이름을 쓰고 근무 유형 색으로 칠한다(한 사람이면 이름만, N명이면 이름을 줄바꿈). 사람×날짜 표는 담당한 날에 `ShortLabel`을 표시하고 나머지는 비운다. 일요일·공휴일 등 근무하지 않는 날짜 열과 칸은 음영 처리해 근무 없음을 나타낸다. 엑셀과 인쇄·PDF에 같은 규칙을 쓴다.

`OutputModel`(근무표+옵션 → 표 데이터) → `PageLayouter`(순수 코드) → 포인트 단위 프리미티브 `RectPrim`, `TextPrim` 목록 → 그리기 2개(`FixedDocumentRenderer`, `PdfRenderer`).

`TextPrim`의 원점은 **글자 기준선**(baseline)이다. WPF와 PDFsharp의 줄 상자 계산이 달라도 위치가 어긋나지 않게 하기 위함이다. 문자 폭은 `PDFsharp`의 `XGraphics.MeasureString`과 맑은 고딕으로 한 번 측정해 양쪽에 같은 배치를 쓴다. WPF는 `TextFormattingMode=Ideal`로 그린다. 폭 차이 여유로 1%를 남긴다. 시험은 두 산출물의 쪽 수, 문자열 집합, 표본 텍스트 좌표(±1pt)를 대조한다.

- 기본 용지·방향은 A4 가로이고 앱 설정(`OutputOptions`)에서 A4/A3, 가로/세로로 바꾼다. 인쇄는 `PrintDialog`가 닫힌 뒤 선택된 프린터·용지의 `PrintCapabilities.PageImageableArea`로 여백을 `max(10 mm, 프린터 최소)`로 잡아 배치를 계산한다. 미리보기의 인쇄 단추도 같은 앱 명령을 호출한다.
- **짧은 표시:** 사람×날짜 표는 날짜 칸이 약 8 mm(A4 가로에서 이름 열 30 mm)이다. 칸에는 `ShortLabel`(최대 3자, 비면 이름 앞 2자)을 쓰고 범례에 전체 이름을 표시한다. 짧은 표시가 겹치면 설정 화면에서 경고한다. 7pt 3자가 칸에 맞으므로 잘림이 없다.
- **겹침 정책:** 글꼴은 9pt에서 7pt까지 줄인다. 그 뒤 달력형은 행 높이를 늘려 **주 단위로 다음 쪽**에 넘기고, 사람×날짜 표는 **근무자 행 단위로 다음 쪽**에 넘긴다. 머리글은 반복한다. 어떤 형식도 내용을 자르지 않는다.
- **편집 위치:** 제목과 색상은 `OutputPage`에서 바꾼다. 확정 달은 `ConfirmedRoster.Output`에, 초안은 초안 데이터에 저장한다. 제목 기본값은 `{yyyy}년 {M}월 근무표`이다. `ShiftTypesPage`의 색상은 앞으로의 기본값이다.
- **미확정·미완성 초안 출력:** 허용하되 머리글에 "초안 — 미확정"을 항상 인쇄한다. `Unfilled`는 "미배정"으로 표시한다.
- 글자색은 배경 대비로 검정/흰색을 자동 선택한다.

### 6.2 엑셀

- **사람×날짜:** 근무자당 1행, 날짜 열. 하루 여러 근무는 "오/마"로 쓰고 중립 fill을 쓴다. `fitToWidth=1`, `fitToHeight=1`.
- **달력형:** 칸 하나에는 fill이 하나이므로 **주마다 날짜 행 1개 + 그 주 최대 인원 수만큼 행**을 두고, 날짜 열마다 사람당 1행에 "유형 이름"을 쓴 뒤 유형 색을 칠한다. 행 합계가 60 이하이면 `fitToHeight=1`, 초과이면 `fitToHeight=0`(자동)과 주 단위 수동 페이지 나누기, 머리글 행 반복을 쓴다. 가로는 항상 `fitToWidth=1`이다.

### 6.3 Open Items

| 항목 | 기본 가정 | 바뀌는 조건 |
|---|---|---|
| 공휴일 데이터 | 2026–2028 법정·대체 공휴일을 내장하고 회사 공휴일을 포함해 `HolidaysPage`에서 추가·삭제(한 목록). 내장 값은 Step 2에서 관보·공공데이터포털 특일 정보와 대조. 범위 밖 연도는 직접 입력 안내. 실행 중 네트워크 없음 | 사용자가 전부 직접 입력을 원하면 내장 제거 |
| 조정 사용 여부 | **설정에 둔다**(`AdjustmentEnabled`, 기본 끔, 사용자 결정). 9라운드 요청을 그대로 반영. 5.3절 정의 | 사용자가 보충과 보정을 따로 켜기를 원하면 설정 2개로 분리 |

기술 스택(WPF)과 인원 상한(30명)은 사용자가 결정해 Open Item에서 제외했다. `EQUALIZE`의 의미도 사용자 결정으로 확정되었다(5.6절).

---

## 7. 검증

### 7.1 자동

```
dotnet build DutySetter.sln -c Release -warnaserror
dotnet test DutySetter.sln -c Release
dotnet publish src/DutySetter.App -c Release -r win-x64 --self-contained true
iscc installer/duty-setter.iss
python -m venv .venv
.venv/Scripts/python -m pip install -r tests/tools/requirements.txt
.venv/Scripts/python tests/tools/verify_xlsx.py <out-dir>
```

| 대상 | 합격 기준 |
|---|---|
| Domain·Engine 분기 커버리지 | 85% 이상 |
| 결정성 | 같은 입력·시드 10회 동일, **별도 프로세스 2개**의 결과 바이트 일치 |
| 이동 판정 일치 | `CheckMove` 대 `Evaluate` 월 중간 이동 1,000건, `ObjectiveState` 대 전체 재계산 일치 |
| 규칙 일치 속성 시험 | FsCheck 500건 통과 |
| 성능 | F-OWN 생성 1초, 수정 경고 200 ms(필수). F-30 생성 5초, 실패 보고 15초, 평가 50 ms는 측정·기록(7.5절) |
| 공정성 게이트 | G3·G4 통과, G1·G2·G5 측정값 PR 기록 |
| 네트워크 | 앱 코드에 `HttpClient`·소켓 사용 0건(BannedApi) |
| 화면 시험 | FlaUI로 F-OWN 기본 경로 흐름(설정 → 생성 → 수정 → 확정 → 출력). 그 외 분기는 ViewModel 시험. 실패 시 1회 재실행까지 허용하고 재실행 사실을 기록 |

### 7.2 인쇄·엑셀·PDF

자동 검사:
- **PDF:** `PdfPig`로 이름·유형·날짜 포함, `�` 0개, 쪽 수, `MalgunGothic` 글꼴 내장 확인, 텍스트 박스가 쪽 영역 안에 있음. `pypdfium2`(개발 venv)로 PNG를 렌더링해 사람이 7.2 수동 항목에서 본다.
- **인쇄 경로:** `FixedDocument`를 `XpsDocumentWriter`로 XPS 파일에 저장해 압축을 풀고 `Glyphs`의 `UnicodeString`으로 동일 검사를 수행한다. 프린터 없이 자동으로 가능하다.
- **PDF↔XPS 일치:** 쪽 수, 문자열 집합, 표본 좌표 ±1pt.
- **엑셀:** `ClosedXML` 재읽기와 **독립 파서** `openpyxl`로 이름·날짜·셀 색상·글꼴·`fitToPage` 확인.

자동으로 확인할 수 없어 **명명된 수동 게이트**로 남는 것(결과와 캡처를 PR에 기록, 표의 시점까지 통과):

| 게이트 | 내용 | 시점 |
|---|---|---|
| `GATE-PRINT` | `Samsung CLX-6240 Series PS`(또는 1.2절에서 사용자가 지정한 프린터)로 F-OWN 사람×날짜 표와 달력형을 A4 가로 인쇄, 여백 잘림·한글·색상 확인 | 출시 전 |
| `GATE-PDF-VIEW` | 렌더 PNG 및 뷰어에서 두 형태 PDF를 눈으로 확인 | PR 전 |
| `GATE-EXCEL` | 실제 Microsoft Excel에서 두 시트를 열어 인쇄 미리보기 쪽 수, 한글, 색상 확인. **이 PC에 Excel이 없으므로 사용자 지정 PC에서 수행** | 출시 전 |
| `GATE-DPI` | 실제 사용 화면 배율에서 달력 화면 잘림 확인 | PR 전 |

### 7.3 Windows 패키징

지금은 이 PC에서 본인이 쓰므로 현재 계정 설치를 기준으로 한다. Windows 11 Home에는 Sandbox가 없어, 다른 사람에게 배포할 때는 `GATE-CLEAN`을 새 로컬 계정(한글 사용자명)으로 수행한다.

| 확인 | 합격 기준 |
|---|---|
| 빌드 | `publish/`와 Inno `.exe` 생성, 크기 기록 |
| 런타임 | 게시된 패치 버전이 빌드 시점 최신 10.0.x와 같음 |
| 설치 | 현재 계정에서 관리자 권한 없이 설치, 시작 메뉴 등록 |
| `GATE-CLEAN` (다른 사람 배포 전에만) | 새 로컬 계정에서 위 설치와 기능 스모크 |
| 자체 포함 | `--self-test` 중 로드된 .NET 모듈이 모두 설치 폴더 안 |
| 한글 경로 | 한글 사용자 경로에서 설치·실행·저장 |
| 기능 스모크 | 설치본에서 F-OWN 설정 → 생성 → 수정 → 확정 → 인쇄·엑셀·PDF 완주 |
| 데이터 유지 | 재시작, 덮어쓰기 재설치, 제거 후 재설치에서 데이터 유지 |
| 제거 | 프로그램 제거 후 시작 메뉴 항목 0개 |
| 오프라인 | 네트워크 어댑터 끈 상태 스모크 통과 |
| 미서명 | SmartScreen 동작과 진행 방법을 `README.md`와 PR에 기록 |

### 7.4 실제 사용 구성 F-OWN (최우선 검증)

`OwnUseTests`(엔진)와 설치본 스모크(7.3절)의 공통 기대값이다. 아래 값은 스크립트로 계산했다. 일요일과 공휴일 12-25, 01-01에는 배정이 없다.

**2026-12** (평일 22회, 토요일 4회 전진)

- 평일: 12-01 A, 02 B, 03 C, 04 D, 07 E, 08 A, 09 B, 10 C, 11 D, 14 E, 15 A, 16 B, 17 C, 18 D, 21 E, 22 A, 23 B, 24 C, 28 D, 29 E, 30 A, 31 B
- 토요일: 12-05 D, 12-12 E, 12-19 A, 12-26 B
- 월 근무 일수: A 6, B 6, C 4, D 5, E 5
- 말일 후 다음 차례: 평일 C, 토요일 C
- 금요일+토요일 연속: D(12-04, 12-05) 1건, 위반·경고 0

**2027-01** (`CONTINUE`, 12월 확정 후, 평일 20회, 토요일 5회 전진)

- 평일: 01-04 C, 05 D, 06 E, 07 A, 08 B, 11 C, 12 D, 13 E, 14 A, 15 B, 18 C, 19 D, 20 E, 21 A, 22 B, 25 C, 26 D, 27 E, 28 A, 29 B
- 토요일: 01-02 C, 01-09 D, 01-16 E, 01-23 A, 01-30 B
- 월 근무 일수: 각 5
- 금요일+토요일 연속: B(01-29, 01-30)

확인 항목: 두 포인터가 각각 이어지는지, 금요일 공휴일이 평일 포인터를 전진시키지 않는지, 저장 포인터 없이도 같은 결과로 복원되는지. 사용자의 실제 명단은 다를 수 있어 첫 실사용 때 실제 설정으로 다시 생성해 확인한다.

### 7.5 비례 축소 (개인 사용 기준)

공정성 자동 배치와 모든 스펙 AC는 유지한다. 줄이는 것은 검증 강도와 폴백 구현이다.

| 항목 | 결정 | 나중에 재작업이 생기는가 |
|---|---|---|
| OR-Tools(B2) 구현 | **보류.** G3·G4 실패 또는 큰 규모 공정성 배치가 실제로 필요할 때 구현 | 없음. `IFairnessSolver`와 포트 위 `Precheck`·`Diagnoser`가 그대로 받음 |
| G1·G2·G5 | 1회 측정·기록, 출시 조건 아님. 시드 20개는 G3·G4에 유지 | 없음. 시험은 그대로 재실행 가능 |
| B1 조정 | 작업일 5일 → 2일 | 없음 |
| F-30 시간 기준, 1코어 측정 | 측정·기록, 출시 조건 아님. AC 6·8의 F-30 행은 측정 결과로 기록하고 미달이면 제한 사항 | 없음 |
| `GATE-CLEAN` | 다른 사람에게 배포할 때만 수행 | 없음 |
| FlaUI 화면 시험 | F-OWN 기본 경로로 한정 | 없음. `AutomationId`는 유지 |
| 분기 커버리지 85% | `Domain`과 순서대로 경로에 적용, 공정성 탐색 코드는 제외 | 없음 |

**축소하지 않는 것(나중에 넣으면 재작업이 큼):** `RosterCell` 4상태와 `TrackId`, `ConfirmedRoster` 스냅숏, 장부 저장, `schemaVersion`, `EvaluationContext`, `IFairnessSolver` 경계, 설치본(스펙 제약), `GATE-PRINT`, `GATE-EXCEL`. 다만 `GATE-EXCEL`은 사용자가 실제로 엑셀 파일을 여는 PC에서 1회만 수행한다.

---

## 8. Risks and Mitigations

| 위험 | 영향 | 대응 |
|---|---|---|
| 인쇄·PDF가 두 경로 | 형식별 어긋남 | 프리미티브 공유, XPS↔PDF 자동 대조, Step 1에서 조기 증명 |
| `PDFsharp` 6.2.4 한글 실패, 또는 라이선스 표기 변경 | PDF 불가 | Step 1 증명. 버전 정확 고정. 실패 시 사용자에게 대안 라이선스 조건 확인 |
| `EQUALIZE` 칸 이동이 순서 패턴과 충돌 | AC 7과 혼동 | 이동 칸을 `Adjusted`로 표시, 기본(조정 끔)은 패턴 그대로 |
| 필수 규칙 때문에 이동 칸이 없어 차이 보정이 미완료 | 누적 편차 > 1 | 차이는 장부에 남아 다음 달로 이어지고 `DAY_BALANCE` 위반으로 표시되며, 필수이면 `PATTERN_CONFLICT` |
| 장기 휴가자에게 다음 달 몰림 | 사용자 기대 불일치 | 휴가 보정 기본 끔(설정), 켬일 때도 쿼터는 가용일로 상한을 둠 |
| 휴가 규칙을 켠 뒤 순서대로 배치가 막힘 | 담당자 혼란 | 기본은 휴가·필요 인원 끔이라 막히지 않음. 켠 뒤의 충돌은 `PATTERN_CONFLICT`로 안내하고 조정 켜기 또는 달력 수정을 제시 |
| 순번 때문에 휴식 부족 근무가 남음(F-PAT B 12-12) | 안전·근로 문제를 놓침 | 해당 칸 경고, 담당자가 달력에서 수정. 규칙이 기본 꺼짐이므로 첫 실행 안내에서 켜기를 제안 |
| 일요일 근무·하루 1명 가정이 틀림 | 첫 달 재입력 | 1.2절 확인, 설정으로 즉시 변경 |
| 공정성 탐색 품질 미달 | 해 있는데 못 찾음 | `BUDGET` 표시, G1–G5 측정, G3·G4 실패 시 CP-SAT, 그 외 7.5절 |
| CP-SAT로 전환 시 네이티브 크기·저사양 문제 | 설치·성능 재검증 | 전환 시 Step 1 패키징과 7.3절 재실행 |
| 수동 수정·교체 칸으로 위치 복원 실패 | 다음 달 순서 오류 | 와일드카드 대조, `ambiguous`/`unmatched`는 담당자 확인 없이는 생성 불가 |
| 확정 후 설정 변경으로 과거 왜곡 | 보관 위반이 무의미 | 스냅숏과 `RetainedViolations` 저장 |
| 맑은 고딕 없는 환경 | PDF 오류, 글꼴 대체 | 대상은 한국어 Windows. 없으면 안내 후 PDF 차단, 인쇄는 대체 글꼴 |
| 내장 공휴일 오류·임시공휴일 누락 | 주말·공휴일 계산 오류 | 공식 자료 대조, 앱 내 수정 |
| 한글 사용자 경로 문제 | 설치·저장 실패 | Step 1에서 이 PC 경로로 확인 |
| FlaUI 시험 불안정 | 거짓 실패 | 판정 로직은 ViewModel·순수 시험에 두고 UI 시험은 흐름만 확인 |
| Windows 파일 잠금 저장 실패 | 저장 오류 | `File.Replace` 재시도, `.bak` |
| 저사양 PC | 공정성 배치 대기 증가 | 백그라운드 실행, 진행·취소, 기본 경로는 탐색 없음 |
| 코드 서명 없음 | SmartScreen 경고 | 문서화, 인증서 구매는 사용자 결정 |
| .NET 10 지원 종료(2028-11-14) | 보안 패치 중단 | Follow-up으로 기록 |
| 범위 확대 | 일정 증가 | Non-Goals와 I-2의 4종 한정을 PR 검토 기준으로 사용 |

---

## 9. Repo Workflow (`AGENTS.md`)

1. 작업 전 현재 브랜치와 변경 사항을 확인한다. 기존 커밋이나 미커밋 변경(`.omc/` 미추적 파일 포함)을 임의로 되돌리지 않는다.
2. 개발은 `develop`에서 진행한다. `main`에서 개발하지 않는다.
3. 커밋과 푸시는 사용자 지시에 따라 수행한다.
4. 완료되면 `develop`에서 `main`으로 최종 PR을 만든다(`gh pr create --base main --head develop`). 본문에 기록한다.
   - **변경 목적**, **주요 변경 사항**
   - **실행한 검증:** 7절 결과, 성능 실측, 설치본 크기, G1–G5, 게이트별 통과·미수행
   - **남은 제한 사항:** 미수행 게이트(`GATE-EXCEL`, `GATE-PRINT` 등), 코드 서명 없음, 공휴일 범위
5. `main` 담당이 변경 내용과 검증 결과를 확인하고 출시 준비를 진행한다.
6. **PR 병합과 실제 출시는 사용자 지시가 있을 때만 수행한다.** `GATE-PRINT`, `GATE-EXCEL`이 미통과이면 출시하지 않는다. `GATE-CLEAN`은 다른 사람에게 배포할 때 적용한다.

---

## 10. ADR

- **Decision:** WPF(.NET 10, self-contained, Inno Setup), `FixedDocument` 인쇄 + `PDFsharp` 6.2.4 PDF + `ClosedXML` 엑셀, 공유 배치 프리미티브, 로컬 JSON. 공정성은 자체 해법을 `IFairnessSolver` 뒤에 두고 CP-SAT를 측정 기반 폴백으로 둔다.
- **Drivers:** 한글 출력 정확성, 불가능 원인 설명, 1인 규모 구현·검증.
- **Alternatives considered:** Electron, Tauri 2, CP-SAT 우선, 탐욕 배정, EPPlus, QuestPDF, MSIX, WiX.
- **Why chosen:** WPF는 사용자 결정이다. Electron 권고는 채택되지 않았다. 자체 해법은 네이티브 의존을 피하며, B2의 단일 워커 성능이 이 규모로 입증되지 않았다. 규칙 작성량의 이점은 없다.
- **Consequences:** 인쇄·PDF 그리기가 2벌이다. `PDFsharp`는 버전 고정이 필요하다. 자체 해법은 큰 문제에서 불가능을 증명하지 못해 등급 표시가 필요하다. 실제 Excel·프린터 확인은 수동 게이트로 남는다.
- **Follow-ups:** `PDFsharp` 라이선스 표기 불일치 확인, 2029년 이후 공휴일 갱신, .NET LTS 이전, 코드 서명 결정.

---

## 11. 변경 이력 (1차 → 2차)

- 스택을 Electron/React/TS에서 WPF(.NET 10)로 교체. 사용자 선택과 트레이드오프, 인쇄·PDF·엑셀·설치·런타임·글꼴 구체화, 라이선스 확인(ClosedXML MIT, PDFsharp 6.2.4 고정, EPPlus·QuestPDF 제외).
- `EQUALIZE`를 차이 보정 방식으로 재정의. 장부, 쿼터, 30일 달·2월 뒤 일수 표, 거짓이던 §8 대응 수정.
- 하루 여러 근무 설정, 30명 상한 반영, 인원 미확인 항목 삭제.
- 조정 토글 정의, 필요 인원 Exact/Minimum, 기본값 재설정, 첫 실행 상태 정의, §1.1 해석 확대, §1.2 승인 질문 추가.
- A: 공정성×패턴×이월 정의, 시작 위치 게이트 면제, F-6P 추가.
- B: 규칙×모드×지정 단일 표, `DAY_TRACK` 폐지(패턴에 흡수), AC 3·4·5·9를 픽스처·기대값 행으로 재작성, 나이트 규칙 14건 기대값.
- C: 타입 명세, 칸 4상태, 스냅숏, 기준값 저장, 유형 삭제·변경 처리.
- D: 위치 복원 재작성, 12-31 휴가 시험.
- E: `EvaluationContext`, `IFairnessSolver`, `ruleId`, `Diagnoser`를 포트 위로, `Evaluate`/`CanAssign`과 속성 시험, 원칙 3 축소.
- F: 지역 탐색을 사전순 목적, 제곱 편차 대리 지표, 비악화 이동, 구간 보존 이동으로 재작성. 필수 공평 실패 등급 명시.
- G: 미끄럼 창·날짜별 매칭 사전검사, `PATTERN_CONFLICT` 신설, 정체 날짜 표기, 휴가 사실 제외, 첫 실행 기본값.
- H: F-30 수요·목표 확정, F-HARD·F-REST 추가, G1–G4 게이트, EXHAUSTED·BUDGET 시험, CP-SAT 평가.
- I: 짧은 표시, 형식별 넘침 정책, 엑셀 달력 격자, 제목·색상 저장 위치, 초안 출력, 용지 기본값.
- J: 고위험 증명을 Step 1로 이동.
- K: `openpyxl` 독립 검증, 명명된 게이트, PDF 검사 방법, "가능하면" 삭제.
- L: "유일 후보" 표현 삭제, 교체 범위 정정.
- 추가: 시드·취소, 저장 재시도, `schemaVersion` 진입점, 주 시작일, 첫 실행 빈 상태, 저사양 기준.

### 2차 → 3차

- 월 중간 변경용 `CheckMove`, `ObjectiveState` 증분 목적, 이동 속성 시험 추가. Adjuster·지역 탐색을 `CheckMove`로 전환. AC 10에 조정이 필수 규칙을 깨지 않는 행 추가.
- "근무 후 휴무"를 구간 끝 기준으로 정의. F-REST에 나이트 연속 상한 1일 추가, AC 9 행 수정.
- 초기해 없는 F-TIGHT와 G5 추가, G1을 시드 20개 전부로 강화, G2의 의미 축소, G3·AC 9를 해법 중립으로 수정.
- 트랙 없는 경우 규정, 픽스처 규칙 기준선 명시, 첫 실행 생성 버튼 활성화, 기본 스케줄 기준 추가.
- `RosterCell.TrackId`, 트랙 겹침 처리, 연속 상한을 날짜로 계산, F-MULTI와 하루 근무 수 AC 행 추가.
- `Precheck`를 포트 위로 이동, B1 조정 5일 제한, Step 3 순서, B1·B2 모두 실패 시 처리, §2 B1 근거 정정.
- `Violation.Cells`, `TextPrim` 기준선 원점, 대화상자 후 배치 계산, 미리보기 인쇄 명령 교체, 명시 정렬, 프로세스 간 결정성 시험.
- §1.1 I-15–I-20, §1.2 조정 기본 켬, 기본 경로 AC 행, I-11 휴가 행, 쿼터 재분배 절차 명확화.
- 시험 의존성 비배포 명시, `AutomationPeer`/`AutomationId`, 31번째 근무자 차단과 `Archived` 처리, `ambiguous` 조건 명확화.

### 3차 → 4차

- 스펙 추가 사항 반영: AC 17–20, 실제 사용 구성.
- 기본값 변경: 순서대로(순환배치), 조정 끔, 휴가 끔. I-16·I-20, §5.2, §5.3 연결 문장, §6, §8, 기본 경로 AC 행 수정. `FAIRNESS` 첫 실행 꺼짐.
- 다음 날 보호: 금지 순서와 `MIN_REST_HOURS`를 각각 설정. `ShiftType.Start/End`(자정 넘김 처리), `Evaluate`/`CanAssign`/`CheckMove`, 월 경계, 규칙 표, F-NM·F-NMF 추가. 규칙 9종.
- 조정 끔 순환배치는 순번 유지와 경고, 기본 지정 권장으로 `OK_WITH_WARNINGS`.
- 날짜 종류별 근무 여부와 순번 그룹, 통합 공휴일 목록, `CONFIG_INVALID` 조건, 기존 픽스처의 기준 명시.
- 휴가 보정을 설정 `CorrectLeaveDaysNextMonth`(기본 끔)로. 크레딧 저장, 켬·끔 두 행 추가.
- §1.2 정리: 답을 받은 I-11·조정 기본 삭제, 보정 방식은 I-21로 이동, 일요일 질문 추가.
- F-OWN 픽스처, §7.4 계산값, 2027-01 두 순번 이어 가기 검증. 첫 실행을 트랙·시작 위치 안내로 교체, AC 6 행 재작성.
- §7.5 비례 축소: OR-Tools 보류, G1·G2·G5 측정만, B1 조정 2일, `GATE-CLEAN`은 타인 배포 전에만, FlaUI 기본 경로 한정.
- **대기열 형식 추가(사용자 입력 "하루마다, 평일/토요일 따로 순서가 돌고, 금요일 토요일 연달아 근무할 수도 있다"):** 트랙 형식을 대기열(기본)과 패턴으로 분리. `PeoplePerDay` 기본 1명(1.2절 확인), 트랙별 포인터 `QueueNext`, 대기열 생성·이월·복원, 불가일 시 건너뛰기, 추가·제거·순서 변경, `EQUALIZE`, 대기열 규칙 기본 꺼짐(I-29), 대기열 규칙 표, 출력 표시 추가. F-OWN을 대기열 구성으로 교체하고 기존 패턴 구성은 F-PAT로 유지. AC 17–19와 7.4절 재계산, 금요일+토요일 무경고 AC 행 추가.
