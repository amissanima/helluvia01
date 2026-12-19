"""Run the headless engine regressions with .NET 8+; keep all build outputs in scratch."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

here = Path(__file__).resolve().parent
wand = here.parents[1] / 'Content/Mechanics/TinkerWands'
with tempfile.TemporaryDirectory(dir=os.environ.get('TMPDIR')) as tmp:
    project = Path(tmp)
    for source in [here / 'Cases.cs', here / 'HostStubs.cs', wand / 'Engine/WandCastEngine.cs', *sorted((wand / 'Data').glob('*.cs'))]:
        shutil.copy(source, project)
    (project / 'Checks.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
        '<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType></PropertyGroup></Project>')
    raise SystemExit(subprocess.call(['dotnet', 'run', '--project', str(project / 'Checks.csproj')], cwd=project))
