-- rules に任せるが、相手の刃が近くて速く、こちらが打ち始めると相手の一撃も 0.2 秒以内に当たる（相打ち）恐れが
-- 高い間だけ新しい技を始めず hold() する（守りは動く）。それ以外は rules。
-- 恐れ = 刃先が自分へ届くまでの時間の短さ（距離 ÷ 迫る速さ）を 0.2 秒の窓と比べた連続量。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

return {
  interval = p("nt.interval", 0.05),
  decide = function(s)
    local approach = math.max(s.bladeApproach, 0.01)
    local tHit = math.max(s.bladeDistance, 0.05) / approach -- 相手の刃が届くまでの時間の見積もり（s）
    -- 窓（相打ちの 0.2 s + 自分の振りの時間）より早く届くほど 1 に近い
    local risk = 1 / (1 + math.exp((tHit - p("nt.window", 0.45)) / p("nt.soft", 0.1)))
    risk = risk * math.clamp(s.bladeApproach / p("nt.speedRef", 2.0), 0, 1)

    local scores = {}
    scores.rules = p("nt.rules", 0.0)
    scores.hold = p("nt.bias", -1.0) + p("nt.gain", 3.5) * risk - p("nt.busy", 3.0) * s.busy
    local choice = pick(scores, p("nt.temperature", 0.15))
    if choice == "hold" then return hold() end
    return rules()
  end,
}
