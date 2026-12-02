"""Package compiled SpawnMarkers files for installation under game/csgo."""
import argparse,hashlib,zipfile
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('build',type=Path);p.add_argument('--output',type=Path,default=Path('dist/SpawnMarkers.zip'));a=p.parse_args()
files=[a.build/name for name in ('SpawnMarkers.dll','SpawnMarkers.deps.json')]
if not files[0].is_file():raise SystemExit('Missing SpawnMarkers.dll')
a.output.parent.mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile(a.output,'w',zipfile.ZIP_DEFLATED) as z:
 for f in files:
  if f.is_file():z.write(f,'addons/counterstrikesharp/plugins/SpawnMarkers/'+f.name)
digest=hashlib.sha256(a.output.read_bytes()).hexdigest()
a.output.with_suffix('.zip.sha256').write_text(f'{digest}  {a.output.name}\n')
print(a.output,digest)
