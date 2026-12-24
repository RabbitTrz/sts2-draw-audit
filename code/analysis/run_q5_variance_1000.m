fprintf('Q5_VARIANCE_BEGIN\n');
M = readmatrix('../../results/key1000/analysis_data_numeric.csv');
meta = readmatrix('../../results/key1000/analysis_meta_numeric.csv');
rng(20261214);
IDX = randi(1000, 1000, 1000);
deck_names = {'q5_base', 'q5_atk', 'q5_def'};
enemy_names = {'nibbit', 'shrinker_beetle', 'seapunk'};
policy_names = {'aggressive', 'defensive', 'balanced', 'all'};
risk_threshold = 10;

fid = fopen('../../results/key1000/q5_variance_1000.csv', 'w');
fprintf(fid, 'question_id,deck_id,enemy_id,policy,n_pairs,hp_mean_defend,hp_mean_shrug,delta_hp_mean,hp_sd_defend,hp_sd_shrug,hp_var_defend,hp_var_shrug,var_ratio,var_ratio_ci_lo,var_ratio_ci_hi,var_ratio_sig,var_lower,hp_iqr_defend,hp_iqr_shrug,hp_q90_defend,hp_q90_shrug,hp_q95_defend,hp_q95_shrug,delta_hp_q95,risk10_defend,risk10_shrug,delta_risk10,delta_risk10_ci_lo,delta_risk10_ci_hi,q95_lower,mean_lower\n');

ratio_by_policy = NaN(3, 9);
sum_n = zeros(4, 1);
sum_var_def_lower = zeros(4, 1);
sum_var_sig_def = zeros(4, 1);
sum_var_sig_shrug = zeros(4, 1);
sum_var_sig_none = zeros(4, 1);
sum_log_ratio = zeros(4, 1);
sum_delta_mean = zeros(4, 1);
sum_mean_lower_def = zeros(4, 1);
sum_mean_lower_shrug = zeros(4, 1);
sum_q95_lower_def = zeros(4, 1);
sum_q95_lower_shrug = zeros(4, 1);
sum_q95_equal = zeros(4, 1);
sum_risk_lower_def = zeros(4, 1);
sum_risk_lower_shrug = zeros(4, 1);

