# WPF 적용 가이드 · UI v2.1

대상은 WPF 작업 트리의 `src/DutySetter.App/`이다. 아래의 파일명·스타일명은 현재 구현을 대조했다. 색상과 수치는 [변경표](design-system.md), 동작 예시는 [명단](Workers.html)과 [근무 설정](Shifts.html)을 사용한다. 명령, ViewModel, 배정 규칙, 저장 형식, AutomationId는 유지한다.

## 1. 리소스와 공통 템플릿

먼저 `Styles/UiV2Tokens.xaml`에 변경표의 키를 추가하고 `Styles/SimpleDesign.xaml`이 병합한 사전을 사용한다. 색상 자원은 SolidColorBrush로 두고, 그림자·반경·두께는 별도 형식으로 둔다. `Simple/SimpleUi.cs`의 Tone은 SolidColorBrush의 색을 캐시하므로 그라데이션·Effect를 전달하지 않는다.

| 현재 위치·키 | 적용 지침 |
|---|---|
| `Card`, `ModalSurface`, `ToastSurface`, `InfoNotice`, `WarningNotice` | 기본 BorderThickness 0. CardRadius 16, ModalRadius 20. 일반 카드 뒤에만 CardShadow를 둔다. 파생 스타일에는 종류별 그림자 하나만 적용하고 안내는 의미색 면을 유지한다. |
| `SimpleUi.Card`, `CardAt` | 반환형 Border와 기존 Padding·Margin·Grid 배치를 유지한다. 흐려지는 텍스트를 피하려면 호출부의 외부 Grid 안에 같은 반경의 배경 Border와 콘텐츠를 형제로 둔다. `AppModal`의 shadow와 surface 분리 방식을 따른다. 그림자 면은 IsHitTestVisible=False. |
| 기본 `Button`, `ActionButtonTemplate`의 `Frame` | BorderThickness 0. 기본 배경 SecondarySurface, 기본 글자 #203A70. MouseOver에서 ControlHoverBorder를 넣는 Setter를 걷어내고 배경 상태만 바꾼다. 폭·높이는 누르는 동안 고정한다. |
| `PrimaryButton`, `GhostButton`, `DeleteButton`, `IconButton`, `PillButton` | Primary는 기존 Accent 계열 유지. Ghost는 투명, Delete는 호버 시 오류 면만 표시. 아이콘 버튼은 36 정사각형과 반경 18. 관계 칩 반경은 16. Template의 Kind 조건이 일반 버튼 호버에 덮이지 않게 한다. |
| `SideMenu`와 `ActionButtonTemplate` | 선택 Trigger의 InfoBorder와 두께 1을 제거한다. Navigation + Selected에서 NavigationSelected, NavigationSelectedText Bold, NavMarker 3 × 20만 켠다. 왼쪽 안쪽 8, 반경 12. `MainWindow.xaml`의 탐색 열 오른쪽 1 DIP 선도 제거한다. |
| `SegmentTrack`, `SegmentButton`, `ScheduleOption`, `ToolbarDivider` | 트랙 선 0, 패딩 4, 높이 36. 선택 조각은 28 높이·흰색·Bold, SegmentShadow는 끈다. Selected 공통 Trigger가 일반 선택 메뉴까지 흰색으로 만들지 않도록 Kind=Segment로 한정한다. ToolbarDivider는 투명 여백 16으로 교체한다. |
| `TextBox`, `p:DatePickerTextBox`, `DatePicker`, `ComboBox`, `ComboBoxItem` | 컨테이너는 FieldSurface, 내부 편집기는 투명. Frame과 팝업의 직접 지정 두께도 0. 포커스는 하단에 겹쳐 그리는 FocusBorder 2 한 개만 사용한다. 기존 PART 이름과 선택 체크는 보존한다. |
| `CheckBox`, `RelationOption`, `HelpPopupCard`, `HelpBubble`, `RuleHelpIcon` | 미선택은 CheckOffSurface, 선택은 Accent와 흰 기호. 관계 선택 행 전체에 NavigationSelected를 적용한다. 도움말과 체크 항목은 접근성 이름을 분리한다. 툴팁은 진한 바탕과 흰 텍스트, 팝오버는 흰 표면과 PopupShadow다. |
| `DataGrid`, `DataGridColumnHeader`, `DataGridCell` | GridLinesVisibility=None, 테두리 0, 머리글 TableHeader. 단순 화면의 행은 직접 만든 Grid라서 아래 화면별 변경도 필요하다. |

