# WPF 적용 가이드 · 근무 요일

[시안 목록](README.md) · [문구와 컴포넌트 상태](components.md)

현재 WPF 소스에서 확인한 연결 지점과 추가 제안이다. 경로는 별도 표기가 없으면 `src/DutySetter.App` 기준이다. 이 문서와 시안은 앱 코드를 변경하지 않는다.

## 1. 화면과 스타일 연결

기존 `Styles/UiV2Tokens.xaml`의 색과 `Styles/SimpleDesign.xaml`의 컨트롤을 우선 사용한다. 아래 첫 열의 키는 새로 제안하는 이름이다. 앱 전체 기본 스타일을 변경하지 않고 해당 화면에만 적용한다.

|제안 키|기존 리소스 또는 컨트롤|조정값|
|---|---|---|
|WeekdayChip|PillButton, UiChrome.Icon, GlyphChevronDown|MinHeight 32, Padding 12,0, 반경 16. 기본 FieldSurface, 제한 #E1EBFF와 #2047A6, 열림 Accent와 OnAccent. 고정일 때만 앞 아이콘을 보인다.|
|WeekdayFlyout|Popup, HelpPopupCard, PopupShadow|PlacementTarget은 칩, 폭 472, 모서리 20, 좌우 24. 포인터와 그림자까지 부모 영역에 여유를 둔다.|
|DayChoice|ToggleButton과 UniformGrid 7열|높이 36, 모서리 10, 간격 6. IsChecked에 Accent와 OnAccent, 미선택에 FieldSurface, 비활성에 DisabledText. 단일 선택용 SegmentButton의 선택 로직을 공유하지 않는다.|
|DayPreset|GhostButton|MinHeight 28, 글자 12, 연한 파란 면. 네 프리셋을 각각 한 번의 편집으로 반영한다.|
|SharedDaysNotice|SuccessBackground, SuccessText, WarningBackground, WarningText|반경 12, 상태에 따라 사람 아이콘 또는 GlyphWarning. 이름과 결과를 두 줄로 읽는다.|
|FixedWeekdayGroup|SummarySurface, ComboBox, DayChoice|내부 16, 반경 14. 선택기는 흰 면. 선택된 순번의 고정 요일을 독립적으로 표시한다.|
|StatutoryHolidaySwitch|CheckBox에 ToggleButton 계열 템플릿|44 × 26 트랙, 손잡이 20, 안쪽 3. 기본 False. 제목과 설명을 Content에 함께 넣고 전체 행을 클릭할 수 있게 한다.|
|HolidayBulkActions|기본 보조 Button, SecondarySurface|높이 36, 간격 8. 두 동작은 같은 위계다. 기존 저장 버튼만 PrimaryButton으로 둔다.|
|PreflightIssue|WarningBackground, WarningText, WarningDetail, GlyphWarning|안쪽 20,16, 행 간격 12. 텍스트 열은 별 크기, 오른쪽 버튼은 Auto. 아래로 늘어나는 영역에 배치한다.|
|AvailabilityLabel / FixedPin|TextBlock, UiGlyph|11/16 배지와 14 크기 핀. GlyphPin은 Segoe Fluent Icons U+E718로 추가한다. 배지가 없으면 간격도 없앤다.|
|RosterGridCell|Surface, RowHover, 별도 CalendarSelection|기본 흰색, 내부선 #DFE5EF, 오버 #F0F4FB, 선택 #DCE8FF. 오른쪽과 아래 선을 한쪽 셀에서만 그린다.|
|CountSplit / FirstEligibleHint|TextSecondary, Accent|고정·순번은 12/18, 선택기 아래 안내는 13/20. 숫자에 Typography.NumeralAlignment=Tabular를 사용한다.|

공통 테두리는 ChromeBorderThickness를 유지한다. 달력 안쪽 격자는 별도 리소스로 관리한다. Windows 고대비에서는 Shadow를 제거하고 WindowBrush, WindowTextBrush, HighlightBrush, HighlightTextBrush, GrayTextBrush의 시스템 리소스와 1 DIP 외곽선을 쓴다. 켜짐은 손잡이 위치, 선택은 토글 상태, 경고는 아이콘과 문장으로도 구분한다.

## 2. 명단과 팝오버

**Simple/SimpleWorkersPage.cs**

