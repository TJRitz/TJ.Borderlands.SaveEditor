#!/usr/bin/env python3
"""Extract Borderlands 4 weapon stat/name DATA VALUES into TJ's own
compact C# tables (Oak2StatData.cs).

Source data: SuperExboom's Borderlands4-SaveEditor data files
(data/item/item_name_index.json). SuperExboom told TJ on Discord
2026-12-26 he holds no rights to the in-game data and TJ is free to
use the data however he likes; his editor program code is AGPL-3.0.
This script reads data values only and copies no code. The generated
table format is TJ's own; the 35 MB source index is not shipped.

Usage: extract-bl4-stat-data.py <item_name_index.json> <output.cs>
"""
import json, sys, collections

src, out = sys.argv[1], sys.argv[2]
d = json.load(open(src))
pr = d['part_refs']
native = d['weapon_native_model']

def cs(s):
    return '"' + str(s).replace('\\', '\\\\').replace('"', '\\"') + '"'

def num(x):
    return ('%.6g' % float(x))

lines = []
lines.append('''/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 weapon stat and name data tables, generated
 * by tools/extract-bl4-stat-data.py. Do not hand-edit; rerun
 * the extractor instead.
 *
 * Data values: in-game Borderlands 4 data extracted by
 * SuperExboom (https://github.com/superexboom), who told TJ
 * on 2026-12-26 that he holds no rights to the in-game data
 * and TJ is free to use it however he likes. Credited in the
 * editor Updates tab. No SuperExboom program code is used;
 * his editor is AGPL-3.0 and stays his. Snapshot: game data
 * as of 2026-10-26.
 *
 * Borderlands is a trademark of Gearbox / 2K; this fan
 * editor is not affiliated with or endorsed by them.
 */

using System.Collections.Generic;

namespace TJ.Borderlands.SaveFormats
{
    internal static class Oak2StatData
    {''')

# Rarity scales
lines.append('        // Rarity -> stat-point scale.')
lines.append('        internal static readonly Dictionary<string, double> RarityScales =')
lines.append('            new Dictionary<string, double>')
lines.append('        {')
for k, v in native['rarity_scales'].items():
    lines.append(f'            {{ {cs(k)}, {num(v)} }},')
lines.append('        };')
lines.append('')

# Per-stat scalar / invert / manufacturer multipliers
lines.append('        // Stat -> scalar, invert flag, manufacturer multipliers.')
lines.append('        internal sealed class StatInfo')
lines.append('        {')
lines.append('            public double Scalar;')
lines.append('            public bool Invert;')
lines.append('            public Dictionary<string, double> ManufacturerMultipliers;')
lines.append('        }')
lines.append('')
lines.append('        internal static readonly Dictionary<string, StatInfo> Stats =')
lines.append('            new Dictionary<string, StatInfo>')
lines.append('        {')
for attr, info in native['stats'].items():
    mults = info.get('manufacturer_multipliers', {})
    mult_cs = ', '.join(f'{{ {cs(k)}, {num(v)} }}' for k, v in mults.items())
    lines.append(
        f'            {{ {cs(attr)}, new StatInfo {{ Scalar = {num(info["scalar"])}, '
        f'Invert = {"true" if info.get("invert") else "false"}, '
        f'ManufacturerMultipliers = new Dictionary<string, double> {{ {mult_cs} }} }} }},')
lines.append('        };')
lines.append('')

# Part stat points: "root:part" -> "Attr=points;Attr=points"
points = {}
for key, v in pr.items():
    root = int(key.split(':')[0])
    if not (2 <= root <= 27):
        continue
    agg = collections.Counter()
    for m in v.get('weapon_stat_modifiers', []):
        if 'attr' in m and m.get('constant') is not None:
            agg[m['attr']] += float(m['constant'])
    agg = {a: p for a, p in agg.items() if p != 0}
    if agg:
        points[key] = ';'.join(f'{a}={num(p)}' for a, p in sorted(agg.items()))
lines.append('        // Weapon part stat points, keyed "root:part",')
lines.append('        // value "Attr=points;Attr=points".')
lines.append('        internal static readonly Dictionary<string, string> PartPoints =')
lines.append('            new Dictionary<string, string>')
lines.append('        {')
for k in sorted(points, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {cs(points[k])} }},')
lines.append('        };')
lines.append('')

