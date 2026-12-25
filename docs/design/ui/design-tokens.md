# duty-setter WPF 디자인 토큰

2026-11-09 · 디자인 제안 · 앱 코드 변경 없음

대상은 담당자 1명이 사용하는 Windows WPF 앱이다. 기본 창은 **1280×800 논리 픽셀(DIP)** 이상으로 잡는다. HTML의 CSS px를 WPF DIP에 대응시키며, 화면 배율 125%에서는 물리 픽셀이 아니라 사용 가능한 논리 크기를 기준으로 확인한다. 작은 작업 영역은 본문 세로 스크롤로 수용한다.

## 색상

| WPF 리소스 이름 | 값 | 용도 |
|---|---|---|
| AppBackground | #F4F5F7 | 앱 바깥 배경 |
| Surface | #FFFFFF | 작업 영역·대화상자·입력 |
| NavigationBackground | #F0F2F5 | 왼쪽 메뉴 |
| TextPrimary | #20262E | 기본 글자 |
| TextSecondary | #596574 | 설명·보조 정보 |
| BorderDefault | #D7DDE3 | 표·구역 구분 |
| BorderInput | #AEB8C3 | 입력 윤곽 |
| SurfaceSubtle | #EDF1F5 | 보조 버튼·배지 |
| Accent | #245CA8 | 주요 버튼·현재 메뉴 |
| AccentHover | #194780 | 주요 버튼에 포인터 올림 |
| SelectionBackground | #E9F0FA | 선택 상태 |
| NavigationSelected | #DFE9F7 | 현재 메뉴 배경 |
| FocusRing | #146DD1 | 키보드 초점 |
| WarningText | #855000 | 주의 문구·아이콘 |
| WarningBackground | #FFF5E3 | 경고 영역 |
| ErrorText | #A52A32 | 오류·입력 오류 |
| ErrorBackground | #FFF0F1 | 오류 영역 |
| SuccessText | #246346 | 확인 완료 |
| SuccessBackground | #EAF5EE | 완료 영역 |
| SaturdayBackground | #EDF3FA | 토요일 근무 칸 |
| DayOffBackground | #F5F6F8 | 근무 없는 날짜 |
| DisabledText | #687480 | 비활성 글자 |
| DisabledBackground | #EEF0F2 | 비활성 컨트롤 |

색에는 항상 텍스트·모양을 함께 쓴다. 경고는 `⚠ 확인할 항목 1건`과 왼쪽 강조선, 오류는 `!`와 원인·해결 버튼, 완료는 `✓ 확정됨`, 수동 수정은 `수정`, 휴일은 `근무 없음`으로 표시한다. WPF에서는 글꼴에 따라 바뀌는 유니코드 아이콘 대신 16 DIP PathGeometry와 동일한 접근성 이름을 쓴다. 고대비 모드에서는 SystemColors와 텍스트 표기를 우선한다.

## 글꼴과 크기

`FontFamily="Malgun Gothic"`를 기본으로 한다. HTML도 설치된 맑은 고딕을 사용하며 외부 글꼴은 없다.

| 역할 | FontSize (DIP) | FontWeight | 줄 높이 |
|---|---:|---|---:|
| 화면 제목 | 24 | Bold | 34 |
| 첫 안내 핵심 문장 | 22 | Bold | 32 |
| 구역 제목 | 18 | Bold | 28 |
| 작은 구역 제목 | 15 | Bold | 23 |
| 본문·입력·버튼·담당자 | 14 | Normal / 담당자 Bold | 22 |
| 설명·배지·날짜·표 머리글 | 12 | Normal | 19 |
| 밀집된 출력 미리보기 표 | 11 | Normal | 17 |

11 DIP는 31일 출력 미리보기처럼 밀집된 읽기 영역에만 사용한다. 편집 컨트롤은 14 DIP를 유지한다. 출력의 실제 pt 크기와 화면 DIP는 별도이며, 최종 인쇄 글꼴 크기는 계획 §6을 따른다. 날짜·숫자 열은 정렬을 고정하고, 중요한 이름을 말줄임만으로 숨기지 않는다.

## 간격과 화면 구조

| 토큰 | DIP | 적용 |
|---|---:|---|
| SpaceXS | 4 | 배지 내부·아이콘 보조 |
| SpaceS | 8 | 버튼 사이·필드 설명 |
| SpaceM | 12 | 작은 행·레이블 묶음 |
| SpaceL | 16 | 설명 영역·입력 묶음 |
| SpaceXL | 24 | 구역 사이·분할 여백 |
| SpaceXXL | 32 | 본문 좌우 여백 |
| NavigationWidth | 176 | 왼쪽 메뉴 |
| CalendarInspectorWidth | 276 | 날짜 수정 영역 |
| ControlMinHeight | 36 | 버튼·TextBox·ComboBox |
| NavigationItemHeight | 42 | 왼쪽 메뉴 항목 |
| CornerSmall | 4 | 입력·배지 |
| CornerControl | 5 | 버튼·패널 |
| DialogCorner | 7 | 대화상자 |
| BorderThin | 1 | 표·입력·구역 |
| FocusThickness | 2 | 키보드 초점 |

