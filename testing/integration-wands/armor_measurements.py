"""Verify actual draw submissions and armor pose changes; compose unretouched client crops."""
from itertools import product

SETS = ('indexwright', 'relayweaver')
AVATARS = ('male', 'female')
FACINGS = ('right', 'left')
PHASES = ('stand', 'walk-7', 'walk-11', 'walk-15', 'jump', 'land', 'use')
CRIMSON_PHASES = (*PHASES[:5], 'fall', *PHASES[5:], 'moving-use')
WALK = PHASES[1:4]
PIECES = ('head', 'torso', 'back-arm', 'front-arm', 'back-shoulder', 'front-shoulder', 'legs')


def characterize_atlas(path, padded=False):
    from PIL import Image

    with Image.open(path) as png:
        rgba = png.convert('RGBA')
    w, h = (192, 228) if padded else (40, 56)
    assert rgba.width % w == 0 and rgba.height % h == 0, (path, rgba.size)
    count = 0
    art = set()
    for x, y in product(range(0, rgba.width, w), range(0, rgba.height, h)):
        cell = rgba.crop((x, y, x + w, y + h))
        if bounds := cell.getbbox():
            trimmed = cell.crop(bounds)
            count += 1
            art.add((trimmed.size, trimmed.tobytes()))
    return {'path': str(path), 'size': list(rgba.size), 'paintedCells': count, 'trimmedArt': len(art)}


def cape_brass(cell):
    # Brass has a green-to-blue gap that the red trim and charcoal do not.
    return sum(a > 0 and r >= 85 and g >= 55 and r-g <= 52 and g-b >= 18
               for r, g, b, a in cell.get_flattened_data())


def hip_holes(cell):
    # The upper inner robe should not part; the feet below it can and should.
    return cell.getchannel('A').crop((80, 142, 119, 158)).histogram()[0]


def unrooted_robe_pixels(cell):
    from PIL import ImageDraw

    mask = cell.getchannel('A')
    if mask.getpixel((92, 133)) != 255:
        return mask.histogram()[255]
    ImageDraw.floodfill(mask, (92, 133), 128)
    return mask.histogram()[255]


def pose_alpha(sample, image):
    """Rasterize one submitted texture cell into a shared 3x world lattice."""
    from math import ceil, cos, floor, sin

    ox, oy = sample['origin']
    px, py = sample['xy']
    sx, sy = sample.get('scale', (1/3, 1/3))
    c, s = cos(sample['rotation']), sin(sample['rotation'])
    w, h = image.size
    alpha = image.getchannel('A')
    if not (bounds := alpha.getbbox()):
        return set()
    corners = [(3*(px + c*(x-ox)*sx - s*(y-oy)*sy), 3*(py + s*(x-ox)*sx + c*(y-oy)*sy))
               for x in (0, w) for y in (0, h)]
    ink = alpha.load()
    points = set()
    for y in range(floor(min(b for a, b in corners)), ceil(max(b for a, b in corners))):
        v = (y + .5)/3 - py
        for x in range(floor(min(a for a, b in corners)), ceil(max(a for a, b in corners))):
            u = (x + .5)/3 - px
            i = floor((c*u + s*v)/sx + ox)
            j = floor((-s*u + c*v)/sy + oy)
            if sample['flip'] & 1:
                i = w-1-i
            if sample['flip'] & 2:
                j = h-1-j
            if bounds[0] <= i < bounds[2] and bounds[1] <= j < bounds[3] and ink[i, j] >= 128:
                points.add((x, y))
    return points


def arm_joint(draws, cell, side, torso):
    arm = pose_alpha(draws[f'{side}-arm'], cell(draws[f'{side}-arm'], 'body'))
    anchor = torso
    if shoulder := draws.get(f'{side}-shoulder'):
        attached_shoulder = pose_alpha(shoulder, cell(shoulder, 'body'))
        if len(attached_shoulder & torso) >= 18:
            anchor = anchor | attached_shoulder
    # Count only the paint connected to the mount; overlapping stray fragments
    # do not prove that the visible sleeve/glove connects to the shoulder.
    roots = arm & anchor
    remaining = arm - roots
    pending = list(roots)
    while pending:
        x, y = pending.pop()
        for p in ((x+1,y), (x-1,y), (x,y+1), (x,y-1)):
            if p in remaining:
                remaining.remove(p)
                pending.append(p)
    return {'overlap': len(roots), 'loose': len(remaining)}


