# Step 3 생성 엔진 — 구현·검증 결과

작업일: 2026-12-04. WPF worktree / 브랜치 `WPF`, 시작 커밋 `77df18c` (`4d4a6f8`의 Step 2 위).

근거는 develop worktree의 `docs/plans/duty-setter-plan.md` Step 3와 §5, QA worktree의 `docs/qa/customization-matrix.md`입니다. 두 원문과 시험 기대값은 수정하지 않았습니다. 커밋·푸시·PR은 수행하지 않았습니다.

## 범위와 저장 호환성

순번/패턴 전개, 트랙별 복귀 우선 보류, 예외·기간·이월·복원 확인, 안전한 조정, 집단별 쿼터·실적/크레딧 장부, 포트 위 사전검사·진단, 백트래킹·지역 탐색·증분 목적 상태와 결정적 PRNG를 구현했습니다.

**Step 2 저장 레코드·필드·JSON 다형 구분자 변경 없음.** 실행 요청/결과·한도·증거·복원 확인은 Engine의 새 실행용 DTO입니다. 기존 `Settings`, `DraftRoster`, `ConfirmedRoster`, `StartPositions`, `FairnessGroupLedger`를 그대로 사용하며 메모리 JSON 왕복·기존 Domain 시험을 함께 실행합니다.

Domain의 변경은 `Rules/PatternOrderRule.cs` 한 곳의 평가 보정입니다. 확인한 새 PatternVersion을 적용할 때 과거 버전의 근무 구간을 새 주기로 재해석하지 않습니다. 과거 이력은 휴식·시간 검사에는 계속 제공하고, 새 패턴의 첫 구간은 확인된 시작 위치로 평가합니다. 저장 형태는 바뀌지 않았습니다.

App/Storage/Output 소스와 실제 파일 저장·화면 흐름은 변경하지 않았습니다. `BackgroundProbe`는 계획대로 App이 실제 생성 호출로 전환될 때까지 남겨 두었습니다.

## 구현상 중요한 동작

- 필수 휴가의 LoseTurn/ReturnFirst는 조정 설정과 독립입니다. 보류자 선발은 일반 포인터를 움직이지 않으며, 중복 적립·같은 날 동일인 중복 선발을 막습니다. 기간 밖은 보류를 적립하지 않고 퇴사·명단 탈퇴·정책 변경은 제거 이력을 남깁니다.
- 구조 제약으로 배정할 수 없는 칸은 Unfilled로 남기고 사유를 반환합니다. 조정은 전체 근무표의 CheckMove로 필수 위반 증가를 막고, 보류 이행 칸은 이동하지 않습니다.
- 날짜 예외와 수요 0은 DayResolver 결과를 사용합니다. 공평 집단의 비교·쿼터·누적은 집단별이며 한 사람이 서로 다른 집단에 참여해도 실적이 섞이지 않습니다. 신규·미래 입사자가 비교에 참여하기 시작할 때 기존 최솟값에서 시작하며 입사 전 빚을 만들지 않습니다.
- 공정성의 PatternOff를 완성해 떨어진 근무일이 한 근무 구간으로 합쳐지지 않게 합니다. 근무 구간은 지키면서 휴무 길이 3일을 그대로 강제하지 않는 T14를 시험했습니다.
- Precheck는 솔버 포트 위에서 가용 슬롯 매칭, 작은 일자 관계 문제의 전수 확인, 연속 상한 창, 필수 횟수 편차 0의 모순을 검사합니다. 미완료 전수 확인은 증명으로 표시하지 않습니다.
- Exhausted 진단은 필수 규칙을 하나씩 제거해 재시도하되 휴가·필요 인원·기간 사실은 완화 제안에서 제외합니다. 한도 실패는 BUDGET, 순서대로의 충돌은 PATTERN_CONFLICT이며 PROVEN으로 표현하지 않습니다.
- 권장 공평 목표 미달은 초안을 유지한 `OK_WITH_WARNINGS`와 `BUDGET` 메타데이터로 반환하며 불가능 증명으로 표시하지 않습니다. 필수 목표 실패의 진단 보고와 구분합니다.
- 동일 시드의 후보 순서·목적·산출물은 결정적입니다. 기본 시드는 활성 입력을 해시해 만들며 비활성 규칙·이름·색상·주 시작일 변경이 배정을 바꾸지 않도록 분리했습니다.

## 재현 명령

저장소 루트에서 실행했습니다. 최종 숫자·게이트 원시 출력은 아래 자동 집계에 기록합니다.

```powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step3/final-release
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_engine_processes.py
git diff --check
```

Engine 회귀의 커버리지는 시간 게이트/성능 시험을 제외하고 별도 수집합니다. 시간 판정은 일반 전체 실행의 Stopwatch 실측을 사용합니다.

```powershell
dotnet test tests/DutySetter.Engine.Tests -c Release --no-build --filter "FullyQualifiedName!~SolverGateTests&FullyQualifiedName!~PerformanceTests" --collect:"XPlat Code Coverage" --logger trx --results-directory artifacts/step3/final-coverage2
```

## 충족한 T ID — Step 3 엔진 배정 범위

다음은 ‘Step 3 판정’ 부분의 통과이며 같은 T의 후속 화면·파일 저장·출력까지 완료했다는 의미는 아닙니다.

