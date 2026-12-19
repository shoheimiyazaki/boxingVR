-- 教科書と教育のボット（rules）に任せ、相手の刃が自分へ速く迫って近い一瞬だけ下がって外す。
-- 脅威 = 刃先の迫る速さ × 刃先の近さ（腕の長さで割る）。点数は rules（基準）と retreat の連続比較。
-- 打ちに行く判断は奪わない（世代 0 の失敗）。同時に当たる相打ちを、刃先から体を外して減らすのが狙い。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

return {
  interval = p("re.interval", 0.05),
  decide = function(s)
    local reach = if s.armReach > 0 then s.armReach else 0.7
    local approach = math.clamp(s.bladeApproach / p("re.speedRef", 4.0), 0, 1.5)
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / (reach * p("re.nearScale", 1.2)))
    local threat = approach * near
    local room = math.min(s.edge, 1.5) / 1.5 -- 後ろに余地があるほど下がれる

    local scores = {}
    scores.rules = p("re.rules", 0.0)
    scores.retreat = p("re.bias", -1.0) + p("re.gain", 3.0) * threat + p("re.room", 0.5) * room
      - p("re.busy", 2.0) * s.busy
    local choice = pick(scores, p("re.temperature", 0.15))
    if choice == "retreat" then return retreat() end
    return rules()
  end,
}