def rig_metrics(frames, owner):
    from math import cos, floor, sin
    from PIL import Image

    atlases = {}
    for slot in ('body', 'legs', 'cape'):
        with Image.open(owner / f'atlas-crimson-reliquary-{slot}.png') as png:
            atlases[slot] = png.convert('RGBA')

    def cell(sample, slot):
        x, y, w, h = sample['src']
        assert (w, h) == (192, 228), (slot, sample)
        return atlases[slot].crop((x, y, x + w, y + h))

    def torso_waist_points(sample, image, start, end):
        # Map opaque albedo pixels into the 3x world lattice using the actual
        # draw cache; left-facing local X is flipped before applying the pivot.
        ox, oy = sample['origin']
        px, py = sample['xy']
        sx, sy = sample.get('scale', (1/3, 1/3))  # older padded baseline logs
        c, s = cos(sample['rotation']), sin(sample['rotation'])
        alpha = image.getchannel('A')
        result = set()
        for y in range(start, end):
            for x in range(75, 120):
                if not alpha.getpixel((x, y)):
                    continue
                u = ((191-x if sample['flip'] & 1 else x) + .5 - ox) * sx
                v = (y + .5 - oy) * sy
                result.add((floor(3 * (px + c*u - s*v)), floor(3 * (py + s*u + c*v))))
        return result

    results = []
    for frame in frames:
        draws = {d['piece']: d for d in frame['samples']}
        torso, legs, cape = (draws[p] for p in ('torso', 'legs', 'cape'))
        torso_hip = torso_waist_points(torso, cell(torso, 'body'), 128, 145)
        leg_art = cell(legs, 'legs')
        leg_hip = torso_waist_points(legs, leg_art, 121, 145)
        gloves = [d for d in frame['samples'] if d['piece'] in ('front-arm', 'back-arm')]
        torso_alpha = pose_alpha(torso, cell(torso, 'body'))
        results.append({
            'frame': frame['file'], 'hipHoles': hip_holes(leg_art), 'unrootedPixels': unrooted_robe_pixels(leg_art),
            'waistOverlap': len(torso_hip & leg_hip), 'capeBrass': cape_brass(cell(cape, 'cape')),
            'capeTracksTorso': all(cape[k] == torso[k] for k in ('xy', 'origin', 'scale', 'rotation', 'flip') if k in cape),
            'gloveLayers': len({d['piece'] for d in gloves if cape_brass(cell(d, 'body')) > 30}),
            'armDraws': len(gloves),
            'armJoints': {side: arm_joint(draws, cell, side, torso_alpha) for side in ('front', 'back')},
        })
    return results


