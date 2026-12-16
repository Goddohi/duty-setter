# 근무표 — Duty Setter WPF

명단 · 휴일 관리 · 근무 설정 · 근무표, 네 메뉴로 사용하는 Windows 앱입니다. 입퇴사 기간·단독/공동 근무·날짜별 휴일/근무일을 관리하고 근무표를 수정·확정·엑셀 저장·인쇄합니다. 실행 중 인터넷 연결은 필요하지 않습니다.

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

1. **명단**에서 이름·입사일·퇴사일을 한 표에서 입력합니다. ⋮⋮ 손잡이로 끌거나 ↑/↓ 버튼으로 순서를 바꿉니다. 전용 순번의 참여자와 현재 다음 차례 사람은 유지합니다. 사람이 많으면 표만 스크롤합니다. 날짜는 2026-12-01 또는 20261201로 입력하거나 달력에서 고릅니다. 빈 날짜는 계속 근무이며 퇴사일 당일까지 근무할 수 있습니다. 근무 방식의 기본은 단독 근무입니다. 단독/같이 배지를 누르면 모달의 라디오로 근무 방식을 고르고, 같이일 때 상대와 기간을 입력합니다. 단독을 저장하면 같이 관계가 해제됩니다. 같이 근무는 상대와 기간을 골라 두 사람이 한 자리를 함께 채우며, 횟수는 각자 1회입니다.
2. **휴일 관리**에서 연도별 공휴일을 확인하고 날짜를 휴일로/근무일로 추가합니다. 공휴일 체크를 끄면 평일처럼 근무합니다.
3. **근무 설정**에서 한 줄의 일정 방식(모두 따로 / 주말 묶기 / 평일·토 묶기 / 모두 같이)을 고릅니다. 묶인 날은 한 카드의 교대·시간·인원과 하나의 이어지는 순번을 공유합니다. 묶을 때 먼저 나온 카드의 설정·다음 차례를 사용하며, 기본은 각각 따로입니다. 각 카드에서 3교대/2교대/당직/없음과 시간·인원을 고릅니다. 규칙은 화면에서 바로 켜고 끕니다. 옆의 작은 ?에 마우스를 올리면 설명과 예시를 봅니다. 야간 휴식은 연속 야간이 끝난 뒤 하루 쉬는 규칙으로, 화·수 연속 야간은 허용됩니다. 기본은 필요할 때 자동 조정이며 명단 순서 엄격도 선택할 수 있습니다. 한 사람 하루 근무는 새 설정에서 하루 1교대가 기본이며 2교대까지로 바꿀 수 있습니다. 기존 파일의 하루 상한은 선택을 바꾸기 전까지 유지합니다.
4. **근무표**에서 월을 이동하고 달력(기본)/날짜별 목록을 바꿔 봅니다. 칸을 눌러 담당자를 바꾸고 사람별 횟수를 확인한 뒤 엑셀·인쇄·확정을 사용합니다. 다시 만들기는 확인 후 수동 수정까지 전체 교체합니다. 생성 취소는 직전 저장본을 유지합니다.

처음 근무표를 만들 때 교대·묶음별 첫 순서 사람을 모달에서 고릅니다. 바로 이전 달이 미확정이면 안내 배너와 해당 달로 이동 버튼을 표시합니다. 현재 엔진은 이전 달이 없을 때 저장된 시작 차례를 사용하므로 마지막 확정 달의 순번을 자동으로 이어받는다고 안내하지 않습니다.

저장하지 않은 입력이 있으면 메뉴 이동 시 저장하고 이동 / 저장 안 하고 이동 / 취소를 고릅니다. 기존 따로 근무 관계는 자료와 적용을 보존하고 화면에서만 숨깁니다. 간단 화면의 같이는 기존 자료도 항상 둘이 한 자리를 채우는 방식으로 생성하고, 설정 저장 시 SharedSlot=true로 기록합니다. 과거 확정본과 기존 초안의 원본은 유지합니다. 이전 방식의 초안은 안내에 따라 다시 만들기를 눌러 새 배정을 적용하세요.

확정본의 당시 이름·시각·입력·보관 위반은 이후 설정을 바꿔도 유지됩니다. 기존 상세 설정 파일은 그대로 읽으며 근무 설정 화면을 저장할 때 간단 화면 값으로 변환합니다. 패턴·순번·규칙 강도 편집과 첫 실행 마법사는 메뉴에서 제거했습니다. 초안 출력은 **초안 — 미확정**, 결원은 **미배정**으로 표시합니다. PDF/XPS 렌더러와 기존 self-test 경로는 개발 검증용으로 유지합니다.

Excel 파일에는 **달력형**과 **사람별** 시트가 함께 들어갑니다. 달력에는 담당자+유형, 사람별에는 짧은 표시를 씁니다. 여러 근무는 /로 구분하고 중립 색상을 사용합니다. 긴 달력은 주 단위로 페이지를 나눕니다.

근무표에서 **인쇄**를 누르면 앱 안에서 실제 PDF 페이지를 미리 볼 수 있습니다. 기본값은 **벽걸이형 · A4 가로 · 한 달 한 장**입니다. 달력형·사람별 양식, A4/A3, 가로/세로, 전체 이름/성만 표시를 선택할 수 있습니다. 성이 겹치면 두 글자로 구분하고 쪽 아래에 약어를 풉니다. 배정이 많은 달에는 읽을 수 있도록 쪽이 늘어날 수 있습니다.

미리보기의 **출력 방식**에서 **인쇄** 또는 **PDF 파일로 저장**을 고릅니다. PDF 파일로 저장하면 프린터 선택 없이 미리보기의 PDF를 그대로 저장합니다. 인쇄는 Windows에서 프린터를 고른 뒤 미리보기와 같은 페이지를 보냅니다. 한컴 PDF와 Microsoft Print To PDF를 고른 경우에도 앱에서 PDF 파일을 저장합니다. PDF에는 Windows의 맑은 고딕을 내장합니다. 글꼴이 없는 PC에서는 대체 글꼴 인쇄와 Excel 저장을 사용할 수 있습니다. 설치본에는 글꼴 파일을 배포하지 않습니다.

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

근무표를 만들 때 이전 확정본과 교대 수·필요 인원·일정 묶음·공동 자리·명단 구성이 대응하지 않으면 시작 사람을 확인합니다. 권장값은 공동 자리를 하나의 단위로 세고, 교대마다 필요한 자리 수만큼 이동해 분산합니다. A/C 공동 자리가 있고 각 교대에 두 자리가 필요하면 A/D/F부터 시작합니다. 연결되는 큐는 기존 차례를 이어갑니다. 부족 안내는 규칙 건수와 합산하지 않고 실제 못 채운 자리 수와 날짜 수로 표시합니다.

근무 방식 모달은 동그라미·문구·행 전체를 눌러 선택할 수 있고 방향키와 스페이스도 지원합니다. 공휴일의 휴일 체크를 풀어도 공휴일 배지는 유지되며, 직접 추가한 날짜만 행 끝 휴지통으로 삭제할 수 있습니다.
