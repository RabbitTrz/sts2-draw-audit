"""Export source-backed scientific figures with ReportLab graphics (no estimation).

Requires reportlab. Output: vector SVG to figures/presentation and local fallback
copies in assets/charts. Uses supplied system Chinese fonts; no web assets.
"""
import json
import math
import shutil
from pathlib import Path
from reportlab.graphics.shapes import Drawing, Rect, Line, String, Circle, PolyLine
from reportlab.graphics.charts.lineplots import LinePlot
from reportlab.graphics import renderSVG
from reportlab.lib.colors import HexColor, Color
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from build_presentation_data import ROOT, HERE, read_csv

FONT = 'Helvetica'
for file in ('C:/Windows/Fonts/msyh.ttc', '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'):
    if Path(file).exists():
        FONT = 'Microsoft YaHei' if 'msyh' in file else 'DejaVu Sans'
        pdfmetrics.registerFont(TTFont(FONT, file))
        break
BG, PANEL, INK, MUTED, GRID = '#101a2b', '#162338', '#e8eef8', '#acbbd0', '#2a3950'
CYAN, BLUE, AMBER, ROSE = '#5eead4', '#7dd3fc', '#fbbf24', '#fb7185'
POL = {'aggressive': '激进', 'defensive': '防御', 'balanced': '均衡'}
EN = {'nibbit': '小啃兽', 'shrinker_beetle': '缩小甲虫', 'seapunk': '海洋混混'}
DECK = {'q5_base': '5攻 / 4防', 'q5_atk': '6攻 / 3防', 'q5_def': '4攻 / 5防'}
OUT = ROOT / 'figures/presentation'
LOCAL = HERE / 'assets/charts'
INDEX = []


def text(d, x, y, value, size=15, color=INK, anchor='start'):
    d.add(String(x, y, str(value), fontName=FONT, fontSize=size, fillColor=HexColor(color), textAnchor=anchor))


def line(d, x1, y1, x2, y2, color=GRID, width=1, dash=None):
    obj = Line(x1, y1, x2, y2, strokeColor=HexColor(color), strokeWidth=width)
    if dash:
        obj.strokeDashArray = dash
    d.add(obj)


def base(title, subtitle, source, height=490):
    d = Drawing(1060, height)
    d.add(Rect(0, 0, 1060, height, fillColor=HexColor(BG), strokeColor=None))
    text(d, 28, height - 36, title, 23)
    text(d, 28, height - 64, subtitle, 14, MUTED)
    text(d, 28, 22, '来源：results/' + source + ' · 正式矩阵 · 预计算', 12, MUTED)
    return d


def save(d, name, source, selectors):
    OUT.mkdir(parents=True, exist_ok=True)
    LOCAL.mkdir(parents=True, exist_ok=True)
    path = OUT / (name + '.svg')
    renderSVG.drawToFile(d, str(path))
    shutil.copyfile(path, LOCAL / path.name)
    INDEX.append({'file': path.name, 'source': source, 'selection': selectors})


def forest(title, subtitle, rows, source, name, ref=0, xlabel='配对差值（HP）', selections=None):
    # Input rows: label, value, CI low, CI high, color. All numbers from B.
    h = max(370, 150 + len(rows) * 37)
    d = base(title, subtitle, source, h)
    x0, x1, top = 240, 830, h - 110
    vals = [v for r in rows for v in r[1:4]] + [ref]
    lo, hi = min(vals), max(vals)
    padding = max((hi - lo) * .12, .2)
    lo, hi = lo - padding, hi + padding
    xp = lambda v: x0 + (v - lo) / (hi - lo) * (x1 - x0)
    bottom = top - (len(rows) - 1) * 37
    for i in range(6):
        v = lo + (hi - lo) * i / 5
        line(d, xp(v), bottom - 14, xp(v), top + 16)
        text(d, xp(v), bottom - 38, f'{v:.1f}', 12, MUTED, 'middle')
    line(d, xp(ref), bottom - 14, xp(ref), top + 16, MUTED, 1.2, [4, 4])
    for i, (label, val, a, b, color) in enumerate(rows):
        y = top - i * 37
        text(d, x0 - 18, y - 5, label, 14, INK, 'end')
        line(d, xp(a), y, xp(b), y, color, 2.3)
        line(d, xp(a), y - 5, xp(a), y + 5, color, 1.5)
        line(d, xp(b), y - 5, xp(b), y + 5, color, 1.5)
        d.add(Circle(xp(val), y, 4.6, fillColor=HexColor(color), strokeColor=None))
        text(d, 850, y - 5, f'{val:.2f} [{a:.2f}, {b:.2f}]', 13, color)
    text(d, (x0 + x1) / 2, bottom - 66, xlabel, 14, MUTED, 'middle')
    save(d, name, source, selections or {})


