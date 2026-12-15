"""Byte determinism of the actual generator in separate .NET test processes."""
from pathlib import Path
import subprocess,base64
import xml.etree.ElementTree as E
root=Path(__file__).resolve().parents[2]
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
results=[]
for number in (1,2):
 directory=root/f'artifacts/step3/process-{number}'
 result=subprocess.run(['dotnet','test','tests/DutySetter.Engine.Tests','-c','Release','--no-build','--filter','FullyQualifiedName~T21_CrossProcess','--logger','trx;LogFileName=process.trx','--results-directory',str(directory)],cwd=root,capture_output=True)
 assert result.returncode==0,result.stdout.decode(errors='replace')
 tree=E.parse(directory/'process.trx')
 lines=[line for out in tree.findall('.//t:UnitTestResult/t:Output/t:StdOut',ns) for line in (out.text or '').splitlines() if line.startswith(('ENGINE_BYTES ','DEFAULT_BYTES ','SHARED_BYTES '))]
 assert len(lines)==3,lines
 results.append({line.split(' ',1)[0]:base64.b64decode(line.split(' ',1)[1]) for line in lines})
assert results[0]==results[1]
for name,value in sorted(results[0].items()):
 print(f'PASS {name}: actual generated DraftRoster bytes match in 2 separate .NET processes ({len(value)} bytes)')
