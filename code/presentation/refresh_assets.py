"""Refresh the optional local image catalog without requesting missing files.
This changes neither statistics nor page code. The Windows launcher does the
same check automatically, so adding local pictures needs no code edits.
"""
import json
from pathlib import Path
from build_presentation_data import HERE, ROOT, read_csv


def refresh():
    path = HERE / 'assets/assets_manifest.json'
    if not path.exists():
        label = lambda s: ' '.join(w.title() for w in s.split('_'))
        groups = {
            'cards': [r['card_id'] for r in read_csv(ROOT / 'sim_data/final/cards.csv')],
            'relics': ['burning_blood', 'ring_of_the_snake', 'philosophers_stone', 'velvet_choker', 'sozu', 'ectoplasm'],
            'enemies': ['nibbit', 'shrinker_beetle', 'seapunk', 'byrdonis', 'coral']}
        singular = {'cards': 'card', 'relics': 'relic', 'enemies': 'enemy'}
        manifest = {'gameVersion': '0.114.0', 'credit': 'Images © Mega Crit; used for non-commercial classroom presentation only; not included in public repository.'}
        for group, ids in groups.items():
            manifest[group] = {key: {'file': f'game/{group}/{singular[group]}_{key}.png', 'label': label(key), 'source': None} for key in ids}
        manifest['live'] = {key: {'file': f'live/live-{key}.png', 'label': title, 'source': None} for key, title in [('baseline', 'Baseline 结果'), ('choker', 'Choker 对比'), ('bash', '删 Strike / Bash')]}
        path.parent.mkdir(exist_ok=True)
        path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    manifest = json.loads(path.read_text(encoding='utf-8-sig'))
    found = []
    for group in ('cards', 'relics', 'enemies', 'live'):
        for item in manifest.get(group, {}).values():
            target = (HERE / 'assets' / item['file']).resolve()
            if not target.is_relative_to((HERE / 'assets').resolve()):
                raise ValueError('Asset path must remain inside assets/')
            if target.is_file():
                found.append('assets/' + item['file'])
    (HERE / 'assets/available_assets.js').write_text('window.PRESENTATION_ASSETS = ' + json.dumps(sorted(found), ensure_ascii=False) + ';\n', encoding='utf-8')
    print(f'Optional images catalog: {len(found)} files; missing slots use local text fallback.')


if __name__ == '__main__':
    refresh()
