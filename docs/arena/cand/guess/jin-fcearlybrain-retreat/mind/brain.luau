-- 危ない間は下がって届く範囲の外へ出る: 外へ出る前に着くなら、打ち始めずに下がりながら見込みで守る（足は技の最中は上書きしない）。
return {
  interval = 0.05,
  decide = function(s)
    if s.guessTime < s.escapeTime * params.ratio and s.busy < 0.5 then
      return guess(retreat(), true)
    end
    return rules()
  end,
}
