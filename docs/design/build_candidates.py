import json
from pathlib import Path

BASE = Path(__file__).parent
PLAN = 'docs/plans/duty-setter-plan.md'
REPO = {'url':'https://github.com/Goddohi/duty-setter.git','revision':'26700af41ac170cfde27e94b479eb57a2c5a7986','link_mode':'local-only'}
def src(a,b=None,path=PLAN):
    return [{'path':path,'line':a,'end_line':b or a}]
def meta(title,name,repo=REPO):
    return {'title':title,'locale':'ko','output':f'docs/design/{name}.html','quality_profile':'showcase','repository':repo}
def card(title,*items,dot='cyan'):
    return {'dot':dot,'title':title,'items':list(items)}
unknown = card('추가 요청 · 근거 부족', '특정 날짜 예외: 일반 날짜별 덮어쓰기 모델·우선순위 미정. 공휴일 추가와 불가일만 계획됨.', '입사·퇴사 기간: 시작일·종료일 필드 없음. Archived는 기간 모델이 아님.', '같이/분리 근무: 관계 모델·규칙·충돌 처리 미정. 구현된 기능으로 읽지 않음.',dot='rose')
status = card('설계와 구현의 경계','이 도식은 pending approval 계획의 예정 동작이다. 생성·규칙·저장·업무 화면은 미구현.', '구현 확인: WPF 246aa425c7950bdb7fd41d5fbbc27eab7b0dfafc. 출력 샘플과 BackgroundProbe만 존재.',dot='amber')
own = card('첫 사용 사례', '평일 대기열과 토요일 대기열은 독립. 각각 자기 날짜에만 다음 차례가 전진한다.', '일요일·공휴일 배정 없음, 포인터 전진 없음. 금요일+토요일 동일인 근무는 기본 설정에서 허용.', '하루 1명은 계획 기본값이며 실제 명단·인원은 앱에서 입력. 이번 요청은 일요일 휴무를 명시함.')
def write(name,d):
    (BASE/f'{name}.candidate.json').write_text(json.dumps(d,ensure_ascii=False,indent=2),encoding='utf-8')
def edge(a,b,label=None,**kw):
    return dict(id=f'{a}-{b}',from_=a,to=b,**({'label':label} if label else {}),**kw)
def edges(rows):
    return [{('from' if k=='from_' else k):v for k,v in edge(*r).items()} for r in rows]

# Compile-time project dependencies; runtime behavior is qualified on each node.
wr = dict(REPO,revision='246aa425c7950bdb7fd41d5fbbc27eab7b0dfafc')
def comp(id,label,sub,x,y,path,typ='backend',tag='뼈대 구현',size=(204,72)):
    return {'id':id,'type':typ,'label':label,'sublabel':sub,'tag':tag,'pos':[x,y],'size':list(size),'sources':src(1,1,path)}
a = {'schema_version':1,'diagram_type':'architecture','meta':meta('전체 구조 · 프로젝트 의존 방향','01-architecture',wr),'components':[
    comp('app','DutySetter.App','WPF · 샘플 미리보기',40,40,'src/DutySetter.App/DutySetter.App.csproj','frontend'),
    comp('engine','DutySetter.Engine','현재 BackgroundProbe만',400,40,'src/DutySetter.Engine/DutySetter.Engine.csproj'),
    comp('domain','DutySetter.Domain','모델·규칙은 예정',760,40,'src/DutySetter.Domain/DutySetter.Domain.csproj'),
    comp('storage','DutySetter.Storage','JSON 저장은 예정',40,250,'src/DutySetter.Storage/DutySetter.Storage.csproj','database'),
    comp('output','DutySetter.Output','샘플 XPS·PDF·XLSX',400,250,'src/DutySetter.Output/DutySetter.Output.csproj')
], 'connections':edges([('app','engine','참조'),('engine','domain','참조'),('app','storage','참조'),('app','output','참조'),('app','domain','참조'),('storage','domain','참조'),('output','domain','참조')]),'cards':[
    card('화살표의 의미','화살표는 csproj의 ProjectReference: 참조하는 계층 → 참조받는 계층. 런타임 실행 순서와 구분한다.', 'Domain은 다른 프로젝트를 참조하지 않는다. Engine과 Domain은 net10.0, App과 Output은 WPF 대상.'),
    card('예정 · 앱과 엔진','App: MVVM 설정 → Generate → 달력 수정 → 확정 → 출력. 생성은 Task.Run·취소 지원 예정.', 'Engine: QueueExpander / SequentialExpander / 공정성 솔버. Domain: 모델·Evaluate·CanAssign·CheckMove.', '예정 근거: develop 계획 83–86, 397–421, 634–672행.'),
    card('예정 · 저장과 출력','Storage: %LocalAppData%/DutySetter JSON, 임시 파일 Flush → Replace, .bak 및 재시도 예정.', 'Output: OutputModel → PageLayouter → 프리미티브 → FixedDocument / PDF, XLSX 별도 경로 예정.', '현재 FixedDocumentRenderer는 Output에 존재. 계획의 최종 위치는 App/Printing이며 아직 이동하지 않음.', '실물 인쇄 명령은 현재 차단됨. 출력 샘플 코드는 업무용 근무표 출력 완료를 뜻하지 않음.', '예정 근거: develop 계획 115, 408–411, 423–426, 760–778행.',dot='amber'),own,unknown]}
