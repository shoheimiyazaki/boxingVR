-- 危ない間は新しい技を始めない: 受ける点の約 6 割は自分の技の最中。今振られたら外へ出る前に着き、しかもすぐ着く
-- （guessTime < params.holdBelow 秒）なら、打ち始めずに構えて見込みで守る。それ以外は教科書に任せ、見込みは時間の比べで決める。
return {
  interval = 0.05,
  decide = function(s)
    local danger = s.guessTime < s.escapeTime
    if danger and s.busy < 0.5 and s.guessTime < params.holdBelow then
      return guess(hold(), true)
    end
    return guess(rules(), danger)
  end,
}
