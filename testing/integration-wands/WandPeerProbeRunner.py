"""Run one owner, an observer and a loopback dedicated server against exact package bytes."""
from local import *

ROLES=('server','owner','observer')

def events(p):
    f=p/'events.jsonl'
    if not f.exists(): return []
    return [json.loads(line) for line in f.read_bytes().splitlines(keepends=True) if line.endswith(b'\n')]

def main():
    cli=argparse.ArgumentParser(description=__doc__); cli.add_argument('--package',type=Path,required=True); cli.add_argument('--fixtures',type=Path); cli.add_argument('--single',action='store_true',help='single-player smoke test; no dedicated server during playback'); cli.add_argument('--timeout',type=int,default=120); cli.add_argument('--scenario',choices=['trigger','stress','drill','preview','gear','armor-motion','crimson-reliquary'],default='trigger'); cli.add_argument('--preview-ui-scale',type=float); opts=cli.parse_args()
    armor_test = opts.scenario in ('armor-motion', 'crimson-reliquary')
    if armor_test and not opts.single:
        cli.error(f'--scenario {opts.scenario} requires --single (private runway)')
    if opts.preview_ui_scale is not None and (opts.scenario!='preview' or not .75<=opts.preview_ui_scale<=1.30):
        cli.error('--preview-ui-scale requires --scenario preview and a value from 0.75 to 1.30')
    if not __debug__: raise RuntimeError('Assertions must be enabled (do not use python -O).')
    roles=('owner',) if opts.single else ('server','owner') if opts.scenario in ('stress','preview') else ROLES
    assert opts.package.name=='helluvia01.tmod'; fixture=opts.fixtures.resolve() if opts.fixtures else fixtures(); run=newdir('wand-peers'); (run/'private-run').touch(); print(f'Run {run}',flush=True)
    pkgs=[opts.package.resolve(),LIVE/'Mods/SubworldLibrary.tmod']; build=profile(run,'build',pkgs); source=build/'ModSources/WandPeerProbe'; shutil.copytree(HERE/'WandPeerProbe',source)
    with (build/'build.log').open('wb') as log:
        result=subprocess.run(cmd(build)+['-server','-build',str(source)],cwd=TML,stdout=log,stderr=subprocess.STDOUT,timeout=120,creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode: raise RuntimeError((build/'build.log').read_text(errors='replace')[-3000:])
    pkgs.append(build/'Mods/WandPeerProbe.tmod'); profiles={s:profile(run,s,pkgs) for s in roles}
    if opts.preview_ui_scale is not None:
        # Terraria caps UI scale at min(viewport width/800, height/600), with a floor of 1.
        config_path=profiles['owner']/'config.json'
        config=json.loads(config_path.read_text())
        config.update(DisplayWidth=1040, DisplayHeight=800, UIScale=opts.preview_ui_scale)
        config_path.write_text(json.dumps(config))
    hashes={src.name:digest(src) for src in pkgs}
    exported=run/'fixtures'; (exported/'Players').mkdir(parents=True); (exported/'Worlds').mkdir()
    for p in profiles.values():
        assert all(digest(p/'Mods'/name)==h for name,h in hashes.items())
    for ext in ['.wld','.twld']:
        w=fixture/'Worlds'/('ModTestWorld'+ext)
        if ext=='.wld' or w.exists():
            shutil.copyfile(w,profiles['owner' if opts.single else 'server']/'Worlds'/w.name); shutil.copyfile(w,exported/'Worlds'/w.name)
    port=None if opts.single else unused_port(); report=dict(packages=hashes,fixture=str(fixture),port=port,status='failed'); procs={}
    def has(role,kind): return any(e['kind']==kind for e in events(profiles[role]))
    try:
        with contextlib.ExitStack() as stack:
            def launch(role,args):
                env={'WAND_TEST_ROOT':str(run),'WAND_TEST_ROLE':role,'WAND_TEST_SCENARIO':opts.scenario}
                if role=='owner' and opts.preview_ui_scale is not None:
                    env['WAND_PREVIEW_SCALE']=str(opts.preview_ui_scale)
                procs[role]=stack.enter_context(child(profiles[role],args,env)); return procs[role]
            if opts.single:
                p=profiles['owner']; launch('owner',['-skipselect','ModTester:ModTestWorld']); wait(lambda:has('owner','joined'),procs.values(),opts.timeout,'single player failed to enter world')
            else:
                server=launch('server',server_args(profiles['server'],port)); wait(lambda:listening(server,port),[server],opts.timeout,'server loopback listener'); report['listener']=f'127.0.0.1:{port}'; print('Loopback server ready',flush=True)
                for role,name in [('owner','ModTester'),('observer','ModWitness')]:
                    if role not in roles: continue
                    p=profiles[role]; launch(role,['-join','127.0.0.1','-port',str(port),'-player',str(p/'Players'/(name+'.plr'))]); wait(lambda:has(role,'joined'),procs.values(),opts.timeout,role+' did not enter world'); print(f'{role} entered ModTestWorld',flush=True)
            for f in profiles['owner'].joinpath('Players').glob('ModTester.*'):
                if f.suffix in ('.plr','.tplr'): shutil.copyfile(f,exported/'Players'/f.name)
            if not (exported/'Players/ModTester.plr').is_file(): raise RuntimeError('Missing player fixture')
            report['reusableFixtures']=str(exported)
            time.sleep(2)
            (run/'fire').touch(); report['scenario']=opts.scenario
            if armor_test:
                wait(lambda:has('owner','armorDone') or has('owner','armorError'),procs.values(),opts.timeout,'armor motion frames')
                rows=events(profiles['owner']); assert all(e['pid']==procs['owner'].pid for e in rows)
                assert has('owner','loaded') and has('owner','joined'), 'Armor motion requires an exact-package client in world'
                from armor_measurements import verify_armor
                verify_armor(report,rows,profiles['owner'],crimson=opts.scenario=='crimson-reliquary'); report['status']='passed'; return
            if opts.scenario=='preview':
                from measurements import verify_preview
                wait(lambda:has('owner','previewDone'),procs.values(),opts.timeout,'next-cast preview frames')
                rows=events(profiles['owner']); assert all(e['pid']==procs['owner'].pid for e in rows)
                verify_preview(report,rows,profiles['owner'],opts.preview_ui_scale); report['status']='passed'; return
            if opts.scenario=='stress':
                from measurements import verify_stress
                wait(lambda:has('owner','frame'),procs.values(),opts.timeout,'stress windows and post-window frame')
                rows=events(profiles['owner']); assert all(e['pid']==procs['owner'].pid for e in rows)
                verify_stress(report,rows,profiles['owner']); report['status']='passed'; return
            wait(lambda:has('owner','input'),procs.values(),30,'owner input'); wait(lambda:has('owner','projectile'),procs.values(),20,'owner projectile')
            if opts.scenario=='drill':
                from measurements import verify_drill
                time.sleep(2); verify_drill(report,{r:events(p) for r,p in profiles.items()},procs); report['status']='passed'; return
            wait(lambda:any(e['kind']=='projectile' and e['data']['spell']=='SparkBolt' for e in events(profiles['owner'])),procs.values(),15,'trigger child did not spawn'); time.sleep(4)
            peerEvents={s:events(profiles[s]) for s in roles}; ids={}
            for role,ev in peerEvents.items():
                joined=[e for e in ev if e['kind']=='joined' and e['data']['netMode']==(0 if opts.single else 2 if role=='server' else 1)]; assert joined, f'{role}: world not verified'
                assert all(e['pid']==procs[role].pid for e in ev)
                ids[role]={(e['data']['owner'],e['data']['identity'],e['data']['damage']) for e in ev if e['kind']=='projectile' and e['data']['spell']=='SparkBoltTrigger' and e['data']['payload']==['SparkBolt']}
            report['triggerIds']={k:sorted(v) for k,v in ids.items()}; assert len(ids['owner'])==1 and all(x==ids['owner'] for x in ids.values()),f'Trigger state/identity mismatch: {ids}'
            children={r:{(e['data']['owner'],e['data']['identity'],e['data']['damage']) for e in rows if e['kind']=='projectile' and e['data']['spell']=='SparkBolt' and e['data']['payload']==[]} for r,rows in peerEvents.items()}
            report['childIds']={k:sorted(v) for k,v in children.items()}
            assert len(children['owner'])==1 and all(x==children['owner'] for x in children.values()) and children['owner'].isdisjoint(ids['owner']),f'Expected a single matching child on all peers: {children}'
            if opts.scenario=='gear':
                stat=next(e['data'] for e in peerEvents['owner'] if e['kind']=='gearStats')
                assert abs(stat['damage']-169) < 0.01 and stat['crit']==int(stat['genericCrit'] + 0.6*stat['magicCrit'] + 5), stat
                assert stat['itemClass'] and not stat['countsAsMagic'] and '25%' in stat['setBonus'], stat
                expected=(int(round(stat['root']*1.22)*1.69), int(round(stat['child']*1.25*1.22)*1.69))
                for role, rows in peerEvents.items():
                    parent=next(e['data'] for e in rows if e['kind']=='projectile' and e['data']['spell']=='SparkBoltTrigger')
                    payload=next(e['data'] for e in rows if e['kind']=='projectile' and e['data']['spell']=='SparkBolt')
                    assert parent['isWand'] and payload['isWand'] and (parent['damage'], payload['damage'])==expected, (role,parent,payload,expected)
                    assert parent['payloadDamage']==[expected[1]] and parent['payloadCrit']==[payload['crit']], (role,parent,payload)
                    assert parent['crit']==stat['crit']+stat['rootCrit'] and payload['crit']==stat['crit']+stat['childCrit']+15, (role,parent,payload)
                    if role=='owner': assert stat['mana']==20 and parent['mana']==payload['mana']==8, (parent,payload)
                report['gearStats']=stat
            report['status']='passed'
            print('PASS: trigger and single payload projectile verified on '+', '.join(roles),flush=True)
    except Exception as exc:
        report['error']=str(exc); raise
    finally:
        report['events']={role:events(p) for role,p in profiles.items()}; (run/'report.json').write_text(json.dumps(report,indent=2)); print(run/'report.json',flush=True)
if __name__=='__main__': main()