| 시험 | 확인한 결과/주 시험 |
|---|---|
| T03 | 12월 26슬롯·6/6/4/5/5, 다음 C/C, 1월 02/04 C·29/30 B·각 5회, 28/29/30/31일 월 (`QueueTests`, `DayClassTests`) |
| T04–T06, T31 | 휴일 편집·삭제 표시 갱신 우선과 실제 전개, 독립 순번·공유 날짜 종류, 무근무/0명 월, 범위 밖 생성 허용·휴일 정보 미포함 메타데이터 (`DateExceptionTests`, `DayClassTests`) |
| T08 | 혼합 Queue/Pattern 합산과 하루 상한·시각 검사. 수요는 PeoplePerDay 단일 값 (`RestRuleTests`, 기존 검증 회귀) |
| T09–T10 | 휴가 끔/권장 유지, 필수 건너뜀, 양쪽 2명·부분 충원·전원 불가·포인터 (`QueueTests`) |
| T11–T13 | F-4 전개·단계 길이·휴가 전진, 안전한 대체/불가, 휴무 3일 14건·상한 5일 13건의 기존 Evaluate 및 엔진 상태 (`SequentialTests`, `DayClassTests`, Domain 회귀) |
| T14 | 전부 휴무+수요 없음/양수 필수 대조, 입력 형식, 공정성의 짧은 휴무·필수 근무 구간 유지 (`QaRegressionTests`, Domain 회귀) |
| T15–T17 | 12월 각 규칙 15건/1월 16건과 강도 상태, 최소 휴식/가능자, 중첩 생성 거부·경계 0/1분 (`RestRuleTests`, `FairnessTests`, `InfeasibleTests`) |
| T18 | 4개 기준 및 하나씩 끔, F-6 G4 20시드, 편차 0 PROVEN, 시간 1시간 BUDGET·최대/최소 근거 (`SolverGateTests`, `FairnessGroupTests`, `InfeasibleTests`, `FairnessTests`) |
| T19–T21 | Exact/Minimum 지정 수요, 권장 부족 초안, 124슬롯·개인 상한, 모드 검증·패턴 첫 위치·실제 말일 상태, Queue 공정성의 포인터/보류 미사용, 결정성 (`FairnessTests`, `QaRegressionTests`, `PositionRecoveryTests`, `DeterminismTests`) |
| T22 | F-OWN 4/4/7/5/5·2칸 이동·포인터 유지, 필수 균형 충돌, F-4 6개월 수치, 필수 휴무 2일/상한 6일 이동 0과 완화 시 2칸 (`CarryForwardTests`, `PatternBalanceTests`) |
| T23–T25 | 전달 확정·무근무 월, 저장값/와일드카드·ambiguous, 추가/재정렬/제거, 버전 확인, 마지막 순서대로 상태로 복귀·새 장부 (`CarryForwardTests`, `PositionRecoveryTests`) |
| T26 | W6 크레딧 0/10, 1월 7/7/9/9/9/21 또는 9/9/11/10/10/13, F-6 6개월 목표 (`BalanceLedgerTests`) |
| T27 | 말일 B→E 수정 및 저장 포인터 불일치의 확인 요청·다음 차례 제안 (`CarryForwardTests`, `PositionRecoveryTests`) |
| T36 | 필요2/가능1 PROVEN, F-REST 원인 2개 EXHAUSTED, 10노드 BUDGET, 실행 중/사전 취소의 Draft·Report 없음과 이전 초안 불변 (`InfeasibleTests`, `SolverGateTests`, `PerformanceTests`) |
| T37 | 두 모드×끔/권장/필수, 성공에 필수 위반 없음, 비활성 규칙과 기본 시드의 영향 없음 (`RuleSeverityMatrixTests`, `DeterminismTests`) |
| T38–T39 | 휴일/일요일 근무·평일 휴무 예외의 정확한 담당자, 수요 0/2·포인터·상속 (`DateExceptionTests`) |
| T40–T41 | 기간의 정확한 순번, 기간 밖 보류 없음·양수 수요 결원/PROVEN, 야간 시작 날짜·패턴 입사일부터 전개 (`QueueTests`, `SequentialTests`, `InfeasibleTests`, Domain 회귀) |
| T42–T43 | 복귀 우선 정확한 담당자·포인터, 복수 보류의 순서·중복 방지·조정 독립 (`QueueTests`) |
| T44–T45 | JSON 메모리 왕복 뒤 보류 이월, 누락 상태 원입력 재생, 퇴사/정책 변경 제거, 이행 칸 이동 제외 (`CarryForwardTests`, `PositionRecoveryTests`, `QaRegressionTests`, `FairnessGroupTests`) |
| T46–T48, T50 | 순서대로 관계 충돌, 공정성 관계 PROVEN/대안 배정, C의 두 트랙 충족, 같이+분리 공존 (`WorkRelationTests`, 기존 형식 검증 회귀) |
| T51 | 상이 집단·한 칸 한 집단·집단별 쿼터, 신규/미래 입사 최솟값, 무기회 크레딧0·하루2슬롯 상한2, 실제/크레딧 분리 (`FairnessGroupTests`, `BalanceLedgerTests`, `PatternBalanceTests`) |

T01/T02/T07 등의 기존 Domain 입력 판정은 전체 솔루션 회귀로 유지합니다. 이번 Step의 원문 기대값을 낮추거나 다른 값으로 바꾼 시험은 없습니다.

## 미충족과 제한