# Barrel titles + comp rarity/names
titles = {}
comps = {}
for key, v in pr.items():
    root = int(key.split(':')[0])
    if not (2 <= root <= 27):
        continue
    if v['category'] == 'barrel' and v.get('name', {}).get('en'):
        titles[key] = v['name']['en']
    if v['category'] == 'inv_comp':
        rar = v.get('rarity') or ''
        name = (v.get('name') or {}).get('en', '')
        if rar or name:
            comps[key] = f'{rar}|{name}'
lines.append('        // Barrel part -> generated title word(s).')
lines.append('        internal static readonly Dictionary<string, string> BarrelTitles =')
lines.append('            new Dictionary<string, string>')
lines.append('        {')
for k in sorted(titles, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {cs(titles[k])} }},')
lines.append('        };')
lines.append('')
lines.append('        // Rarity component -> "Rarity|NamedTitle" (title')
lines.append('        // only for named legendary/pearl components).')
lines.append('        internal static readonly Dictionary<string, string> RarityComponents =')
lines.append('            new Dictionary<string, string>')
lines.append('        {')
for k in sorted(comps, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {cs(comps[k])} }},')
lines.append('        };')
lines.append('')

# Strategies: thresholds + native names per root
lines.append('        // Stat-prefix strategy per weapon root:')
lines.append('        // thresholds "Attr:first:second;..." and name')
lines.append('        // rows "kind|Attr+Attr|priority|Word".')
lines.append('        internal sealed class Strategy')
lines.append('        {')
lines.append('            public string Thresholds;')
lines.append('            public string[] Names;')
lines.append('        }')
lines.append('')
lines.append('        internal static readonly Dictionary<long, Strategy> Strategies =')
lines.append('            new Dictionary<long, Strategy>')
lines.append('        {')
for root in sorted(d['weapon_strategies'], key=int):
    s = d['weapon_strategies'][root]
    th = ';'.join(
        f"{a}:{num(t['first'])}:{num(t['second'])}"
        for a, t in s['thresholds'].items() if t.get('first') is not None)
    names = []
    for n in s.get('native_names', []):
        names.append(f"{n['kind']}|{'+'.join(n['attrs'])}|{num(n['priority'])}|{n['en']}")
    lines.append(f'            {{ {root}, new Strategy {{ Thresholds = {cs(th)}, Names = new[] {{')
    for n in names:
        lines.append(f'                {cs(n)},')
    lines.append('            } } },')
lines.append('        };')
lines.append('')

# Base card values from datatable resolved values on parts:
# magazine size, fire rate, spread per root:part where present.
basevals = {}
for key, v in pr.items():
    root = int(key.split(':')[0])
    if not (2 <= root <= 27):
        continue
    vals = {}
    for e in v.get('weapon_attribute_effects', []):
        attr = e.get('attribute')
        if attr not in ('weapon_fire_rate', 'weapon_spread',
                        'weapon_reload_time', 'weapon_max_loaded_ammo'):
            continue
        for ref in e.get('datatable_refs', []):
            if ref.get('value') is not None:
                try:
                    vals[attr] = float(ref['value'])
                except (TypeError, ValueError):
                    pass
    for m in v.get('weapon_stat_modifiers', []):
        for ref in m.get('datatable_refs', []):
            col = ref.get('column', '')
            if col == 'MaxloadedAmmo_Value' and ref.get('value') is not None:
                try:
                    vals['weapon_max_loaded_ammo'] = float(ref['value'])
                except (TypeError, ValueError):
                    pass
    if vals:
        basevals[key] = ';'.join(f'{a}={num(x)}' for a, x in sorted(vals.items()))
lines.append('        // Base card values carried by a part (barrel fire')
lines.append('        // rate/spread, magazine size), keyed "root:part".')
lines.append('        internal static readonly Dictionary<string, string> PartBaseValues =')
lines.append('            new Dictionary<string, string>')
lines.append('        {')
for k in sorted(basevals, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {cs(basevals[k])} }},')
lines.append('        };')

