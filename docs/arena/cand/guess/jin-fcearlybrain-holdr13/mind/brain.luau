-- 危ない間は新しい技を始めない（brain-hold）に、見込みの余裕の比（params.ratio）を足した形。
return {
  interval = 0.05,
  decide = function(s)
    local danger = s.guessTime < s.escapeTime * params.ratio
    if danger and s.busy < 0.5 and s.guessTime < params.holdBelow then
      return guess(hold(), true)
    end
    return guess(rules(), danger)
  end,
}
