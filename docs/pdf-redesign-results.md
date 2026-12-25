# 인쇄 미리보기와 PDF 개편

## 빈 PDF 재현과 수정

사용자 보고 사례는 인쇄한 PDF에서 칸 윤곽만 보이고 글자가 빠지는 현상이었다. 가상 회귀 시험에서는 상자만 그린 PDF로 이 실패를 재현했다. 당시 앱의 인쇄는 WPF 문서를 가상 PDF 프린터로 보냈고, 기존 PDF 시험은 PDFsharp가 직접 저장한 파일을 검사했다.

PDF 프린터를 고르면 맑은 고딕을 내장한 PDF를 앱에서 직접 저장한다. 회귀 시험은 글자 없는 가상 프린터 결과를 재현한 뒤 근무표 인쇄 버튼과 PDF 저장 경로에서 날짜·가상 이름을 추출한다. 글자가 없는 배치는 PDF 저장 단계가 거부한다. 맑은 고딕이 없으면 PDF 저장을 비활성화하고 대체 글꼴로 인쇄할 수 있다. Excel 저장은 기존 경로를 사용한다.

## 미리보기와 세 양식

- 기본 벽걸이형은 수정된 `PdfSimple.dc.html`의 1123×794 가로 시안을 기준으로 한다. A4 가로 한 달 한 장, 큰 월 제목, 가로 날짜 띠, 주마다 이름 아래 메모 공간, 휴일 색상과 공휴일 이름을 표시한다.
- 달력형은 시안의 날짜별 칸과 주·저·야 태그를 적용했다. 사람별은 날짜별 교대와 유형별·총 횟수를 표시한다. 모두 초안/확정 상태와 출력일을 표시하고, 성만 모드에서는 겹치는 성을 두 글자로 구분해 범례를 붙인다.
- 앱 안에서 양식·A4/A3·방향·이름 표시를 선택한다. PDF 파일을 메모리에서 만들고 Windows PDF 렌더러로 그 파일을 읽어 표시한다. 쪽 넘김과 확대는 저장 결과를 바꾸지 않는다. 옵션 전환이 실패하면 이전 쪽과 저장 버튼이 함께 비활성화된다.
- 저장 버튼은 미리보기에서 렌더링한 PDF 바이트를 그대로 저장한다. 일반 프린터에는 같은 페이지 이미지를 용지 크기에 맞춰 보낸다. 가상 프린터로 받은 이미지와 미리보기의 모든 픽셀을 비교하는 시험을 추가했다.

## 출력 대조와 캡처

세 양식 × 두 용지 × 두 방향 × 세 가상 명단 × 두 이름 방식의 **72조합**이다. 월간 고정표는 6명 당직 26자리, 7명 3교대와 같이 근무 186자리(12월 18일 저녁 1자리 미배정), 30명 3교대 558자리다. 서로 다른 날짜·교대·담당자·미배정을 앱 버튼으로 내보낸 PDF에서 추출해 고정표와 대조하고 날짜 머리글 및 PDF 글자 경계를 검사했다. 독립 Python 검사도 PDF 용지 크기·맑은 고딕 내장·페이지 이미지·게시본 버튼 출력의 가상 이름 횟수를 확인했다.

캡처와 시험 출력은 `artifacts/pdf-redesign/`에 있다. `screens/`에 미리보기 네 장, 각 조합 폴더에 PDF와 페이지 PNG 76장을 저장했다. 대표 이미지와 조합별 모아보기 `contact-*.png`를 직접 확인했다. 벽걸이형은 회색 띠와 큰 이름, 달력형은 날짜 칸과 교대 태그, 사람별은 날짜 열과 횟수 열을 시안과 비교했다. 조밀한 사람별 표에는 이어지는 쪽이 생겼다.

## 다시 실행하는 명령과 최종 결과

```powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore -warnaserror
dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet publish src/DutySetter.App -c Release --no-build --no-restore -o artifacts/pdf-redesign/publish
Start-Process artifacts/pdf-redesign/publish/DutySetter.App.exe -ArgumentList '--self-test --output artifacts/pdf-redesign/packaged' -WindowStyle Hidden -Wait
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/pdf-redesign/packaged
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
python tests/tools/verify_xlsx.py artifacts/pdf-redesign/packaged artifacts/pdf-redesign/publish
python tests/tools/verify_xlsx.py artifacts/pdf-redesign/packaged artifacts/pdf-redesign/publish --allow-host-modules
python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended artifacts/pdf-redesign/publish
python tests/tools/verify_pdf_redesign.py artifacts/pdf-redesign artifacts/pdf-redesign/packaged
```