def q1(curves, contrast):
    for policy in POL:
        for draw in (4, 5, 6):
            rows = [r for r in curves if r['policy'] == policy and r['draw'] == draw]
            d = base('Q1 · 能量的收益并不线性', f'{POL[policy]}策略 · 海洋混混 · 每回合抽 {draw} 张 · 每点 n=100 · 实线=均值，虚线=q95', 'q1_curves.csv', 500)
            p = LinePlot()
            p.x, p.y, p.width, p.height = 90, 100, 760, 270
            data = []
            for deck in ('q1_bash', 'q1_twin'):
                series = sorted([r for r in rows if r['deck_id'] == deck], key=lambda r: r['energy'])
                data.extend([[(r['energy'], r[m]) for r in series] for m in ('hp_mean', 'hp_q95')])
            p.data = data
            p.xValueAxis.valueMin, p.xValueAxis.valueMax, p.xValueAxis.valueSteps = 2, 4, [2, 3, 4]
            ymax = max(v for series in data for _, v in series)
            ymax = max(10, math.ceil(ymax / 10) * 10)
            p.yValueAxis.valueMin, p.yValueAxis.valueMax = 0, ymax
            p.yValueAxis.valueSteps = list(range(0, ymax + 1, 10 if ymax > 20 else 5))
            for axis in (p.xValueAxis, p.yValueAxis):
                axis.strokeColor = HexColor(GRID)
                axis.labels.fontName, axis.labels.fontSize = FONT, 14
                axis.labels.fillColor = HexColor(MUTED)
            p.yValueAxis.visibleGrid = True
            p.yValueAxis.gridStrokeColor = HexColor(GRID)
            for i, color in enumerate((CYAN, CYAN, AMBER, AMBER)):
                p.lines[i].strokeColor = HexColor(color)
                p.lines[i].strokeWidth = 2.5
                if i % 2:
                    p.lines[i].strokeDashArray = [7, 5]
            d.add(p)
            text(d, 32, 385, '战损 / HP', 14, MUTED)
            text(d, 470, 56, '每回合能量', 14, MUTED, 'middle')
            for i, label in enumerate(('Bash 均值', 'Bash q95', 'Twin 均值', 'Twin q95')):
                yy = 330 - i * 39
                color = CYAN if i < 2 else AMBER
                line(d, 875, yy, 915, yy, color, 2.5, [7, 4] if i % 2 else None)
                text(d, 925, yy - 5, label, 14, color)
            # Exact values are annotated, including coincident series at energy=4.
            for j, energy in enumerate((2, 3, 4)):
                xx = 90 + j * 380
                if energy == 4:
                    xx -= 100
                for k, deck in enumerate(('q1_bash', 'q1_twin')):
                    r = next(r for r in rows if r['energy'] == energy and r['deck_id'] == deck)
                    text(d, xx, 425 - k * 22, f'{energy} 能量 · {"Bash" if k == 0 else "Twin"} {r["hp_mean"]:.2f} / {r["hp_q95"]:.2f}', 12, CYAN if k == 0 else AMBER)
            save(d, f'q1_curve_{policy}_d{draw}', 'q1_curves.csv', {'policy': policy, 'draw': draw})
        rs = [r for r in contrast if r['policy'] == policy]
        forest('Q1 · 替换 Bash 的配对效应', f'{POL[policy]}策略 · Twin − Bash · n=100 对/层 · 点=配对均值差，线=95% CI',
               [(f'能量 {r["energy"]} / 抽牌 {r["draw"]}', r['mean_delta_hp'], r['ci_hp_lo'], r['ci_hp_hi'], CYAN if r['energy'] == 2 else BLUE) for r in rs],
               'q1_deck_contrast.csv', f'q1_contrast_{policy}', selections={'policy': policy})