**선택과 포커스.** 현재 템플릿의 IsKeyboardFocused는 클릭으로 초점을 받은 경우에도 참이 될 수 있다. `FocusRing`을 무조건 표시하는 Trigger와 같은 시점의 Frame.BorderBrush 변경을 제거한다. 버튼 기본 스타일에서 null로 막은 [FocusVisualStyle](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/styling-for-focus-in-controls-and-focusvisualstyle)을 공통 키보드 Adorner로 복구한다. 2 DIP 바깥 여백과 2 DIP Accent 선을 쓰고, 주 버튼에는 흰 간격을 둔다. 작은 ScrollViewer 안에서 잘리면 안쪽으로 옮긴다. 메뉴를 클릭하거나 모달을 열며 Cancel에 프로그램으로 포커스를 줄 때는 링이 생기지 않아야 한다. 편집기는 마우스와 키보드 모두 IsKeyboardFocusWithin 동안만 밑줄을 쓴다. 내·외부의 이중 강조를 피한다.

## 2. 화면별로 직접 그리는 부분

| 파일 | 현재 지점과 변경 |
|---|---|
| `Simple/DateInput.cs` | 실제 명단 날짜는 DatePicker가 아니라 DateInputFrame이다. 생성 시 직접 넣은 두께 1과 Surface를 0과 FieldSurface로 바꾼다. IsKeyboardFocusWithinChanged에서 선 색만 바꾸는 코드를 아래쪽 2 DIP 별도 면의 표시 전환으로 바꾼다. DateText·DateOpen·CalendarCard, Alt+↓, 날짜 파싱을 유지한다. 달력이 열려 있는 동안에도 활성 면을 유지한다. |
| `Simple/SimpleWorkersPage.cs` | 매 행 마지막 divider와 total의 상단선을 제거한다. headings 44, 총원 Footer 48. 행 시작 간격 66은 유지하고 내부 상태 면 높이 62로 한다. 이름 편집기의 투명 배경을 유지한다. `RefreshRowActions`에서 selectedRow·IsMouseOver·IsKeyboardFocusWithin과 배경을 함께 갱신한다. 퇴사자 숨기기와 Alt+위/아래를 보존한다. |
| 같은 파일의 `ShowDropIndicator`, `WorkerDropBehavior` | DropLine의 3 DIP 선 대신 원본 RowDragging과 대상 RowSelected를 적용한다. after에 따라 ‘앞에 놓기’ 또는 ‘뒤에 놓기’를 표시한다. 히트 테스트를 막지 않는 겹침 면으로 만든다. 순위는 드래그 원본 → 놓을 곳 → 선택·편집 → 호버 → 기본이다. 취소·드롭·숨김 뒤 임시 면을 해제한다. 포인터 추적은 1:1이고 지연이나 관성이 없다. |
| `Simple/SimpleHolidaysPage.cs` | Row를 감싸는 Border의 아래 선을 제거한다. 헤더 44, 본문 48 + 간격 4. 스크롤바를 제외한 열 너비를 머리와 본문에 공유한다. 직접 추가 배지와 삭제 버튼 노출 조건을 유지한다. |
| `Simple/SimpleShiftsPage.cs` | 하루 합계 앞 Height=1 구분자 대신 SummarySurface에 합계를 넣고 세 카드 하단을 맞춘다. 교대 구분색은 8 DIP 점으로 축소하고 이름을 보존한다. 시간·인원은 같은 FieldSurface다. |
| `Simple/SimpleRosterPage.cs` | UniformGrid의 VoidCell 및 dateElements에 넣는 날짜 Border의 위·오른쪽 선을 제거한다. 셀별 Margin 2로 간격 4를 확보한다. DaySurface에서 기존 AppliedCard 결과에 따라 기본·토요일·휴일을 먼저 정한다. 오늘과 선택 날짜는 화면 상태로 별도 합성한다. 선택은 배정 변경이나 확정 해제를 유발하지 않는다. |
| 같은 파일의 `refreshDates`, `statsFooter`, `pair` | 상태 우선순위는 선택 → 호버 → 오늘 → 해당 날짜 종류다. 날짜 이름·오늘·체크를 별도로 유지한다. 포커스 복원 및 BringIntoView 후에도 상태를 갱신한다. 통계 범례 선과 목록 가로선을 없앤다. 함께 근무하는 이름은 같은 색의 묶음 면과 들여쓰기로 구분하고 가용 폭 계산에서 제거한 왼쪽 선도 반영한다. 6주 달력의 높이가 부족하면 표 본문만 스크롤한다. |
| `Simple/AppModal.cs` | Footer의 상단선을 제거하고 28 여백을 둔다. 창 너비 544, 반경 20을 shadow와 surface 양쪽에 맞춘다. EditorAsync와 OpenAsync의 닫기 경로에 같은 퇴장 처리를 연결한다. 기존 Esc 우선순위, Tab 순환, 취소 기본 포커스, 호출자 복귀를 유지한다. |

