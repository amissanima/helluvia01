"""Compile the actual wand engine, preview and wire in a scratch console project."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
WAND = ROOT / 'Content/Mechanics/TinkerWands'
PERKS = ROOT / 'Content/Mechanics/Perks'
SCRATCH = Path(os.environ['LOCALAPPDATA']) / 'hermes/cache/scratch' if os.name == 'nt' else Path(tempfile.gettempdir())
with tempfile.TemporaryDirectory(prefix='wand-pacts-', dir=SCRATCH) as temporary:
    work = Path(temporary)
    sources = [HERE / 'Cases.cs', HERE / 'PactHostStubs.cs',
               PERKS / 'PerkStatPipeline.cs', PERKS / 'PactSealPlayer.cs', PERKS / 'WandSynergy/WandPacts.cs',
               WAND / 'Engine/WandCastEngine.cs', WAND / 'Projectiles/WandShotWire.cs',
               *(WAND / 'Data').glob('*.cs'),
               *(ROOT / 'Content/UI' / f'WandPreview{name}.cs' for name in ('Timeline', 'Playback', 'Layout'))]
    for source in sources:
        shutil.copy(source, work)
    csproj = work / 'Checks.csproj'
    csproj.write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                      '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
    raise SystemExit(subprocess.call(['dotnet', 'run', '--project', str(csproj)], cwd=work))
