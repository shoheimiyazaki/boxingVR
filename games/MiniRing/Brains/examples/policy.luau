-- 連続の関数で判断する脳（docs/plans/POLICY_FIELD_DESIGN.md の見本）。
-- 選択肢ごとに「特徴 × 係数」の点数を出し、softmax の確率で引く（pick、rand() は試合の種から）。場合分けの if を持たない。
-- 係数はすべて params（目録の mind.params）から読み、無ければ下の既定。殿堂の練習（CMA-ES）が params を動かす。
--
-- 選択肢: 技ごとに打つ（strike）・構えて待つ（hold）・詰める（approach）・下がる（retreat）・回る（circle）。
-- 技の点数 = 好み（w.<技>）+ 攻め（attack.*）− 間合いのずれ（range × |距離 − 技の間合い| ÷ 腕）。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

-- 行動ごとの係数（特徴の名前 → 重み、bias は定数）。名前は sense の欄。
local function weights(prefix, defaults)
  local w = {}
  for k, v in defaults do w[k] = p(prefix .. "." .. k, v) end
  return w
end

local wAttack = weights("attack", { bias = 0.5, stamina = 0.5, opponentInjury = 1.0, bladeApproach = -0.3, distance = 0 })
local wHold = weights("hold", { bias = 0.0, bladeApproach = 0.4, injury = 0.5, busy = 2.0, distance = 0 })
local wApproach = weights("approach", { bias = -0.5, distance = 0.6, damageLead = -0.02 })
local wRetreat = weights("retreat", { bias = -1.0, bladeApproach = 0.3, faintness = 2.0, edge = 0.3 })
local wCircle = weights("circle", { bias = -1.5, edge = -0.5 })
local rangeCost = p("range", 3.0)
local temperature = p("temperature", 0.5)

return {
  interval = p("interval", 0.15),
  decide = function(s)
    local scores = {}
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local base = linear(s, wAttack)
    for _, name in techniques do
      local miss = if ranges[name] then math.abs(s.distance - ranges[name]) / reach else 0
      scores["strike:" .. name] = base + p("w." .. name, 0) - rangeCost * miss
    end
    scores.hold = linear(s, wHold)
    scores.approach = linear(s, wApproach)
    scores.retreat = linear(s, wRetreat)
    scores.circle = linear(s, wCircle)

    local choice = pick(scores, temperature)
    if choice == "hold" then return hold() end
    if choice == "approach" then return approach() end
    if choice == "retreat" then return retreat() end
    if choice == "circle" then return circle(if rand() < 0.5 then 1 else -1) end
    return strike(string.sub(choice, 8))
  end,
}
