from pathlib import Path
import xml.etree.ElementTree as E
root=Path(__file__).resolve().parents[2]
allowed={'Domain':set(),'Engine':{'Domain'},'Storage':{'Domain'},'Output':{'Domain'},'App':{'Domain','Engine','Storage','Output'}}
for name, refs in allowed.items():
 p=root/f'src/DutySetter.{name}/DutySetter.{name}.csproj'; tree=E.parse(p)
 actual={Path(n.attrib['Include']).stem.removeprefix('DutySetter.') for n in tree.findall('.//ProjectReference')}
 assert actual==refs,(name,actual)
 if name in ('Domain','Engine'):
  assert tree.find('.//AdditionalFiles') is not None
  assert any(n.attrib['Include']=='Microsoft.CodeAnalysis.BannedApiAnalyzers' and n.attrib.get('PrivateAssets')=='all' for n in tree.findall('.//PackageReference'))
print('PASS architecture reference allow-list and pure-project analyzers')
for name,refs in {'TestFixtures':{'Domain'},'Domain.Tests':{'Domain','TestFixtures'},'Engine.Tests':{'Domain','Engine','TestFixtures'},'Storage.Tests':{'Domain','Storage','TestFixtures'},'Output.Tests':{'Domain','Output','TestFixtures'},'App.UiTests':{'Domain','App','Storage','TestFixtures'}}.items():
 p=root/f'tests/DutySetter.{name}/DutySetter.{name}.csproj'
 if p.exists():
  actual={Path(n.attrib['Include']).stem.removeprefix('DutySetter.') for n in E.parse(p).findall('.//ProjectReference')}
  assert actual==refs,(name,actual)
print('PASS domain test/fixture reference allow-list')
