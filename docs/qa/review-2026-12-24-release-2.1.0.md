# 2.1.0 출시 준비 검토 · 2026-12-24

기준은 `develop`과 `WPF`의 `d816880`이다. 미커밋 7개 파일과 제공된 설치본을 검토했다. WPF 원본을 유지하기 위해 소스·시험·도구·빌드 입력 362개를 임시 작업 폴더에 복사하고 SHA-256 일치 여부를 확인했다. 빌드와 패키징은 이 폴더에서 수행했고, 설치 시험에는 제공된 EXE를 사용했다. 가상 데이터만 사용했다.

## 판정

**P1 0건, P2 1건, P3 3건.** 이번 요청에서 명시한 앱 내 버전 표시가 빠져 있다. MSIX의 로컬 설치 제한은 차단 사유에서 제외했다.

### P2-1 · 앱 화면에서 버전을 확인할 수 없음

- 근거는 `Directory.Build.props:8,13–18`, `src/DutySetter.App/MainWindow.xaml:1,6`, `src/DutySetter.App/MainWindow.xaml.cs:35–41,152`이다.
- Release 앱에서 별도 데이터 폴더로 창을 띄우고 명단·휴일 관리·근무 설정·근무표 순으로 이동했다. 창 제목과 표시 중인 텍스트에서 각 화면 모두 `2.1.0`과 ‘버전’이 0건이었다. 제목은 ‘근무표’이고 읽기 전용 상태만 덧붙인다. 앱 코드에서도 제품 버전을 읽어 보여 주는 경로를 찾지 못했다.
- Windows의 설치 목록과 파일 속성에서는 버전을 확인할 수 있다. 앱 안에서도 정보 창 등 한 곳에서 **근무표 2.1.0**을 확인할 수 있어야 한다. 앱 어셈블리의 정보 버전을 읽어 표시하고 Release 화면에서 확인하는 시험을 권한다. 이번 요청의 표시 기준에 따른 판정이며 Store 심사 요건과는 별개다.

### P3 · 비차단 권고

