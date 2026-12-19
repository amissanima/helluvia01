"""Run source contracts and real tML item/UI hooks without packaging or starting Terraria."""
import argparse
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--scratch', type=Path, help='parent directory for disposable build outputs')
args = parser.parse_args()
if args.scratch:
    args.scratch.mkdir(parents=True, exist_ok=True)

def run(*args):
    subprocess.run([str(v) for v in args], check=True, cwd=ROOT)

run(sys.executable, HERE/'test_contracts.py')
with tempfile.TemporaryDirectory(dir=args.scratch) as directory:
    work = Path(directory)
    mod = work / 'mod'
    run('dotnet', 'msbuild', 'helluvia01.csproj', '-restore', '-t:Compile',
        f'-p:IntermediateOutputPath={mod.as_posix()}/', '-clp:ErrorsOnly')
    run('dotnet', 'build', HERE/'Checks.csproj', '--artifacts-path', work/'checks',
        f'-p:ModAssembly={mod / "helluvia01.dll"}', '-clp:ErrorsOnly')
    run('dotnet', work/'checks/bin/Checks/debug/Checks.dll', work)
