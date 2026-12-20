/* Offline presentation renderer. CSV statistics are displayed, never re-estimated. */
(() => {
  'use strict';
  const D = window.PRESENTATION_DATA;
  if (!D || !D.tables) { document.querySelector('#fatal').hidden = false; return; }
  const T = D.tables;
  const availableAssets = new Set(window.PRESENTATION_ASSETS || []);
  const $ = id => document.getElementById(id);
  const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const fmt = (v, digits = 2) => v == null || (typeof v === 'number' && !Number.isFinite(v)) ? '—' : typeof v === 'number' ? v.toFixed(digits) : String(v);
  const signed = v => v == null ? '—' : (v > 0 ? '+' : '') + fmt(v);
  const pct = v => v == null ? '—' : fmt(v * 100) + '%';
  const pol = {aggressive:'激进',defensive:'防御',balanced:'均衡',all:'总体'};
  const enemy = {nibbit:'小啃兽',shrinker_beetle:'缩小甲虫',seapunk:'海洋混混',byrdonis:'异鸟',coral:'珊瑚'};
  const deck = {q1_bash:'Bash',q1_twin:'Twin Strike',q2_minus:'少一对（10张）',q2_base:'基础（12张）',q2_plus:'多一对（14张）',q5_base:'5攻/4防/1Shrug',q5_atk:'6攻/3防/1Shrug',q5_def:'4攻/5防/1Shrug'};
  const labels = {
    bash:'Bash',twin_strike:'Twin Strike',strike_ironclad:'Strike · Ironclad',defend_ironclad:'Defend · Ironclad',shrug_it_off:'Shrug It Off',
    strike_silent:'Strike · Silent',defend_silent:'Defend · Silent',neutralize:'Neutralize',survivor:'Survivor',setup_strike:'Setup Strike',dismantle:'Dismantle',anticipate:'Anticipate',flechettes:'Flechettes',
    dash:'Dash',predator:'Predator',leg_sweep:'Leg Sweep',sucker_punch:'Sucker Punch',cloak_and_dagger:'Cloak and Dagger',blade_dance:'Blade Dance',shiv:'Shiv',
    burning_blood:'BurningBlood',ring_of_the_snake:'RingOfTheSnake',philosophers_stone:"Philosopher’s Stone",velvet_choker:'Velvet Choker',
    nibbit:'Nibbit · 小啃兽',shrinker_beetle:'ShrinkerBeetle',seapunk:'Seapunk · 海洋混混',byrdonis:'Byrdonis · 异鸟',coral:'Skulking Colony · 珊瑚'
  };
  const sourceLink = s => `<span class="source-inline">${esc(s)}</span>`;
  function table(id, caption, rows, columns, source, note = '') {
    const el = $(id);
    if (!rows.length) { el.innerHTML = '<p class="empty">当前筛选没有数据，请更换组合。未补造结果。</p>'; return; }
    const cols = columns.map(c => Array.isArray(c) ? {key:c[0],label:c[1],format:c[2]} : c);
    el.innerHTML = `<div class="table-wrap" data-source="${esc(source)}"><table><caption>${esc(caption)}</caption><thead><tr>${cols.map((c,i)=>`<th scope="col" aria-sort="none"><button type="button" data-sort="${i}" title="按${esc(c.label)}排序">${esc(c.label)}</button></th>`).join('')}</tr></thead><tbody>${rows.map(r=>`<tr>${cols.map(c=>{
      const v = r[c.key]; const content = c.format ? c.format(v,r) : fmt(v);
      const cls = typeof v === 'number' ? 'num' + (c.signed ? (v < 0 ? ' negative' : v > 0 ? ' positive' : '') : '') : '';
      return `<td class="${cls}" data-field="${esc(c.key)}" data-raw="${esc(v == null ? '' : v)}">${esc(content)}</td>`;
    }).join('')}</tr>`).join('')}</tbody></table><p class="table-note">来源：${sourceLink(source)}${note ? ' · '+esc(note) : ''}</p></div>`;
  }
  const int = v => v == null ? '—' : fmt(v,0);
  const ci = (r,a,b) => `[${fmt(r[a])}, ${fmt(r[b])}]`;
  const ciCol = (label,a,b) => ({key:a,label,format:(_,r)=>ci(r,a,b)});
  const dcol = (key,label) => ({key,label,format:signed,signed:true});
  const policyCol = ['policy','策略',v=>pol[v] ?? v];
  const deckCol = ['deck_id','牌组',v=>deck[v] ?? v];
  const enemyCol = ['enemy_id','敌人',v=>enemy[v] ?? v];
  const nCol = ['n','n',int];

  function asset(kind, rawId) {
    const upgraded = rawId.endsWith('+'); const id = rawId.replace(/\+$/, '');
    const label = (labels[id] ?? id) + (upgraded ? ' +' : '');
    const folder = kind === 'card' ? 'cards' : kind === 'relic' ? 'relics' : 'enemies';
    const path = `assets/game/${folder}/${kind}_${id}.png`;
    const short = label.split(/[ ·]+/).map(w=>w[0]).join('').slice(0,4);
    // Native object fallback avoids a broken-image icon and keeps the same geometry.
    const fallback = `<span class="asset-fallback" aria-label="${esc(label)}，图片尚未加入">${esc(short)}</span>`;
    const content = availableAssets.has(path) ? `<object data="${path}" type="image/png" aria-label="${esc(label)} 图片槽位">${fallback}</object>` : fallback;
    return `<figure class="asset-slot ${kind}"><div class="asset-box">${content}${upgraded ? '<span class="upgrade-tag">升级</span>' : ''}</div><figcaption>${esc(label)}</figcaption></figure>`;
  }
  document.querySelectorAll('[data-assets]').forEach(el => {
    el.innerHTML = el.dataset.assets.split(',').map(s=>asset(...s.split(':'))).join('');
  });
  $('live-backups').innerHTML = [
    ['baseline','Baseline 结果页','E0015 核验 / 分布与风险'],['choker','Choker 对比','卡组 2 / 小刀链上限'],['bash','删 Strike / Bash','同种子对比 / 预跑备份']
  ].map(([key,title,detail])=>{
    const path=`assets/live/live-${key}.png`, fallback=`<div class="fallback-content"><b>${title}</b><span>截图 / 录屏待主讲补入</span><p>${detail}</p></div>`;
    return `<article class="panel backup"><figure><div class="backup-view">${availableAssets.has(path)?`<object data="${path}" type="image/png" aria-label="${title}截图槽位">${fallback}</object>`:fallback}</div><figcaption>约定路径：${path}<br>放入图片后，用本地启动器自动接入。</figcaption></figure></article>`;
  }).join('');

  const baseline = T.summary.find(r => r.experiment_id === 'E0015');
  $('run-count').textContent = D.meta.n_runs.toLocaleString('en-US');
  $('hero-energy').innerHTML = [2,3,4].map(e=>{
    const r=T.q1_curves.find(r=>r.deck_id==='q1_bash'&&r.policy==='balanced'&&r.draw===5&&r.energy===e);
    return `<div class="energy-col"><b>${fmt(r.hp_mean)}</b><div class="energy-bar" style="height:${r.hp_mean/40*100}%"></div><span>${e} 能量 · HP</span></div>`;
  }).join('');
  const baselineNote = `E0015：均值 ${fmt(baseline.hp_mean)} HP，95% CI ${ci(baseline,'hp_mean_ci_lo','hp_mean_ci_hi')}；q95 ${fmt(baseline.hp_q95)} HP，CI ${ci(baseline,'hp_q95_ci_lo','hp_q95_ci_hi')}。尾部估计更不确定。`;
  $('baseline-ci').textContent = baselineNote;
  $('appendix-ci').textContent = baselineNote + ' 不把区间宽度和个体结果波动混同；Bootstrap 的全胜区间 [1,1] 也不是总体胜率等于1的证明。';
  const topicRows = [
    ['Q1','能量 / 抽牌弹性',54,'均值、q95、配对差','q1'],['Q2','Silent ± 一对打防',9,'配对差、q95','q2'],['Q3','角色包与敌人',18,'combat / net、均值 / 尾部','q3'],['Q4','牌序方差',36,'条件均值、R²、never-played','q4'],['Q5','升级 Defend / Shrug',54,'配对均值、方差比、尾部','q5']
  ];
  $('topic-overview').innerHTML = `<div class="table-wrap"><table><caption>五个课题 · 每格 100 seeds</caption><thead><tr><th>课题</th><th>问题</th><th>格数</th><th>主要指标</th><th>详情</th></tr></thead><tbody>${topicRows.map(r=>`<tr><th>${r[0]}</th><td>${r[1]}</td><td>${r[2]}</td><td>${r[3]}</td><td><a href="#topics" data-open-topic="${r[4]}">打开 ${r[0]}</a></td></tr>`).join('')}</tbody></table><p class="table-note">Q3a 为18格；Q3b复用其中的Ironclad切片，不增加实验场次。</p></div>`;
  const definitions = [
    ['combat_hp_loss','战斗内战损 / HP','最大HP − 战斗结束HP；未计战后回血。'],['net_hp_loss','净战损 / HP','Ironclad胜利后减6，最低为0；其他同战斗内战损。'],['hp_loss_pct','战损比例','战斗内战损 / 最大HP；支持跨角色尺度比较。'],['hp_q95','95%分位战损 / HP','样本的95%分位阈值，不是最坏5%的平均。'],['P(loss>X)','风险预算超标概率','战损严格大于X的比例；Q5补充表采用X=10。'],['turns','战斗回合','实际玩家回合数。'],['first_draw_turn / first_play_turn','首抽 / 首打回合','Q4研究牌时序；−1=未发生或不适用。'],['R² / r2_turn','解释力','Q4类别方差解释比例；不是因果效应。'],['delta_hp_mean','配对均值差 / HP','Q5=Defend−Shrug；负值偏Defend。']
  ];
  table('metric-definitions','指标口径',definitions.map(r=>({field:r[0],name:r[1],definition:r[2]})),[['field','字段'],['name','含义'],['definition','口径']],'results/analysis_notes.md');

  function renderQ1() {
    const policy=$('q1-policy').value, draw=Number($('q1-draw').value);
    $('q1-curve').src=`assets/charts/q1_curve_${policy}_d${draw}.svg`;
    $('q1-contrast').src=`assets/charts/q1_contrast_${policy}.svg`;
    const rows=T.q1_curves.filter(r=>r.policy===policy&&r.draw===draw);
    table('q1-values',`${pol[policy]}策略 / 抽${draw}张 · 均值与尾部`,rows,[deckCol,['energy','能量',int],nCol,['hp_mean','均值 / HP'],ciCol('均值95% CI','hp_mean_ci_lo','hp_mean_ci_hi'),['hp_q95','q95 / HP'],ciCol('q95 95% CI','hp_q95_ci_lo','hp_q95_ci_hi'),['turns_mean','平均回合']],'q1_curves.csv');
    const energy=T.q1_marginal.filter(r=>r.deck_id==='q1_bash'&&r.policy===policy&&r.axis==='energy'&&r.fixed_level===draw&&r.metric==='combat_hp_loss');
    $('q1-marginals').innerHTML=energy.map(r=>`<div><b>${signed(r.mean_delta)} HP</b><span>Bash 能量 ${r.from_level}→${r.to_level}<br>95% CI ${ci(r,'ci_lo','ci_hi')}</span></div>`).join('')+`<div><b>100 对</b><span>同种子比较<br>来源：q1_marginal.csv</span></div>`;
    const marginal=T.q1_marginal.filter(r=>r.metric==='combat_hp_loss'&&((r.axis==='energy'&&r.deck_id==='q1_bash'&&r.fixed_level===5&&r.from_level===2)||(r.axis==='draw'&&r.policy===policy&&r.fixed_level===3)));
    table('q1-sensitivity','边际效应：能量比较固定抽5；抽牌比较固定能量3',marginal,[deckCol,policyCol,['axis','调整',v=>v==='energy'?'能量':'抽牌'],['from_level','从',int],['to_level','到',int],dcol('mean_delta','Δ战损 / HP'),ciCol('95% CI','ci_lo','ci_hi')],'q1_marginal.csv','负值=增加该资源后战损更低');
  }
  $('q1-policy').addEventListener('change',renderQ1);$('q1-draw').addEventListener('change',renderQ1);renderQ1();
  const liveRows = (rows,keys)=>rows.map(r=>Object.fromEntries(keys.map((k,i)=>[k,r[i]])));
  table('relic-table','旧牌组 / 加费与属性的代价',liveRows(D.live.presets,['name','setting','mean','q95','turns','note']),[['name','实验'],['setting','设置'],['mean','均值 / HP'],['q95','q95 / HP'],['turns','回合'],['note','观察']],'docs/展示要点.md §4.1','Live 探索性 · 每场景100 seeds');
  for(const id of ['choker-table','live-choker-table']) table(id,'Free +1 与 Velvet Choker 的预计算对照',liveRows(D.live.choker,['name','free','choker','note']),[['name','场景'],['free','Free 均值 / q95'],['choker','Choker 均值 / q95'],['note','机制解释']],'docs/展示要点.md §4.1','Live 探索性 · 每场景100 seeds · HP');
  table('delete-table','删牌预跑参考 · 500 seeds',liveRows(D.live.deletion,['name','mean','q95','turns']),[['name','牌组'],['mean','均值 / HP'],['q95','q95 / HP'],['turns','平均回合']],'docs/展示网页_逐页设计.md P7 / 展示要点.md §6','Live 探索性；现场以实际结果为准');

  table('q5-summary-mean','策略汇总 · 分层数不是单场样本数',T.q5_variance_summary,[policyCol,['n','层数',int],['mean_lower_defend','均值偏D / 层',int],['mean_lower_shrug','均值偏S / 层',int],dcol('mean_delta_hp','平均Δ / HP'),['geo_mean_var_ratio','几何平均方差比',v=>fmt(v,3)],['median_var_ratio','中位方差比',v=>fmt(v,3)]],'q5_variance_summary.csv','D=Defend；S=Shrug；每层100对种子');
  table('q5-summary-var','稳定性与尾部 · 比较计数',T.q5_variance_summary,[policyCol,['var_defend_lower','D方差更低 / 层',int],{key:'var_defend_lower_sig',label:'方差CI：D / S / 不显著',format:(_,r)=>`${r.var_defend_lower_sig} / ${r.var_shrug_lower_sig} / ${r.var_sig_none}`},{key:'q95_lower_defend',label:'q95更低：D / S / 相等',format:(_,r)=>`${r.q95_lower_defend} / ${r.q95_lower_shrug} / ${r.q95_equal}`},{key:'risk10_lower_defend',label:'P(loss>10)更低：D / S',format:(_,r)=>`${r.risk10_lower_defend} / ${r.risk10_lower_shrug}`}],'q5_variance_summary.csv','风险计数未列相等层；方差显著仅指95%比值CI不含1，未经多重校正');
  const examples=[['q5_def','seapunk','defensive'],['q5_atk','shrinker_beetle','balanced']].map(keys=>T.q5_variance.find(r=>r.deck_id===keys[0]&&r.enemy_id===keys[1]&&r.policy===keys[2]));
  $('q5-examples').innerHTML=examples.map(r=>`<article class="panel"><span class="small-label">${deck[r.deck_id]} · ${enemy[r.enemy_id]} · ${pol[r.policy]}</span><h3>方差比 ${fmt(r.var_ratio)}</h3><p>95% CI ${ci(r,'var_ratio_ci_lo','var_ratio_ci_hi')}<br>SD：${fmt(r.hp_sd_defend)} 对 ${fmt(r.hp_sd_shrug)} HP<br>q95：${fmt(r.hp_q95_defend)} 对 ${fmt(r.hp_q95_shrug)} HP<br>P(loss&gt;10)：${pct(r.risk10_defend)} 对 ${pct(r.risk10_shrug)}<br>均值差 D−S：${signed(r.delta_hp_mean)} HP</p><p class="source">顺序均为 Defend / Shrug；n=100对。q5_variance.csv。</p></article>`).join('');
  function renderQ5() {
    const policy=$('q5-policy').value;$('q5-ratio').src=`assets/charts/q5_variance_${policy}.svg`;
    table('q5-detail',`${pol[policy]}策略：均值与q95的配对差`,T.q5_upgrade.filter(r=>r.policy===policy),[deckCol,enemyCol,['n_pairs','配对数',int],dcol('delta_hp_mean','Δ均值 / HP'),ciCol('均值95% CI','delta_hp_mean_ci_lo','delta_hp_mean_ci_hi'),dcol('delta_hp_q95','Δq95 / HP'),ciCol('q95 95% CI','delta_hp_q95_ci_lo','delta_hp_q95_ci_hi')],'q5_upgrade.csv','Δ=Defend−Shrug，负值偏Defend');
  }
  $('q5-policy').addEventListener('change',renderQ5);renderQ5();
  table('q2-values','Q2：plus/minus − base',T.q2_paired.filter(r=>r.metric==='combat_hp_loss'),[policyCol,['contrast','对比',v=>v.startsWith('plus')?'多一对 − 基础':'少一对 − 基础'],nCol,dcol('mean_delta','Δ均值 / HP'),ciCol('95% CI','ci_lo','ci_hi'),['cohen_dz','配对效应量 dz']],'q2_paired.csv','负值=战损降低；未改统计口径');
  table('q2-quantiles','Q2：各牌组 q95 与回合数',T.summary.filter(r=>r.question_id==='Q2'),[deckCol,policyCol,nCol,['hp_q95','q95 / HP'],ciCol('q95 95% CI','hp_q95_ci_lo','hp_q95_ci_hi'),['turns_mean','平均回合']],'summary.csv');
  function renderQ3() {
    const policy=$('q3-policy').value;$('q3-chart').src=`assets/charts/q3_balance_${policy}.svg`;
    table('q3-values',`${pol[policy]}策略：战斗内 / 净战损`,T.q3_balance.filter(r=>r.policy===policy&&['combat_hp_loss','net_hp_loss'].includes(r.metric)),[enemyCol,['metric','口径',v=>v==='combat_hp_loss'?'战斗内':'净战损'],['ironclad_value','Ironclad / HP'],['silent_value','Silent / HP'],dcol('delta_silent_minus_ironclad','Silent−Ironclad'),ciCol('配对95% CI','ci_lo','ci_hi')],'q3_balance.csv','每层100对');
    table('q3-enemies',`${pol[policy]}策略：敌人难度`,T.q3_enemy.filter(r=>r.policy===policy),[enemyCol,nCol,['hp_mean','均值 / HP'],ciCol('均值95% CI','hp_mean_ci_lo','hp_mean_ci_hi'),['hp_q95','q95 / HP'],['rank_mean','均值难度排名',int],['rank_q95','q95难度排名',int]],'q3_enemy.csv','排名1=最高战损 / 最难；Ironclad切片');
  }
  $('q3-policy').addEventListener('change',renderQ3);renderQ3();
  table('q4-summary','四牌跨9层汇总：保留已打出与未打出信息',T.q4_card_summary,[['tracked_card','研究牌',v=>labels[v]],['n_cells','层数',int],['mean_r2_turn','平均类别R²',pct],['mean_late_minus_early','晚−早 / HP',signed],['mean_first_play_mean','首打均值 / 回合'],['mean_n_never','从未打出 / 每100场']],'q4_card_summary.csv','晚≥3回合，早≤2回合；不是对所有个体的因果效应');
  $('q4-card').innerHTML=['setup_strike','dismantle','anticipate','flechettes'].map(v=>`<option value="${v}">${labels[v]}</option>`).join('');
  $('q4-enemy').innerHTML=['nibbit','shrinker_beetle','seapunk'].map(v=>`<option value="${v}">${enemy[v]}</option>`).join('');
  function renderQ4() {
    const card=$('q4-card').value, en=$('q4-enemy').value, policy=$('q4-policy').value, type=$('q4-turn').value;
    const r=T.q4_variance.find(r=>r.tracked_card===card&&r.enemy_id===en&&r.policy===policy);
    if (!r) { $('q4-decomposition').innerHTML='<p class="empty">当前组合没有方差结果。</p>'; }
    else $('q4-decomposition').innerHTML=`<div class="decomposition"><b>${labels[card]} · ${enemy[en]} · ${pol[policy]}策略</b><p>已打出 ${r.n_played} / ${r.n}；从未打出 ${r.n_never}。类别 R² ${pct(r.r2_turn)}；线性 R² ${pct(r.r2_linear)}。</p><div class="decomposition-bar" role="img" aria-label="首打回合解释${pct(r.r2_turn)}的方差"><span style="width:${r.r2_turn*100}%"></span></div><p>青色=回合间方差 ${fmt(r.var_between)} HP²；其余=回合内方差 ${fmt(r.var_within)} HP²；总方差 ${fmt(r.var_total)} HP²。来源：q4_variance.csv。</p></div>`;
    table('q4-conditional',`${type==='play'?'首次打出':'首次抽到'}回合条件分布`,T.q4_conditional.filter(r=>r.tracked_card===card&&r.enemy_id===en&&r.policy===policy&&r.turn_type===type),[['turn','回合',v=>v===-1?'从未发生':int(v)],nCol,['hp_mean','条件均值 / HP'],['hp_q95','条件q95 / HP'],['win_rate','条件胜率',pct],['turns_mean','平均战斗回合']],'q4_conditional.csv','子组样本量不同；本表未提供CI，不自行补算');
  }
  ['q4-card','q4-enemy','q4-policy','q4-turn'].forEach(id=>$(id).addEventListener('change',renderQ4));renderQ4();
  function renderSummary() {
    const q=$('data-question').value,p=$('data-policy').value;
    const rows=T.summary.filter(r=>(q==='all'||r.question_id===q)&&(p==='all'||r.policy===p));
    table('summary-browser',`${rows.length} 个实验格`,rows,[['experiment_id','实验格'],['question_id','课题'],deckCol,enemyCol,policyCol,['energy','能量',int],['draw','抽牌',int],nCol,['upgrade_variant','升级'],['tracked_card','追踪牌'],['hp_mean','均值 / HP'],ciCol('均值95% CI','hp_mean_ci_lo','hp_mean_ci_hi'),['hp_q95','q95 / HP'],ciCol('q95 95% CI','hp_q95_ci_lo','hp_q95_ci_hi'),['first_draw_rate','首抽发生率',pct],['first_play_mean','已打出首打均值']],'summary.csv','n=100；first_*仅Q4适用；其他为—');
  }
  ['data-question','data-policy'].forEach(id=>$(id).addEventListener('change',renderSummary));renderSummary();
  const terms=[
    ['MC / Monte Carlo','蒙特卡洛：以随机采样估计固定模型下的结果分布。'],['StS / StS2','Slay the Spire / Slay the Spire 2，杀戮尖塔系列；本项目基线v0.114.0。'],['EA / Early Access','抢先体验：通过持续发布与玩家反馈迭代。'],['deck / card / hand','牌组 / 卡牌 / 手牌，牌组并不等于当前手牌。'],['seed / seeds','随机种子，固定随机过程；每个正式实验格100个。'],['policy / AI','固定玩家策略 / 人工智能。aggressive激进，defensive防御，balanced均衡。'],['Ironclad / Silent','战士 / 猎人；正式初始最大生命分别为80 / 70。'],['HP / loss','生命值 / 战损；本页战损单位HP，越低越好。'],['relic / modifier','遗物 / 修正器；Fasting是StS1机制的自定义修正器。'],['token / Shiv','衍生牌 / 小刀：由其他牌生成的0费牌。'],['Free +1 / Choker','无代价加1能量 / 天鹅绒项圈（加1能量但每回合最多6张）。'],['Baseline / preset','基线场景 / 预设模板。E0015是正式矩阵的默认基线编号。'],['CRN / paired','公共随机数 / 同种子配对；用于降低比较噪声，效果取决于相关性。'],['LLN / CLT','大数定律 / 中心极限定理，支持均值收敛与误差近似。'],['q95 / quantile','95%分位数；约95%的结果不超过该阈值，不是最坏5%的平均。'],['CI / 95% CI','置信区间：在重复抽样的频率解释下衡量估计不确定性。'],['Bootstrap / percentile','有放回重采样 / 百分位法区间；此处正式分析1000次。'],['Var / SD / IQR','方差 / 标准差 / 四分位距；用于衡量分布的离散程度。'],['R² / η² / r2_turn','解释力；Q4按首打回合类别计算方差占比，区别于线性回归R²。'],['P(loss>X)','战损超过风险预算X的概率；严格大于，非大于等于。'],['Δ / delta / D / S','差值；Q5的D=Defend，S=Shrug，Δ=D−S。'],['p-value / BH-FDR','p值 / Benjamini–Hochberg假发现率控制，Q5探索性阈值q=0.05。'],['SVD / 共线性','奇异值分解 / 特征高度相关，可能使系数不稳定或不可识别。'],['ground truth','可验证的真值；模拟器的模型内结果不是玩家体验的最终真值。'],['LOO / RMSE / adj R²','留一验证 / 均方根误差 / 调整后的决定系数。'],['response surface','响应面：参数到结果的近似回归曲面，此处小样本、探索性。'],['dominance / Pareto / tradeoff','占优 / 帕累托 / 取舍：多个指标必须按同一口径比较。'],['late / early / never-played','晚打≥3回合 / 早打≤2回合 / 从未打出，后者不进入Q4方差分解。'],['C# / SimRunner / self-test / replay','C#语言 / 模拟运行器 / 自检 / 同种子重放；验证记录来自上游。'],['CSV / JSON / JS / HTML / CSS','表格文本 / 结构化数据 / 网页脚本 / 网页结构 / 网页样式。'],['SVG / PNG / CDF / ECDF','矢量图 / 位图 / 累积分布函数 / 经验累积分布函数。'],['Live / 1D / API / URL / localStorage','现场工作台 / 一维扫描 / 程序接口 / 链接 / 浏览器本地存储。'],['mod / modder','游戏模组 / 模组作者。'],['Q1–Q5 / DDL1 / DDL2','五个研究问题 / 核心分析阶段 / 可选探索阶段；不是额外实验结果。'],['commit / SHA-256 / n','版本提交 / 文件完整性校验值 / 样本数（汇总表可能表示层数，已注明）。'],['Bash / Twin Strike / Strike / Defend / Shrug It Off','Q1控制卡 / 双重打击 / 基础攻击 / 基础防御 / 格挡并抽牌。'],['BurningBlood / RingOfTheSnake','燃烧之血（胜利回6）/蛇之戒指（首回合多抽2）。'],['Philosopher’s Stone / Velvet Choker / Fasting','贤者之石 / 天鹅绒项圈 / 斋戒式自定义修正器。'],['Dash / Predator / Leg Sweep','冲刺 / 猎杀者 / 扫腿，Live扩展高费牌。'],['Sucker Punch / Cloak and Dagger / Blade Dance','先制打击 / 斗篷与匕首 / 刀刃之舞，后两者可生成小刀。'],['Neutralize / Survivor','中和 / 生存者；Silent初始特殊牌，后者需要弃牌决策。'],['Setup Strike / Dismantle / Anticipate / Flechettes','Q4四张研究牌：临时力量铺垫 / 易伤条件 / 临时敏捷 / 手牌技能数依赖。'],['Nibbit / ShrinkerBeetle / Seapunk','正式敌人：小啃兽 / 缩小甲虫 / 海洋混混。'],['Byrdonis / Skulking Colony / coral','Live扩展敌人：异鸟 / 珊瑚；coral为珊瑚数据id。'],['Q&A / QA / diff','问答 / 质量检查 / 差异；0 diff意为对比未发现差异。']
  ];
  table('glossary','术语与英文标签',terms.map(r=>({term:r[0],meaning:r[1]})),[['term','术语'],['meaning','中文含义']],'项目文档 / results/analysis_notes.md');
  table('ddl2-diagnostics','Q1二次响应面：每层9点 / 6参数',T.q1_response_diagnostics.filter(r=>r.model==='quadratic'),[deckCol,policyCol,['outcome','指标'],['n','点数',int],['k','参数数',int],['r2','R²',v=>fmt(v,3)],['loo_rmse','LOO RMSE / HP']],'q1_response_diagnostics.csv','小样本探索性，不作为主线结论');
  table('ddl2-optimization','离散优化：预测与实际核对',T.q1_optimization,[deckCol,policyCol,['q95_limit','q95约束 / HP'],['best_energy','能量',int],['best_draw','抽牌',int],['pred_hp_mean','预测均值'],['actual_hp_mean','实际均值'],['error_hp_mean','预测−实际'],['feasible','模型可行',v=>v?'是':'否']],'q1_optimization.csv','空值=无约束或不可行，按行上下文解释；不把NaN转成0');
  table('ddl2-q5','Q5响应面诊断',T.q5_response_diagnostics,[['outcome','指标'],nCol,['k','参数',int],['r2','R²',v=>fmt(v,3)],['adj_r2','调整R²',v=>fmt(v,3)],['loo_rmse','LOO RMSE / HP']],'q5_response_diagnostics.csv','探索性');
  table('backup-presets','旧预设备用表',liveRows(D.live.backup_presets,['name','values','note']),[['name','预设'],['values','均值 / q95 / 回合'],['note','备注']],'docs/展示要点.md 附录A','Live探索性，每场景100 seeds');
  $('qa-list').innerHTML=D.live.qa.map(([q,a])=>`<article class="qa-item"><h4>${esc(q)}</h4><p>${esc(a)}</p></article>`).join('');
  table('provenance','源数据与版本',[
    {key:'正式结果',value:D.meta.official_file},{key:'源版本',value:D.meta.source_revision},{key:'源版本时间',value:D.meta.source_date},{key:'游戏基线',value:D.meta.game_version},{key:'模拟器固定commit',value:D.meta.sim_commit},{key:'种子',value:D.meta.seed_range},{key:'规模',value:`${D.meta.n_cells}格 × ${D.meta.n_per_cell} = ${D.meta.n_runs}场`},
    ...Object.entries(D.meta.source_sha256).map(([key,value])=>({key,value}))
  ],[['key','来源'],['value','版本 / SHA-256']],'构建时读取的源文件','文件校验值可对照data_validation.json；不代表本页重跑上游实验');

  // One accessible table sorter; independent of domain statistics.
  document.addEventListener('click',event=>{
    const button=event.target.closest('[data-sort]');
    if (!button) return;
    const th=button.closest('th'),tableEl=th.closest('table'),body=tableEl.tBodies[0],column=Number(button.dataset.sort);
    const direction=th.getAttribute('aria-sort')==='ascending'?-1:1;
    Array.from(tableEl.querySelectorAll('thead th')).forEach(h=>h.setAttribute('aria-sort','none'));
    th.setAttribute('aria-sort',direction===1?'ascending':'descending');
    const rows=Array.from(body.rows);
    rows.sort((a,b)=>{
      const x=a.cells[column].dataset.raw,y=b.cells[column].dataset.raw;
      if(x==='') return y===''?0:1;if(y==='')return -1;
      const nx=Number(x),ny=Number(y);
      return direction*(Number.isFinite(nx)&&Number.isFinite(ny)?nx-ny:x.localeCompare(y,'zh-CN',{numeric:true}));
    });
    rows.forEach(row=>body.append(row));
  });
  function selectTopic(topic,focus=false) {
    if(!['q1','q2','q3','q4','q5'].includes(topic))return;
    document.querySelectorAll('[data-topic]').forEach(b=>{const active=b.dataset.topic===topic;b.setAttribute('aria-selected',String(active));b.tabIndex=active?0:-1;if(active&&focus)b.focus();});
    document.querySelectorAll('.topic-panel').forEach(p=>p.hidden=p.id!==`topic-${topic}`);
  }
  document.querySelectorAll('[data-topic]').forEach(b=>{
    b.addEventListener('click',()=>selectTopic(b.dataset.topic));
    b.addEventListener('keydown',e=>{if(!['ArrowLeft','ArrowRight','Home','End'].includes(e.key))return;e.preventDefault();e.stopPropagation();const ids=['q1','q2','q3','q4','q5'],i=ids.indexOf(b.dataset.topic);selectTopic(e.key==='Home'?'q1':e.key==='End'?'q5':ids[(i+(e.key==='ArrowRight'?1:4))%5],true);});
  });
  document.querySelectorAll('[data-open-topic]').forEach(a=>a.addEventListener('click',()=>selectTopic(a.dataset.openTopic)));
  const sections=Array.from(document.querySelectorAll('main>.section'));
  const navLinks=Array.from(document.querySelectorAll('.rail nav>a'));
  let activeId='overview',scheduled=false;
  function updatePosition(){
    scheduled=false;
    const cut=window.innerWidth<=780?180:150;
    activeId=(sections.filter(s=>s.getBoundingClientRect().top<=cut).at(-1)||sections[0]).id;
    navLinks.forEach(a=>{const on=a.hash===`#${activeId}`;a.classList.toggle('active',on);if(on){a.setAttribute('aria-current','location');$('current-section').textContent=a.textContent;}else a.removeAttribute('aria-current');});
    const height=document.documentElement.scrollHeight-innerHeight;
    $('progress').style.width=`${height>0?Math.min(100,scrollY/height*100):0}%`;
  }
  window.addEventListener('scroll',()=>{if(!scheduled){scheduled=true;requestAnimationFrame(updatePosition);}},{passive:true});
  window.addEventListener('resize',updatePosition);updatePosition();
  document.addEventListener('keydown',e=>{
    if(e.altKey||e.ctrlKey||e.metaKey||e.shiftKey||e.target.closest('input,textarea,select,button,summary,[contenteditable]'))return;
    let id;
    if(e.key==='Home')id='overview';
    if(e.key==='ArrowRight'||e.key==='ArrowLeft'){let i=sections.findIndex(s=>s.id===activeId);id=sections[Math.min(sections.length-1,Math.max(0,i+(e.key==='ArrowRight'?1:-1)))].id;}
    if(/^[1-5]$/.test(e.key)){selectTopic('q'+e.key);id='topics';}
    if(id){e.preventDefault();location.hash=id;}
  });
  $('present-mode').addEventListener('click',()=>{const active=document.body.classList.toggle('focus-mode');$('present-mode').setAttribute('aria-pressed',String(active));$('present-mode').textContent=active?'展开导航':'专注展示';});
  $('copy-command').addEventListener('click',async()=>{
    const command=$('live-command').textContent;
    try{if(!navigator.clipboard)throw Error('Clipboard unavailable');await navigator.clipboard.writeText(command);$('copy-status').textContent='启动命令已复制。在仓库根目录执行即可。';}
    catch{const selection=window.getSelection(),range=document.createRange();range.selectNodeContents($('live-command'));selection.removeAllRanges();selection.addRange(range);$('copy-status').textContent='命令已选中；请按 Ctrl+C 复制。';}
  });
  // Exposed status is intentionally limited to deterministic rendering QA.
  document.documentElement.dataset.presentationReady='true';
})();
