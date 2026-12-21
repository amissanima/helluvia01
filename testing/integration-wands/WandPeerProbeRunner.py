"""Run one owner, an observer and a loopback dedicated server against exact package bytes."""
from local import *

ROLES=('server','owner','observer')

def events(p):
    f=p/'events.jsonl'
    if not f.exists(): return []
    return [json.loads(line) for line in f.read_bytes().splitlines(keepends=True) if line.endswith(b'\n')]

def main():
    cli=argparse.ArgumentParser(description=__doc__); cli.add_argument('--package',type=Path,required=True); cli.add_argument('--fixtures',type=Path); cli.add_argument('--single',action='store_true',help='single-player smoke test; no dedicated server during playback'); cli.add_argument('--timeout',type=int,default=120); cli.add_argument('--scenario',choices=['trigger','stress','drill','preview','gear','armor-motion','crimson-reliquary','mina-refuge','mina-palm'],default='trigger'); cli.add_argument('--preview-ui-scale',type=float)
    cli.add_argument('--mina-reduce-flashes',action='store_true',help='enable the client option in a private Mina scenario'); opts=cli.parse_args()
    armor_test = opts.scenario in ('armor-motion', 'crimson-reliquary')
    if armor_test and not opts.single:
        cli.error(f'--scenario {opts.scenario} requires --single (private runway)')
    if opts.preview_ui_scale is not None and (opts.scenario!='preview' or not .75<=opts.preview_ui_scale<=1.30):
        cli.error('--preview-ui-scale requires --scenario preview and a value from 0.75 to 1.30')
    if opts.mina_reduce_flashes and not (opts.single and opts.scenario=='mina-refuge'):
        cli.error('--mina-reduce-flashes requires --single --scenario mina-refuge')
    if not __debug__: raise RuntimeError('Assertions must be enabled (do not use python -O).')
    roles=('owner',) if opts.single else ('server','owner') if opts.scenario in ('stress','preview') else ROLES
    assert opts.package.name=='helluvia01.tmod'; fixture=opts.fixtures.resolve() if opts.fixtures else fixtures(); run=newdir('wand-peers'); (run/'private-run').touch(); print(f'Run {run}',flush=True)
    pkgs=[opts.package.resolve(),LIVE/'Mods/SubworldLibrary.tmod']; build=profile(run,'build',pkgs); source=build/'ModSources/WandPeerProbe'; shutil.copytree(HERE/'WandPeerProbe',source)
    with (build/'build.log').open('wb') as log:
        result=subprocess.run(cmd(build)+['-server','-build',str(source)],cwd=TML,stdout=log,stderr=subprocess.STDOUT,timeout=120,creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode: raise RuntimeError((build/'build.log').read_text(errors='replace')[-3000:])
    pkgs.append(build/'Mods/WandPeerProbe.tmod'); profiles={s:profile(run,s,pkgs) for s in roles}
    if opts.mina_reduce_flashes:
        cfg=profiles['owner']/'ModConfigs/helluvia01_MinaVisualConfig.json'
        cfg.parent.mkdir()
        cfg.write_text(json.dumps({'ReduceFlashes':True}))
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
            if opts.scenario=='mina-palm':
                for role in roles:
                    wait(lambda:has(role,'palmDone'),procs.values(),opts.timeout,role+' committed Palm tests')
                from mina_palm_measurements import verify_palm
                report['minaPalm'] = verify_palm({role:events(profiles[role]) for role in roles},
                                               {role:procs[role].pid for role in roles}, opts.single, report)
                report['status']='passed'; return
            if opts.scenario=='mina-refuge':
                for role in roles:
                    wait(lambda:has(role,'refugeDone'),procs.values(),opts.timeout,role+' Ruby release')
                    rows=events(profiles[role]); assert all(e['pid']==procs[role].pid for e in rows)
                    early=next(e['data'] for e in rows if e['kind']=='refugeFracture')
                    assert early['visible'], (role,'missing fracture warning',early)
                    assert early['radius']==184 and early['edgeSafe'] and not early['outsideSafe'], (role,early)
                    if role!='server':
                        hits=[e['data'] for e in rows if e['kind']=='refugeHit']
                        assert len(hits)==int(role=='observer'), (role,hits)
                        assert all(abs(h['age']-1660)<=5 and not h['Dodgeable'] for h in hits), hits
                        assert all((profiles[role]/('mina-'+s+'.png')).is_file() for s in ('fracture','threads','release')), role
                        if role=='observer':
                            replay=next(e['data'] for e in rows if e['kind']=='refugeReplay')
                            assert replay['release']>0 and replay['alive'] and replay['unchanged'], replay
                anchors={(e['data']['x'],e['data']['y']) for role in roles for e in events(profiles[role]) if e['kind']=='refugeFracture'}
                assert len(anchors)==1, anchors
                for role in roles:
                    wait(lambda:len({e['data']['tell'] for e in events(profiles[role]) if e['kind']=='minaDashTell'} & {'Feint','Palm'})==2,
                         procs.values(), opts.timeout, role+' separate dash tells')
                if not opts.single:
                    wait(lambda:has('server','minaChoreographyDone'),procs.values(),opts.timeout,'networked Palm and counter')
                    wait(lambda:all(sum(e['kind']=='minaHitProjectile' for e in events(profiles[role]))>=2 for role in roles),
                         procs.values(),opts.timeout,'confirmed dash visuals on all three peers')
                    from mina_measurements import verify_network_dash
                    report['minaDashVisualsByPeer']=verify_network_dash({role:events(profiles[role]) for role in roles})
                if opts.single:
                    wait(lambda:has('owner','minaChoreographyDone'),procs.values(),opts.timeout,'Mina choreography')
                    rows=events(profiles['owner']); assert has('owner','loaded')
                    ward={e['data']['age']:e['data'] for e in rows if e['kind']=='rubyBeat'}
                    gather, blast, dock=(next(iter(ward.values()))[k] for k in ('gather','blast','dock'))
                    from mina_measurements import verify_recall, verify_ruby_frames, verify_link_and_ray, verify_white_recall_frames, verify_palm_backbuffers
                    report['minaRecall']=verify_recall(rows,blast)
                    report['minaLinkAndRay']=verify_link_and_ray(rows)
                    fracture_tick=gather-12*60
                    accent_ticks=[a for a,s in ward.items() if s['accent']]
                    cue_ticks=[fracture_tick+a for start in (224,240,256) for a in (start,start+1)]
                    assert accent_ticks==([] if opts.mina_reduce_flashes else cue_ticks), ('Expected three separated two-tick accents around +240, unless disabled',accent_ticks)
                    during=range(cue_ticks[0]-1,cue_ticks[-1]+2)
                    assert all(ward[a]['refuge'] and not ward[a]['harmless'] for a in during), 'The cue must not change armed Ruby collision or refuge duration'
                    lit=[a for a,e in ward.items() if e['stars']>0]
                    assert lit and 6<=gather-min(lit)<=16 and max(lit)<blast, 'White background stars must lead the first links, then fade'
                    blurred=[a for a,e in ward.items() if e['blur']>0]
                    assert blurred and 4<=len(blurred)<=16 and blast-18<=min(blurred)<=blast-8 and max(blurred)<blast, blurred
                    assert ward[blast]['reform']==0 and 0<ward[dock-8]['reform']<1 and ward[dock]['reform']==1, 'Missing gradual sphere reformation'
                    assert ward[dock]['travel']<1 and ward[dock+18]['travel']>24, 'Ruby never visibly left the refuge core'
                    landed=next(e['data'] for e in rows if e['kind']=='rubyDocked')
                    assert landed['returnTicks']==36 and landed['age']<0 and 100<=landed['orbitDistance']<=147, landed
                    assert all(ward[a]['harmless'] and not ward[a]['refuge'] for a in range(dock,dock+landed['returnTicks'])), 'Recovery changed collision or refuge duration'
                    dash=[e['data'] for e in rows if e['kind']=='dashBeat']
                    rush=next(e for e in dash if e['tick']>65 and e['rushing'] and e['strikeTicks']==0)
                    red=[e['data'] for e in rows if e['kind']=='minaRedBackdrop']
                    onset=next((e for e in red if e['beat']=='palm'),None)
                    instant=next(e for e in dash if e['tick']>=245 and e['rushing'] and e['strikeTicks']==0)
                    instant_onset=next((e for e in red if e['beat']=='instant'),None)
                    leads={beat: attack['tick']-start['tick'] if start else None for beat,attack,start in
                           (('paused',rush,onset),('instant',instant,instant_onset))}
                    report['minaPalmDrawLeadTicks']=leads
                    assert leads==dict(paused=21, instant=21), (leads,onset,rush,instant_onset,instant)
                    fallback=next(e for e in dash if e['tick']>=305 and e['rushing'] and e['strikeTicks']==0)
                    fallback_onset=next(e for e in red if e['beat']=='cadence')
                    first_chain=[e for e in dash if 305<e['tick']<381 and e['tell']=='Feint' and e['feintTick']==0]
                    gaps=[b['tick']-a['tick']-a['feintTotal'] for a,b in zip(first_chain, first_chain[1:])]
                    first_chain_count=next((i+1 for i,g in enumerate(gaps) if not 0<=g<=13),len(first_chain))
                    report['minaCadence']=dict(lastLaunch=instant['tick'], fallback=fallback, onset=fallback_onset,
                        firstChain=[e['tick'] for e in first_chain[:first_chain_count]])
                    assert fallback['tick']-instant['tick']==300 and fallback['tick']-fallback_onset['tick']==21, report['minaCadence']
                    assert 2<=first_chain_count<=4 and all(not e['flare'] for e in first_chain[:first_chain_count]), (first_chain,gaps)
                    ruby_watch=[e['data'] for e in rows if e['kind']=='minaRubyWatchdog' and e['data']['age']>=dock-2]
                    assert all(e['clock']==300 and e['charge']==0 and not e['rush'] for e in ruby_watch if e['stars']), ruby_watch
                    legal=next(e for e in ruby_watch if not e['stars'])
                    after_ruby=next(e for e in ruby_watch if e['rush'] and e['strikeTicks']==0)
                    ruby_onset=next(e['data'] for e in rows if e['kind']=='minaRubyRedBackdrop')
                    assert legal['charge'] in (0,21) and ruby_onset['age']-legal['age'] in (0,1), ruby_watch
                    assert after_ruby['age']-ruby_onset['age']==21, (ruby_onset, after_ruby, ruby_watch)
                    report['minaCadence']['ruby']={'legalAge':legal['age'],'drawAge':ruby_onset['age'],'launchAge':after_ruby['age']}
                    assert not any(e['beat'] in ('feint','counter') for e in red), red
                    assert any(e['tell']=='Feint' for e in dash if 25<e['tick']<45) and not any(e['flare'] for e in dash if 25<e['tick']<45), 'Feint must not flare'
                    samples={e['tick']:e for e in dash}
                    for attack in (rush, instant, fallback):
                        at=attack['tick']
                        rise=[samples[t]['flare'] for t in range(at-21, at+1)]
                        fall=[samples[t]['flare'] for t in range(at, at+16)]
                        assert samples[at-22]['flare']==0 and .4<=rise[0]<=.6 and rise[-1]==fall[0]==1 and fall[-1]==0
                        assert all(b>a for a,b in zip(rise,rise[1:])) and all(b<a for a,b in zip(fall,fall[1:])), (rise,fall)
                    hurt=[e['data'] for e in rows if e['kind']=='minaDashHurt' and 65<=e['data']['tick']<305 and not e['data']['Dodgeable']]
                    assert [h['beat'] for h in hurt]==['palm','displaced','counter','instant'] and all(h['Damage']>0 for h in hurt), hurt
                    rays=[e['data'] for e in rows if e['kind']=='minaHitRays' and 25<=e['data']['tick']<305]
                    assert {r['beat'] for r in rays}=={'palm','displaced','counter','instant'}, rays
                    for h in hurt:
                        burst=[r for r in rays if r['beat']==h['beat']]
                        assert {1,3,8}<={r['age'] for r in burst} and 0<=burst[0]['tick']-h['tick']<=3, (h,burst)
                    report['minaDashHits']=hurt
                    captures=['before-stars','white-lead','recall','reform','return','return-late','docked','Feint','windup','settled',
                              'red-64','red-65','red-76','red-86','red-101']+[f'contact-{i}' for i in (-1,0,5,11)]+[f'hit-{h["beat"]}-{i}' for h in hurt for i in (1,3,8)]
                    assert all((profiles['owner']/f'mina-{s}.png').is_file() for s in captures), captures
                    report['minaChoreography']=dict(whiteLeadTicks=gather-min(lit), recallBlurTicks=blurred,
                        accentTicks=accent_ticks, fractureTick=fracture_tick, reduceFlashes=opts.mina_reduce_flashes,
                        flareLeadTicks=leads['paused'], captures=captures)
                    report['minaWhiteRecallFrames']=verify_white_recall_frames(profiles['owner'],rows)
                    report['minaFrames']=verify_ruby_frames(profiles['owner'],rows,opts.mina_reduce_flashes)
                    report['minaPalmBackbuffers']=verify_palm_backbuffers(profiles['owner'],dash,red)
                report['status']='passed'; return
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