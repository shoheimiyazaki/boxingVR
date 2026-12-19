-- 出ばな + rules: 基本は rules()。相手が詰め始め（closing > 0）、まだ相手の刃の届く外に居るとき、
-- 短く approach() して相手が踏み込む瞬間に会いに行く（そこでボットが打つ）。それ以外は rules。
-- 点数は「詰めてくる度合い × 縁の外に居る度合い」。刃がすでに迫っているときは approach を減点する。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

return {
  interval = p("db.interval", 0.05),
  decide = function(s)
    local edgeRange = s.opponentArmReach + p("db.sword", 1.0) -- 相手の刃が届く距離の見積もり
    local margin = s.distance - edgeRange -- + = 届く外
    local closing = math.clamp(s.closing / p("db.closeSpeed", 1.2), 0, 1) -- 相手が詰めてくる度合い
    local outside = 1 / (1 + math.exp(-margin / p("db.edgeScale", 0.2))) -- 縁の外に居る度合い（連続）
    local tooFar = math.clamp(margin / p("db.farScale", 1.5), 0, 1) -- 遠すぎる度合い（会いに行く価値が薄い）
    local danger = math.clamp(s.bladeApproach / p("db.dangerSpeed", 4.0), 0, 1)

    local scores = {}
    scores.rules = p("db.rules.bias", 1.0) + p("db.rules.busy", 3.0) * s.busy + p("db.rules.danger", 1.0) * danger
    scores.approach = p("db.approach.bias", -0.5)
      + p("db.approach.closing", 3.5) * closing * outside
      - p("db.approach.far", 1.5) * tooFar
      - p("db.approach.danger", 3.0) * danger
      - p("db.approach.busy", 4.0) * s.busy

    local choice = pick(scores, p("db.temperature", 0.3))
    if choice == "approach" then return approach() end
    return rules()
  end,
}
