fprintf('Q2_BEGIN\n');
M = readmatrix('../../results/analysis_data_numeric.csv');
meta = readmatrix('../../results/analysis_meta_numeric.csv');
rng(20261214);
IDX = randi(100, 1000, 100);
policy_names = {'aggressive', 'defensive', 'balanced'};
metric_names = {'combat_hp_loss', 'net_hp_loss', 'hp_loss_pct', 'turns', 'win'};
metric_cols = [4, 5, 6, 7, 3];

fid = fopen('../../results/q2_paired.csv', 'w');
fprintf(fid, 'question_id,policy,contrast,metric,n,mean_delta,ci_lo,ci_hi,delta_std,cohen_dz\n');

for p = 1:3
  ib = find(meta(:,2)==2 & meta(:,4)==4 & meta(:,5)==p);
  ip = find(meta(:,2)==2 & meta(:,4)==5 & meta(:,5)==p);
  im = find(meta(:,2)==2 & meta(:,4)==3 & meta(:,5)==p);
  for ci = 1:2
    if ci == 1
      ic = ip; cname = 'plus_minus_base';
    else
      ic = im; cname = 'minus_minus_base';
    end
    for mi = 1:numel(metric_cols)
      col = metric_cols(mi);
      xb = cellvec(M, ib, col);
      xc = cellvec(M, ic, col);
      d = xc - xb;
      md = mean(d); sd = std(d); ci95 = boot_mean_ci(d, IDX);
      if sd > 0; dz = md / sd; else; dz = 0; end
      fprintf(fid, 'Q2,%s,%s,%s,100,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
        policy_names{p}, cname, metric_names{mi}, md, ci95(1), ci95(2), sd, dz);
    end
  end
end
fclose(fid);
fprintf('Q2_DONE\n');
