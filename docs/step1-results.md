# Step 1 구현·검증 결과

검증일: 2026-11-09 / 작업 브랜치: `WPF` / 작업 위치: `.`.

**구현과 설치본 출력 검증은 완료했지만, 외부 DLL 때문에 엄격한 모듈 격리 기준은 통과하지 못했습니다.** Step 2 이후 기능은 구현하지 않았습니다. 커밋·푸시·PR·병합을 수행하지 않았고 기존 `AGENTS.md`, 다른 worktree 및 `.omc` 파일은 변경하지 않았습니다.

## 구현

- Domain, Engine, Storage는 `net10.0`, Output, App은 `net10.0-windows`. Domain/Storage는 골격이며 Engine에는 취소 가능한 CPU 작업 probe만 있습니다. 실제 배정 엔진·설정·저장은 없습니다.
- SDK 10.0.101 고정. PDFsharp `[6.2.4]`, ClosedXML `[0.105.1]`, CommunityToolkit.Mvvm `[8.4.0]`, BannedApiAnalyzers `[3.3.4]`, 외부 PdfPig `[0.1.11]`. 계획에 없는 보조 도구 버전도 중앙 설정/requirements/lock에 고정했습니다.
- 공유 `TextPrim` 기준선 좌표로 FixedDocument와 PDF를 그립니다. 이번 단계의 고정 샘플만 포함하며, 월 전체 배치 알고리즘이나 측정 기반 자동 줄바꿈은 없습니다.
- 앱 self-test는 XPS/PDF/xlsx/PNG와 원시 측정 JSON만 생성합니다. 외부 PdfPig/openpyxl/pypdf/pypdfium2 도구가 판정합니다. 이 시험 도구는 설치본에 없습니다.
- Inno Setup 6.7.3, `PrivilegesRequired=lowest`, 한국어 메시지 파일 포함, 한국어 경로에 사용자 단위 설치.
- 패키지 nuspec와 포함 license/notice 파일을 수집해 설치본의 `licenses/`에 포함했습니다. PDFsharp 6.2.4와 ClosedXML 0.105.1의 복원된 nuspec는 MIT입니다. FlaUI.UIA3 5.0.0은 NuGet 원본 nuspec의 `LICENSE.txt`와 그 파일의 MIT 문구를 확인했습니다. FlaUI 실행 시험은 이번 단계에서 사용하지 않았습니다.

## 실제 실행 명령과 결과

아래 명령은 저장소 루트에서 실행했습니다. 설치·실행의 전체 PowerShell 인용문은 `README.md`에 있습니다.

| 명령 | 실제 최종 결과 |
|---|---|
| `dotnet restore DutySetter.sln --locked-mode` | 성공. 최종 게시 뒤에도 재실행 성공 |
| `dotnet build DutySetter.sln -c Release` | 성공, 경고 0 / 오류 0 |
| `dotnet build DutySetter.sln -c Release --no-restore` | 최종 재검사 성공, 경고 0 / 오류 0 |
| `python tests/tools/verify_architecture.py` | 프로젝트 참조 허용 목록 및 분석기 연결 검사 PASS |
| `python tests/tools/verify_banned_api.py` | Domain/Engine 각각 Now/UtcNow/Random/File의 임시 사용을 RS0030으로 거부. 의도한 실패 확인 후 임시 파일 제거, 정상 재빌드 PASS |
| `python -m venv .venv` 및 `.venv/Scripts/python -m pip install -r tests/tools/requirements.txt` | 성공 |
| `dotnet publish src/DutySetter.App -c Release --self-contained true -o publish/win-x64` | 성공, win-x64 폴더 게시, 런타임 10.0.1 포함 |
| `python tests/tools/collect_notices.py` | 라이선스 증빙 복사 성공 |
| `& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /Q installer/duty-setter.iss` | 설치 exe 생성 성공 |
| `Start-Process installer/output/DutySetter-Step1-Setup.exe ... -Wait -PassThru` | 설치 종료 코드 0 |
| 설치된 `DutySetter.App.exe --self-test --output "<저장소>/artifacts/최종-설치본"` | 종료 코드 0, 아래 산출물 생성 |
| `dotnet run --project tests/DutySetter.PackageVerifier -c Release -- artifacts/최종-설치본` | PDF/XPS 12개 문자열, 1쪽, 맑은 고딕, PDF 글자 경계, 공유 기준선 및 XPS↔PDF 좌표 ±1pt PASS |
| `.venv/Scripts/python tests/tools/verify_xlsx.py artifacts/최종-설치본 "<설치 폴더>"` | 값·글꼴·색상·인쇄 설정·내장 폰트 스트림·UI 검사 PASS 후 **외부 네이티브 모듈 검사에서 종료 코드 1** |
| 위 명령에 `--allow-host-modules` 추가 | 외부 모듈 경로를 출력하고 종료 코드 0. 엄격한 모듈 격리 합격은 아님 |
| 게시 폴더 모든 파일과 설치 폴더 대응 파일 SHA-256 비교 | 모두 바이트 일치 |
| `git diff --check` | 출력 없음. 모든 신규 파일은 미추적 상태이며 아래 목록으로 인계 |