1. **고배율 아이콘** — `installer/msix/build-msix.ps1:113–117`, `installer/msix/AppxManifest.xml:20–22`. 기본 PNG는 규격에 맞지만 고배율·작은 아이콘 전용 변형이 없다. [Microsoft 아이콘 지침](https://learn.microsoft.com/en-us/windows/apps/design/iconography/app-icon-construction)에 따라 정사각형 두 종류에 200%·400%와 앱 목록용 `targetsize` 리소스를 보강한다. MakeAppx는 현재 구성으로 통과했으며 Store 거절을 확인한 것은 아니다.
2. **실패 후 패키징 계속 진행** — `docs/release/msix.md:11–22`, `installer/duty-setter.iss:31`, `installer/msix/build-msix.ps1:143–145`. Windows PowerShell에서 명령 묶음을 그대로 실행하면 시험 등 외부 명령이 실패해도 다음 줄을 실행한다. 실제 첫 시험이 종료 코드 1인 상황에서도 게시가 가능했다. 각 단계에서 `$LASTEXITCODE`를 검사해 중단하고, 같은 버전의 재실행 때 게시 폴더가 비어 있는지 확인하도록 안내한다. 두 패키저 모두 PDB 외의 게시 파일을 재귀적으로 포함한다. 제공본에서 섞여 들어간 개인 파일은 발견되지 않았다.
3. **기존 저장 알림 시험의 시간 의존성** — `tests/DutySetter.App.UiTests/CleanUsabilityTests.cs:24–25`, `src/DutySetter.App/MainWindow.xaml.cs:22,42–43,168–169`. 첫 실행에서 즉시 표시 검사는 통과했고 2.8초 대기 뒤 기대한 `Visible` 대신 `Collapsed`를 반환했다. 해당 시험 소요 시간은 3.479초였다. 3초 타이머와 중간 확인 사이 여유가 200ms여서 UI 스레드 재개가 늦으면 실패할 수 있다. 단독 재실행은 통과했다. 이번 변경에 해당 UI와 시험의 수정은 없고 조기 소멸을 입증하는 시각 기록도 없다. 재개 시각을 기록하고 제어 가능한 시계로 만료 경계를 검증하도록 권한다.

## 버전과 제공본 대조

| 대상 | 직접 확인한 값 |
|---|---|
| 앱 | 파일·어셈블리 `2.1.0.0`, 제품·정보 `2.1.0`. MSIX와 설치 디렉터리의 앱 파일이 게시본과 일치 |
| Inno Setup | `installer/duty-setter.iss:4–17`에서 EXE 버전을 사용한다. 설치 파일 버전 `2.1.0.0`, 제품 및 설치 목록의 DisplayVersion `2.1.0` |
| MSIX | 템플릿의 `0.0.0.0`은 `installer/msix/build-msix.ps1:22–23,72–75,85–91`에서 교체한다. 제공본·재생성본·가상 Store본 모두 `2.1.0.0`. [Store 버전 규칙](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)에 맞게 마지막 자리는 0이다. |

제공된 `DutySetter-Setup.exe` 49,487,349바이트와 `DutySetter-2.1.0-x64-placeholder.msix` 68,582,014바이트의 SHA-256은 각각 `docs/release/msix.md:62–65`와 일치했다. MSIX의 450개 항목은 CRC 오류가 없었다. 게시 파일 447개 중 PDB 4개를 제외한 443개가 모두 일치했다. 나머지는 매니페스트·PNG 4개·블록 맵·콘텐츠 형식이다.

## MSIX와 제출 절차

- `installer/msix/AppxManifest.xml:6–27`과 실제 패키지에서 x64, `Windows.Desktop`, 최소 `10.0.17763.0`(1809), 테스트 상한 `10.0.26100.0`, `ko-KR`, `DutySetter.App.exe`, `Windows.FullTrustApplication`, `runFullTrust`를 확인했다. [데스크톱 매니페스트 지침](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion)에 맞는다. 최소 OS 선언과 [.NET 10 지원 에디션](https://learn.microsoft.com/en-us/dotnet/core/install/windows)은 구분해야 한다. 1809 실기기 시험은 수행하지 않았다.
- Design 원본과 앱 ICO가 일치했다. 패키지 안에서 직접 디코딩한 RGBA PNG는 StoreLogo 50×50, 정사각형 44×44와 150×150, 가로 310×150이다. 네 파일 모두 그림이 있고 매니페스트 경로가 일치한다.
- `docs/release/msix.md:3–46`의 순서로 자체 포함 게시, 라이선스 수집, Inno Setup 6 빌드, Windows SDK 자동 탐색과 명시적 `-SdkBin` 경로를 검증했다. MakeAppx 10.0.26100.9457로 기본 패키지 생성에 성공했다. `-ForStore`에 기본값을 넘기면 종료 코드 1로 중단했다. 가상 식별자·게시자·표시명 주입 시 종료 코드 0이고, 한글·공백·앰퍼샌드가 든 표시명까지 XML에서 원문대로 복원됐다.
- 재빌드 절차는 재현됐다. Git 메타데이터가 없는 격리 빌드에서 제공본과 패키지 전체 해시는 달랐다. 자리표시자 MSIX 내부의 차이는 자체 DLL 5개와 블록 맵에 한정됐다. 제공본의 라이브러리 4개에는 기준 커밋 해시가 들어 있고 격리본에는 없었다. 제공본과 같은 게시 폴더를 입력으로 다시 패키징하니 MSIX 전체 해시는 달랐지만 내부 450개 항목의 SHA-256은 모두 일치했다.
- 제출 전 ‘근무표’ 이름 예약, 실제 제품 식별값 3개 대조, 제한 권한 사용 사유와 개인정보처리방침 준비, Windows App Certification Kit 및 Partner Center 검증이 남는다. [Store 제출 체크리스트](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist)와 [지원 업로드 형식](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/upload-app-packages)을 대조했다. 제공된 자리표시자 파일은 제출용으로 사용할 수 없다. EXE도 미서명 상태이므로 별도 [Store EXE 제출](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)을 계획한다면 코드 서명이 필요하다.

## 개인정보·서명·설치

- 변경 7개 파일과 제공본 검사에서 사용자 실명·개인 경로·실제 Partner Center 식별값·인증서·비밀키의 커밋 노출 또는 배포본 혼입을 발견하지 못했다. WPF 작업트리의 시험 인증서는 Git이 제외하는 `artifacts/` 아래에만 있었다. 기본 MSIX는 미서명이다.
- `installer/msix/build-msix.ps1:153–184`의 로컬 시험 서명을 별도 재현했다. 제공본과 재현본 모두 시험 서명자와 각 공개 CER가 일치하고 개인 키가 없었다. 임시 PFX 잔여물은 0개였다. **제한** — 관리자 권한이 필요한 인증서 신뢰 설정, MSIX 설치·시작 메뉴 실행·저장소 리디렉션·제거는 검증하지 않았다. 인증서 신뢰 설정을 변경하지 않았다.
- 제공 EXE를 일반 권한으로 별도 경로와 시작 메뉴 그룹에 무인 설치했다. 설치·설치된 앱의 `--self-test`·무인 제거가 모두 종료 코드 0이었다. HKCU 설치 정보와 바로가기 생성, 게시 파일 443개 일치, PDB 0개, 미리보기 로드와 취소 결과 `CANCELLED`를 확인했다. 제거 후 설치 폴더·바로가기 그룹·제거 등록은 남지 않았고 외부 가상 설정 파일 해시는 유지됐다.

## 회귀 시험과 최종 판단

.NET SDK 10.0.101, `DOTNET_PROCESSOR_COUNT=1`, `-m:1`로 순차 실행했다. `dotnet restore DutySetter.sln --locked-mode --disable-parallel` 성공, Release 전체 재빌드(`--no-restore --no-incremental -warnaserror`) 경고 0개·오류 0개. `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1` 첫 실행은 1,052건 중 1,051건 통과·1건 실패·건너뜀 0건이었다. 같은 빌드로 단독 재시험 뒤 전체를 다시 실행해 도메인 165건·엔진 265건·저장소 23건·UI 569건·출력 30건, 총 1,052건 통과·실패 0건·건너뜀 0건을 확인했다. 이번 변경에서 재현되는 기능 회귀를 찾지 못했다.

**커밋 보류** — P2-1의 앱 내 버전 표시를 반영하고 실제 화면과 설치본의 값이 일치하는지 확인한 뒤 재판정한다.
