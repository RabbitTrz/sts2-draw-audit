fprintf('SUMMARY_BEGIN\n');
M = readmatrix('../../results/key1000/analysis_data_numeric.csv');
E = readtable('../../sim_data/key1000/experiments_q1q5_1000.csv');
rng(20261214);
IDX = randi(1000, 1000, 1000);

fid = fopen('../../results/key1000/summary_1000.csv', 'w');
fprintf(fid, 'exp_num,experiment_id,question_id,character_id,deck_id,enemy_id,policy,energy,draw,upgrade_variant,tracked_card,n,win_rate,win_ci_lo,win_ci_hi,death_rate,timeout_rate,hp_mean,hp_mean_ci_lo,hp_mean_ci_hi,hp_median,hp_q95,hp_q95_ci_lo,hp_q95_ci_hi,hp_win_mean,turns_mean,energy_wasted_mean,first_draw_rate,first_play_mean\n');
fid1 = fopen('../../results/key1000/q1_curves_1000.csv', 'w');
fprintf(fid1, 'exp_num,experiment_id,deck_id,policy,energy,draw,n,win_rate,hp_mean,hp_mean_ci_lo,hp_mean_ci_hi,hp_q95,hp_q95_ci_lo,hp_q95_ci_hi,hp_median,turns_mean,energy_wasted_mean\n');

for i = 1:108
  mask = M(:, 1) == i;
  n = sum(mask);
  win = M(mask, 3);
  x = M(mask, 4);
  hp_mean = mean(x);
  ci_mean = boot_mean_ci(x, IDX);
  hp_median = median(x);
  hp_q95 = quantile(x, 0.95);
  ci_q95 = boot_q95_ci_1000(x, IDX);
  win_rate = mean(win);
  ci_win = boot_mean_ci(win, IDX);
  death_rate = mean(M(mask, 8));
  timeout_rate = mean(M(mask, 9));
  winsel = x(win == 1);
  if numel(winsel) > 0
    hp_win_mean = mean(winsel);
  else
    hp_win_mean = NaN;
  end
  turns_mean = mean(M(mask, 7));
  ew_mean = mean(M(mask, 12));

  q = E.question_id{i};
  if strcmp(q, 'Q4')
    fd = M(mask, 10);
    fp = M(mask, 11);
    s_fd = sprintf('%.6f', mean(fd >= 0));
    played = fp(fp >= 0);
    if numel(played) > 0
      s_fp = sprintf('%.6f', mean(played));
    else
      s_fp = 'NaN';
    end
  else
    s_fd = '';
    s_fp = '';
  end

  fprintf(fid, '%d,%s,%s,%s,%s,%s,%s,%d,%d,%s,%s,%d', ...
    i, E.experiment_id{i}, q, E.character_id{i}, E.deck_id{i}, E.enemy_id{i}, E.policy{i}, ...
    E.energy(i), E.draw(i), E.upgrade_variant{i}, E.tracked_card{i}, n);
  fprintf(fid, ',%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f', ...
    win_rate, ci_win(1), ci_win(2), death_rate, timeout_rate, ...
    hp_mean, ci_mean(1), ci_mean(2), hp_median, hp_q95, ci_q95(1), ci_q95(2), ...
    hp_win_mean, turns_mean, ew_mean);
  fprintf(fid, ',%s,%s\n', s_fd, s_fp);

  if strcmp(q, 'Q1')
    fprintf(fid1, '%d,%s,%s,%s,%d,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
      i, E.experiment_id{i}, E.deck_id{i}, E.policy{i}, E.energy(i), E.draw(i), n, ...
      win_rate, hp_mean, ci_mean(1), ci_mean(2), hp_q95, ci_q95(1), ci_q95(2), ...
      hp_median, turns_mean, ew_mean);
  end
end
fclose(fid);
fclose(fid1);
fprintf('SUMMARY_DONE\n');