def heatmap(d, rows, key, x, y, w=284, h=210, policy='balanced'):
    cols = ['nibbit', 'shrinker_beetle', 'seapunk']
    decks = ['q5_base', 'q5_atk', 'q5_def']
    for i, deck in enumerate(decks):
        for j, enemy in enumerate(cols):
            r = next(r for r in rows if r['policy'] == policy and r['deck_id'] == deck and r['enemy_id'] == enemy)
            val = r[key]
            color = HexColor(CYAN if val < 0 else AMBER)
            # Magnitude controls fill; signed text and explicit legend encode direction too.
            t = min(abs(val) / 3.5, 1) * .6 + .12
            basecolor = HexColor(PANEL)
            fill = Color(*(basecolor.rgb()[z] * (1 - t) + color.rgb()[z] * t for z in range(3)))
            xx, yy = x + j * w / 3, y - (i + 1) * h / 3
            d.add(Rect(xx, yy, w / 3 - 3, h / 3 - 3, fillColor=fill, strokeColor=None))
            text(d, xx + w / 6, yy + h / 6 - 5, f'{val:+.2f}', 18, INK, 'middle')
        text(d, x + w + 4, y - i * h / 3 - h / 6 - 4, DECK[deck], 11, MUTED)
    for j, enemy in enumerate(cols):
        text(d, x + (j + .5) * w / 3, y + 14, EN[enemy], 12, MUTED, 'middle')