WPF 루트는 제목 표시줄 아래 `Grid`의 176 DIP 메뉴 열과 `*` 본문 열로 구성한다. 제목 표시줄은 Windows 기본 크롬을 사용하고, HTML의 창 버튼 그림은 배치 설명용이다. 본문은 화면 단위 ScrollViewer를 사용한다. 표·목록 안에 불필요한 중첩 스크롤을 만들지 않는다. 달력은 7개의 같은 너비 열이며 2026년 12월은 5주다. 칸 높이는 기본 82 DIP, 넓은 화면은 96 DIP. 달력 오른쪽 수정 영역은 폭을 유지하고 달력 열이 늘어난다.

UI의 38 DIP 하단 `디자인 시안` 도구막대는 **검토용**이다. 제품 WPF 화면에는 넣지 않는다. ‘예시 데이터’, ‘정책 미정’ 설명 중 시안 한계에 관한 문구도 제품 구현 시 제거한다. 정책을 사용자가 결정해야 하는 도움말은 실제 기능이 확정된 뒤 문구를 다시 쓴다.

## 컨트롤 상태

| 컨트롤 | 기본 | 포인터 올림 / 눌림 | 키보드 초점 | 비활성 / 오류 |
|---|---|---|---|---|
| 주요 버튼 | Accent 배경·흰 글자 | #194780 / 더 짙은 강조색 | 바깥 2 DIP FocusRing | DisabledBackground·DisabledText, 이유를 인접 설명 |
| 보조 버튼 | 흰 배경·BorderDefault | #EDF1F5 / #DFE5EC | 동일 | 같은 비활성 색상 |
| 텍스트 입력 | 흰 배경·BorderInput | 테두리 유지 | 2 DIP FocusRing | ErrorText 테두리 + 아래 오류 문구 |
| 선택 목록 | 입력과 동일 | 펼침·선택 항목 구분 | 동일, 방향키 선택 | 선택값과 이유를 읽을 수 있게 유지 |
| 체크박스 | 빈 사각형 | 윤곽 강화 | 사각형 밖 초점 | 체크 모양과 텍스트로 상태 구분 |
| 메뉴 | 투명 배경 | 은은한 회색 | 초점 윤곽 | 현재 항목은 왼쪽 3 DIP 선 + 굵은 글자 |
| 달력 칸 | 날짜·담당자·근무 이름 | 행위 가능한 칸 배경 강조 | 2 DIP 윤곽 | 휴일은 비활성 + ‘근무 없음’ |
| 선택 날짜 | 은은한 파랑·안쪽 2 DIP 윤곽 | 선택 유지 | 초점과 선택을 별도 유지 | 경고이면 `⚠ 주의`를 함께 유지 |
| 펼침 영역 | `›`와 제목 | 제목 행 강조 | 제목 전체 초점 | 펼침은 `⌄` 방향과 상태 이름 제공 |

WPF `Style.Triggers` / `VisualStateManager`에 `Normal`, `MouseOver`, `Pressed`, `Disabled`, `Focused`, `ValidationError`를 대응시킨다. 입력 오류는 `Validation.ErrorTemplate`에 인라인 문구를 배치하고 ToolTip만으로 전달하지 않는다. 버튼에 ‘주요 동작’을 화면마다 하나만 둔다.

## 화면과 상태

| 화면 | 기본 동작 | 예외·보완 흐름 |
|---|---|---|
| 첫 실행 | 시작 → 명단 → 근무 종류 → 근무하는 날 → 두 순번 확인 | 빈 이름은 입력 바로 아래 오류, 첫 사람 기본 다음 차례 |
| 명단·순번 | 이름 편집, ↑↓ 순서 이동, 다음 차례 선택 | 순서 변경 뒤에도 다음 **사람** 유지, 빈 명단은 추가 버튼 중심 |
| 만들기 | 달 선택 → 이번 달 22+4일·휴일 확인 → 만들기 | 원인 날짜·가능 인원 설명, 설정 확인 또는 미완성 초안 수정 |
| 달력 수정 | 날짜 선택 → 오른쪽 담당자 변경 → 적용 | 경고 배지 → 해당 날짜 → 이유 확인 → 변경 → 재검사·경고 해소 |
| 확정 | 확인 대화상자 한 번 → 확정됨 | 경고가 있으면 구체 날짜·규칙을 읽고도 확정 가능 |
| 출력 | 제목 입력, 달력 / 사람×날짜 전환 | 초안 표시 유지, 확정 해제 확인, 실제 저장·인쇄는 제품에서 연결 |
| 설정 | 기본 방식·근무일·근무 종류 | 휴가·규칙, 공휴일 탭; 고급 항목은 기본 접힘 |

대화상자는 480 DIP, 내용이 길면 대화상자 본문만 세로 스크롤한다. 초기 초점은 취소/계속 검토처럼 안전한 버튼 또는 새 이름 입력으로 정한다. Tab/Shift+Tab은 대화상자 안에 머물고 Esc는 취소한다. 닫은 뒤 호출 컨트롤로 초점을 복원한다. WPF 키보드 달력은 방향키로 날짜 이동, Enter로 수정 영역 열기, Alt 단축키와 읽기 순서를 구현 시 추가한다. HTML에서는 버튼의 기본 Tab 접근과 모달 초점 제한·Esc를 제공하며 완전한 WPF 키보드 계약을 구현했다고 주장하지 않는다.

