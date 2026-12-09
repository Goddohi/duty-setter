# Duty Setter WPF — Step 1 / Domain / 생성 엔진

WPF worktree의 출력 기술 검증, Step 2 순수 Domain, Step 3 생성 엔진입니다. 순번·보류·이월·조정·공정성 탐색·불가능 보고를 구현했습니다. JSON 저장소와 제품 화면은 후속 Step이며 현재 WPF 앱은 Step 1 출력 검증 화면을 표시합니다.

Step 3 검증과 엔진 API는 [결과 보고서](docs/step3-results.md)에 기록합니다.

```powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
dotnet test DutySetter.sln -c Release
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_engine_processes.py
```

`verify_engine_processes.py`는 Release 빌드 뒤 실행하며 별도 .NET 프로세스 2개의 실제 생성 초안 바이트를 비교합니다. 생성 진입점은 `DutySetter.Engine.Generator.Generate(GenerateInput, IFairnessSolver?, CancellationToken)`입니다. `Recovery.NeedsConfirmation`이면 호출자가 다음 차례/패턴 위치를 확인받고 `Positions`에 확인값을 넣어 다시 호출합니다. `CANCELLED` 결과는 Draft가 null이므로 이전 초안을 유지해야 합니다. 엔진은 파일을 저장하거나 UI를 조작하지 않습니다.

Step 2 검증:

```powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
dotnet test tests/DutySetter.Domain.Tests -c Release
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
```

`verify_stable_hash_processes.py`는 Release 빌드 후 실행합니다. Step 2의 실제 시험 ID 범위·제한·변경 파일은 [결과 보고서](docs/step2-results.md), 내장 휴일의 공식/미발표 구분은 [대조 기록](src/DutySetter.Domain/Holidays/SOURCES.md)을 참고하세요. 아래 설치본 명령은 Step 1 출력 기술 검증용입니다.

- SDK `10.0.101`, .NET 10, win-x64 self-contained 폴더 게시, 트리밍 없음.
- PDFsharp **6.2.4**, ClosedXML **0.105.1**, CommunityToolkit.Mvvm **8.4.0** 정확 고정 및 NuGet lock 파일.
- Windows의 `malgun.ttf` 사용. 글꼴 파일은 배포하지 않습니다.
- 설치된 앱의 `--self-test --output "한국어 경로"`는 파일·측정값을 기록합니다. 합격 판정은 외부 도구에서 합니다.
- DocumentViewer 한글 미리보기와 XPS, 한글 PDF 1개, xlsx 1개, WPF 미리보기 PNG, 작업/취소/Dispatcher 측정값을 생성합니다.
- 인쇄 단추는 Step 1 안내만 표시합니다. 물리 프린터 출력은 아직 구현하지 않았습니다.

PowerShell 재현 명령(저장소 루트):

```powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
dotnet build DutySetter.sln -c Release --no-restore
python -m venv .venv
.venv/Scripts/python -m pip install -r tests/tools/requirements.txt
dotnet publish src/DutySetter.App -c Release --self-contained true -o publish/win-x64
python tests/tools/collect_notices.py
& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /Q installer/duty-setter.iss
$setup = Start-Process installer/output/DutySetter-Step1-Setup.exe -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-' -WindowStyle Hidden -Wait -PassThru
if ($setup.ExitCode -ne 0) { throw 'Installer failed' }
$outputDir = Join-Path (Get-Location) 'artifacts/최종-설치본'
$appRun = Start-Process "$env:LOCALAPPDATA/Programs/근무표-Step1/DutySetter.App.exe" -ArgumentList '--self-test','--output',('"' + $outputDir + '"') -WindowStyle Hidden -Wait -PassThru
if ($appRun.ExitCode -ne 0) { throw 'Self-test recording failed' }
dotnet run --project tests/DutySetter.PackageVerifier -c Release -- $outputDir
.venv/Scripts/python tests/tools/verify_xlsx.py $outputDir "$env:LOCALAPPDATA/Programs/근무표-Step1"
```

`verify_xlsx.py`는 xlsx 독립 파싱, 실제 PDF 글꼴 스트림, UI 스레드 왕복·취소·하트비트, 설치 경로를 검사하고 PDF PNG를 렌더링합니다. Windows 폴더의 시스템 DLL은 허용하지만 설치/Windows 밖 DLL은 기본적으로 실패시킵니다. 호스트 보안 DLL 때문에 실패하면 `--allow-host-modules`로 나머지 결과를 확인할 수 있으며, 이 실행은 엄격한 모듈 격리 합격을 의미하지 않습니다.

SDK가 있는 현재 PC에서 설치·실행했습니다. SDK 없는 깨끗한 PC, 실제 Excel, 물리 인쇄, 최종 제품 DPI 검사는 수행하지 않았습니다. 세부 결과와 제한은 `docs/step1-results.md`에 기록합니다.