- G3·G4가 필수 게이트입니다. 아래 최종 실측에서 이 둘의 통과 여부를 기록합니다. 둘 다 통과하므로 조건부 CP-SAT 구현은 수행하지 않았습니다.
- G1·G2·G5는 계획 §7.5에 따라 seed 0을 1회씩 측정했습니다. 20시드 전체 통과를 주장하지 않습니다. G1의 공평/5초 및 G2의 20초 미달은 규모 제한으로 남기며 목표를 낮추지 않았습니다. 권장 공평 위반을 가진 근무표는 실제 Evaluate 경고를 반환합니다.
- 탐색은 노드/이동 한도로 끝나며 모든 설정에서 공평 목표에 도달한다는 보장은 없습니다. BUDGET은 불가능 증명이 아닙니다. 작은 일자 관계 전수 검사는 20,000방문을 넘으면 증명하지 않고 일반 솔버에 넘깁니다.
- T24·T25·T27·T31·T36·T44·T45의 화면·실제 파일 저장/재시작·취소 UI 부분과 T28–T30·T32–T35·T49·T52의 후속 통합은 해당 Step 배정대로 남아 있습니다. 보류 재시작은 이번에는 저장 레코드의 JSON 메모리 왕복 뒤 엔진 재호출로 확인했습니다.
- 현재 앱 화면은 Step 1 출력 검증용이며 새 생성 엔진은 제품 UI에 아직 연결하지 않았습니다. 파일 저장·인쇄 장비·Excel·DPI·Step 1 모듈 격리 게이트는 재검증하지 않았습니다.
- 2028 공휴일 원문 대조 제한은 Step 2 문서 그대로이며 이번에 데이터 갱신이나 공식 확정 여부 재조사를 하지 않았습니다.

## 실행 중 수정한 실패

- 초기 시험의 Assert.Single 필터 사용이 xUnit2031 경고를 오류로 올려 수정했습니다.
- 관계 시험이 기존 DAILY_STAFFING ID를 중복 등록해 CONFIG_INVALID가 된 입력을 수정했습니다. QA 기대 동작은 유지했습니다.
- FsCheck 속성과 출력 도우미를 같은 시험 클래스에 두었을 때 출력 도우미 수명 오류가 발생해 클래스를 분리하고 실측 게이트를 직렬 실행했습니다.
- 패턴 공정성의 휴무 칸 보완과 새 버전의 과거 구간 재해석 방지는 회귀 시험을 추가해 검증했습니다. 저장 레코드는 그대로입니다.
- 첫 솔루션 TRX 실행은 파일 이름을 고정해 두 DLL의 로그가 덮어써졌습니다. 최종 실행은 기본 고유 TRX 이름으로 각 DLL의 결과를 보존합니다.

## 현재 앱 실행 명령

```powershell
Set-Location '.'
dotnet run --project .\src\DutySetter.App\DutySetter.App.csproj -c Release
```

## 최종 실측 및 변경 파일

초기 전체 솔루션 시험 결과: **324 통과 / 0 실패 / 0 건너뜀** (Domain 163, Engine 161). 이 수치는 당시 시험 통과 수이며 Step 3 전체 충족을 보장하지 않습니다. 이후 QA가 누적 집단·사전검사·복원·결정성 결함과 시험 단언 공백을 확인했으므로 기존의 “엔진 배정 T 미충족 없음” 판정을 철회합니다. 수정 및 재검증 결과는 아래 「QA 결함 수정」 절에 별도로 기록합니다. 규모 측정 G1·G2 미달과 후속 Step 통합은 앞 절의 제한으로 남습니다. G1·G2·G5 측정 시험의 통과는 측정 자체가 완료됐다는 뜻이며 게이트 달성과 구분합니다.

| 최종 확인 | 실제 결과 |
|---|---|
| `dotnet restore DutySetter.sln --locked-mode` | 종료 0 |
| `dotnet build DutySetter.sln -c Release` | 종료 0, 경고 0 / 오류 0 |
| 전체 `dotnet test` | 종료 0, 324/324 |
| `verify_architecture.py` | PASS |
| `verify_banned_api.py` | Domain·Engine 각 4개 금지 API의 RS0030 컴파일 거부 PASS |
| `verify_engine_processes.py` | 독립 .NET 프로세스 2개의 실제 DraftRoster JSON 15,183바이트 일치 |
| `git diff --check` | 종료 0 (Git의 LF→CRLF 안내만 출력) |

커버리지 전용 실행은 **155 통과 / 0 실패 / 0 건너뜀**, Engine 줄 98.07%, 분기 94.26%입니다. 공정성 탐색 코드까지 포함한 Engine 전체 집계이며 Domain 수치는 이번 커버리지 수집 대상에 포함하지 않았습니다.

커버리지 XML: `artifacts/step3/final-coverage2/295cacbb-ab9b-4285-8519-9cbde7a331bb/coverage.cobertura.xml`.

- `artifacts/step3/final-release/최경태_DESKTOP-JOKP432_2026-12-04_02_20_03.trx`: 통과 163, 실패 0, 미실행 0.
- `artifacts/step3/final-release/최경태_DESKTOP-JOKP432_2026-12-04_02_20_04.trx`: 통과 161, 실패 0, 미실행 0.

최종 일반 실행의 원시 실측(밀리초, 프로파일러/커버리지 미적용):

