# 근무표 2.1.0 Store 제출 자료 검토 · 2026-12-25

**P1 1건 · P2 3건 · P3 2건.** 제출용 MSIX는 요청한 제품과 일치한다. 커밋 전에 공개 승인 범위를 벗어난 이메일을 빼고, 제출 문구와 업로드 경로를 통일해야 한다. 공개 주소 3개의 404는 문서에 적힌 미게시 상태와 일치한다. 게시 후 확인이 필요한 제출 조건으로 구분했다.

대상은 WPF `05254e9`의 미커밋 파일 13개와 market `de8b3a1`의 미추적 파일 9개다. 아래에서 **제출 폴더**는 각 작업트리의 `docs/store-submission/2.1.0/`을 가리킨다. 배포용 MSIX와 market의 상점 이미지 5장은 검사만 했다. 앱 빌드·설치, 메일 발송, Pages 배포, Partner Center 로그인·업로드·제출은 하지 않았다.

## P1

### 1. 공개 승인을 받은 연락처가 허용한 페이지 밖에도 들어 있다

승인 범위는 WPF의 공개 페이지 3개로 한정했다. `docs/privacy/index.html:33,42`와 `docs/support/index.html:37,46`의 표시 주소와 메일 링크는 승인값과 일치한다. 루트 소개 페이지에는 주소가 없다. 다음 **7개 파일**에도 같은 주소가 원문으로 들어 있다.

| 작업트리 | 허용 범위 밖의 파일과 줄 |
|---|---|
| WPF | `docs/release/msix.md:63`, 제출 폴더의 `Store-입력문구.txt:27`, `privacy/index.html:33,42`, `support/index.html:37,46` |
| market | 제출 폴더의 `Store-입력문구.txt:88`, `링크-및-상태.txt:5,34`, `처음부터-따라하기.html:100` |

`WPF/docs/release/msix.md:65–71`은 `docs/` 전체를 게시하도록 안내한다. 이대로면 제출 문안·릴리스 기록과 안내문 사본도 게시 원본에 들어간다. 이는 market의 `링크-및-상태.txt:28–34`에서 내부 자료 제외를 요구한 내용과 충돌한다. 링크를 걸지 않아도 파일 주소로 접근할 수 있다. [GitHub Pages 게시 원본과 공개 범위](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site)

**조치** — 허용한 두 안내 페이지에만 주소를 남기고, 다른 문서에서는 ‘공개 지원 페이지의 문의 주소’로 참조한다. 공개 사이트에는 루트·개인정보·지원 HTML과 실제로 쓰는 이미지만 배포한다. 루트와 지원 페이지가 제출 폴더의 `support/screenshots/03-roster.png`를 참조하므로, 이 경로를 유지하거나 이미지 이동과 동시에 두 링크를 고쳐야 한다. 검토 시점에 해당 주소가 실제로 공개된 사실은 확인되지 않았다.

## P2

### 1. 따라하기 문서가 존재하지 않는 MSIX 경로를 지정한다

- market `처음부터-따라하기.html:108–111`은 `artifacts/release-2.1.0/store/DutySetter-2.1.0-x64.msix`를 선택하라고 한다. 두 작업트리 모두 그 위치에는 파일이 없다.
- `WPF/docs/release/msix.md:11,32,58–61`, `installer/msix/build-msix.ps1:181–186`과 실제 파일이 일치하는 위치는 **WPF 작업트리의 `artifacts/release-2.1.0/DutySetter-2.1.0-x64.msix`**다. 안내서에서 `store/`를 빼고 작업트리를 명시한다. 아래 검증 해시와 대조한 파일을 사용한다.

### 2. 같은 경로의 제출 문안 두 판이 서로 다른 이미지와 진행 상태를 가리킨다

두 작업트리에 같은 이름의 새 파일이 있어 그대로 합치면 어느 판을 사용할지 모호하다. 특히 `02-availability.png`와 `04-counts.png`는 두 세트에 모두 있으나 내용과 크기가 다르다. WPF의 캡션을 따르면 Store 최소 해상도보다 작은 지원용 이미지를 선택하게 된다.

| 비교 | WPF `Store-입력문구.txt` | market `Store-입력문구.txt` |
|---|---|---|
| 설명과 기능 | 5–18행. 기능 8개, 확정 칸 유지와 다시 만들기를 명시 | 9–50행. 기능 14개, 검색어 7개, 생성 전 점검, 출력 양식, 업데이트 문구 포함 |
| 캡션 | 20–24행. 명단부터 시작하는 지원용 4장, ‘오후’ 예시 | 55–69행. 달력부터 시작하는 상점용 5장, ‘저녁’ 예시 |
| 제품·진행 상태 | 41–51행. Store ID 확인 전, 가격 미정, 연령 질문 안내 | 95–112행. 심사 메모·권한 사유·Store ID 수록. 별도 `링크-및-상태.txt:43–49`는 가격·연령 등급 완료로 기록 |
| 지원·게시 | 26–39행. 연락처·주소·범주 | 71–93행. 같은 URL 3개와 범주, 개인정보 접근 질문과 수동 게시 제안 추가 |

