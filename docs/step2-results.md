# Step 2 — Domain 구현 및 검증 결과

작업일: 2026-11-09. `WPF` worktree / `WPF` 브랜치, `246aa42` 위에서 작업했습니다. 시작 시 미커밋 변경이 없었고 잠금 복원 및 Release 빌드가 성공했습니다.

5차 계획 Step 2와 QA 매트릭스의 Step 배정에 한정해 구현했습니다. 생성 엔진·저장소·화면은 구현하지 않았으며 기존 App/Output/Storage/Engine 소스와 원본 계획·QA 문서·스펙을 수정하지 않았습니다. 커밋·푸시·PR을 수행하지 않았습니다.

## 변경 내용

- 계획 §5.1의 Settings·DraftRoster·ConfirmedRoster 저장 형태 전체와 다형 RuleParams. 날짜 예외·입퇴사·관계·보류·처리 이력·집단 장부·사용자 삭제 휴일·전체 입력 스냅숏 포함.
- 공휴일 우선 분류, 날짜 예외·수요 덮어쓰기, 수요 0 트랙 정지, 양 끝 포함 입퇴사 판정.
- 이름의 Unicode 정규화·표시 문자 수, 값 범위·참조·트랙·중복·모순 수요·관계 검증과 필드 경로. 잘못된 값을 다른 값으로 자동 선택하지 않음. 휴무 예외의 잔여 수요만 명세대로 정규화 시 제거.
- 10종 규칙 Evaluate/CanAssign/CheckMove, 같이 근무 CheckDayComplete, 중첩·하루 상한·기간·동일 키 구조 검사.
- 패턴의 반복 단계 경로와 시작 위치의 가상 직전 기록, 확정본 스냅숏 시각을 쓰는 월 경계 평가, 무근무 확정 월·이력 부족 표시.
- 구성원 집합별 공평 집단·실적, 비참여자/기간 내 기회 없는 사람 제외, 실제 슬롯과 휴가 크레딧을 분리하는 누적 평가.
- FNV-1a 64 UTF-8 해시. Domain 참조 없음, 기존 프로젝트 참조 경계 유지. 시험/픽스처 참조도 아키텍처 검사에 추가.
- 시험 전용 정확 버전: Microsoft.NET.Test.Sdk 17.14.1, xunit 2.9.3, xunit.runner.visualstudio 3.1.4, FsCheck.Xunit 3.3.2, coverlet.collector 6.0.4. 새 시험 프로젝트 2개의 lock 파일 추가. **기존 프로젝트 lock 파일 변경 없음**, PDFsharp 6.2.4 등 기존 버전 유지.

## 실행 명령과 실제 결과

| 명령 | 결과 |
|---|---|
| `dotnet restore DutySetter.sln --locked-mode` | 성공 |
| `dotnet build DutySetter.sln -c Release` | 성공, 경고 0 / 오류 0 |
| `dotnet test tests/DutySetter.Domain.Tests -c Release --logger "trx;LogFileName=step2.trx" --results-directory artifacts/step2/final` | **163 통과 / 0 실패 / 0 건너뜀**, 22초 |
| `dotnet test tests/DutySetter.Domain.Tests -c Release --collect:"XPlat Code Coverage" --results-directory artifacts/step2/verified-coverage --logger "trx;LogFileName=step2.trx"` | **163 통과 / 0 실패 / 0 건너뜀** |
| `python tests/tools/verify_architecture.py` | 기존 소스 5개 및 신규 시험 2개 프로젝트 참조 허용 목록 PASS, 분석기 연결 PASS |
| `python tests/tools/verify_banned_api.py` | Domain·Engine 각각 Now/UtcNow/Random/File 사용을 RS0030으로 차단, 두 프로젝트 PASS. 의도한 실패 컴파일 후 임시 파일 제거 |
| `python tests/tools/verify_stable_hash_processes.py` | 별도 .NET 프로세스 2개에서 실제 FNV 벡터 3개의 출력 일치, 각 프로세스 3/3 통과 |
| `git diff --check` | 공백 오류 없음. 로컬 CRLF 전환 예고는 Git 설정에 따른 안내 |

163개는 xUnit의 시험 사례 수입니다. 속성 시험 5개가 그 안에 포함되며 FsCheck는 유효 완성본 재생 500, 지역 거부 일치 500, 같이 근무 일자 완료 500, 패턴 재생 500, 월 중간 CheckMove 증감 대조 1,000으로 **총 3,000개 입력**을 실행했습니다. 건수를 163개에 중복 합산하지 않습니다.

