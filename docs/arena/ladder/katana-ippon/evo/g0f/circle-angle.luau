-- 角度を取る（circle-angle）: 脅威があるとき後ろへ下がらず横へ回って刃の線から外れ、斜めから打つ。
-- 横の向きは相手の刃の速さと自分のリング端の近さで決める（端に近いほど後ろを避ける）。
-- move(forward, right) で連続に動く: 前後成分は間合いのずれ、横成分は脅威に比例。
-- 打つ技は間合いのずれが小さく、脅威が弱まった（刃が逸れた）ものを選ぶ。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local side = 1 -- 回る向き（記憶: 毎回反転しないよう、ゆっくり切り替える）

return {
  interval = p("cir.interval", 0.1),
  decide = function(s)
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local threatRange = s.opponentArmReach + p("cir.sword", 1.0)
    local margin = s.distance - threatRange
    local danger = math.clamp(s.bladeApproach / p("cir.dangerSpeed", 4.0), 0, 1)
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / p("cir.nearScale", 1.2))
    local leaving = math.clamp(-s.bladeApproach / p("cir.leaveSpeed", 2.0), 0, 1)
    local edgeNear = math.exp(-s.edge / p("cir.edgeScale", 0.8)) -- 端に近い度合い（1 = 縁）

    -- 回る向きの記憶: 端に近いなら向きを入れ替える確率を上げる（連続の確率で引く）
    local flip = math.clamp(p("cir.flip.base", 0.03) + p("cir.flip.edge", 0.3) * edgeNear, 0, 1)
    side = side * (if rand() < flip then -1 else 1)

    local scores = {}
    local base = p("cir.strike.bias", -1.0)
      + p("cir.strike.leave", 1.5) * leaving
      + p("cir.strike.near", 0.8) * near * (1 - danger)
      - p("cir.strike.danger", 2.5) * danger
      - p("cir.strike.busy", 3.0) * s.busy
      + p("cir.strike.stamina", 0.4) * s.stamina
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base - p("cir.range", 2.5) * miss
    end
    scores.hold = p("cir.hold.bias", -0.2) + p("cir.hold.busy", 2.0) * s.busy
    scores.approach = p("cir.approach.bias", -0.8) + p("cir.approach.margin", 1.0) * margin
    scores.circle = p("cir.circle.bias", -0.3) + p("cir.circle.danger", 3.0) * danger
      + p("cir.circle.near", 1.0) * near - p("cir.circle.edge", 1.5) * edgeNear
    scores.retreat = p("cir.retreat.bias", -1.8) + p("cir.retreat.edge", 0.8) * math.min(s.edge, 2)
      + p("cir.retreat.danger", 1.0) * danger - p("cir.retreat.leave", 1.0) * leaving

    local choice = pick(scores, p("cir.temperature", 0.4))
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    if choice == "circle" then
      -- 横 1 に、間合いのずれで少し前後（遠ければ前、近すぎれば後ろ）。端が近いなら前へ寄せる
      local fwd = math.clamp(p("cir.fwd.margin", 0.5) * margin + p("cir.fwd.edge", 0.4) * edgeNear, -1, 1)
      return move(fwd, side)
    end
    return strike(string.sub(choice, 8))
  end,
}