- `Row`에 근무 요일 버튼과 편집 상태를 연결한다. `Columns`, `CompactColumns`, 머리글, `SizeColumns`, `Add`, `SizeRow`를 함께 7열로 바꾼다. 근무 방식은 인덱스 4, 근무 요일은 5, 삭제는 6이다. 행 배경 surface와 드래그 표시 marker의 기존 ColumnSpan 6도 열 개수에 맞춘다.
- 1280에서 내용 폭은 1020이다. 양 끝 20, 열 사이 16을 제외한 열 너비는 순서부터 68 / 95 / 146 / 146 / 219 / 174 / 36이다. WPF에서 여백을 각 열 너비에 포함한다면 기존 Margin을 두 번 더하지 않는다. 좁은 창에서는 근무 방식과 요일을 먼저 축약하고 날짜 문자열과 삭제 버튼을 보전한다.
- 기존 `OpenRelation`과 같은 행을 기준으로 연다. 상대나 근무 방식이 바뀌면 `RefreshBadges`에서 양쪽 행을 다시 계산한다. 행 인덱스 대신 Worker.Id로 대상을 고정해 재정렬과 퇴사자 숨기기에 대응한다.
- 편집을 시작할 때 가능 요일과 순번별 고정 요일을 복사한다. 보기 중인 순번이 바뀌면 각 편집값을 보존한다. 적용 시에만 페이지의 draft를 바꾸고 Dirty 처리를 한 번 실행한다. 팝오버가 닫히면 편집값과 이벤트 구독을 정리한다.
- `PlacementMode.Custom`으로 칩 왼쪽, 공간이 부족하면 오른쪽을 시도한다. 실제 모니터 작업 영역과 DPI에 맞게 보정한다. 스크롤로 기준 행이 사라지면 닫는다. ComboBox의 하위 팝업 선택을 바깥 클릭으로 처리하지 않는다.

## 3. 데이터와 배정 연결

아래 항목은 규칙을 여러 화면에서 같은 뜻으로 쓰기 위한 구현 제안이다. 저장 형식과 타입명은 WPF·도메인 담당의 기존 구조에 맞춘다.

|값|저장과 해석|
|---|---|
|근무 가능 요일|사람 ID별 7개 요일 집합. 기존 파일에서 필드가 없으면 전체 허용이다. 월~일 UI 순서와 .NET DayOfWeek의 일요일 0을 명시적으로 변환한다.|
|고정 담당|사람 ID, 순번 ID, 필요한 경우 교대 ID, 요일 집합을 함께 저장한다. 표시명이나 콤보 인덱스로 영속화하지 않는다. 삭제되거나 병합된 순번은 재연결 검토 대상으로 표시한다.|
|공휴일 제외|전체 설정의 기본값 False. 연도별 날짜의 원본명, 출처, 휴일 적용 값과 분리한다.|
|생성된 배정|실제 근무자, 원본 순번, 날짜·교대·자리, 고정/순번 구분과 대체 사유를 결과에 남긴다. 과거 표의 핀과 횟수를 현재 명단에서 역산하지 않는다.|

1. **날짜 분류** — `DayResolver.ResolveMonth`에서 원래 요일과 유효한 근무 구분, 공휴일 표시명을 각각 전달한다. 공휴일 제외 시 공휴일 속성만 빼고 토요일, 일요일과 직접 만든 휴일을 보전한다. 개인 요일은 항상 날짜 자체의 DayOfWeek로 검사한다.
2. **가능한 배정 단위** — `Simple/SimpleDutyEligibility.cs`의 `Units`와 실제 생성 경로가 같은 요일 판정을 사용하도록 한다. 기간, 휴가, 교대 허용 조건과 함께 검사한다. 같이 근무하는 짝은 원래 구성원 모두 가능해야 한 자리로 센다. 불가능한 한 사람을 먼저 지워 남은 사람을 단독으로 배정하는 오류를 피한다.
3. **고정과 대체** — 유효한 순번의 해당 요일에 고정 담당을 확인한다. 고정 담당자가 휴가이면 해당 자리를 순번으로 배정한다. 핀은 실제 고정 배정에만 붙인다. 자리가 2개라면 두 명의 고정 담당 자체는 충돌이 아니다. 공동 근무 단위 중복을 제거한 뒤 필요 자리 수를 초과하는지 검사한다.
4. **다음 가능일에 먼저** — 불가능한 요일에 온 차례는 대기 상태로 남기고 그날 가능한 사람을 배정한다. 해당 순번의 다음 가능일에 대기자를 먼저 검토하고 실제 배정 후 대기를 해소한다. 기존 휴가 복귀 시 차례 보존 흐름을 재사용한다. `MonthlyQueueBasis.Resolve`에서 첫날 배정 가능한 후보를 찾아도 원래 대기자의 ID를 잃지 않도록 `QueueExpander`, `SequentialExpander`, `SimpleGenerationPolicy`와 함께 확인한다. 월말 이월, 여러 대기자, 고정 자리와의 경합은 기존 순번·자리 규칙에 맞춰 검사한다.
5. **생성 전 점검** — `Simple/SimpleRosterPage.cs`의 `Generate` 직전과 `Simple/RosterGuidance.cs`에서 현재 편집 기준으로 후보 수, 교집합, 고정 자리 초과, 다음 주 이월을 구한다. 제한 요일 인원수만으로 이월을 단정하지 않는다. 해당 주의 남은 순번 자리와 실제 이월 대상이 있을 때만 인원과 요일을 문구에 넣는다. 점검은 저장된 차례를 소모하지 않는다.

## 4. 설정, 근무표, 출력