for d = 1:3
  dc = d + 11;
  for en = 1:3
    for p = 1:3
      idd = find(meta(:,2)==5 & meta(:,4)==dc & meta(:,10)==en & meta(:,5)==p & meta(:,8)==1);
      ids = find(meta(:,2)==5 & meta(:,4)==dc & meta(:,10)==en & meta(:,5)==p & meta(:,8)==2);
      if numel(idd) ~= 1 || numel(ids) ~= 1
        error('Q5 variance cell mapping failed');
      end
      xd = cellvec(M, idd, 4);
      xs = cellvec(M, ids, 4);
      md_def = mean(xd);
      md_shr = mean(xs);
      delta = md_def - md_shr;
      vd = var(xd);
      vs = var(xs);
      sdd = std(xd);
      sds = std(xs);
      ratio = vd / vs;

      rb = zeros(1000, 1);
      for b = 1:1000
        ii = randi(1000, 1000, 1);
        vdb = var(xd(ii));
        vsb = var(xs(ii));
        if vsb > 0
          rb(b) = vdb / vsb;
        else
          rb(b) = 1;
        end
      end
      cir = quantile(rb, [0.025 0.975]);
      if cir(2) < 1 || cir(1) > 1
        sig = 1;
      else
        sig = 0;
      end
      if ratio < 1
        varlower = 'defend';
      elseif ratio > 1
        varlower = 'shrug';
      else
        varlower = 'tie';
      end

      qd = quantile(xd, [0.25 0.5 0.75 0.9 0.95]);
      qs = quantile(xs, [0.25 0.5 0.75 0.9 0.95]);
      iqrd = qd(3) - qd(1);
      iqrs = qs(3) - qs(1);
      delta_q95 = qd(5) - qs(5);

      rd = double(xd > risk_threshold);
      rs = double(xs > risk_threshold);
      dr = rd - rs;
      cird = boot_mean_ci(dr, IDX);
      riskd = mean(rd);
      risks = mean(rs);
      delta_risk = riskd - risks;

      if qd(5) < qs(5)
        q95lower = 'defend';
      elseif qd(5) > qs(5)
        q95lower = 'shrug';
      else
        q95lower = 'tie';
      end
      if delta < 0
        meanlower = 'defend';
      elseif delta > 0
        meanlower = 'shrug';
      else
        meanlower = 'tie';
      end

      fprintf(fid, 'Q5,%s,%s,%s,1000,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%d,%s,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%s,%s\n', ...
        deck_names{d}, enemy_names{en}, policy_names{p}, ...
        md_def, md_shr, delta, sdd, sds, vd, vs, ratio, cir(1), cir(2), sig, varlower, ...
        iqrd, iqrs, qd(4), qs(4), qd(5), qs(5), delta_q95, ...
        riskd, risks, delta_risk, cird(1), cird(2), q95lower, meanlower);

      pair_idx = (d - 1) * 3 + en;
      ratio_by_policy(p, pair_idx) = ratio;

      for qi = 1:2
        if qi == 1
          g = p;
        else
          g = 4;
        end
        sum_n(g) = sum_n(g) + 1;
        if vd < vs
          sum_var_def_lower(g) = sum_var_def_lower(g) + 1;
        end
        if sig == 1 && ratio < 1
          sum_var_sig_def(g) = sum_var_sig_def(g) + 1;
        elseif sig == 1 && ratio > 1
          sum_var_sig_shrug(g) = sum_var_sig_shrug(g) + 1;
        else
          sum_var_sig_none(g) = sum_var_sig_none(g) + 1;
        end
        sum_log_ratio(g) = sum_log_ratio(g) + log(ratio);
        sum_delta_mean(g) = sum_delta_mean(g) + delta;
        if delta < 0
          sum_mean_lower_def(g) = sum_mean_lower_def(g) + 1;
        elseif delta > 0
          sum_mean_lower_shrug(g) = sum_mean_lower_shrug(g) + 1;
        end
        if qd(5) < qs(5)
          sum_q95_lower_def(g) = sum_q95_lower_def(g) + 1;
        elseif qd(5) > qs(5)
          sum_q95_lower_shrug(g) = sum_q95_lower_shrug(g) + 1;
        else
          sum_q95_equal(g) = sum_q95_equal(g) + 1;
        end
        if riskd < risks
          sum_risk_lower_def(g) = sum_risk_lower_def(g) + 1;
        elseif riskd > risks
          sum_risk_lower_shrug(g) = sum_risk_lower_shrug(g) + 1;
        end
      end
    end
  end
end
fclose(fid);

all_ratios = ratio_by_policy(:);
fid2 = fopen('../../results/key1000/q5_variance_summary_1000.csv', 'w');
fprintf(fid2, 'policy,n,var_defend_lower,var_defend_lower_sig,var_shrug_lower_sig,var_sig_none,geo_mean_var_ratio,median_var_ratio,mean_delta_hp,mean_lower_defend,mean_lower_shrug,q95_lower_defend,q95_lower_shrug,q95_equal,risk10_lower_defend,risk10_lower_shrug\n');
for p = 1:4
  if p <= 3
    med = median(ratio_by_policy(p, :));
  else
    med = median(all_ratios);
  end
  fprintf(fid2, '%s,%d,%d,%d,%d,%d,%.6f,%.6f,%.6f,%d,%d,%d,%d,%d,%d,%d\n', ...
    policy_names{p}, sum_n(p), sum_var_def_lower(p), sum_var_sig_def(p), sum_var_sig_shrug(p), sum_var_sig_none(p), ...
    exp(sum_log_ratio(p) / sum_n(p)), med, sum_delta_mean(p) / sum_n(p), ...
    sum_mean_lower_def(p), sum_mean_lower_shrug(p), sum_q95_lower_def(p), sum_q95_lower_shrug(p), sum_q95_equal(p), ...
    sum_risk_lower_def(p), sum_risk_lower_shrug(p));
end
fclose(fid2);
fprintf('Q5_VARIANCE_DONE\n');