```text
F30 486 slots / 30 workers: Evaluate=3.392ms, violations=68
G2 seed=0 pass=False status=OK_WITH_WARNINGS confidence= ms=27328.447 hard=0 fair=1 nodes=0 moves=20000
G4 seed=0 status=OK ms=2.577 moves=0 total=10,10,10,11,10,11 weekend=3,3,3,3,3,3 hours=70,70,70,78,70,76
G4 seed=1 status=OK ms=3.800 moves=0 total=11,10,11,10,10,10 weekend=3,3,3,3,3,3 hours=78,70,76,70,70,70
G4 seed=2 status=OK ms=3.075 moves=0 total=10,10,11,10,11,10 weekend=3,3,3,3,3,3 hours=70,70,78,70,76,70
G4 seed=3 status=OK ms=2.438 moves=0 total=11,10,10,10,11,10 weekend=3,3,3,3,3,3 hours=78,70,70,70,76,70
G4 seed=4 status=OK ms=3.186 moves=0 total=10,10,10,11,10,11 weekend=3,3,3,3,3,3 hours=70,70,70,76,70,78
G4 seed=5 status=OK ms=2.321 moves=0 total=11,11,10,10,10,10 weekend=3,3,3,3,3,3 hours=76,78,70,70,70,70
G4 seed=6 status=OK ms=2.347 moves=0 total=11,10,10,11,10,10 weekend=3,3,3,3,3,3 hours=76,70,70,78,70,70
G4 seed=7 status=OK ms=3.119 moves=0 total=11,10,11,10,10,10 weekend=3,3,3,3,3,3 hours=78,70,76,70,70,70
G4 seed=8 status=OK ms=2.330 moves=0 total=10,10,11,11,10,10 weekend=3,3,3,3,3,3 hours=70,70,78,76,70,70
G4 seed=9 status=OK ms=3.543 moves=0 total=10,10,11,11,10,10 weekend=3,3,3,3,3,3 hours=70,70,76,78,70,70
G4 seed=10 status=OK ms=2.594 moves=0 total=11,10,10,10,10,11 weekend=3,3,3,3,3,3 hours=76,70,70,70,70,78
G4 seed=11 status=OK ms=2.223 moves=0 total=10,11,10,10,11,10 weekend=3,3,3,3,3,3 hours=70,76,70,70,78,70
G4 seed=12 status=OK ms=3.129 moves=0 total=11,10,10,10,10,11 weekend=3,3,3,3,3,3 hours=78,70,70,70,70,76
G4 seed=13 status=OK ms=2.279 moves=0 total=10,10,11,10,10,11 weekend=3,3,3,3,3,3 hours=70,70,78,70,70,76
G4 seed=14 status=OK ms=4.392 moves=0 total=10,10,11,11,10,10 weekend=3,3,3,3,3,3 hours=70,70,78,76,70,70
G4 seed=15 status=OK ms=2.340 moves=0 total=10,10,11,10,10,11 weekend=3,3,3,3,3,3 hours=70,70,76,70,70,78
G4 seed=16 status=OK ms=2.669 moves=0 total=10,10,10,11,11,10 weekend=3,3,3,3,3,3 hours=70,70,70,78,76,70
G4 seed=17 status=OK ms=3.511 moves=0 total=10,10,11,10,10,11 weekend=3,3,3,3,3,3 hours=70,70,76,70,70,78
G4 seed=18 status=OK ms=2.218 moves=0 total=10,10,10,10,11,11 weekend=3,3,3,3,3,3 hours=70,70,70,70,78,76
G4 seed=19 status=OK ms=2.217 moves=0 total=11,11,10,10,10,10 weekend=3,3,3,3,3,3 hours=76,78,70,70,70,70
G1 seed=0 pass=False status=OK_WITH_WARNINGS confidence= ms=13376.319 hard=0 fair=1 nodes=487 moves=20000
G3 status=INFEASIBLE, confidence=EXHAUSTED, ms=11.514, nodes=46, rules=288730b6-2483-f1b2-3c36-01203e7aab66,fdf1f524-85c7-d378-98ee-3d7b26a1c6ed
F-OWN Generate=0.982ms, status=OK
F-30 failure diagnosis=81.474ms, confidence=BUDGET, nodes=10
G5 seed=0 pass=True status=OK_WITH_WARNINGS confidence= ms=2385.401 hard=0 fair=5 nodes=280 moves=20000
```

G3는 필수 원인 2개와 정체일 2026-12-03을 확인했습니다. G4의 20시드는 모두 위반 0, 각 62슬롯·주말 각 3회·총 횟수 편차 1·시간 편차 8시간입니다. G1은 공평 위반 1과 5초 초과, G2는 필수 위반 0이지만 20초 초과, G5는 필수 위반 0/20초 이내입니다. 권장 공평 미달의 BUDGET 안내는 Evaluation.Notes에 기록되며 위 원시 출력의 confidence 필드는 필수 실패 Report용이므로 공란입니다.

변경 파일 48개(기존 4개 수정, 44개 신규; 산출 로그는 Git 제외 artifacts에 보관):

