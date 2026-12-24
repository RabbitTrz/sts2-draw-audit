fprintf('INTERP_BEGIN\n');
M = readmatrix('../../results/key1000/interp_data_numeric.csv');
rng(20261224);
IDX = randi(1000, 1000, 1000);
B = 1000;

fid = fopen('../../results/key1000/interp_choker_contrast.csv', 'w');
fprintf(fid, 'mix_index,mix_id,cloak_copies,lambda_cloak,mean_none,mean_choker,mean_philo,var_none,var_choker,var_philo,q95_none,q95_choker,q95_philo,delta_mean_choker,delta_mean_choker_lo,delta_mean_choker_hi,delta_mean_philo,delta_mean_philo_lo,delta_mean_philo_hi,delta_mean_diff,delta_mean_diff_lo,delta_mean_diff_hi,delta_var_choker,delta_var_philo,delta_var_ratio,delta_var_ratio_lo,delta_var_ratio_hi,raw_var_ratio,raw_var_ratio_lo,raw_var_ratio_hi,delta_q95_choker,delta_q95_philo\n');

dcm = zeros(1,4); dpm = zeros(1,4); dvc = zeros(1,4); dvp = zeros(1,4);

for k = 0:3
  i0 = k*3 + 1;
  i1 = k*3 + 2;
  i2 = k*3 + 3;
  xn = cellvec(M, i0, 4);
  xc = cellvec(M, i1, 4);
  xp = cellvec(M, i2, 4);
  dc = xc - xn;
  dp = xp - xn;

  mn = mean(xn); mc = mean(xc); mp = mean(xp);
  vn = var(xn); vc = var(xc); vp = var(xp);
  qn = quantile(xn, 0.95); qc = quantile(xc, 0.95); qp = quantile(xp, 0.95);

  mdc = mean(dc); mdp = mean(dp);
  cidc = boot_mean_ci(dc, IDX);
  cidp = boot_mean_ci(dp, IDX);
  mdiff = mdc - mdp;
  cidiff = boot_mean_ci(dc - dp, IDX);

  vdc = var(dc); vdp = var(dp);
  vrd = vdc / vdp;
  vrr = vc / vp;
  rbd = zeros(B,1); rbr = zeros(B,1);
  for b = 1:B
    ii = IDX(b, :);
    dcb = dc(ii); dpb = dp(ii);
    vdb = var(dcb); vpb = var(dpb);
    if vpb > 0; rbd(b) = vdb / vpb; else; rbd(b) = 1; end
    xcb = xc(ii); xpb = xp(ii);
    vcb = var(xcb); vpb2 = var(xpb);
    if vpb2 > 0; rbr(b) = vcb / vpb2; else; rbr(b) = 1; end
  end
  cird = quantile(rbd, [0.025 0.975]);
  cirr = quantile(rbr, [0.025 0.975]);

  qdc = quantile(dc, 0.95); qdp = quantile(dp, 0.95);
  dcm(k+1) = mdc; dpm(k+1) = mdp; dvc(k+1) = vdc; dvp(k+1) = vdp;

  mid = sprintf('interp_m%d', k);
  fprintf(fid, '%d,%s,%d,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f,%.6f\n', ...
    k, mid, k, k/3, mn, mc, mp, vn, vc, vp, qn, qc, qp, ...
    mdc, cidc(1), cidc(2), mdp, cidp(1), cidp(2), mdiff, cidiff(1), cidiff(2), ...
    vdc, vdp, vrd, cird(1), cird(2), vrr, cirr(1), cirr(2), qdc, qdp);
end
fclose(fid);

fidc = fopen('../../results/key1000/interp_choker_linear_check.csv', 'w');
fprintf(fidc, 'mix_index,mix_id,lambda_cloak,arm,actual_delta_mean,endpoint_linear_pred,error_pred_minus_actual\n');
for k = 1:2
  lam = k/3;
  mid = sprintf('interp_m%d', k);
  ac = dcm(k+1); pc = dcm(1) + lam * (dcm(4) - dcm(1));
  ap = dpm(k+1); pp = dpm(1) + lam * (dpm(4) - dpm(1));
  fprintf(fidc, '%d,%s,%.6f,choker,%.6f,%.6f,%.6f\n', k, mid, lam, ac, pc, pc-ac);
  fprintf(fidc, '%d,%s,%.6f,philo,%.6f,%.6f,%.6f\n', k, mid, lam, ap, pp, pp-ap);
end
fclose(fidc);

fidf = fopen('../../results/key1000/interp_choker_linear_fit.csv', 'w');
fprintf(fidf, 'arm,metric,slope_per_lambda,intercept,r2_linear,values_m0_m1_m2_m3\n');
xs = [0 1/3 2/3 1];
mx = mean(xs); sxx = sum((xs - mx).^2);
ys = {dcm, dpm, dvc, dvp};
arms = {'choker','philo','choker','philo'};
mets = {'delta_mean','delta_mean','delta_var','delta_var'};
for j = 1:4
  y = ys{j};
  my = mean(y);
  slope = sum((xs - mx) .* (y - my)) / sxx;
  intercept = my - slope * mx;
  pred = intercept + slope * xs;
  ssres = sum((y - pred).^2);
  sstot = sum((y - my).^2);
  if sstot > 0; r2 = 1 - ssres / sstot; else; r2 = 0; end
  fprintf(fidf, '%s,%s,%.6f,%.6f,%.6f,%.6f;%.6f;%.6f;%.6f\n', ...
    arms{j}, mets{j}, slope, intercept, r2, y(1), y(2), y(3), y(4));
end
fclose(fidf);
fprintf('INTERP_DONE\n');