동일 소스와 시험을 대조한 별도 검증 폴더에서 잠금 복원 성공, Release **경고 0·오류 0**, 전체 **738통과·0실패·0건너뜀**을 확인했다. Domain 164, Engine 218, Storage 20, App UI 311, Output 25다. 아키텍처·금지 API·별도 프로세스 결정성·독립 PDF 검사와 F-OWN 및 T52 확장 PackageVerifier가 통과했다. 배포 폴더에서 실행한 self-test는 종료 0이며, Dispatcher 최대 43.813ms, 취소 83.963ms였다. 첫 실행에 사용하던 PDF·XPS·XLSX 경로도 유지한다. 최종 TRX는 `artifacts/pdf-redesign/final/`에 있다.

동일 게시 파일을 `publish/win-x64`에 두고 `python tests/tools/collect_notices.py`와 Inno Setup의 `ISCC.exe /Q installer/duty-setter.iss`로 설치 파일도 만들었다. 기존 설치에 영향을 주지 않도록 앱 ID를 분리하고 바로가기·제거 등록을 뺀 검증용 설치 스크립트를 별도 폴더에서 실행했다. 설치와 설치된 실행 파일의 self-test가 모두 종료 0이다. 설치된 EXE와 App/Output DLL의 해시가 게시 파일과 일치했다. 설치본 버튼으로 만든 PDF의 가상 이름·A4 가로 한 쪽·맑은 고딕 내장을 확인했다. 설치본 Dispatcher 최대 46.468ms, 취소 43.666ms다. 표준 설치 파일과 설치 후 버튼 출력은 `artifacts/pdf-redesign/installer/`에 있다.

## 검증 범위

물리 프린터의 컬러·흑백 실물과 제조사별 프린터 여백·배율 동작은 측정하지 않았다. PDF 출력은 가상 자료를 사용해 앱 버튼과 게시본 실행 파일에서 검증했다. 레이아웃은 Windows 글꼴과 PDF 렌더러를 사용한다. 엄격 모듈 격리는 Windows 폴더와 게시본 폴더 밖의 호스트 보안 DLL 로드로 실패했다. 호스트 모듈 허용 모드의 출력 검사는 통과했다.

## 이름 구분과 글자 크기 보강

벽걸이형과 달력형에서 공동 자리 안의 이름은 가운데점, 자리 사이는 쉼표와 공백으로 표시한다. 다음 자리가 새 줄로 가면 쉼표는 앞 줄 끝에 남고, 이름의 시작 위치는 첫 줄과 같다. 벽걸이형의 작은 회색 교대 글자와 이름은 첫 줄의 같은 기준선에 놓인다. 미배정 글자도 그 교대 안에서 같은 크기로 적고 색으로 구분한다.

달력의 모든 날짜가 같은 본문 글자 크기를 사용하도록 가장 많은 공간이 필요한 칸을 먼저 계산한다. 사람별 표의 날짜별 교대 표시는 기존 고정 크기를 유지하고, 이름 크기는 페이지에 들어가는 이름 전체를 보고 정한다. 새 회귀 시험은 PDF에서 추출한 글자로 공동 자리의 쉼표, 둘째 줄의 시작점, 교대 글자의 기준선, 페이지 내 이름 크기를 비교한다. 수정 전 새 시험 5건이 모두 실패했고, 수정 후 기존 출력 품질 시험을 포함해 10건이 통과했다.

잠금 복원과 Release `-warnaserror` 빌드가 성공했다. 전체 `dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1`은 **743통과·0실패·0건너뜀**이다. 세 양식의 72조합을 다시 출력해 고정 날짜·담당자·미배정과 글자 경계를 확인했다. 새 Release 실행 파일의 버튼 self-test와 독립 PDF 검사도 통과했다.

기존 A4 가로 7명 벽걸이형 PNG를 포함해 페이지 PNG 77장과 미리보기 캡처를 `artifacts/pdf-redesign/`에 갱신했다. 이번 출력에서 30명 전체 이름을 쓰는 A4 세로 벽걸이형은 쉼표와 자리 단위 줄바꿈을 반영하면서 두 쪽으로 나뉜다. 두 쪽 모두 글자와 담당자 추출을 확인했다. 최신 TRX는 `artifacts/pdf-redesign/typography-final/`에 있다.