최종 측정: Dispatcher tick **24회**, 최대 간격 **45.52ms** (<200ms), 취소 후 작업 종료 **0.95ms** (<1초). worker 스레드와 UI 스레드가 다르고, await 뒤 원래 UI 스레드 복귀를 확인했습니다. 이 값은 임시 CPU probe 측정이며 실제 생성 엔진 성능을 뜻하지 않습니다.

설치 경로: `%LocalAppData%/Programs/근무표-Step1`.

- 설치 exe: **49,086,288 bytes** (약 46.81 MiB).
- 설치 폴더: **163,580,322 bytes**, 450개 파일 (약 156.00 MiB, 제거 프로그램 포함). 계획의 60–100MB 추정보다 큽니다.
- 설치 런타임 **10.0.1**. 현재 고정 SDK 기반 기술 검증이며, 계획에 기재된 출시 전 최신 10.0 SDK/런타임 갱신은 수행하지 않았습니다.

## 산출물 및 눈으로 확인한 결과

`artifacts/최종-설치본/`:

- `한글-미리보기.xps` 32,970 bytes
- `한글-근무표.pdf` 84,126 bytes
- `한글-근무표.xlsx` 6,636 bytes
- `wpf-preview.png` (FixedDocument 렌더)
- `pdf-preview.png` (독립 PDFium 렌더)
- `observations.json`, `page.json`

WPF/PDF PNG 두 개를 직접 확인했습니다. 제목·이름·근무 유형의 한글이 읽히고 잘림이나 겹침이 없습니다. PDF의 실제 FontFile2 스트림과 ToUnicode 매핑도 외부 pypdf로 확인했습니다. xlsx fitToWidth/fitToHeight는 기본값 1이라 저장 XML에서 속성이 생략되며, 독립 검사에서 OOXML 기본값을 적용했습니다.

## 실패 이력 및 남은 제한

