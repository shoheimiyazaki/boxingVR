-- 誘い（さそい）: 半歩入って相手の斬りを誘い、すぐ間合いの外へ出て、相手の刃が戻りきる前に返しの一太刀を入れる。
-- 「誘われた」瞬間（相手の刃が自分へ向かった強さ）を記憶に残し、そこからの経過時間で 入る → 外れる → 打つ が連続的に切り替わる。
-- 一本勝負なので、相打ちを避けて相手の斬りは空振りさせ、隙にだけ打つ。
-- 場合分けの if は持たず、点数と softmax（pick）で選ぶ。係数は params から読む（CMA-ES で調整可能）。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local interval = p("sf.interval", 0.08)
local temperature = p("sf.temp", 0.35)
local baitGap = p("sf.baitGap", 0.35)        -- 誘いの間合い: 斬りの間合いより外側へこの分だけ離れて入る（m）
local drawScale = p("sf.drawScale", 2.0)     -- 刃の接近速度がこの値で「誘われた」と完全に認める（m/s）
local tauOut = p("sf.tauOut", 0.35)          -- 誘われてから外へ出ている時間の幅（s）
local tauCounter = p("sf.tauCounter", 0.5)   -- 外れた後に返しを狙える時間の幅（s）
local counterDelay = p("sf.counterDelay", 0.30) -- 誘われてから返しが最も効く時刻（s）
local wApproach = p("sf.wApproach", 1.0)
local wRetreat = p("sf.wRetreat", 2.0)
local wCounter = p("sf.wCounter", 3.0)
local wRecover = p("sf.wRecover", 0.4)       -- 相手の刃が戻っている（遠ざかる）ほど返しの点数が上がる重み
local wBlade = p("sf.wBlade", 0.8)           -- 刃が近いほど外へ出たい重み
local rangeCost = p("sf.range", 3.0)
local wHold = p("sf.wHold", 0.6)
local wEdge = p("sf.wEdge", 0.4)
local biasStrike = p("sf.biasStrike", -1.0)
local biasApproach = p("sf.biasApproach", 0.0)
local biasRetreat = p("sf.biasRetreat", -1.0)

-- 記憶: 最後に誘われた時刻（初めは十分に昔）
local lastDraw = -100

local function sat(x) return math.clamp(x, 0, 1) end

return {
  interval = interval,
  decide = function(s)
    -- 誘われた強さを連続に取り込む（強いほど lastDraw が今へ寄る）
    local w = sat(s.bladeApproach / drawScale)
    lastDraw = lastDraw * (1 - w) + s.time * w
    local since = s.time - lastDraw

    -- 時間窓（滑らかな山）: 外へ出る窓は誘われた直後、返しの窓は counterDelay 付近
    local outWin = math.exp(-since / tauOut)
    local counterWin = math.exp(-((since - counterDelay) / tauCounter) ^ 2)
    local recover = sat(-s.bladeApproach / drawScale) -- 刃が戻っている度合い
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local near = math.exp(-s.bladeDistance / 1.2)    -- 刃が近いほど 1 に近い

    local scores = {}
    local longest = 0
    for _, name in techniques do
      if ranges[name] and ranges[name] > longest then longest = ranges[name] end
    end
    -- 誘いの目標間合い: 一番長い斬りの間合いのすぐ外
    local bait = longest + baitGap
    local baitErr = math.abs(s.distance - bait) / reach

    local base = biasStrike + wCounter * counterWin + wRecover * recover * counterWin
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base - rangeCost * miss
    end
    scores.approach = biasApproach + wApproach * (s.distance - bait) / reach - 1.0 * outWin - 0.3 * baitErr * 0
    scores.retreat = biasRetreat + wRetreat * outWin + wBlade * near + wEdge * (1 - sat(s.edge / 2))
    scores.hold = wHold * (1 - outWin) * (1 - counterWin) * near + 0.5 * s.busy * 4

    local choice = pick(scores, temperature)
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    return strike(string.sub(choice, 8))
  end,
}
