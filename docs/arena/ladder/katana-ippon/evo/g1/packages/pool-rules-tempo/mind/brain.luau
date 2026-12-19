-- 拍子崩し + rules: 基本は rules()。相手が打つ間合いの近くに居るとき、rand で不規則な長さの
-- hold()（新しい打ちを出さない・守りは生きる）を挟み、ボットの打ち出しが読まれる拍に乗らないようにする。
-- hold の持続は次の予定時刻（upvalue）で決める。それ以外は rules。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local holdUntil = 0 -- この時刻まで hold を続ける
local nextDecide = 0 -- 次に hold を検討してよい時刻

return {
  interval = p("tp.interval", 0.05),
  decide = function(s)
    local edgeRange = s.opponentArmReach + p("tp.sword", 1.0)
    local nearRange = math.exp(-math.max(s.distance - edgeRange, 0) / p("tp.rangeScale", 0.8)) -- 打つ間合いの近さ
    local holding = if s.time < holdUntil then 1 else 0
    local ready = if s.time >= nextDecide then 1 else 0

    local scores = {}
    scores.rules = p("tp.rules.bias", 1.0) + p("tp.rules.busy", 3.0) * s.busy
    scores.hold = p("tp.hold.bias", -1.0)
      + p("tp.hold.near", 2.2) * nearRange * ready
      + p("tp.hold.keep", 4.0) * holding
      - p("tp.hold.busy", 4.0) * s.busy
      - p("tp.hold.stamina", 0.5) * (1 - s.stamina)

    local choice = pick(scores, p("tp.temperature", 0.3))
    if choice == "hold" then
      if holding == 0 then
        -- 新しい hold の長さと次の検討までの間を不規則に決める
        holdUntil = s.time + p("tp.holdMin", 0.1) + p("tp.holdSpan", 0.3) * rand()
        nextDecide = holdUntil + p("tp.gapMin", 0.2) + p("tp.gapSpan", 0.4) * rand()
      end
      return hold()
    end
    return rules()
  end,
}
