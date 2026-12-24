fprintf('Q5_BEGIN\n');
M = readmatrix('../../results/key1000/analysis_data_numeric.csv');
meta = readmatrix('../../results/key1000/analysis_meta_numeric.csv');
rng(20261214);
IDX = randi(1000, 1000, 1000);
deck_names = {'q5_base', 'q5_atk', 'q5_def'};
enemy_names = {'nibbit', 'shrinker_beetle', 'seapunk'};
policy_names = {'aggressive', 'defensive', 'balanced'};

fid = fopen('../../results/key1000/q5_upgrade_1000.csv', 'w');
fprintf(fid, 'question_id,deck_id,enemy_id,policy,n_pairs,hp_mean_defend,hp_mean_shrug,delta_hp_mean,delta_hp_mean_ci_lo,delta_hp_mean_ci_hi,delta_hp_std,delta_hp_dz,hp_q95_defend,hp_q95_shrug,delta_hp_q95,delta_hp_q95_ci_lo,delta_hp_q95_ci_hi,delta_win_mean,delta_win_ci_lo,delta_win_ci_hi,delta_turns_mean,delta_turns_ci_lo,delta_turns_ci_hi,better_hp_mean,ci_excludes_0\n');

for d = 1:3
  dc = d + 11;
  for en = 1:3
    for p = 1:3
      idd = find(meta(:,2)==5 & meta(:,4)==dc & meta(:,10)==en & meta(:,5)==p & meta(:,8)==1);
      ids = find(meta(:,2)==5 & meta(:,4)==dc & meta(:,10)==en & meta(:,5)==p & meta(:,8)==2);
      if numel(idd) ~= 1 || numel(ids) ~= 1
        error('Q5 cell mapping failed');
      end
      xd = cellvec(M, idd, 4); xs = cellvec(M, ids, 4);
      wd = cellvec(M, idd, 3); ws = cellvec(M, ids, 3);
      td = cellvec(M, idd, 7); ts = cellvec(M, ids, 7);
      dhp = xd - xs; dwin = wd - ws; dturn = td - ts;
      md = mean(dhp); sd = std(dhp); cihp = boot_mean_ci(dhp, IDX);
      if sd > 0; dz = md / sd; else; dz = 0; end
      qd = quantile(xd, 0.95); qs = quantile(xs, 0.95);
      ciq = boot_diff_q95_ci_1000(xs, xd, IDX); % defend - shrug
      ciw = boot_mean_ci(dwin, IDX);
      cit = boot_mean_ci(dturn, IDX);
      if md < 0; better = 'defend'; elseif md > 0; better = 'shrug'; else; better = 'tie'; end
      if cihp(1) > 0 || cihp(2) < 0; excl = 1; else; excl = 0; end
      fprintf(fid, 'Q5,%s,%s,%s,1000,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%s,%d\n', ...
        deck_names{d}, enemy_names{en}, policy_names{p}, ...
        mean(xd), mean(xs), md, cihp(1), cihp(2), sd, dz, ...
        qd, qs, qd-qs, ciq(1), ciq(2), ...
        mean(dwin), ciw(1), ciw(2), mean(dturn), cit(1), cit(2), better, excl);
    end
  end
end
fclose(fid);
fprintf('Q5_DONE\n');
