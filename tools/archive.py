from pathlib import Path
import shutil,zipfile
root=Path(__file__).resolve().parents[1]
out=root/'artifacts'
shutil.copy2(out/'publish/MicMute.exe',out/'MicMute.exe')
shutil.copy2(root/'README.md',out/'publish/README.md')
with zipfile.ZipFile(out/'MicMute-Portable.zip','w',zipfile.ZIP_DEFLATED) as z:
 for p in (out/'publish').iterdir():
  if p.is_file() and p.suffix!='.pdb':z.write(p,p.name)
for p in out.iterdir():
 if p.is_file():print(p.name,p.stat().st_size)
