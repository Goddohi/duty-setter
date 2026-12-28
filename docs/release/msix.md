# 근무표 2.2.0 Windows 패키징

> 첫 Store 제출은 **2.2.0**입니다. 2.1.0은 미제출 준비 기록입니다. [입력 안내서](../store-submission/2.2.0/처음부터-따라하기.html)와 [공개 주소 점검 결과](../store-submission/2.2.0/링크-및-상태.txt)를 확인하세요. 빌드는 앱 버전이 2.2.0인 develop 기준입니다.

## Release 게시와 패키징

저장소 루트의 Windows PowerShell에서 실행합니다. `global.json`의 .NET SDK, Windows SDK의 x64 MakeAppx·MakePri, Inno Setup 6, Python 3가 필요합니다. 로컬 시험용 서명에는 SignTool도 필요합니다. MSIX 스크립트는 등록된 Windows SDK에서 최신 x64 도구를 찾습니다. 특정 SDK를 고정하려면 `-SdkBin`에 그 SDK의 x64 도구 디렉터리를 넘깁니다.

앱 버전의 원본은 `Directory.Build.props`의 `DutySetterVersion`입니다. 앱은 사이드바 하단에 어셈블리 정보 버전을 표시합니다. Inno는 게시한 EXE의 파일 버전으로 `AppVersion`을 정하고, MSIX 스크립트는 EXE 버전과 버전 원본이 일치하는지 확인합니다.

```powershell
$env:DOTNET_PROCESSOR_COUNT = '1'
$release = Join-Path $PWD 'artifacts/release-2.2.0'
$publish = Join-Path $release ('build/publish-' + [Guid]::NewGuid().ToString('N') + '/win-x64')
$inno = "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe"

function Invoke-ReleaseStep($name, [scriptblock]$command) {
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$name failed (exit $LASTEXITCODE)." }
}

& {
    $ErrorActionPreference = 'Stop'
    if (Test-Path -LiteralPath $publish) { throw 'Choose a fresh publish directory.' }
    Invoke-ReleaseStep Restore { dotnet restore DutySetter.sln --locked-mode --disable-parallel -m:1 }
    Invoke-ReleaseStep Build { dotnet build DutySetter.sln -c Release --no-restore -m:1 -warnaserror -p:UseSharedCompilation=false }
    Invoke-ReleaseStep Test { dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1 }
    Invoke-ReleaseStep Publish {
        dotnet publish src/DutySetter.App -c Release -r win-x64 --self-contained true --no-build --no-restore -m:1 -p:CopyOutputSymbolsToPublishDirectory=false -o $publish
    }
    Invoke-ReleaseStep Notices { python tests/tools/collect_notices.py --publish-dir $publish }
    Invoke-ReleaseStep Inno { & $inno "/O$release" "/DPublishDir=$publish" installer/duty-setter.iss }
    Invoke-ReleaseStep MSIX {
        powershell -NoProfile -ExecutionPolicy RemoteSigned -File installer/msix/build-msix.ps1 -ForStore -PublishDirectory $publish -OutputDirectory $release
    }
}
```

명령 블록은 실패한 단계에서 중단하며, 실행할 때마다 새 게시 폴더를 사용합니다. `$publish`를 직접 지정하는 경우에도 기존 파일이 없는 새 경로를 사용합니다. 각 패키저는 게시 폴더의 하위 파일을 포함합니다.

Inno가 시스템 범위에 설치된 경우 `$inno`를 실제 `ISCC.exe` 경로로 지정합니다. 기본 MSIX 빌드는 Partner Center 식별값을 사용해 `DutySetter-2.2.0-x64.msix`를 생성합니다. 패키지는 x64 자체 포함 앱을 사용합니다. 매니페스트는 `Windows.Desktop`, 최소 빌드 `10.0.17763.0`, `ko-KR`, `runFullTrust`를 지정합니다. StoreLogo와 정사각형·가로 타일은 체크인된 Design 앱 아이콘의 256px 프레임에서 생성합니다. [Microsoft의 데스크톱 MSIX 구성 안내](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion)

