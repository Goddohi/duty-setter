# 근무표 — Duty Setter WPF

설정 → 생성 → 달력/사람별 검토·수정 → 확정 → 인쇄·PDF·Excel까지 이 PC에서 사용하는 Windows 앱입니다. 날짜 예외·입퇴사 기간·휴가 보류·같이/분리 근무를 지원합니다. 실행 중 인터넷 연결은 필요하지 않습니다.

## 실행

~~~powershell
dotnet run --project src/DutySetter.App/DutySetter.App.csproj -c Release
~~~

SDK는 global.json의 **10.0.101**, 라이브러리는 PDFsharp **6.2.4**, ClosedXML **0.105.1**, CommunityToolkit.Mvvm **8.4.0**으로 고정합니다. 현재 요청에 따라 SDK를 추가 설치하지 않았습니다. 자체 포함 설치본은 SDK 없이 실행할 수 있습니다.

설정 파일은 %LOCALAPPDATA%\DutySetter\configuration.json, 월별 자료는 같은 폴더의 drafts/ 및 confirmed/에 저장합니다. 기존 Step 2 schemaVersion 1을 유지하며 직전 파일은 .bak에 남습니다. 저장 실패·취소·재계산 복구용 maintenance/ 기록은 앱이 관리하므로 임의로 지우지 마세요. 프로그램 제거는 사용자 데이터를 지우지 않습니다.

독립 시험 폴더를 쓰려면 다음처럼 실행합니다.

~~~powershell
dotnet run --project src/DutySetter.App -c Release -- --data-dir "C:\근무표-시험"
~~~

## 사용

1. 처음 시작하기에서 명단·근무 종류·근무일·대기열/패턴·다음 차례를 설정하고 저장합니다.
2. 근무표 만들기에서 달과 시작 차례·보류 목록을 확인하고 만듭니다. 생성 취소는 이전 저장본을 유지합니다.
3. 검토·수정에서 실제 칸이나 날짜를 눌러 담당자·유형을 수정합니다. 경고를 확인한 뒤 확정할 수 있습니다. 재생성은 수동 칸을 포함한 전체 덮어쓰기를 확인합니다.
4. 확정·출력에서 제목·색상·달력/사람×날짜·A4/A3·가로/세로를 고르고 **미리보기 반영·저장**합니다. PDF/Excel/XPS 저장과 인쇄는 반영 전 입력도 함께 적용합니다. 비어 있는 제목은 기본 제목으로 돌아갑니다.

확정본의 당시 이름·시각·입력·보관 위반은 이후 설정을 바꿔도 유지됩니다. 출력 화면에서 바꾸는 제목/색상/용지/형태는 해당 월의 출력 옵션만 바꿉니다. 초안 출력은 항상 **초안 — 미확정**, 결원은 **미배정**으로 표시합니다.

Excel 파일에는 **달력형**과 **사람별** 시트가 함께 들어갑니다. 달력에는 담당자+유형, 사람별에는 짧은 표시를 씁니다. 여러 근무는 /로 구분하고 중립 색상을 사용합니다. 긴 달력은 주 단위로 페이지를 나눕니다.

인쇄 버튼과 미리보기 도구막대의 인쇄는 같은 명령입니다. 선택한 프린터의 인쇄 가능 영역을 읽어 최소 10mm 여백으로 다시 배치합니다. 실제 인쇄는 Windows 인쇄 대화상자에서 확인한 뒤 진행합니다. PDF는 Windows의 맑은 고딕을 내장하며 글꼴이 없으면 오류로 안내합니다. 글꼴 파일 자체를 설치본에 배포하지 않습니다.

## 빌드·시험·설치본

~~~powershell
dotnet restore DutySetter.sln --locked-mode
dotnet build DutySetter.sln -c Release
dotnet test DutySetter.sln -c Release
python tests/tools/verify_architecture.py
python tests/tools/verify_banned_api.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py

dotnet publish src/DutySetter.App -c Release --no-restore -o publish/win-x64
python tests/tools/collect_notices.py
& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /Q installer/duty-setter.iss
~~~

설치 프로그램은 installer/output/DutySetter-Setup.exe입니다. 현재 계정의 %LOCALAPPDATA%\Programs\근무표에 설치하며 관리자 권한이 필요 없습니다. Step 1 설치와 같은 AppId를 유지해 업그레이드 시 기존 경로/그룹을 재사용할 수 있습니다. 설치 폴더에는 런타임·제3자 라이선스가 포함됩니다.

설치본 검증은 별도 개발 도구로 실행합니다. PDF 검사 도구 PdfPig와 화면 시험 도구는 설치본에 포함하지 않습니다.

~~~powershell
$out = Join-Path (Get-Location) 'artifacts/설치본-한글'
$installed = "$env:LOCALAPPDATA/Programs/근무표"
$run = Start-Process "$installed/DutySetter.App.exe" -ArgumentList '--self-test','--output',('"' + $out + '"') -WindowStyle Hidden -Wait -PassThru
if ($run.ExitCode -ne 0) { throw 'self-test 실패' }
dotnet run --project tests/DutySetter.PackageVerifier -c Release -- $out
.venv/Scripts/python tests/tools/verify_xlsx.py $out $installed
~~~

self-test는 실제 F-OWN 생성→수정→확정→출력 경로를 사용하며 사용자 설정과 분리된 출력 폴더 안에 시험 데이터를 저장합니다. Step 1 경로 **한글-미리보기.xps / 한글-근무표.pdf / 한글-근무표.xlsx / wpf-preview.png / page.json / observations.json**은 유지합니다. 사람별 파일과 스냅숏 증거도 추가 생성합니다.

## 배포 전 확인

- GATE-PRINT: 사용자 승인 프린터에서 두 형태를 실제 인쇄해 잘림·색상·한글을 확인합니다.
- GATE-EXCEL: 실제 Excel이 설치된 사용자 PC에서 두 시트의 인쇄 미리보기를 확인합니다.
- GATE-PDF-VIEW / GATE-DPI: PDF 렌더 및 뷰어, 실제 화면 배율에서 확인합니다.
- GATE-MODULE: 호스트 보안 DLL 주입 때문에 엄격 격리가 실패하면 깨끗한 PC에서 재확인합니다. --allow-host-modules는 나머지 항목을 보는 진단 옵션이며 합격을 뜻하지 않습니다. 보안 프로그램은 변경하지 않습니다.
- SDK/런타임 최신 패치 게이트: SDK 10.0.101의 게시 런타임은 10.0.1입니다. SDK 유지 요청에 따라 이번 작업에서 갱신하지 않았으므로 최신 패치 런타임 게이트는 별도 확인이 필요합니다.
- GATE-CLEAN은 다른 사람에게 배포하기 전에 한글 사용자명의 새 계정에서 수행합니다. 현재 PC에 SDK가 설치돼 있다는 사실만으로 SDK 없는 환경 통과를 주장하지 않습니다.

설치본은 미서명입니다. 인터넷에서 받은 경우 SmartScreen이 표시될 수 있습니다. 본인이 검증한 빌드와 해시를 확인한 경우에만 Windows가 제공하는 추가 정보/실행 절차를 사용하세요. 보안 기능을 비활성화하지 마세요. 실제 관측 결과와 미수행 항목은 결과 문서에 구분해 기록합니다.

Step별 결과: [Step 6](docs/step6-results.md), [Step 5](docs/step5-results.md), [Step 4](docs/step4-results.md), [엔진](docs/step3-results.md).
