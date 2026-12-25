# UI v2 → v2.1 토큰 변경표

비교 기준은 [기존 v2 명세](../ui-v2/design-system.md)와 WPF의 `Styles/UiV2Tokens.xaml`이다. WPF 자원명은 대소문자를 유지했다. **신규**는 구현할 때 추가할 제안 키다. 치수 단위는 DIP다.

## 1. 면과 글자

| 용도 / 키 | v2 | v2.1 | 쓰는 곳 |
|---|---|---|---|
| AppBackground | #F5F7FB | **#EBEFF6** | 전체 작업 영역 |
| Surface | #FFFFFF | **#FFFFFF** | 카드·모달·메뉴 본문 |
| NavigationBackground | #FFFFFF | #F7FAFF | 사이드바 불투명 대체색 |
| NavigationMaterial · 신규 | 없음 | #D1FAFCFF | WPF ARGB. HTML은 #FAFCFF 82%와 배경 블러 18. 단색 배경에서는 위 대체색 사용 |
| TableHeader | #F8F9FC | **#E1E8F2** | 표 머리·요일 머리. 아래 선 0 |
| SummarySurface · 신규 | 흰색과 구분선 | #F0F4F9 | 설정 합계·통계 범례 |
| TableFooter · 신규 | 흰색과 구분선 | #F4F7FB | 명단 총원·휴일 안내 |
| FieldSurface · 신규 | 흰색과 BorderInput | **#EAF0F6** | 날짜·시간·이름 입력, 드롭다운 |
| FieldHover / FieldFocused · 신규 | 별도 면 없음 | #DFE7F2 / #F4F7FF | 포커스일 때만 FocusBorder 2 밑줄 |
| SecondarySurface · 신규 | 흰색과 BorderInput | **#DBE4F2** | 보조 버튼·월 이동 |
| ControlHover / ControlPressed | #F8FAFF / #E9EEF6 | #CCD9EC / #BACDE7 | 보조 버튼만. 고스트·선택·주 버튼은 고유 상태 우선 |
| SegmentBackground | #E9EEF6 | #DBE3EF | 트랙, 선택 조각은 흰색과 굵은 파랑 |
| NavigationSelected | #EAF0FF와 InfoBorder | **#DCE8FF** | 3 × 20 막대와 Bold. 모달 선택 옵션에도 사용 |
| RowHover · 신규 | 별도 면 없음 | #F0F4FB | 현재 포인터가 있는 행 |
| RowSelected / RowDragging · 신규 | 별도 면 없음 / 삽입선 | **#D2E2FF / #B9D1FF** | 선택·드롭 대상 / 이동 원본. 상태 문구 동반 |
| SelectionBackground | #EDF2FF | #DFEAFF | 같이 근무·직접 추가 칩. 행과 별개 |
| DraftBackground / DraftText | #EFF2F7 / #4B5970 | #E8EDF4 / #46566D | 단독 근무·공휴일 칩 |
| CheckOffSurface · 신규 | 흰색과 외곽선 | #CAD5E6 | 미선택 체크·라디오. 선택 시 Accent와 흰 기호 |
| TextPrimary / TextControl | #182235 / #344259 | 유지 | 입력값과 본문 / 기본 컨트롤 |
| TextSecondary | #58677E | #53627A | 상단 설명·통계·도움말 |
| Placeholder | #66758C | #6C7B91 | 별도 라벨이 있는 빈칸의 보조 예시만. 필수 정보나 오류 설명에 쓰지 않는다 |
| EmptyDateText · 신규 | Placeholder 공유 | #606E81 | ‘계속 근무’는 빈 퇴사일의 의미를 알려 주므로 더 높은 대비 유지 |
| Accent / FocusBorder | #2447B8 | 유지 | 주 버튼, 선택 기호와 포커스 |
| Overlay | #A6101B32 | #52132136 | 모달 뒤의 어두운 면 32%. 배경만 5 블러. 블러 미사용 시 #80132136 |

### 달력

| 자원 | v2 | v2.1 | 색 외 구분 |
|---|---|---|---|
| DaySurfaceDefault · 신규 | 흰 바탕, 위·오른쪽 선 | #F2F5FA | 칸 사이 4, 모서리 8. 전후 월 빈칸은 흰 바탕 유지 |
| SaturdaySurface / SaturdayText | #F5F8FF / #2552B4 | #E2ECFF / #214FA9 | 토요일 열과 요일 |
| SundaySurface / SundayText | #FFF7F7 / #BA3945 | #FFE8E9 / #AA303D | 일요일 열·휴일명 |
| TodaySurface / TodayMark · 신규 | 없음 | #D5F2EB / #087260 | 흰 숫자의 진초록 날짜표와 ‘오늘’ |
| CalendarSelected · 신규 | 없음 | #C6DAFF | 오른쪽 위 16 × 16 파란 체크 |
| CalendarHover · 신규 | 없음 | #DCE5F5 | 선택 면이 우선. 날짜·공휴일명은 보존 |

