function ci = boot_q95_ci(x, IDX)
  x = x(:);
  xb = x(IDX);
  S = sort(xb, 2);
  q = S(:, 95);
  ci = quantile(q, [0.025 0.975]);
end
