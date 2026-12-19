-- 迫る相手を間合いの外から先に打つ（g4、flow-kubi-giri）: g3 で、1 位 jin-f1-t2 は約 3 m から飛び込み、そこへ届きの長い技を先に出すと全勝した
-- （使っていない種でも）。同じ技を、飛び込まずに待つ相手（2〜4 位）に出すと空を切って返される。だから出すかは「相手が迫っているか」の読みで決める:
-- 間合いの帯（rs.distance から rs.band 手前まで）に入っていて、相手の体・刃の迫り（closing・opponentSpeed・bladeApproach）が強いほど出しやすい。
-- 判断の式は 1 つ（連続の点数と pick）。相手の名前では分けない。
local TECH = "flow-kubi-giri"

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local function sigmoid(x) return 1 / (1 + math.exp(-x)) end

return {
  interval = p("rs.interval", 0.03),
  decide = function(s)
    local d = p("rs.distance", 3.2)
    local inBand = sigmoid((d - s.distance) / p("rs.soft", 0.05)) * sigmoid((s.distance - d + p("rs.band", 0.4)) / p("rs.soft", 0.05))
    local scores = {
      rules = 0,
      strike = p("rs.bias", 1.0)
        + p("rs.closing", 1.0) * s.closing
        + p("rs.speed", 0.0) * s.opponentSpeed
        + p("rs.approach", 0.0) * s.bladeApproach
        - p("rs.busy", 6.0) * s.busy
        - p("rs.outside", 8.0) * (1 - inBand),
    }
    if pick(scores, p("rs.temperature", 0.3)) == "strike" then return strike(TECH) end
    return rules()
  end,
}