교대 약자와 의미색은 v2를 유지한다. 선택일과 오늘이 같으면 파란 면 위에 초록 날짜표와 체크를 함께 남긴다. 오늘이 휴일이면 휴일명을 유지하고 폭이 좁을 때 ‘오늘’을 접근성 이름에 포함한다. 달력의 강한 선택색을 행 선택이나 일반 칩에 재사용하지 않는다.

## 2. 선, 재질, 반경과 간격

| 항목 | v2 | v2.1 |
|---|---|---|
| 기본 외곽선 | 카드·컨트롤 1, 행과 달력 1 | 모두 0. 표 머리도 색으로 충분하다. 저대비 예외 시 머리 아래만 #DFE5EF 1 허용 |
| BorderDefault / BorderInput / ControlHoverBorder | #DFE5EF / #C6CFDD / #8C9BB2 | 키와 색은 보존. 기본 템플릿에서 두께를 0으로 설정. 고대비용 시스템 선과 분리 |
| CardShadow · 신규 | 기본 선 | #172C4B, 불투명도 0.06, 아래 3, BlurRadius 12. 카드마다 한 번 |
| SegmentShadow | 아래 1, 블러 3 | 비활성. 흰 조각과 진한 트랙으로 구분 |
| PopupShadow · 신규 | 외곽선 위주 | #192946, 0.15, 아래 6, 블러 24. 메뉴나 팝오버 뒤에 한 번 |
| ModalShadow | 아래 12, 블러 36, 0.16 | 유지. 큰 대화상자 전용. 카드 그림자와 중첩 금지 |
| CardRadius / ModalRadius | 12 / 16 | 16 / 20 |
| FieldRadius / SegmentRadius | 8 / 5 | 10 / 7. 분할 트랙 10, 내부 여백 4 |
| ActionRadius / NavRadius · 신규 | 8 / 8 | 18 / 12. 버튼 높이 36, 아이콘 버튼 36 × 36 |
| 명단 / 휴일 행 | 66 / 52에 하단선 | 62 + 4 / 48 + 4. 좌우 8 안쪽에 반경 10 상태 면. 헤더 44 |
| 레이아웃 | 메뉴 196, 통계 240, 본문 좌우 32 | 유지. 4·8·12·16·20·24·32 간격 유지 |

## 3. 타이포와 대비 확인

- 맑은 고딕 400·700과 v2 글자 크기를 유지한다. 큰 제목 26/36, 섹션 18/26, 모달 20/28에 −0.02em을 적용한다. 26px에서 자간 보정은 −0.52px다. 본문 14/22, 보조 13/20, 캡션 12/16은 기본 자간이다.
- 본문 설명은 최대 65ch와 560px 중 작은 값이다. 표·이름·숫자 열은 이 제한에서 제외한다. 날짜와 횟수는 tabular 숫자와 고정 폭 열을 함께 사용한다.
- sRGB 선형화 후의 상대 휘도는 흰 카드 1.000, 앱 바탕 0.860, 머리글 0.801, 선택 행 0.753, 이동 행 0.631이다. 입력 면 0.865는 흰 카드 위에만 둔다. 행을 가리키거나 선택하면 그 안의 입력 면은 흰색으로 바꾼다.
- 대표 글자 대비는 흰색/주 버튼 7.87:1, 선택 메뉴 6.38:1, 보조 설명/앱 바탕 5.36:1, 입력값/입력 면 13.87:1, ‘계속 근무’/입력 면 4.52:1이다. 연한 빈칸 예시는 3.75:1이므로 일반 본문으로 사용하지 않는다. 높은 대비가 필요하면 모든 힌트를 WindowText로 올린다.
- 밝은 면 사이의 차이만으로 상태를 전달하지 않는다. 선택 막대, 굵기, 체크, ‘오늘’, 이동 방향 문구를 함께 쓴다. 고대비에서는 전경·배경과 테두리를 시스템 색으로 교체한다. [고대비 예시](Workers-contrast.png)