|연결 위치|적용 방법|
|---|---|
|Simple/SimpleShiftsPage.cs|Render의 기본 규칙 아래에 스위치를 둔다. CaptureCards와 SwitchGrouping 전후에 값을 유지한다. 체크 시 휴일 카드의 범위를 갱신한다. 설명은 [지정 문구](components.md)를 그대로 사용한다.|
|Simple/SimpleHolidaysPage.cs|Render의 표 머리글 위에 버튼 두 개를 둔다. Move로 고른 연도와 HolidaySource.Statutory로 대상을 한정한다. 가상화된 화면 행을 순회하지 않고 해당 연도의 전체 데이터를 일괄 편집한다. HolidaySource.User는 그대로 둔다. Dirty와 Render는 한 번씩 실행한다.|
|SimpleSettingsMapper.Holiday|현재 휴일 체크는 !UserDeleted이고 호출에는 역값이 쓰인다. 전체 적용과 해제 방향을 확인한다. 기존 weekdayOverride 경로가 토·일요일까지 평일로 바꾸는지 확인하고 전체 옵션과 연도별 날짜 변경을 분리한다.|
|Simple/InitialPositionsDialog.cs|OpenAsync와 ContinueAsync가 공유하는 EditAsync에서 InitialNext_ 및 RecoveryNext_ 선택기 바로 아래에 설명을 둔다. SelectionChanged마다 MonthlyQueueBasis의 FirstEligible을 읽는다. 개인의 첫 근무 가능일과 순번 전체의 FirstAssignment를 혼동하지 않는다.|
|Simple/SimpleRosterPage.cs|UpdateContinuity와 다음 차례 카드가 같은 안내 생성기를 쓴다. SelectCalendarDate에서 기존 격자를 유지하고 선택과 오버만 면으로 표시한다. 이름 영역에서 배지·핀 폭을 먼저 빼고 이름을 맞춘다. 이름과 장식을 하나의 문자열로 합치지 않는다.|
|UpdateCounts / CreateCountRow|실제 개인 배정 기록에서 고정과 순번을 각각 합산한다. 같이 근무는 각 사람에게 1회씩, 휴가 대체는 실제 대체자의 순번 1회다. 합계 검산 후 최대 개인 합계를 기준으로 막대를 그린다. 0회일 때는 빈 막대를 사용한다.|
|src/DutySetter.Output/OutputModel.cs|날짜별 공휴일 표시명과 실제 배정 구분을 출력 모델에 전달한다. 12/25처럼 평일로 처리된 공휴일은 날짜 옆 작은 이름만 남긴다. PDF용 글꼴이 핀을 지원하지 않으면 직접 그린 벡터 핀이나 ‘고정’ 텍스트를 쓴다. 화면 선택 상태는 내보내지 않는다.|

## 5. 입력, 모션과 검수

기존 `Simple/TonalMotion.cs`를 사용한다. Storyboard를 별도로 구성할 경우에도 같은 대상에 애니메이션을 중복 적용하지 않는다. ScaleTransform은 RenderTransform에 두고 DoubleAnimation에는 CubicEase의 EaseOut을 쓴다.

|대상|시간과 기준점|
|---|---|
|칩과 작업 버튼|가운데 기준 누름 1 → 0.97, 110ms. 복귀 150ms|
|요일 팝오버|PopupDuration 170ms. 칩과 맞닿은 변의 화살촉에서 0.95 → 1, 불투명도 0 → 1|
|도움말과 교대 선택 목록|도움말 140ms, 선택 목록 180ms. 각각 호출 지점과 선택기 쪽 변 기준|
|차례 대화상자|상단 중앙 기준 진입 240ms, 퇴장 200ms. 오버레이와 카드가 함께 사라진다.|
|요일 토글, 키보드 이동, 반복 선택|즉시 반영. 움직임 감소 시 위치와 배율은 고정하고 필요한 경우 불투명도만 짧게 바꾼다.|

- Tab은 열린 편집기 안에서 이동하고 Space는 현재 요일을 토글한다. Esc는 열린 하위 목록부터 닫고 마지막에 원래 칩으로 초점을 돌린다. KeyboardInput과 IsKeyboardFocused가 함께 참일 때만 FocusBorder를 보인다.
- 자동화 ID 예시는 `WorkerDays_{workerId}`, `Available_{day}`, `Fixed_{trackId}_{day}`, `IgnoreStatutoryHolidays`다. AutomationProperties.Name에 대상자와 용도를 넣고 TogglePattern으로 선택 상태를 제공한다. 교집합과 첫 가능일 갱신은 LiveSetting.Polite로 알린다.
- 100%, 125%, 150%에서 첫 행·마지막 행 팝오버, 6요일 칩, 긴 이름, 다중 교대, 6주 달력, 화면 밖 포인터, 키보드 순서와 고대비를 확인한다. 화면 확대 시 고정 높이로 본문을 자르지 않는다.
- 회귀 예시는 12/2 공동 근무, 12/3 최초 가능 및 고정, 12/17 순번 대체, 12/25 금요일과 성탄절 병기다. HTML 기준 31자리, 공동 근무 4일, 개인 합계 35회, 고정 8회와 순번 27회가 일치한다. WPF 빌드와 실제 PDF 출력은 구현 후 별도 검증한다.
