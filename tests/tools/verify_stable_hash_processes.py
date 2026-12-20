"""Compare actual FNV-1a outputs produced by two separate .NET test processes."""
from pathlib import Path
import subprocess
import xml.etree.ElementTree as E
root=Path(__file__).resolve().parents[2]
outputs=[]
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
for i in (1,2):
 directory=root/f'artifacts/step2/hash-process-{i}'
 result=subprocess.run(['dotnet','test','tests/DutySetter.Domain.Tests','-c','Release','--no-build','--filter','FullyQualifiedName~StableHashTests','--logger','trx;LogFileName=hash.trx','--results-directory',str(directory)],cwd=root,capture_output=True)
 assert result.returncode==0,result.stdout.decode(errors='replace')
 tree=E.parse(directory/'hash.trx')
 values=sorted(t.text.strip() for t in tree.findall('.//t:UnitTestResult/t:Output/t:StdOut',ns) if t.text and t.text.startswith('HASH '))
 assert len(values)==3,values
 outputs.append(values)
assert outputs[0]==outputs[1],outputs
print('PASS 3 actual stable hash vectors match in 2 separate .NET processes')
