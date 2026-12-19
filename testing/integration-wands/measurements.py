import json
import math
import statistics as st


def verify_preview(report, rows, owner, requested_scale=None):
    from collections import Counter
    from PIL import Image, ImageChops, ImageDraw

    assert any(e['kind']=='joined' and e['data']['netMode']==(1 if report.get('listener') else 0) for e in rows)
    names=['charge','wave','impact','payload','repeat','empty','mana']
    frames=[e['data'] for e in rows if e['kind']=='previewFrame']
    assert [f['stage'] for f in frames]==names
    if requested_scale is not None:
        assert all(math.isclose(f['ui'], requested_scale, abs_tol=.01) for f in frames), [f['ui'] for f in frames]
    done,=[e['data'] for e in rows if e['kind']=='previewDone']
    assert done['Spawned']==0 and done['wraps']==1
    assert done['firstMana'] < frames[0]['mana'] < frames[2]['mana'] <= frames[4]['mana']
    expected=Counter({'0:SparkBoltTrigger':1,'1:BouncingBurst':1,'0:TriplicateBolt':3,'0:LuminousDrill':1,'0:BlackHole':1})
    assert all(f['status']=='Ready' and Counter(f['cues'])==expected for f in frames[:5])
    assert [f['status'] for f in frames[5:]]==['Empty','Mana'] and all(not f['cues'] for f in frames[5:])
    times=[f['time'] for f in frames]
    assert times[0] < times[1] < times[2] < times[3] and abs(times[0]-times[4]) < .08
    cards=[]; canvases=[]
    for f in frames:
        ui=f['ui']; x,y,w,h=f['card']
        if f['w']/ui >= 75+624+12 and f['h']/ui >= 280+294+8:
            assert (x,y)==(89,412), f"editor moved away from its inventory anchor at {ui} scale: {f['card']}"
        with Image.open(owner/f"preview-{f['stage']}.png") as image:
            assert image.size==(f['w'],f['h'])
            bounds=tuple(round(v*ui) for v in (x,y,x+w,y+h))
            assert 0<=bounds[0]<bounds[2]<=image.width and 0<=bounds[1]<bounds[3]<=image.height
            cards.append(image.crop(bounds).convert('RGB'))
            canvases.append(image.crop(tuple(round(v*ui) for v in (x+6,y+23,x+w-6,y+h-4))).convert('RGB'))
    def pixels(img, pick):
        return [(x,y) for y in range(img.height) for x in range(img.width) if pick(*img.getpixel((x,y)))]
    gold=pixels(canvases[1], lambda r,g,b: r>160 and r>g*1.1 and g>b*1.15)
    green=pixels(canvases[3], lambda r,g,b: g>150 and g>r*1.16 and g>b*1.12)
    assert len(gold)>12 and len(green)>8, (len(gold),len(green))
    assert st.median(x for x,y in green)>st.median(x for x,y in gold), 'payload did not appear downstream'
    assert ImageChops.difference(canvases[1],canvases[2]).getbbox(), 'flight and impact backbuffers match'
    width=max(img.width for img in cards); height=max(img.height for img in cards)
    sheet=Image.new('RGB',(width*2+36,(height+30)*4+12),(16,13,24)); labels=ImageDraw.Draw(sheet)
    for i,(name,img) in enumerate(zip(names,cards)):
        x=12+(i%2)*(width+12); y=9+(i//2)*(height+30)
        labels.text((x,y),name.upper(),fill=(217,190,244)); sheet.paste(img,(x,y+15))
    sheet.save(owner/'preview-contact-sheet.png')
    report['preview']=dict(frames=names, sampledTimes=times, frameSize=[frames[0]['w'],frames[0]['h']],
                           uiScale=frames[0]['ui'], spawnedWandProjectiles=0, coloredWavePixels=len(gold),
                           coloredPayloadPixels=len(green), contactSheet=str(owner/'preview-contact-sheet.png'))
    print('PASS: real-client preview motion, wave, impact, payload, loop, empty and mana frames',flush=True)


def verify_stress(report, rows, owner):
    from PIL import Image
    mode=1 if report.get('listener') else 0
    assert any(e['kind']=='joined' and e['data']['netMode']==mode for e in rows)
    windows={e['data']['label']:e['data'] for e in rows if e['kind']=='stressWindow'}
    assert set(windows)=={'load','idle'}
    result=report['performance']={}
    for name,w in windows.items():
        ms=w['frameMs']; alive=w['aliveWand']; all_proj=w['aliveAll']; fps=[1000/x for x in ms]
        assert len(ms)>=60 and all(math.isfinite(x) and x>0 for x in ms)
        assert len(alive)==len(all_proj)==480 and all(a<=b for a,b in zip(alive,all_proj))
        p95=st.quantiles(ms,n=100,method='inclusive')[94]
        assert math.isclose(st.median(ms),w['medianMs']) and math.isclose(p95,w['p95Ms'])
        result[name]=dict(intervals=len(ms),ticks=len(alive),wallSeconds=sum(ms)/1000,meanFPS=1000/st.mean(ms),medianFPS=st.median(fps),p95FPS=st.quantiles(fps,n=100,method='inclusive')[94],medianMs=st.median(ms),p95Ms=p95,focusedFrames=w['focusedFrames'],medianAlive=st.median(alive),peakAlive=max(alive),peakAll=max(all_proj),emissionTicks=len(w['castTicks']),parents=w['parents'],larpaCopies=w['copies'])
    print(json.dumps(result,indent=2),flush=True)
    idle,load=result['idle'],result['load']
    assert idle['peakAlive']==idle['emissionTicks']==0, 'Idle contaminated by wand fire'
    assert load['emissionTicks']>=5 and load['parents']>=2*load['emissionTicks'] and load['larpaCopies']>=load['emissionTicks'] and load['peakAlive']>=8,'Insufficient real sustained multishot/Larpa load'
    with Image.open(owner/'cast-frame.png') as img:
        img.load(); assert img.format=='PNG' and len(img.convert('RGB').resize((32,32)).getcolors(1024) or [])>8
        report['frameSize']=list(img.size)


def verify_drill(report,rows,procs):
    states={role:[e['data'] for e in events if e['kind']=='drillGeometry'] for role,events in rows.items()}
    report['geometry']=states; print(json.dumps(states,indent=2),flush=True)
    assert all(e['pid']==procs[r].pid for r,ev in rows.items() for e in ev)
    for r,ev in rows.items():
        assert any(e['kind']=='joined' and e['data']['netMode']==(0 if len(rows)==1 else 2 if r=='server' else 1) for e in ev)
    assert states['owner'], 'Owner did not emit a drill'
    ref=states['owner'][-1]
    for r in ['owner']+[k for k in states if k!='owner']:
        samples=states[r]
        assert samples,f'{r}: no drill collision sample'
        # Permit a not-yet-configured initial observation, but require the loaded state in the actual lifetime.
        s=samples[-1]; assert (s['owner'],s['id'])==(ref['owner'],ref['id'])
        assert s['pingPong'] is False and s['near'] and s['tip'] and not s['side'] and not s['beyond'] and s['angle'] is not None,f'{r}: wrong standard-beam hit geometry: {s}'
        assert abs((s['angle']-ref['angle']+180)%360-180)<=5,f'{r}: drill aim diverged: {s}'
