from pathlib import Path
import subprocess,zipfile,hashlib
root=Path(__file__).resolve().parents[1]
exe=root/'artifacts/MicMute.exe'
result=root/'artifacts/smoke-result.txt'
previous=result.stat().st_mtime_ns
run=subprocess.run([str(exe),'--smoke-test'],cwd=root,timeout=45)
assert run.returncode==0,run.returncode
assert result.stat().st_mtime_ns>previous,'Portable did not execute smoke test'
assert result.read_text().startswith('PASS:'),result.read_text()
with zipfile.ZipFile(root/'artifacts/MicMute-Portable.zip') as z:
 assert z.testzip() is None
 assert hashlib.sha256(z.read('MicMute.exe')).digest()==hashlib.sha256(exe.read_bytes()).digest()
print('PASS: self-contained EXE startup/background/reopen/shutdown without dotnet host')
print('PASS: portable ZIP integrity and executable hash match')
