"""Run after publish; copy package license evidence into the shipping folder."""
from pathlib import Path
import argparse
import json
root=Path(__file__).resolve().parents[2]
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--publish-dir', type=Path, default=root/'publish/win-x64')
publish=parser.parse_args().publish_dir
assets=json.loads((root/'src/DutySetter.App/obj/project.assets.json').read_text(encoding='utf-8'))
package_roots=[Path(folder) for folder in assets['packageFolders']]

def package_folder(name,version):
 for package_root in package_roots:
  folder=package_root/name.lower()/version
  if folder.is_dir(): return folder
 raise FileNotFoundError(f'NuGet package missing: {name}/{version}')

config=json.loads((publish/'DutySetter.App.runtimeconfig.json').read_text(encoding='utf-8'))
out=publish/'licenses'; out.mkdir(parents=True,exist_ok=True)
for key,info in sorted(assets['libraries'].items()):
 if info['type']!='package': continue
 name,version=key.split('/'); folder=package_folder(name,version)
 nuspec=next(folder.glob('*.nuspec'))
 (out/f'{name}-{version}.nuspec').write_bytes(nuspec.read_bytes())
 for f in folder.rglob('*'):
  if f.is_file() and any(x in f.name.lower() for x in ['license','notice','copying']) and f.suffix.lower() not in ['.dll','.xml']:
   (out/f'{name}-{version}-{f.name}').write_bytes(f.read_bytes())
(publish/'THIRD-PARTY-NOTICES.md').write_bytes((root/'THIRD-PARTY-NOTICES.md').read_bytes())
for framework in config['runtimeOptions'].get('includedFrameworks',[]):
 name={'Microsoft.NETCore.App':'microsoft.netcore.app.runtime.win-x64','Microsoft.WindowsDesktop.App':'microsoft.windowsdesktop.app.runtime.win-x64'}.get(framework['name'])
 if not name: continue
 folder=package_folder(name,framework['version'])
 for f in folder.glob('*'):
  if f.is_file() and ('license' in f.name.lower() or 'notice' in f.name.lower()):
   (out/f'{name}-{f.name}').write_bytes(f.read_bytes())
print('Copied nuspec/license evidence and THIRD-PARTY-NOTICES.md')
