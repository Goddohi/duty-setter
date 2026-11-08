import sys, json
from pathlib import Path
from openpyxl import load_workbook
import pypdfium2 as pdfium
from pypdf import PdfReader
root=Path(sys.argv[1]); installed=Path(sys.argv[2]).resolve()
wb=load_workbook(root/'한글-근무표.xlsx'); s=wb['한글 샘플']
assert list(s.values)==[('날짜','근무자','근무 유형'),('2026-12-01','김하늘','평일당직'),('2026-12-05','최경태','토요일당직')]
assert all(c.font.name=='맑은 고딕' for row in s for c in row)
assert s['A1'].fill.fgColor.rgb=='FFADD8E6'
# OOXML defaults both fit dimensions to 1 when the attributes are omitted.
assert (s.page_setup.fitToWidth if s.page_setup.fitToWidth is not None else 1)==1
assert (s.page_setup.fitToHeight if s.page_setup.fitToHeight is not None else 1)==1
assert s.sheet_properties.pageSetUpPr.fitToPage
obs=json.loads((root/'observations.json').read_text(encoding='utf-8'))
assert obs['previewLoaded'] and obs['canceled']
assert obs['uiThread']==obs['returnThread']!=obs['workerThread']
assert len(obs['intervals'])>=10 and max(obs['intervals'])<200, obs['intervals']
assert obs['cancelMs']<1000
for a in obs['assemblies']:
 assert Path(a).resolve().is_relative_to(installed), a
system=Path('C:/Windows').resolve()
host_modules=[m for m in obs['modules'] if not Path(m).resolve().is_relative_to(installed) and not Path(m).resolve().is_relative_to(system)]
assert not any('pdfpig' in p.name.lower() or 'flaui' in p.name.lower() for p in installed.rglob('*'))
pdf=pdfium.PdfDocument(root/'한글-근무표.pdf'); assert len(pdf)==1
pdf[0].render(scale=1.5).to_pil().save(root/'pdf-preview.png')
data=(root/'한글-근무표.pdf').read_bytes()
assert b'/FontFile2' in data and b'/ToUnicode' in data and b'Malgun' in data
fonts=PdfReader(root/'한글-근무표.pdf').pages[0]['/Resources']['/Font']
for ref in fonts.values():
 font=ref.get_object()
 if '/DescendantFonts' in font:
  desc=font['/DescendantFonts'][0].get_object()['/FontDescriptor']
  assert len(desc['/FontFile2'].get_data())>1000
 else:
  assert len(font['/FontDescriptor']['/FontFile2'].get_data())>1000
print(f"PASS xlsx/font/fill/page setup; UI ticks={len(obs['intervals'])}, max={max(obs['intervals']):.2f}ms, cancel={obs['cancelMs']:.2f}ms; installed managed assemblies; embedded PDF font; PNG rendered")
if host_modules:
 print('HOST MODULES outside install/Windows:', *host_modules, sep='\n')
 assert '--allow-host-modules' in sys.argv, 'Strict module isolation failed (host-injected modules); rerun with --allow-host-modules only to inspect remaining checks'
