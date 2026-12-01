"""Prepare a source-only archive for GitHub upload, never including build caches."""
from pathlib import Path
import zipfile
root = Path(__file__).resolve().parents[1]
output = root / 'artifacts' / 'MicMute-Source.zip'
exclude = {'bin', 'obj', '.vs', '.git', '.sharrowkin', '__pycache__'}
files = []
for name in ['.github', 'src', 'tests', 'tools', 'installer', 'docs']:
    for path in (root / name).rglob('*'):
        rel = path.relative_to(root)
        if path.is_file() and not any(part in exclude for part in rel.parts) and path.suffix not in {'.exe', '.zip', '.pdb', '.user', '.pyc'}:
            files.append(path)
files += [root / name for name in ['.gitignore', 'README.md', 'ARCHITECTURE.md']]
output.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(output, 'w', zipfile.ZIP_DEFLATED) as archive:
    for path in sorted(files):
        archive.write(path, path.relative_to(root).as_posix())
with zipfile.ZipFile(output) as archive:
    assert archive.testzip() is None
    assert '.github/workflows/release.yml' in archive.namelist()
    assert 'src/MicMute/MicMute.csproj' in archive.namelist()
    assert not any(set(Path(name).parts) & exclude for name in archive.namelist())
print(f'PASS: source-only archive, {len(files)} files, {output.stat().st_size} bytes: {output}')
