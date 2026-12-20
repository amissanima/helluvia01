def verify_palm(peers, pids, single, report):
    def all_of(role, kind):
        return [row['data'] for row in peers[role] if row['kind']==kind]

    assert all(all(row['pid']==pids[role] for row in rows) and all_of(role,'loaded') and all_of(role,'joined')
               for role,rows in peers.items())
    authority='owner' if single else 'server'
    tells=all_of(authority,'palmTell')
    launches=all_of(authority,'palmLaunch')
    hits=all_of('owner','palmHurt')
    pursuit=all_of(authority,'palmPursuit')
    after=all_of('owner','palmAfter')
    visuals={r:all_of(r,'palmVisual') for r in peers}
    dashes={r:all_of(r,'palmDash') for r in peers}
    counters=all_of(authority,'palmCounter')
    report['minaPalm']=result=dict(tells=tells, launches=launches, hits=hits, after=after, pursuit=pursuit, visuals=visuals,
                                   dashes=dashes, counters=counters)
    assert [(b['trial'], b['age']-a['age'], a['charge']) for a,b in zip(tells,launches,strict=True)] == (
        [(i,21,21) for i in range(7)]), [(a['trial'],a['age'],b['age']) for a,b in zip(tells,launches,strict=True)]
    assert [(d['trial'],d['started']) for d in dashes['owner'] if not d['reactive']]==[(3,True),(4,True),(5,False)], dashes
    if not single: assert [(d['trial'],d['started']) for d in dashes['observer']]==[(6,True)],dashes
    assert [h['trial'] for h in hits]==[0,1,3,5,6], ('the genuine timed dash alone should evade (aside from god mode)',hits,dashes)
    assert [(c['trial'],c['counter']) for c in counters]==[(6,hits[0]['whoAmI'])], counters
    assert [(d['trial'],d['started']) for d in dashes['owner'] if d['reactive']]==[(6,True)], dashes
    assert all(not h['Dodgeable'] and h['CooldownCounter']==1 and h['Damage']>0 for h in hits), hits
    assert all(123<=h['SourceDamage']<=167 for h in hits), hits  # Terraria's unchanged 145 +/- 15% roll.
    assert all(p['damage']==0 for p in pursuit), pursuit
    moving=[p for p in pursuit if p['trial']==1]
    assert len({p['y'] for p in moving[:7]})>=5 and moving[6]['step']==6 and moving[6]['distance']<=55, moving[:7]
    protected,=[a for a in after if a['trial']==1]
    assert (protected['immune'] and protected['immuneTime']>=138 and protected['boss']>=158 and protected['lava']>=178), after
    assert all(len(v)==len(hits) and all(not p['damage'] and not p['hostile'] and not p['friendly'] for p in v)
               and [p['victim'] for p in v]==[h['whoAmI'] for h in hits] for v in visuals.values()), visuals
    if single:
        assert all(h['elapsed']==6 for h in hits) and any(p['trial']==2 and p['creativeGodMode'] for p in pursuit), hits
        assert any(p['trial']==3 and p['step']==6 and p['eocDash']>0 for p in pursuit), pursuit
    else:
        bystander, = all_of('observer','joined')
        assert moving[0]['target']==hits[0]['whoAmI'] and any(p['target']==bystander['slot'] for p in moving[1:7]), moving[:7]
        result['bystander']=dict(done=all_of('observer','palmDone'), ambient=all_of('observer','palmOtherHurt'))
        assert not all_of('observer','palmHurt') and result['bystander']['done'][0]['localHits']==0, result['bystander']
        assert len({tuple((x['owner'],x['identity']) for x in v) for v in visuals.values()})==1, visuals
        replay,=all_of('owner','palmReplay')
        assert replay['accepted']>0 and replay['before']==replay['after'] and replay['localHits']==1, replay
        result['replay']=replay
    return result