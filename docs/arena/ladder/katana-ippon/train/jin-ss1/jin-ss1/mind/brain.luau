-- 後の先（sen-no-sen）: 相手の間合いの少し外で待ち、相手の刃が迫ったら下がって外し、
-- 刃が引いていく・戻りきっていない間（脅威の記憶が残っていて今は遠ざかっている）に打ち込む。
-- 脅威 = 直近の bladeApproach の最大値を時間で減衰させた記憶（upvalue）。
-- 場合分けの if は持たず、特徴 × 係数の点数と pick で選ぶ。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local threat = 0 -- 直近に刃が迫った強さの記憶（m/s、減衰する）
local interval = p("snw.interval", 0.08)

local function clamp01(x) return math.clamp(x, 0, 1) end

return {
  interval = interval,
  decide = function(s)
    -- 記憶の更新: 減衰させつつ、今の接近速さで上書き（大きい方）
    local decay = math.exp(-interval / p("snw.memTau", 0.35))
    threat = math.max(threat * decay, s.bladeApproach)

    local reach = if s.armReach > 0 then s.armReach else 0.7
    -- 相手の脅威の届く距離の見積もり: 腕 + 剣（感じた刃先の位置を上限の手がかりにする）
    local threatRange = s.opponentArmReach + p("snw.sword", 1.0)
    local margin = s.distance - threatRange - p("snw.standoff", 0.25) -- 待つ位置からのずれ（+ = 遠すぎ）
    local danger = clamp01(s.bladeApproach / p("snw.dangerSpeed", 4.0)) -- 今刃が迫っている度合い
    local passed = clamp01(threat / p("snw.dangerSpeed", 4.0)) -- さっき迫った記憶
    local leaving = clamp01(-s.bladeApproach / p("snw.leaveSpeed", 2.0)) -- 刃が引いている度合い
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / p("snw.nearScale", 1.2)) -- 刃先が近い度合い

    local scores = {}
    local strikeBase = p("snw.strike.bias", -1.0)
      + p("snw.strike.passed", 2.5) * passed * leaving
      + p("snw.strike.leave", 1.0) * leaving
      - p("snw.strike.danger", 3.0) * danger
      + p("snw.strike.stamina", 0.5) * s.stamina
      - p("snw.strike.busy", 3.0) * s.busy
    local rangeCost = p("snw.range", 2.5)
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = strikeBase - rangeCost * miss
    end
    scores.hold = p("snw.hold.bias", 0.2) + p("snw.hold.near", 0.5) * near - p("snw.hold.margin", 0.4) * math.abs(margin)
    scores.approach = p("snw.approach.bias", -1.0) + p("snw.approach.margin", 1.2) * margin - p("snw.approach.danger", 2.0) * danger
    scores.retreat = p("snw.retreat.bias", -1.0) + p("snw.retreat.danger", 3.5) * danger
      + p("snw.retreat.near", 1.0) * near - p("snw.retreat.margin", 1.0) * margin
      + p("snw.retreat.edge", 0.3) * math.min(s.edge, 2) - p("snw.retreat.leave", 1.0) * leaving

    local choice = pick(scores, p("snw.temperature", 0.35))
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    return strike(string.sub(choice, 8))
  end,
}
