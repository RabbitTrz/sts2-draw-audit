fprintf('DDL2_Q5_BEGIN\n');
D = readtable('../../results/q5_upgrade.csv');
n = size(D, 1);
strike = zeros(n,1); en_nib = zeros(n,1); en_shr = zeros(n,1); pol_agg = zeros(n,1); pol_def = zeros(n,1);
yd = zeros(n,1); yq = zeros(n,1);
for i = 1:n
  dk = D.deck_id{i};
  if strcmp(dk, 'q5_base'); strike(i) = 5;
  elseif strcmp(dk, 'q5_atk'); strike(i) = 6;
  elseif strcmp(dk, 'q5_def'); strike(i) = 4;
  else; error('unknown deck'); end
  en_nib(i) = double(strcmp(D.enemy_id{i}, 'nibbit'));
  en_shr(i) = double(strcmp(D.enemy_id{i}, 'shrinker_beetle'));
  pol_agg(i) = double(strcmp(D.policy{i}, 'aggressive'));
  pol_def(i) = double(strcmp(D.policy{i}, 'defensive'));
  yd(i) = D.delta_hp_mean(i);
  yq(i) = D.delta_hp_q95(i);
end
one = ones(n,1);
X = [one, strike, en_nib, en_shr, pol_agg, pol_def, strike.*pol_agg, strike.*pol_def];
terms = {'intercept','strike_count','enemy_nibbit','enemy_shrinker','policy_aggressive','policy_defensive','strike_x_aggressive','strike_x_defensive'};
fidc = fopen('../../results/q5_response_surface.csv', 'w');
fprintf(fidc, 'outcome,term,coef,std_err,ci_lo,ci_hi,t_stat\n');
fidd = fopen('../../results/q5_response_diagnostics.csv', 'w');
fprintf(fidd, 'outcome,n,k,r2,adj_r2,rmse,loo_rmse\n');
outcomes = {'delta_hp_mean', 'delta_hp_q95'};
for oi = 1:2
  if oi == 1; y = yd; else; y = yq; end
  [b, se, r2, adj, rmse, loo] = ols_stats(X, y);
  fprintf(fidd, '%s,%d,%d,%.6f,%.6f,%.6f,%.6f\n', outcomes{oi}, n, size(X,2), r2, adj, rmse, loo);
  tc = tinv(0.975, n - size(X,2));
  for ti = 1:numel(terms)
    if se(ti) > 0; tstat = b(ti)/se(ti); else; tstat = 0; end
    fprintf(fidc, '%s,%s,%.6f,%.6f,%.6f,%.6f,%.6f\n', outcomes{oi}, terms{ti}, b(ti), se(ti), b(ti)-tc*se(ti), b(ti)+tc*se(ti), tstat);
  end
end
fclose(fidc); fclose(fidd);
fprintf('DDL2_Q5_DONE\n');
