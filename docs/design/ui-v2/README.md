# 근무표 UI v2 시안

**[설정이 바뀐 근무표](Roster.html)** 에서 시작한다. [변경 전후 비교](before-after/Roster.png)와 [지난달 미확정 비교](before-after/RosterWarning.png)에서 툴바, 배지, 알림, 다음 차례와 근무 횟수의 변화를 확인할 수 있다.

- [디자인 시스템](design-system.md)에는 WPF 글꼴, 치수, 색상, 표면, Segoe Fluent Icons 코드가 있다.
- [컴포넌트 명세](components.md)에는 상태별 문구와 명령, 키보드 조작, 작은 창과 데이터가 많은 경우의 대응이 있다.
- [공유 스타일](ui.css)은 HTML 시안 전용이다. HTML과 같은 폴더에 둔다. Windows에서 브라우저 배율 100%, 콘텐츠 영역 1280 × 820으로 본다. 외부 다운로드나 서버가 필요 없다.

## 화면 목록

| 화면 | HTML | 비교 PNG | 살펴볼 부분 |
|---|---|---|---|
| 명단 | [Workers](Workers.html) | [비교](before-after/Workers.png) | 순서 손잡이, 날짜 선택, 같이 근무, 행 삭제 |
| 휴일 관리 | [Holidays](Holidays.html) | [비교](before-after/Holidays.png) | 연도 이동, 날짜 추가, 휴일 적용과 출처 |
| 근무 설정 | [Shifts](Shifts.html) | [비교](before-after/Shifts.png) | 묶기, 교대 토글, 시간·인원, 기본 규칙 |
| 근무표 | [Roster](Roster.html) | [비교](before-after/Roster.png) | 미확정, 변경된 설정, 3교대, 미배정 |
| 빈 상태 | [RosterEmpty](RosterEmpty.html) | [비교](before-after/RosterEmpty.png) | 첫 배정 안내와 만들기 |
| 인쇄 미리보기 | [PrintPreview](PrintPreview.html) | [비교](before-after/PrintPreview.png) | A4 가로 달력형, 출력 옵션, 배율 |
| 지난달 미확정 | [RosterWarning](RosterWarning.html) | [비교](before-after/RosterWarning.png) | 경고와 평일·토요일·휴일 당직의 다음 차례 |
| 목록 | [RosterList](RosterList.html) | [비교](before-after/RosterList.png) | 표 머리 고정, 교대별 배정 열 |
| 시작 기준 | [InitialPositions](InitialPositions.html) | [비교](before-after/InitialPositions.png) | 첫 근무자 선택 모달 |
| 다시 만들기 | [Regenerate](Regenerate.html) | — | 수동 배정 교체 전 확인 |
| 확정 | [RosterConfirmed](RosterConfirmed.html) | — | 확정 해제, 읽기 전용 안내, 성공 토스트 |

정적 시안이다. 메뉴, 기본 근무표의 목록·달력 전환, 다음 달 → 빈 상태 → 시작 기준, 인쇄 미리보기, 다시 만들기 확인과 취소는 HTML 링크로 연결했다. 편집·저장·배정·파일 출력은 실행하지 않는다. 동작과 예외는 컴포넌트 명세를 따른다.

## 예시 데이터와 비교 기준

- 가상의 8명을 사용한다. 각 화면은 서로 다른 설정 시점을 예시한다. 명단과 근무 설정은 편집 중인 예이며, 12월 달력과 목록, 인쇄물은 변경 전 통합 3교대 기준이다. 31일 × 3자리 중 12월 18일 저녁 1자리가 비어 있다. 8명 합계는 92회다. 확정 예시는 그 자리를 채운 93회다. 지난달 미확정 예시는 하루 한 명 당직으로 총 31회다.
- 승인된 `develop/docs/design/simple/`의 메뉴 4개와 좌측 탐색, 월별 표와 오른쪽 통계를 유지했다. 현행 WPF의 근무일 묶기, 하루 교대 제한, 저장·복구·출력 선택도 반영했다. 좌측 폭을 220에서 196으로 조정하고 메뉴 번호는 아이콘으로 바꿨다.
- 비교 PNG는 왼쪽에 기존 화면, 오른쪽에 HTML 렌더링을 둔다. 원본은 `WPF/artifacts/simple-ui/design-match/`의 Workers, Holidays, Shifts, QaSettingsBanner, MissingPreviousMonth, SaturdayList, InitialPositionsModal 캡처다. 사례별 인원과 배정값은 다를 수 있다.
- **빈 상태**의 단독 캡처가 없어 왼쪽을 SimpleRosterPage의 기존 문구와 캡처 배치로 재구성했다. **인쇄 미리보기**의 왼쪽은 `WPF/artifacts/simple-ui/qa6-release-selftest/wpf-preview.png`에 있는 출력물이다. 미리보기 창 전체의 원본 캡처는 없다. 두 예외는 이미지에도 표시했다.
- 검토 범위는 브라우저의 정적 배치와 표본 데이터다. WPF에서 실제 폰트 렌더링, DPI별 크기, 키보드 접근성, 생성·확정·출력 동작은 구현 단계에서 확인한다.
