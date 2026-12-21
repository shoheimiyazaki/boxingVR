-- 傷むほど用心深く: 余裕の比を自分の傷み（0〜1）で大きくする（ratio = 1 + params.gain * injury）。
return {
  interval = 0.05,
  decide = function(s)
    local ratio = 1 + params.gain * s.injury
    return guess(rules(), s.guessTime < s.escapeTime * ratio)
  end,
}
