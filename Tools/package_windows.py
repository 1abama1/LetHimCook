"""Bundle the complete non-development Windows build, then verify a fresh extraction."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
from hashlib import sha256
import sys
import re
import tempfile

root = Path(__file__).resolve().parents[1]
source = root / "Builds/Windows/LetHimCook-Demo"
report = (root / "Logs/windows-demo-build-report.txt").read_text(encoding="utf-8-sig")
if "Succeeded" not in report or not re.search(r'Errors: 0\b', report):
    sys.exit("Successful Windows build report required.")
required = ["LetHimCook.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
            "LetHimCook_Data/globalgamemanagers", "LetHimCook_Data/Managed/Assembly-CSharp.dll",
            "LetHimCook_Data/level0", "LetHimCook_Data/level1", "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll"]
for name in required:
    if not (source / name).is_file():
        sys.exit(f"Missing runtime file {name}")
assembly = (source / required[4]).read_bytes()
for marker in [b"DemoDebugPanel", b"DebugSetDay", b"DebugSpawn"]:
    if marker in assembly:
        sys.exit(f"Development control in player: {marker!r}")
if b"FrameReport" not in assembly:
    sys.exit("Windows measurements missing")
archive = root / "Builds/Windows/LetHimCook-Win64-Candidate.zip"
folder = "LetHimCook"
files = [p for p in sorted(source.rglob("*")) if p.is_file()
         and p.suffix.lower() not in {".pdb", ".mdb"}
         and not any("donotship" in part.lower() or "backupthisfolder" in part.lower() for part in p.parts)]
with ZipFile(archive, "w", compression=ZIP_DEFLATED, compresslevel=4) as z:
    for p in files:
        z.write(p, f"{folder}/{p.relative_to(source).as_posix()}")
    z.write(root/"Tools/PLAY.txt", folder+"/PLAY.txt")
    z.write(root/"ASSET_CREDITS.md", folder+"/CREDITS.md")
    for p in (root/"Assets/TextMesh Pro").rglob("*.txt"):
        if "Fonts" in p.parts:
            z.write(p, f"{folder}/Notices/{p.name}")
out = Path(tempfile.mkdtemp(prefix="Smoke-",dir=archive.parent))
with ZipFile(archive) as z:
    if z.testzip() is not None:
        sys.exit("CRC failure")
    z.extractall(out)
for p in files:
    if sha256(p.read_bytes()).digest() != sha256((out/folder/p.relative_to(source)).read_bytes()).digest():
        sys.exit(f"Runtime verification failed for {p.name}")
digest = sha256(archive.read_bytes()).hexdigest()
archive.with_suffix(".zip.sha256").write_text(f"{digest}  {archive.name}\n", encoding="ascii")
print(f"{archive.name} {archive.stat().st_size} bytes {len(files)} player files verified\n{digest}\n{out/folder/'LetHimCook.exe'}")