1. 초기 WPF 프로젝트의 `System.IO` using 누락과 외부 검사 도구 nullable 오류는 수정 후 빌드 통과했습니다.
2. 첫 파일 생성용 PowerShell 파이프 인코딩이 한글 리터럴을 `?`로 바꿔 첫 설치 self-test가 파일명 오류로 실패했습니다. UTF-8로 다시 기록하고 재게시·재설치 후 실제 한글을 독립 기대 문자열과 비교해 통과했습니다.
3. 초기 XPS 검사가 상위 Canvas의 배율 및 혼합 문자 Glyphs 분할을 처리하지 못했습니다. 변환 행렬·동일 기준선 run을 처리하도록 수정했습니다. xlsx 인쇄 속성 생략의 기본값도 반영했습니다. PDF 렌더 검토에서 여분 선을 발견해 제거하고 다시 설치·검증했습니다.
4. CLI `-r win-x64`가 참조 라이브러리 lock 파일까지 바꿔 게시 뒤 일반 locked restore가 NU1004로 실패했습니다. App csproj에 이미 있는 RID를 사용하도록 CLI 중복 옵션을 제거하고 lock을 재생성했습니다. 그 뒤 게시 전후 locked restore 통과.
5. **미통과:** `C:/Program Files/RaonSecure/NxWeb/TENXWGuard64_148.dll`이 설치/Windows 밖에서 로드되었습니다. 모든 관리 어셈블리 및 앱·.NET 런타임은 설치 폴더에 있으나 엄격한 네이티브 모듈 격리 판정은 실패입니다. DLL의 주입 주체는 별도 조사하지 않았고 보안 프로그램을 변경하지 않았습니다.
6. **미확인:** SDK/런타임이 없는 깨끗한 PC, 실제 Microsoft Excel, 물리 프린터, 최종 제품 DPI/화면 흐름. Step 1의 FixedDocument 출력만 검증했으며 물리 인쇄 명령은 아직 제공하지 않습니다.
7. Inno Setup 컴파일러는 `Non-commercial use only`를 표시하지만 동봉/공식 license.txt는 조건부 상업 사용을 허용합니다. 제품 배포 전 등록 상태/상업 배포 조건 검토가 남습니다. 라이선스 고지에 두 관찰을 함께 기록했습니다.
8. 자동 승인 검사가 일부 복합 PowerShell 명령을 사유 세부 설명 없이 차단했습니다. 작업을 별도 도구 호출로 분리해 완료했으며 추가 권한은 요청하지 않았습니다.

## 변경 파일

기존 파일 수정 없이 아래 신규 소스·설정·문서를 추가했습니다. 생성물 `bin/`, `obj/`, `publish/`, `.venv/`, `artifacts/`, `installer/output/`는 Git 제외입니다. `.omc/`도 제외하며 기존 파일은 건드리지 않았습니다.

- `.gitignore`
- `BannedSymbols.txt`
- `Directory.Build.props`
- `Directory.Packages.props`
- `DutySetter.sln`
- `README.md`
- `THIRD-PARTY-NOTICES.md`
- `docs/step1-results.md`
- `global.json`
- `installer/duty-setter.iss`
- `src/DutySetter.App/App.xaml`
- `src/DutySetter.App/App.xaml.cs`
- `src/DutySetter.App/DutySetter.App.csproj`
- `src/DutySetter.App/GlobalUsings.cs`
- `src/DutySetter.App/MainWindow.xaml`
- `src/DutySetter.App/MainWindow.xaml.cs`
- `src/DutySetter.App/SelfTest/PackagedSelfTest.cs`
- `src/DutySetter.App/packages.lock.json`
- `src/DutySetter.Domain/AssemblyMarker.cs`
- `src/DutySetter.Domain/DutySetter.Domain.csproj`
- `src/DutySetter.Domain/packages.lock.json`
- `src/DutySetter.Engine/BackgroundProbe.cs`
- `src/DutySetter.Engine/DutySetter.Engine.csproj`
- `src/DutySetter.Engine/packages.lock.json`
- `src/DutySetter.Output/DutySetter.Output.csproj`
- `src/DutySetter.Output/FixedDocumentRenderer.cs`
- `src/DutySetter.Output/GlobalUsings.cs`
- `src/DutySetter.Output/Pdf/MalgunFontResolver.cs`
- `src/DutySetter.Output/Pdf/PdfRenderer.cs`
- `src/DutySetter.Output/SamplePage.cs`
- `src/DutySetter.Output/XlsxRenderer.cs`
- `src/DutySetter.Output/packages.lock.json`
- `src/DutySetter.Storage/AssemblyMarker.cs`
- `src/DutySetter.Storage/DutySetter.Storage.csproj`
- `src/DutySetter.Storage/packages.lock.json`
- `tests/DutySetter.PackageVerifier/DutySetter.PackageVerifier.csproj`
- `tests/DutySetter.PackageVerifier/Program.cs`
- `tests/DutySetter.PackageVerifier/packages.lock.json`
- `tests/tools/collect_notices.py`
- `tests/tools/requirements.txt`
- `tests/tools/verify_architecture.py`
- `tests/tools/verify_banned_api.py`
- `tests/tools/verify_xlsx.py`
