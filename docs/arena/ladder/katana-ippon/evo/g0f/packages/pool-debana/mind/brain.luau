-- 出ばな（debana）: 間合いの縁で出たり入ったりして誘い、相手が詰め始めた（closing > 0）瞬間、
-- 刃が届く前に速く短い技（小手・面など）で先に当てる。相手が動かないときは自分で縁を行き来する。
-- 速い技ほど出ばなに向く: 技の点数を「間合いの近さ」で重み付けし、遠い技は距離のずれで減点。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local phase = 0 -- 縁を出入りする揺れの位相（時間で進む）

return {
  interval = p("deb.interval", 0.06),
  decide = function(s)
    phase = phase + p("deb.rate", 0.9)
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local edgeRange = s.opponentArmReach + p("deb.sword", 1.0)
    local margin = s.distance - edgeRange -- + = 相手の届く外
    local closing = math.clamp(s.closing / p("deb.closeSpeed", 1.5), 0, 1) -- 相手が詰めてくる度合い
    local opening = math.clamp(-s.closing / p("deb.closeSpeed", 1.5), 0, 1)
    local danger = math.clamp(s.bladeApproach / p("deb.dangerSpeed", 4.0), 0, 1)
    local wave = math.sin(phase) -- 出入りの揺れ（+ = 出る、- = 入る前に下がる）
    local inReach = math.exp(-math.abs(margin) / p("deb.edgeScale", 0.6)) -- 縁に居る度合い

    local scores = {}
    local base = p("deb.strike.bias", -1.2)
      + p("deb.strike.closing", 3.0) * closing * inReach
      - p("deb.strike.danger", 2.0) * danger
      - p("deb.strike.opening", 1.0) * opening
      - p("deb.strike.busy", 3.0) * s.busy
      + p("deb.strike.stamina", 0.4) * s.stamina
    for _, name in techniques do
      local r = ranges[name]
      local miss = if r then math.abs(s.distance - r) / reach else 0
      -- 短い技（間合いが短い）を好む: 間合いが長いほど減点
      local shortBonus = if r then -p("deb.short", 1.2) * (r - 0.6) else 0
      scores["strike:" .. name] = base + shortBonus - p("deb.range", 2.5) * miss
    end
    scores.hold = p("deb.hold.bias", 0.0) + p("deb.hold.inReach", 0.6) * inReach + p("deb.hold.busy", 2.0) * s.busy
    scores.approach = p("deb.approach.bias", -0.8) + p("deb.approach.wave", 0.8) * wave + p("deb.approach.margin", 0.7) * margin
    scores.retreat = p("deb.retreat.bias", -0.8) - p("deb.retreat.wave", 0.8) * wave + p("deb.retreat.danger", 2.5) * danger
      - p("deb.retreat.margin", 0.7) * margin + p("deb.retreat.edge", 0.2) * math.min(s.edge, 2)

    local choice = pick(scores, p("deb.temperature", 0.4))
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    return strike(string.sub(choice, 8))
  end,
}