Domain 커버리지: **줄 98.24%, 분기 93.66%**. coverlet가 보고한 Domain 패키지 전체 수치이며 생성된 Regex 코드도 포함합니다. Engine은 이번 구현 범위가 아니므로 Engine 커버리지 85%를 충족했다고 주장하지 않습니다.

F-30 평가 시험은 30명·486슬롯의 직접 만든 입력을 사용합니다. 컨텍스트 구성과 워밍업 뒤 Evaluate 1회만 측정하며 생성 성능 시험이 아닙니다. 커버리지 실행 실측은 **7.425ms** (<50ms), 위반 68건입니다. 이 입력은 검사용 직접 배정이며 위반 없는 해를 생성했다고 주장하지 않습니다.

## 충족한 QA 시험 ID 범위

**T02·T07은 Step 2 배정 전부 통과했습니다.** 아래 나머지는 계획의 ‘Step 2 판정’ 부분만 통과했으며 전체 T 시험의 앱/생성/저장 완료를 뜻하지 않습니다. 원문 기대값은 수정하지 않았습니다.

| ID | 이번에 검증한 범위 | 주 시험 |
|---|---|---|
| T01 | 인원·이름·대기열 목록·포인터, 0명 저장/양수 수요 차단 | SettingsValidatorTests, ValidationBoundaryTests |
| T02 | Hours 경계, 짧은 표시, 실제 시각/공평 시간 분리, 20분 미리 채움·동일 시각 24시간·누락 | SettingsValidatorTests, FairnessGroupTests |
| T04, T06, T31 | 날짜 유일 병합, 별칭·사용자 삭제/수정 우선, 공휴일 우선, Covers | HolidayCatalogTests |
| T07 | 누락/중첩 트랙 오류와 필드 경로, 휴무 분류 미연결 허용, 수요 0 정지 | SettingsValidatorTests, ValidationBoundaryTests |
| T08, T14 | 혼합 형식·합산 구조, 대기열 모순 수요, 빈/단일/전부 휴무/반복/인접 동일 단계 | SettingsValidatorTests, PatternRuleTests, StructuralChecksTests |
| T13 | F-4 휴무 3일 14건(3/4/4/3), 휴무 2일 0건, 연속 5일 13건(4/3/3/3), 최초 날짜 | RuleEvaluateTests |
| T15, T16 | 금지/휴식 각각 12월 15건·1월 16건, 경계·정확한 최소·중간 휴무·빈 가능자 | RuleEvaluateTests |
| T17, T20 | 시각 누락, 2쌍 중첩·앞선 최대 종료, 맞닿은 시각, 날짜 연속/슬롯 실적·동일 키 | RuleEvaluateTests, StructuralChecksTests |
| T18, T21 | F-6 직접 입력의 62슬롯·공평 지표, 각 기준 끔 제외, 모드/공평/시작 위치 검증 | F6MetricsTests, FairnessGroupTests, SettingsValidatorTests |
| T19 | 31일 부족, 부족 슬롯 CellRef, Exact/Minimum·0수요 초과 대조 | RuleEvaluateTests |
| T30 | 스냅숏 야간 종료, 무근무 확정 월, 40일 휴무 경계·누락 이력 표시 | RuleEvaluateTests |
| T32 | 인원 30/31·보관 제외, 유형 100/101·참조 보관 차단, 동명이인 ID | SettingsValidatorTests |
| T35 | 제외 기능의 모델 필드 없음 | ModelRoundTripTests |
| T37 | 두 모드·필수/권장·끔, 규칙별 값/강도/위치, 비활성 패턴·Continue 균형 | RuleStrengthMatrixTests, RuleEvaluateTests, 속성 시험 |
| T38, T39 | 예외 트랙·수요·전진 대상, 공휴일 실적, 삭제 시 상속, 휴무 잔여 수요 제거 | DayResolverTests, FairnessGroupTests |
| T40, T41 | 입퇴사 역전·양 끝 포함·야간 시작 날짜·기간 구조 검사 | EmploymentPeriodTests, SettingsValidatorTests |
| T46–T48 | 직접 만든 칸의 같이/분리, 날짜 전체/트랙·시각 무관, 권장/끔·일자 완료 | WorkRelationRuleTests, RuleStrengthMatrixTests |
| T49 | 같이 전이·분리 비전이, 적용 기간 양 끝, 실제 칸과 양쪽 사람 | WorkRelationRuleTests |
| T50 | 관계 중복·자기 자신·없는 ID·역전 오류, 같이+분리 공존 허용 | SettingsValidatorTests |
| T51 | 동일 집합 합산/상이 집합 분리, 비참여·무기회 제외, 휴가로 집합 불변, 한 칸 한 집단 | FairnessGroupTests, CumulativeMetricsTests |
| T52 | Settings/DraftRoster/ConfirmedRoster 전 필드·다형 매개변수 JSON 구조 왕복 | ModelRoundTripTests |

