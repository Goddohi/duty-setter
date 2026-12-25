// 정적 시안의 시각 피드백만 시연한다. 변경 내용은 저장하지 않는다.
(() => {
  const doc = document, body = doc.body
  const all = (selector, root = doc) => [...root.querySelectorAll(selector)]
  let current, tooltipTimer, recent = 0, closeTimer, returnTo
  const keyboard = () => body.classList.contains('keyboard')
  const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches
  function mode(name) {
    body.classList.remove('pointer', 'keyboard')
    body.classList.add(name)
  }
  function dismiss(restore = false) {
    clearTimeout(tooltipTimer)
    if (!current) return
    const {box, target} = current
    current = null
    if (box.matches('.hint')) {
      recent = performance.now() + 350
      target.removeAttribute('aria-describedby')
    } else {
      target.setAttribute('aria-expanded','false')
      if (restore) target.focus({preventScroll:true})
    }
    box.inert = true
    box.classList.remove('open')
    if (keyboard() || box.classList.contains('instant')) box.remove()
    else setTimeout(() => box.remove(), 170)
  }
  doc.addEventListener('pointerdown', event => {
    mode('pointer')
    clearTimeout(tooltipTimer)
    if (current && !current.box.contains(event.target) && !current.target.contains(event.target)) dismiss()
  }, true)
  doc.addEventListener('keydown', event => {
    mode('keyboard')
    if (event.key === 'Escape') {
      event.preventDefault()
      if (current) dismiss(true)
      else if (shade?.classList.contains('open')) hideModal()
    }
    if (event.key === 'Tab' && current) dismiss(true)
  }, true)
  function show(target, type, content, instant = false) {
    if (current?.target === target) { dismiss(true); return }
    dismiss()
    const box = doc.createElement('div')
    box.className = 'floating ' + type + (instant ? ' instant' : '')
    box.append(content)
    body.append(box)
    current = {target,box}
    const anchor = target.closest('.field') || target
    const rect = anchor.getBoundingClientRect()
    if (type === 'menu') {
      box.style.minWidth = rect.width + 'px'
      box.setAttribute('role','listbox')
      box.setAttribute('aria-label',target.getAttribute('aria-label'))
    }
    if (type === 'hint') {
      box.setAttribute('role','tooltip')
      box.id = 'help-' + Math.round(performance.now())
      target.setAttribute('aria-describedby',box.id)
    } else target.setAttribute('aria-expanded','true')
    const w = box.offsetWidth, h = box.offsetHeight
    const top = rect.bottom + h + 12 > innerHeight && rect.top > h + 8
    const control = target.getBoundingClientRect()
    const mid = (control.left + control.right) / 2
    const x = Math.max(8, Math.min(innerWidth-w-8, type==='hint' ? mid-w/2 : type==='menu' ? rect.left : rect.right-w))
    const y = top ? rect.top - h - 6 : rect.bottom + 6
    Object.assign(box.style, {left: Math.round(x)+'px', top: Math.round(y)+'px',
      transformOrigin: Math.min(w,Math.max(0,mid-x))+'px '+(top?'100%':'0%')})
    box.getBoundingClientRect()
    box.classList.add('open')
    if (type !== 'hint') {
      const options = all('button',box)
      const active = box.querySelector('[aria-selected=true],.on') || options[0]
      active?.focus({preventScroll:true})
      box.onkeydown = e => {
        const step = {ArrowUp:type==='menu'?-1:-7,ArrowDown:type==='menu'?1:7,ArrowRight:1,ArrowLeft:-1}[e.key]
        if (!step) return
        e.preventDefault()
        options[Math.max(0,Math.min(options.length-1,options.indexOf(doc.activeElement)+step))].focus({preventScroll:true})
      }
    }
  }
  addEventListener('resize',()=>dismiss())
  addEventListener('scroll',()=>dismiss(),true)
  all('.field:has(select)').forEach(field => {
    const select = field.querySelector('select')
    const trigger = doc.createElement('button')
    trigger.className = 'dropTrigger'
    trigger.setAttribute('aria-haspopup','listbox')
    trigger.setAttribute('aria-expanded','false')
    trigger.setAttribute('aria-label',select.getAttribute('aria-label'))
    trigger.append(select.value, field.querySelector('i'))
    select.replaceWith(trigger)
    trigger.onclick = e => {
      e.preventDefault()
      const items = doc.createDocumentFragment()
      for (const option of select.options) {
        const item = doc.createElement('button')
        item.setAttribute('role','option')
        item.textContent = option.text
        item.setAttribute('aria-selected',option.selected)
        item.onclick = () => {
          select.value = option.value
          trigger.firstChild.data = option.text
          trigger.setAttribute('aria-label',option.text)
          dismiss(true)
        }
        items.append(item)
      }
      show(trigger,'menu',items)
    }
  })
  all('.field:has(input) i').forEach(icon => {
    const field = icon.closest('label'), input = field.querySelector('input')
    const trigger = doc.createElement('button')
    trigger.className = 'calendarTrigger'
    trigger.setAttribute('aria-label','날짜 선택')
    trigger.setAttribute('aria-expanded','false')
    icon.replaceWith(trigger)
    trigger.append(icon)
    trigger.onclick = e => {
      e.preventDefault()
      const parts = input.value.split('-').map(Number)
      const [y,m,d] = parts.length===3 && parts[1]>=1 && parts[1]<=12 ? parts : [2026,12,0]
      const panel = doc.createElement('div'), title = doc.createElement('strong'), days = doc.createElement('div')
      title.textContent = y+'년 '+m+'월'
      days.className = 'mini'
      panel.append(title,days)
      for (const w of '일월화수목금토') {
        const el = doc.createElement('span')
        el.textContent = w
        days.append(el)
      }
      for (let i=0;i<new Date(y,m-1,1).getDay();i++) days.append(doc.createElement('span'))
      for (let i=1;i<=new Date(y,m,0).getDate();i++) {
        const el = doc.createElement('button')
        el.textContent = i
        if (i===d) el.className = 'on'
        el.onclick = () => {
          input.value = [y,m,i].map(x=>String(x).padStart(2,'0')).join('-')
          dismiss(true)
        }
        days.append(el)
      }
      show(trigger,'dates-popup',panel)
    }
  })
  all('.help,.trash,.pager .square').forEach(target => {
    const text = target.title || target.getAttribute('aria-label')
    target.removeAttribute('title')
    const hint = instant => {
      if (!current) show(target,'hint',doc.createTextNode(text),instant)
    }
    target.onpointerenter = () => {
      if (performance.now()<recent) hint(true)
      else tooltipTimer = setTimeout(()=>hint(false),450)
    }
    target.onfocus = () => { if (keyboard()) hint(true) }
    target.onpointerleave = target.onblur = () => {
      clearTimeout(tooltipTimer)
      if (current?.target===target) dismiss()
    }
  })
  const shade = doc.querySelector('.shade')
  if (!shade) return
  const behind = shade.previousElementSibling
  shade.addEventListener('keydown', event => {
    if (event.key !== 'Tab' || current) return
    const el = all('button, a[href], input:not([type=radio]), input[type=radio]:checked',shade)
    if (event.shiftKey && doc.activeElement === el[0]) {event.preventDefault(); el.at(-1).focus()}
    else if (!event.shiftKey && doc.activeElement === el.at(-1)) {event.preventDefault(); el[0].focus()}
  })
  function showModal(source) {
    dismiss()
    clearTimeout(closeTimer)
    returnTo = source
    behind.inert = true
    shade.hidden = false
    shade.getBoundingClientRect()
    shade.classList.add('open')
    shade.querySelector('.choice input:checked').focus({preventScroll:true})
  }
  function hideModal() {
    dismiss()
    shade.classList.remove('open')
    const finish = () => {
      shade.hidden = true
      behind.inert = false
      if (returnTo) returnTo.focus({preventScroll:true})
      else location.href = 'Workers.html'
    }
    if (keyboard()) finish()
    else closeTimer = setTimeout(finish,reduced()?100:200)
  }
  const opener = behind.querySelector('a.together')
  opener.onclick = e => {e.preventDefault();showModal(opener)}
  shade.querySelector('.actions a').onclick = e => {e.preventDefault();hideModal()}
  if (!shade.hidden) {
    shade.classList.add('instant','open')
    requestAnimationFrame(()=>requestAnimationFrame(()=>shade.classList.remove('instant')))
  }
})()
