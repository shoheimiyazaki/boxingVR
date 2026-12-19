-- 拍子を外す（ひょうしをはずす）: 決めた拍で動かず、進む・退くの短い束を不規則な長さで入れ替え、相手の間合いの読みを狂わせる。
-- 束の長さは rand() で毎回変え、記憶（束の残り時間・向き）に持つ。進んでいる最中に間合いが技の間合いに合えば打つ。
-- 場合分けの if は持たず、連続の点数と softmax で選ぶ。係数は params から読む。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local interval = p("rb.interval", 0.05)
local temperature = p("rb.temp", 0.4)
local burstMin = p("rb.burstMin", 0.15)         -- 束の最短（s）
local burstSpan = p("rb.burstSpan", 0.6)        -- 束の長さの幅（s）。長さ = 最短 + 幅 × rand()^指数
local burstPow = p("rb.burstPow", 1.5)          -- 乱数の偏り（大きいほど短い束が多い）
local fwdBias = p("rb.fwdBias", 0.55)           -- 進む束になりやすさ（0..1）
local wBurst = p("rb.wBurst", 2.0)              -- 束の向きに従う重み
local wStrike = p("rb.wStrike", 3.0)            -- 進みながら間合いが合った時の打つ重み
local wClosing = p("rb.wClosing", 0.5)          -- 詰まっている速さへの重み（m/s あたり）
local rangeCost = p("rb.range", 3.5)
local biasStrike = p("rb.biasStrike", -2.0)
local wThreat = p("rb.wThreat", 1.5)            -- 刃が迫るときに束を捨てて下がる重み
local wDist = p("rb.wDist", 0.4)
local wCircle = p("rb.wCircle", 0.3)
local biasCircle = p("rb.biasCircle", -1.2)
local wHold = p("rb.wHold", 0.2)
local jitter = p("rb.jitter", 0.5)              -- 束の切れ目での不規則な迷い（点数への乱数の大きさ）

-- 記憶: 今の束の終わる時刻と向き（+1 進む / -1 退く）
local burstEnd = 0
local burstDir = 1

local function sat(x) return math.clamp(x, 0, 1) end

return {
  interval = interval,
  decide = function(s)
    -- 束が切れた分だけ連続に新しい束へ移す（切れ目の判定は時刻の記憶の更新で、行動の選択ではない）
    local expired = sat((s.time - burstEnd) * 100)
    if expired > 0.5 then
      burstEnd = s.time + burstMin + burstSpan * (rand() ^ burstPow)
      burstDir = if rand() < fwdBias then 1 else -1
    end

    local reach = if s.armReach > 0 then s.armReach else 0.7
    local threat = math.exp(-s.bladeDistance / 1.2) * (0.4 + sat(s.bladeApproach / 3))
    local forward = (burstDir + 1) / 2         -- 進む束なら 1、退く束なら 0
    local moving = sat(s.closing / 2)          -- 進んでいる度合い

    local scores = {}
    local base = biasStrike + wStrike * forward * moving + wClosing * s.closing - wThreat * threat
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base - rangeCost * miss + jitter * (rand() - 0.5)
    end
    scores.approach = wBurst * forward + wDist * (s.distance - 1.5) / reach - wThreat * threat
    scores.retreat = wBurst * (1 - forward) - 1.0 + wThreat * threat
    scores.circle = biasCircle + wCircle * threat + jitter * (rand() - 0.5)
    scores.hold = wHold + 4 * s.busy

    local choice = pick(scores, temperature)
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    if choice == "circle" then return circle(if rand() < 0.5 then 1 else -1) end
    return strike(string.sub(choice, 8))
  end,
}
