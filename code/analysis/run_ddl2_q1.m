fprintf('DDL2_Q1_BEGIN\n');
M = readmatrix('../../results/analysis_data_numeric.csv');
meta = readmatrix('../../results/analysis_meta_numeric.csv');
q1rows = find(meta(:,2) == 1);
deck_names = {'q1_bash', 'q1_twin'};
policy_names = {'aggressive', 'defensive', 'balanced'};

% actual cell means/q95 by deck/policy/energy/draw
actual_mean = NaN(2,3,3,3);
actual_q95 = NaN(2,3,3,3);
for j = 1:numel(q1rows)
  r = q1rows(j); expn = meta(r,1); mask = M(:,1) == expn;
  dk = meta(r,4); pol = meta(r,5); ee = meta(r,6); dd = meta(r,7);
  actual_mean(dk, pol, ee-1, dd-3) = mean(M(mask,4));
  actual_q95(dk, pol, ee-1, dd-3) = quantile(M(mask,4), 0.95);
end

fidc = fopen('../../results/q1_response_surface.csv', 'w');
fprintf(fidc, 'deck_id,policy,outcome,term,coef,std_err,ci_lo,ci_hi,t_stat\n');
fidd = fopen('../../results/q1_response_diagnostics.csv', 'w');
fprintf(fidd, 'deck_id,policy,outcome,model,n,k,r2,adj_r2,rmse,loo_rmse\n');

B_hp = zeros(6,6); B_q95 = zeros(6,6);
terms = {'intercept','energy','draw','energy2','draw2','energy_x_draw'};
outcomes = {'hp_mean','hp_q95'};

g = 0;
for dk = 1:2
  for pol = 1:3
    g = g + 1;
    sel = q1rows((meta(q1rows,4) == dk) & (meta(q1rows,5) == pol));
    n = numel(sel);
    e = zeros(n,1); d = zeros(n,1); yh = zeros(n,1); yq = zeros(n,1);
    for j = 1:n
      r = sel(j); expn = meta(r,1); mask = M(:,1) == expn;
      e(j) = meta(r,6); d(j) = meta(r,7);
      yh(j) = mean(M(mask,4));
      yq(j) = quantile(M(mask,4), 0.95);
    end
    one = ones(n,1);
    Xlin = [one, e, d];
    Xint = [one, e, d, e.*d];
    Xq = [one, e, d, e.^2, d.^2, e.*d];
    for oi = 1:2
      if oi == 1; y = yh; oname = outcomes{1}; else; y = yq; oname = outcomes{2}; end
      [bl, sel_l, r2l, adjl, rmsel, lool] = ols_stats(Xlin, y);
      [bi, sel_i, r2i, adji, rmsei, looi] = ols_stats(Xint, y);
      [bq, se_q, r2q, adjq, rmseq, looq] = ols_stats(Xq, y);
      fprintf(fidd, '%s,%s,%s,linear,%d,%d,%.6f,%.6f,%.6f,%.6f\n', deck_names{dk}, policy_names{pol}, oname, n, size(Xlin,2), r2l, adjl, rmsel, lool);
      fprintf(fidd, '%s,%s,%s,interaction,%d,%d,%.6f,%.6f,%.6f,%.6f\n', deck_names{dk}, policy_names{pol}, oname, n, size(Xint,2), r2i, adji, rmsei, looi);
      fprintf(fidd, '%s,%s,%s,quadratic,%d,%d,%.6f,%.6f,%.6f,%.6f\n', deck_names{dk}, policy_names{pol}, oname, n, size(Xq,2), r2q, adjq, rmseq, looq);
      tc = 3.182; % t_{0.975, df=3}
      for ti = 1:6
        if se_q(ti) > 0; tstat = bq(ti)/se_q(ti); else; tstat = 0; end
        fprintf(fidc, '%s,%s,%s,%s,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
          deck_names{dk}, policy_names{pol}, oname, terms{ti}, bq(ti), se_q(ti), bq(ti)-tc*se_q(ti), bq(ti)+tc*se_q(ti), tstat);
      end
      if oi == 1; B_hp(g,:) = bq'; else; B_q95(g,:) = bq'; end
    end
  end
end
fclose(fidc); fclose(fidd);

% iso curves on per-group quadratic surfaces
fidi = fopen('../../results/q1_iso_curves.csv', 'w');
fprintf(fidi, 'deck_id,policy,energy,draw,hp_mean_pred,hp_q95_pred\n');
eg = 2:0.25:4; dg = 4:0.25:6;
g = 0;
for dk = 1:2
  for p = 1:3
    g = g + 1;
    for ig = 1:numel(eg)
      for jg = 1:numel(dg)
        em = q1_pred6(B_hp(g,:)', eg(ig), dg(jg));
        qm = q1_pred6(B_q95(g,:)', eg(ig), dg(jg));
        fprintf(fidi, '%s,%s,%.2f,%.2f,%.6f,%.6f\n', deck_names{dk}, policy_names{p}, eg(ig), dg(jg), em, qm);
      end
    end
  end
end
fclose(fidi);

% discrete constrained optimization on per-group surfaces
fido = fopen('../../results/q1_optimization.csv', 'w');
fprintf(fido, 'deck_id,policy,constraint,q95_limit,best_energy,best_draw,pred_hp_mean,pred_hp_q95,actual_hp_mean,actual_hp_q95,error_hp_mean,error_hp_q95,feasible\n');
limits = [10, 12, 15];
g = 0;
for dk = 1:2
  for p = 1:3
    g = g + 1;
    bm = B_hp(g,:)'; bq = B_q95(g,:)';
    % unconstrained
    bestm = Inf; be = NaN; bd = NaN; bqp = NaN;
    for ee = 2:4
      for dd = 4:6
        pm = q1_pred6(bm, ee, dd); pq = q1_pred6(bq, ee, dd);
        if pm < bestm; bestm = pm; be = ee; bd = dd; bqp = pq; end
      end
    end
    am = actual_mean(dk,p,be-1,bd-3); aq = actual_q95(dk,p,be-1,bd-3);
    fprintf(fido, '%s,%s,none,NaN,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,1\n', ...
      deck_names{dk}, policy_names{p}, be, bd, bestm, bqp, am, aq, bestm-am, bqp-aq);
    for li = 1:numel(limits)
      lim = limits(li);
      bestm = Inf; be = NaN; bd = NaN; bqp = NaN; feas = 0;
      for ee = 2:4
        for dd = 4:6
          pm = q1_pred6(bm, ee, dd); pq = q1_pred6(bq, ee, dd);
          if pq <= lim && pm < bestm
            bestm = pm; be = ee; bd = dd; bqp = pq; feas = 1;
          end
        end
      end
      if feas == 1
        am = actual_mean(dk,p,be-1,bd-3); aq = actual_q95(dk,p,be-1,bd-3);
        fprintf(fido, '%s,%s,q95_le,%d,%d,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,1\n', ...
          deck_names{dk}, policy_names{p}, lim, be, bd, bestm, bqp, am, aq, bestm-am, bqp-aq);
      else
        fprintf(fido, '%s,%s,q95_le,%d,NaN,NaN,NaN,NaN,NaN,NaN,NaN,NaN,0\n', ...
          deck_names{dk}, policy_names{p}, lim);
      end
    end
  end
end
fclose(fido);
fprintf('DDL2_Q1_DONE\n');