```text
DutySetter.sln
README.md
docs/step3-results.md
src/DutySetter.Domain/Rules/PatternOrderRule.cs
src/DutySetter.Engine/Carry/BalanceLedger.cs
src/DutySetter.Engine/Carry/PositionRecovery.cs
src/DutySetter.Engine/Carry/QueueStateRecovery.cs
src/DutySetter.Engine/Diagnosis/Diagnoser.cs
src/DutySetter.Engine/Diagnosis/Precheck.cs
src/DutySetter.Engine/EngineContext.cs
src/DutySetter.Engine/Fairness/BacktrackingSolver.cs
src/DutySetter.Engine/Fairness/LocalSearch.cs
src/DutySetter.Engine/Fairness/Objective.cs
src/DutySetter.Engine/Fairness/ObjectiveState.cs
src/DutySetter.Engine/Fairness/PatternCompletion.cs
src/DutySetter.Engine/Generator.cs
src/DutySetter.Engine/GlobalUsings.cs
src/DutySetter.Engine/Ports/IFairnessSolver.cs
src/DutySetter.Engine/Prng.cs
src/DutySetter.Engine/Sequential/Adjuster.cs
src/DutySetter.Engine/Sequential/DeferredTurns.cs
src/DutySetter.Engine/Sequential/QueueExpander.cs
src/DutySetter.Engine/Sequential/SequentialExpander.cs
tests/DutySetter.Engine.Tests/BalanceLedgerTests.cs
tests/DutySetter.Engine.Tests/CarryForwardTests.cs
tests/DutySetter.Engine.Tests/DateExceptionTests.cs
tests/DutySetter.Engine.Tests/DayClassTests.cs
tests/DutySetter.Engine.Tests/DeterminismTests.cs
tests/DutySetter.Engine.Tests/DutySetter.Engine.Tests.csproj
tests/DutySetter.Engine.Tests/EngineFixtures.cs
tests/DutySetter.Engine.Tests/FairnessGroupTests.cs
tests/DutySetter.Engine.Tests/FairnessTests.cs
tests/DutySetter.Engine.Tests/GlobalUsings.cs
tests/DutySetter.Engine.Tests/InfeasibleTests.cs
tests/DutySetter.Engine.Tests/PatternBalanceTests.cs
tests/DutySetter.Engine.Tests/PerformanceTests.cs
tests/DutySetter.Engine.Tests/PositionRecoveryTests.cs
tests/DutySetter.Engine.Tests/QaRegressionTests.cs
tests/DutySetter.Engine.Tests/QueueTests.cs
tests/DutySetter.Engine.Tests/RestRuleTests.cs
tests/DutySetter.Engine.Tests/RuleSeverityMatrixTests.cs
tests/DutySetter.Engine.Tests/SequentialTests.cs
tests/DutySetter.Engine.Tests/SolverGateTests.cs
tests/DutySetter.Engine.Tests/TestExecution.cs
tests/DutySetter.Engine.Tests/WorkRelationTests.cs
tests/DutySetter.Engine.Tests/packages.lock.json
tests/tools/verify_architecture.py
tests/tools/verify_engine_processes.py
```


## 보강

2026-12-10, 커밋 전 QA의 Step 2 P2 검증 공백 3건을 보강했습니다. 시작 시 브랜치 `WPF`와 기존 미커밋 Step 3 변경을 확인했으며 이를 유지했습니다. 기대값 출처는 QA worktree `docs/qa/customization-matrix.md` §4.1(P/F/B 픽스처), T09·T13·T15·T16·T18·T19·T22·T37·T48·T52와 S42입니다. QA 문서/계획/제품 구현을 기대값에 맞춰 수정하지 않았습니다.

### 보강 내용과 판정

| ID | 변경 파일 | 보강한 검증 | 결과 |
|---|---|---|---|
| T37 | `tests/DutySetter.Domain.Tests/RuleStrengthMatrixTests.cs` | 기존 9종(유형별 4하위 항목 포함)을 두 모드×필수/권장에서 검사. 반환 목록 길이와 날짜·칸(Date/WorkerId/ShiftTypeId/SlotIndex)의 고정 기대 목록을 대조한 후 ruleId/Kind/Severity 검사. 꺼짐 Evaluate/CanAssign/CheckMove 대조 유지. 관계는 QA 배정대로 T46–T50 시험에서 검사 | 4 이론 조합 통과. 활성 규칙이 빈 목록을 반환하면 반드시 실패 |
| T48 | `tests/DutySetter.Domain.Tests/WorkRelationRuleTests.cs` | 기존 09–17 중첩 입력에 06–14 오전/14–22 저녁 비중첩 입력 추가. 같은 날짜·다른 트랙 A/B의 같이 0건/분리 1건 및 위반 날짜·양쪽 실제 칸 고정 단언 | 2 입력 통과 |
| T52 | `tests/DutySetter.Domain.Tests/ModelRoundTripTests.cs` | Settings/Draft/Confirmed 및 중첩 레코드의 필수 JSON 키를 명시 목록으로 검사. RuleParams의 `$type` 검사. 역직렬화 후 원본 각 속성 값을 `Assert.Equivalent(..., strict:true)`로 직접 비교하며 재직렬화 비교 제거. 예외·기간·관계·단계·보류·이벤트·장부·시드·이력 출처/부족·보관 위반·출력 옵션·4가지 칸 상태를 채우고 주요 값은 리터럴로도 직접 단언 | 1 시험 통과. JSON 속성 누락은 필수 키 검사, 복원 값 변조는 원본 필드 비교에서 실패 |

T37의 기대값은 생산 `Evaluate`, 생성 엔진 또는 실제 결과를 호출해 산출하지 않았습니다. P의 A 12-03 미드→나이트 변경은 순서대로 순서 위반 1칸(03), 공정성 구간 순서 위반 2칸(03·04), 구간 길이 위반 2칸(03·04)을 고정했습니다. P의 연속 상한 5일은 13건(개인 4/3/3/3), 나이트 후 휴무 3일은 14건(3/4/4/3)의 각 날짜·칸을 열거했습니다. 금지 나이트→모닝과 최소 11시간은 각 15건/짝수일 모닝 칸, P 모닝 수요 2는 31일/모닝 결원 slot 1을 단언합니다. 총 횟수 허용 0은 F의 62÷6으로 1개 전역 위반(월 전체 날짜·실제 칸 없음), 균형은 T22의 1월 각 5회+개시 6/6/4/5/5로 누적 11/11/9/10/10의 1개 전역 위반을 고정했습니다. 휴가·유형 연속·빈 가능자 항목은 해당 QA 조건을 고립한 직접 입력으로 위반 1건/해당 날짜·칸을 검사합니다.