T03·T05·T09–T12·T22–T29·T33–T34·T36·T42–T45 및 위 ID의 생성/저장/화면 부분은 분담표에 따라 이번 Step의 완료 주장에 포함하지 않습니다. 일부 관련 타입이나 순수 판정을 시험했어도 해당 T 전체 통과로 세지 않았습니다.

## 미충족·제한·실패 이력

- **2028 공휴일 공식 관보 대조 미충족:** KASI가 아직 공식 발표 전이라고 명시한 달력자료만 확인했습니다. 내장값을 확정 자료라고 표시하지 않으며 `HolidayCatalog.IsProvisional(2028)` 및 `Holidays/SOURCES.md`에 구분했습니다. 2026·2027은 실제 관보 표와 대조했습니다. 출시 전 2028의 공식 자료 재확인이 필요합니다.
- 계획과 QA 기대값을 서로 맞추기 위해 수정한 곳은 없습니다. 이번 구현 범위에서 원문끼리 해결할 수 없는 동작 충돌은 발견하지 않았습니다.
- 저장 형태는 확정했지만 실제 파일 저장·재시작·재생성/포인터 전개·목표/크레딧 계산·PROVEN/상태 판정·화면 흐름은 다음 Step입니다. 이번에는 JSON 메모리 왕복과 직접 만든 칸의 판정을 시험했습니다.
- 지역 CheckMove는 변경 근무자를 좁힌 뒤 앞뒤 이력을 포함해 다시 평가합니다. 구간을 더 세밀히 자르는 최적화는 없으며, 해당 월 중간 이동 1,000개에서 전체 Evaluate 증감과 일치했습니다.
- 초기 시험 컴파일은 xUnit2031 분석기 2건으로 실패했습니다. Assert.Single 필터 오버로드로 수정 후 통과했습니다. 가상 시작 기록 추가 중 nullable 오류 1건은 명시적 null 가드로 수정했습니다.
- 강도 행렬 시험 4건은 시험이 이미 교체한 ‘변경 전’ 칸을 다시 제거하려 해 실패했습니다. QA 기대값은 유지하고 시험의 이동 입력을 실제 현재 칸으로 바로잡은 뒤 통과했습니다.
- 기존 Step 1의 GATE-MODULE 제한은 이 Step에서 재시험·해결하지 않았습니다.

## 변경 파일 전체


일반 실행 실측: F30 486 slots / 30 workers: Evaluate=1.911ms, violations=68 (워밍업 뒤 1회).

총 83개 파일(수정 5개, 신규 78개).