정사각형 아이콘에는 200%·400% 리소스가 있고, 앱 목록 아이콘에는 16~256px `targetsize`와 테마별 경로를 제공합니다. MakePri가 이 변형들을 단일 패키지의 `resources.pri`에 등록합니다. [Windows 앱 아이콘 구성](https://learn.microsoft.com/en-us/windows/apps/design/iconography/app-icon-construction), [MakePri 리소스 인덱스](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-manual-conversion#generate-a-package-resource-index-pri-file-using-makepri)

두 설치 파일은 PDB를 제외하고, Release 바이너리에는 로컬 빌드 위치 대신 저장소 기준 경로를 기록합니다. Windows 10의 .NET 10 지원 범위는 LTSC 및 Enterprise 에디션을 확인하세요. [Windows용 .NET 요구 사항](https://learn.microsoft.com/en-us/dotnet/articles/core/windows-prerequisites)

## Partner Center 제출

Partner Center에서 **Product identity**의 세 값과 앱의 예약 이름을 확인합니다. `-ForStore`는 아래 네 값이 `AppxManifest.xml`과 다르면 빌드를 중단합니다. 예약 이름은 대소문자, 공백, 밑줄까지 일치해야 합니다.

|Partner Center 항목|스크립트 매개변수|기본값|
|---|---|---|
|Package/Identity/Name|`-IdentityName`|`Dohi.DutySetterDohi`|
|Package/Identity/Publisher|`-Publisher`|`CN=E48A1617-7247-4DD8-BB45-93E40961D6D4`|
|Package/Properties/PublisherDisplayName|`-PublisherDisplayName`|`Dohi`|
|Package/Properties/DisplayName (예약 이름)|`-DisplayName`|`Duty Setter_Dohi`|

`-DisplayName`은 패키지 표시 이름만 지정합니다. 시작 메뉴의 `uap:VisualElements/@DisplayName`은 `근무표`로 유지됩니다.

검증을 마친 게시 폴더로 MSIX만 다시 만들 때는 위 절차의 `$publish`와 `$release`를 지정하고 다음을 실행합니다.

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File installer/msix/build-msix.ps1 -ForStore -PublishDirectory $publish -OutputDirectory $release
```

제출의 **Packages** 페이지에는 `artifacts/release-2.2.0/final/DutySetter-2.2.0-x64.msix`를 올립니다. 버전은 `2.2.0.0`이며 Microsoft Store가 서명합니다. `runFullTrust`가 필요한 이유를 작성하고 Partner Center의 검증과 인증 결과를 확인합니다. [Store 제출 준비 체크리스트](https://learn.microsoft.com/en-us/windows/apps/publish/store-readiness-checklist), [MSIX 업로드](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/upload-app-packages)

상점 설명·기능·스크린샷은 market 작업트리의 `docs/store-submission/2.2.0/` 자료를 기준으로 입력합니다. 지원 이메일은 공개 지원 페이지의 문의 주소를 사용합니다. WPF 작업트리의 `artifacts/release-2.2.0/final/DutySetter-2.2.0-x64.msix`를 다음 값과 대조한 뒤 업로드합니다.

|첫 제출용 파일|크기(바이트)|SHA-256|
|---|---:|---|
|`DutySetter-2.2.0-x64.msix`|68,783,065|`178ed6d545fa84be13ef30e5c34144230b905093cc181a569f3083661894bb95`|

최종 제출용 MSIX의 SHA-256을 관제에서 전달한 값과 대조했습니다. 첫 제출이므로 ‘이 버전의 새 기능’은 비워 둡니다.

공개 원본은 `site/`의 내용을 게시한 `gh-pages` 브랜치 루트입니다. 2026-12-29에 세 주소와 공용 이미지의 HTTP 200 응답을 확인했습니다. 공개 개인정보 안내의 적용 대상은 아직 2.1.0입니다. 제출 전 2.2.0 적용 범위와 삭제 백업 안내를 갱신하고 공개본을 다시 확인합니다. [GitHub Pages 게시 원본 설정](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)

|용도|게시 파일|Partner Center 입력값|
|---|---|---|
|개인정보|[site/privacy/index.html](../../site/privacy/index.html)|https://goddohi.github.io/duty-setter/privacy/|
|지원|[site/support/index.html](../../site/support/index.html)|https://goddohi.github.io/duty-setter/support/|
|웹사이트|[site/index.html](../../site/index.html)|https://goddohi.github.io/duty-setter/|

소개와 지원 페이지는 [가상 명단 그림](../../site/images/roster.png) 한 장을 공유합니다. 이 그림은 사용 도움말용입니다.

## 로컬 설치와 데이터 경로 확인

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File installer/msix/build-msix.ps1 -PublishDirectory $publish -OutputDirectory $release -SignForLocalTest
```

이 옵션은 별도 시험 식별자 `DutySetter.LocalTest`를 사용해 `artifacts/release-2.2.0/local-test/`에 서명본과 공개 인증서 `DutySetter-local-test.cer`를 생성합니다. 개인 키를 담은 임시 PFX는 서명 후 삭제합니다. 설치 검증용 PC에서 이 공개 인증서를 로컬 컴퓨터의 **Trusted People**에 추가하는 단계에는 관리자 권한이 필요합니다. 관리자가 승인한 시험 PC에서는 서명본을 `Add-AppxPackage -Path <서명본 경로>`로 설치하고 시작 메뉴에서 **근무표**를 실행합니다. 설정을 저장한 뒤 다시 열어 확인하고, 해당 시험 패키지를 `Get-AppxPackage -Name DutySetter.LocalTest | Remove-AppxPackage`로 제거합니다. [Microsoft의 시험용 인증서 안내](https://learn.microsoft.com/windows/msix/package/create-certificate-package-signing)

앱은 설정과 월별 자료의 기본 경로를 Windows `LocalApplicationData` 아래의 `DutySetter`로 지정합니다. MSIX에서는 Windows가 이 경로의 새 파일을 패키지별 위치로 리디렉션할 수 있으며 패키지 제거 시 리디렉션된 자료가 제거될 수 있습니다. 설치 시험은 가상 명단을 사용합니다. 설치 위치의 파일은 Windows가 읽기 전용으로 관리합니다. [패키지 저장 동작](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes)

## 2026-12-25 Store 제출용 재빌드 이력 · 2.1.0 미제출

`WPF`와 `develop`의 `05254e9`에서 앱 소스와 버전에 변경이 없어 12월 24일 QA를 통과한 x64 게시본으로 MSIX를 다시 만들었습니다. Inno 설치 파일은 기존 QA 산출물을 유지했습니다.

|제출용 파일|크기(바이트)|SHA-256|
|---|---:|---|
|`DutySetter-2.1.0-x64.msix`|68,752,538|`e798681095e825b5033266ad7672632327c8f9121f298ef15ea18f913b8ebf94`|

- MakeAppx 패키징과 497개 항목의 CRC 검사를 통과했습니다. 게시 파일 443개를 바이트 단위로 대조하고, 매니페스트의 식별값 세 개·버전·언어·권한과 MakePri 인덱스의 제품 이름·이미지 50개를 확인했습니다. 서명, 인증서, 개인 키, PDB는 포함되지 않았습니다.
- WACK 미실행. Windows App Certification Kit는 설치되어 있으나 현재 세션에 명령줄 검사에 필요한 관리자 권한이 없습니다. [WACK 실행 요건](https://learn.microsoft.com/windows/uwp/debug-test-perf/windows-app-certification-kit)

## 2026-12-24 출시 QA 반영 및 검증

WPF 브랜치의 출발점은 `develop`의 `d816880`입니다. .NET SDK 10.0.101과 병렬도 1로 `restore --locked-mode`, Release 빌드, 전체 `dotnet test`를 실행했습니다. 복원 통과, 빌드 경고 0개·오류 0개, 시험 1,053건 통과·실패 0건·건너뜀 0건을 확인했습니다.

|QA 항목|조치 및 검증|
|---|---|
|P2-1 앱 버전|사이드바 하단에 기존 캡션 크기와 보조 회색으로 `근무표 2.1.0`을 표시합니다. 버전은 `AssemblyInformationalVersion`에서 읽습니다. 추가한 Release UI 시험에서 수정 전 `AppVersion`이 없어 실패했고 수정 후 네 메뉴에서 표시와 위치를 확인했습니다. MSIX에서 추출한 EXE의 실제 창에서도 Windows UI Automation으로 같은 문구를 읽었습니다.|
|P3-1 고배율 아이콘|200%·400%와 앱 목록 크기·테마 변형을 추가했습니다. 총 50개 PNG의 규격·투명도를 확인했고 MakePri 상세 덤프에서 패키지 식별자와 50개 파일 경로를 대조했습니다. 설치된 시작 메뉴의 실제 배율 선택은 미확인입니다.|
|P3-2 실패 후 패키징|Release 명령 블록은 모든 외부 명령의 종료 코드를 확인하고 새 게시 폴더를 사용합니다. 모의 종료 코드 23에서 다음 줄이 실행되지 않았고 기존 게시 폴더도 거부했습니다.|
|P3-3 저장 알림 시험|2.8초 대기 뒤 UI 스레드가 제시간에 돌아오는지 검사하는 대신, 알림이 숨겨지는 이벤트에서 경과 시간을 기록합니다. 즉시 표시, 조기 소멸 방지, 최종 닫힘을 단독 시험과 전체 시험에서 확인했습니다. 앱의 3초 타이머는 유지했습니다.|

|`artifacts/release-2.1.0/` 산출물|크기(바이트)|SHA-256|
|---|---:|---|
|`DutySetter-Setup.exe`|49,491,146|`84f280582181467723c3ebd9682788e53d784566e38031a4e1a9b4e99b7faf07`|

- 앱의 파일·어셈블리 버전 `2.1.0.0`, 제품·정보 버전 `2.1.0`, Inno 파일 버전 `2.1.0.0`을 확인했습니다. MSIX 매니페스트, x64 .NET 10.0.1 게시 파일 일치, 서명본 압축 해제를 검증했습니다. 당시 시험용 MSIX의 매니페스트와 리소스 인덱스도 대조했습니다.
- MSIX에서 추출한 EXE의 `--self-test` 두 번 모두 종료 코드 0이었습니다. 기본 `%LOCALAPPDATA%\DutySetter\self-test` 실행에서 한글 설정 저장·재로드와 인쇄 미리보기·PDF·XLSX 생성을 확인했습니다. 추출한 패키지 파일 498개의 SHA-256은 기본 경로 시험 전후 일치했습니다. Dispatcher 최대 간격은 35.066ms, 취소는 0.757ms였습니다. 스크립트와 self-test의 상세 결과는 `artifacts/release-2.1.0/verification/qa-2026-12-24/results.json`에 있습니다.
- `verify_architecture.py`, `verify_banned_api.py`, `verify_stable_hash_processes.py`, `verify_engine_processes.py`가 통과했습니다. 기존 쪽별 출력 기준 자료를 사용한 `verify_weekdays.py`, `verify_pdf_redesign.py`, T52 확장 검증과 새 self-test 출력의 `DutySetter.PackageVerifier`도 통과했습니다. `verify_xlsx.py`의 엄격 격리는 호스트 보안 DLL `TENXWGuard64_148.dll` 때문에 종료 코드 1이었습니다. `--allow-host-modules` 진단과 확장 출력 검증은 통과했습니다.
- 앞선 일반 권한 설치 시험에서는 `Add-AppxPackage`가 인증서 신뢰 오류 `0x800B0109`로 실패했습니다. 이번 재검증도 인증서 신뢰 설정을 바꾸지 않은 상태에서 진행했습니다. 시험 패키지는 등록되지 않았으며, MSIX 등록 후 시작 메뉴 실행·제거·패키지별 저장 경로는 미확인입니다. [Microsoft의 패키지 서명 오류 안내](https://learn.microsoft.com/en-us/windows/win32/appxpkg/how-to-troubleshoot-app-package-signature-errors)
