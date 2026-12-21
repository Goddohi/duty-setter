/* 요일 시안 전용 상호작용. 변경은 이 문서가 열린 동안에만 유지한다. */
(()=>{
const codes={pin:'E718',back:'E72B',left:'E76B',right:'E76C',cal:'E787',list:'E8FD',refresh:'E72C',excel:'E896',print:'E749',check:'E73E',warn:'E7BA',info:'E946',delete:'E74D',drag:'E7C2',add:'E710',save:'E74E',down:'E70D',people:'E716',event:'E8BF',settings:'E713',clock:'E917',done:'E930',close:'E711',help:'E897',edit:'E70F',next:'E8AD',group:'E902',turn:'E895'};
const I=(i,c='')=>i?'<i aria-hidden="true" class="'+c+'">&#x'+codes[i]+';</i>':'';
const btn=(i,l,c='',url='',title='')=>{let el=url?'a':'button';return '<'+el+(url?' href="'+url+'.html"':'')+(title?' aria-label="'+title+'" title="'+title+'"':'')+' class="btn '+c+'">'+I(i)+l+'</'+el+'>'};
const square=(i,title,c='',url='')=>btn(i,'','square '+c,url,title);
let gid=0;const seg=(items,n)=>{let g=++gid;return '<div class="seg">'+items.map((x,k)=>{let [s,i]=x.split('|');return '<label><input type="radio" name="g'+g+'" '+(n===k?'checked':'')+'>'+I(i)+s+'</label>'}).join('')+'</div>'};
const field=(s,i='down',c='')=>{let options=['평일 당직','토요일 당직','휴일 당직'].includes(s)?['평일 당직','토요일 당직','휴일 당직']:s==='필요할 때 자동 조정'?[s,'명단 순서 엄격']:s==='하루 1교대만 (기본)'?[s,'하루 2교대까지']:[s,...names.slice(2)];return '<label class="field '+c+'">'+(i==='down'?'<select aria-label="'+s+'">'+options.map(x=>'<option>'+x+'</option>').join('')+'</select>':'<input aria-label="'+(i==='cal'?'날짜':s)+'" value="'+(c?'':s)+'" placeholder="'+(c?s:'')+'">')+I(i,i==='down'?'down':'')+'</label>'};
const date=s=>field(s||'계속 근무','cal',s?'':'placeholder');
const row=(s,c='')=>'<div class="row '+c+'">'+s+'</div>';
const tip=s=>'<div class="tip">'+I('info')+s+'</div>';
const names=['가하늘','나도윤','다서준','라유나','마민재','바지우','사세진','아다은'];
const days='월화수목금토일',available=['월수금','수금토','화목','월수금',days,days,days,days],fixed=['','','화목','','','','',''];
const quick=['평일 전체','월수금','화목','모든 요일'],P=I('pin');
const short=s=>s===days?'모든 요일':s==='월화수목금'?'평일 전체':[...s].join('·');
const daybuttons=(s,id)=>'<div class="daybuttons" data-mode="'+id+'">'+[...days].map(ch=>'<button aria-pressed="'+s.includes(ch)+'">'+ch+'</button>').join('')+'</div>';
const weekdayChip=(i,match)=>'<button type="button" aria-label="'+names[i]+' 근무 요일 '+short(available[i])+(fixed[i]?', 고정 담당':'')+'" title="'+short(available[i])+'" class="wchip '+(available[i]===days?'':'set')+(match?' pop-active':'')+'" data-person="'+i+'" aria-haspopup="dialog" aria-expanded="'+match+'">'+(fixed[i]?P:'')+'<span>'+(available[i].length===6&&fixed[i]?'주6일':short(available[i]))+'</span>'+I('down')+'</button>';
function popover(i,none=false){
 let s=none?'화목':available[i],paired=i<2;
 return '<aside class="weekday-pop" role="dialog" aria-labelledby="popTitle" data-id="'+i+'"><header class="row between"><h2 id="popTitle">'+names[i]+'의 근무 요일</h2>'+square('close','닫기','ghost close-pop')+'</header><h3>근무할 수 있는 요일</h3>'+daybuttons(s,'available')+'<div class="row fast">'+quick.map((q,k)=>'<button data-set="'+['월화수목금','월수금','화목',days][k]+'">'+q+'</button>').join('')+'</div>'+tip('차례가 불가 요일에 오면 다음 가능일에 먼저 배정합니다.')+
 '<div class="joint '+(none?'bad':'')+'" '+(paired?'':'hidden')+' aria-live="polite">'+I(none?'warn':'people')+'<div><small>'+names[1-i]+'과 같이 근무</small><b>'+(none?'같이 근무하는 두 사람의 가능 요일이 겹치지 않습니다':'둘 다 가능한 요일: 수·금')+'</b></div></div>'+
 '<section class="fixedbox"><div class="row between"><h3>'+P+'항상 이 사람이 맡는 요일</h3><button class="clear-fixed">초기화</button></div><div class="row picktrack"><b>교대·순번</b>'+field('평일 당직')+'</div>'+daybuttons(fixed[i],'fixed')+tip('고정 담당자가 휴가 중이면 순번에서 대신 배정합니다.')+'</section><footer class="row"><small>공휴일도 달력상 요일 기준입니다.</small>'+btn('','취소','ghost cancel-pop push')+btn('check','적용','primary apply-pop')+'</footer></aside>'
}
const $=(s,r=document)=>r.querySelector(s),all=(s,r=document)=>Array.from(r.querySelectorAll(s));
const stage=$('.stage'),tracks=names.map(()=>0);
const byTrack=fixed.map(s=>[s,'','']);
let pop=$('.weekday-pop'),owner,active,draft,track;
function pressed(set){return all('[data-mode="'+set+'"] [aria-pressed=true]',pop).map(e=>e.textContent).join('')}
function pick(set,s){all('[data-mode="'+set+'"] button',pop).forEach(b=>b.setAttribute('aria-pressed',String(s.includes(b.textContent))))}
function refresh(){
 const s=pressed('available'), f=pressed('fixed'), joint=$('.joint',pop);
 all('.daybuttons button',pop).forEach(b=>b.setAttribute('aria-label',(b.closest('[data-mode="fixed"]')?'고정 담당 ':'근무 가능 ')+b.textContent+'요일'));
 const intersection=active<2?[...s].filter(d=>available[1-active].includes(d)).join(''):null;
 if(active<2){
   joint.classList.toggle('bad',!intersection);
   joint.innerHTML=I(intersection?'people':'warn')+'<div><small>'+names[1-active]+'과 같이 근무</small><b>'+(intersection?'둘 다 가능한 요일: '+short(intersection):'같이 근무하는 두 사람의 가능 요일이 겹치지 않습니다')+'</b></div>'
 }
 draft[track]=f;
 const invalid=draft.some(rule=>[...rule].some(d=>!s.includes(d)));
 let error=$('.errtext',pop);
 if(!error){error=document.createElement('div');error.className='errtext';error.setAttribute('role','alert');$('.fixedbox',pop).after(error)}
 error.textContent=!s?'근무할 수 있는 요일을 한 개 이상 선택하세요.':invalid?'고정 요일은 근무 가능한 요일에서 선택하세요.':'';
 error.hidden=!error.textContent;
 all('[data-mode="fixed"] button',pop).forEach(b=>b.disabled=!s.includes(b.textContent)&&!f.includes(b.textContent));
 $('.apply-pop',pop).disabled=!!error.textContent;
 anchor()
}
function anchor(){
 const a=owner.getBoundingClientRect(),b=stage.getBoundingClientRect();
 const mid=a.top-b.top+a.height/2,top=Math.max(16,Math.min(mid-128,804-pop.offsetHeight));
 pop.style.left=(a.left-b.left-pop.offsetWidth-18)+'px';pop.style.top=top+'px';
 pop.style.setProperty('--origin',Math.round(mid-top)+'px')
}
function close(focus=true){
 if(!pop)return;
 const old=pop;pop=null;owner.setAttribute('aria-expanded','false');owner.classList.remove('pop-active');
 if(focus)owner.focus({preventScroll:true});
 old.remove()
}
function open(index,reuse=false){
 active=index;owner=$('[data-person="'+index+'"]');
 if(!reuse){stage.insertAdjacentHTML('beforeend',popover(index));pop=$('.weekday-pop')}
 owner.classList.add('pop-active');owner.setAttribute('aria-expanded','true');
 const choose=$('select',pop);
 draft=byTrack[index].slice();track=tracks[index];
 choose.selectedIndex=track;pick('fixed',draft[track]);
 choose.onchange=()=>{track=choose.selectedIndex;pick('fixed',draft[track]);refresh()};
 refresh();
 if(!reuse){
   const noMove=matchMedia('(prefers-reduced-motion: reduce)').matches;
   if(!document.body.classList.contains('keyboard'))pop.animate([{opacity:0,transform:noMove?'none':'scale(.95)'},{opacity:1,transform:'none'}],{duration:noMove?100:170,easing:'ease-out'});
   $('.daybuttons button',pop).focus({preventScroll:true})
 }
 pop.onclick=e=>{
   const b=e.target.closest('button');if(!b)return;
   if(b.closest('.daybuttons'))b.setAttribute('aria-pressed',b.getAttribute('aria-pressed')==='false');
   if(b.dataset.set)pick('available',b.dataset.set);
   if(b.matches('.clear-fixed'))pick('fixed','');
   if(b.matches('.cancel-pop,.close-pop'))return close();
   if(b.matches('.apply-pop')){
     available[index]=pressed('available');byTrack[index]=draft.slice();fixed[index]=draft.join('');tracks[index]=track;
     owner.outerHTML=weekdayChip(index,false);owner=$('[data-person="'+index+'"]');return close()
   }
   refresh()
 }
}
all('.wchip').forEach((chip,i)=>{
 chip.setAttribute('aria-label',names[i]+' 근무 요일 '+short(available[i])+(fixed[i]?', 고정 담당':''));
 chip.title=short(available[i])
});
all('.turnDialog').forEach(d=>{d.setAttribute('aria-label',$('h2',d).innerText.trim())});
if(pop)open(Number(pop.dataset.id),true);
const holidaySwitch=$('.holiday-option input');
if(holidaySwitch){
 const updateSummary=()=>$('.shift:last-child .row small').textContent=holidaySwitch.checked?'일요일 · 직접 만든 휴일':'일요일 · 공휴일';
 holidaySwitch.onchange=updateSummary;
 updateSummary()
}
document.addEventListener('pointerdown',e=>{
 document.body.className='pointer';
 if(pop&&!pop.contains(e.target)&&!owner.contains(e.target))close(false)
});
document.addEventListener('keydown',e=>{
 document.body.className='keyboard';
 if(e.key==='Escape'){
   if(pop)close();
   else if($('.turnDialog'))location.href='Roster.html'
 }
 if(e.key==='Tab'&&pop){
    const items=all('button:enabled,select',pop),i=items.indexOf(document.activeElement);
    if(i===-1||(!e.shiftKey&&i===items.length-1)||(e.shiftKey&&i===0)){e.preventDefault();items[e.shiftKey?items.length-1:0].focus()}
 }
});
document.addEventListener('click',e=>{
 const chip=e.target.closest('.wchip');if(!chip)return;
 if(pop&&chip===owner)return close();
 close(false);open(Number(chip.dataset.person))
});
all('.bulk button').forEach(b=>b.onclick=()=>{
 const on=b.classList.contains('check-all');
 all('.publicrow .check input').forEach(input=>input.checked=on);
 $('#bulk-note').textContent='올해 공휴일을 모두 '+(on?'휴일':'근무일')+'로 전환했습니다. 직접 추가한 날짜는 그대로입니다.'
});
all('.candidate select').forEach((sel,i)=>sel.onchange=()=>{
 const n=Number(sel.selectedOptions[0].dataset.index);
 $('.candidate-hint',sel.closest('.candidate')).textContent=(n===0?'수·금만 가능':available[n]===days?'모든 요일':short(available[n])+'만 가능')+' · 12/'+(i===1?5:i===2?6:n===2?3:n===3||n===0?2:1)+'부터'
});
})();