## 3. 재질과 타이포

- 기본 WPF 화면은 단색 NavigationBackground로도 시안과 같은 계층을 만든다. 실제 배경이 통과하는 경우에만 NavigationMaterial을 쓴다. 반투명 배경은 Brush에 적용한다. 부모의 Opacity를 내려 자식 텍스트까지 흐리지 않는다.
- WPF BlurEffect는 대상 자신을 흐린다. 모달이 나타날 때 기존 본문과 모달을 서로 다른 형제 레이어로 두고 뒤쪽 본문에만 Radius 5를 한 번 적용한다. 상단 오버레이와 입력 컨트롤에는 적용하지 않는다. 블러 반경은 프레임마다 재계산하지 않는다. 비용이 크면 그림자와 블러를 줄이고 #80132136의 단일 딤으로 대체한다. 투명도 감소 또는 고대비에서는 불투명 시스템 면을 쓴다.
- `TitleSize` 26과 `TitleLine` 36을 유지한다. HTML 제목의 −0.02em은 시각 목표다. 표준 WPF TextBlock은 자간 속성이 없어 기본 자간을 우선한다. 글자를 한 자씩 나누거나 가로로 눌러 맞추지 않는다. 설명 TextBlock은 TextWrapping=Wrap, MaxWidth 520~560 DIP 안에서 한국어 줄바꿈을 확인한다. 사용자 글자 확대 시 높이는 MinHeight로 둔다.
- 월·시간·인원·근무 횟수에 [Typography.NumeralAlignment](https://learn.microsoft.com/en-us/dotnet/api/system.windows.documents.typography.numeralalignment)의 Tabular를 지정한다. 글꼴에 해당 기능이 없으면 숫자 부분에만 적절한 숫자 글꼴과 고정 폭 열을 사용한다. 9→10회, 9→10월에서 이웃 버튼이 밀리지 않아야 한다.

## 4. Storyboard와 입력 방식

다음은 새로 정의할 리소스 이름이다. HTML의 곡선과 WPF의 함수는 시작할 때 빠르고 끝에서 완만하게 멈추는 느낌을 맞춘다. 두 곡선이 수학적으로 같은 것은 아니다. [WPF Easing Functions](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/graphics-multimedia/easing-functions)의 EasingMode는 **EaseOut**으로 지정한다.

| Storyboard 제안 키 | 진입·누름 → 퇴장·복귀 | WPF 속성과 기준점 | Easing |
|---|---|---|---|
| PressIn / PressOut | 110 → 150ms | 포인터를 누를 때 중앙 ScaleX·Y 1→0.97, 놓기·취소 시 현재 값→1 | CubicEase |
| HintIn / HintOut | 140 → 125ms | 도움말 0.95→1, Opacity 0→1. 최초 대기 450ms, 이웃 툴팁으로 350ms 안에 옮기면 대기·전환 생략 | CubicEase |
| CalendarPopupIn / CalendarPopupOut | 170 → 125ms | 달력 아이콘을 향하는 모서리에서 0.95→1, Opacity 0→1 | CubicEase |
| DropDownIn / DropDownOut | 190 → 150ms | ComboBox의 실제 열림 방향에 맞춰 0.95→1, Opacity 0→1 | CubicEase |
| ModalIn / ModalOut | 240 → 200ms | 카드 중앙 (0.5, 0.5), 0.95→1. 오버레이 전체 Opacity 0→1을 동시에 실행한다. 퇴장 시 역방향 | CubicEase |
| ReducedFade | 100 → 100ms | 팝업·모달의 Opacity만 전환한다. 크기 1 고정. 눌림은 배경색으로 즉시 표시 | QuadraticEase |
| 키보드·반복 입력 | 0ms | Tab, Esc, Enter, 방향키, Alt+위/아래, 숫자 입력, 포인터 드래그, 반복적인 행 호버는 마지막 상태를 즉시 적용 | 없음 |

1. **사용 의도부터 구분한다.** PreviewKeyDown과 포인터 입력을 명령 호출 시점에 구분해 둔다. 키보드로 시작한 팝업은 해당 진입을 즉시 끝낸다. 키보드로 닫으면 남은 애니메이션도 취소한다. [SystemParameters.ClientAreaAnimation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.systemparameters.clientareaanimation)이 false이면 위치·크기 움직임을 제거한다. 모든 효과를 끈 환경과 고대비에서는 즉시 전환한다.
2. **배치를 고정한다.** 버튼 전체 히트 영역을 유지하고 내부 시각 요소의 RenderTransform에만 ScaleTransform을 둔다. Width·Height·Margin·LayoutTransform은 애니메이션하지 않는다. 시작 배율 0과 EaseIn은 사용하지 않는다. 팝업을 닫을 때는 현재 크기에서 0.95로 돌아가며 사라진다.
3. **트리거가 원점이다.** Popup이나 ToolTip의 실제 배치가 끝나면 호출 버튼의 가운데를 팝업 좌표로 변환한다. X는 그 값을 ActualWidth로 나누어 0~1에 제한한다. 아래로 열리면 Y=0, 위로 열리면 Y=1이다. 서로 다른 HWND 사이의 좌표는 화면 좌표로 변환한 뒤 DIP로 되돌린다. 모달만 중앙 고정이다.
4. **중단을 허용한다.** 빠른 재입력은 현재 표시된 Opacity와 배율을 읽은 뒤 기존 Clock을 교체한다. SnapshotAndReplace로 중복 재생을 피하고 완료 시 최종 기본값을 확정한 다음 Clock을 해제한다. 취소된 이전 Completed가 새 레이어를 제거하지 않도록 현재 실행을 확인한다.
5. **닫기 순서를 지킨다.** 팝업의 IsOpen을 먼저 false로 바꾸면 퇴장이 보이지 않는다. 퇴장할 시각 레이어만 남기고 중복 실행을 막는다. AppModal의 기존 Finish 경로는 한 번만 실행한다. 퇴장 완료 후 레이어 제거, 호출자 포커스 복원, 결과 전달 순으로 처리한다. 기본 PopupAnimation과 사용자 Storyboard를 중복 적용하지 않는다.

## 5. 고대비 및 인수 확인

`App.xaml.cs`의 ApplyHighContrast가 색 사전을 교체하고 SimpleUi.RefreshTones를 호출한다. 추가 면 키도 같은 경로에 넣는다. 두께를 0으로 고정하면 브러시 교체만으로는 경계가 돌아오지 않는다.

- 기본·헤더·필드·팝업 배경은 Window, 글자와 경계는 WindowText, 선택 면은 Highlight, 선택 값은 HighlightText, 비활성은 GrayText로 설정한다. 선택한 날짜의 자식 TextBlock과 배지도 함께 바꾼다.
- 일반 0 / 고대비 1의 두께 리소스를 DynamicResource로 참조한다. C#으로 만든 Border에도 SetResourceReference를 사용한다. 고대비 키보드 포커스는 2 DIP로 유지한다. 기호와 텍스트는 선택과 동시에 보존한다.
- 가이드 적용 후 100·125·150% 배율, 작은 창, 30명, 6주, 긴 이름과 공유 자리, 0회 및 2자리 횟수에서 확인한다. 마우스 클릭과 Tab의 링 차이, 드래그 취소, 팝업 상하 반전, 빠른 재개방, 고대비와 모션 설정의 실행 중 전환을 시험한다. 실제 WPF에서 측정할 항목이며 HTML 시안만으로 통과 여부를 판단하지 않는다.
