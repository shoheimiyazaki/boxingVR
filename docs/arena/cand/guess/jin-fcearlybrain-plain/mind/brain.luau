-- 見込みの守りを脳が決める（いちばん素直な形）: 今振られたら着く時間が、届く範囲の外へ出る時間より短ければ見込んで守る。
return {
  interval = 0.05,
  decide = function(s)
    return guess(rules(), s.guessTime < s.escapeTime)
  end,
}
