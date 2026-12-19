# Crimson Reliquary outfit art and verification

The six item/native sprite textures and the padded/display atlases are adapted from the supplied 2688×1512 art. The atlas does not contain full character frames: hood, torso, two shoulders, sleeves, legs, jewel and cape are separate. The native frame drives each layer. The robe has separate foot contacts and flutter; the trailing cape has its own poses behind the mantle. Colors and silhouettes were resampled for Terraria, not reproduced at source resolution.

The reference's full-body cape is occluded by the near gauntlet. Sample only the clean fabric edge and draw the hidden fold separately; the composite arm cells own both gloves. The cape follows the submitted torso transform while still drawing behind it. Sleeve cloth extends from a shoulder socket under each rotated cutout, including the airborne cells where Terraria omits the separate shoulder draws. For the legs, pin each cloth panel at the waist and shift the hem. The underskirt and two rooted shins cover the hip seam without filling the gap between the moving feet; when a foot lifts, its toe guard clears the hem. The Treads draw the standing cell on descent (`velocity.Y * gravDir > 0`) without changing Terraria's leg frame, physics, or the cape and arm poses.

While running on foot, the Mantle samples two fixed padded cells: the near sleeve trails behind its shoulder, and the far glove tucks behind the torso. These cells are drawn separately from the reference cutouts so the brass shoulder trim isn't repeated on the forearm. Charcoal sleeves, brass bracers, dark wrist seams and leather fingers share one outline against the cape. The existing shoulder pads follow the torso bob. The extra cells are display-only and do not replace any native item-use, idle, or airborne frame. The head, cape, and legs still advance through the gait.

From the repository root (`Pillow` is required):

```sh
python -B testing/crimson-reliquary/derive_art.py <reference.png> Content/Items/Armor/CrimsonReliquary
python -B testing/crimson-reliquary/check_assets.py
python -B testing/integration-wands/WandPeerProbeRunner.py --single --scenario crimson-reliquary --timeout 240 --package <isolated>/Mods/helluvia01.tmod --fixtures <private-fixtures>
```

Craft the pieces at a **Loom**. Each takes one Ruby and two Iron or Lead Bars; add four Silk for the Hood, six for the Mantle, and five for the Treads. Equip them in the head, body, and legs vanity slots. They give no defense.

The probe verifies the vanity slots and Loom recipes, then observes live draw submissions in both body framings and facings. Across grounded gait rows 7–19 it checks that both arm sources and their torso-relative transforms stay fixed, the pads track the torso, and the head, cape and legs still animate. It also checks idle, jump, descent with the standing Treads art, landing, and a sword swing both stationary and mid-stride. The private run directory contains `report.json` with the exact package hash and attachment measurements, plus two contact sheets and four 13-frame GIFs under `owner`. The other armor sets retain their swinging-arm checks under `armor-motion`.
