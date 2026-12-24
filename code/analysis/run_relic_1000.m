fprintf('RELIC_BEGIN\n');
M = readmatrix('../../results/key1000/relic_data_numeric.csv');
fid = fopen('../../results/key1000/relic_stats_balt.csv', 'w');
fprintf(fid, 'scenario_index,n,hp_mean,hp_sd,hp_var,hp_q95,turns_mean,win_rate\n');
for i = 1:14
  x = cellvec(M, i, 4);
  t = cellvec(M, i, 6);
  w = cellvec(M, i, 3);
  fprintf(fid, '%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
    i, numel(x), mean(x), std(x), var(x), quantile(x, 0.95), mean(t), mean(w));
end
fclose(fid);
fprintf('RELIC_DONE\n');
