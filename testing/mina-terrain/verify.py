"""Measure stepped-terrain occlusion in this probe's real target and backbuffer readbacks."""
import argparse
import json
import struct
from pathlib import Path
from PIL import Image

STEP = (5, 5, 5, 3, 3, 1, 1, 1, 4, 4, 7, 7, 7, 9, 9, 6, 6, 3, 3, 5, 5, 5)
POINTS = [(x*16+8, y*16+8) for x, row in enumerate(STEP) for y in range(row, 15)]


def raw(path):
    data = path.read_bytes()
    width, height = struct.unpack_from('<II', data)
    return Image.frombytes('RGBA', (width, height), data[8:])


def rounded(points):
    return [(round(x), round(y)) for x, y in points]


def at(image, points):
    return [image.getpixel((x, y)) for x, y in points if 0 <= x < image.width and 0 <= y < image.height]


def dark(pixels):
    return sum(max(pixel[:3]) <= 2 for pixel in pixels)


def project(frame):
    x, y = frame['fixture']
    zx, zy = frame['zoom']
    return rounded((x + dx*zx, y + dy*zy) for dx, dy in POINTS)


def from_cache(frame, world, key):
    x, y = frame[key]
    wx, wy = world
    return rounded((wx + dx - x, wy + dy - y) for dx, dy in POINTS)


def strips_inside(frame, world):
    x0, y0 = world
    return sum(x < x0+16*len(STEP) and x+w > x0 and y < y0+240 and y+h > y0
               for x,y,w,h in frame.get('blackStrips', ()))


def measure(run):
    report = json.loads((run/'report.json').read_text())
    rows = report['frames']
    join = next(e['data'] for e in report['events'] if e['kind'] == 'joined')
    assert join['lighting'] in ('Color','White','Retro','Trippy')
    owner = run/'owner'
    world = (join['tx']*16, join['ty']*16)
    old = project(rows['solid'])
    result = {}
    for stage, frame in rows.items():
        actual = project(frame)
        coords = old if stage == 'pan' else actual
        canvas = Image.open(owner/(stage+'.png')).convert('RGB')
        samples = at(canvas, coords)
        m = {'frameAge': frame['age'], 'camera': frame['position'], 'zoom': frame['zoom'], 'solidTiles': frame['samples'],
             'stencilSamples': len(samples), 'backbufferDark': dark(samples), 'passes': frame['passes'],
             'lighting': join['lighting'], 'lightPhase': frame['renderCount'], 'blackStripsInFixture': strips_inside(frame, world)}
        for suffix, field in [('black','sceneTilePos'), ('tile','sceneTilePos'), ('wall','sceneWallPos')]:
            f = owner/(stage+'-'+suffix+'.rgba')
            if f.exists():
                image = raw(f)
                m[suffix+'InWorldStencil'] = sum(px[3] > 10 for px in at(image, from_cache(frame, world, field)))
                if stage == 'pan':
                    # The false screen-space stencil maps to different world cells after panning.
                    x, y = frame[field]
                    px, py = frame['position']
                    fx, fy = frame['fixture']
                    zx, zy = frame['zoom']
                    m[suffix+'InOldScreenStencil'] = sum(v[3] > 10 for v in at(image, rounded(
                        (wx+(sx-fx)/zx-x, wy+(sy-fy)/zy-y) for sx, sy in old for wx, wy in [world])))
        f = owner/(stage+'-scene.rgba')
        if f.exists():
            m['preRefugeDark'] = dark(at(raw(f), coords))
        result[stage] = m
    return report, result


def verify(report, result):
    frames = report['frames']
    legacy = result['neutral']['lighting'] != 'Color'
    assert all(not f['dead'] for f in frames.values())
    assert all(f['exact'] == 184 and f['edgeSafe'] and not f['outsideSafe']
               for name, f in frames.items() if name in ('fracture','solid','pan','returned','removed','empty'))
    assert not frames['neutral']['stars'] and not frames['exit']['stars']
    assert all(frames[name]['stars'] and frames[name]['refuge'] for name in ('fracture','solid','pan','removed','empty'))
    assert all(result[name]['solidTiles'] == len(POINTS) for name in ('neutral','solid','pan','returned'))
    assert all(result[name]['solidTiles'] == 0 for name in ('removed','empty','exit'))
    assert not at(Image.new('RGB',(frames['pan']['w'],frames['pan']['h'])), project(frames['pan'])), 'Old step did not leave the viewport'
    if 'tileInWorldStencil' in result['solid']:
        # Terraria can omit the actual tile sprite when DrawBlack covers it.
        for name in ('solid','returned'):
            m = result[name]
            assert m['tileInWorldStencil']+m['blackInWorldStencil'] > len(POINTS)*.95, (name, m)
        assert result['empty']['tileInWorldStencil'] == result['empty']['blackInWorldStencil'] == 0, ('stale black cache', result['empty'])
        if not legacy:
            assert result['removed']['tileInWorldStencil'] == result['removed']['blackInWorldStencil'] == 0
    for name in ('pan','empty') if legacy else ('pan','removed','empty'):
        m = result[name]
        assert m['stencilSamples'] == len(POINTS), (name, m)
        assert m['backbufferDark'] < len(POINTS)*.03, (name, 'unexpected dark step in backbuffer', m)
        if 'preRefugeDark' in m:
            assert m['preRefugeDark'] < len(POINTS)*.03, (name, 'unexpected dark step in captured scene before refuge', m)

    if legacy and frames['solid']['directBlackCalls']:
        for name in ('neutral','solid','pan','returned','empty','exit'):
            f = frames[name]
            assert f['blackBatch']==f['worldBatch'], (name, 'direct DrawBlack lost the world transform', f['blackBatch'], f['worldBatch'])
        assert result['solid']['blackStripsInFixture'] > 5
        assert result['returned']['blackStripsInFixture'] > 5
        assert result['empty']['blackStripsInFixture'] == 0, ('removed stone still casts black strips', result['empty'])
    if legacy and 'sky:live' in frames['solid']['passes']:
        assert all('sky:live' in frames[name]['passes'] for name in ('solid','pan-moving','pan','returned','removed','empty','recall','release'))


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument('run', type=Path)
    report, result = measure(ap.parse_args().run)
    print(json.dumps(result, indent=2))
    verify(report, result)
