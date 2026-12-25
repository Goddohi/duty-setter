"""Independent OOXML/PDF checks for the real Step 6 F-OWN export; strict isolation stays mandatory."""
import sys,json
from pathlib import Path
from datetime import datetime
from openpyxl import load_workbook
import pypdfium2 as pdfium
from pypdf import PdfReader
from pypdf.generic import ContentStream
root=Path(sys.argv[1]); installed=Path(sys.argv[2]).resolve()
names=['김하늘','박지훈','이서연','최유진','정하늘']
weekday={1:0,2:2,3:2,4:3,7:4,8:0,9:1,10:2,11:3,14:4,15:0,16:1,17:2,18:3,21:4,22:0,23:1,24:2,28:3,29:4,30:0,31:1}
extended=(root/'golden-extended.flag').exists()
if extended:
 weekday={1:1,2:2,4:2,7:3,8:4,9:0,10:1,11:2,14:3,15:4,16:0,17:1,18:2,21:3,22:4,23:0,28:1,29:2,30:3,31:4}
 snapshot=json.loads((root/'confirmed.json').read_text(encoding='utf-8'))
 assert len(snapshot['cells'])==25
 assert snapshot['snapshot']['settings']['workers'][2]['employmentStart']=='2026-12-03'
 assert any(e['date']=='2026-12-24' and e['kind']==1 for e in snapshot['snapshot']['settings']['dateExceptions'])
 assert any(r['params'].get('$type')=='WorkRelationParams' and r['params']['from']=='2026-12-01' and r['params']['to']=='2026-12-01' for r in snapshot['snapshot']['settings']['rules'])
 debt=snapshot['snapshot']['openingPositions']['queueDeferred']['000007d1-0000-0000-0000-000000000000']
 assert debt==[{'workerId':'00000002-0000-0000-0000-000000000000','firstSkippedDate':'2026-11-30','queueIndexAtSkip':1}]
 assert any(e['date']=='2026-12-01' and e['workerId']=='00000002-0000-0000-0000-000000000000' and e['kind']==1 for e in snapshot['turnEvents'])