## 12월 17일 QA 재검토

| 번호 | 수정과 고정 검증 |
| --- | --- |
| 1 | 사람별 A4 세로에서 날짜 열 너비를 확보하고, 유형이 많으면 전체 유형별 합계를 뒤쪽에 표시한다. 유효한 설정의 30개·100개 유형에서 날짜 기호와 모든 유형 합계를 추출해 대조했다. |
| 2 | 휴가 칸은 벽걸이형·달력형에서 이름 옆에 휴가, 사람별에서 `휴`로 표시한다. 실제 근무와 분리하고 유형별·총 횟수에 더하지 않는다. 단일 휴가 표의 고정 기대값은 0회다. |
| 3 | 시간이 다른 평일·토요일 교대는 서로 다른 기호를 쓴다. 평일 주간 07:00–15:00·야간 23:00–07:00, 토요일 주간 08:00–20:00·야간 20:00–08:00의 범례와 실제 날짜 칸을 대조했다. |
| 4 | 성이 같은 세 가상 이름에서 이미 사용한 약어를 항상 검사한다. 본문과 범례에서 세 사람의 고유 약어가 각각 일치한다. |
| 5 | 긴 미배정 내역은 뒤쪽에 이어지는 별도 쪽으로 보내고 한 번만 출력한다. 31일×두 교대의 미배정 62건을 날짜별로 대조하고 글자 경계를 검사했다. |
| 6 | 인쇄 가능한 장치 영역 안에 페이지 전체를 비율 유지해 배치한다. 비대칭 여백을 지정한 전송 시험에서 상하좌우 경계와 종횡비를 검사했다. |
| 7 | 한컴 PDF와 Microsoft Print To PDF는 설치된 드라이버 식별자로 판별한다. 두 큐의 이름을 바꾼 경우 검색 가능한 한글과 맑은 고딕이 내장된 PDF를 저장하고, 이름에 PDF가 들어간 물리 장치는 인쇄 작업을 받는다. |
| 8 | 맑은 고딕이 없어 대체 글꼴로 인쇄하는 경로에서도 선택한 양식과 이름 방식을 사용한다. 벽걸이형 제목, 성, 약어 범례를 인쇄 작업의 글자에서 확인했다. |
| 9 | 해당 교대의 순번이 이미 진행됐거나 빈칸이 수동 수정이면 월초 시작자에 근거한 원인 힌트를 표시하지 않는다. 이월된 정보만으로 당시 차례를 알 수 없는 날에는 부족 자리 수만 표시한다. |
| 10 | 전월 야간과 이번 달 첫 근무가 겹치는 경고를 누르면 이번 달 1일에 포커스를 주고 그 담당자 편집을 연다. 두 날짜는 경고에 표시한다. |
| 11 | 설정 변경 안내와 다시 만들기 버튼을 경고 접이 영역 밖에 뒀다. 보이는 버튼으로 다시 만들기 확인을 열고, 취소 후 이전 수동 칸을 확인하는 시험을 추가했다. |
| 12 | PDF에 인쇄된 요일·날짜·이름의 좌표를 읽어 날짜별 교대·공동 자리·미배정과 사람 행을 고정표에 대조한다. 제품의 셀 좌표 데이터는 제거했다. 주간/야간 담당자 교환 두 사례와 사람 행 제목 교환이 각각 기대값 불일치로 실패하는지 검증한다. |

하드웨어 실물 출력은 하지 않았다. #6–8은 실제 앱 버튼 동작과 모의 인쇄 전송을 검증했다. 자동 PDF 분기는 이 호스트에서 확인한 두 드라이버를 대상으로 한다. 다른 PDF 드라이버에서는 앱의 **PDF로 저장**을 사용할 수 있다.

### 실패 우선과 최종 검증

