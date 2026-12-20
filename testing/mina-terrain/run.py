"""Run Mina's Ruby terrain regression against exact bytes in a private Color-lighting client."""
import argparse
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / 'integration-wands'))
from local import TML, LIVE, child, cmd, digest, fixtures, newdir, profile, wait


def events(directory):
    f = directory / 'events.jsonl'
    if not f.exists():
        return []
    return [json.loads(line) for line in f.read_bytes().splitlines(keepends=True) if line.endswith(b'\n')]


def run(opts):
    assert opts.package.is_file() and opts.package.name == 'helluvia01.tmod', opts.package
    run = newdir('mina-terrain-' + opts.label)
    (run/'private-run').touch()
    print(run, flush=True)
    packs = [opts.package.resolve(), LIVE/'Mods/SubworldLibrary.tmod', *(p.resolve() for p in opts.extra_mod)]
    build = profile(run, 'build', packs)
    source = build/'ModSources/MinaTerrainProbe'
    shutil.copytree(HERE/'MinaTerrainProbe', source)
    with (build/'build.log').open('wb') as log:
        process = subprocess.run(cmd(build) + ['-server', '-build', str(source)], cwd=TML, stdout=log,
                                 stderr=subprocess.STDOUT, timeout=180, creationflags=subprocess.CREATE_NO_WINDOW)
    if process.returncode:
        raise RuntimeError((build/'build.log').read_text(errors='replace')[-6500:])
    packs.append(build/'Mods/MinaTerrainProbe.tmod')
    owner = profile(run, 'owner', packs)
    hashes = {p.name: digest(p) for p in packs}
    assert all(digest(owner/'Mods'/name) == h for name, h in hashes.items())
    config_path = owner/'config.json'
    config = json.loads(config_path.read_text())
    config.update(DisplayWidth=opts.width, DisplayHeight=opts.height, UIScale=1.0, MapEnabled=False,
                  FrameSkipMode=0, BackgroundParallax=0, Zoom=opts.zoom)
    config_path.write_text(json.dumps(config))
    fixture = opts.fixtures.resolve() if opts.fixtures else fixtures()
    # A previous generated fixture may include Helluvia data; only the engine world and a vanilla fixture player are needed.
    for relative in ('Worlds/ModTestWorld.wld', 'Players/ModTester.plr'):
        source_file = fixture/relative
        if source_file.is_file():
            shutil.copyfile(source_file, owner/relative)
        elif relative.startswith('Worlds'):
            raise FileNotFoundError(source_file)
    if not (owner/'Players/ModTester.plr').exists():
        raise RuntimeError('Supply --fixtures with a generated ModTester.plr and ModTestWorld.wld from an isolated WandPeerProbe run.')
    report = dict(status='failed', packages=hashes, fixture=str(fixture))
    try:
        with child(owner, ['-skipselect', 'ModTester:ModTestWorld'], {'MINA_TERRAIN_TEST': str(run),
                    'MINA_TERRAIN_SURFACE': '1' if opts.surface else '0',
                    'MINA_TERRAIN_DAYLIGHT': '1' if opts.daylight else '0',
                    'MINA_TERRAIN_FOLLOW_PLAYER': '1' if opts.follow_player else '0',
                    'MINA_TERRAIN_LIGHTING': opts.lighting,
                    'MINA_TERRAIN_BACKBUFFER_ONLY': '1' if opts.backbuffer_only else '0'}) as client:
            wait(lambda: any(e['kind'] == 'done' for e in events(owner)), [client], opts.timeout, 'terrain scenario did not finish')
            rows = events(owner)
            assert all(e['pid'] == client.pid for e in rows)
            assert any(e['kind'] == 'loaded' for e in rows)
            frames = {e['data']['stage']: e['data'] for e in rows if e['kind'] == 'frame'}
            assert set(frames) == {'neutral', 'fracture', 'solid', 'pan-moving', 'pan', 'returned', 'removed', 'empty', 'late-empty', 'recall', 'release', 'exit'}, frames.keys()
            assert all(not f['dead'] for f in frames.values()), 'Fixture player died in a capture'
            report['frames'] = frames
            report['status'] = 'captured'
    finally:
        report['events'] = events(owner)
        (run/'report.json').write_text(json.dumps(report, indent=2))
        print(run/'report.json', flush=True)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--package', type=Path, required=True)
    p.add_argument('--fixtures', type=Path, required=True)
    p.add_argument('--label', default='run')
    p.add_argument('--timeout', type=int, default=90)
    p.add_argument('--width', type=int, default=1200)
    p.add_argument('--height', type=int, default=720)
    p.add_argument('--zoom', type=float, default=1.)
    p.add_argument('--lighting', choices=('Color','White','Retro','Trippy'), default='Color')
    p.add_argument('--surface', action='store_true')
    p.add_argument('--daylight', action='store_true')
    p.add_argument('--follow-player', action='store_true')
    p.add_argument('--backbuffer-only', action='store_true')
    p.add_argument('--extra-mod', type=Path, action='append', default=[])
    run(p.parse_args())