달력의 규칙 경고는 위쪽 요약과 날짜 칸·오른쪽 설명에 같은 항목으로 표시한다. 시안의 경고는 ‘휴가 규칙을 가급적 지키기’로 켠 별도 상태이며, 기본 경로의 휴가 규칙은 꺼짐이다. 12월 2일 이서연을 박지훈으로 변경하면 경고가 사라지는 예를 제공한다. 이 변경은 이후 순번을 자동으로 밀지 않는다. 다음 달 연결은 확정본을 읽어 확인하는 계획을 따른다.

## 범위·근거와 결정할 점

근거: `develop/docs/plans/duty-setter-plan.md` §3, §4 Step 4–6, §5.1–5.7, §6; `develop/docs/specs/deep-interview-duty-setter.md` AC 1–20; `Design/docs/design/04-user-flow.html`. 이 산출물은 UI 제안이며 기존 WPF 코드가 구현한 화면이라는 뜻이 아니다. 읽은 문서 revision은 검증 보고서의 source-revisions를 참고한다.

이름 5개는 가상 예시다. 시작 차례는 평일 첫 사람·토요일 네 번째 사람이며 계획 F-OWN에 대응한다. 일요일·성탄절에는 배정이 없다. 순번 생성 26칸은 시안에서 동작하나 실제 앱의 생성 엔진은 연결하지 않았다. 입력·설정 중 다수는 모양을 보는 용도이며 전체 설정 저장, 패턴·공정성 계산, PDF/XLSX 생성·인쇄는 하지 않는다. ‘내 PC 저장’ 제품 문맥과 별개로 HTML 시안은 새로 열면 초기화된다.

사용자 검토가 필요한 항목:

1. **화면 가독성**: 본문 14 DIP·좌측 메뉴·우측 수정 영역이 편한지, 더 큰 글자가 필요한지.
2. **날짜 예외**: 휴무·담당자 지정·필요 인원 중 어떤 예외가 필요한지와 공휴일/개인 불가일보다 우선할지.
3. **입퇴사 기간**: 입사일·퇴사일 당일의 배정 포함 여부와 월중 근무 횟수 계산 방식.
4. **같이/분리 근무**: 같은 날짜인지 같은 근무 종류인지, 반드시 지킬지 경고만 할지. 기본 하루 1명에서 함께 근무의 용도.
5. **휴가 차례**: 현재 계획대로 건너뛰어 차례 소진할지, 차례를 보관했다 복귀 후 맡기는 추가 정책이 필요한지. 다음 달 횟수 보정과 별도 결정.

2–5의 새 정책은 구현 확정 없이 펼침 입력 배치만 제안했다. 기본 순번 경로는 해당 결정 없이 검토할 수 있다.

## ??? PNG ??

1280?800 ???? ?? ?? ??? 1600?1000??. ?? ??? ?? ??? [verification.json](verification.json)? ??.

| ????? | PNG |
|---|---|
| ? ?? ?? | [01-first-run.png](screens/01-first-run.png) |
| ??? ?? | [02-first-run-names.png](screens/02-first-run-names.png) |
| ?? ?? | [02b-first-run-shifts.png](screens/02b-first-run-shifts.png) |
| ???? ? | [03-first-run-days.png](screens/03-first-run-days.png) |
| ? ?? ?? | [04-first-run-queue.png](screens/04-first-run-queue.png) |
| ??? ?? | [06-generation.png](screens/06-generation.png) |
| ???? ?? | [05-roster-queues.png](screens/05-roster-queues.png) |
| ?? ?? | [07-calendar.png](screens/07-calendar.png) |
| ?? ?? | [08-calendar-warning.png](screens/08-calendar-warning.png) |
| ?? ?? | [09-calendar-resolved.png](screens/09-calendar-resolved.png) |
| ?? ?? ?? | [10-confirm-warning.png](screens/10-confirm-warning.png) |
| ??? ?? | [11-output-calendar.png](screens/11-output-calendar.png) |
| ????? ?? | [12-output-person-table.png](screens/12-output-person-table.png) |
| ?? ?? | [13-settings.png](screens/13-settings.png) |
| ?? ?? ?? | [14-advanced-settings.png](screens/14-advanced-settings.png) |
| ????? ?? | [15-rules.png](screens/15-rules.png) |
| ??? ?? | [16-holidays.png](screens/16-holidays.png) |
| ? ?? | [17-empty-roster.png](screens/17-empty-roster.png) |
| ?? ?? | [18-generation-error.png](screens/18-generation-error.png) |
| ?? ?? | [19-save-error.png](screens/19-save-error.png) |
| ?? ?? ?? | [20-name-validation.png](screens/20-name-validation.png) |
| ?? ?? ?? | [21-calendar-1600.png](screens/21-calendar-1600.png) |
| ? ?? | [22-empty-calendar.png](screens/22-empty-calendar.png) |
