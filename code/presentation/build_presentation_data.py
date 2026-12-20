"""Read-only adapter: B's CSVs and approved presentation tables -> local JS.

No statistical estimation, fitting, inference, or simulation occurs here.
Run from any directory with Python 3.10+ (standard library only).
"""
import csv
import hashlib
import json
import math
import re
import subprocess
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
RESULTS = ROOT / 'results'
DOCS = ROOT / 'docs'


def typed(value):
    if value is None or value.strip() in ('', 'NaN', 'nan', 'Inf', '-Inf'):
        return None
    if re.fullmatch(r'-?\d+', value):
        return int(value)
    if re.fullmatch(r'-?\d+\.\d+(?:[eE][+-]?\d+)?', value):
        result = float(value)
        return result if math.isfinite(result) else None
    return value


def read_csv(path):
    with path.open(encoding='utf-8-sig', newline='') as f:
        reader = csv.DictReader(f)
        if not reader.fieldnames or len(reader.fieldnames) != len(set(reader.fieldnames)):
            raise ValueError(f'Invalid/duplicate headers: {path}')
        return [{key: typed(value) for key, value in row.items()} for row in reader]


def markdown_table(text, first_header):
    lines = text.splitlines()
    start = next(i for i, line in enumerate(lines) if line.startswith('| ' + first_header + ' |'))
    rows = []
    for line in lines[start + 2:]:
        if not line.startswith('|'):
            break
        rows.append([cell.strip() for cell in line.strip('|').split('|')])
    return rows


def main():
    files = [RESULTS / 'summary.csv', *sorted(RESULTS.glob('q*.csv'))]
    tables = {p.stem: read_csv(p) for p in files}
    summary = tables['summary']
    experiments = read_csv(ROOT / 'sim_data/final/experiments.csv')
    raw_path = ROOT / 'sim_data/final/results_2026-12-14_official.csv'
    raw = read_csv(raw_path)
    assert len(summary) == len(experiments) == 171
    assert len(raw) == 17100
    ids = {r['experiment_id'] for r in experiments}
    assert ids == {r['experiment_id'] for r in summary}
    assert len({(r['experiment_id'], r['seed']) for r in raw}) == len(raw)
    groups = defaultdict(list)
    for row in raw:
        groups[row['experiment_id']].append(row)
    hist = {}
    seeds = {f'S{i:05}' for i in range(100)}
    for row in summary:
        group = groups[row['experiment_id']]
        assert row['n'] == len(group) == 100
        assert {g['seed'] for g in group} == seeds
        # Display-only frequency bins. Statistics remain exclusively B's values.
        counts = [0] * 17
        for g in group:
            counts[min(int(g['combat_hp_loss']) // 5, 16)] += 1
        assert sum(counts) == row['n']
        hist[row['experiment_id']] = {'bin_width_hp': 5, 'counts': counts, 'n': row['n']}
    q1 = {r['experiment_id']: r for r in tables['q1_curves']}
    for row in summary:
        if row['question_id'] == 'Q1':
            for field in ('hp_mean', 'hp_q95', 'n', 'turns_mean'):
                assert row[field] == q1[row['experiment_id']][field]
    assert sum(r['n_never'] for r in tables['q4_variance']) == 176
    assert all(r['n_played'] + r['n_never'] == r['n'] for r in tables['q4_variance'])
    for key in ('q5_upgrade', 'q5_variance'):
        assert len(tables[key]) == 27 and all(r['n_pairs'] == 100 for r in tables[key])
    notes_path = DOCS / '展示要点.md'
    design_path = DOCS / '展示网页_逐页设计.md'
    notes = notes_path.read_text(encoding='utf-8')
    design = design_path.read_text(encoding='utf-8')
    live = {
        'presets': markdown_table(notes, '实验（Live 模板 / 旧 preset）'),
        'choker': markdown_table(notes, '场景'),
        'deletion': markdown_table(design.replace('       |', '|'), '牌组'),
        'backup_presets': markdown_table(notes, 'Preset'),
        'qa': [],
    }
    assert len(live['presets']) == 6 and len(live['choker']) == 4 and len(live['deletion']) == 6
    qa_text = notes.split('## 10. 备用 Q&A')[1].split('## 附录 A')[0]
    live['qa'] = re.findall(r'- \*\*(.*?)\*\*\s*(.*)', qa_text)
    cards = read_csv(ROOT / 'sim_data/final/cards.csv')
    enemies = read_csv(ROOT / 'sim_data/final/enemies.csv')
    sources = files + [raw_path, notes_path, design_path, ROOT / 'sim_data/final/experiments.csv', ROOT / 'sim_data/final/cards.csv', ROOT / 'sim_data/final/enemies.csv', ROOT / 'sim_data/final/versions.md', RESULTS / 'analysis_notes.md']
    hashes = {p.relative_to(ROOT).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sources}
    # Stable timestamp makes repeated builds byte-identical with unchanged sources.
    version_path = HERE / 'source_version.json'
    try:
        git_root = subprocess.check_output(['git', 'rev-parse', '--show-toplevel'], cwd=ROOT, encoding='utf-8', stderr=subprocess.DEVNULL).strip()
        if Path(git_root).resolve() != ROOT.resolve():
            raise ValueError('This is a distribution, not the source repository')
        revision = subprocess.check_output(['git', 'log', '-1', '--format=%H', '--', 'results', 'docs', 'sim_data/final'], cwd=ROOT, text=True).strip()
        source_date = subprocess.check_output(['git', 'show', '-s', '--format=%cI', revision], cwd=ROOT, text=True).strip()
        version_path.write_text(json.dumps({'source_revision': revision, 'source_date': source_date}, indent=2) + '\n', encoding='utf-8')
    except (OSError, ValueError, subprocess.CalledProcessError):
        version = json.loads(version_path.read_text(encoding='utf-8'))
        revision, source_date = version['source_revision'], version['source_date']
    payload = {
        'meta': {'source_revision': revision, 'source_date': source_date, 'build_version': 1,
                 'official_file': raw_path.name, 'n_cells': len(summary), 'n_runs': len(raw),
                 'seed_range': 'S00000–S00099', 'n_per_cell': 100, 'game_version': '0.114.0',
                 'sim_commit': '398078538d5c8120e99582a1384e2cc32d2df097',
                 'official': '13 卡 / 3 敌人 / 3 策略', 'live': '20 卡（含 token）/ 5 敌人',
                 'source_sha256': hashes},
        'tables': tables, 'experiments': experiments, 'hist': hist, 'live': live,
        'cards': cards, 'enemies': enemies,
    }
    text = json.dumps(payload, ensure_ascii=False, separators=(',', ':'), allow_nan=False)
    (HERE / 'presentation_data.js').write_text('/* Generated by build_presentation_data.py; source CSVs are unchanged. */\nwindow.PRESENTATION_DATA = ' + text.replace('</', '<\\/') + ';\n', encoding='utf-8')
    qa = {'cells': len(summary), 'runs': len(raw), 'seed_check': True, 'histogram_counts_match': True,
          'q1_summary_exact_match': True, 'q4_never_played': 176, 'q5_paired_layers': 27,
          'csv_rows': {k: len(v) for k, v in tables.items()}, 'source_sha256': hashes}
    (HERE / 'data_validation.json').write_text(json.dumps(qa, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    from refresh_assets import refresh
    refresh()
    print(f'PASS: {len(summary)} cells, {len(raw)} rows, {len(tables)} authoritative tables; local JS generated.')


if __name__ == '__main__':
    main()
