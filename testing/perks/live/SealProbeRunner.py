"""Verify exact Helluvia .tmod bytes in private real tML clients / loopback server."""
import argparse
import contextlib
import importlib.util
import json
import math
import shutil
import struct
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
# Reuse the existing tML fixture/profile/loopback guards without importing its test runner.
spec = importlib.util.spec_from_file_location('tml_live_helpers', HERE.parents[1] / 'integration-wands/local.py')
if spec is None or spec.loader is None:
    raise ImportError('Missing integration-wands/local.py')
local = importlib.util.module_from_spec(spec)
spec.loader.exec_module(local)

PERKS = ('SeveredConduitPerk', 'GlassCannonPerk', 'TheMidasPact')
UNOWNED = 'GossamerShroudPerk'


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def events(profile):
    file = profile / 'events.jsonl'
    if not file.exists():
        return []
    return [json.loads(line) for line in file.read_bytes().splitlines(keepends=True) if line.endswith(b'\n')]


def state(row, step, equipped, selected):
    active = selected if equipped else None
    require(row['equipped'] == equipped, f'{step}: wrong functional-equipment flag: {row}')
    require(row['functionalSlot'] == equipped and row['vanitySlot'] == step.endswith('/vanityOnly'),
            f'{step}: vanilla equipment did not reach the sampled peer: {row}')
    require((row['selected'] or None) == selected, f'{step}: wrong selected ID: {row}')
    require(row['sealed'] == [p == active for p in PERKS], f'{step}: wrong active seal: {row}')
    require(row['canSeal'] == [equipped] * len(PERKS), f'{step}: wrong selectable pacts: {row}')
    require(not row['canSealUnowned'] and not row['canSealUnknown'], f'{step}: unowned/unknown pact selectable: {row}')
    require(row['stacks'] == [1, 1, 1] and row['unownedStacks'] == 0, f'{step}: ownership changed: {row}')
    factors = dict(zip(PERKS, (0, .4, .6)))
    require(all(math.isclose(actual, -10 * (factors[p] if p == active else 1), abs_tol=.0001)
                for p, actual in zip(PERKS, row['negative'], strict=True)), f'{step}: wrong downside scaling: {row}')
    require(row['unrelated'] == -10, f'{step}: an unrelated downside was changed: {row}')


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--package', type=Path, required=True)
    cli.add_argument('--fixtures', type=Path, help='existing isolated World/Player fixture directory; fresh world if omitted')
    cli.add_argument('--single', action='store_true', help='one real single-player client instead of three loopback peers')
    cli.add_argument('--capture', action='store_true', help='final single-player run only: open Codex via HUD and capture its backbuffer')
    cli.add_argument('--tabs', action='store_true', help='exercise and capture every rarity tab (requires --capture)')
    cli.add_argument('--ui-scale', type=float, help='override Terraria UI scale for captures')
    cli.add_argument('--hud', type=int, nargs=2, metavar=('X', 'Y'), help='override the single-player Codex HUD click in game-viewport coordinates')
    cli.add_argument('--card', type=int, nargs=2, metavar=('X', 'Y'), help='in capture mode, additionally RMB at these game-viewport coordinates to seal The Midas Pact')
    cli.add_argument('--timeout', type=int, default=120, help='seconds per launch/join and per test step')
    opts = cli.parse_args()
    if opts.package.name != 'helluvia01.tmod' or not opts.package.is_file():
        cli.error('--package must point to an existing helluvia01.tmod')
    if (opts.capture or opts.hud) and not opts.single or opts.card and not opts.capture or opts.timeout <= 0:
        cli.error('--capture and --hud require --single; --card requires --capture; --timeout must be positive')
    if ((opts.tabs or opts.ui_scale is not None) and not opts.capture
            or opts.ui_scale is not None and not 0.75 <= opts.ui_scale <= 1.5):
        cli.error('--tabs and --ui-scale require --capture; UI scale must be 0.75–1.5')
    roles = ('owner',) if opts.single else ('server', 'owner', 'observer')
    run = local.newdir('seal-live')
    (run / 'private-run').touch()
    report: dict = dict(status='failed', scenario='single' if opts.single else 'loopback', checkpoints={}, events={})
    print(f'Run {run}', flush=True)
    profiles, procs = {}, {}
    step_number = 0

    def rows(role, kind):
        source = events(profiles[role])
        require(all(e['pid'] == procs[role].pid for e in source), f'{role}: mixed process logs')
        failure = next((e['data'] for e in source if e['kind'] == 'probeError'), None)
        if failure:
            raise RuntimeError(f'{role}: {failure}')
        return [e['data'] for e in source if e['kind'] == kind]

    def await_rows(kind, selected_roles=roles, predicate=lambda _: True):
        def snapshot():
            return {role: [row for row in rows(role, kind) if predicate(row)] for role in selected_roles}
        local.wait(lambda: all(snapshot().values()), procs.values(), opts.timeout, f'{kind}: waiting for {selected_roles}')
        return {role: entries[-1] for role, entries in snapshot().items()}

    def send_step(name, command):
        nonlocal step_number
        step_number += 1
        control = run / f'step-{step_number}.json'
        control.write_text(json.dumps(dict(step=name, command=command)), encoding='utf-8')
        # Publish the marker only after closing the payload: Windows may reject
        # immediate concurrent reads while a rename still owns a handle.
        control.with_suffix('.ready').touch()

    def step(name, equipped, selected, command=None):
        send_step(name, command or name)
        data = await_rows('state', predicate=lambda e: e['step'] == name)
        report['checkpoints'][name] = data
        for role, row in data.items():
            state(row, f'{role}/{name}', equipped, selected)
        require(len({row['who'] for row in data.values()}) == 1, f'{name}: peers sampled different player slots')
        print(f'PASS {name}: ' + ', '.join(data), flush=True)
        return data['owner']

    try:
        fixture = opts.fixtures.resolve() if opts.fixtures else local.fixtures()
        report['worldFixture'] = str(fixture)
        packages = [opts.package.resolve(), local.LIVE / 'Mods/SubworldLibrary.tmod']
        build = local.profile(run, 'build', packages)
        source = build / 'ModSources/SealLiveProbe'
        shutil.copytree(HERE / 'SealLiveProbe', source)
        with (build / 'build.log').open('wb') as log:
            proc = subprocess.run(local.cmd(build) + ['-server', '-build', str(source)], cwd=local.TML,
                                  stdout=log, stderr=subprocess.STDOUT, timeout=opts.timeout,
                                  creationflags=subprocess.CREATE_NO_WINDOW)
        require(proc.returncode == 0, f'Probe build failed: {build / "build.log"}')
        packages.append(build / 'Mods/SealLiveProbe.tmod')
        profiles = {role: local.profile(run, role, packages) for role in roles}
        report['packages'] = hashes = {p.name: local.digest(p) for p in packages}
        for role, profile in profiles.items():
            require(all(local.digest(profile / 'Mods' / name) == digest for name, digest in hashes.items()),
                    f'{role}: staged package hash mismatch')
        # A vanilla-generated seed world is sufficient; never carry unrelated mod world state forward.
        dest = profiles['owner' if opts.single else 'server'] / 'Worlds/ModTestWorld.wld'
        shutil.copyfile(fixture / 'Worlds/ModTestWorld.wld', dest)
        if opts.capture:
            config = profiles['owner'] / 'config.json'
            settings = json.loads(config.read_text())
            settings.update(DisplayWidth=1280, DisplayHeight=800, UIScale=opts.ui_scale or 1.0)
            config.write_text(json.dumps(settings))
        with contextlib.ExitStack() as stack:
            def launch(role, args):
                env = dict(SEAL_TEST_ROOT=str(run), SEAL_TEST_ROLE=role)
                if role == 'owner' and opts.hud:
                    env['SEAL_TEST_HUD'] = ','.join(map(str, opts.hud))
                if role == 'owner' and opts.card:
                    env['SEAL_TEST_CARD'] = ','.join(map(str, opts.card))
                if role == 'owner' and opts.ui_scale is not None:
                    env['SEAL_TEST_UI_SCALE'] = str(opts.ui_scale)
                procs[role] = stack.enter_context(local.child(profiles[role], args, env))
                return procs[role]

            if opts.single:
                launch('owner', ['-skipselect', 'ModTester:ModTestWorld'])
            else:
                port = local.unused_port()
                server = launch('server', local.server_args(profiles['server'], port))
                local.wait(lambda: local.listening(server, port), [server], opts.timeout, 'isolated loopback listener')
                report['listener'] = f'127.0.0.1:{port}'
                for role, player in (('owner', 'ModTester'), ('observer', 'ModWitness')):
                    launch(role, ['-join', '127.0.0.1', '-port', str(port), '-player',
                                  str(profiles[role] / 'Players' / f'{player}.plr')])
                    await_rows('joined', (role,))
            joined = await_rows('joined')
            loaded = await_rows('loaded')
            for role in roles:
                netmode = 0 if opts.single else 2 if role == 'server' else 1
                require((joined[role]['world'], joined[role]['netMode']) == ('ModTestWorld', netmode), f'{role}: wrong world or net mode')
                require(Path(loaded[role]['path']).resolve() == profiles[role] / 'Mods/helluvia01.tmod', f'{role}: wrong loaded package path')
            require(len({row['mvid'] for row in loaded.values()}) == 1, 'peers loaded different mod assemblies')
            (run / 'arrange').touch()
            arranged = await_rows('arranged')
            report['arranged'] = arranged
            if opts.single:
                send_step('hud', 'openCodex')
                report['codex'] = await_rows('codexReady', ('owner',))['owner']
                if opts.ui_scale is not None:
                    require(math.isclose(report['codex']['uiScale'], opts.ui_scale, abs_tol=.001),
                            f'Client did not apply requested UI scale: {report["codex"]}')
                print('PASS: HUD opens the rendered Codex', flush=True)
            missing = {role: row['missing'] for role, row in arranged.items() if row['missing']}
            require(not missing, f'Palladium Seal feature unavailable in loaded game: {missing}')
            profane, cataclysmic, diabolical = PERKS
            # Owner is the sole initiator. No peer ever writes the product's seal selection.
            baseline = step('unequipped', False, None)
            step('rejectUnequipped', False, None, 'toggle:' + profane)
            step('vanityOnly', False, None, 'vanity')
            step('equip', True, None)
            step('rejectUnowned', True, None, 'toggle:' + UNOWNED)
            p = step('profane', True, profane, 'toggle:' + profane)
            c = step('cataclysmic', True, cataclysmic, 'toggle:' + cataclysmic)
            d = step('diabolical', True, diabolical, 'toggle:' + diabolical)
            removed = step('removed', False, diabolical, 'remove')
            restored = step('restored', True, diabolical, 'equip')
            cleared = step('cleared', True, None, 'toggle:' + diabolical)
            for row in (p, c, cleared, removed):
                require(row['weaponDamage'] == baseline['weaponDamage'], f'Weapon boon/toll changed on the wrong pact: {row}')
            require(0 < baseline['mana'] < baseline['baseMana'] and p['mana'] == p['baseMana'],
                    f'Profane gameplay toll did not disappear: unequipped={baseline}, sealed={p}')
            require(0 < baseline['life'] < c['life'] < c['baseLife'] and
                    abs((c['baseLife'] - c['life']) - .4 * (baseline['baseLife'] - baseline['life'])) <= 1,
                    f'Cataclysmic gameplay toll did not retain 40%: unequipped={baseline}, sealed={c}')
            # With no coins, Midas applies a weapon damage toll; measure it using a real magic
            # weapon so the Severed Conduit and Glass Cannon weapon boons are in the same sample.
            neutral = baseline['neutralWeaponDamage']
            require(baseline['copper'] == d['copper'] == 0 and neutral > baseline['weaponDamage'] and
                    abs((neutral - d['weaponDamage']) - .6 * (neutral - baseline['weaponDamage'])) <= 2 and
                    d['weaponDamage'] == restored['weaponDamage'],
                    f'Diabolical gameplay toll did not retain 60% and resume: neutral={neutral}, unequipped={baseline}, sealed={d}, restored={restored}')
            require(p['life'] == d['life'] == cleared['life'] == baseline['life'] and
                    cleared['mana'] == removed['mana'] == baseline['mana'], 'a nonselected gameplay toll changed')
            if opts.capture:
                step('captureSetup', True, diabolical, 'toggle:' + diabolical)
                send_step('capture', 'captureCodex')
                screenshot = await_rows('codexFrame', ('owner',))['owner']
                png = profiles['owner'] / 'codex.png'
                with png.open('rb') as file:
                    header = file.read(24)
                require(header[:8] == b'\x89PNG\r\n\x1a\n' and struct.unpack('>II', header[16:24]) == (screenshot['w'], screenshot['h'])
                        and png.stat().st_size > 4096, f'Invalid Codex backbuffer capture: {png}')
                report['screenshot'] = str(png)
                report['screenshotSha256'] = local.digest(png)
                if opts.card:
                    step('clearFromCodex', True, None, 'rightClick')
                    step('sealFromCodex', True, diabolical, 'rightClick')
                if opts.tabs:
                    captures = report['tabs'] = {}
                    for rarity in ('All', 'Profane', 'Ascendant', 'Cataclysmic', 'Angelic', 'Diabolical', 'Diabolical:phase2', 'Heretic'):
                        name = rarity.replace(':', '-')
                        send_step('tab-' + name, 'tab:' + rarity)
                        sample = await_rows('codexTab', ('owner',), lambda e: e['captureName'] == name)['owner']
                        png = profiles['owner'] / (name + '.png')
                        with png.open('rb') as file:
                            header = file.read(24)
                        info = sample['info']
                        require(header[:8] == b'\x89PNG\r\n\x1a\n' and struct.unpack('>II', header[16:24]) == (info['w'], info['h']),
                                f'{name}: invalid backbuffer PNG')
                        captures[name] = dict(sample, png=str(png), sha256=local.digest(png))
                    rarities = ('Profane', 'Ascendant', 'Cataclysmic', 'Angelic', 'Diabolical')
                    for key in ('frame', 'surface', 'ledger'):
                        samples = {rarity: captures[rarity][key] for rarity in rarities}
                        require(len({tuple(rgb) for rgb in samples.values()}) == len(rarities),
                                f'Tabs did not recolor the whole Codex ({key}): {samples}')
                    def hue(rarity):
                        import colorsys
                        return colorsys.rgb_to_hsv(*(c / 255 for c in captures[rarity]['frame']))[0]
                    for rarity, lo, hi in [('Profane', .91, .99), ('Ascendant', .125, .19), ('Cataclysmic', .025, .105),
                                           ('Angelic', .51, .65), ('Diabolical', -.025, .025)]:
                        actual = hue(rarity)
                        if lo < 0 and actual > .5:
                            actual -= 1
                        require(lo < actual < hi, f'{rarity} window has wrong hue: {captures[rarity]["frame"]}')
                    all_tab, red_tab = captures['All'], captures['Diabolical']
                    require(all_tab['inspected'] == red_tab['inspected'] and all_tab['record'] == red_tab['record']
                            and all_tab['frame'] != red_tab['frame'], 'The pact record changed color with the filter')
                    phase = captures['Diabolical-phase2']
                    require(phase['changed'] > 200, 'No animation in the pact record interior')
                    require(phase['outsideChanged'] == 0, 'Record effect spilled outside its clipping rectangle')
                    require(phase['plateChanged'] > 8, 'No moving sigil below the ledger icon')
                    print('PASS: rarity chrome, pact-specific record, and clipped record and icon animation', flush=True)
            report['status'] = 'passed'
    except Exception as exc:
        report['error'] = str(exc)
        raise
    finally:
        report['events'] = {role: events(profile) for role, profile in profiles.items()}
        (run / 'report.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
        print(run / 'report.json', flush=True)


if __name__ == '__main__':
    main()
