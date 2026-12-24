fprintf('Q1_BEGIN\n');
M = readmatrix('../../results/key1000/analysis_data_numeric.csv');
meta = readmatrix('../../results/key1000/analysis_meta_numeric.csv');
rng(20261214);
IDX = randi(1000, 1000, 1000);
deck_names = {'q1_bash', 'q1_twin'};
policy_names = {'aggressive', 'defensive', 'balanced'};

fidm = fopen('../../results/key1000/q1_marginal_1000.csv', 'w');
fprintf(fidm, 'deck_id,policy,axis,fixed_level,from_level,to_level,metric,n,mean_delta,ci_lo,ci_hi,delta_std,cohen_dz\n');
fidd = fopen('../../results/key1000/q1_deck_contrast_1000.csv', 'w');
fprintf(fidd, 'energy,draw,policy,n_pairs,mean_delta_hp,ci_hp_lo,ci_hp_hi,mean_delta_win,ci_win_lo,ci_win_hi\n');

for d = 1:2
  for p = 1:3
    % energy contrasts at fixed draw
    for dr = 4:6
      for e0 = 2:3
        e1 = e0 + 1;
        i0 = find(meta(:,2)==1 & meta(:,4)==d & meta(:,5)==p & meta(:,6)==e0 & meta(:,7)==dr);
        i1 = find(meta(:,2)==1 & meta(:,4)==d & meta(:,5)==p & meta(:,6)==e1 & meta(:,7)==dr);
        x0 = cellvec(M, i0, 4); x1 = cellvec(M, i1, 4);
        w0 = cellvec(M, i0, 3); w1 = cellvec(M, i1, 3);
        dx = x1 - x0; dw = w1 - w0;
        [mx, sx] = deal(mean(dx), std(dx));
        cix = boot_mean_ci(dx, IDX);
        [mw, sw] = deal(mean(dw), std(dw));
        ciw = boot_mean_ci(dw, IDX);
        if sx > 0; dzx = mx / sx; else; dzx = 0; end
        if sw > 0; dzw = mw / sw; else; dzw = 0; end
        fprintf(fidm, '%s,%s,energy,%d,%d,%d,combat_hp_loss,1000,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          deck_names{d}, policy_names{p}, dr, e0, e1, mx, cix(1), cix(2), sx, dzx);
        fprintf(fidm, '%s,%s,energy,%d,%d,%d,win,1000,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          deck_names{d}, policy_names{p}, dr, e0, e1, mw, ciw(1), ciw(2), sw, dzw);
      end
    end
    % draw contrasts at fixed energy
    for e = 2:4
      for d0 = 4:5
        d1 = d0 + 1;
        i0 = find(meta(:,2)==1 & meta(:,4)==d & meta(:,5)==p & meta(:,6)==e & meta(:,7)==d0);
        i1 = find(meta(:,2)==1 & meta(:,4)==d & meta(:,5)==p & meta(:,6)==e & meta(:,7)==d1);
        x0 = cellvec(M, i0, 4); x1 = cellvec(M, i1, 4);
        w0 = cellvec(M, i0, 3); w1 = cellvec(M, i1, 3);
        dx = x1 - x0; dw = w1 - w0;
        mx = mean(dx); sx = std(dx); cix = boot_mean_ci(dx, IDX);
        mw = mean(dw); sw = std(dw); ciw = boot_mean_ci(dw, IDX);
        if sx > 0; dzx = mx / sx; else; dzx = 0; end
        if sw > 0; dzw = mw / sw; else; dzw = 0; end
        fprintf(fidm, '%s,%s,draw,%d,%d,%d,combat_hp_loss,1000,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          deck_names{d}, policy_names{p}, e, d0, d1, mx, cix(1), cix(2), sx, dzx);
        fprintf(fidm, '%s,%s,draw,%d,%d,%d,win,1000,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          deck_names{d}, policy_names{p}, e, d0, d1, mw, ciw(1), ciw(2), sw, dzw);
      end
    end
  end
end

% TwinStrike - Bash paired contrast
for e = 2:4
  for dr = 4:6
    for p = 1:3
      ib = find(meta(:,2)==1 & meta(:,4)==1 & meta(:,5)==p & meta(:,6)==e & meta(:,7)==dr);
      it = find(meta(:,2)==1 & meta(:,4)==2 & meta(:,5)==p & meta(:,6)==e & meta(:,7)==dr);
      xb = cellvec(M, ib, 4); xt = cellvec(M, it, 4);
      wb = cellvec(M, ib, 3); wt = cellvec(M, it, 3);
      dx = xt - xb; dw = wt - wb;
      cix = boot_mean_ci(dx, IDX); ciw = boot_mean_ci(dw, IDX);
      fprintf(fidd, '%d,%d,%s,1000,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
        e, dr, policy_names{p}, mean(dx), cix(1), cix(2), mean(dw), ciw(1), ciw(2));
    end
  end
end
fclose(fidm); fclose(fidd);
fprintf('Q1_DONE\n');