saturday={5:3,12:4,19:0,26:1}
expected={d:(names[i],'평일당직','평','FFCDE8FA') for d,i in weekday.items()}
expected.update({d:(names[i],'토요일당직','토','FFDCEBDE') for d,i in saturday.items()})
for prefix in ['한글','사람별']:
 wb=load_workbook(root/f'{prefix}-근무표.xlsx'); assert wb.sheetnames==['달력형','사람별']
 cal=wb['달력형']; per=wb['사람별']
 assert cal['A1'].value==per['A1'].value=='2026년 12월 근무표'
 assert cal['A2'].value==per['A2'].value=='확정됨'
 dates={c.value.day:(c.row,c.column) for row in cal for c in row if isinstance(c.value,datetime)}
 assert set(dates)==set(range(1,32))
 for day,(name,shift,label,color) in expected.items():
  r,c=dates[day]; entry=cal.cell(r+1,c)
  assert entry.value==name+'\n'+shift,(day,entry.value)
  assert entry.fill.fgColor.rgb==color,(day,entry.fill.fgColor.rgb)
 for day in ([6,13,20,24,25,27] if extended else [6,13,20,25,27]):
  r,c=dates[day]; assert '근무 없음' in cal.cell(r+1,c).value
  assert cal.cell(r+1,c).fill.fgColor.rgb=='FFF5F6F8'
 person_rows=[per.cell(r,1).value.split('\n',1) for r in range(4,9)]
 assert [row[0] for row in person_rows]==names
 notes={i:row[1] for i,row in enumerate(person_rows) if len(row)==2}
 assert notes==({2:'12/3~ 입사'} if extended else {}),notes
 if extended:
  r,c=dates[3];assert cal.cell(r+1,c).value=='미배정\n평일당직'
  assert per.cell(9,1).value=='미배정' and per.cell(9,4).value=='평'
 for day in range(1,32):
  assert per.cell(3,day+1).value==datetime(2026,12,day)
  for i,name in enumerate(names):
   cell=per.cell(4+i,day+1)
   if day in expected and expected[day][0]==name:
    assert cell.value==expected[day][2] and cell.fill.fgColor.rgb==expected[day][3]
   else: assert cell.value is None
 for sheet in wb:
  assert all(c.font.name=='맑은 고딕' for row in sheet for c in row if c.value is not None)
  assert sheet.sheet_properties.pageSetUpPr.fitToPage
  assert (sheet.page_setup.fitToWidth if sheet.page_setup.fitToWidth is not None else 1)==1
  assert (sheet.page_setup.fitToHeight if sheet.page_setup.fitToHeight is not None else 1)==1
  assert sheet.page_setup.orientation=='landscape' and int(sheet.page_setup.paperSize)==9
  assert '변경된' not in ''.join(str(c.value) for row in sheet for c in row if c.value)
  assert abs(sheet.page_margins.left-10/25.4)<.001
 reader=PdfReader(root/f'{prefix}-근무표.pdf')
 if prefix=='사람별' and extended:
  person_text=''.join(page.extract_text() for page in reader.pages)
  assert '12/3~입사' in ''.join(person_text.split())
 data=(root/f'{prefix}-근무표.pdf').read_bytes(); assert b'/FontFile2' in data and b'/ToUnicode' in data
 rgb=[]
 for page in reader.pages:
  for ref in page['/Resources']['/Font'].values():
   font=ref.get_object()
   desc=font['/DescendantFonts'][0].get_object()['/FontDescriptor'] if '/DescendantFonts' in font else font['/FontDescriptor']
   assert len(desc['/FontFile2'].get_data())>1000
  rgb += [tuple(float(x) for x in operands) for operands,op in ContentStream(page.get_contents(),reader).operations if op==b'rg']
 for color in [(205/255,232/255,250/255),(220/255,235/255,222/255)]:
  assert any(all(abs(a-b)<.001 for a,b in zip(color,c)) for c in rgb),color
 pdf=pdfium.PdfDocument(root/f'{prefix}-근무표.pdf')
 for i in range(len(pdf)):
  pdf[i].render(scale=1.5).to_pil().save(root/(('pdf-preview' if prefix=='한글' else 'person-pdf-preview')+f'-{i+1}.png'))
 if prefix=='한글': pdf[0].render(scale=1.5).to_pil().save(root/'pdf-preview.png')
 print(f'PASS {prefix}: independent xlsx names/dates/colors/font/paper/fit/margins + PDF embedded fonts/colors; {len(pdf)} rendered pages')
if (root/'observations.json').exists():
 obs=json.loads((root/'observations.json').read_text(encoding='utf-8'))
 assert obs['previewLoaded'] and obs['canceled'] and obs['uiThread']==obs['returnThread']!=obs['workerThread']
 assert len(obs['intervals'])>=10 and max(obs['intervals'])<200 and obs['cancelMs']<1000
 if 'cancelSearchNodes' in obs:
  assert obs['cancelSearchNodes']>=1 and obs['cancelStatus']=='CANCELLED'
  assert not obs['cancelDraftProduced'] and not obs['completedBeforeCancel']
  assert 0<=obs['cancelRequestedAtMs']<=obs['cancelCompletedAtMs']
 for a in obs['assemblies']: assert Path(a).resolve().is_relative_to(installed),a
 assert not any('pdfpig' in p.name.lower() or 'flaui' in p.name.lower() for p in installed.rglob('*'))
 system=Path('C:/Windows').resolve()
 host=[m for m in obs['modules'] if not Path(m).resolve().is_relative_to(installed) and not Path(m).resolve().is_relative_to(system)]
 print(f"PASS packaged UI/worker/return, Dispatcher max={max(obs['intervals']):.3f}ms cancel={obs['cancelMs']:.3f}ms; managed assemblies inside installation")
 if host:
  print('HOST MODULES outside install/Windows:',*host,sep='\n')
  assert '--allow-host-modules' in sys.argv,'Strict module isolation failed; --allow-host-modules is diagnostic, never a strict PASS'
