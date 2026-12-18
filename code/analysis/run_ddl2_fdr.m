fprintf('DDL2_FDR_BEGIN\n');
D = readtable('../../results/q5_upgrade.csv');
m = size(D, 1);
p = zeros(m,1); tstat = zeros(m,1);
for i = 1:m
  mu = D.delta_hp_mean(i); sd = D.delta_hp_std(i); np = D.n_pairs(i);
  if sd > 0; tt = mu / (sd / sqrt(np)); else; tt = 0; end
  tstat(i) = tt;
  p(i) = 2 * (1 - tcdf(abs(tt), np - 1));
end
[ps, idx] = sort(p);
q = ps * m ./ (1:m);
for i = m-1:-1:1
  if q(i) > q(i+1); q(i) = q(i+1); end
end
fid = fopen('../../results/q5_fdr.csv', 'w');
fprintf(fid, 'rank,deck_id,enemy_id,policy,delta_hp_mean,delta_hp_std,n_pairs,t_stat,p_value,q_value,reject_fdr\n');
for j = 1:m
  i = idx(j);
  rej = double(q(j) <= 0.05);
  fprintf(fid, '%d,%s,%s,%s,%.6f,%.6f,%d,%.6f,%.6f,%.6f,%d\n', ...
    j, D.deck_id{i}, D.enemy_id{i}, D.policy{i}, D.delta_hp_mean(i), D.delta_hp_std(i), D.n_pairs(i), tstat(i), p(i), q(j), rej);
end
fclose(fid);
fprintf('DDL2_FDR_DONE\n');