- `artifacts/qa-2026-12-17/`의 `p1-red/`는 휴가와 교대 시간 시험 5건의 실패를, `pdf-p2-red/`는 유형 열·약어·미배정 내역 시험 3건의 실패를 기록한다. `p2-red/`에서 인쇄·원인 힌트·날짜 이동·PDF 변형 시험이 실패했고, 설정 배너는 저장본을 다시 열어 접힌 화면을 재현한 뒤 `banner-red/`에서 실패를 확인했다.
- 소스와 시험 **286개 파일**의 해시를 대조한 별도 Release 빌드에서 잠금 복원이 성공했고 경고·오류는 **0건**이다. 전체 **765통과·0실패·0건너뜀**(Domain 164, Engine 218, Storage 20, App UI 338, Output 25)이다. TRX는 `artifacts/qa-2026-12-17/final/`에 있다.
- F30 평가 3.227ms, 수정 표시 132.926ms, 미배정 표시 80.039ms, Dispatcher 최대 65.361ms, 취소 27.292ms였다. 기준을 바꾸지 않았다.
- 아키텍처·금지 API·기본 시드와 명시 시드·공동 자리의 별도 프로세스 결정성, PDF·XLSX 및 두 고정 출력 사례의 PackageVerifier가 통과했다. 새 게시본 self-test는 종료 0이었다. 엄격 모듈 격리는 이전과 같은 호스트 보안 DLL 로드로 종료 1이며, 호스트 모듈 허용 모드의 출력 검사는 통과했다.
- 세 양식 72조합의 PDF·페이지 PNG 77장과 미리보기 4장을 `artifacts/pdf-redesign/`에 갱신했다. 휴가, 다른 교대 시간, 다유형 합계와 62건 미배정의 회귀 PNG 17장은 `artifacts/qa-2026-12-17/pdf/`에 있다. 경계 경고와 설정 안내 화면은 `artifacts/simple-ui/design-match/`의 `QaYearBoundaryOverlap.png`, `QaSettingsBanner.png`로 확인할 수 있다.
- 커밋 대상 305개 텍스트에서 개인 경로·실제 명단 이름·ID·PC 이름·이메일·설정 원본 일치가 없었다. 사용자 앱에서 데이터를 열거나 프린터에 보내지 않았다.

```powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore -warnaserror
dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1 --logger 'trx;LogFilePrefix=qa-final' --results-directory artifacts/qa-2026-12-17/final
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet publish src/DutySetter.App -c Release --no-build --no-restore -o artifacts/qa-2026-12-17/publish
Start-Process artifacts/qa-2026-12-17/publish/DutySetter.App.exe -ArgumentList '--self-test --output artifacts/qa-2026-12-17/packaged' -WindowStyle Hidden -Wait
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/qa-2026-12-17/packaged
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
python tests/tools/verify_pdf_redesign.py artifacts/pdf-redesign artifacts/qa-2026-12-17/packaged
python tests/tools/verify_xlsx.py artifacts/qa-2026-12-17/packaged artifacts/qa-2026-12-17/publish
python tests/tools/verify_xlsx.py artifacts/qa-2026-12-17/packaged artifacts/qa-2026-12-17/publish --allow-host-modules
python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended artifacts/qa-2026-12-17/publish
```

## 12월 17일 재검토의 남은 8건

| 번호 | 수정과 고정 검증 |
| --- | --- |
| 7 | 미리보기에서 **인쇄**, **PDF 파일로 저장**을 선택한다. 미확인 PDF 드라이버 사례에서 파일 저장을 고르면 프린터 선택 창 없이 검색 가능한 한글과 맑은 고딕이 내장된 PDF를 저장한다. 인쇄를 고르면 프린터로 보낸다. |
| 13 | 원래 기호와 생성한 기호를 함께 예약한다. 기존 `주1`을 보존하고 두 `주` 유형에 `주2`, `주3`을 배정했다. 같은 날의 부족 내역은 유형 ID로 집계해 각 1자리를 출력한다. |
| 14 | 벽걸이형에도 해당 날짜의 당직 기호를 적는다. 토요일 날짜 예외는 평일 시간 기호 `당1`, 일반 토요일은 `당2`로 읽힌다. |
| 15 | 유형명과 횟수는 같은 항목으로 나누고, 사람별 합계가 계속되는 쪽에 담당자 제목을 반복한다. 100유형을 가진 가상 명단 두 사람의 합계 200개를 각 쪽에서 해당 사람에게 연결해 정확히 한 번씩 확인했다. |
| 16 | 같은 유형의 한 날짜 미배정은 `형01×30`처럼 묶는다. 각 행의 높이를 따로 계산한다. 30명·3교대의 90자리 사례에서 본문 두 쪽에 일반 행과 미배정 행을 출력하고 유형별 30·총 90을 확인했다. |
| 17 | 세 양식의 긴 제목을 줄바꿈하고 늘어난 머리글 높이 아래에 표를 그린다. 100자 제목 전체, 상태, 글자 경계를 쪽마다 확인했다. |
| 18 | 긴 휴일은 칸에서 `휴일*`로 표시하고 날짜별 전체 이름을 페이지 아래에 적는다. 크기가 큰 목록은 휴일 이름 부록에 싣는다. 앞부분이 같은 두 이름도 각각의 날짜와 대조했다. |
| 19 | 가장 긴 이름의 폭이 칸을 넘어가면 7pt 이상에서 줄을 나누고 필요할 때 이어지는 쪽에 출력한다. 50자 이름, 다른 담당자, 가운데점으로 연결된 공동 자리의 두 이름을 읽는다. 낱장에서는 날짜와 교대 기호, 글자 경계를 확인한다. |