**권고** — market판을 상점 입력 기준으로 삼는다. HTML의 설명·기능·검색어·캡션·심사 메모와 해당 텍스트가 일치한다. P1 연락처 정리 후 WPF판의 ‘확정한 칸을 유지하는 다시 만들기’만 기능에 보완한다. 지원용 그림 설명은 도움말 자료로 분리한다. 제품 세 값과 패키지 경로는 WPF 실물을 기준으로 하고, Store ID와 가격·연령 등급의 계정 상태는 제출 직전 실제 계정에서 확인한다.

### 3. 첫 사용 안내에서 기본 화면에 없는 ‘오후’를 선택하라고 한다

`WPF/docs/support/index.html:26`과 제출 폴더 `support/index.html:26`은 ‘월수금’과 ‘오후’를 선택하도록 안내한다. 최초 설정은 `src/DutySetter.App/MainWindow.xaml.cs:55–58`, `Simple/SimpleSettingsMapper.cs:90–93`에 따라 3교대가 **주간·저녁·야간**이고 2교대는 주간·야간이다. `Simple/SimpleWorkersPage.Weekdays.cs:187–203`은 실제 설정된 이름을 사용한다. ‘오후’는 `tests/DutySetter.App.UiTests/ShiftAvailabilityFlowTests.cs:187`의 가상 교대명이며 WPF 지원용 그림에는 이 이름이 보인다. 기본 예시를 ‘저녁’으로 맞추고 그림을 갱신하거나, 설정에 따라 이름이 다르며 그림에서는 ‘오후’라고 설명한다.

## P3

1. **점검 문구의 적용 조건** — market `Store-입력문구.txt:11,31,49`, `처음부터-따라하기.html:130,147,162`. 근무 가능 유형을 제한한 예시에서는 설명이 맞는다. 다만 ‘반복 근무 점검’은 모든 연속 근무나 배정 결과를 예측하는 기능으로 읽힐 수 있다. `Simple/SimpleRosterPage.cs:286–296`, `Simple/WeekdayPreflight.cs:18–20,39–76`상 유형 제한이 있고 같은 교대의 한 자리를 같은 한 사람만 여러 날짜에 맡을 수 있을 때 쏠림을 경고한다. ‘가능 근무를 제한하면 인원이 부족하거나 한 사람만 가능한 교대를 미리 알려 줍니다’로 좁히기를 권한다.
2. **상점 이미지가 Git 추가 대상에 보임** — market `스크린샷-계획.txt:8–9`는 5장을 커밋에서 제외한다고 명시하지만 이 작업트리에서 5장 모두 `git status`에 `??`로 보이며 `git check-ignore`에도 걸리지 않는다. 현재 스테이징된 파일은 없다. 문서 4개만 경로로 지정해 추가하고 커밋 전 목록을 재확인한다. WPF의 제출용 MSIX는 `.gitignore:6`에 의해 제외된다.

## 개인정보 안내와 실제 동작

개인정보 안내와 실제 저장·전송·제거 동작 사이에서 P1에 해당하는 사실 오류는 찾지 못했다. 일반 실행의 기본 동작을 기준으로 코드와 대조했다. 네트워크 패킷이나 운영자의 실제 메일 보관 절차를 검증한 것은 아니다.

| 검토 항목 | 확인 결과와 근거 |
|---|---|
| 전송 | `docs/privacy/index.html:7,20–22`. 앱 소스에서 로그인·원격 수집·광고·분석·네트워크 업로드 경로를 찾지 못했다. 외부 파일 열기와 사용자가 고른 Windows 인쇄는 별도다. 공유 경로 저장·동기화·네트워크 프린터에는 정보가 전달될 수 있다는 예외를 유지하고, 첫 요약에도 ‘앱이 개발자에게 자동 전송하지 않습니다’라고 쓰면 더 명확하다. |
| 저장 위치 | `App.xaml.cs:11–17`, `MainWindow.xaml.cs:34`, `ViewModels/SettingsViewModel.cs:15,55,79,114`, `ViewModels/RosterViewModel.cs:21–22,56–57,365`, `src/DutySetter.Storage/JsonStore.cs:68,90–92`. 기본 루트는 `%LOCALAPPDATA%\DutySetter`다. 설정·화면 환경설정·초안·확정본·백업이 남는다. 복구 요청은 시작 월과 스키마 버전을 기록한다. 별도 실행 인수 `--data-dir`로 경로를 바꿀 수 있다. |
| 내보내기·인쇄 | `Simple/SimpleRosterPage.cs:214`, `Views/PrintOutputService.cs:42–50,66–83`, `src/DutySetter.Output/XlsxRenderer.cs:10,108–109`, `src/DutySetter.Output/Pdf/PdfRenderer.cs:27–31`. 저장 창에서 고른 경로에 XLSX·PDF를 기록한다. 실제 인쇄는 선택한 Windows 프린터로 보낸다. |
| 제거 | `docs/privacy/index.html:26–29`, `docs/support/index.html:33`, `installer/duty-setter.iss:18–35`. 일반 설치본은 설정 폴더를 제거하지 않는다. Store 설치본은 패키지별로 리디렉션된 자료가 제거 시 삭제될 수 있다. 별도 내보내기 안내와 [Microsoft의 MSIX 저장·제거 설명](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes)이 일치한다. |

