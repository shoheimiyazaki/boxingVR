-- 後の先 + rules: 基本は rules()（教科書＋教育のボットに任せる）。
-- 相手の刃が迫ったら（脅威の記憶が上がる）少し下がって外し、刃が引いていく間は rules に戻して
-- 空いたところをボット自身の打ちに任せる。脅威は bladeApproach の最大値を時間で減衰させた記憶。
-- 技や間合いは自分で選ばない。選ぶのは「rules か retreat か」の連続した点数だけ。

local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local threat = 0 -- 直近に刃が迫った強さの記憶（m/s、減衰する）
local interval = p("gs.interval", 0.05)

return {
  interval = interval,
  decide = function(s)
    local decay = math.exp(-interval / p("gs.memTau", 0.3))
    threat = math.max(threat * decay, s.bladeApproach)

    local speed = p("gs.dangerSpeed", 4.0)
    local danger = math.clamp(s.bladeApproach / speed, 0, 1) -- 今、刃が迫っている度合い
    local passed = math.clamp(threat / speed, 0, 1) -- さっき迫った記憶
    local leaving = math.clamp(-s.bladeApproach / p("gs.leaveSpeed", 2.0), 0, 1) -- 刃が引いている度合い
    local near = math.exp(-math.max(s.bladeDistance, 0.05) / p("gs.nearScale", 1.2)) -- 刃先が近い度合い
    local room = math.clamp(s.edge / p("gs.edgeScale", 1.5), 0, 1) -- 後ろに余裕がある度合い

    local scores = {}
    scores.rules = p("gs.rules.bias", 1.0) + p("gs.rules.leaving", 1.5) * leaving + p("gs.rules.busy", 3.0) * s.busy
    scores.retreat = p("gs.retreat.bias", -0.5)
      + p("gs.retreat.danger", 2.5) * danger * near
      + p("gs.retreat.passed", 1.5) * passed * (1 - leaving)
      + p("gs.retreat.room", 0.8) * room
      - p("gs.retreat.busy", 4.0) * s.busy

    local choice = pick(scores, p("gs.temperature", 0.3))
    if choice == "retreat" then return retreat() end
    return rules()
  end,
}
