"""Download verified official compiler in portable mode, confined to project."""
from pathlib import Path
import urllib.request,hashlib,subprocess
root=Path(__file__).resolve().parents[1]
cache=root/'.sharrowkin'/'inno'
cache.mkdir(parents=True,exist_ok=True)
setup=cache/'innosetup-7.1.1-x64.exe'
url='https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe'
expected='8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0'
if not setup.exists():
 with urllib.request.urlopen(url,timeout=60) as response: setup.write_bytes(response.read())
assert hashlib.sha256(setup.read_bytes()).hexdigest()==expected,'Compiler download hash mismatch'
compiler=cache/'portable'/'ISCC.exe'
if not compiler.exists():
 subprocess.run([str(setup),'/PORTABLE=1','/CURRENTUSER','/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-',f'/DIR={cache / "portable"}','/NOICONS','/TASKS='],check=True,timeout=120)
assert compiler.exists(),'Portable compiler missing'
subprocess.run([str(compiler),str(root/'installer/MicMute.iss')],cwd=root,check=True,timeout=300)
output=root/'artifacts/MicMute-Setup.exe'
assert output.exists() and output.stat().st_size>1000000
print('PASS: branded installer compiled:',output.name,output.stat().st_size,'bytes')
