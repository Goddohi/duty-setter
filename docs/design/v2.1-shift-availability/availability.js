/* 이 문서의 예시 데이터만 바꾼다. */
(()=>{
const codes={pin:'E718',back:'E72B',left:'E76B',right:'E76C',cal:'E787',list:'E8FD',refresh:'E72C',excel:'E896',print:'E749',check:'E73E',warn:'E7BA',info:'E946',delete:'E74D',drag:'E7C2',add:'E710',save:'E74E',down:'E70D',people:'E716',event:'E8BF',settings:'E713',clock:'E917',done:'E930',close:'E711',help:'E897',edit:'E70F',next:'E8AD',group:'E902',turn:'E895'};
const I=(i,c='')=>i?'<i aria-hidden="true" class="'+c+'">&#x'+codes[i]+';</i>':'';
const btn=(i,l,c='',url='',title='')=>{let el=url?'a':'button';return '<'+el+(url?' href="'+url+'.html"':'')+(title?' aria-label="'+title+'" title="'+title+'"':'')+' class="btn '+c+'">'+I(i)+l+'</'+el+'>'};
const square=(i,title,c='',url='')=>btn(i,'','square '+c,url,title);
let gid=0;const seg=(items,n)=>{let g=++gid;return '<div class="seg">'+items.map((x,k)=>{let [s,i]=x.split('|');return '<label><input type="radio" name="g'+g+'" '+(n===k?'checked':'')+'>'+I(i)+s+'</label>'}).join('')+'</div>'};
const row=(s,c='')=>'<div class="row '+c+'">'+s+'</div>';
const tip=s=>'<div class="tip">'+I('info')+s+'</div>';

const names=['가하늘','나도윤','다서준','라유나','마민재','바지우','사세진','아다은'];
const days='월화수목금토일',types=['오전','오후','야간'],colors=['am','pm','night'];
const init=['','월수금','', '월수금','','','',''];
const people=names.map((name,i)=>({name,days:init[i]||days,allowed:i===3?[1]:i===6?[2]:i===7?[0,1]:[0,1,2],fixed:['','',''],track:i===3?1:i===6?2:0,alternate:false,start:'2026-12-07'}));
const summary=p=>p.allowed.length===types.length?'모든 근무':p.allowed.length===1?types[p.allowed[0]]+'만':p.allowed.length?p.allowed.map(k=>types[k]).join('·'):'근무 선택';
const dayText=p=>p.days===days?'모든 요일':p.days==='월화수목금'?'평일':p.days||'요일 선택';
const combo=p=>(p.alternate?'격주 ':'')+dayText(p)+' · '+summary(p);
const tag=p=>p.allowed.length===types.length?'':'<span class="shift-tag '+(p.allowed.length===1?colors[p.allowed[0]]:'mix')+'">'+summary(p)+'</span>';
const person=p=>'<span class="person"><b>'+p.name+'</b>'+tag(p)+'</span>';
const toggleDays=(s,id)=>'<div class="daybuttons" data-mode="'+id+'">'+[...days].map(d=>'<button aria-label="'+(id==='available'?'가능 ':'고정 ')+d+'요일" aria-pressed="'+s.includes(d)+'">'+d+'</button>').join('')+'</div>';
const dayChip=(p,i)=>'<button class="wchip '+(p.days===days&&!p.alternate?'':'set')+'" data-person="'+i+'" aria-label="'+p.name+' 근무 조건 '+combo(p)+'" title="'+combo(p)+'" aria-haspopup="dialog" aria-expanded="false">'+(p.fixed.some(Boolean)?I('pin'):'')+(p.alternate?'격주 ':'')+(p.days===days?'모든 요일':p.days.length>4?'주'+p.days.length+'일':[...p.days].join('·'))+I('down')+'</button>';
function popover(p){
return '<aside class="weekday-pop" role="dialog" aria-labelledby="who"><header class="row between"><div><h2 id="who">'+p.name+'의 근무 조건</h2><div class="summary" aria-live="polite">'+combo(p)+'</div></div>'+square('close','닫기','ghost close-pop')+'</header>'+
 '<div class="editbody"><div class="row between"><h3>가능 요일</h3><div class="seg frequency"><label><input name="freq" type="radio" '+(!p.alternate?'checked':'')+'>매주</label><label><input name="freq" type="radio" '+(p.alternate?'checked':'')+'>격주</label></div></div>'+
 '<label class="cycle row between" '+(p.alternate?'':'hidden')+'>시작 주<input type="date" value="'+p.start+'"></label>'+
 toggleDays(p.days,'available')+'<div class="row fast">'+['평일 전체','월수금','화목','모든 요일'].map((q,k)=>'<button data-set="'+['월화수목금','월수금','화목',days][k]+'">'+q+'</button>').join('')+'</div>'+
 '<div class="row between"><h3 id="shifts">가능 근무</h3><button class="all-shifts textaction">모두 선택</button></div>'+
 '<div class="shift-options" role="group" aria-labelledby="shifts">'+types.map((s,k)=>'<button data-shift="'+k+'" aria-pressed="'+p.allowed.includes(k)+'">'+I('check')+s+'</button>').join('')+'</div>'+
 tip('조건이 맞지 않으면 다음 가능한 자리에 먼저 배정합니다.')+
 '<div class="error" role="alert" hidden></div>'+
 '<section class="fixedbox">'+row('<h3>'+I('pin')+'항상 이 사람이 맡는 요일</h3><button class="clear-fixed textaction">초기화</button>','between')+
 '<label class="row picktrack"><span>교대·순번</span><span class="field"><select>'+types.map((s,i)=>'<option value="'+i+'" '+(p.track===i?'selected':'')+'>평일 '+s+'</option>').join('')+'</select>'+I('down')+'</span></label>'+
 toggleDays(p.fixed[p.track],'fixed')+'<small>고정 담당자가 쉬면 순번에서 대신 맡습니다.</small></section></div>'+
 '<footer class="row"><small>공휴일도 달력상 요일로 봅니다.</small>'+btn('','취소','ghost cancel-pop push')+btn('check','적용','primary apply-pop')+'</footer></aside>'
}
const {plan,totals}={"plan":[[5,0,4],[2,7,1],[7,2,6],[5,3,4],[2,0,6],[7,4,5],[0,1,6],[2,4,0],[7,3,5],[4,7,6],[1,3,5],[4,0,2],[0,5,6],[7,2,1],[4,7,6],[2,3,0],[7,5,6],[2,5,0],[7,4,6],[4,0,2],[4,1,5],[0,2,6],[7,3,5],[0,4,6],[7,1,5],[4,2,6],[0,2,5],[7,3,6],[2,4,0],[7,1,5],[4,7,6]],"totals":[[5,4,4],[1,4,2],[6,5,2],[0,6,0],[7,5,2],[2,3,8],[0,0,13],[10,4,0]]};
const sum=t=>t.reduce((x,y)=>x+y,0);
const max=Math.max(...totals.map(sum));
const stacked=t=>'<div class="bar" aria-hidden="true">'+t.map((c,k)=>'<span class="'+colors[k]+'" style="width:'+c*100/max+'%"></span>').join('')+'</div>';
function detail(i){
 const p=people[i],t=totals[i], dates=plan.flatMap((a,d)=>a.includes(i)?[d+1]:[]);
 return person(p)+'<div class="condition">'+combo(p)+'</div><div class="bigcount"><b>'+sum(t)+'</b>회</div>'+
 '<div class="bytype">'+types.map((s,k)=>'<div><small>'+s+'</small><strong>'+(p.allowed.includes(k)?t[k]+'회':'제외')+'</strong></div>').join('')+'</div>'+
 '<h3>근무한 날</h3><div class="minidates">'+dates.map(d=>'<span>'+d+'일</span>').join('')+'</div>'+
 '<a class="detail-action" href="'+(i===3?'Availability':i===4?'AllShifts':'Workers')+'.html?edit='+i+'">근무 조건 보기'+I('right')+'</a>';
}

const $=(s,r=document)=>r.querySelector(s), all=(s,r=document)=>Array.from(r.querySelectorAll(s));
const stage=$('.stage'),params=new URLSearchParams(location.search);
let pop,owner,edit;
function position(){
 const a=owner.getBoundingClientRect(),b=stage.getBoundingClientRect(),mid=a.top-b.top+a.height/2;
 const top=Math.max(16,Math.min((820-pop.offsetHeight)/2,mid-60,804-pop.offsetHeight));
 pop.style.top=top+'px';pop.style.left=(a.left-b.left-pop.offsetWidth-18)+'px';
 pop.style.setProperty('--origin',Math.round(mid-top)+'px')
}
function refresh(){
 const p=edit,shift=p.track;
 $('.summary',pop).textContent=combo(p);
 $('.cycle',pop).hidden=!p.alternate;
 for(const b of all('[data-shift]',pop))b.setAttribute('aria-pressed',p.allowed.includes(+b.dataset.shift));
 for(const b of all('.daybuttons button',pop)){
   const d=b.textContent,f=b.parentNode.dataset.mode==='fixed';
   b.setAttribute('aria-pressed',(f?p.fixed[shift]:p.days).includes(d));
   if(f)b.disabled=!p.fixed[shift].includes(d)&&(!p.days.includes(d)||!p.allowed.includes(shift)||'토일'.includes(d));
 }
 const mismatch=p.fixed.findIndex((s,i)=>s&&!p.allowed.includes(i));
 const error=!p.days?'요일을 하나 이상 선택하세요.':!p.allowed.length?'근무를 하나 이상 선택하세요.':p.alternate&&!p.start?'격주 시작일을 선택하세요.':
 mismatch!==-1?types[mismatch]+' 고정 담당을 확인하세요.':p.fixed.some(s=>[...s].some(d=>!p.days.includes(d)))?'고정 요일을 확인하세요.':'';
 $('.error',pop).hidden=!error;$('.error',pop).textContent=error;
 $('.apply-pop',pop).disabled=!!error;
 position()
}
function close(restore=true){
 if(!pop)return;
 owner.classList.remove('pop-active');owner.setAttribute('aria-expanded','false');
 pop.remove();pop=null;if(restore)owner.focus({preventScroll:true})
}
function open(i,initial=false){
 close(false);
 owner=$('[data-person="'+i+'"]');edit=structuredClone(people[i]);
 owner.setAttribute('aria-expanded','true');owner.classList.add('pop-active');
 if(!initial||!$('.weekday-pop')||Number(stage.dataset.open)!==i){
   $('.weekday-pop')?.remove();stage.insertAdjacentHTML('beforeend',popover(edit))
 }
 pop=$('.weekday-pop');refresh();
 if(!initial){
   if(document.body.className!=='keyboard'){
     const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
     pop.animate([{opacity:0,transform:reduced?'none':'scale(.95)'},{opacity:1,transform:'none'}],{duration:reduced?100:170,easing:'ease-out'})
   }
   $('.frequency input:checked',pop).focus({preventScroll:true})
 }
 pop.onchange=e=>{
   if(e.target.matches('select'))edit.track=+e.target.value;
   if(e.target.matches('.frequency input'))edit.alternate=all('.frequency input',pop)[1].checked;
   if(e.target.matches('.cycle input'))edit.start=e.target.value;
   refresh()
 };
 pop.onclick=e=>{
   const b=e.target.closest('button');if(!b)return;
   if(b.matches('.cancel-pop,.close-pop'))return close();
   if(b.matches('.apply-pop')){
     people[i]=edit;
     owner.closest('.gridrow').querySelector('.person').outerHTML=person(edit);
     owner.outerHTML=dayChip(edit,i);owner=$('[data-person="'+i+'"]');return close()
   }
   if(b.dataset.set)edit.days=b.dataset.set;
   if(b.closest('.daybuttons')){
     const f=b.parentNode.dataset.mode==='fixed',v=f?edit.fixed[edit.track]:edit.days;
     const next=[...days].filter(d=>v.includes(d)!==(d===b.textContent)).join('');
     if(f)edit.fixed[edit.track]=next;else edit.days=next
   }
   if(b.matches('.clear-fixed'))edit.fixed[edit.track]='';
   if(b.matches('.all-shifts'))edit.allowed=types.map((s,k)=>k);
   if(b.matches('[data-shift]')){
     const k=+b.dataset.shift;
     edit.allowed=edit.allowed.includes(k)?edit.allowed.filter(j=>j!==k):[...edit.allowed,k].sort((a,b)=>a-b);
     if(!edit.allowed.includes(edit.track)&&!edit.fixed[edit.track]&&edit.allowed.length){
       edit.track=edit.allowed[0];$('select',pop).value=edit.track
     }
   }
   refresh()
 }
}
function choose(i){
 all('.countrow').forEach(b=>b.setAttribute('aria-pressed',+b.dataset.worker===i));
 $('.detail').innerHTML=detail(i)
}
document.addEventListener('pointerdown',e=>{
 document.body.className='pointer';
 if(pop&&!pop.contains(e.target)&&!owner.contains(e.target))close(false)
});
document.addEventListener('click',e=>{
 const chip=e.target.closest('.wchip'),button=e.target.closest('.countrow');
 if(chip){if(pop&&chip===owner)close();else open(+chip.dataset.person)}
 if(button)choose(+button.dataset.worker)
});
document.addEventListener('keydown',e=>{
 document.body.className='keyboard';if(!pop)return;
 if(e.key==='Escape')close();
 if(e.key==='Tab'&&pop){
  const items=all('button:enabled,select,input:not([type=radio]),input:checked',pop).filter(b=>b.offsetHeight),i=items.indexOf(document.activeElement);
  if(i===-1||(!e.shiftKey&&i===items.length-1)||(e.shiftKey&&i===0)){e.preventDefault();items[e.shiftKey?items.length-1:0].focus()}
 }
});
if(stage){
 const index=Number(params.get('edit')??stage.dataset.open);
 if(people[index])open(index,true)
}
if($('.detail')&&params.has('worker')&&people[+params.get('worker')])choose(+params.get('worker'));
})();
