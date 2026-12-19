-- 相手が仕掛けていない間（刃が遅い）に、相手の刃の届く距離の少し内側にいたら、その外へ一歩下がる。
-- 相手の方から踏み込ませ、そこを bot 自身の返しに任せる。それ以外は rules。
-- 脅威の記憶（最近刃が速かった度合い、減衰）が残る間は踏み込みの途中とみて、下がる点数を下げる。
local function p(name, default)
  local v = params[name]
  if v == nil then return default end
  return v
end

local memory = 0 -- 最近の刃の速さの記憶（m/s、減衰）
local interval = p("ow.interval", 0.05)

return {
  interval = interval,
  decide = function(s)
    memory = math.max(memory * math.exp(-interval / p("ow.memTau", 0.3)), math.abs(s.bladeSpeed))
    local calm = math.exp(-memory / p("ow.calmScale", 1.5)) -- 仕掛けていない度合い（1 = 静か）
    local threatRange = s.opponentArmReach + p("ow.sword", 1.0)
    -- 相手の届く距離 + 余裕 の内側にどれだけ入っているか（+ = 内側）
    local inside = (threatRange + p("ow.standoff", 0.3) - s.distance) / (s.armReach + 0.01)
    local room = math.min(s.edge, 1.5) / 1.5

    local scores = {}
    scores.rules = p("ow.rules", 0.0)
    scores.back = p("ow.bias", -1.0) + p("ow.gain", 3.0) * calm * math.max(inside, 0) + p("ow.room", 0.5) * room
      - p("ow.busy", 2.0) * s.busy
    local choice = pick(scores, p("ow.temperature", 0.15))
    if choice == "back" then return move(-p("ow.back", 0.7), 0) end
    return rules()
  end,
}
