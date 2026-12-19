-- 縁の利用（えんのりよう）: 相手をリングの縁へ追い込み、下がる余地を奪ってから打つ。
-- 自分の縁までの距離（edge）は確保し、相手の縁までの距離（opponentEdge）が小さいほど攻めの点数が上がる。
-- 相手の刃が近づいてくるときは詰めずに下がって（または回って）受け、斬りの空振りを待つ。
-- 場合分けの if は持たず、連続の点数と softmax で選ぶ。係数は params から読む。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local interval = p("ep.interval", 0.1)
local temperature = p("ep.temp", 0.4)
local edgeScale = p("ep.edgeScale", 2.0)       -- 縁までの距離の目安（m）
local wPin = p("ep.wPin", 2.0)                 -- 相手が縁に近いほど打つ・詰める重み
local wSelfEdge = p("ep.wSelfEdge", 1.5)       -- 自分が縁に近いほど下がらず回る重み
local wThreat = p("ep.wThreat", 1.2)           -- 刃が迫るほど下がる重み
local wSpeed = p("ep.wSpeed", 0.15)            -- 刃が速いほど守る重み
local biasStrike = p("ep.biasStrike", -1.2)
local biasApproach = p("ep.biasApproach", 0.2)
local biasRetreat = p("ep.biasRetreat", -1.2)
local biasCircle = p("ep.biasCircle", -1.0)
local wDist = p("ep.wDist", 0.5)               -- 離れているほど詰める重み
local rangeCost = p("ep.range", 3.0)
local wCornerStrike = p("ep.wCornerStrike", 1.5) -- 追い込んだ相手へ打つ上乗せ
local wCircleEdge = p("ep.wCircleEdge", 1.0)   -- 自分の縁が近いとき中央へ回る重み
local wHold = p("ep.wHold", 0.3)

local function sat(x) return math.clamp(x, 0, 1) end

return {
  interval = interval,
  decide = function(s)
    local reach = if s.armReach > 0 then s.armReach else 0.7
    -- 相手が縁に近いほど 1、自分が縁に近いほど 1
    local pinned = 1 - sat(s.opponentEdge / edgeScale)
    local cornered = 1 - sat(s.edge / edgeScale)
    -- 刃の脅威（近さ × 接近）と速さ
    local threat = math.exp(-s.bladeDistance / 1.2) * (0.5 + sat(s.bladeApproach / 3))
    local fast = sat(s.bladeSpeed / 6)

    local scores = {}
    local base = biasStrike + wPin * pinned * wCornerStrike - wThreat * threat - wSpeed * fast * 4
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base - rangeCost * miss
    end
    scores.approach = biasApproach + wDist * s.distance + wPin * pinned - wThreat * threat - wSelfEdge * cornered * 0.5
    scores.retreat = biasRetreat + wThreat * threat + wSpeed * fast * 2 - wSelfEdge * cornered * 2
    scores.circle = biasCircle + wCircleEdge * cornered + 0.5 * wThreat * threat * (1 - cornered)
    scores.hold = wHold + 1.0 * threat * (1 - fast) + 4 * s.busy

    local choice = pick(scores, temperature)
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    if choice == "circle" then return circle(if rand() < 0.5 then 1 else -1) end
    return strike(string.sub(choice, 8))
  end,
}
