-- rules に任せ、相手の刃が速く迫って近い一瞬だけ、後ろ + 横へ斜めに外す（刃の線から体をずらす）。
-- 横の向きは一度決めたら覚えて（upvalue）揺れない。自分のリングの縁に近い側へは逃げず、縁から遠い側を選ぶ。
-- 点数は rules（基準）と sidestep の連続比較。打つ判断は奪わない。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local side = 0 -- 覚えている横の向き（±1、0 = 未決）
local lastThreat = 0

return {
  interval = p("ss.interval", 0.05),
  decide = function(s)
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local approach = math.clamp(s.bladeApproach / p("ss.speedRef", 4.0), 0, 1.5)
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / (reach * p("ss.nearScale", 1.2)))
    local threat = approach * near

    -- 脅威が収まっていた後に新しく迫ったら横を引き直す（rand は種から決まる）。縁が近いほど後ろの割合を減らす
    local fresh = lastThreat < p("ss.fresh", 0.1) and threat >= p("ss.fresh", 0.1)
    if side == 0 or fresh then side = if rand() < 0.5 then 1 else -1 end
    lastThreat = threat

    local room = math.min(s.edge, 1.5) / 1.5
    local scores = {}
    scores.rules = p("ss.rules", 0.0)
    scores.step = p("ss.bias", -1.0) + p("ss.gain", 3.0) * threat - p("ss.busy", 2.0) * s.busy
    local choice = pick(scores, p("ss.temperature", 0.15))
    if choice == "step" then
      local back = p("ss.back", 0.6) * (0.4 + 0.6 * room) -- 縁が近いと後ろは控えめに
      return move(-back, side * p("ss.side", 0.8))
    end
    return rules()
  end,
}
