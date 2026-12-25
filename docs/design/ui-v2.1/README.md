# 근무표 UI v2.1 · 면 중심 디자인

[명단 열기](Workers.html)　·　[명단 전후 비교](before-after/Workers.png)　·　[토큰 변경표](design-system.md)　·　[WPF 적용 가이드](wpf-guide.md)

하얀 명단 카드에 가로선을 긋지 않고, 같은 열의 입력 면을 나란히 맞췄다. 기본 상태에서는 메뉴 왼쪽 막대와 선택한 값만 강조한다. 마우스가 닿는 행, 편집 중인 입력란, 키보드로 탐색 중인 버튼은 각각 다른 방식으로 표시한다.

## 애플 원칙 → 우리 앱 적용

아래의 원칙은 공개 저장소 [Apple Design](https://github.com/emilkowalski/skills/blob/main/skills/apple-design/SKILL.md)의 재질·타이포·접근성·계층 및 조작 원칙을 요약한 것이다. 색상 코드와 DIP, WPF 구현 방식은 이 앱을 위해 정한 값이다.

| 항목 | 원칙 | 근무표 적용 |
|---|---|---|
| 색 | 배경 조건이 달라져도 값과 상태를 구별할 수 있어야 한다. | 저채도 회청색 바탕, 흰 카드, 더 짙은 머리글과 파란 선택 면을 쓴다. 강조색은 기존 #2447B8을 유지한다. 오늘에는 글자, 선택일에는 체크를 더한다. |
| 간격 | 관련된 항목을 가깝게 놓고 조작 대상과 결과를 같은 위치에서 찾게 한다. | 4 DIP 단위로 날짜 사이 4, 아이콘과 글자 8, 카드 사이 16, 안쪽 20, 섹션 사이 24를 둔다. 명단은 행 사이 4를 비우고 시선이 열을 따라가게 한다. |
| 타이포 | 글자 크기에 따라 자간과 줄 높이를 달리하고 운영체제에 익숙한 글꼴을 쓴다. | 맑은 고딕을 유지한다. 제목은 26/36 Bold와 −0.02em, 본문은 14/22와 기본 자간이다. 연월·시간·근무 횟수는 고정폭 숫자를 쓴다. 설명만 65ch 이내로 제한한다. |
| 재질 | 구조를 잡는 넓은 영역과 조작 중인 앞쪽 영역의 깊이를 다르게 표현한다. 반투명 면을 겹치지 않는다. | 사이드바는 밝은 반투명 면, 모달은 배경만 약하게 흐리고 패널은 흰색으로 둔다. 표·입력·달력에는 블러를 쓰지 않는다. WPF의 기본 대체 면은 불투명하다. |
| 계층 | 항상 보여 줄 내용과 선택할 때 필요한 정보를 나눈다. | 기본 카드의 그림자는 한 단계만 사용한다. 회색 입력 면과 파란 선택 면은 평평하게 둔다. 관계 편집과 날짜 선택만 현재 작업 위에 띄운다. |
| 직접 조작 | 입력을 받자마자 피드백을 주고, 진행 중인 동작을 바꿀 수 있게 한다. | 누른 버튼은 97%로 줄어든다. 드래그 중에는 원본과 대상에 ‘이동 중’, ‘앞에 놓기’를 표시한다. 포인터 추적과 키보드 순서 이동은 지연하지 않는다. |
| 접근성 | 움직임, 투명도, 대비 선호를 따로 존중한다. | 모션 감소 시 확대·축소를 제거한다. 투명도 감소 시 불투명 면으로 바꾼다. 고대비에서는 시스템 색과 테두리를 복구하고 선택과 포커스를 구분한다. |

[UI Cheatsheet](https://github.com/emilkowalski/skills/blob/main/ui-cheatsheet.md)의 자간·숫자·본문 폭·누름 피드백과 [Emil Design Engineering](https://github.com/emilkowalski/skills/blob/main/skills/emil-design-eng/SKILL.md), [Animate](https://github.com/emilkowalski/skills/blob/main/skills/animate/SKILL.md)의 사용 빈도·기준점·시간 원칙을 함께 검토했다. 두 모션 문서의 모달 허용 범위는 200~500ms다. 이 앱은 요청 범위인 200~300ms 안에서 열기 240ms, 닫기 200ms를 선택했다. 카드 외곽선 제거와 그림자 한 단계는 이번 제품 방향이다. 원본 코드와 에셋은 사용하지 않았다.

## 화면과 비교 이미지

| 화면 | 1280 × 820 HTML | 현재 WPF와 비교 | 확인할 부분 |
|---|---|---|---|
| 명단 | [Workers](Workers.html) | [PNG](before-after/Workers.png) | 행 위에 마우스 올리기, 입사일 포커스와 날짜 버튼, 첫 행의 ‘같이’ 칩 |
| 근무표 | [Roster](Roster.html) | [PNG](before-after/Roster.png) | 12월 21일 오늘, 23일 선택, 25일 성탄절. 다른 날짜를 눌러 선택 이동 |
| 근무 설정 | [Shifts](Shifts.html) | [PNG](before-after/Shifts.png) | 규칙 옆 도움말, 배정 방식 드롭다운과 교대 선택 면 |
| 휴일 관리 | [Holidays](Holidays.html) | [PNG](before-after/Holidays.png) | 머리글과 목록, 직접 추가 배지, 체크박스 |
| 근무 방식 모달 | [Modal](Modal.html) | [PNG](before-after/Modal.png) | 함께 근무할 상대와 기간. 명단의 첫 번째 칩에서 열면 진입·퇴장 확인 가능 |
| 순서 변경 예시 | [WorkersDrag](WorkersDrag.html) | [PNG](before-after/WorkersDrag.png) | 드래그 도중 두 행의 구분과 삽입 방향을 보여 주는 정지 화면 |

[고대비 명단 미리보기](Workers-contrast.png)는 브라우저에서 시스템 강제 색상을 모의한 결과다. 실제 Windows 테마가 지정한 색은 달라질 수 있다.

### 열어 보는 방법과 범위

같은 폴더에 [tonal.css](tonal.css)와 [preview.js](preview.js)를 둔 채 Windows의 Edge 또는 Chrome에서 HTML을 직접 연다. 별도 서버와 외부 다운로드는 필요 없다. 100% 배율에서 확인한다. Tab으로 이동하고 Esc로 가장 위의 팝업부터 닫는다.

시안은 입력·포커스·선택·팝업의 시각적 반응을 보여 준다. 실제 저장, 삭제, 재배정, 출력, 영구 순서 변경은 수행하지 않는다. 날짜 팝오버는 예시 월 안에서 고를 수 있다. 달력은 확정 상태의 날짜 선택 예시이며 배정 편집은 잠겨 있다.

전후 비교의 왼쪽은 WPF 작업 트리의 `artifacts/qa6-validation/artifacts/` 아래 실제 캡처다. 기본 4개는 `ui-v2-match/app/`의 Workers, RosterConfirmed, Shifts, Holidays를 사용했다. 모달과 순서 이동은 `simple-ui/design-match/`의 RelationModal, WorkersDrag를 사용했다. 두 경우 원본은 30명 사례로, 오른쪽은 명단과 같은 8명 가상 데이터를 사용한다. 비교 이미지는 양쪽을 원래 크기로 배치했다.

HTML에서 여섯 화면의 크기, 달력 31일과 93회 집계, 마우스·키보드 진입, 팝업과 Esc, 모션 감소 및 고대비 예시를 확인했다. 네이티브 WPF 검증 항목은 [적용 가이드](wpf-guide.md)에 남겼다.
