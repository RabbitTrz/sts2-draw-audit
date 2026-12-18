function [b, se, r2, adj, rmse, loo] = ols_stats(X, y)
  n = size(X, 1); k = size(X, 2);
  b = X \ y;
  res = y - X * b;
  rss = sum(res.^2);
  tss = sum((y - mean(y)).^2);
  r2 = 1 - rss / tss;
  adj = 1 - (1 - r2) * (n - 1) / (n - k);
  rmse = sqrt(rss / n);
  sigma2 = rss / (n - k);
  covb = sigma2 * inv(X' * X);
  se = sqrt(diag(covb));
  errs = zeros(n, 1);
  for i = 1:n
    keep = ones(n, 1) > 0;
    keep(i) = false;
    bi = X(keep, :) \ y(keep);
    errs(i) = y(i) - X(i, :) * bi;
  end
  loo = sqrt(mean(errs.^2));
end
