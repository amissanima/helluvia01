"""Check the production outfit art before packaging; run with Python + Pillow."""
from pathlib import Path
from runpy import run_path
from PIL import Image

metrics = run_path(str(Path(__file__).resolve().parents[1] / 'integration-wands/armor_measurements.py'))
cape_brass, hip_holes, unrooted_robe_pixels = (metrics[k] for k in ('cape_brass', 'hip_holes', 'unrooted_robe_pixels'))

ROOT = Path(__file__).resolve().parents[2] / 'Content/Items/Armor/CrimsonReliquary'
for name, slot, columns, rows in [('Hood', 'Head', 1, 20), ('Mantle', 'Body', 9, 4), ('Treads', 'Legs', 1, 20)]:
    stem = f'CrimsonReliquary{name}'
    assert (ROOT / f'{stem}.png').is_file(), f'Missing inventory art for {name}'
    base = f'{stem}_{slot}'
    wide_size = (1728, 1140) if slot == 'Body' else (960, 912)
    for suffix, size in [('', (40 * columns, 56 * rows)), ('_Mask', (40 * columns, 56 * rows)),
                         ('_Wide', wide_size), ('_Wide_Mask', wide_size)]:
        with Image.open(ROOT / f'{base}{suffix}.png') as image:
            assert image.mode == 'RGBA' and image.size == size, (base, suffix, image.mode, image.size)
            assert set(image.getchannel('A').tobytes()) <= {0, 255}, (base, suffix, 'nonbinary alpha')
            if not suffix.endswith('Mask'):
                assert image.getbbox(), base
    with Image.open(ROOT / f'{base}_Wide.png') as im:
        if slot == 'Body':
            assert all(cape_brass(im.crop((x, 912, x + 192, 1140))) > 30 for x in (0, 192)), 'Missing a running glove'
            assert not im.crop((384, 912, 1728, 1140)).getbbox(), 'Extra art in the running pose row'
            # Neither running sleeve should carry a second set of shoulder hardware.
            for x, sleeve in [(0, (53, 100, 81, 117)), (192, (112, 95, 142, 114))]:
                arm = im.crop((x, 912, x + 192, 1140))
                assert cape_brass(arm.crop(sleeve)) == 0, 'Running sleeve duplicates the brass shoulder trim'
        if slot == 'Legs':
            stride = [im.crop((r % 5 * 192, r // 5 * 228, (r % 5 + 1) * 192, (r // 5 + 1) * 228)) for r in range(5, 20)]
            assert len({cell.getchannel('A').tobytes() for cell in stride}) == 15
        if slot == 'Head':
            assert im.crop((0, 0, 192, 30)).getbbox(), 'Tall hood must extend beyond the native cell'
            assert im.getchannel('A').getpixel((93, 22)) == 255, 'The neutral hood fabric must not cut out to sky'
            with Image.open(ROOT / f'{base}_Wide_Glow.png') as glow:
                # Idle jewel is just forward of the waist buckle in the supplied pose.
                # The native head and torso layers have the same horizontal draw pivot.
                bounds = glow.crop((0, 0, 192, 228)).getbbox()
                assert bounds, 'Idle jewel needs a populated glow mask'
                left, _, right, _ = bounds
                assert 113 <= (left + right) / 2 <= 123, 'Jewel must align with the forward side of the torso'


def wide_cell(image, row):
    x, y = row % 5 * 192, row // 5 * 228
    return image.crop((x, y, x + 192, y + 228))


with Image.open(ROOT / 'CrimsonReliquaryCape.png') as im:
    assert im.size == (960, 912)
    assert len({im.crop((r % 5 * 192, r // 5 * 228, (r % 5 + 1) * 192, (r // 5 + 1) * 228)).tobytes() for r in range(5, 20)}) == 15
    brass = [cape_brass(wide_cell(im, i)) for i in range(20)]
with Image.open(ROOT / 'CrimsonReliquaryTreads_Legs_Wide.png') as im:
    holes = [hip_holes(wide_cell(im, i)) for i in range(20)]
    islands = [unrooted_robe_pixels(wide_cell(im, i)) for i in range(20)]
assert max(brass) == max(holes) == max(islands) == 0, (f'Cape brass pixels per pose: {brass}; '
    f'open hip pixels per pose: {holes}; disconnected pixels per pose: {islands}')
print('PASS: 20 atlas rows; zero cape brass, open hip pixels or unrooted robe/boot pixels')
