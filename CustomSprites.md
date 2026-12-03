# CustomSprites

Skin folders read by Casualties Together. Each species has the same layout.

```
CustomSprites/
├── Exp/
│   ├── default/                    slot 0, stock fallback
│   │   ├── Body/
│   │   ├── Head/
│   │   └── WoundView/
│   ├── slot1/                      custom slot
│   │   ├── Body/
│   │   ├── Head/
│   │   └── WoundView/              optional
│   ├── slot2/ ... slot9/           same layout
│   └── backups/
│       └── st3_20261101_191023/
│           ├── Body/
│           ├── Head/
│           └── WoundView/
├── Milky/                          same layout as Exp
├── Dune/                           same layout as Exp
├── backups/                        legacy root location, older builds
└── mp_cache/                       downloaded skin zips, <sha256>.zip
```

## Side sprites

`Body` and `Head` PNGs can have a facing suffix.

```text
Body/
  experimentUpTorso.png             shared sprite
  experimentUpTorso_left.png        facing left
  experimentUpTorso_right.png       facing right
```

- `_left` means facing left. It does not mean the left arm.
- Draw a side sprite as it appears on screen. The mod cancels the body mirror for it.
- A missing side file falls back to the shared file. A skin with no side sprites works as before.
- The `default` folder has a `_right` and a `_left` template for each Body and Head sprite. `_right` is the stock art. `_left` is the mirrored stock art.

## Per-limb sprites

The game draws five Body sprites on two limbs each: the upper arm, the forearm, the thigh, the crus, and the foot. Add `_front` or `_back` after the facing.

```text
Body/
  experimentFoot.png                shared, both feet
  experimentFoot_left.png           facing left, both feet
  experimentFoot_left_front.png     facing left, one foot
  experimentFoot_left_back.png      facing left, the other foot
```

- `_front` is `FootF`, the character's right limb. `_back` is `FootB`, the character's left limb.
- Fallback order: facing and copy, facing, copy, then the shared file.
- The copy suffix works in `Body`. A Head sprite has one copy.
- The hands already have one sprite each: `experimentHandF` and `experimentHandB`.
- The `default` folder has all four facing and copy templates for the five shared parts.
- The import, the backup, and the multiplayer package keep both suffixes.
- A `skin.json` file has `left` sprites only. PNG folders and multiplayer zips carry per-limb art.

## Notes

- Use these exact folder names: `Exp`, `Milky`, `Dune`, and lowercase `default`, `slot1` ... `slot9`.

- `default` is slot 0 on the numpad. The mod does not upload it.

- A slot holds PNGs in `Body` and `Head`. `WoundView` is optional.

- Backup folders use `st<slot>_<YYYYMMDD>_<HHMMSS>`. Current builds write them under `<species>/backups`.

- `mp_cache` keeps at most 32 entries. A full cache drops the oldest first.