# Actual callers and renderer sources supplement project declarations.
a['components'][0]['sources'] += src(9,23,'src/DutySetter.App/MainWindow.xaml.cs')
a['components'][1]['sources'] += src(1,15,'src/DutySetter.Engine/BackgroundProbe.cs')
a['components'][3]['sources'] += src(1,2,'src/DutySetter.Storage/AssemblyMarker.cs')
a['components'][4]['sources'] += src(11,18,'src/DutySetter.App/SelfTest/PackagedSelfTest.cs')
write('01-architecture',a)

def node(id,lane,col,label,sub,a,b,typ='backend',**kw):
    return {'id':id,'lane':lane,'col':col,'type':typ,'label':label,'sublabel':sub,'sources':src(a,b),**kw}
w={'schema_version':2,'diagram_type':'workflow','meta':meta('근무표 생성 · 예정 분기와 판정','02-generation'),'lanes':[{'id':'input','label':'입력·복원'},{'id':'queue','label':'순서대로 · 기본 대기열'},{'id':'pattern','label':'순서대로 · 패턴'},{'id':'fair','label':'공정성 자동'},{'id':'result','label':'공통 평가·결과'},{'id':'failure','label':'실패·중단','variant':'exception'}], 'nodes':[
node('input','input',0,'월·설정·이월','確定 기록 / 첫 달 시작값',523,528),
node('valid','input',1,'설정 검사','날짜 종류·트랙·공평 기준',234,235,'security'),
node('mode','input',2,'모드·형식 선택','순서대로 / 공정성',453,470),
node('queue','queue',2,'순번 대기열 전개','독립 포인터 · 하루 N명',634,636),
node('pattern','pattern',2,'패턴 전개','근무자별 단계·일수',638,641),
node('adjust','pattern',3,'선택 조정','켜짐만 보충·이월 보정',642,644),
node('pre','fair',2,'Precheck','탐색 전 불가능 검사',664,669,'security'),
node('solve','fair',3,'백트래킹·지역 탐색','CanAssign / CheckMove',670,676),
node('eval','result',4,'Evaluate 최종 판정','켜진 규칙 · 필수/권장',562,583,'security'),
node('draft','result',5,'초안·위반 목록','OK / 경고 / 충돌',545,555,'frontend'),
node('invalid','failure',1,'CONFIG_INVALID','設定 위치 안내',46,46,'security'),
node('diag','failure',3,'INFEASIBLE 診断','PROVEN / EXHAUSTED / BUDGET',738,753,'security'),
node('cancel','failure',5,'CANCELLED','이전 초안 유지',754,754,'frontend')
], 'edges':edges([('input','valid'),('valid','mode','유효'),('valid','invalid','누락·모순'),('mode','queue','순번'),('mode','pattern','패턴'),('mode','pre','공정성'),('queue','eval'),('pattern','adjust'),('adjust','eval'),('pre','solve','통과'),('pre','diag','증명'),('solve','eval','해 발견'),('solve','diag','탐색 실패'),('solve','cancel','취소'),('eval','draft')]),'cards':[status,own,
card('휴가 차례 · 계획된 정책','UNAVAILABLE 기본 끔. 대기열에서 필수면 불가자를 건너뛰어 차례를 잃고, 실제 담당자의 다음으로 전진.', '권장이면 순번대로 배정하고 경고. 전원 불가면 Unfilled·PATTERN_CONFLICT. 자유로운 휴가 차례 정책 선택 UI는 정의되지 않음.', '패턴은 휴가여도 위치 전진. CorrectLeaveDaysNextMonth는 다음 달 일수 보정 설정이며 기본 끔.'),
card('판정과 실패','Evaluate: 필수 위반 없는 결과는 OK, 권장 위반은 OK_WITH_WARNINGS. 순서대로의 필수 위반은 PATTERN_CONFLICT.', '공정성의 필수 불충족은 INFEASIBLE. BUDGET은 불가능 증명이 아님. 실패 시 미완성 초안도 수정에 활용 예정.', '대기열 공정성은 순서·포인터를 사용하지 않고 명단·유형·하루 인원만 사용. 조정 설정은 공정성 모드에서 비활성.', '설정 불가 예: 트랙 누락, 공정성 기준 0개, 최소 휴식 켰으나 근무 시각 누락.'),unknown]}
w['nodes'][0]['sublabel']='확정 기록 / 첫 달 시작값'
w['nodes'][-3]['sublabel']='설정 위치 안내'
w['nodes'][-2]['label']='INFEASIBLE 진단'
write('02-generation',w)