T52의 숫자·문구는 기존 왕복 픽스처의 보존 값과 서로 구별되는 비기본 입력이며 운영 계산 결과를 기대값으로 사용하지 않습니다. 필수 키는 직렬화 결과나 리플렉션으로 생성하지 않은 명시 목록입니다. 원본 객체의 속성 값은 JSON으로 변환하지 않고 복사본의 속성 값과 대조합니다. 스냅숏 이후 설정 변경/재시작·재확정·출력 통합의 후속 Step 범위는 기존 제한대로이며 이번 결과를 T52 전체 제품 흐름 통과로 확대하지 않습니다.

이번 보강 시험은 처음 실행부터 통과했으며 새로 드러난 제품 구현 결함은 없습니다. 따라서 추가 제품 코드 수정이나 Step 2 저장 형태 변경은 없습니다. 이번 요청의 변경 파일은 위 시험 3개와 `docs/step3-results.md` 총 4개입니다. 커밋·푸시는 하지 않았습니다.

### 실행 명령 및 실제 결과

```powershell
dotnet test tests/DutySetter.Domain.Tests -c Release --filter 'FullyQualifiedName~RuleStrengthMatrixTests|FullyQualifiedName~T48_CrossTrack'
dotnet test tests/DutySetter.Domain.Tests -c Release --filter FullyQualifiedName~ModelRoundTripTests
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step3/reinforcement-20261210
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
git diff --check
```

| 검증 | 실제 결과 |
|---|---|
| T37/T48 대상 실행 | 통과 6 / 실패 0 / 건너뜀 0 |
| T52 대상 실행 | 통과 1 / 실패 0 / 건너뜀 0 |
| 전체 솔루션 `dotnet test` | **통과 325 / 실패 0 / 건너뜀 0** (Domain 164, Engine 161) |
| 잠금 복원 | 종료 0 |
| Release 전체 빌드 | 종료 0, **경고 0 / 오류 0** |
| architecture | PASS |
| banned API | Domain·Engine RS0030 거부 확인 PASS |
| stable hash processes | 별도 프로세스 2개, 실제 해시 벡터 3개 일치 PASS |
| engine processes | 별도 프로세스 2개, 실제 DraftRoster 15,183바이트 일치 PASS |
| diff check | 종료 0, 공백 오류 없음(LF→CRLF 안내만 출력) |

전체 시험 TRX:

- `artifacts/step3/reinforcement-20261210/최경태_DESKTOP-JOKP432_2026-12-10_01_04_07.trx`: 164 통과 / 0 실패 / 0 미실행.
- `artifacts/step3/reinforcement-20261210/최경태_DESKTOP-JOKP432_2026-12-10_01_04_08.trx`: 161 통과 / 0 실패 / 0 미실행.

Step 1 패키지 출력용 `verify_xlsx.py`는 이번 Domain 검증 보강 범위에서 재실행하지 않았습니다. 출력·실제 파일 저장·UI 통합의 미확인 항목과 G1/G2 규모 제한은 앞 절 그대로입니다. 재현 가능한 전체 시험·빌드·아키텍처/금지 API/결정성 검증 결과는 위 표와 같습니다.


## QA 결함 수정

2026-12-10. 관제에서 전달한 P1 2건/P2 5건을 각각 실패 시험으로 재현한 뒤 수정했습니다. WPF 브랜치의 기존 미커밋 작업을 유지했습니다. Step 2 저장 레코드·필드·JSON 구분자는 변경하지 않았고 커밋·푸시는 하지 않았습니다.

기대값은 QA 매트릭스 §3의 공평 집단/U11, T18·T23·T24·T27·T37·T51과 계획 I-5/I-34, AC8/AC10, §5.4/§5.5에서 가져왔습니다. 예상 위반 수·범위·복원 위치·배정 횟수·편차 한계를 실제 구현 출력으로 산출하지 않았습니다.

### 결함별 실패 재현과 수정