위 표의 앱 상대 경로는 `WPF/src/DutySetter.App/` 기준이다. 기능 설명 중 공동 근무, 격주·고정, 두 배정 방식, 칸 확정·월 확정, 근무일 집계, 인쇄 3양식과 엑셀 2시트는 구현과 일치한다. 주요 근거는 `Simple/SimpleWorkersPage.cs:299`, `Simple/SimpleWorkersPage.Weekdays.cs:128–134,226`, `Simple/SimpleShiftsPage.cs:33–59,143`, `Simple/SimpleRosterPage.cs:1139–1161,1234`, `ViewModels/RosterViewModel.cs:229–235,365`, `Views/PrintPreviewPanel.cs:46,103–107`이다.

## 패키지·링크·스크린샷 확인

- **MSIX** — 사용자가 제공한 Partner Center 값과 패키지 내부 `AppxManifest.xml`을 대소문자까지 대조했다. Name `Dohi.DutySetterDohi`, Publisher `CN=E48A1617-7247-4DD8-BB45-93E40961D6D4`, PublisherDisplayName `Dohi` 모두 일치한다. 템플릿의 `0.0.0.0`은 빌드 시 교체되어 실물은 `2.1.0.0`, x64, ko-KR, `runFullTrust`다. `AppxSignature.p7x`가 없고 Windows도 `NotSigned`를 반환했다. [Store 서명 및 버전 규칙](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/app-package-requirements)에 부합한다.
- **무결성** — 68,752,538바이트, SHA-256 `e798681095e825b5033266ad7672632327c8f9121f298ef15ea18f913b8ebf94`. 총 497개 항목의 CRC 오류 0건, 직전 QA 게시본 443개와 내용 차이 0건이다. 변경 파일과 패키지에서 P1에 적은 주소 외 다른 개인 이메일, 사용자 실명·개인 경로·PC명, 인증서 파일·비밀키를 발견하지 못했다. 제품의 공개 게시자 식별값은 인증서나 비밀키가 아니다.
- **Pages** — `/duty-setter/` 하위 경로를 기준으로 공개 HTML 3개와 안내문 사본 2개의 링크·이미지·메일 대상을 확인했다. 현재 구조에서 끊긴 상대 경로는 없었다. market 따라하기의 로컬 문서 링크와 내부 앵커도 정상이었다. `링크-및-상태.txt:11,17–18,24`의 게시 원본은 WPF의 실제 `docs/privacy/index.html`, `docs/support/index.html`, `docs/index.html`을 기준으로 갱신해야 한다. 12월 25일 비로그인 GET 결과 [소개](https://goddohi.github.io/duty-setter/)·[개인정보](https://goddohi.github.io/duty-setter/privacy/)·[지원](https://goddohi.github.io/duty-setter/support/) 모두 HTTP 404였다. 배포 후 HTTP 200과 실제 본문·그림을 확인하기 전에는 제출하지 않는다.
- **상점 이미지** — market의 달력·가능 근무·목록·횟수·인쇄 5장을 각각 열어 확인했다. 전부 1920×1080 PNG이고 파일당 50MB 미만이다. [Microsoft 데스크톱 이미지 규격](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/screenshots-and-images)에 맞는다. 촬영 계획에서 가상으로 지정한 8명 외 이름, 개인 경로·PC명·메일 주소·프린터 이름이 보이지 않았다. 월·수·금 저녁 선택, 해당 근무 11회와 전체 93회, A4 가로 1쪽이 캡션과 일치했다. WPF 지원용 4장도 가상 표기만 보였지만 1280×820으로 Store 최소 가로 1366px에 미달한다. 두 세트 모두 EXIF나 개인 텍스트 메타데이터를 발견하지 못했다.

커밋 보류 — 승인 범위 밖의 이메일을 제거하고, MSIX 선택 경로·상점 입력 기준판·기본 교대 안내를 바로잡아야 한다.