# Conceptual relationships: no fictional SQL tables, keys or physical columns.
def entity(id,label,sub,x,y,a,b,typ='backend'):
    return {'id':id,'type':typ,'label':label,'sublabel':sub,'tag':'예정 · 개념 모델','pos':[x,y],'size':[220,78],'sources':src(a,b)}
d={'schema_version':1,'diagram_type':'architecture','meta':meta('데이터 관계 · 예정 JSON 개념 모델','03-data-relations'),'components':[
entity('worker','근무자 Worker','Id · 이름 · 불가일 · Archived',40,40,445,446),
entity('track','트랙 PatternTrack','날짜 종류 · 대기열 / 패턴',420,40,452,457),
entity('shift','근무 유형 ShiftType','Id · 시간 · 시각 · 색상',800,40,447,449),
entity('cell','근무표 칸 RosterCell','날짜 · 상태 · 생성/조정/수동',40,270,478,482),
entity('confirmed','확정 근무표','연월 · 칸 · 위반 · 출력 옵션',420,270,496,500),
entity('snapshot','확정 스냅숏','이름·색·트랙·규칙 동결',800,270,502,505),
entity('carry','이월 기준','EndPositions · Baselines',420,510,486,500),
entity('rules','규칙 RuleConfig','종류 · 사용 여부 · 필수/권장',800,510,459,460)
], 'connections':edges([('track','worker','명단 ID 목록'),('track','shift','유형 ID'),('cell','worker','WorkerId'),('cell','track','TrackId'),('cell','shift','ShiftTypeId'),('confirmed','cell','칸 목록'),('confirmed','snapshot','보관'),('confirmed','carry','저장'),('snapshot','rules','규칙 사본')]),'cards':[status,
card('물리 스키마가 아닌 관계도','SQL 테이블·FK·카디널리티를 확정하지 않았다. 계획의 C# record / JSON 관계를 요약한다.', 'RosterCell의 WorkerId·ShiftTypeId·TrackId는 상태에 따라 null 가능. Shift / PatternOff / LeaveBlank / Unfilled를 구별한다.', '설정은 Workers·ShiftTypes·Tracks·Rules·날짜 종류·공휴일 목록을 포함한다. 스냅숏도 근무자·유형·트랙·공휴일·날짜 종류·규칙·Carry를 보관한다.'),
card('확정과 이월','확정본은 Snapshot을 사용하므로 이후 이름·색상·규칙 변경으로 과거 표시와 보관 위반이 바뀌지 않는다.', 'QueueNext: 트랙별 다음 WorkerId. 패턴 Map: 근무자×트랙별 단계·일차. Baselines: 근무 횟수·일수·주말/공휴일·유형별·시간·휴가 크레딧.', 'CONTINUE는 순환 위치 계승. EQUALIZE는 위치에 더해 일수 차이 보정. 재확정 시 이후 달 기준값만 재계산하고 칸은 유지한다.'),own,unknown,
card('추가 기능과 데이터의 접점','불가일은 Worker.UnavailableDates, 공휴일은 Settings.Holidays에 계획되어 있다. 일반 날짜 예외 엔터티는 없다.', '입퇴사 기간·같이/분리 관계는 필드·엔터티·규칙 ID가 미정이므로 도식에 실재 관계로 연결하지 않았다.', '휴가 차례는 QueueNext와 UNAVAILABLE 정책, 휴가 다음 달 보정은 LeaveCredit와 설정으로 구별한다.',dot='amber')]}
write('03-data-relations',d)

