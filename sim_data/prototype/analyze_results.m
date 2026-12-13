function analyze_results(input_file, output_file)
  T = readtable(input_file);
  ids = unique(T.exp_num);
  n = numel(ids);
  out = zeros(n, 13);
  for i = 1:n
    mask = T.exp_num == ids(i);
    hp = T.hp_loss(mask);
    win = T.win(mask);
    turns = T.turns(mask);
    bash = T.bash_draw_turn(mask);
    energy = T.energy_wasted(mask);
    timeout = T.timeout(mask);
    boot = bootstrp(200, @mean, hp);
    ci = quantile(boot, [0.025 0.975]);
    out(i, :) = [ids(i), numel(hp), mean(win), mean(hp), median(hp), ...
                 quantile(hp, 0.95), ci(1), ci(2), mean(turns), ...
                 mean(bash > 0), mean(bash >= 1 & bash <= 3), ...
                 mean(energy), mean(timeout)];
  end
  fid = fopen(output_file, 'w');
  fprintf(fid, 'exp_num,n,win_rate,hp_mean,hp_median,hp_q95,hp_ci_lo,hp_ci_hi,turns_mean,bash_seen,bash_by3,energy_wasted_mean,timeout_rate\n');
  for i = 1:n
    fprintf(fid, '%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', out(i, :));
  end
  fclose(fid);
end