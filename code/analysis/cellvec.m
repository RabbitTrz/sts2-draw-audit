function v = cellvec(M, expnum, col)
  rows = find(M(:, 1) == expnum);
  [~, ord] = sort(M(rows, 2));
  v = M(rows(ord), col);
end