u={'schema_version':2,'diagram_type':'workflow','meta':meta('사용자 화면 흐름 · 예정 업무 여정','04-user-flow'),'lanes':[{'id':'setup','label':'첫 실행·설정'},{'id':'work','label':'월별 생성·검토'},{'id':'finish','label':'확정·출력'},{'id':'support','label':'보완·오류 안내','variant':'exception'}],'nodes':[
node('first','setup',0,'첫 실행 안내','FirstRunPage 예정',412,412,'frontend'),
node('workers','setup',1,'명단·근무 유형','근무자 최대 30명',184,185,'frontend'),
node('days','setup',2,'날짜 종류','평일·토요일 켬 / 휴일 끔',412,412,'frontend'),
node('queue','setup',3,'순번·다음 차례','평일 / 토요일 별도 목록',412,412,'frontend'),
node('policy','setup',4,'선택 규칙·이월','기본 순환·조정 끔·휴가 끔',613,630,'frontend'),
node('generate','work',4,'연월 선택·생성','진행 표시 / 취소',415,418,'frontend'),
node('calendar','work',3,'달력で 검토·수정','칸 변경 → Evaluate',314,318,'frontend'),
node('warning','work',2,'위반 칸·목록','즉시 경고 / 되돌리면 해소',316,318,'security'),
node('confirm','finish',2,'확정 확인','위반 있어도 확인 후 허용',318,318,'security'),
node('save','finish',3,'확정본 저장','스냅숏·위반·이월 기준',496,505,'database'),
node('output','finish',4,'출력 설정·미리보기','달력 / 사람×날짜 · 제목·색',320,323,'frontend'),
node('export','finish',5,'인쇄·XLSX·PDF','전체 월 · 한글',322,334,'frontend'),
node('missing','support',0,'미완료 설정 안내','누락 단계로 바로가기',228,235,'frontend'),
node('failure','support',4,'실패 원인·날짜','미완성 초안도 수정 가능',51,51,'frontend')
], 'edges':edges([('first','workers'),('workers','days'),('days','queue'),('queue','policy'),('policy','generate'),('generate','calendar','결과'),('calendar','warning','재평가'),('warning','confirm','확정 요청'),('confirm','save','확인'),('save','output'),('output','export'),('generate','failure','생성 실패'),('failure','calendar','초안 수정'),('first','missing','설정 미완료'),('missing','workers','보완')]), 'cards':[status,own,
card('선택 가능한 설정 경로','패턴 형식을 고르면 근무자별 시작 위치 입력. 패턴 없는 공정성 분기는 시작 위치 없이 공평 기준 4종을 켠다.', '휴가·불가일·공휴일은 설정에서 관리. 대기열 휴가 필수 시 건너뛰기이며 별도 차례 정책 편집 화면은 미정.', '확정 해제와 재확정: 이후 확정본이 있으면 경고, 이후 달의 기준값만 재계산. 다음 달 생성은 저장한 확정본을 사용.'),
card('출력과 현재 화면','예정: 미확정·미완성 초안도 출력 가능하며 초안 표시와 미배정 표시를 붙인다.', '현재 MainWindow는 Step 1 샘플 DocumentViewer와 백그라운드 왕복/취소 버튼만 제공한다.', '첫 실행·명단·달력 편집·확정·업무용 출력 화면이 구현된 것으로 읽지 않는다.',dot='amber'),unknown]}
u['nodes'][6]['label']='달력 검토·수정'
write('04-user-flow',u)

# Focused route repairs and semantic completeness after first delivery.
for e in w['edges']:
    if e['id']=='queue-eval': e['label']='조정 끔'
w['edges'] += edges([('queue','adjust','조정 켬')])
write('02-generation',w)
for e in u['edges']:
    if e['id']=='first-missing': e.update(fromSide='bottom',toSide='top',route='straight')
    if e['id']=='failure-calendar': e.update(fromSide='bottom',toSide='bottom',route='bottom-channel')
for n in u['nodes']:
    if n['id']=='failure': n.update(lane='work',col=5)
write('04-user-flow',u)