수정 전 새 시험 12건에서 실패를 확인했다. 회귀 시험을 다듬어 합계가 두 사람 모두 쪽 경계를 넘는 입력과, 공동 자리의 두 50자 이름이 여러 쪽에 이어지는 사례도 검증했다. 인쇄 시험은 선택 창·전송을 모의 구성으로 확인했다.

### 최종 검증과 캡처

- 잠금 복원과 Release `-warnaserror`가 통과했다. 경고·오류 0건, 전체 **778통과·0실패·0건너뜀**이다. Domain 164, Engine 218, Storage 20, App UI 351, Output 25다. 집중 시험은 28건 통과했다.
- #14와 #15의 보강 시험은 이전 Release의 출력 DLL에도 다시 실행했다. 이전 버전은 토요일 예외의 `당1` 누락과 합계 쪽의 담당자 제목 누락으로 각각 실패했다. 최초·보강 실패 및 최종 TRX는 `artifacts/qa-pdf-recheck/`에 있다.
- 72조합에서 고정 날짜·교대·담당자와 PDF 글자 경계를 대조했다. 페이지 PNG 77장과 출력 방식 선택을 포함한 미리보기 PNG 5장을 `artifacts/pdf-redesign/`에 갱신했다. 8건의 회귀 PNG 23장은 `artifacts/qa-pdf-recheck/`에 있다. 합계 계속 쪽, 긴 제목, 긴 휴일 및 90자리 표를 PNG에서도 확인했다.
- 아키텍처, 금지 API, 별도 프로세스 결정성, PDF·XLSX 검사와 PackageVerifier가 통과했다. 게시본 self-test는 종료 0이다. 엄격 모듈 격리는 기존 호스트 보안 DLL 로드로 종료 1이며, 호스트 모듈 허용 모드의 출력 검사를 통과했다. 실물 인쇄는 확인 범위에 포함되지 않는다.
- 최종 F30 평가 3.090ms, 수정 표시 149.096ms, 미배정 표시 92.114ms, Dispatcher 최대 102.344ms, 취소 47.437ms였다. 제품과 시험 287개 파일의 해시를 검증 폴더와 대조했고, 커밋 대상 306개 텍스트에서 개인 경로·실제 명단 이름과 ID·PC명·이메일·설정 원본 일치가 없었다.

```powershell
dotnet restore --locked-mode
dotnet build DutySetter.sln -c Release --no-restore -warnaserror
dotnet test DutySetter.sln -c Release --no-build --no-restore -m:1 --logger 'trx;LogFilePrefix=recheck-final' --results-directory artifacts/qa-pdf-recheck/final
python tests/tools/verify_architecture.py
python tests/tools/verify_stable_hash_processes.py
python tests/tools/verify_engine_processes.py
python tests/tools/verify_banned_api.py
dotnet publish src/DutySetter.App -c Release --no-build --no-restore -o artifacts/qa-pdf-recheck/publish
Start-Process artifacts/qa-pdf-recheck/publish/DutySetter.App.exe -ArgumentList '--self-test --output artifacts/qa-pdf-recheck/packaged' -WindowStyle Hidden -Wait
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/qa-pdf-recheck/packaged
dotnet run --project tests/DutySetter.PackageVerifier -c Release --no-build -- artifacts/step6/qa-t52-extended
python tests/tools/verify_pdf_redesign.py artifacts/pdf-redesign artifacts/qa-pdf-recheck/packaged
python tests/tools/verify_xlsx.py artifacts/qa-pdf-recheck/packaged artifacts/qa-pdf-recheck/publish
python tests/tools/verify_xlsx.py artifacts/qa-pdf-recheck/packaged artifacts/qa-pdf-recheck/publish --allow-host-modules
python tests/tools/verify_xlsx.py artifacts/step6/qa-t52-extended artifacts/qa-pdf-recheck/publish
```