| 결함 | 수정 전 실패 증거 | 수정 및 고정 기대값 |
|---|---|---|
| P1 Precheck의 기간 밖 누적 포함 | `QaDefectRegressionTests.T51_OutsidePeriodBalanceNeverEntersDivisibilitySum`: A/B 누적0, 퇴사 C 누적1/3, 수요2에서 기존 구현이 PROVEN(합계3/5, 인원2)을 반환하여 Assert.Null 실패 | 비교 대상 ID 집합을 누적 합계에도 동일하게 적용. 사전검사 불가 보고 없음, 실제 Generate도 A/B/C=1/1/0·OK 고정 |
| P1 집단 혼합/Last() | `T51_GroupChangeUsesDemandLineageNotOverlappingWorkers`: AB=10/10, BC=1/1, AB에 D 추가. 저장 장부 순서에 따라 새 AB D의 누적이 10/1/1 또는 10/10/1이 되어 기대 10/10/10과 불일치 | 과거 확정 입력의 수요(TrackId/ShiftTypeId)로 선행 집단을 연결. 구성원 교집합만으로 무관한 장부를 가져오지 않음. 관련 선행 집단의 사람별 지표는 합산해 Last() 의존 제거. 새 참여자는 해당 집단의 남아 있는 기존 참여자 최솟값. AB D=10/10/10, 별도 BC=1/1 및 이전 장부 보존을 두 열거 순서에서 확인 |
| P2 패턴→대기열 복원 0 나눗셈 | `T24_T27_PatternToQueueWithManualHistoryRequiresConfirmation`: 같은 트랙 ID, 12-03 A의 근무를 원래 휴무인 C에게 수동 이동한 과거 확정본으로 DivideByZeroException | 과거 트랙 형식/빈 대기열을 먼저 검사. 패턴의 근무를 대기열 순번으로 환산하지 않고 새 차례·보류 확인 요청. Recover NeedsConfirmation, Generate CONFIG_INVALID·Draft 없음 |
| P2 사전 순서에 의존하는 기본 시드 | `T21_CrossProcessDefaultSeedSource`의 최초 회귀에서 동등한 위치 사전의 삽입 순서만 바꾸면 시드 -1328421010 / 1717516024 불일치 | 입력 위치 Map의 바깥·안쪽, QueueNext, QueueDeferred를 ID 서수 순으로 복사 정렬한 뒤 시드와 스냅숏에 사용. 최종 시험은 2개 패턴+2개 대기열의 실제 유효 위치를 사용하며 Seed 생략 상태의 시드·칸·Draft 전체 JSON 일치를 단언. 별도 프로세스 스크립트도 기본 시드/명시 시드 두 경로를 검사 |
| P2 T23의 자기 참조 기대값 | 기존 시험에서 저장 EndPositions를 먼저 제거하자 기대값을 읽는 줄에서 KeyNotFoundException | 계획 AC10의 B=모닝 2일차 `TrackPosition(0,2)`를 리터럴로 고정. 저장 위치 없이 12-31 LeaveBlank가 있어도 ready/0,2 복원 |
| P2 T37의 조건부 검사/조합 누락 | 새 음성 대조 `T37_RejectsMissingViolationInsteadOfAcceptingEmptyEvaluation`가 기존 검사에 빈 위반 목록을 주어도 예외가 없어 실패. 조합 검사도 12종 기대 대비 기존7종으로 실패 | 기존 9종 규칙(유형별 4하위 항목을 별도 케이스로 구분)×두 모드×필수/권장×켬/끔=96 조합. 고정 위반 수·강도·기대 상태를 무조건 비교. 패턴 수동 변경의 날짜도 고정 단언. 꺼진 공평의 공정성 생성은 T21대로 CONFIG_INVALID를 기대 |
| P2 T18/G4의 지표 단언 누락 | `G4_RejectsBiasedCellsEvenWhenEvaluatorReportsSuccess`: OK/62칸/빈 평가 위반을 유지한 채 전 칸을 W1로 몰아도 기존 검사가 받아들여 음성 대조 실패 | 생성 칸의 WorkerId/ShiftTypeId/Date에서 직접 총/주말공휴일/오픈/마감/시간을 계산. 각 횟수 편차≤1, 시간≤8시간, 62슬롯/434시간/주말공휴일18슬롯·날짜별 유형 1칸을 원문 수치와 비교. DayClassifier/FairnessMetrics/Evaluate의 지표를 검증 기대값으로 사용하지 않음 |

T37의 공정성 분기는 고정한 위반 근무표를 Found라고 반환하는 시험용 IFairnessSolver를 주입합니다. 솔버가 잘못 성공을 보고해도 Generator의 마지막 Evaluate/상태 검사가 이를 받아들이지 않는지 확인하는 시험입니다. 필수/권장/끔의 기대 위반 수는 Staffing31, 총 공평1, 휴가1(순서대로 필수는 LeaveBlank로 위반0), 연속5일13, 나이트→모닝 금지15, 최소11시간15, 균형1, 유형 연속15, 나이트 후 휴무3일14, 가능자 목록23으로 고정했습니다. 순서대로 패턴 순서/길이는 정상 전개0이며 별도 수동 변경 증거는 순서대로 순서1/길이2, 공정성 순서2/길이2입니다. 관계는 T46–T50의 별도 회귀 시험 배정을 유지합니다. 이 행렬만으로 실제 탐색기의 모든 규칙 조합 해결 능력을 주장하지 않으며 실제 탐색은 G3/G4와 기존 개별 생성 회귀에서 확인합니다.

### 실패/통과 로그와 재현 명령

- `artifacts/step3/qa-defects/red-core`: 7개 중 6 실패/1 통과. 사전검사 2, 장부 순서 2, 기본 시드 1, T23 오라클 1이 실패했습니다.
- `artifacts/step3/qa-defects/red-queue-repro`: 패턴→대기열 수동 변경 1 실패(DivideByZeroException).
- `artifacts/step3/qa-defects/red-guards`: T37 위반 누락/조합 커버리지, G4 편중 칸 대조 3 실패.
- `artifacts/step3/qa-defects/green-core`: 핵심 회귀/T23 7 통과.
- `artifacts/step3/qa-defects/green-guards`: T37·G4 대상 101 통과.
- `artifacts/step3/qa-defects/green-integration`: 실제 Generate까지 포함한 누적·복원 및 기본 시드 강화 시험 6 통과.

초기 새 시험 파일에 테스트 픽스처 네임스페이스 누락(CS0103)이 있었고, 출력용 시험을 옮긴 뒤 사용하지 않는 생성자 매개변수(CS9113)가 남아 수정했습니다. 이는 실패 재현 결과로 세지 않았습니다. 패턴→대기열 최초 입력은 근무 유형만 바꾸어 순번 불일치 조건에 진입하지 않았으므로, 담당자를 원래 휴무인 C로 옮긴 입력으로 수정해 예외를 재현한 후 제품 코드를 고쳤습니다.

