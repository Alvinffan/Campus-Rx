#!/usr/bin/env python3
"""Type-check the project's C# without the Unity editor (when it is busy, in play mode or asleep).

Reads the Unity-generated CampusRx.Runtime.csproj / CampusRx.Editor.csproj for references and defines,
globs the .cs files of each assembly folder (so new files count even before Unity regenerates the csproj)
and runs Unity's bundled Roslyn compiler. Output goes to Temp/OfflineCompile/. Prints errors and
"OFFLINE COMPILE: OK" or "OFFLINE COMPILE: FAILED".

Usage: python3 Tools/claude/offline_compile.py
"""
import glob
import os
import re
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
UNITY = "/Applications/Unity/Hub/Editor/6000.7.1f1/Unity.app/Contents/Resources/Scripting/DotNetSdk"
OUT = os.path.join(ROOT, "Temp", "OfflineCompile")

ASSEMBLIES = [
    ("CampusRx.Runtime", "Assets/_Project/Scripts"),
    ("CampusRx.Editor", "Assets/_Project/Editor"),
]


def csc_path():
    found = sorted(glob.glob(os.path.join(UNITY, "sdk", "*", "Roslyn", "bincore", "csc.dll")))
    if not found:
        sys.exit("csc.dll not found under " + UNITY)
    return found[-1]


def read_csproj(name):
    with open(os.path.join(ROOT, name + ".csproj"), encoding="utf-8-sig") as f:
        text = f.read()
    refs = re.findall(r"<HintPath>(.*?)</HintPath>", text)
    defines = re.search(r"<DefineConstants>(.*?)</DefineConstants>", text).group(1)
    lang = re.search(r"<LangVersion>(.*?)</LangVersion>", text)
    return refs, defines, lang.group(1) if lang else "9.0"


def main():
    os.makedirs(OUT, exist_ok=True)
    csc = csc_path()
    dotnet = os.path.join(UNITY, "dotnet")
    built = {}
    ok = True
    for name, folder in ASSEMBLIES:
        refs, defines, lang = read_csproj(name)
        # Our own assemblies: use the freshly built ones instead of Library/ScriptAssemblies.
        refs = [r for r in refs if os.path.splitext(os.path.basename(r))[0] not in dict(ASSEMBLIES)]
        refs += list(built.values())
        files = sorted(glob.glob(os.path.join(ROOT, folder, "**", "*.cs"), recursive=True))
        out = os.path.join(OUT, name + ".dll")
        rsp = os.path.join(OUT, name + ".rsp")
        with open(rsp, "w", encoding="utf-8") as f:
            f.write("-nologo\n-target:library\n-nostdlib+\n-noconfig\n-unsafe+\n-nowarn:0169,0649,0414,CS8632\n")
            f.write(f"-langversion:{lang}\n-define:{defines}\n-out:\"{out}\"\n")
            for r in refs:
                path = r if os.path.isabs(r) else os.path.join(ROOT, r)
                f.write(f"-r:\"{path}\"\n")
            for c in files:
                f.write(f"\"{c}\"\n")
        res = subprocess.run([dotnet, csc, "@" + rsp], capture_output=True, text=True)
        errors = [l for l in res.stdout.splitlines() if ": error " in l]
        for l in errors[:40]:
            print(l.replace(ROOT + "/", ""))
        print(f"{name}: {len(files)} files, {len(errors)} errors")
        if res.returncode != 0:
            ok = False
            break
        built[name] = out
    print("OFFLINE COMPILE: OK" if ok else "OFFLINE COMPILE: FAILED")
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
