"""Build RealityCheck and make the release zip: python tools/pack.py

The version comes from [BepInPlugin] in Plugin.cs. An existing or signed zip is never overwritten:
the signature covers exactly that file.
"""
import re
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / "src/RealityCheck"
DLL = SRC / "bin/Release/netstandard2.1/realitycheck.dll"
FOLDER = "BepInEx/plugins/RealityCheck/"

version = re.search(r'Version = "([^"]+)"', (SRC / "Plugin.cs").read_text(encoding="utf-8-sig")).group(1)
if f"<Version>{version}</Version>" not in (SRC / "RealityCheck.csproj").read_text(encoding="utf-8-sig"):
    sys.exit(f"The version in RealityCheck.csproj is not {version}")
target = ROOT / f"dist/LethalFantasy-RealityCheck-{version}.zip"
if target.exists() or target.with_name(target.name + ".sig").exists():
    sys.exit(f"{target} (or its .sig) exists already: raise the version, or delete an unsigned one yourself")

subprocess.run(["dotnet", "build", str(SRC / "RealityCheck.csproj"), "-c", "Release", "--no-incremental"], check=True)
target.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(target, "x", zipfile.ZIP_DEFLATED) as z:
    z.write(DLL, FOLDER + "realitycheck.dll")
    z.write(SRC / "game-versions.txt", FOLDER + "game-versions.txt")
with zipfile.ZipFile(target) as z:
    names = sorted(z.namelist())
if names != [FOLDER + "game-versions.txt", FOLDER + "realitycheck.dll"]:
    target.unlink()
    sys.exit(f"Something else got into the zip: {names}")
print(target)