```powershell
dotnet test tests/DutySetter.Engine.Tests -c Release --filter 'FullyQualifiedName~QaDefectRegressionTests|FullyQualifiedName~T23_PatternPositionCanBeRecoveredWithoutSavedState' --logger trx --results-directory artifacts/step3/qa-defects/red-core
dotnet test tests/DutySetter.Engine.Tests -c Release --filter FullyQualifiedName~T24_T27_PatternToQueueWithManualHistory --logger trx --results-directory artifacts/step3/qa-defects/red-queue-repro
dotnet test tests/DutySetter.Engine.Tests -c Release --filter 'FullyQualifiedName~RejectsBiasedCells|FullyQualifiedName~T37_RejectsMissingViolation|FullyQualifiedName~T37_MatrixCovers' --logger trx --results-directory artifacts/step3/qa-defects/red-guards
dotnet test tests/DutySetter.Engine.Tests -c Release --filter 'FullyQualifiedName~RuleSeverityMatrixTests|FullyQualifiedName~G4_' --logger trx --results-directory artifacts/step3/qa-defects/green-guards
dotnet test tests/DutySetter.Engine.Tests -c Release --filter 'FullyQualifiedName~QaDefectRegressionTests|FullyQualifiedName~T21_CrossProcessDefaultSeedSource' --logger trx --results-directory artifacts/step3/qa-defects/green-integration
dotnet test DutySetter.sln -c Release --logger trx --results-directory artifacts/step3/qa-defects/final
dotnet restore DutySetter.sln --locked-mode
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
git diff --check
```

`red-*`는 수정 전 로그 보관 경로이며 현재 코드는 같은 필터에서도 통과합니다. T23 오라클 결함은 제품의 잘못된 위치를 관측한 것이 아니라 기대값이 제거된 저장 상태를 참조하는 시험 결함을 재현한 것입니다.


### 최종 재검증 결과

전체 솔루션: **374 통과 / 0 실패 / 0 건너뜀** (Domain 164, Engine 210). 아래 로그는 수정 완료 후 한 번의 전체 실행 결과입니다.

- `artifacts/step3/qa-defects/final/최경태_DESKTOP-JOKP432_2026-12-10_01_19_54.trx`: 통과 164 / 실패 0 / 미실행 0.
- `artifacts/step3/qa-defects/final/최경태_DESKTOP-JOKP432_2026-12-10_01_20_22.trx`: 통과 210 / 실패 0 / 미실행 0.

| 최종 검증 | 실제 결과 |
|---|---|
| `dotnet restore DutySetter.sln --locked-mode` | 종료 0 |
| `dotnet build DutySetter.sln -c Release` | 종료 0, 경고 0 / 오류 0 |
| 전체 `dotnet test` | 종료 0, 374/374 |
| `verify_architecture.py` | PASS |
| `verify_banned_api.py` | Domain·Engine 4개 금지 API 각각 RS0030 거부 PASS |
| `verify_stable_hash_processes.py` | 2개 독립 프로세스, 3개 실제 해시 벡터 일치 PASS |
| `verify_engine_processes.py` | 2개 독립 프로세스, Seed=42 Draft JSON 15,183바이트 및 Seed 생략 Draft JSON 29,713바이트 일치 PASS |
| `git diff --check` | 종료 0, 공백 오류 없음(LF→CRLF 안내만 출력) |

G4 20시드의 원시 칸 재계산 결과, 최대 편차는 총 1회 / 주말·공휴일 0회 / 오픈 1회 / 마감 1회 / 시간 8시간입니다. 모든 시드의 날짜별 2슬롯·월 합계62·시간434·주말공휴일18슬롯을 함께 단언했습니다. G3도 아래 실측으로 통과했습니다.

```text
F-OWN Generate=0.525ms, status=OK
F-30 failure diagnosis=95.596ms, confidence=BUDGET, nodes=10
G2 seed=0 pass=False status=OK_WITH_WARNINGS confidence= ms=28147.185 hard=0 fair=1 nodes=0 moves=20000
G5 seed=0 pass=True status=OK_WITH_WARNINGS confidence= ms=2473.363 hard=0 fair=5 nodes=280 moves=20000
G3 status=INFEASIBLE, confidence=EXHAUSTED, ms=13.248, nodes=46, rules=288730b6-2483-f1b2-3c36-01203e7aab66,fdf1f524-85c7-d378-98ee-3d7b26a1c6ed
G1 seed=0 pass=False status=OK_WITH_WARNINGS confidence= ms=13664.783 hard=0 fair=1 nodes=487 moves=20000
```

이번 수정으로 관제에서 전달한 7건의 재현 사례는 모두 해소했고 해당 회귀 시험은 통과합니다. 이것을 Step 3의 모든 미발견 결함이 없다는 보장으로 표현하지 않습니다. G1/G2 규모 미달은 위 실측 그대로 남으며, 이번에도 G1/G2/G5는 §7.5에 따라 seed0 단회 측정입니다. Step 4/5 UI·실제 저장/재시작·Step 6 출력 통합은 수행하지 않았으며 Step 1 패키지용 `verify_xlsx.py`도 재실행하지 않았습니다. Domain/Engine 커버리지는 이번 수정 후 재수집하지 않았으므로 앞 절의 수치는 이전 실행의 수치입니다.

이번 요청에서 수정/추가한 파일:

```text
src/DutySetter.Engine/Diagnosis/Precheck.cs
src/DutySetter.Engine/Carry/BalanceLedger.cs
src/DutySetter.Engine/Carry/QueueStateRecovery.cs
src/DutySetter.Engine/Generator.cs
tests/DutySetter.Engine.Tests/QaDefectRegressionTests.cs
tests/DutySetter.Engine.Tests/PositionRecoveryTests.cs
tests/DutySetter.Engine.Tests/DeterminismTests.cs
tests/DutySetter.Engine.Tests/RuleSeverityMatrixTests.cs
tests/DutySetter.Engine.Tests/SolverGateTests.cs
tests/tools/verify_engine_processes.py
docs/step3-results.md
```