- `Directory.Packages.props`
- `DutySetter.sln`
- `README.md`
- `docs/step2-results.md`
- `src/DutySetter.Domain/Calendar/DayClassifier.cs`
- `src/DutySetter.Domain/Calendar/DayResolver.cs`
- `src/DutySetter.Domain/Calendar/EmploymentPeriod.cs`
- `src/DutySetter.Domain/Defaults/DefaultSettings.cs`
- `src/DutySetter.Domain/Determinism/StableHash.cs`
- `src/DutySetter.Domain/DutySetter.Domain.csproj`
- `src/DutySetter.Domain/GlobalUsings.cs`
- `src/DutySetter.Domain/Holidays/HolidayCatalog.cs`
- `src/DutySetter.Domain/Holidays/SOURCES.md`
- `src/DutySetter.Domain/Holidays/holidays-kr.json`
- `src/DutySetter.Domain/Metrics/FairnessGroupBuilder.cs`
- `src/DutySetter.Domain/Metrics/FairnessMetrics.cs`
- `src/DutySetter.Domain/Model/ConfirmedRoster.cs`
- `src/DutySetter.Domain/Model/DateException.cs`
- `src/DutySetter.Domain/Model/DraftRoster.cs`
- `src/DutySetter.Domain/Model/Enums.cs`
- `src/DutySetter.Domain/Model/FairnessBaseline.cs`
- `src/DutySetter.Domain/Model/FairnessCriteria.cs`
- `src/DutySetter.Domain/Model/HistoryInfo.cs`
- `src/DutySetter.Domain/Model/Holiday.cs`
- `src/DutySetter.Domain/Model/OutputSettings.cs`
- `src/DutySetter.Domain/Model/PatternTrack.cs`
- `src/DutySetter.Domain/Model/RosterCell.cs`
- `src/DutySetter.Domain/Model/RosterSnapshot.cs`
- `src/DutySetter.Domain/Model/RuleConfig.cs`
- `src/DutySetter.Domain/Model/Settings.cs`
- `src/DutySetter.Domain/Model/ShiftTimes.cs`
- `src/DutySetter.Domain/Model/ShiftType.cs`
- `src/DutySetter.Domain/Model/StartPositions.cs`
- `src/DutySetter.Domain/Model/TurnEvent.cs`
- `src/DutySetter.Domain/Model/Violation.cs`
- `src/DutySetter.Domain/Model/Worker.cs`
- `src/DutySetter.Domain/Rules/DayBalanceRule.cs`
- `src/DutySetter.Domain/Rules/EvaluationContext.cs`
- `src/DutySetter.Domain/Rules/FairnessRule.cs`
- `src/DutySetter.Domain/Rules/IRule.cs`
- `src/DutySetter.Domain/Rules/MaxConsecutiveRule.cs`
- `src/DutySetter.Domain/Rules/MinRestHoursRule.cs`
- `src/DutySetter.Domain/Rules/PatternOrderRule.cs`
- `src/DutySetter.Domain/Rules/PatternRunLengthRule.cs`
- `src/DutySetter.Domain/Rules/RosterEvaluator.cs`
- `src/DutySetter.Domain/Rules/RosterView.cs`
- `src/DutySetter.Domain/Rules/RuleHistory.cs`
- `src/DutySetter.Domain/Rules/RuleTypes.cs`
- `src/DutySetter.Domain/Rules/ShiftSpecificRules.cs`
- `src/DutySetter.Domain/Rules/StaffingRule.cs`
- `src/DutySetter.Domain/Rules/StructuralChecks.cs`
- `src/DutySetter.Domain/Rules/UnavailableRule.cs`
- `src/DutySetter.Domain/Rules/WorkRelationRule.cs`
- `src/DutySetter.Domain/Validation/SettingsNormalizer.cs`
- `src/DutySetter.Domain/Validation/SettingsValidator.cs`
- `src/DutySetter.Domain/Validation/ValidationIssue.cs`
- `tests/DutySetter.Domain.Tests/CumulativeMetricsTests.cs`
- `tests/DutySetter.Domain.Tests/DayResolverTests.cs`
- `tests/DutySetter.Domain.Tests/DutySetter.Domain.Tests.csproj`
- `tests/DutySetter.Domain.Tests/EmploymentPeriodTests.cs`
- `tests/DutySetter.Domain.Tests/F6MetricsTests.cs`
- `tests/DutySetter.Domain.Tests/FairnessGroupTests.cs`
- `tests/DutySetter.Domain.Tests/GlobalUsings.cs`
- `tests/DutySetter.Domain.Tests/HolidayCatalogTests.cs`
- `tests/DutySetter.Domain.Tests/ModelRoundTripTests.cs`
- `tests/DutySetter.Domain.Tests/PatternRuleTests.cs`
- `tests/DutySetter.Domain.Tests/PerformanceTests.cs`
- `tests/DutySetter.Domain.Tests/RuleCanAssignPatternPropertyTests.cs`
- `tests/DutySetter.Domain.Tests/RuleCanAssignPropertyTests.cs`
- `tests/DutySetter.Domain.Tests/RuleCheckMovePropertyTests.cs`
- `tests/DutySetter.Domain.Tests/RuleEvaluateTests.cs`
- `tests/DutySetter.Domain.Tests/RuleStrengthMatrixTests.cs`
- `tests/DutySetter.Domain.Tests/SettingsValidatorTests.cs`
- `tests/DutySetter.Domain.Tests/StableHashTests.cs`
- `tests/DutySetter.Domain.Tests/StructuralChecksTests.cs`
- `tests/DutySetter.Domain.Tests/ValidationBoundaryTests.cs`
- `tests/DutySetter.Domain.Tests/WorkRelationRuleTests.cs`
- `tests/DutySetter.Domain.Tests/packages.lock.json`
- `tests/DutySetter.TestFixtures/DutySetter.TestFixtures.csproj`
- `tests/DutySetter.TestFixtures/RosterFixtures.cs`
- `tests/DutySetter.TestFixtures/packages.lock.json`
- `tests/tools/verify_architecture.py`
- `tests/tools/verify_stable_hash_processes.py`
