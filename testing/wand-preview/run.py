"""Run preview tests with the real compiler, without starting a game."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
WAND = ROOT / 'Content/Mechanics/TinkerWands'
PREVIEW = [ROOT / 'Content/UI' / f'WandPreview{name}.cs' for name in ('Timeline', 'Playback', 'Layout')]
SCRATCH = Path(os.environ['LOCALAPPDATA']) / 'hermes/cache/scratch' if os.name == 'nt' else Path(tempfile.gettempdir())
with tempfile.TemporaryDirectory(prefix='wand-preview-tests-', dir=SCRATCH) as tmp:
    work = Path(tmp)
    for source in [HERE / 'Cases.cs', ROOT / 'testing/wand-engine/HostStubs.cs',
                   WAND / 'Engine/WandCastEngine.cs', *sorted((WAND / 'Data').glob('*.cs')), *PREVIEW]:
        shutil.copy(source, work)
    project = work / 'Checks.csproj'
    project.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                       '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
    raise SystemExit(subprocess.call(['dotnet', 'run', '--project', str(project)], cwd=work))
