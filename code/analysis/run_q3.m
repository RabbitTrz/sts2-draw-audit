fprintf('Q3_BEGIN\n');
M = readmatrix('../../results/analysis_data_numeric.csv');
meta = readmatrix('../../results/analysis_meta_numeric.csv');
rng(20261214);
IDX = randi(100, 1000, 100);
enemy_names = {'nibbit', 'shrinker_beetle', 'seapunk'};
policy_names = {'aggressive', 'defensive', 'balanced'};
metric_names = {'win', 'combat_hp_loss', 'net_hp_loss', 'hp_loss_pct', 'hp_q95', 'hp_loss_pct_q95', 'turns'};

fid = fopen('../../results/q3_balance.csv', 'w');
fprintf(fid, 'question_id,enemy_id,policy,metric,n,ironclad_value,silent_value,delta_silent_minus_ironclad,ci_lo,ci_hi,delta_std,cohen_dz,dominance\n');

for en = 1:3
  for p = 1:3
    ii = find(meta(:,2)==3 & meta(:,3)==1 & meta(:,10)==en & meta(:,5)==p);
    is = find(meta(:,2)==3 & meta(:,3)==2 & meta(:,10)==en & meta(:,5)==p);
    if numel(ii) ~= 1 || numel(is) ~= 1
      error('Q3a cell mapping failed');
    end
    wi = cellvec(M, ii, 3); ws = cellvec(M, is, 3);
    hi = cellvec(M, ii, 4); hs = cellvec(M, is, 4);
    ni = cellvec(M, ii, 5); ns = cellvec(M, is, 5);
    pi_ = cellvec(M, ii, 6); ps = cellvec(M, is, 6);
    ti = cellvec(M, ii, 7); ts = cellvec(M, is, 7);

    iw = mean(wi); sw = mean(ws);
    im = mean(hi); sm = mean(hs);
    iq = quantile(hi, 0.95); sq = quantile(hs, 0.95);
    if sw >= iw && sm <= im && sq <= iq && (sw > iw || sm < im || sq < iq)
      dom = 'silent_dominates';
    elseif iw >= sw && im <= sm && iq <= sq && (iw > sw || im < sm || iq < sq)
      dom = 'ironclad_dominates';
    elseif abs(sw-iw) < 1e-12 && abs(sm-im) < 1e-12 && abs(sq-iq) < 1e-12
      dom = 'tie';
    else
      dom = 'tradeoff';
    end

    % scalar mean metrics
    mean_metrics = [1, 2, 3, 4, 7];
    for k = 1:numel(mean_metrics)
      mi = mean_metrics(k);
      if mi == 1; xi = wi; xs = ws;
      elseif mi == 2; xi = hi; xs = hs;
      elseif mi == 3; xi = ni; xs = ns;
      elseif mi == 4; xi = pi_; xs = ps;
      else; xi = ti; xs = ts;
      end
      d = xs - xi;
      md = mean(d); sd = std(d); ci95 = boot_mean_ci(d, IDX);
      if sd > 0; dz = md / sd; else; dz = 0; end
      fprintf(fid, 'Q3a,%s,%s,%s,100,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%s\n', ...
        enemy_names{en}, policy_names{p}, metric_names{mi}, mean(xi), mean(xs), md, ci95(1), ci95(2), sd, dz, dom);
    end
    % q95 metrics
    dqi = quantile(hi, 0.95); dqs = quantile(hs, 0.95);
    ciq = boot_diff_q95_ci(hi, hs, IDX);
    fprintf(fid, 'Q3a,%s,%s,hp_q95,100,%.6f,%.6f,%.6f,%.6f,%.6f,0,0,%s\n', ...
      enemy_names{en}, policy_names{p}, dqi, dqs, dqs-dqi, ciq(1), ciq(2), dom);
    dpi = quantile(pi_, 0.95); dps = quantile(ps, 0.95);
    cip = boot_diff_q95_ci(pi_, ps, IDX);
    fprintf(fid, 'Q3a,%s,%s,hp_loss_pct_q95,100,%.6f,%.6f,%.6f,%.6f,%.6f,0,0,%s\n', ...
      enemy_names{en}, policy_names{p}, dpi, dps, dps-dpi, cip(1), cip(2), dom);
  end
end
fclose(fid);

% Q3b: Ironclad enemy difficulty
fid = fopen('../../results/q3_enemy.csv', 'w');
fprintf(fid, 'question_id,character_id,enemy_id,policy,n,win_rate,death_rate,hp_mean,hp_mean_ci_lo,hp_mean_ci_hi,hp_q95,hp_q95_ci_lo,hp_q95_ci_hi,hp_median,net_hp_mean,hp_loss_pct_mean,turns_mean,rank_mean,rank_q95\n');
mean_mat = zeros(3, 3); q95_mat = zeros(3, 3);
for en = 1:3
  for p = 1:3
    idx = find(meta(:,2)==3 & meta(:,3)==1 & meta(:,10)==en & meta(:,5)==p);
    x = cellvec(M, idx, 4); winv = cellvec(M, idx, 3);
    mean_mat(en, p) = mean(x); q95_mat(en, p) = quantile(x, 0.95);
  end
end
for en = 1:3
  for p = 1:3
    idx = find(meta(:,2)==3 & meta(:,3)==1 & meta(:,10)==en & meta(:,5)==p);
    x = cellvec(M, idx, 4); winv = cellvec(M, idx, 3); deathv = cellvec(M, idx, 8);
    netv = cellvec(M, idx, 5); pctv = cellvec(M, idx, 6); turnv = cellvec(M, idx, 7);
    cim = boot_mean_ci(x, IDX); ciq = boot_q95_ci(x, IDX);
    rm = 1 + sum(mean_mat(:, p) > mean_mat(en, p));
    rq = 1 + sum(q95_mat(:, p) > q95_mat(en, p));
    fprintf(fid, 'Q3b,ironclad,%s,%s,100,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%d,%d\n', ...
      enemy_names{en}, policy_names{p}, mean(winv), mean(deathv), mean(x), cim(1), cim(2), ...
      quantile(x, 0.95), ciq(1), ciq(2), median(x), mean(netv), mean(pctv), mean(turnv), rm, rq);
  end
end
fclose(fid);
fprintf('Q3_DONE\n');