def verify_armor(report, events, owner, *, crimson=False):
    from PIL import Image, ImageDraw, ImageSequence

    frames = [e['data'] for e in events if e['kind'] == 'armorFrame']
    poses = {(r['set'], r['avatar'], r['facing'], r['phase']): r for r in frames}
    sets = ('crimson-reliquary',) if crimson else SETS
    phases = CRIMSON_PHASES if crimson else PHASES
    pieces = PIECES + ('cape',) if crimson else PIECES
    trials = tuple(product(sets, AVATARS, FACINGS))
    expected = {t + (phase,) for t in trials for phase in phases}
    capture_errors = [e['data'] for e in events if e['kind'] == 'armorError']
    assert not capture_errors, capture_errors
    assert len(poses) == len(frames) and poses.keys() == expected, (expected - poses.keys(), poses.keys() - expected)
    assert [e['data']['trials'] for e in events if e['kind'] == 'armorDone'] == [len(trials)]
    if crimson:
        assert len([e for e in events if e['kind'] == 'armorVanity']) == 3

    errors: list[str] = []
    variants_by_trial: dict[str, dict[str, dict[str, int]]] = {}
    sheets: list[str] = []
    report['armorMotion'] = {'frameCount': len(frames), 'trials': variants_by_trial, 'errors': errors, 'sheets': sheets}
    report['armorMotion']['atlases'] = {
        f'{outfit}/{slot}': characterize_atlas(owner / f'atlas-{outfit}-{slot}.png', crimson)
        for outfit, slot in product(sets, ('head', 'body', 'legs', 'cape') if crimson else ('head', 'body', 'legs'))
    }
    if crimson:
        stride = [e['data'] for e in events if e['kind'] == 'armorStride']
        assert sorted((r['avatar'], r['facing'], r['row']) for r in stride) == sorted(product(AVATARS, FACINGS, range(7, 20))), 'Missing or duplicate live stride rows'
        cycles = []
        running_arms = {}
        report['armorMotion']['runningArms'] = running_arms
        gait_sheet = Image.new('RGB', (13*128, 4*156), '#221e2c')
        labels = ImageDraw.Draw(gait_sheet)
        for ix, (avatar, facing) in enumerate(product(AVATARS, FACINGS)):
            gif = []
            group = sorted((r for r in stride if (r['avatar'], r['facing']) == (avatar, facing)), key=lambda r: r['row'])
            trial = f'{avatar}/{facing}'
            running_arms[trial] = {}
            for piece in ('front-arm', 'back-arm'):
                draws = [[s for s in r['samples'] if s['piece'] == piece] for r in group]
                if any(len(row) != 1 for row in draws):
                    errors.append(f'{trial}: expected exactly one {piece} in every gait row')
                    continue
                sources = sorted({tuple(s['src']) for (s,) in draws})
                arts = {s['cell']['ColorHash'] for (s,) in draws}
                running_arms[trial][piece] = {'sources': sources, 'artCount': len(arts)}
                if len(sources) != 1 or len(arts) != 1:
                    errors.append(f'{trial}: {piece} is not fixed across gait rows 7–19: {sources}')
                local = set()
                for r, (arm,) in zip(group, draws, strict=True):
                    torso = next(s for s in r['samples'] if s['piece'] == 'torso')
                    local.add(tuple(round(arm['xy'][i] - torso['xy'][i], 3) for i in range(2)) +
                              (*arm['origin'], *arm['scale'], arm['rotation'] - torso['rotation']))
                running_arms[trial][piece]['torsoRelativeTransforms'] = len(local)
                if len(local) != 1:
                    errors.append(f'{trial}: {piece} transforms vary relative to the running torso')
                for phase in ('stand', 'jump', 'fall', 'use', 'moving-use'):
                    if any(tuple(s['src']) in sources for s in poses['crimson-reliquary', avatar, facing, phase]['samples'] if s['piece'] == piece):
                        errors.append(f'{trial}: {piece} running art overrides {phase}')
            for r in group:
                by_piece = {s['piece']: s for s in r['samples']}
                for piece in ('front-shoulder', 'back-shoulder'):
                    shoulder = by_piece.get(piece)
                    if not shoulder or any(shoulder[k] != by_piece['torso'][k] for k in ('xy', 'origin', 'scale', 'rotation', 'flip')):
                        errors.append(f'{trial}: {piece} does not follow the torso at gait row {r["row"]}')
            for piece in ('legs', 'cape', 'head'):
                arts = {s['cell']['ColorHash'] for r in group for s in r['samples'] if s['piece'] == piece}
                if len(arts) < 3:
                    errors.append(f'{trial}: {piece} stopped animating during gait')
            for col, r in enumerate(group):
                with Image.open(owner / r['file']) as png:
                    assert png.size == (r['width'], r['height'])
                    x, y = (round(coord) for coord in r['center'])
                    box = (x - 64, y - 86, x + 64, y + 50)
                    assert 0 <= box[0] < box[2] <= png.width and 0 <= box[1] < box[3] <= png.height, box
                    crop = png.convert('RGB').crop(box)
                    gait_sheet.paste(crop, (col*128, ix*156+20))
                    labels.text((col*128+4, ix*156+4), f'{avatar} {facing} {r["row"]}', fill='white')
                    gif.append(crop.resize((256, 272), Image.Resampling.NEAREST))
            assert len({frame.tobytes() for frame in gif}) == len(gif), 'Duplicate live gait captures'
            animation = owner / f'armor-crimson-reliquary-stride-{avatar}-{facing}.gif'
            gif[0].save(animation, save_all=True, append_images=gif[1:], duration=70, loop=0)
            with Image.open(animation) as playback:
                assert sum(1 for _ in ImageSequence.Iterator(playback)) == len(gif)
            cycles.append({'gif': str(animation), 'frameCount': len(gif), 'frameDelayMs': 70})
        sheet_path = owner / 'armor-crimson-reliquary-all-strides.png'
        gait_sheet.save(sheet_path)
        report['armorMotion']['stride'] = {'frameCount': len(stride), 'sheet': str(sheet_path), 'cycles': cycles}
        metrics = rig_metrics(frames + stride, owner)
        report['armorMotion']['rig'] = metrics
        for m in metrics:
            if (m['capeBrass'] or m['hipHoles'] or m['unrootedPixels'] or m['waistOverlap'] < 400 or not m['capeTracksTorso']
                    or m['gloveLayers'] != 2 or m['armDraws'] != 2
                    or any(j['overlap'] < 45 or j['loose'] > 15 for j in m['armJoints'].values())):
                errors.append(f'Crimson rig: {m}')

    def require(value, message):
        if not value:
            errors.append(message)

    def select(frame, piece):
        return [s for s in frame['samples'] if s['piece'] == piece]

    def distinct(rows, piece, key, phases):
        return len({tuple(s['src']) if key == 'src' else s['cell'].get(key)
                    for phase in phases for s in select(rows[phase], piece) if key == 'src' or s['cell'].get(key) is not None})

    # 104 × 124 backbuffer pixels around the real on-screen player center.
    # Preserve backbuffer colors; nearest-neighbor scaling is only for readability.
    cw, ch = (150, 158) if crimson else (156, 186)
    for outfit in sets:
        sheet = Image.new('RGB', (len(phases) * cw, len(AVATARS) * len(FACINGS) * (ch + 22)), '#221e2c')
        label = ImageDraw.Draw(sheet)
        for row_index, (avatar, facing) in enumerate(product(AVATARS, FACINGS)):
            trial = f'{outfit}/{avatar}/{facing}'
            rows = {phase: poses[outfit, avatar, facing, phase] for phase in phases}
            crops = {}
            for col, (phase, r) in enumerate(rows.items()):
                key = f'{trial}/{phase}'
                assert r['file'] == f'armor-{outfit}-{avatar}-{facing}-{phase}.png', key
                with Image.open(owner / r['file']) as png:
                    assert png.size == (r['w'], r['h']), key
                    x, y = (round(coord) for coord in r['center'])
                    box = (x - 75, y - 94, x + 75, y + 64) if crimson else (x - 52, y - 64, x + 52, y + 60)
                    assert 0 <= box[0] < box[2] <= png.width and 0 <= box[1] < box[3] <= png.height, (key, box)
                    crop = png.convert('RGB').crop(box)
                    crops[phase] = crop.tobytes()
                    sheet.paste(crop.resize((cw, ch), Image.Resampling.NEAREST), (col * cw, row_index * (ch + 22) + 22))
                label.text((col * cw + 4, row_index * (ch + 22) + 5), f'{avatar} {facing} {phase}', fill='white')
                side = 1 if facing == 'right' else -1
                require(r['direction'] == side, f'{key}: player did not face {facing}')
                if phase in WALK:
                    require(r['vx'] * side > 1 and r['vy'] == 0 and r['legRow'] == int(phase[5:]), f'{key}: not a grounded stride')
                elif phase == 'jump':
                    require(r['vy'] < -1 and r['legRow'] == 5, f'{key}: not a rising jump')
                elif phase == 'fall':
                    require(r['vy'] * r['gravDir'] > 2 and r['legRow'] == 5, f'{key}: not a genuine fall with the native airborne frame')
                elif phase in ('use', 'moving-use'):
                    require(r['animation'] > 0 and r['bodyRow'] != 0, f'{key}: no item-use animation')
                    if phase == 'moving-use':
                        require(r['vx'] * side > 1 and r['vy'] == 0 and 7 <= r['legRow'] <= 19, f'{key}: not using an item mid-stride')
                else:
                    require(abs(r['vx']) < .01 and abs(r['vy']) < .01 and r['legRow'] == 0, f'{key}: not idle on the ground')

                required = ('head', 'torso', 'back-arm', 'front-arm', 'legs')
                if crimson:
                    required += ('cape',)
                if phase != 'jump' and not crimson:
                    required += ('back-shoulder', 'front-shoulder')
                for piece in required:
                    require(len(select(r, piece)) == 1, f'{key}: expected exactly one {piece} draw submission')
                for s in r['samples']:
                    require(s['piece'] in pieces and s['cell']['Valid'] and s['cell']['Ink'] > 0,
                            f'{key}: unrecognized or empty {s["piece"]} cell {s["src"]}')
                    require(s['flip'] == (side < 0) and max(s['light'][:3]) > 0 and s['light'][3] > 0,
                            f'{key}: wrong facing or invisible {s["piece"]} submission')

            active = ('stand', *WALK, 'jump', 'use')
            variants = {piece: {
                'sources': distinct(rows, piece, 'src', active),
                'silhouettes': distinct(rows, piece, 'MaskHash', active),
                'art': distinct(rows, piece, 'ColorHash', active),
                'trimmedArt': distinct(rows, piece, 'TrimmedArtHash', active),
            } for piece in pieces}
            variants_by_trial[trial] = variants
            motion = ('legs', 'cape') if crimson else ('back-arm', 'front-arm', 'legs')
            for piece in motion:
                require(distinct(rows, piece, 'MaskHash', WALK) == len(WALK),
                        f'{trial}: {piece} silhouettes repeat across the sampled gait')
            for piece in ('back-arm', 'front-arm', 'legs'):
                require(distinct(rows, piece, 'MaskHash', ('stand', 'jump')) == 2,
                        f'{trial}: {piece} silhouette does not change on takeoff')
            if crimson:
                require(distinct(rows, 'legs', 'ColorHash', ('stand', 'fall')) == 1 and
                        distinct(rows, 'legs', 'src', ('stand', 'fall')) == 1,
                        f'{trial}: falling does not draw standing leg art')
            for piece in ('head', 'torso', 'back-arm', 'front-arm', 'legs'):
                require(distinct(rows, piece, 'ColorHash', ('stand', 'land')) == 1,
                        f'{trial}: {piece} did not restore idle after landing')
            for piece in ('front-arm', 'back-arm'):
                require(distinct(rows, piece, 'MaskHash', ('stand', 'use')) == 2,
                        f'{trial}: {piece} silhouette does not change during item use')
            require(len({crops[phase] for phase in active}) == len(active), f'{trial}: duplicate active backbuffer crops')
        name = f'armor-{outfit}-contact.png'
        sheet.save(owner / name)
        sheets.append(str(owner / name))

    # Mirroring is done by the normal renderer; the corresponding pose should
    # reference the same artwork in both directions, not another or blank row.
    for outfit, avatar, phase in product(sets, AVATARS, phases):
        if phase in ('use', 'moving-use'):
            continue  # a render may skip the first animation row during a swing
        left, right = (poses[outfit, avatar, facing, phase] for facing in FACINGS)
        def art(row):
            return sorted((s['piece'], tuple(s['src']), s['cell']['ColorHash'] or '') for s in row['samples'])
        require(art(left) == art(right), f'{outfit}/{avatar}/{phase}: facing changes which pose artwork is drawn')

    assert not errors, f'{len(errors)} armor checks failed (see report.json):\n' + '\n'.join(errors[:10])
    print(f'PASS: {len(frames)} backbuffer frames; armor layers, gait, jump and swing verified for {", ".join(sets)}', flush=True)
