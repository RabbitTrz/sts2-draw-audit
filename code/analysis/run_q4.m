fprintf('Q4_BEGIN\n');
M = readmatrix('../../results/analysis_data_numeric.csv');
meta = readmatrix('../../results/analysis_meta_numeric.csv');
E = readtable('../../sim_data/final/experiments.csv');
rng(20261214);
IDX = randi(100, 1000, 100);
enemy_names = {'nibbit', 'shrinker_beetle', 'seapunk'};
policy_names = {'aggressive', 'defensive', 'balanced'};
deck_names = {'q4_iron_setup', 'q4_iron_dismantle', 'q4_silent_anticipate', 'q4_silent_flechettes'};
tracked_names = {'none', 'setup_strike', 'dismantle', 'anticipate', 'flechettes'};

fid = fopen('../../results/q4_variance.csv', 'w');
fprintf(fid, 'exp_num,experiment_id,deck_id,enemy_id,policy,tracked_card,n,n_played,n_never,first_draw_mean,first_draw_rate,first_play_mean,first_play_rate,hp_mean_all,hp_mean_played,var_total,var_between,var_within,r2_turn,r2_linear,slope_hp_per_turn,hp_mean_early,hp_mean_late,late_minus_early\n');
fic = fopen('../../results/q4_conditional.csv', 'w');
fprintf(fic, 'exp_num,experiment_id,deck_id,enemy_id,policy,tracked_card,turn_type,turn,n,hp_mean,hp_median,hp_q95,win_rate,turns_mean\n');

card_sum = zeros(4, 8); % hp_mean, r2_turn, r2_linear, lme, first_play_mean, n_never, hp_early, hp_late
card_cnt = zeros(4, 1);

for d = 1:4
  dc = d + 7;
  for en = 1:3
    for p = 1:3
      idx = find(meta(:,2)==4 & meta(:,4)==dc & meta(:,10)==en & meta(:,5)==p);
      if numel(idx) ~= 1
        error('Q4 cell mapping failed');
      end
      tc = meta(idx, 9);
      t = cellvec(M, idx, 11);
      y = cellvec(M, idx, 4);
      dt = cellvec(M, idx, 10);
      winv = cellvec(M, idx, 3);
      turnv = cellvec(M, idx, 7);
      n = numel(y);
      played = t >= 0;
      n_played = sum(played);
      n_never = n - n_played;
      fd_rate = mean(dt >= 0);
      if sum(dt >= 0) > 0; fd_mean = mean(dt(dt >= 0)); else; fd_mean = NaN; end
      fp_rate = n_played / n;
      if n_played > 0; fp_mean = mean(t(played)); else; fp_mean = NaN; end
      hm_all = mean(y);
      if n_played > 0; hm_played = mean(y(played)); else; hm_played = NaN; end

      if n_played >= 2
        yp = y(played); tp = t(played);
        mu = mean(yp);
        ss_total = sum((yp - mu).^2);
        u = unique(tp);
        ss_between = 0; ss_within = 0;
        for k = 1:numel(u)
          mk = tp == u(k);
          nk = sum(mk); m = mean(yp(mk));
          ss_between = ss_between + nk * (m - mu)^2;
          ss_within = ss_within + sum((yp(mk) - m).^2);
        end
        var_total = ss_total / n_played;
        var_between = ss_between / n_played;
        var_within = ss_within / n_played;
        if ss_total > 0; r2_turn = ss_between / ss_total; else; r2_turn = NaN; end
        mt = mean(tp); my = mean(yp);
        cov_ty = mean((tp - mt) .* (yp - my));
        vart = mean((tp - mt).^2); vary = mean((yp - my).^2);
        if vart > 0 && vary > 0
          r2_lin = (cov_ty^2) / (vart * vary);
          slope = cov_ty / vart;
        else
          r2_lin = NaN; slope = NaN;
        end
        early = tp <= 2; late = tp >= 3;
        if sum(early) > 0; he = mean(yp(early)); else; he = NaN; end
        if sum(late) > 0; hl = mean(yp(late)); else; hl = NaN; end
        if ~isnan(he) && ~isnan(hl); lme = hl - he; else; lme = NaN; end
      else
        var_total = NaN; var_between = NaN; var_within = NaN; r2_turn = NaN;
        r2_lin = NaN; slope = NaN; he = NaN; hl = NaN; lme = NaN;
      end

      eid = E.experiment_id{idx};
      fprintf(fid, '%d,%s,%s,%s,%s,%s,%d,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
        idx, eid, deck_names{d}, enemy_names{en}, policy_names{p}, tracked_names{tc+1}, ...
        n, n_played, n_never, fd_mean, fd_rate, fp_mean, fp_rate, hm_all, hm_played, ...
        var_total, var_between, var_within, r2_turn, r2_lin, slope, he, hl, lme);

      % conditional by first draw turn
      ud = unique(dt);
      for k = 1:numel(ud)
        mk = dt == ud(k);
        yy = y(mk);
        fprintf(fic, '%d,%s,%s,%s,%s,%s,draw,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          idx, eid, deck_names{d}, enemy_names{en}, policy_names{p}, tracked_names{tc+1}, ...
          ud(k), sum(mk), mean(yy), median(yy), quantile(yy, 0.95), mean(winv(mk)), mean(turnv(mk)));
      end
      % conditional by first play turn (includes -1 = never played)
      up = unique(t);
      for k = 1:numel(up)
        mk = t == up(k);
        yy = y(mk);
        fprintf(fic, '%d,%s,%s,%s,%s,%s,play,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          idx, eid, deck_names{d}, enemy_names{en}, policy_names{p}, tracked_names{tc+1}, ...
          up(k), sum(mk), mean(yy), median(yy), quantile(yy, 0.95), mean(winv(mk)), mean(turnv(mk)));
      end

      if tc >= 1
        card_cnt(tc) = card_cnt(tc) + 1;
        card_sum(tc, 1) = card_sum(tc, 1) + hm_all;
        if ~isnan(r2_turn); card_sum(tc, 2) = card_sum(tc, 2) + r2_turn; end
        if ~isnan(r2_lin); card_sum(tc, 3) = card_sum(tc, 3) + r2_lin; end
        if ~isnan(lme); card_sum(tc, 4) = card_sum(tc, 4) + lme; end
        if ~isnan(fp_mean); card_sum(tc, 5) = card_sum(tc, 5) + fp_mean; end
        card_sum(tc, 6) = card_sum(tc, 6) + n_never;
        if ~isnan(he); card_sum(tc, 7) = card_sum(tc, 7) + he; end
        if ~isnan(hl); card_sum(tc, 8) = card_sum(tc, 8) + hl; end
      end
    end
  end
end
fclose(fid);
fclose(fic);

fid = fopen('../../results/q4_card_summary.csv', 'w');
fprintf(fid, 'tracked_card,n_cells,mean_hp_mean,mean_r2_turn,mean_r2_linear,mean_late_minus_early,mean_first_play_mean,mean_n_never,mean_hp_early,mean_hp_late\n');
for tc = 1:4
  c = card_cnt(tc);
  if c > 0
    fprintf(fid, '%s,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
      tracked_names{tc+1}, c, card_sum(tc,1)/c, card_sum(tc,2)/c, card_sum(tc,3)/c, ...
      card_sum(tc,4)/c, card_sum(tc,5)/c, card_sum(tc,6)/c, card_sum(tc,7)/c, card_sum(tc,8)/c);
  end
end
fclose(fid);
fprintf('Q4_DONE\n');