def main():
    tables = {p.stem: read_csv(p) for p in (ROOT / 'results').glob('q*.csv')}
    q1(tables['q1_curves'], tables['q1_deck_contrast'])
    rs = [r for r in tables['q2_paired'] if r['metric'] == 'combat_hp_loss']
    forest('Q2 · 少一对基础牌，收益取决于策略', 'Silent ± 一对 Strike/Defend · n=100 对/层 · 负值=战损降低 · 95% CI',
           [(POL[r['policy']] + (' · 多一对' if r['contrast'].startswith('plus') else ' · 少一对'), r['mean_delta'], r['ci_lo'], r['ci_hi'], AMBER if r['contrast'].startswith('plus') else CYAN) for r in rs], 'q2_paired.csv', 'q2_paired')
    for policy in POL:
        rs = [r for r in tables['q3_balance'] if r['policy'] == policy and r['metric'] in ('combat_hp_loss', 'net_hp_loss')]
        forest('Q3a · 计入初始遗物，角色对比会翻转', f'{POL[policy]}策略 · Silent − Ironclad · n=100 对/层 · 负值=Silent 更低 · 95% CI',
               [(EN[r['enemy_id']] + (' · 战斗内' if r['metric'] == 'combat_hp_loss' else ' · 回血后'), r['delta_silent_minus_ironclad'], r['ci_lo'], r['ci_hi'], BLUE if r['metric'] == 'combat_hp_loss' else AMBER) for r in rs], 'q3_balance.csv', f'q3_balance_{policy}')
    d = base('Q3b · 平均最难，不等于尾部最险', 'Ironclad 初始包 · 三种策略分层 · 每点 n=100 · 图例数字为均值 / q95（HP）', 'q3_enemy.csv', 520)
    for i, policy in enumerate(POL):
        x0, y0, width, height = 65 + i * 345, 170, 270, 230
        text(d, x0, 424, POL[policy] + '策略', 17, CYAN)
        rows = [r for r in tables['q3_enemy'] if r['policy'] == policy]
        mx = max(r['hp_mean'] for r in rows) * 1.2
        my = max(r['hp_q95'] for r in rows) * 1.25
        for j in range(5):
            xx = x0 + width * j / 4
            yy = y0 + height * j / 4
            line(d, x0, yy, x0 + width, yy)
            text(d, xx, y0 - 20, f'{mx*j/4:.0f}', 12, MUTED, 'middle')
            text(d, x0 - 8, yy - 4, f'{my*j/4:.0f}', 12, MUTED, 'end')
        text(d, x0 + width / 2, 126, '平均战损 / HP', 13, MUTED, 'middle')
        text(d, x0, 403, 'q95 / HP', 12, MUTED)
        for j, r in enumerate(rows):
            xx, yy = x0 + width * r['hp_mean']/mx, y0 + height*r['hp_q95']/my
            color = (BLUE, AMBER, CYAN)[j]
            d.add(Circle(xx, yy, 5, fillColor=HexColor(color), strokeColor=None))
            dx, dy = ((-14, -18), (0, 14), (10, 22))[j]
            line(d, xx, yy, xx + dx, yy + dy, color, .7)
            text(d, xx + dx, yy + dy, str(j + 1), 12, color, 'middle')
            text(d, x0, 97 - 23 * j, f'{j + 1}  {EN[r["enemy_id"]]}  {r["hp_mean"]:.2f} / {r["hp_q95"]:.2f}', 13, color)
    save(d, 'q3_enemy', 'q3_enemy.csv', {})
    rs = tables['q4_card_summary']
    d = base('Q4 · 牌序解释一部分波动，也影响能否打出', '四牌均为 9 个敌人×策略层的平均 · 每层 n=100 · R² 为首打回合类别解释力', 'q4_card_summary.csv', 440)
    labels = {'setup_strike': 'Setup Strike', 'dismantle': 'Dismantle', 'anticipate': 'Anticipate', 'flechettes': 'Flechettes'}
    for i, r in enumerate(rs):
        y = 300 - i * 52
        text(d, 180, y + 5, labels[r['tracked_card']], 15, INK, 'end')
        d.add(Rect(205, y, 470 * r['mean_r2_turn'] / .25, 22, fillColor=HexColor(CYAN), strokeColor=None))
        text(d, 205 + 470*r['mean_r2_turn']/.25 + 10, y + 5, f'{r["mean_r2_turn"]*100:.2f}%', 14, CYAN)
        text(d, 760, y + 5, f'{r["mean_late_minus_early"]:+.2f} HP', 15, AMBER)
        text(d, 935, y + 5, f'{r["mean_n_never"]:.2f}', 15, INK)
    text(d, 205, 350, '首打回合解释的方差比例（R²）', 14, MUTED)
    text(d, 760, 350, '晚打 − 早打', 14, MUTED)
    text(d, 920, 350, '从未打出 /100', 13, MUTED)
    for j in range(6):
        xx = 205 + 470*j/5
        text(d, xx, 100, f'{j*5}%', 12, MUTED, 'middle')
    text(d, 28, 61, '晚打 ≥3 回合；早打 ≤2 回合。176 个 never-played 样本未进入方差分解；相关性不代表因果。', 13, MUTED)
    save(d, 'q4_cards', 'q4_card_summary.csv', {})
    d = base('Q5 · 同为 +3 格挡，升级选择随策略改变', 'Δ均值 = Defend − Shrug（HP）· 每层 n=100 对 · 青色/负值偏 Defend，琥珀/正值偏 Shrug', 'q5_upgrade.csv', 440)
    for i, policy in enumerate(POL):
        x = 25 + i * 345
        text(d, x, 334, POL[policy] + '策略', 18, CYAN)
        heatmap(d, tables['q5_upgrade'], 'delta_hp_mean', x, 290, w=254, h=195, policy=policy)
    text(d, 28, 57, '颜色表示点估计方向；具体 95% CI 见网页数据表。不能据此声称 Defend 全面更强。', 13, MUTED)
    save(d, 'q5_mean', 'q5_upgrade.csv', {})
    for policy in POL:
        rs = [r for r in tables['q5_variance'] if r['policy'] == policy]
        forest('Q5 · 平均更好，不一定更稳定', f'{POL[policy]}策略 · 方差比=Var(Defend)/Var(Shrug) · n=100 对/层 · 95% 配对 Bootstrap CI',
               [(DECK[r['deck_id']] + ' · ' + EN[r['enemy_id']], r['var_ratio'], r['var_ratio_ci_lo'], r['var_ratio_ci_hi'], CYAN if r['var_ratio'] < 1 else AMBER) for r in rs],
               'q5_variance.csv', f'q5_variance_{policy}', ref=1, xlabel='方差比（无量纲）；小于 1 = Defend 更稳定', selections={'policy': policy})
    (OUT / 'figure_sources.json').write_text(json.dumps(INDEX, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    print(f'PASS: {len(INDEX)} source-backed vector figures; local copies ready.')


if __name__ == '__main__':
    main()
