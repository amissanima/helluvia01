"""Read pixels from the Mina probe's actual client backbuffer."""
import math
import statistics
from collections import Counter
from typing import TypedDict


def verify_network_dash(peers):
    """Pair one harmless visual with the locked victim's Palm and counter hits."""
    hurts, visuals = {}, {}
    for role, rows in peers.items():
        visuals[role] = [e['data'] for e in rows if e['kind'] == 'minaHitProjectile']
        if role == 'server':
            continue
        slot = next(e['data']['slot'] for e in rows if e['kind'] == 'joined')
        hits = [e['data'] for e in rows if e['kind'] == 'minaDashHurt' and
                (e['data']['palmRush'] or not e['data']['Dodgeable'])]
        assert all(h['Damage'] > 0 for h in hits), (role, hits)
        if role == 'owner':
            assert [h['palmRush'] for h in hits] == [True, False] and not any(h['Dodgeable'] for h in hits), hits
        else:
            assert not hits, ('Neither locked strike should hit the observer', hits)
        hurts[slot] = len(hits)
    expected = Counter({slot: count for slot, count in hurts.items() if count})
    network_ids = None
    for role, shots in visuals.items():
        assert Counter(p['victim'] for p in shots) == expected, (role, shots, expected)
        assert all(p['owner'] == p['victim'] and p['damage'] == 0 and not p['friendly'] and not p['hostile'] and
                   p['canDamage'] is False for p in shots), shots
        received_ids = Counter((p['owner'], p['identity']) for p in shots)
        if network_ids is None:
            network_ids = received_ids
        assert received_ids == network_ids, (role, received_ids, network_ids)
    return visuals


