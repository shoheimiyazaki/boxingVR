-- 見込みの守りを脳が決める: 出る時間に余裕の比（params.ratio）を掛けて比べる。比が大きいほど早めに見込む。
return {
  interval = 0.05,
  decide = function(s)
    return guess(rules(), s.guessTime < s.escapeTime * params.ratio)
  end,
}
