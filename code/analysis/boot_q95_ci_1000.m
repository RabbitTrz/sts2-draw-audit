function ci = boot_q95_ci_1000(x, IDX)
  x = x(:);
  xb = x(IDX);
  S = sort(xb, 2);
  q = S(:, 950);
  ci = quantile(q, [0.025 0.975]);
end