def verify_palm_backbuffers(owner, dash, red):
    from PIL import Image

    def frame(tick):
        with Image.open(owner / f'mina-red-{tick}.png') as image:
            return image.convert('RGB')

    starts = dict(palm=65, instant=245, cadence=545)
    frames = {tick: frame(tick) for tick in range(24, 43)}
    for start in starts.values():
        frames.update({tick: frame(tick) for tick in range(start - 2, start + 24)})

    def red_at(tick, x, y):
        r, g, b = frames[tick].getpixel((x, y))
        return min(r-g, r-b)

    # Match repeated fixed-camera star locations from later charge frames, then
    # test onset separately; local dash/feint streaks do not share the same pattern.
    width, height = frames[65].size
    candidates = []
    for y in range(105, height//2-90):
        for x in range(45, width-105):
            before = max(red_at(t,x,y) for t in (63,64,243,244))
            after = min(red_at(t,x,y) for t in (67,68,247,248))
            if before <= 10 and after >= 35:
                candidates.append((after-before,x,y))
    points: list[tuple[int, int]] = []
    for _, x, y in sorted(candidates, reverse=True):
        if all((x-a)**2+(y-b)**2 > 100 for a,b in points):
            points.append((x,y))
    assert len(points) >= 5, points

    def score(tick):
        return sum(red_at(tick,x,y) >= 32 for x,y in points)

    feint = [score(t) for t in range(24, 43)]
    threshold = max(4, max(feint)+2, len(points)//2)
    result = dict(points=points, feint=feint, threshold=threshold)
    for name, first in starts.items():
        launch = next(e['tick'] for e in dash if e['tick'] >= first and e['rushing'] and e['strikeTicks'] == 0)
        if name == 'cadence':
            # The deadline can end a live feint. Its residual motion warp shifts or
            # stretches stars a few pixels before it decays, even at fixed camera.
            def nearby(t,x,y):
                return max(red_at(t,x+i,y+j) for i in range(-9,10) for j in range(-9,10))

            clear = [(x,y) for x,y in points if max(nearby(first-2,x,y),nearby(first-1,x,y))<32]
            assert len(clear)>=4, clear
            pixels = {i: sum(nearby(i,x,y)>=32 for x,y in clear) for i in range(first-2,launch+1)}
            required = 4
        else:
            pixels = {i: score(i) for i in range(first - 2, launch + 1)}
            required = threshold
        onset = next((i for i, value in pixels.items() if value >= required), None)
        drew = next(e['tick'] for e in red if e['beat'] == name)
        assert onset == drew == launch - 21, (name, launch, drew, onset, required, feint, pixels, points)
        result[name] = dict(onset=onset, launch=launch, redStars=pixels)
        assert not any(e['beat'] == name and launch + 15 <= e['tick'] < launch + 30 for e in red), (name, red)
    return result


def verify_recall(rows, blast):
    ticks = [row['data'] for row in rows if row['kind'] == 'rubyRecall']
    assert len(ticks) == 60, 'Missing per-tick Ruby recall samples'
    assert all(t['repeatable'] for t in ticks), 'Missing deterministic arrival-driven crossflare'
    assert all(t.get('fill') is not None and t.get('flash') is not None for t in ticks), 'Missing white charge and pre-blast flash'
    hits = {}
    lengths = []
    by_beat = {t['age'] - blast: t for t in ticks}
    previous = None
    for t in ticks:
        age = t['age']
        count = len(t['settled'])
        if age >= blast:
            assert t['opacity'] == t['length'] == t['snap'] == t['fill'] == t['flash'] == 0, t
            continue
        assert (t['collected'], t['arrivals']) == (count, len(t['arriving'])), t
        old_energy = sum(len(ids) * (1 - (3*u*u - 2*u*u*u))
                         for a, ids in hits.items() if (u := (age - a)/7) < 1)
        assert math.isclose(t['snap'], old_energy + len(t['arriving']), abs_tol=.0001), t
        if t['arriving']:
            hits[age] = t['arriving']
            assert t['length'] > (previous['length'] if previous else 0), t
            lengths.append(t['length'])
        previous = t
    assert sorted(i for ids in hits.values() for i in ids) == list(range(34)), hits
    assert max(map(len, hits.values())) >= 2 and lengths[-1] > lengths[0] * 3, (hits, lengths)
    assert (min(hits) - blast, max(hits) - blast) == (-37, -8), hits
    for beat in range(-37, -19):
        a, b = by_beat[beat - 1], by_beat[beat]
        assert b['fill'] >= a['fill'] and (b['arrivals'] or b['fill'] == a['fill']), (a, b)
    full = min(beat for beat, t in by_beat.items() if t['fill'] >= .99)
    assert -22 <= full <= -17, full
    assert by_beat[-8]['flash'] < by_beat[-5]['flash'] == 1
    assert by_beat[-5]['length'] > 1.4 * by_beat[-8]['length']
    assert by_beat[-1]['length'] < .25 * by_beat[-5]['length'] and by_beat[0]['length'] == 0
    return dict(arrivals={str(a-blast): ids for a, ids in hits.items()}, firstLength=lengths[0],
                finalArrivalLength=lengths[-1], fullFillBeat=full,
                flashLengths={str(b): by_beat[b]['length'] for b in (-8, -5, -1, 0)})


def verify_link_and_ray(rows):
    ticks = {t['data']['elapsed']: t['data'] for t in rows if t['kind'] == 'rubyLinkAndRay'}
    assert sorted(ticks) == list(range(-1, 167)), 'Missing link/ray timing samples'
    first = math.floor(ticks[0]['firstNear']) + 1
    rays = {age: t['rays'] for age, t in ticks.items() if t['rays'] > 0}
    roots = {i for i, c in enumerate(ticks[0]['contacts']) if c['parent'] < 0}
    assert rays and min(rays) == first, ('Recall rays must start on first inward movement of the near cohort', first, rays)
    peak = max(rays, key=lambda age: rays[age])
    assert first < peak < max(rays) < 166 and rays[first] < rays[peak] and rays[max(rays)] < rays[peak], rays
    ignitions = set()
    for age, tick in ticks.items():
        for i, node in enumerate(tick['contacts']):
            since = age - math.ceil(node['end'])
            assert node['lit'] == (since >= 0), (age, i, node, 'Node must turn white exactly as its incoming link finishes')
            assert (node['flash'] > 0) == (0 <= since < 11), (age, i, node)
            if not 0 <= since < 11:
                assert node['scale'] == 1, (age, i, node, 'No size pop away from contact')
            elif since > 0:
                assert 1 < node['scale'] < ticks[age - 1]['contacts'][i]['scale'], (age, i, node)
            if since == 0:
                ignitions.add(i)
                assert node['flash'] == 1, (age, i, node)
                assert 1.7 <= node['scale'] <= 2.0, (age, i, node, 'Strong immediate scale peak on contact')
    assert len(ignitions) == 34 and 0 in roots and len(roots) < len(ignitions), (roots, ignitions)
    calls = {t['data']['elapsed']: t['data'] for t in rows if t['kind'] == 'rubyRadialShader'}
    assert len(calls) >= 12 and any(abs(age - peak) <= 2 for age in calls), calls
    assert set(calls) <= rays.keys(), ('Shader ran outside the near recall envelope', calls)
    assert all(c['transformed'] and c['shaderIntensity'] is not None and c['shaderHole'] > 0 and
               math.isclose(c['intensity'], c['shaderIntensity'], abs_tol=.0001) and
               math.isclose(c['intensity'], .88 * rays[age], abs_tol=.0001) for age, c in calls.items()), calls
    return dict(firstNearPull=first, raysFirst=min(rays), raysPeak=peak, raysEnd=max(rays),
                shaderFrames=len(calls), contacts=len(ignitions), roots=sorted(roots))


class RecallFrame(TypedDict):
    neutralFill: float
    rimDegrees: int
    arms: list[int]
    visibleFacePixels: int


def verify_white_recall_frames(owner, rows):
    from PIL import Image

    frames = {row['data']['stage']: row['data'] for row in rows if row['kind'] == 'refugeFrame'}

    def load(stage):
        with Image.open(owner / f'mina-{stage}.png') as png:
            return png.convert('RGB'), frames[stage]

    def colors(stage):
        image, _ = load(stage)
        crop = image.crop((16, 120, image.width - 16, image.height - 102))
        n = crop.width * crop.height
        red = white = black = 0
        for r, g, b in crop.getdata():
            red += r >= 50 and r - g > 34 and r - b > 23
            white += min(r, g, b) > 235
            black += max(r, g, b) < 8
        return dict(red=red/n, white=white/n, black=black/n)

    initial = {beat: colors(f'initial-{beat}') for beat in range(16)}
    assert max(c['red'] for c in initial.values()) < .15, ('Initial fracture has a scene-wide red wash', initial)
    assert all(initial[beat]['white'] > .02 and initial[beat]['black'] > .2 for beat in (5, 6, 7)), initial
    release = colors('collect-0')
    assert release['red'] > .35, ('The ordinary Ruby release lost its scarlet impact', release)

    def point(image, g, dx, dy):
        return image.getpixel((round(g['coreX'] + dx*g['zoomX']), round(g['coreY'] + dy*g['zoomY'])))

    collect: dict[int, RecallFrame] = {}
    for beat in (-37, -25, -20, -8, -5, -2, -1):
        image, g = load(f'collect-{beat}')
        disc = [point(image, g, 95*math.cos(a*.03), 95*math.sin(a*.03)) for a in range(209)]
        core95 = statistics.median(map(min, disc))
        rim = sum(any(min(point(image, g, r*math.cos(a*.01745), r*math.sin(a*.01745))) >= 105
                      for r in (182, 183, 184, 185, 186)) for a in range(360))
        assert rim > 310, (beat, rim, 'Missing the exact safe rim during charge')
        # Contrast of the white cardinal cores relative to their immediate flanks.
        arms = []
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            counts = 0
            for d in range(90, 175):
                line = [min(point(image, g, dx*d+dy*j, dy*d+dx*j)) for j in range(-2, 3)]
                flank = [min(point(image, g, dx*d+dy*j, dy*d+dx*j)) for j in (-7, 7)]
                counts += max(line) > max(85, statistics.mean(flank) + 18)
            arms.append(counts)
        px, py = round(g['playerX']), round(g['playerY'])
        face = sum(r-gc > 8 and r-b > 17 for r, gc, b in image.crop((px-12, py-24, px+12, py-5)).getdata())
        collect[beat] = dict(neutralFill=core95, rimDegrees=rim, arms=arms, visibleFacePixels=face)
    assert collect[-25]['neutralFill'] > collect[-37]['neutralFill'] + 28, collect
    assert collect[-20]['neutralFill'] > collect[-25]['neutralFill'] + 14, collect
    arms, contracted = collect[-5]['arms'], collect[-2]['arms']
    assert min(arms) > 50 and max(arms) - min(arms) < 23 and sum(contracted) < sum(arms)*.25, collect
    assert collect[-1]['neutralFill'] < collect[-20]['neutralFill'] * .25, collect
    assert all(collect[b]['visibleFacePixels'] > 25 for b in (-20, -8, -5)), collect
    taper = {}
    for beat in (-20, -12):
        image, g = load(f'collect-{beat}')
        profiles = []
        for i in range(12):
            angle = (i+.5)*math.tau/12
            c,s = math.cos(angle),math.sin(angle)

            def width(distance):
                across = [min(point(image,g,c*distance-s*j,s*distance+c*j)) for j in range(-9,10)]
                background = statistics.median(across[:4]+across[-4:])
                contrast = max(across[7:12])-background
                return sum(v >= background+max(8,contrast*.35) for v in across[4:-4]) if contrast>=14 else 0

            profiles.append([statistics.median(width(d) for d in range(r,r+16,3)) for r in (75,119,158,202,236)])
        widths = list(map(statistics.median,zip(*profiles)))
        # Sub-pixel rotation and other bright world elements can change a measured
        # cross-section by half a sample. Require a sustained taper, not strict ranks.
        assert all(b<=a+.5 for a,b in zip(widths,widths[1:])) and widths[0]>=4 and widths[-1]<=widths[0]*.6, (beat,widths,profiles)
        taper[beat] = widths
    pulse = {}
    for beat in (-16, -9):
        image, g = load(f'collect-{beat}')
        pulse[beat] = statistics.mean(min(point(image,g,27*math.cos(a*.04),27*math.sin(a*.04))) for a in range(157))
    assert pulse[-16] > pulse[-9]+10, pulse
    return dict(initial=initial, charge=collect, release=release, medianRayWidths=taper, centralPulse=pulse)


def verify_ruby_frames(owner, rows, reduced):
    from PIL import Image, ImageChops

    frames = {row['data']['stage']: row['data'] for row in rows if row['kind'] == 'refugeFrame'}

    def frame(stage):
        with Image.open(owner / f'mina-{stage}.png') as png:
            return png.convert('RGB'), frames[stage]

    def white(pixel, level=85):
        return min(pixel) > level and max(pixel) - min(pixel) < 18

    def glyph_samples(age):
        scene, g = frame(f'accent-{age}')
        active = {}
        for i in range(8):
            # Sample small patches at the expected orbit points, away from the HUD.
            angle = .19 + i * math.tau / 8 + age * .0036
            distance = 184 * 1.65 + 9 * math.sin(i * 2.4 + age * .021)
            dx, dy = math.cos(angle) * distance * g['zoomX'], math.sin(angle) * distance * g['zoomY']
            x, y = round(g['coreX'] + dx), round(g['coreY'] + dy)
            if 24 < x < scene.width - 24 and 76 < y < scene.height - 90:
                count = sum(white(p) for p in scene.crop((x - 8, y - 8, x + 9, y + 9)).getdata())
                active[i] = (round(dx, 2), round(dy, 2), count)
        assert sum(count >= 8 for _, _, count in active.values()) >= 2, active
        assert any(count < 8 for _, _, count in active.values()), ('Glyphs should stagger, not form a solid band', active)
        return active

    glyphs_before, glyphs_after = glyph_samples(239), glyph_samples(246)
    assert any(before[2] >= 8 and after[2] >= 8 and math.dist(before[:2], after[:2]) > 4
               for i, before in glyphs_before.items() if (after := glyphs_after.get(i))), (glyphs_before, glyphs_after)

    stars = []
    axes = ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1))
    for age in (238, 239, 242, 243, 246):
        normal, core = frame(f'accent-{age}')

        def has_red(px, py):
            return any(r > 45 and r - g > 15 for r, g, _ in
                       normal.crop((px - 1, py - 1, px + 2, py + 2)).getdata())

        # Try several nodes and frames: overlapping attacks can temporarily warp a clean star.
        for dx, dy in ((-50, -220), (-183, 122), (227, -186), (-369, -42), (115, 202)):
            px, py = round(core['coreX'] + dx), round(core['coreY'] + dy)
            if not (48 <= px < normal.width - 48 and 48 <= py < normal.height - 48):
                continue
            # Anchor on the local red peak after camera/warp, not a fixed backbuffer pixel.
            def score(pt):
                r, g, b = normal.getpixel(pt)
                return r - .27*g + .10*b if r - g >= 22 else 0

            x, y = max(((x, y) for y in range(py - 21, py + 22) for x in range(px - 21, px + 22)), key=score)
            if score((x, y)) < 140:
                continue
            reach = [max((d for d in range(3, 23) if has_red(x + ax*d, y + ay*d)), default=0) for ax, ay in axes]
            cardinal, diagonal = reach[:4], reach[4:]
            if (min(cardinal) >= 12 and max(cardinal) - min(cardinal) <= 8 and
                3 <= min(diagonal) <= max(diagonal) <= 13 and math.sqrt(2) * sum(diagonal) < .82 * sum(cardinal)):
                stars.append(dict(age=age, center=(x, y), cardinal=cardinal, diagonal=diagonal))
    assert stars, 'Missing an isolated red node with balanced cardinal and shorter diagonal rays'

    beats = {}
    pulses = (224, 225, 240, 241, 256, 257)
    warps = {row['data']['age']: row['data'] for row in rows if row['kind'] == 'rubyWarp'}
    assert sorted(warps) == ([] if reduced else list(pulses)), ('Missing/extraneous GPU edge-stretch frames', warps)
    for age in range(222, 260):
        scene, geometry = frame(f'accent-{age}')
        x, y = (geometry['coreX'], geometry['coreY'])
        zx, zy = (geometry['zoomX'], geometry['zoomY'])
        world = scene.crop((16, 120, scene.width - 16, scene.height - 102))  # Exclude HUD.
        blacks = whites = colors = 0
        for pixel in world.getdata():
            blacks += max(pixel) < 8
            whites += min(pixel) > 235
            colors += max(pixel) - min(pixel) > 18
        area = world.width * world.height
        black, bright, chroma = (blacks / area, whites / area, colors / area)
        if age in pulses and not reduced:
            assert black > .55 and bright > .01, (age, black, bright, chroma)
        else:
            assert chroma > .001, (age, chroma, 'Missing normal color before, after or with the accent disabled')

        # Sample the actual collision radius, not an estimated circle fitted to the pixels.
        def rim_sample(deg):
            a = math.radians(deg)
            for radius in (182.5, 183, 184, 185, 185.5):
                px = round(x + math.cos(a) * radius * zx)
                py = round(y + math.sin(a) * radius * zy)
                if 0 <= px < scene.width and 0 <= py < scene.height and white(scene.getpixel((px, py))):
                    return True
            return False

        rim_degrees = sum(rim_sample(deg) for deg in range(360))
        assert rim_degrees > (325 if age in pulses and not reduced else 298), (age, rim_degrees, '184 px rim must stay readable through the cue')
        beats[str(age)] = dict(black=black, white=bright, chroma=chroma, rimDegrees=rim_degrees)
        if age in warps:
            warp = warps[age]
            # The scene targets must be strictly monochrome. The game may draw
            # colored combat text up above the player after the scene composite.
            # Keep the whole-image chroma cap, but exclude that narrow HUD column
            # from the local world-pixel-density limit.
            assert warp['beforeChroma'] == warp['afterChroma'] == 0, warp
            def outside_combat_text(i):
                wx,wy = i%world.width+16, i//world.width+120
                return abs(wx-geometry['playerX'])>48 or not 40<=geometry['playerY']-wy<=175

            columns = Counter((i % world.width // 24, i // world.width // 24)
                              for i, p in enumerate(world.getdata()) if max(p)-min(p)>18 and outside_combat_text(i))
            assert chroma < .008 and max(columns.values(), default=0) < 24*24*.35, (age, chroma, columns.most_common(3))
            assert warp['playerCentered'] and warp['centerSamples'] > 10000 and warp['centerChanged'] == 0, warp
            assert warp['edgeInk'] > 500 and warp['edgeChanged'] > 500, warp
            assert (warp['width'], warp['height']) == scene.size, warp
            warped = Image.frombytes('L', scene.size, (owner / f'mina-warp-{age}.raw').read_bytes())
            box = (24, 120, scene.width-24, scene.height-102)
            diffs = [ImageChops.difference(channel.crop(box), warped.crop(box)) for channel in scene.split()]
            diff = ImageChops.lighter(ImageChops.lighter(diffs[0], diffs[1]), diffs[2])
            match = sum(diff.histogram()[:5]) / (diff.width * diff.height)
            assert match > .95, (age, match, 'Warped GPU scene did not reach the backbuffer')
            # Stable full-health heart art, compared at the same pixels before the pulse.
            before = age - 1 - (age & 1)
            hud = (scene.width-265, 12, scene.width-16, 94)
            clean_hud = frame(f'accent-{before}')[0].crop(hud)
            heart = sum(p == q and q[0] > 110 and q[0]-q[1] > 48 and q[0]-q[2] > 35
                        for p, q in zip(scene.crop(hud).getdata(), clean_hud.getdata()))
            assert heart > 4000, (age, heart, 'HUD moved or was graded')
            beats[str(age)].update(centerChanged=warp['centerChanged'], edgeChanged=warp['edgeChanged'],
                                   warpBackbufferMatch=match, unchangedHudPixels=heart)

    def at(scene, g, dx, dy):
        x = round(g['coreX'] + dx*g['zoomX'])
        y = round(g['coreY'] + dy*g['zoomY'])
        return scene.getpixel((x, y)) if 16 < x < scene.width-16 and 105 < y < scene.height-62 else (0, 0, 0)

    # The new projected white rays cover the old luminance scan at this beat.
    # Sample the actual game capture before the deferred light, at the same geometry.
    backbuffer, g = frame('rays--19')
    with Image.open(owner / 'mina-ink-under-charge.png') as png:
        x_pad = (png.width - backbuffer.width) // 2
        y_pad = (png.height - backbuffer.height) // 2
        scene = png.crop((x_pad, y_pad, x_pad + backbuffer.width, y_pad + backbuffer.height)).convert('RGB')
    edge = []
    for deg in range(125, 237, 4):
        a = math.radians(deg)
        blue = [statistics.median(at(scene, g, d*math.cos(a+b*.016), d*math.sin(a+b*.016))[2]
                                  for b in range(-2, 3)) for d in range(190, 291)]
        inside, outside = statistics.median(blue[:5]), statistics.median(blue[-7:])
        if outside - inside < 12 or outside > 55:
            continue
        crossings = [next((i for i in range(2, len(blue)-4)
                           if statistics.median(blue[i-2:i+3]) > inside+(outside-inside)*q), None)
                     for q in (.2, .5, .8)]
        lo, mid, hi = crossings
        if lo is not None and mid is not None and hi is not None and 0 < hi-lo < 20:
            edge.append((190+mid, hi-lo))
    assert len(edge) >= 16, ('No readable feathered ink perimeter separate from the rim', edge)
    radii, widths = zip(*edge)
    assert min(radii) > 192 and max(radii) - min(radii) >= 23 and statistics.median(widths) >= 4, edge

    # Reject the old sharp needle in a known compositor sector. The broad
    # curls should blend across adjacent angular samples of the outer ink.
    def flow_edge(deg):
        angle = math.radians(deg)
        blue = [statistics.median(at(scene, g, d*math.cos(angle+b*.003), d*math.sin(angle+b*.003))[2]
                                  for b in (-1, 0, 1)) for d in range(190, 291)]
        inside, outside = statistics.median(blue[:6]), statistics.median(blue[-9:])
        return next((190+i for i in range(2, len(blue)-3)
                     if statistics.median(blue[i-2:i+3]) > (inside+outside)/2), 190)
    flow = [flow_edge(deg) for deg in (191, 197, 200, 203, 209)]
    assert flow[2] - max(flow[1], flow[3]) <= 12, ('A narrow dark needle still cuts the sky', flow)

    def ray_annulus(stage):
        scene, g = frame(stage)
        angles = (i*math.tau/360 for i in range(360))
        reds = sorted(at(scene, g, 220*math.cos(a), 220*math.sin(a))[0] for a in angles)
        return statistics.mean(reds[36:-36])
    ray_early, ray_peak = ray_annulus('rays--41'), ray_annulus('rays--31')
    assert ray_peak > ray_early + 5, (ray_early, ray_peak, 'Missing radial light in the actual backbuffer')

    waiting, linked = set(), set()
    for elapsed in (4, 8, 12, 16, 24, 32, 48, 57):
        scene, g = frame(f'link-{elapsed}')
        for i, node in enumerate(g['stars']):
            x, y = round(node['x']), round(node['y'])
            if not (25 < x < scene.width-25 and 110 < y < scene.height-85):
                continue
            red = neutral = 0
            # Sample the arms rather than the naturally bright center shared by both states.
            for dx, dy in axes[:4]:
                for d in range(5, 12):
                    for j in (-1, 0, 1):
                        r, gc, b = scene.getpixel((x+dx*d+dy*j, y+dy*d+dx*j))
                        red += r > 45 and r-gc > 27
                        neutral += min(r, gc, b) > 40 and r-gc < 18
            if elapsed < node['end'] and red >= 12 and neutral <= 2:
                waiting.add(i)
            if elapsed >= node['end'] and neutral >= 20 and neutral > red:
                linked.add(i)
    assert waiting & linked, ('No individual node was captured red before contact and white after it', waiting, linked)

    scene, geometry = frame('offscreen')
    assert geometry['coreX'] + 184 * geometry['zoomX'] < 0, geometry
    # Camera shifts left of the entire circle; look for the white tip at the left viewport inset.
    y = round(geometry['coreY'])
    arrow_pixels = sum(white(p, 100) for p in scene.crop((25, y - 10, 43, y + 11)).getdata())
    assert arrow_pixels >= 8, ('Missing off-screen refuge chevron', arrow_pixels)
    return dict(beats=beats, glyphsBefore=glyphs_before, glyphsAfter=glyphs_after,
                rubyStars=stars, offscreenChevronPixels=arrow_pixels,
                inkRadiusRange=[min(radii), max(radii)],
                inkMedianFeather=statistics.median(widths), inkFlowRadii=flow, rayAnnulusRed=[ray_early, ray_peak],
                redToWhiteNodes=sorted(waiting & linked))
