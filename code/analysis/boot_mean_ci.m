function ci = boot_mean_ci(x, IDX)
  x = x(:);
  xb = x(IDX);
  bm = mean(xb, 2);
  ci = quantile(bm, [0.025 0.975]);
end
