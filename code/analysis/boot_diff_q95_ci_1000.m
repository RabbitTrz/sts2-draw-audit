function ci = boot_diff_q95_ci_1000(x1, x2, IDX)
  x1 = x1(:); x2 = x2(:);
  S1 = sort(x1(IDX), 2); q1 = S1(:, 950);
  S2 = sort(x2(IDX), 2); q2 = S2(:, 950);
  d = q2 - q1;
  ci = quantile(d, [0.025 0.975]);
end
