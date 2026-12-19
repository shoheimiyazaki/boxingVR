-- 遠間（long-thrust）: 相手の刃が届かない遠い距離に居て、突き（tsuki）系の技で長い間合いから入り、
-- 打った直後はすぐ下がって離れる。刃が近いときは詰めない。
-- 突きの技（名前に tsuki を含む技の間合いが長い）を優先: 技の間合い ranges[name] が長いほど加点。
-- 打った後の「離れ」は記憶 recent（技を出した後の減衰量）で下がる点数を上げる。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local recent = 0 -- 直近に自分が技を出した強さの記憶（減衰）
local interval = p("lt.interval", 0.1)

return {
  interval = interval,
  decide = function(s)
    recent = recent * math.exp(-interval / p("lt.recentTau", 0.8)) + p("lt.busyGain", 1.0) * s.busy * interval
    recent = math.min(recent, 1)

    local reach = if s.armReach > 0 then s.armReach else 0.7
    local safe = s.opponentArmReach + p("lt.sword", 1.0) + p("lt.far", 0.5) -- 好む遠間
    local margin = s.distance - safe -- + = 遠すぎ（詰めてよい）、- = 近すぎ
    local danger = math.clamp(s.bladeApproach / p("lt.dangerSpeed", 4.0), 0, 1)
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / p("lt.nearScale", 1.5))
    local leaving = math.clamp(-s.bladeApproach / p("lt.leaveSpeed", 2.0), 0, 1)

    local scores = {}
    local base = p("lt.strike.bias", -1.0)
      + p("lt.strike.leave", 1.0) * leaving
      - p("lt.strike.danger", 2.5) * danger
      - p("lt.strike.near", 0.8) * near
      - p("lt.strike.busy", 3.0) * s.busy
      + p("lt.strike.stamina", 0.5) * s.stamina
    for _, name in techniques do
      local r = ranges[name]
      local miss = if r then math.abs(s.distance - r) / reach else 0
      -- 長い間合いの技（突き）ほど加点
      local longBonus = if r then p("lt.long", 1.5) * (r - 1.0) else 0
      scores["strike:" .. name] = base + longBonus - p("lt.range", 2.5) * miss
    end
    scores.hold = p("lt.hold.bias", 0.0) + p("lt.hold.busy", 2.0) * s.busy - p("lt.hold.margin", 0.3) * math.abs(margin)
    scores.approach = p("lt.approach.bias", -0.8) + p("lt.approach.margin", 1.2) * margin
      - p("lt.approach.near", 2.5) * near - p("lt.approach.danger", 2.0) * danger - p("lt.approach.recent", 2.0) * recent
    scores.retreat = p("lt.retreat.bias", -1.0) + p("lt.retreat.recent", 2.5) * recent
      + p("lt.retreat.danger", 2.5) * danger + p("lt.retreat.near", 1.0) * near
      - p("lt.retreat.margin", 1.0) * margin + p("lt.retreat.edge", 0.2) * math.min(s.edge, 2)

    local choice = pick(scores, p("lt.temperature", 0.35))
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    return strike(string.sub(choice, 8))
  end,
}
