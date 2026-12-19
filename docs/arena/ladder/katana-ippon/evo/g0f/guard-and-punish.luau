-- 守りから（まもりから）: ふだんは構えて待つ（hold。ボット自身の守りが働く）。
-- 相手の刃が速い・近いときは安全な間合いを保ち、大振りのあと刃の速さが落ちた（戻っている）一瞬だけ打つ。
-- 刃の速さの最大値を記憶し、そこから落ちた割合（大振りのあとの隙）を連続の特徴として使う。
-- 場合分けの if は持たず、連続の点数と softmax で選ぶ。係数は params から読む。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local interval = p("gp.interval", 0.06)
local temperature = p("gp.temp", 0.3)
local peakDecay = p("gp.peakDecay", 1.5)        -- 刃の速さの記憶が減る速さ（1/s）
local speedScale = p("gp.speedScale", 6.0)      -- 刃の速さの目安（m/s）
local safeGap = p("gp.safeGap", 0.5)            -- 守りで保つ間合いの余裕（最長の斬りの間合いに足す、m）
local wPunish = p("gp.wPunish", 4.0)            -- 大振りのあとの隙に打つ重み
local wRecover = p("gp.wRecover", 1.0)          -- 刃が遠ざかるほど打つ重み
local wHold = p("gp.wHold", 1.5)
local wThreatHold = p("gp.wThreatHold", 1.0)    -- 脅威が高いほど構える重み
local wRetreat = p("gp.wRetreat", 1.8)
local wApproach = p("gp.wApproach", 0.8)
local biasStrike = p("gp.biasStrike", -2.0)
local biasApproach = p("gp.biasApproach", -0.3)
local biasRetreat = p("gp.biasRetreat", -1.5)
local rangeCost = p("gp.range", 3.0)
local wStamina = p("gp.wStamina", 0.5)
local wEdge = p("gp.wEdge", 0.3)

-- 記憶: 直近の刃の速さの山
local peak = 0
local lastTime = 0

local function sat(x) return math.clamp(x, 0, 1) end

return {
  interval = interval,
  decide = function(s)
    local dt = math.max(0, s.time - lastTime)
    lastTime = s.time
    -- 山は速くなれば即追従、そうでなければゆっくり減る
    peak = math.max(s.bladeSpeed, peak * math.exp(-peakDecay * dt))
    -- 隙: 山が高く、今の速さがそこから落ちているほど 1 に近い
    local swung = sat(peak / speedScale)
    local dropped = sat((peak - s.bladeSpeed) / math.max(peak, 0.5))
    local opening = swung * dropped
    local away = sat(-s.bladeApproach / speedScale * 2)
    local threat = math.exp(-s.bladeDistance / 1.2) * sat(s.bladeSpeed / speedScale + 0.2)

    local reach = if s.armReach > 0 then s.armReach else 0.7
    local longest = 0
    for _, name in techniques do
      if ranges[name] and ranges[name] > longest then longest = ranges[name] end
    end
    local safe = longest + safeGap
    local tooClose = sat((safe - s.distance) / reach)
    local tooFar = sat((s.distance - safe) / reach)

    local scores = {}
    local base = biasStrike + wPunish * opening + wRecover * away + wStamina * s.stamina - 2 * threat * (1 - opening)
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base - rangeCost * miss
    end
    scores.hold = wHold + wThreatHold * threat + 4 * s.busy - 1.0 * opening
    scores.retreat = biasRetreat + wRetreat * tooClose * (0.3 + threat) - wEdge * (1 - sat(s.edge / 2)) * 2
    scores.approach = biasApproach + wApproach * tooFar + 1.0 * opening * sat(s.distance / safe) - 1.5 * threat

    local choice = pick(scores, temperature)
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    return strike(string.sub(choice, 8))
  end,
}