# Root manufacturer/type, initializers, part scale/add effects,
# elemental damage scalar parts (full ratio model).
lines.append('        // Weapon root -> "manufacturer|type".')
lines.append('        internal static readonly Dictionary<long, string> Roots =')
lines.append('            new Dictionary<long, string>')
lines.append('        {')
typemap = {'weapon_ps':'Pistol','weapon_sg':'Shotgun','weapon_ar':'AssaultRifle','weapon_sm':'SMG','weapon_sr':'Sniper'}
for root in sorted(native['items'], key=int):
    it = native['items'][root]
    lines.append(f'            {{ {root}, {cs(it["manufacturer"] + "|" + typemap.get(it["base_type"], ""))} }},')
lines.append('        };')
lines.append('')
for name, table in (('TypeInitializers', native['type_initializers']),
                    ('ManufacturerInitializers', native['manufacturer_initializers'])):
    lines.append(f'        internal static readonly Dictionary<string, string> {name} =')
    lines.append('            new Dictionary<string, string>')
    lines.append('        {')
    for k, vals in table.items():
        joined = ';'.join(f'{a}={num(x)}' for a, x in sorted(vals.items()))
        lines.append(f'            {{ {cs(k.lower())}, {cs(joined)} }},')
    lines.append('        };')
    lines.append('')
attr2under = {'Damage':'weapon_damage','CritDamage':'weapon_damage_modifier_add_critical_hit',
 'FireRate':'weapon_fire_rate','ReloadSpeed':'weapon_reload_time','MagSize':'weapon_max_loaded_ammo',
 'Accuracy':'weapon_spread','ElementalPower':'weapon_damage_modifier_base_status_effect_damage',
 'ADSProficiency':'weapon_zoom_duration'}
under2attr = {v:k for k,v in attr2under.items()}
effects = {}
elemental = {}
for key, v in pr.items():
    if ':' not in key:
        continue
    try:
        root = int(key.split(':')[0])
    except ValueError:
        continue
    if not (2 <= root <= 27):
        continue
    scales = collections.Counter()
    adds = collections.Counter()
    has_scale = collections.defaultdict(lambda: 1.0)
    for e in v.get('weapon_attribute_effects', []):
        attr = under2attr.get(e.get('attribute'))
        if not attr:
            continue
        bm = e.get('use_mode_bitmask')
        if bm is not None and not (int(bm) & 1):
            continue
        val = None
        if e.get('constant') is not None:
            try: val = float(e['constant'])
            except (TypeError, ValueError): val = None
        if val is None:
            for ref in e.get('datatable_refs', []):
                if ref.get('value') is not None:
                    try: val = float(ref['value']); break
                    except (TypeError, ValueError): pass
        if e.get('modifier_type') in ('ScaleMultiply', 'ScaleSimple'):
            has_scale[attr] *= 1.0 if val is None else val
        elif e.get('modifier_type') in ('PreAdd', 'PostAdd'):
            adds[attr] += 0.0 if val is None else val
    parts_out = []
    for attr, x in sorted(has_scale.items()):
        if x != 1.0:
            parts_out.append(f'S:{attr}={num(x)}')
    for attr, x in sorted(adds.items()):
        if x != 0:
            parts_out.append(f'A:{attr}={num(x)}')
    if parts_out:
        effects[key] = ';'.join(parts_out)
    if v['category'] == 'body_ele':
        for m in v.get('weapon_stat_modifiers', []):
            if m.get('source_aspect') == 'weapon_element_damage_scalar':
                elemental[key] = float(m['constant'])
lines.append('        // Part scale/add effects per stat, keyed')
lines.append('        // "root:part", value "S:Attr=x;A:Attr=y".')
lines.append('        internal static readonly Dictionary<string, string> PartEffects =')
lines.append('            new Dictionary<string, string>')
lines.append('        {')
for k in sorted(effects, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {cs(effects[k])} }},')
lines.append('        };')
lines.append('')
lines.append('        // Elemental body part -> damage scalar (0.8).')
lines.append('        internal static readonly Dictionary<string, double> ElementalScalars =')
lines.append('            new Dictionary<string, double>')
lines.append('        {')
for k in sorted(elemental, key=lambda x: (int(x.split(':')[0]), int(x.split(':')[1]))):
    lines.append(f'            {{ {cs(k)}, {num(elemental[k])} }},')
lines.append('        };')
lines.append('')

lines.append('    }')
lines.append('}')

open(out, 'w').write('\n'.join(lines) + '\n')
print(f'points {len(points)} titles {len(titles)} comps {len(comps)} basevals {len(basevals)} -> {out}')
